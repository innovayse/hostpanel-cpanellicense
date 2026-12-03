namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

/// <summary>
/// A licence package the reseller account can sell, as <c>XMLpackageInfo.cgi</c> lists it with <c>expand</c>.
/// </summary>
/// <param name="Id">The package id (<c>packageid</c>). Not empty.</param>
/// <param name="Name">The package name. Not empty.</param>
/// <param name="ProductType">The product type (<c>producttype</c>), or <see langword="null"/> when the answer has none.</param>
/// <param name="Valid">Whether the package can be ordered now (<c>valid</c>).</param>
public sealed record Manage2Package(string Id, string Name, int? ProductType, bool Valid);
