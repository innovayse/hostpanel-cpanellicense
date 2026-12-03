namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure.Configuration;

/// <summary>
/// The scripts of the Manage2 API the plugin calls, each the path of one documented function below the host.
/// </summary>
internal static class Manage2Paths
{
    /// <summary>
    /// Add a licence (the Manage2 "Add Licenses" function).
    /// </summary>
    public const string AddLicence = "XMLlicenseAdd.cgi";

    /// <summary>
    /// List the licences of the account (the "List License Information" function).
    /// </summary>
    public const string LicenceInfo = "XMLlicenseInfo.cgi";

    /// <summary>
    /// Look licences up by IP address (the "Raw Lookup" function).
    /// </summary>
    public const string RawLookup = "XMLRawlookup.cgi";

    /// <summary>
    /// Expire a licence (the "Expire Licenses" function).
    /// </summary>
    public const string ExpireLicence = "XMLlicenseExpire.cgi";

    /// <summary>
    /// Change the IP address of a licence (the "Change a License IP Address" function).
    /// </summary>
    public const string Transfer = "XMLtransfer.cgi";

    /// <summary>
    /// List the packages of the account (the "List Package Information" function).
    /// </summary>
    public const string PackageInfo = "XMLpackageInfo.cgi";

    /// <summary>
    /// List the groups of the account (the "Display Groups" function).
    /// </summary>
    public const string GroupInfo = "XMLgroupInfo.cgi";
}
