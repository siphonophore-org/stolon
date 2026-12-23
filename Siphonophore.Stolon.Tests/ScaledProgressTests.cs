using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Siphonophore.Stolon.Tests;

/// <summary>Verifies that <see cref="ScaledProgress"/> reports in order and within its share.</summary>
public class ScaledProgressTests
{
    /// <summary>
    /// A step's progress lands in its share of the whole.
    /// True: the bar moves from the start of the share to its end.
    /// False: the bar would jump, leave its share, or move back.
    /// </summary>
    [Fact]
    public void Report_MapsOntoTheShare_AndNeverGoesBack()
    {
        var seen = new List<double>();
        var progress = new ScaledProgress(seen.Add, 20, 50);

        foreach (var value in new[] { 0, 50, 40, double.NaN, 100, 150 })
        {
            progress.Report(value);
        }

        Assert.Equal([20, 45, 70, 70], seen);
        Assert.Throws<ArgumentNullException>(() => new ScaledProgress((IProgress<double>)null!));
    }

    /// <summary>
    /// Reports from many threads arrive in order.
    /// True: each value is at least the one before it.
    /// False: a late report would move the bar back.
    /// </summary>
    [Fact]
    public void Report_FromManyThreads_StaysInOrder()
    {
        var seen = new List<double>();
        var progress = new ScaledProgress(seen.Add);

        Parallel.For(0, 1001, i => progress.Report(i / 10.0));

        Assert.Equal(seen.Order(), seen);
        Assert.Equal(100, seen[^1]);
    }
}
