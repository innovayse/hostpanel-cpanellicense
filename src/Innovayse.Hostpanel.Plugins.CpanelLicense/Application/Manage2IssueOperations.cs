using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Application;

/// <summary>
/// Orders a licence and moves it to another IP address. An order first looks at the address, so a retry never buys a licence
/// twice: a licence of this service (same package, same external notes) is the answer of an earlier attempt, and any
/// other active licence on the address, whoever holds it, refuses the order with <c>AddressTaken</c>. Manage2 licences
/// are bound to an IP address only, so a host name is refused with <c>AddressInvalid</c> before anything is sent.
/// </summary>
internal sealed class Manage2IssueOperations
{
    /// <summary>
    /// Structured logger; it never receives the credentials or the platform's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    public Manage2IssueOperations(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Orders a licence for an IP address, or finds the one an earlier attempt ordered.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence, <c>AlreadyApplied</c> for the licence of an earlier attempt, or a refusal.</returns>
    public async Task<ValueResult<LicenceDetails, PanelRefusalReason>> IssueAsync(
        IManage2Api api,
        LicenceIssueContext context,
        CancellationToken ct)
    {
        if (!TryReadIpv4(context.Binding, out var ip))
        {
            return Refuse(PanelRefusalReason.AddressInvalid);
        }

        var notes = Manage2Notes.For(context.Reference);
        var onAddress = await api.FindByIpAsync(ip, ct);
        if (onAddress.Value is not { } held)
        {
            return Refuse(Manage2LicenceMapper.ReasonOf(onAddress.Failure));
        }

        if (held.Any(licence => !licence.Expired))
        {
            return Resolve(held, context.ProductId, notes);
        }

        var added = await api.AddLicenceAsync(ip, context.ProductId, notes, ct);
        if (added.Value is { } licenceId)
        {
            var created = new Manage2Licence(licenceId, ip, context.ProductId, false, notes, null);
            return ValueResult<LicenceDetails, PanelRefusalReason>.Done(Manage2LicenceMapper.ToDetails(created));
        }

        return added.Failure == Manage2Failure.AccessDenied
            ? Refuse(PanelRefusalReason.AccessDenied)
            : await DiagnoseAsync(api, context, notes, ct);
    }

    /// <summary>
    /// Moves a licence to another IP address. Manage2 changes the address in place (<c>XMLtransfer.cgi</c>), but its reply
    /// does not say reliably whether the move worked, so the plugin reads the new address afterwards and answers the
    /// licence it finds there, with the id it has now. A move that was done by an earlier attempt whose answer was lost is
    /// found the same way.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The licence and the new address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence as it is now, <c>AlreadyApplied</c>, <c>NotFound</c> or a refusal.</returns>
    public async Task<ValueResult<LicenceDetails, PanelRefusalReason>> RebindAsync(
        IManage2Api api,
        LicenceRebindContext context,
        CancellationToken ct)
    {
        if (!TryReadIpv4(context.Binding, out _))
        {
            return Refuse(PanelRefusalReason.AddressInvalid);
        }

        if (string.IsNullOrWhiteSpace(context.Service.ProvisioningRef))
        {
            return ValueResult<LicenceDetails, PanelRefusalReason>.NotFound();
        }

        var found = await api.FindByIdAsync(context.Service.ProvisioningRef, false, ct);
        if (found.Value is not { } licences)
        {
            return Refuse(Manage2LicenceMapper.ReasonOf(found.Failure));
        }

        return licences.Count == 0
            ? await FindEarlierMoveAsync(api, context, ct)
            : await MoveAsync(api, context, licences[0], ct);
    }

