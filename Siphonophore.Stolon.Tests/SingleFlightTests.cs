using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Siphonophore.Stolon.Tests;

/// <summary>Verifies that <see cref="SingleFlight{TKey, TValue}"/> shares running work and nothing else.</summary>
public class SingleFlightTests
{
    /// <summary>
    /// Callers that ask while the work runs share it, and one that gives up leaves it running.
    /// True: one request serves everyone, whoever asked first.
    /// False: the first caller leaving would fail the others.
    /// </summary>
    [Fact]
    public async Task RunAsync_WhileRunning_SharesTheWork()
    {
        var flight = new SingleFlight<string, int>(StringComparer.OrdinalIgnoreCase);
        var gate = new TaskCompletionSource<int>();
        var calls = 0;
        using var leaving = new CancellationTokenSource();
        Task<int> Work(CancellationToken token)
        {
            Interlocked.Increment(ref calls);
            return gate.Task;
        }

        var first = flight.RunAsync("a", Work, leaving.Token);
        var second = flight.RunAsync("A", Work, CancellationToken.None);
        await leaving.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        gate.SetResult(5);

        Assert.Equal(5, await second);
        Assert.Equal(1, calls);
        Assert.Equal(0, flight.Running);
        Assert.Equal(5, await flight.RunAsync("a", Work, CancellationToken.None));
        Assert.Equal(2, calls);
    }

    /// <summary>
    /// A failure reaches the caller and is not remembered.
    /// True: the next ask tries again.
    /// False: one failure would stick to its key.
    /// </summary>
    [Fact]
    public async Task RunAsync_AfterAFailure_RunsAgain()
    {
        var flight = new SingleFlight<string, int>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => flight.RunAsync("a", _ => throw new InvalidOperationException(), CancellationToken.None));
        Assert.Equal(1, await flight.RunAsync("a", _ => Task.FromResult(1), CancellationToken.None));
    }
}
