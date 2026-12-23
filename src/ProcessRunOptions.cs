using System;
using System.Threading;

namespace Siphonophore.Stolon;

/// <summary>The limits of one <see cref="ProcessRunner"/> call.</summary>
public sealed class ProcessRunOptions
{
    /// <summary>Gets how long the program may run. <see cref="Timeout.InfiniteTimeSpan"/> sets no limit. 1 minute by default.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>Gets the text written to the program's input, or <c>null</c> to give it an empty one. An empty input keeps a program that reads it from hanging.</summary>
    public string? Input { get; init; }

    /// <summary>Gets the most characters kept of each output. The rest is read and thrown away. 65536 by default.</summary>
    public int MaxOutputChars { get; init; } = 64 * 1024;

    /// <summary>Gets a value indicating whether what the program writes as errors is kept apart in <see cref="ProcessRunResult.Error"/>. By default both go to <see cref="ProcessRunResult.Output"/> in the order they arrive.</summary>
    public bool SeparateError { get; init; }

    /// <summary>
    /// Gets a value indicating whether the program and everything it started is killed when the time runs out or the caller cancels. <c>true</c> by default.
    /// Turn it off for work that must not stop halfway, such as formatting a disk. The call returns, and the program runs on.
    /// </summary>
    public bool KillOnStop { get; init; } = true;

    /// <summary>Gets how long to wait for the last output after the program ends, since something it left running may hold the output open. 2 seconds by default.</summary>
    public TimeSpan OutputGrace { get; init; } = TimeSpan.FromSeconds(2);
}