    /// <summary>
    /// Reads the address a licence may be bound to. <see cref="LicenceBinding"/> has a public constructor, so its kind and
    /// value are checked again with the shared rule (<see cref="LicenceBinding.TryParse"/>) rather than trusted: the value
    /// must be a public unicast address in canonical form. Manage2 licenses IPv4 addresses only, so an IPv6 address is
    /// refused here too, before anything is sent.
    /// </summary>
    /// <param name="binding">The binding the host sent.</param>
    /// <param name="ip">The canonical IPv4 address when the binding is usable.</param>
    /// <returns><see langword="true"/> when the binding is a public IPv4 address.</returns>
    internal static bool TryReadIpv4(LicenceBinding binding, out string ip)
    {
        ip = string.Empty;
        if (binding.Kind != LicenceBindingKind.IpAddress
            || !LicenceBinding.TryParse(binding.Value, out var parsed)
            || parsed != binding
            || !System.Net.IPAddress.TryParse(parsed.Value, out var address)
            || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
        {
            return false;
        }

        ip = parsed.Value;
        return true;
    }

    /// <summary>
    /// Builds a refusal.
    /// </summary>
    /// <param name="reason">The reason.</param>
    /// <returns>The refusal.</returns>
    private static ValueResult<LicenceDetails, PanelRefusalReason> Refuse(PanelRefusalReason reason)
    {
        return ValueResult<LicenceDetails, PanelRefusalReason>.Refused(reason);
    }

    /// <summary>
    /// Decides what the active licences on an address mean for an order: the licence of this service is the answer of an
    /// earlier attempt, anything else is somebody else's licence.
    /// </summary>
    /// <param name="held">The licences on the address, with at least one active.</param>
    /// <param name="productId">The package the host ordered.</param>
    /// <param name="notes">The notes of this service.</param>
    /// <returns><c>AlreadyApplied</c> with the licence of this service, or <c>AddressTaken</c>.</returns>
    private static ValueResult<LicenceDetails, PanelRefusalReason> Resolve(
        IReadOnlyList<Manage2Licence> held,
        string productId,
        string notes)
    {
        var own = held.FirstOrDefault(licence =>
            !licence.Expired
            && Manage2PackageIds.Same(licence.PackageId, productId)
            && string.Equals(licence.Notes, notes, StringComparison.Ordinal));
        return own is null
            ? Refuse(PanelRefusalReason.AddressTaken)
            : ValueResult<LicenceDetails, PanelRefusalReason>.AlreadyDone(
                Manage2LicenceMapper.ToDetails(own with { PackageId = productId }));
    }

    /// <summary>
    /// Finds out why an add was not carried out, from what can be read: the address may have been taken meanwhile, or the
    /// package may not be one the account sells. Manage2's own explanation is never read.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The order.</param>
    /// <param name="notes">The notes of this service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refusal, or <c>AlreadyApplied</c> when an earlier attempt of this order turns out to have worked.</returns>
    private async Task<ValueResult<LicenceDetails, PanelRefusalReason>> DiagnoseAsync(
        IManage2Api api,
        LicenceIssueContext context,
        string notes,
        CancellationToken ct)
    {
        _logger.LogWarning("The licence order was not carried out by Manage2.");
        var again = await api.FindByIpAsync(context.Binding.Value, ct);
        if (again.Value is { } held && held.Any(licence => !licence.Expired))
        {
            return Resolve(held, context.ProductId, notes);
        }

        var packages = await api.ListPackagesAsync(ct);
        if (packages.Value is { } listed
            && !listed.Any(package => Manage2Packages.IsSold(package) && Manage2PackageIds.Same(package.Id, context.ProductId)))
        {
            return Refuse(PanelRefusalReason.PackageUnknown);
        }

        return Refuse(PanelRefusalReason.Other);
    }

    /// <summary>
    /// Moves a licence that the account holds.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The licence and the new address.</param>
    /// <param name="licence">The licence as the account holds it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence as it is now, <c>AlreadyApplied</c>, or a refusal.</returns>
    private async Task<ValueResult<LicenceDetails, PanelRefusalReason>> MoveAsync(
        IManage2Api api,
        LicenceRebindContext context,
        Manage2Licence licence,
        CancellationToken ct)
    {
        if (Manage2LicenceMapper.IsBoundTo(licence, context.Binding))
        {
            return ValueResult<LicenceDetails, PanelRefusalReason>.AlreadyDone(Manage2LicenceMapper.ToDetails(licence));
        }

        var atTarget = await api.FindByIpAsync(context.Binding.Value, ct);
        if (atTarget.Value is not { } target)
        {
            return Refuse(Manage2LicenceMapper.ReasonOf(atTarget.Failure));
        }

        if (target.Any(other => !other.Expired))
        {
            return Refuse(PanelRefusalReason.AddressTaken);
        }

        var moved = await api.TransferLicenceAsync(licence.Ip, context.Binding.Value, licence.PackageId, ct);
        if (moved.Failure == Manage2Failure.AccessDenied)
        {
            return Refuse(PanelRefusalReason.AccessDenied);
        }

        var after = await api.FindByIpAsync(context.Binding.Value, ct);
        var landed = after.Value?.FirstOrDefault(other => !other.Expired && Manage2PackageIds.Same(other.PackageId, licence.PackageId));
        if (landed is null)
        {
            _logger.LogWarning("The licence move did not show at the new address.");
            return Refuse(PanelRefusalReason.Other);
        }

        return ValueResult<LicenceDetails, PanelRefusalReason>.Done(Manage2LicenceMapper.ToDetails(landed));
    }

    /// <summary>
    /// Looks for the move of an earlier attempt whose answer was lost: the licence the account no longer holds under its
    /// old id may now sit on the new address, still carrying the notes of this service.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The licence and the new address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>AlreadyApplied</c> with the licence found there, or <c>NotFound</c>.</returns>
    private static async Task<ValueResult<LicenceDetails, PanelRefusalReason>> FindEarlierMoveAsync(
        IManage2Api api,
        LicenceRebindContext context,
        CancellationToken ct)
    {
        var notes = Manage2Notes.For(context.Reference);
        var atTarget = await api.FindByIpAsync(context.Binding.Value, ct);
        if (atTarget.Value is not { } target)
        {
            return Refuse(Manage2LicenceMapper.ReasonOf(atTarget.Failure));
        }

        var own = target.FirstOrDefault(licence =>
            !licence.Expired
            && Manage2PackageIds.Same(licence.PackageId, context.ProductId)
            && string.Equals(licence.Notes, notes, StringComparison.Ordinal));
        return own is null
            ? ValueResult<LicenceDetails, PanelRefusalReason>.NotFound()
            : ValueResult<LicenceDetails, PanelRefusalReason>.AlreadyDone(
                Manage2LicenceMapper.ToDetails(own with { PackageId = context.ProductId }));
    }
}
