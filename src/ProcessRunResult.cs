namespace Siphonophore.Stolon;

/// <summary>How a program run by <see cref="ProcessRunner"/> ended.</summary>
/// <param name="ExitCode">The exit code, or <c>null</c> when it did not start or its time ran out.</param>
/// <param name="TimedOut">Whether its time ran out.</param>
/// <param name="Output">What it wrote, with each line ending in a line feed.</param>
/// <param name="Error">What it wrote as errors when <see cref="ProcessRunOptions.SeparateError"/> is on, otherwise empty.</param>
/// <param name="StartError">Why it did not start, or <c>null</c> when it did.</param>
public sealed record ProcessRunResult(int? ExitCode, bool TimedOut, string Output, string Error, string? StartError)
{
    /// <summary>Gets a value indicating whether it ran to its end and reported success.</summary>
    public bool Ok => ExitCode == 0;
}
