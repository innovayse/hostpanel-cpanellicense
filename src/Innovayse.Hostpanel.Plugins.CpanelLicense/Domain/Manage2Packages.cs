namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

/// <summary>
/// The rule that tells which of the packages of the account this plugin sells.
/// </summary>
public static class Manage2Packages
{
    /// <summary>
    /// The product type of the cPanel and WHM licence, a licence that needs only an IP address to order. The other
    /// products of Manage2 need more (a domain, a mailbox count, a zone) that the host does not send.
    /// </summary>
    public const int CpanelWhmProductType = 1;

    /// <summary>
    /// Tells whether the plugin can order a package: it is valid and it is a cPanel and WHM licence.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <returns><see langword="true"/> when the package can be ordered for an IP address.</returns>
    public static bool IsSold(Manage2Package package)
    {
        ArgumentNullException.ThrowIfNull(package);

        return package.Valid && package.ProductType == CpanelWhmProductType;
    }
}
