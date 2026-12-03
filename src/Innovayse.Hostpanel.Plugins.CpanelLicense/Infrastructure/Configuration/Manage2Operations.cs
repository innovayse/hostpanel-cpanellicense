namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure.Configuration;

/// <summary>
/// The labels of the calls, used in log lines and exception messages. They are fixed words, never platform text.
/// </summary>
internal static class Manage2Operations
{
    /// <summary>
    /// Adding a licence.
    /// </summary>
    public const string AddLicence = "add licence";

    /// <summary>
    /// Reading a licence by its id.
    /// </summary>
    public const string GetLicence = "get licence";

    /// <summary>
    /// Looking licences up by IP address.
    /// </summary>
    public const string FindLicences = "find licences";

    /// <summary>
    /// Expiring a licence.
    /// </summary>
    public const string ExpireLicence = "expire licence";

    /// <summary>
    /// Changing the IP address of a licence.
    /// </summary>
    public const string TransferLicence = "transfer licence";

    /// <summary>
    /// Listing the packages.
    /// </summary>
    public const string ListPackages = "list packages";

    /// <summary>
    /// Listing the groups.
    /// </summary>
    public const string ListGroups = "list groups";
}
