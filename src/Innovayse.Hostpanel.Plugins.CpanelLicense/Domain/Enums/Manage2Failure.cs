namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;

/// <summary>
/// A clear, final answer of Manage2 that is not a success. Nothing else is decided from an answer: the vendor's own
/// sentences are never read. The values start at 1 and are never renumbered.
/// </summary>
public enum Manage2Failure
{
    /// <summary>
    /// The credentials were refused (HTTP 401 or 403), for example a wrong password or a calling address that is not
    /// listed as an access address in Manage2.
    /// </summary>
    AccessDenied = 1,

    /// <summary>
    /// The call was understood and not carried out: the reply says <c>status</c> 0. The reason is not read, so the
    /// caller finds out why by reading the state it can see.
    /// </summary>
    Rejected = 2,
}
