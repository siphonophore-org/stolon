using System;
using System.Collections.Generic;

namespace Siphonophore.Stolon;

/// <summary>
/// Limits how often each caller may do something within a sliding window, such as calls to an anonymous endpoint per client.
/// </summary>
/// <remarks>
/// A refused call is not counted, so a caller that keeps trying is let back in once its oldest counted call leaves the window.
/// Callers are kept in the order they last called. Past the capacity the one that called longest ago is forgotten, so the memory it takes has a limit.
/// Counts live in memory and start over with the process.
/// </remarks>
/// <typeparam name="TKey">What a caller is told apart by.</typeparam>
public sealed class SlidingWindowLimiter<TKey>
    where TKey : notnull
{
    private readonly object _lock = new();
    private readonly Dictionary<TKey, Caller> _callers;
    private readonly LinkedList<TKey> _order = new();
    private readonly int _limit;
    private readonly TimeSpan _window;
    private readonly int _capacity;
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes a new instance of the <see cref="SlidingWindowLimiter{TKey}"/> class.
    /// </summary>
    /// <param name="limit">The calls one caller may make within the window.</param>
    /// <param name="window">How long a call counts.</param>
    /// <param name="capacity">The most callers tracked at once. 10000 by default.</param>
    /// <param name="time">The clock, or <c>null</c> for the system clock.</param>
    /// <param name="comparer">How callers are compared, or <c>null</c> for the default.</param>
    public SlidingWindowLimiter(int limit, TimeSpan window, int capacity = 10_000, TimeProvider? time = null, IEqualityComparer<TKey>? comparer = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(window, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _limit = limit;
        _window = window;
        _capacity = capacity;
        _time = time ?? TimeProvider.System;
        _callers = new Dictionary<TKey, Caller>(comparer);
    }

    /// <summary>Gets the number of callers tracked.</summary>
    public int Tracked
    {
        get
        {
            lock (_lock)
            {
                return _callers.Count;
            }
        }
    }

    /// <summary>
    /// Counts a call and says whether it is within the limit.
    /// </summary>
    /// <param name="key">The caller.</param>
    /// <param name="limit">The limit for this call, or <c>null</c> for the limiter's own.</param>
    /// <returns><c>true</c> when the call may go ahead.</returns>
    public bool TryAcquire(TKey key, int? limit = null)
    {
        lock (_lock)
        {
            var now = _time.GetUtcNow();
            var cutoff = now - _window;
            while (_order.First is { } oldest && _callers[oldest.Value].LastCall <= cutoff)
            {
                Forget(oldest.Value);
            }

            if (_callers.TryGetValue(key, out var caller))
            {
                _order.Remove(caller.Node);
            }
            else
            {
                while (_callers.Count >= _capacity)
                {
                    Forget(_order.First!.Value);
                }

                caller = new Caller(new LinkedListNode<TKey>(key));
                _callers[key] = caller;
            }

            caller.LastCall = now;
            _order.AddLast(caller.Node);
            while (caller.Counted.Count > 0 && caller.Counted.Peek() <= cutoff)
            {
                caller.Counted.Dequeue();
            }

            if (caller.Counted.Count >= (limit ?? _limit))
            {
                return false;
            }

            caller.Counted.Enqueue(now);
            return true;
        }
    }

    /// <summary>
    /// Gives how long a refused caller has to wait, for a Retry-After header.
    /// </summary>
    /// <param name="key">The caller.</param>
    /// <returns>Whole seconds, at least one.</returns>
    public int RetryAfterSeconds(TKey key)
    {
        lock (_lock)
        {
            return _callers.TryGetValue(key, out var caller) && caller.Counted.TryPeek(out var first)
                ? Math.Max(1, (int)Math.Ceiling((first + _window - _time.GetUtcNow()).TotalSeconds))
                : 1;
        }
    }

    /// <summary>Forgets every caller.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _callers.Clear();
            _order.Clear();
        }
    }

    private void Forget(TKey key)
    {
        if (_callers.Remove(key, out var caller))
        {
            _order.Remove(caller.Node);
        }
    }

    private sealed class Caller
    {
        public Caller(LinkedListNode<TKey> node) => Node = node;

        public LinkedListNode<TKey> Node { get; }

        public Queue<DateTimeOffset> Counted { get; } = new();

        public DateTimeOffset LastCall { get; set; }
    }
}
