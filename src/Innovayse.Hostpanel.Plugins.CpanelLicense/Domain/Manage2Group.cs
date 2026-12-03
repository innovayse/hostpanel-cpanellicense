namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

/// <summary>
/// A licence group of the reseller account, as <c>XMLgroupInfo.cgi</c> lists it with <c>expand</c>.
/// </summary>
/// <param name="Id">The group id (<c>groupid</c>). Not empty.</param>
/// <param name="Name">The group name.</param>
public sealed record Manage2Group(string Id, string Name);
