namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure.Configuration;

/// <summary>
/// The parameter names and fixed values of the Manage2 functions the plugin uses.
/// </summary>
internal static class Manage2Query
{
    /// <summary>
    /// The output format parameter.
    /// </summary>
    public const string Output = "output";

    /// <summary>
    /// The value of <see cref="Output"/> that asks for JSON.
    /// </summary>
    public const string OutputJson = "json";

    /// <summary>
    /// The IP address of a licence.
    /// </summary>
    public const string Ip = "ip";

    /// <summary>
    /// The package id.
    /// </summary>
    public const string PackageId = "packageid";

    /// <summary>
    /// The group id.
    /// </summary>
    public const string GroupId = "groupid";

    /// <summary>
    /// Whether to forcibly add the licence to an IP address.
    /// </summary>
    public const string Force = "force";

    /// <summary>
    /// Whether to only show fees and errors without acting.
    /// </summary>
    public const string DryRun = "dryrun";

    /// <summary>
    /// The external notes of a licence.
    /// </summary>
    public const string ExternalNotes = "external_notes";

    /// <summary>
    /// Whether a lookup returns every licence of an IP address.
    /// </summary>
    public const string All = "all";

    /// <summary>
    /// The licence id (the Manage2 spelling is <c>liscid</c>).
    /// </summary>
    public const string LicenceId = "liscid";

    /// <summary>
    /// Whether the licence list holds the expired licences.
    /// </summary>
    public const string Expired = "expired";

    /// <summary>
    /// The reason of an expiry.
    /// </summary>
    public const string Reason = "reason";

    /// <summary>
    /// The expiry reason code.
    /// </summary>
    public const string ExpireCode = "expcode";

    /// <summary>
    /// The current IP address of a licence that is moved.
    /// </summary>
    public const string OldIp = "oldip";

    /// <summary>
    /// The new IP address of a licence that is moved.
    /// </summary>
    public const string NewIp = "newip";

    /// <summary>
    /// The flag, without a value, that adds the detail of every package or group.
    /// </summary>
    public const string Expand = "expand";

    /// <summary>
    /// The value that switches a Manage2 flag on.
    /// </summary>
    public const string On = "1";

    /// <summary>
    /// The value that switches a Manage2 flag off.
    /// </summary>
    public const string Off = "0";

    /// <summary>
    /// The expiry code for an ordinary cancellation.
    /// </summary>
    public const string ExpireCodeNormal = "normal";

    /// <summary>
    /// The reason sent with every expiry. It is fixed, so no client text ever reaches the vendor.
    /// </summary>
    public const string ExpireReason = "Normal Cancellation - No Security Risk.";
}
