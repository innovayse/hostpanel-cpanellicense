namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

/// <summary>
/// Where the Manage2 API answers. The API has one address; the plugin sends the reseller credentials nowhere else.
/// </summary>
public static class Manage2ConnectionDefaults
{
    /// <summary>
    /// The host name of the Manage2 API.
    /// </summary>
    public const string Host = "manage2.cpanel.net";

    /// <summary>
    /// The HTTPS port of the Manage2 API.
    /// </summary>
    public const int Port = 443;
}
