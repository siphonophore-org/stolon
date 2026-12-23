using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Siphonophore.Stolon;

/// <summary>
/// Runs one piece of work per key at a time, and gives everyone who asks for the key meanwhile the same answer.
/// </summary>
/// <remarks>
/// The answer is not kept. Once the work ends, the next ask for its key runs it again. A failure reaches everyone who was waiting.
/// A caller that is cancelled stops waiting, and the work goes on for the others and for whatever it stores.
/// Give the work its own time limit, and pass a lifetime token so it stops with its owner.
/// </remarks>
/// <typeparam name="TKey">What the work is told apart by.</typeparam>
/// <typeparam name="TValue">What the work gives.</typeparam>
public sealed class SingleFlight<TKey, TValue>
    where TKey : notnull
{
    private readonly ConcurrentDictionary<TKey, Lazy<Task<TValue>>> _running;
    private readonly CancellationToken _lifetime;

    /// <summary>
    /// Initializes a new instance of the <see cref="SingleFlight{TKey, TValue}"/> class.
    /// </summary>
    /// <param name="comparer">How keys are compared, or <c>null</c> for the default.</param>
    /// <param name="lifetime">The token handed to the work, cancelled when its owner stops.</param>
    public SingleFlight(IEqualityComparer<TKey>? comparer = null, CancellationToken lifetime = default)
    {
        _running = new ConcurrentDictionary<TKey, Lazy<Task<TValue>>>(comparer);
        _lifetime = lifetime;
    }

    /// <summary>Gets the number of keys whose work is running.</summary>
    public int Running => _running.Count;

    /// <summary>
    /// Waits for the work running under a key, or starts it.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="work">The work. It receives the lifetime token, not the caller's.</param>
    /// <param name="cancellationToken">Stops this caller's wait, not the work.</param>
    /// <returns>The answer.</returns>
    public Task<TValue> RunAsync(TKey key, Func<CancellationToken, Task<TValue>> work, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        return _running.GetOrAdd(key, k => new Lazy<Task<TValue>>(() => RunAndForgetAsync(k, work))).Value.WaitAsync(cancellationToken);
    }

    private async Task<TValue> RunAndForgetAsync(TKey key, Func<CancellationToken, Task<TValue>> work)
    {
        try
        {
            return await work(_lifetime).ConfigureAwait(false);
        }
        finally
        {
            _running.TryRemove(key, out _);
        }
    }
}
