using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Siphonophore.Stolon.Tests;

/// <summary>Verifies that <see cref="StolonWorker"/> runs on time and when woken, never twice at once, and survives a failed run.</summary>
public class StolonWorkerTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private sealed class Worker : StolonWorker
    {
        private readonly TimeSpan? _interval;

        public Worker(TimeSpan? interval, TimeProvider? time = null)
            : base(NullLogger.Instance, time) => _interval = interval;

        public SemaphoreSlim Started { get; } = new(0);

        public SemaphoreSlim Finish { get; } = new(0);

        public Exception? Failure { get; set; }

        public int Runs { get; private set; }

        protected override TimeSpan? Interval => _interval;

        protected override async Task RunOnceAsync(CancellationToken cancellationToken)
        {
            Runs++;
            Started.Release();
            await Finish.WaitAsync(cancellationToken);
            if (Failure is not null)
            {
                throw Failure;
            }
        }
    }

    /// <summary>
    /// Any number of wakes during a run lead to one more run.
    /// True: a burst of changes costs one run that sees them all.
    /// False: a wake would be lost, or each would cost a run.
    /// </summary>
    [Fact]
    public async Task Wake_DuringARun_RunsOnceMore()
    {
        using var worker = new Worker(null);
        await worker.StartAsync(CancellationToken.None);
        Assert.False(await worker.Started.WaitAsync(50));

        worker.Wake();
        Assert.True(await worker.Started.WaitAsync(Patience));
        for (var i = 0; i < 100; i++)
        {
            worker.Wake();
        }

        worker.Finish.Release();
        Assert.True(await worker.Started.WaitAsync(Patience));
        worker.Finish.Release();
        Assert.False(await worker.Started.WaitAsync(100));

        await worker.StopAsync(CancellationToken.None);
        Assert.Equal(2, worker.Runs);
    }

    /// <summary>
    /// A worker with an interval runs each time it passes, also after a run that failed.
    /// True: one bad run does not end the loop.
    /// False: an error would stop the worker, or the whole server.
    /// </summary>
    [Fact]
    public async Task Interval_KeepsRunningAfterAFailure()
    {
        var time = new FakeTimeProvider();
        using var worker = new Worker(TimeSpan.FromMinutes(5), time) { Failure = new InvalidOperationException("bad run") };
        await worker.StartAsync(CancellationToken.None);
        for (var i = 0; i < 3; i++)
        {
            Assert.True(SpinWait.SpinUntil(() => time.ActiveTimers > 0, Patience));
            time.Advance(TimeSpan.FromMinutes(5));
            Assert.True(await worker.Started.WaitAsync(Patience));
            worker.Finish.Release();
        }

        await worker.StopAsync(CancellationToken.None);
        Assert.Equal(3, worker.Runs);
        Assert.True(worker.ExecuteTask!.IsCompletedSuccessfully);
    }

    /// <summary>
    /// Stopping ends a run through its token.
    /// True: the server shuts down at once and without an error.
    /// False: shutdown would wait for the run.
    /// </summary>
    [Fact]
    public async Task StopAsync_EndsARunningRun()
    {
        using var worker = new Worker(TimeSpan.Zero);
        await worker.StartAsync(CancellationToken.None);
        Assert.True(await worker.Started.WaitAsync(Patience));

        await worker.StopAsync(CancellationToken.None).WaitAsync(Patience);

        Assert.True(worker.ExecuteTask!.IsCompletedSuccessfully);
    }
}
