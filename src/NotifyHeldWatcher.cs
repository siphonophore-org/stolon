using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using MediaBrowser.Controller.Session;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Siphonophore.Stolon;

/// <summary>
/// Shows the Jellyfin messages <see cref="StolonNotifier"/> held for someone as soon as one of their devices that can show messages comes
/// online. A device says what it can do just after it connects, so both are watched. <see cref="ServiceCollectionExtensions.AddBaseNotifier"/>
/// registers it.
/// </summary>
/// <remarks>
/// Jellyfin raises its session events on the thread that handles the device's request, so a device is only queued there and served in the background.
/// When more than 1000 devices wait, the oldest is dropped, and its messages stay held until one of that person's devices comes online again.
/// </remarks>
public sealed class NotifyHeldWatcher : BackgroundService
{
    private const int MaxWaiting = 1000;

    private readonly Channel<(Guid UserId, string SessionId)> _online = Channel.CreateBounded<(Guid UserId, string SessionId)>(
        new BoundedChannelOptions(MaxWaiting) { FullMode = BoundedChannelFullMode.DropOldest });

    private readonly ISessionManager _sessionManager;
    private readonly StolonNotifier _notifier;
    private readonly ILogger<NotifyHeldWatcher> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="NotifyHeldWatcher"/> class.
    /// </summary>
    /// <param name="sessionManager">The session manager, whose sessions are watched.</param>
    /// <param name="notifier">The notifier, which shows the held messages.</param>
    /// <param name="logger">The logger.</param>
    public NotifyHeldWatcher(ISessionManager sessionManager, StolonNotifier notifier, ILogger<NotifyHeldWatcher> logger)
    {
        ArgumentNullException.ThrowIfNull(sessionManager);
        ArgumentNullException.ThrowIfNull(notifier);
        ArgumentNullException.ThrowIfNull(logger);
        _sessionManager = sessionManager;
        _notifier = notifier;
        _logger = logger;
    }

    /// <inheritdoc />
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        _sessionManager.SessionStarted += OnSessionChanged;
        _sessionManager.CapabilitiesChanged += OnSessionChanged;
        return base.StartAsync(cancellationToken);
    }

    /// <inheritdoc />
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _sessionManager.SessionStarted -= OnSessionChanged;
        _sessionManager.CapabilitiesChanged -= OnSessionChanged;
        return base.StopAsync(cancellationToken);
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var options = new ParallelOptions { MaxDegreeOfParallelism = StolonNotifier.MaxConcurrentSends, CancellationToken = stoppingToken };
        try
        {
            await Parallel.ForEachAsync(
                _online.Reader.ReadAllAsync(stoppingToken),
                options,
                async (device, token) => await ReleaseAsync(device.UserId, device.SessionId, token).ConfigureAwait(false)).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The server is stopping, so the held messages wait for the next start.
        }
    }

    private void OnSessionChanged(object? sender, SessionEventArgs e)
    {
        if (e?.SessionInfo is not { } session || session.UserId == Guid.Empty || !StolonNotifier.CanShowMessages(session))
        {
            return;
        }

        _online.Writer.TryWrite((session.UserId, session.Id));
    }

    // The device that came online is named, so a message meant for one device shows on it.
    private async Task ReleaseAsync(Guid userId, string sessionId, CancellationToken cancellationToken)
    {
        try
        {
            await _notifier.ReleaseHeldAsync(userId, sessionId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Could not show the messages held for {User}", userId);
        }
    }
}
