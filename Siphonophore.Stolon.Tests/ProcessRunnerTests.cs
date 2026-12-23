using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Siphonophore.Stolon.Tests;

/// <summary>Verifies that <see cref="ProcessRunner"/> collects output and holds a program to its limits. The programs are shell scripts, so Windows skips these.</summary>
public class ProcessRunnerTests
{
    private static ProcessStartInfo Shell(string script)
        => new("/bin/sh") { ArgumentList = { "-c", script } };

    private static Task<ProcessRunResult> RunAsync(string script, ProcessRunOptions? options = null)
        => ProcessRunner.RunAsync(Shell(script), options, CancellationToken.None);

    /// <summary>
    /// The exit code, both outputs, and the input arrive.
    /// True: a caller sees all a program said.
    /// False: a failure would look like success, or its reason would be lost.
    /// </summary>
    [Fact]
    public async Task RunAsync_CollectsWhatTheProgramSaid()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var result = await RunAsync("cat; echo bad >&2; printf end; exit 3", new ProcessRunOptions { Input = "in\r\n", SeparateError = true });

        Assert.Equal((3, false, false), (result.ExitCode, result.Ok, result.TimedOut));
        Assert.Equal("in\nend\n", result.Output);
        Assert.Equal("bad\n", result.Error);
        Assert.Contains("bad", (await RunAsync("echo bad >&2")).Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// A program that does not exist is a result.
    /// True: the caller can say what is missing.
    /// False: it would have to catch what each system throws.
    /// </summary>
    [Fact]
    public async Task RunAsync_MissingProgram_SaysSo()
    {
        var result = await ProcessRunner.RunAsync(new ProcessStartInfo("/no/such/program"), null, CancellationToken.None);

        Assert.Null(result.ExitCode);
        Assert.NotNull(result.StartError);
    }

    /// <summary>
    /// Output without a line break is cut at the limit while the program still runs to its end.
    /// True: a runaway program cannot fill the memory.
    /// False: the whole output would be held, or the program would hang on a full pipe.
    /// </summary>
    [Fact]
    public async Task RunAsync_EndlessLine_IsCut()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var result = await RunAsync("head -c 5000000 /dev/zero | tr '\\0' 'x'", new ProcessRunOptions { MaxOutputChars = 1000 });

        Assert.True(result.Ok);
        Assert.Equal(1000 + ProcessRunner.TruncatedMark.Length, result.Output.Length);
        Assert.EndsWith(ProcessRunner.TruncatedMark, result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// A program past its time is stopped, and what it said so far is kept.
    /// True: the caller waits no longer than it asked.
    /// False: a hung program would hold it forever.
    /// </summary>
    [Fact]
    public async Task RunAsync_PastItsTime_IsStopped()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var watch = Stopwatch.StartNew();
        var result = await RunAsync("echo started; sleep 60", new ProcessRunOptions { Timeout = TimeSpan.FromSeconds(1) });

        Assert.True(result.TimedOut);
        Assert.Null(result.ExitCode);
        Assert.Equal("started\n", result.Output);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20));
    }

    /// <summary>
    /// With killing off, the call returns and the program finishes its work.
    /// True: a disk is never left half formatted.
    /// False: a timeout or a cancelled request would stop it halfway.
    /// </summary>
    [Fact]
    public async Task RunAsync_WithKillingOff_LetsTheProgramFinish()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var done = Path.Join(Path.GetTempPath(), "stolon-run-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
            var start = Shell("sleep 1; echo more; echo ok > \"$0\"");
            start.ArgumentList.Add(done);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ProcessRunner.RunAsync(start, new ProcessRunOptions { KillOnStop = false }, source.Token));

            Assert.False(File.Exists(done));
            for (var i = 0; i < 100 && !File.Exists(done); i++)
            {
                await Task.Delay(100);
            }

            Assert.True(File.Exists(done));
        }
        finally
        {
            File.Delete(done);
        }
    }

    /// <summary>
    /// A program that leaves another running in the background still ends the call.
    /// True: only the grace period is waited for its open output.
    /// False: the call would last as long as the one left behind.
    /// </summary>
    [Fact]
    public async Task RunAsync_BackgroundChild_DoesNotHoldTheCall()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var watch = Stopwatch.StartNew();
        var result = await RunAsync("sleep 15 & echo hi", new ProcessRunOptions { OutputGrace = TimeSpan.FromMilliseconds(300) });

        Assert.True(result.Ok);
        Assert.Equal("hi\n", result.Output);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10));
    }
}
