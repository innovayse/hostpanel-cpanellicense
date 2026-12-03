using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Domain;

/// <summary>
/// The rule that tells which packages the plugin sells.
/// </summary>
public sealed class Manage2PackagesTests
{
    /// <summary>
    /// A valid cPanel and WHM package is sold; an invalid one, another product and one of unknown type are not.
    /// </summary>
    /// <param name="productType">The product type, or <see langword="null"/>.</param>
    /// <param name="valid">Whether the package is valid.</param>
    /// <param name="expected">Whether the plugin sells it.</param>
    [Theory]
    [InlineData(1, true, true)]
    [InlineData(1, false, false)]
    [InlineData(4, true, false)]
    [InlineData(null, true, false)]
    public void IsSold_DependsOnTheProductTypeAndValidity(int? productType, bool valid, bool expected)
    {
        var package = new Manage2Package("8", "cPanel Premier", productType, valid);

        Assert.Equal(expected, Manage2Packages.IsSold(package));
    }
}
