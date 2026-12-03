using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Application;

/// <summary>
/// The reads: the products the account sells, the status of a licence, and the connection test. None of them changes
/// anything at Manage2.
/// </summary>
internal sealed class Manage2ReadOperations
{
    /// <summary>
    /// Lists the packages the plugin can sell, each bound to an IP address only. Manage2 licences are IP licences, so a
    /// product never offers a host name.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The products, each once, or a refusal.</returns>
    public async Task<ValueResult<IReadOnlyList<LicenceProduct>, PanelRefusalReason>> ListProductsAsync(
        IManage2Api api,
        CancellationToken ct)
    {
        var listed = await api.ListPackagesAsync(ct);
        if (listed.Value is not { } packages)
        {
            return ValueResult<IReadOnlyList<LicenceProduct>, PanelRefusalReason>.Refused(
                Manage2LicenceMapper.ReasonOf(listed.Failure));
        }

        IReadOnlyList<LicenceBindingKind> bindings = [LicenceBindingKind.IpAddress];
        var products = packages
            .Where(Manage2Packages.IsSold)
            .GroupBy(package => package.Id, StringComparer.Ordinal)
            .Select(group => new LicenceProduct(group.Key, group.First().Name, bindings))
            .ToList();
        return ValueResult<IReadOnlyList<LicenceProduct>, PanelRefusalReason>.Done(products);
    }

    /// <summary>
    /// Reads a licence: an active licence of the account, or else an expired one. A licence the account does not hold in
    /// either state is not found.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="licenceId">The licence id the host keeps, or <see langword="null"/> when it has none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence, <c>NotFound</c> or a refusal.</returns>
    public async Task<ValueResult<LicenceDetails, PanelRefusalReason>> GetAsync(
        IManage2Api api,
        string? licenceId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(licenceId))
        {
            return ValueResult<LicenceDetails, PanelRefusalReason>.NotFound();
        }

        foreach (var expired in new[] { false, true })
        {
            var found = await api.FindByIdAsync(licenceId, expired, ct);
            if (found.Value is not { } licences)
            {
                return ValueResult<LicenceDetails, PanelRefusalReason>.Refused(Manage2LicenceMapper.ReasonOf(found.Failure));
            }

            if (licences.Count > 0)
            {
                return ValueResult<LicenceDetails, PanelRefusalReason>.Done(Manage2LicenceMapper.ToDetails(licences[0]));
            }
        }

        return ValueResult<LicenceDetails, PanelRefusalReason>.NotFound();
    }

    /// <summary>
    /// Tests the credentials with a read that changes nothing and needs no argument: the list of groups. A reply that
    /// Manage2 says failed means the credentials do not work, since nothing else can make such a call fail. When the
    /// server record names a group, the group has to be one of the account.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="groupId">The group id of the server record, or <see langword="null"/> when it names none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome; it never throws for a platform that cannot be reached.</returns>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(IManage2Api api, string? groupId, CancellationToken ct)
    {
        try
        {
            var groups = await api.ListGroupsAsync(ct);
            if (groups.Value is not { } listed)
            {
                return PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed);
            }

            var unknownGroup = groupId is not null
                && !listed.Any(group => string.Equals(group.Id, groupId, StringComparison.OrdinalIgnoreCase));
            return unknownGroup
                ? PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured)
                : PanelConnectionTestResult.Connected(null, null);
        }
        catch (Manage2ApiException)
        {
            // Every transport fault, deadline and unusable answer is a Manage2ApiException: it is the answer asked for.
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }
}
