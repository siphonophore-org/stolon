using System;
using System.Net.Http;
using System.Threading;

namespace Siphonophore.Stolon;

/// <summary>
/// Tells a caller that gave up from a server that was too slow. Both throw an <see cref="OperationCanceledException"/>.
/// </summary>
/// <remarks>An <see cref="HttpClient"/> that times out cancels its own request, so a catch of <see cref="HttpRequestException"/> alone lets every timeout through.</remarks>
public static class CancellationChecks
{
    /// <summary>
    /// Checks whether an exception is the caller's own cancellation, which should end the work and is not a failure.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <returns><c>true</c> when the caller cancelled.</returns>
    public static bool IsCancelledBy(this Exception exception, CancellationToken cancellationToken)
        => exception is OperationCanceledException && cancellationToken.IsCancellationRequested;

    /// <summary>
    /// Checks whether an exception is a time limit running out while the caller still waits.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <returns><c>true</c> for a timeout.</returns>
    public static bool IsTimeout(this Exception exception, CancellationToken cancellationToken)
        => exception is TimeoutException || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    /// <summary>
    /// Checks whether an exception means another server could not be reached or stopped answering. That is a failed request, a dropped connection, or a timeout.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <returns><c>true</c> when the other server is at fault, and <c>false</c> when the caller cancelled.</returns>
    public static bool IsUnreachable(this Exception exception, CancellationToken cancellationToken)
        => exception is HttpRequestException or HttpIOException or System.Net.Sockets.SocketException || exception.IsTimeout(cancellationToken);
}
