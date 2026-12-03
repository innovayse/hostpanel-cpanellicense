namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Support;

/// <summary>
/// A licence the stub Manage2 server holds. Synthetic: no real address, id or note.
/// </summary>
internal sealed class StubLicence
{
    /// <summary>
    /// Gets or sets the licence id.
    /// </summary>
    public required string Id { get; set; }

    /// <summary>
    /// Gets or sets the IP address the licence is for.
    /// </summary>
    public required string Ip { get; set; }

    /// <summary>
    /// Gets or sets the package id.
    /// </summary>
    public required string PackageId { get; set; }

    /// <summary>
    /// Gets or sets the external notes, or <see langword="null"/> for none.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether the licence has been expired.
    /// </summary>
    public bool Expired { get; set; }
}
