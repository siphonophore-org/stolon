using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Session;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Siphonophore.Stolon.Tests;

/// <summary>Verifies that <see cref="NotifyHeldWatcher"/> never works on the thread that raises Jellyfin's event.</summary>
public class NotifyHeldWatcherTests
{
    /// <summary>
    /// The event returns while the store is still busy, and the work goes on behind it.
    /// True: a device signs in at once, whatever the store does.
    /// False: a slow disk would hold up everyone signing in.
    /// </summary>
    [Fact]
    public async Task SessionStarted_ReturnsBeforeTheStoreIsRead()
    {
        var sessions = Substitute.For<ISessionManager>();
        var user = Guid.NewGuid();
        var session = new SessionInfo(sessions, NullLogger.Instance) { Id = "one", UserId = user, LastActivityDate = DateTime.UtcNow };
        session.Capabilities = new MediaBrowser.Model.Session.ClientCapabilities
        {
            SupportedCommands = [MediaBrowser.Model.Session.GeneralCommandType.DisplayMessage]
        };
        session.SessionControllers = [new OpenController()];
        sessions.Sessions.Returns([session]);
        using var store = new SlowStore();
        var notifier = new StolonNotifier(Substitute.For<IHttpClientFactory>(), sessions, NullLogger<StolonNotifier>.Instance, heldStore: store);
        using var watcher = new NotifyHeldWatcher(sessions, notifier, NullLogger<NotifyHeldWatcher>.Instance);
        await watcher.StartAsync(CancellationToken.None);

        var raised = Task.Run(() => sessions.SessionStarted += Raise.EventWith(new SessionEventArgs { SessionInfo = session }));
        await raised.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(await store.Entered.WaitAsync(TimeSpan.FromSeconds(10)));
        store.Go.Set();

        await watcher.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(watcher.ExecuteTask!.IsCompletedSuccessfully);
    }

    private sealed class OpenController : ISessionController
    {
        public bool IsSessionActive => true;

        public bool SupportsMediaControl => true;

        public Task SendMessage<T>(MediaBrowser.Model.Session.SessionMessageType name, Guid messageId, T data, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class SlowStore : INotifyHeldStore, IDisposable
    {
        public SemaphoreSlim Entered { get; } = new(0);

        public ManualResetEventSlim Go { get; } = new();

        public void Hold(NotifyHeldMessage message)
        {
        }

        public IReadOnlyList<NotifyHeldMessage> Take(Guid userId)
        {
            Entered.Release();
            Go.Wait(TimeSpan.FromSeconds(20));
            return [];
        }

        public bool IsStillDue(NotifyHeldMessage message) => true;

        public void Dispose()
        {
            Entered.Dispose();
            Go.Dispose();
        }
    }
}
