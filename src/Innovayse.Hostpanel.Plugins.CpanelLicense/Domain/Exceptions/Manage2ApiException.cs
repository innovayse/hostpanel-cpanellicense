using System.Net;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Exceptions;

/// <summary>
/// An answer of Manage2 that leaves the outcome of an operation unknown: a rate limit, a server error, any client error
/// that is not a refusal of the credentials, an answer that is not the JSON the plugin asked for, an answer that is too
/// large or too slow, or a platform that cannot be reached. The host keeps the service pending and retries. The
/// <see cref="Kind"/> says which of these it was. The message names the operation, the HTTP status and a short problem,
/// and nothing else: no response body, no address, no credential and no name. The exception never carries an inner
/// exception, because the message of a transport fault holds the host and the port.
/// </summary>
public sealed class Manage2ApiException : Exception
{
    /// <summary>
    /// Initializes the exception for a problem with one call that has no single HTTP status.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="operation">The label of the call, for example <c>add licence</c>.</param>
    /// <param name="problem">What was wrong, in words that carry no platform text and no caller value.</param>
    public Manage2ApiException(Manage2FailureKind kind, string operation, string problem)
        : base($"Manage2 {operation}: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>
    /// Initializes the exception for an answer of the platform.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="operation">The label of the call, for example <c>add licence</c>.</param>
    /// <param name="httpStatus">The HTTP status the platform answered.</param>
    /// <param name="problem">
    /// What was wrong with the answer, in words that carry no platform text and no caller value.
    /// </param>
    public Manage2ApiException(Manage2FailureKind kind, string operation, HttpStatusCode httpStatus, string problem)
        : base($"Manage2 {operation} failed with HTTP {(int)httpStatus}: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>
    /// Gets why the outcome is unknown.
    /// </summary>
    public Manage2FailureKind Kind { get; }
}
