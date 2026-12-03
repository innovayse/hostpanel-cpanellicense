using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Application;

/// <summary>
/// Cancels a licence by expiring it. Manage2 stops billing an expired licence and frees its address, so a cancel is final.
/// It is safe to repeat: it reads the licence first, and a licence that is expired, never existed or is not listed any
/// more is already cancelled. The reply of the expiry is checked against the state, because a reply that does not say
/// <c>OK</c> does not tell why.
/// </summary>
internal sealed class Manage2CancelOperations
{
    /// <summary>
    /// Structured logger; it never receives the credentials or the platform's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    public Manage2CancelOperations(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Cancels a licence.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="licenceId">The licence id the host keeps, or <see langword="null"/> when it has none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, <c>AlreadyApplied</c> or, when the licence is still active, <c>Refused</c>.</returns>
    public async Task<PanelActionResult> CancelAsync(IManage2Api api, string? licenceId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(licenceId))
        {
            return PanelActionResult.AlreadyDone();
        }

        var held = await api.FindByIdAsync(licenceId, false, ct);
        if (held.Value is not { } active)
        {
            return PanelActionResult.Refused(Manage2LicenceMapper.ReasonOf(held.Failure));
        }

        if (active.Count == 0)
        {
            return PanelActionResult.AlreadyDone();
        }

        var expired = await api.ExpireLicenceAsync(licenceId, ct);
        if (expired.Succeeded)
        {
            return PanelActionResult.Done();
        }

        if (expired.Failure == Manage2Failure.AccessDenied)
        {
            return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
        }

        return await SettleAsync(api, licenceId, ct);
    }

    /// <summary>
    /// Reads the licence again after an expiry that was not reported as done, and answers from what is there.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="licenceId">The licence id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>AlreadyApplied</c> when the licence is gone, otherwise a refusal.</returns>
    private async Task<PanelActionResult> SettleAsync(IManage2Api api, string licenceId, CancellationToken ct)
    {
        var again = await api.FindByIdAsync(licenceId, false, ct);
        if (again.Value is { Count: 0 })
        {
            return PanelActionResult.AlreadyDone();
        }

        _logger.LogWarning("The licence was not expired by Manage2 and is still active.");
        return PanelActionResult.Refused(PanelRefusalReason.Other);
    }
}
