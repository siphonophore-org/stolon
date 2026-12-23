using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Siphonophore.Stolon;

/// <summary>
/// A thread safe map that forgets each entry after a lifetime and never holds more than its capacity.
/// </summary>
/// <remarks>
/// Entries are kept in the order they were last set, so dropping the expired and the oldest costs only as much as is dropped, whatever the map holds.
/// A full map drops its oldest entry to take a new one. An expired entry is never returned, even before it is dropped.
/// </remarks>
/// <typeparam name="TKey">What an entry is kept under.</typeparam>
/// <typeparam name="TValue">What is kept.</typeparam>
public sealed class ExpiringMap<TKey, TValue>
    where TKey : notnull
{
    private readonly object _lock = new();
    private readonly Dictionary<TKey, LinkedListNode<Entry>> _entries;
    private readonly LinkedList<Entry> _order = new();
    private readonly TimeSpan _lifetime;
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpiringMap{TKey, TValue}"/> class.
    /// </summary>
    /// <param name="capacity">The most entries kept at once.</param>
    /// <param name="lifetime">How long an entry is kept after it was last set.</param>
    /// <param name="time">The clock, or <c>null</c> for the system clock.</param>
    /// <param name="comparer">How keys are compared, or <c>null</c> for the default.</param>
    public ExpiringMap(int capacity, TimeSpan lifetime, TimeProvider? time = null, IEqualityComparer<TKey>? comparer = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);
        Capacity = capacity;
        _lifetime = lifetime;
        _time = time ?? TimeProvider.System;
        _entries = new Dictionary<TKey, LinkedListNode<Entry>>(comparer);
    }

    /// <summary>Gets the most entries kept at once.</summary>
    public int Capacity { get; }

    /// <summary>Gets the number of entries held. One with a shorter lifetime of its own counts until the ones set before it have expired.</summary>
    public int Count
    {
        get
        {
            lock (_lock)
            {
                DropExpired(_time.GetUtcNow());
                return _entries.Count;
            }
        }
    }

    /// <summary>
    /// Keeps a value under a key, replacing the one there and starting its lifetime again.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <param name="lifetime">How long to keep this entry, or <c>null</c> for the map's lifetime.</param>
    public void Set(TKey key, TValue value, TimeSpan? lifetime = null)
    {
        lock (_lock)
        {
            Put(key, value, lifetime, _time.GetUtcNow());
        }
    }

    /// <summary>
    /// Keeps a value only when the key has none, for marking something as seen once.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <returns><c>true</c> when it was added, or <c>false</c> when the key already has a value.</returns>
    public bool TryAdd(TKey key, TValue value)
    {
        lock (_lock)
        {
            var now = _time.GetUtcNow();
            if (Find(key, now) is not null)
            {
                return false;
            }

            Put(key, value, null, now);
            return true;
        }
    }

    /// <summary>
    /// Reads the value kept under a key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value, or the default when there is none.</param>
    /// <returns><c>true</c> when the key has a value that has not expired.</returns>
    public bool TryGet(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        lock (_lock)
        {
            var entry = Find(key, _time.GetUtcNow());
            value = entry is null ? default : entry.Value;
            return entry is not null;
        }
    }

    /// <summary>Checks whether a key has a value that has not expired.</summary>
    /// <param name="key">The key.</param>
    /// <returns><c>true</c> when it has.</returns>
    public bool Contains(TKey key) => TryGet(key, out _);

    /// <summary>
    /// Changes the value under a key in one step, so two callers cannot both change the same earlier value. The lifetime starts again.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="change">Gives the new value from whether there is one and what it is. It runs under the map's lock, so it must be short.</param>
    /// <returns>The new value.</returns>
    public TValue Update(TKey key, Func<bool, TValue?, TValue> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        lock (_lock)
        {
            var now = _time.GetUtcNow();
            var entry = Find(key, now);
            var value = change(entry is not null, entry is null ? default : entry.Value);
            Put(key, value, null, now);
            return value;
        }
    }

    /// <summary>Forgets a key.</summary>
    /// <param name="key">The key.</param>
    /// <returns><c>true</c> when it had a value that had not expired.</returns>
    public bool Remove(TKey key)
    {
        lock (_lock)
        {
            var live = Find(key, _time.GetUtcNow()) is not null;
            Drop(key);
            return live;
        }
    }

    /// <summary>Forgets every entry a test picks.</summary>
    /// <param name="match">Says whether to forget an entry. It runs under the map's lock.</param>
    /// <returns>How many were forgotten.</returns>
    public int RemoveWhere(Func<TKey, TValue, bool> match)
    {
        ArgumentNullException.ThrowIfNull(match);
        lock (_lock)
        {
            var removed = 0;
            for (var node = _order.First; node is not null;)
            {
                var next = node.Next;
                if (match(node.Value.Key, node.Value.Value))
                {
                    Drop(node.Value.Key);
                    removed++;
                }

                node = next;
            }

            return removed;
        }
    }

    /// <summary>Copies the entries that have not expired, the one set longest ago first.</summary>
    /// <returns>The copy, which later changes do not touch.</returns>
    public IReadOnlyList<KeyValuePair<TKey, TValue>> Snapshot()
    {
        lock (_lock)
        {
            var now = _time.GetUtcNow();
            var copy = new List<KeyValuePair<TKey, TValue>>(_entries.Count);
            foreach (var entry in _order)
            {
                if (entry.ExpiresAt > now)
                {
                    copy.Add(new KeyValuePair<TKey, TValue>(entry.Key, entry.Value));
                }
            }

            return copy;
        }
    }

    /// <summary>Forgets every entry.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _entries.Clear();
            _order.Clear();
        }
    }

    private Entry? Find(TKey key, DateTimeOffset now)
        => _entries.TryGetValue(key, out var node) && node.Value.ExpiresAt > now ? node.Value : null;

    private void Put(TKey key, TValue value, TimeSpan? lifetime, DateTimeOffset now)
    {
        Drop(key);
        DropExpired(now);
        while (_entries.Count >= Capacity)
        {
            Drop(_order.First!.Value.Key);
        }

        _entries[key] = _order.AddLast(new Entry(key, value, now + (lifetime ?? _lifetime)));
    }

    private void Drop(TKey key)
    {
        if (_entries.Remove(key, out var node))
        {
            _order.Remove(node);
        }
    }

    private void DropExpired(DateTimeOffset now)
    {
        while (_order.First is { } oldest && oldest.Value.ExpiresAt <= now)
        {
            Drop(oldest.Value.Key);
        }
    }

    private sealed record Entry(TKey Key, TValue Value, DateTimeOffset ExpiresAt);
}
