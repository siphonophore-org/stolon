using System;
using Xunit;

namespace Siphonophore.Stolon.Tests;

/// <summary>Verifies that <see cref="SlidingWindowLimiter{TKey}"/> holds each caller to its limit.</summary>
public class SlidingWindowLimiterTests
{
    private readonly FakeTimeProvider _time = new();

    /// <summary>
    /// Calls past the limit are refused until the oldest counted one leaves the window.
    /// True: refused calls do not extend the wait, and the wait is reported.
    /// False: a caller that keeps trying would never get back in.
    /// </summary>
    [Fact]
    public void TryAcquire_PastTheLimit_RefusesUntilTheWindowMoves()
    {
        var limiter = new SlidingWindowLimiter<string>(2, TimeSpan.FromSeconds(60), time: _time);

        Assert.True(limiter.TryAcquire("a"));
        _time.Advance(TimeSpan.FromSeconds(30));
        Assert.True(limiter.TryAcquire("a"));
        Assert.False(limiter.TryAcquire("a"));
        Assert.Equal(30, limiter.RetryAfterSeconds("a"));
        Assert.True(limiter.TryAcquire("b"));
        Assert.True(limiter.TryAcquire("a", 3));

        _time.Advance(TimeSpan.FromSeconds(30));
        Assert.False(limiter.TryAcquire("a"));
        _time.Advance(TimeSpan.FromSeconds(30));
        Assert.True(limiter.TryAcquire("a"));
        Assert.Equal(1, limiter.RetryAfterSeconds("nobody"));
    }

    /// <summary>
    /// Callers are forgotten once idle for a window, and the longest idle one goes first when full.
    /// True: a flood of addresses cannot fill the memory.
    /// False: every address ever seen would be kept.
    /// </summary>
    [Fact]
    public void TryAcquire_ForgetsIdleCallers()
    {
        var limiter = new SlidingWindowLimiter<int>(1, TimeSpan.FromSeconds(60), 2, _time);
        limiter.TryAcquire(1);
        limiter.TryAcquire(2);
        limiter.TryAcquire(1);
        limiter.TryAcquire(3);

        Assert.Equal(2, limiter.Tracked);
        Assert.False(limiter.TryAcquire(1));
        _time.Advance(TimeSpan.FromSeconds(60));
        Assert.True(limiter.TryAcquire(4));
        Assert.Equal(1, limiter.Tracked);
        limiter.Clear();
        Assert.Equal(0, limiter.Tracked);
    }
}
