namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

/// <summary>
/// A licence of the reseller account as Manage2 lists it. Nothing here is a secret.
/// </summary>
/// <param name="LicenceId">The licence id Manage2 assigned (<c>licenseid</c>). Not empty.</param>
/// <param name="Ip">The IP address the licence is for. Not empty.</param>
/// <param name="PackageId">The package id of the licence. Not empty.</param>
/// <param name="Expired">Whether the licence has been expired (<c>expiredon</c> is set).</param>
/// <param name="Notes">The external notes of the licence (<c>external_notes</c>), or <see langword="null"/> when none.</param>
/// <param name="TermEnds">The end of the current term when Manage2 reports one, otherwise <see langword="null"/>.</param>
public sealed record Manage2Licence(
    string LicenceId,
    string Ip,
    string PackageId,
    bool Expired,
    string? Notes,
    DateTimeOffset? TermEnds);
