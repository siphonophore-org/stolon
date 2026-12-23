using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Siphonophore.Stolon;

/// <summary>
/// The base of a background loop that runs every so often, when it is woken, or both.
/// </summary>
/// <remarks>
/// Runs never overlap. However often <see cref="Wake"/> is called during a run, one more run follows, so a burst of changes costs one run that sees them all.
/// A run that throws is logged and the loop goes on, since a background service that fails would stop the server.
/// Stopping cancels the token and waits no longer than the host allows.
/// </remarks>
public abstract class StolonWorker : BackgroundService
{
    // The longest wait a timer accepts is about 49 days, and a longer one would stop the server.
    private static readonly TimeSpan LongestWait = TimeSpan.FromDays(40);

    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly ILogger _logger;
    private readonly TimeProvider _time;
    private Task<bool>? _woken;

    /// <summary>
    /// Initializes a new instance of the <see cref="StolonWorker"/> class.
    /// </summary>
    /// <param name="logger">The logger for a run that fails.</param>
    /// <param name="time">The clock, or <c>null</c> for the system clock.</param>
    protected StolonWorker(ILogger logger, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>
    /// Gets the wait between runs, or <c>null</c> to run only when woken. It is read again after every run.
    /// </summary>
    protected virtual TimeSpan? Interval => null;

    /// <summary>
    /// Gets the wait before the first run, or <c>null</c> to wait until woken. <see cref="Interval"/> by default.
    /// </summary>
    protected virtual TimeSpan? FirstRunAfter => Interval;

    /// <summary>
    /// Asks for a run as soon as possible. It returns at once and is safe to call from an event handler.
    /// </summary>
    public void Wake() => _wake.Writer.TryWrite(true);

    /// <summary>
    /// Does one run of the work.
    /// </summary>
    /// <param name="cancellationToken">Cancelled when the server stops.</param>
    /// <returns>A task that completes when the run is done.</returns>
    protected abstract Task RunOnceAsync(CancellationToken cancellationToken);

    /// <inheritdoc />
    protected sealed override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await WaitAsync(FirstRunAfter, stoppingToken).ConfigureAwait(false);
            while (true)
            {
                stoppingToken.ThrowIfCancellationRequested();
                try
                {
                    await RunOnceAsync(stoppingToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (!ex.IsCancelledBy(stoppingToken))
                {
                    _logger.LogError(ex, "A run of {Worker} failed, and the next one starts as usual", GetType().Name);
                }

                await WaitAsync(Interval, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    private async Task WaitAsync(TimeSpan? wait, CancellationToken stoppingToken)
    {
        // One wait on the channel is kept across timeouts, so they do not pile up in it.
        _woken ??= _wake.Reader.WaitToReadAsync(stoppingToken).AsTask();
        if (wait is { } limit)
        {
            using var done = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            var first = await Task.WhenAny(_woken, Task.Delay(limit < TimeSpan.Zero ? TimeSpan.Zero : limit > LongestWait ? LongestWait : limit, _time, done.Token)).ConfigureAwait(false);
            await done.CancelAsync().ConfigureAwait(false);
            if (first != _woken)
            {
                stoppingToken.ThrowIfCancellationRequested();
                return;
            }
        }

        await _woken.ConfigureAwait(false);
        _woken = null;
        _wake.Reader.TryRead(out _);
    }
}
