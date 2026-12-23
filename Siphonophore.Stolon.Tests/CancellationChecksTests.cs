using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Siphonophore.Stolon.Tests;

/// <summary>Verifies that <see cref="CancellationChecks"/> tells a timeout from a caller that gave up.</summary>
public class CancellationChecksTests
{
    /// <summary>
    /// The same exception is a timeout while the caller waits, and a cancellation once it stopped.
    /// True: a slow server is a failure and a stopped task is not.
    /// False: a timeout would end a whole run, or a stop would be recorded as an error.
    /// </summary>
    [Fact]
    public async Task Checks_ReadTheCallersToken()
    {
        using var source = new CancellationTokenSource();
        var cancelled = new TaskCanceledException();

        Assert.True(cancelled.IsTimeout(source.Token));
        Assert.True(cancelled.IsUnreachable(source.Token));
        Assert.False(cancelled.IsCancelledBy(source.Token));
        await source.CancelAsync();
        Assert.False(cancelled.IsTimeout(source.Token));
        Assert.False(cancelled.IsUnreachable(source.Token));
        Assert.True(cancelled.IsCancelledBy(source.Token));
        Assert.False(new InvalidOperationException().IsCancelledBy(source.Token));
        Assert.True(new HttpRequestException().IsUnreachable(CancellationToken.None));
        Assert.True(new TimeoutException().IsUnreachable(CancellationToken.None));
        Assert.False(new InvalidOperationException().IsUnreachable(CancellationToken.None));
    }
}
