using System;

namespace Siphonophore.Stolon;

/// <summary>
/// Maps the 0 to 100 progress of one step onto its share of a whole, and passes it on at once and in order.
/// </summary>
/// <remarks>
/// <see cref="Progress{T}"/> hands each report to the thread pool, so reports overtake each other and a bar moves backwards. This type reports on the caller's thread and drops a value below the last one.
/// </remarks>
public sealed class ScaledProgress : IProgress<double>
{
    private readonly object _lock = new();
    private readonly Action<double> _report;
    private readonly double _start;
    private readonly double _share;
    private double _last = double.NegativeInfinity;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScaledProgress"/> class.
    /// </summary>
    /// <param name="target">The progress of the whole, from 0 to 100.</param>
    /// <param name="start">Where in the whole this step begins. 0 by default.</param>
    /// <param name="share">How much of the whole this step is. 100 by default.</param>
    public ScaledProgress(IProgress<double> target, double start = 0, double share = 100)
        : this((target ?? throw new ArgumentNullException(nameof(target))).Report, start, share)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ScaledProgress"/> class that calls a method.
    /// </summary>
    /// <param name="report">Receives each value. It runs under a lock, so it must be short.</param>
    /// <param name="start">Where in the whole this step begins. 0 by default.</param>
    /// <param name="share">How much of the whole this step is. 100 by default.</param>
    public ScaledProgress(Action<double> report, double start = 0, double share = 100)
    {
        ArgumentNullException.ThrowIfNull(report);
        _report = report;
        _start = start;
        _share = share;
    }

    /// <inheritdoc />
    public void Report(double value)
    {
        if (double.IsNaN(value))
        {
            return;
        }

        lock (_lock)
        {
            if (value > _last)
            {
                _last = value;
                _report(_start + (_share * Math.Clamp(value, 0, 100) / 100));
            }
        }
    }
}
