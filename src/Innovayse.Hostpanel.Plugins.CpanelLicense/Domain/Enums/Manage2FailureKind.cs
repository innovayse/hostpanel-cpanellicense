namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;

/// <summary>
/// Why an operation on Manage2 ended with an unknown outcome and was thrown as a
/// <see cref="Exceptions.Manage2ApiException"/>. A caller decides what to do from the kind, never from the message. The
/// values start at 1 and are never renumbered.
/// </summary>
public enum Manage2FailureKind
{
    /// <summary>
    /// An answer the plugin cannot act on: a client error that is not a refusal of the credentials, a redirect, a body
    /// that is not the JSON the plugin asked for or is too large, an answer from another host, or data that does not fit
    /// the documented shape.
    /// </summary>
    Unexpected = 1,

    /// <summary>
    /// The platform answered HTTP 429: the account is calling too often.
    /// </summary>
    RateLimited = 2,

    /// <summary>
    /// The platform answered HTTP 500 or above.
    /// </summary>
    ServerError = 3,

    /// <summary>
    /// The platform could not be reached or the connection broke before the answer was complete.
    /// </summary>
    Unreachable = 4,

    /// <summary>
    /// The platform did not answer within the deadline of one call.
    /// </summary>
    TimedOut = 5,
}
