using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Siphonophore.Stolon;

/// <summary>
/// Runs a program to its end and collects what it wrote, within a time limit and an output limit.
/// </summary>
/// <remarks>Pass arguments through <see cref="ProcessStartInfo.ArgumentList"/>, so no value is ever read as another argument. A program that runs for as long as the plugin does needs a supervisor of its own.</remarks>
public static class ProcessRunner
{
    /// <summary>What the output ends with when the program wrote more than was kept.</summary>
    public const string TruncatedMark = "[output truncated]";

    private const int MaxPendingChars = 4096;

    private static readonly TimeSpan KillGrace = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Runs a program and waits for it.
    /// </summary>
    /// <param name="start">What to start. The redirection and window settings are set here.</param>
    /// <param name="options">The limits, or <c>null</c> for the defaults.</param>
    /// <param name="cancellationToken">Stops the wait, and the program too unless <see cref="ProcessRunOptions.KillOnStop"/> is off.</param>
    /// <returns>How it ended. A program that cannot start is a result, not an exception.</returns>
    public static async Task<ProcessRunResult> RunAsync(ProcessStartInfo start, ProcessRunOptions? options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(start);
        options ??= new ProcessRunOptions();
        cancellationToken.ThrowIfCancellationRequested();
        start.UseShellExecute = false;
        start.CreateNoWindow = true;
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;

        var process = new Process { StartInfo = start };
        var leftRunning = false;
        try
        {
            try
            {
                process.Start();
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or PlatformNotSupportedException or IOException)
            {
                return new ProcessRunResult(null, false, string.Empty, string.Empty, ex.Message);
            }

            var output = new CappedText(options.MaxOutputChars);
            var error = options.SeparateError ? new CappedText(options.MaxOutputChars) : output;
#pragma warning disable CA2025 // The pipes are waited for up to the grace period, and reading a closed one ends quietly.
            var pipes = PumpAsync(process, options.Input, output, error);
#pragma warning restore CA2025

            // This waits for the program alone. Something it left running can hold the pipes open for much longer.
            var exit = process.WaitForExitAsync(CancellationToken.None);
            var timedOut = false;
            try
            {
                await exit.WaitAsync(options.Timeout, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
            {
                if (options.KillOnStop)
                {
                    await KillAsync(process, exit).ConfigureAwait(false);
                }
                else
                {
                    leftRunning = true;

                    // Closing the pipes of a program that runs on would stop it at its next line, so they are read to the end.
                    _ = Task.WhenAll(exit, pipes).ContinueWith(_ => process.Dispose(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
                }

                if (ex is OperationCanceledException)
                {
                    throw;
                }

                timedOut = true;
            }

            if (!leftRunning)
            {
                await WaitQuietlyAsync(pipes, options.OutputGrace).ConfigureAwait(false);
            }

            return new ProcessRunResult(
                timedOut ? null : process.ExitCode,
                timedOut,
                output.ToString(),
                options.SeparateError ? error.ToString() : string.Empty,
                null);
        }
        finally
        {
            if (!leftRunning)
            {
                process.Dispose();
            }
        }
    }

    private static Task PumpAsync(Process process, string? input, CappedText output, CappedText error)
    {
        var written = WriteInputAsync(process.StandardInput, input);
        var read = CollectAsync(process.StandardOutput, output);
        var failed = CollectAsync(process.StandardError, error);
        return Task.WhenAll(written, read, failed);
    }

    private static async Task KillAsync(Process process, Task exit)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException or AggregateException)
        {
            // It already ended, or the system refused. Either way there is nothing more to do.
        }

        await WaitQuietlyAsync(exit, KillGrace).ConfigureAwait(false);
    }

    private static async Task WaitQuietlyAsync(Task task, TimeSpan limit)
    {
        try
        {
            await task.WaitAsync(limit).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // What arrived so far is used.
        }
    }

    private static async Task WriteInputAsync(StreamWriter writer, string? input)
    {
        try
        {
            await using (writer.ConfigureAwait(false))
            {
                if (!string.IsNullOrEmpty(input))
                {
                    await writer.WriteAsync(input).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // It ended without reading its input.
        }
    }

    // Read in blocks rather than lines, so a program that never ends a line cannot fill the memory.
    private static async Task CollectAsync(StreamReader reader, CappedText text)
    {
        var buffer = new char[MaxPendingChars];
        var pending = new StringBuilder();
        try
        {
            int read;
            while ((read = await reader.ReadAsync(buffer).ConfigureAwait(false)) > 0)
            {
                foreach (var c in buffer.AsSpan(0, read))
                {
                    if (c == '\n')
                    {
                        if (pending.Length > 0 && pending[^1] == '\r')
                        {
                            pending.Length--;
                        }

                        text.Append(pending.Append('\n'));
                        pending.Clear();
                        continue;
                    }

                    pending.Append(c);
                    if (pending.Length >= MaxPendingChars)
                    {
                        text.Append(pending);
                        pending.Clear();
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // The pipe was closed after the grace period.
        }

        if (pending.Length > 0)
        {
            text.Append(pending.Append('\n'));
        }
    }

    private sealed class CappedText
    {
        private readonly object _lock = new();
        private readonly StringBuilder _text = new();
        private readonly int _max;
        private bool _full;

        public CappedText(int max) => _max = Math.Max(0, max);

        public void Append(StringBuilder part)
        {
            lock (_lock)
            {
                if (_full)
                {
                    return;
                }

                var room = _max - _text.Length;
                if (part.Length <= room)
                {
                    _text.Append(part);
                    return;
                }

                _text.Append(part, 0, room).Append(TruncatedMark);
                _full = true;
            }
        }

        public override string ToString()
        {
            lock (_lock)
            {
                return _text.ToString();
            }
        }
    }
}
