using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Application;

/// <summary>
/// cPanel License Reseller as a Hostpanel licence plugin (<see cref="ILicenceProviderPlugin"/>). One instance serves every
/// reseller account: each call carries its server record, whose user name and password are the Manage2 partner
/// credentials (HTTP Basic) and whose account id, when set, is the group id new licences are added to, and the plugin keeps
/// no state between calls. The provisioning reference of a licence is its Manage2 licence id.
/// </summary>
/// <remarks>
/// A cPanel licence is bound to an IP address, so a host name is refused with <see cref="PanelRefusalReason.AddressInvalid"/>
/// and every product lists only <see cref="LicenceBindingKind.IpAddress"/>. An order is keyed on the host's reference,
/// which the plugin stores as the external notes of the licence, so a repeated order finds its licence and answers
/// <see cref="PanelOperationOutcome.AlreadyApplied"/>. A move changes the address in place and answers the licence found
/// at the new address. A cancel expires the licence; Manage2 has no way to suspend one, so a suspend and an unsuspend answer
/// <see cref="PanelOperationOutcome.NotSupported"/>. An answer that is not a clear outcome (a rate limit, a server error, a
/// platform that cannot be reached) is thrown, so the host keeps the service pending and retries; a licence is never
/// reported issued unless Manage2 said so. The platform's own sentences are never read, returned or logged.
/// </remarks>
public sealed class CpanelLicenseProvisioningProvider : ProvisioningProviderBase, ILicenceProviderPlugin
{
    /// <summary>
    /// The plugin id as declared in plugin.json.
    /// </summary>
    public const string PluginId = "cpanellicense";

    /// <summary>
    /// The host's transport, the only way the plugin reaches the platform.
    /// </summary>
    private readonly IPanelTransport _transport;

    /// <summary>
    /// The clock the deadline of a call is measured on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Order and move.
    /// </summary>
    private readonly Manage2IssueOperations _issue;

    /// <summary>
    /// Products, status and connection test.
    /// </summary>
    private readonly Manage2ReadOperations _reads;

    /// <summary>
    /// Cancel.
    /// </summary>
    private readonly Manage2CancelOperations _cancel;

    /// <summary>
    /// Initializes the provider; called by the plugin activator through its one public constructor.
    /// </summary>
    /// <param name="configuration">
    /// The configuration the host composed for this plugin; it holds no server data.
    /// </param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport, which creates the client every request is sent on.</param>
    public CpanelLicenseProvisioningProvider(
        IConfiguration configuration,
        ILogger<CpanelLicenseProvisioningProvider> logger,
        IPanelTransport transport)
        : this(configuration, logger, transport, TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the provider with a clock the test controls. Internal, so the activator never sees it.
    /// </summary>
    /// <param name="configuration">The configuration the host composed for this plugin.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport.</param>
    /// <param name="time">The clock the deadline of a call is measured on.</param>
    internal CpanelLicenseProvisioningProvider(
        IConfiguration configuration,
        ILogger<CpanelLicenseProvisioningProvider> logger,
        IPanelTransport transport,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _transport = transport;
        _time = time;
        _issue = new Manage2IssueOperations(logger);
        _reads = new Manage2ReadOperations();
        _cancel = new Manage2CancelOperations(logger);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<LicenceProduct>, PanelRefusalReason>> ListLicenceProductsAsync(
        LicenceCatalogContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            ValueResult<IReadOnlyList<LicenceProduct>, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied),
            (api, _) => _reads.ListProductsAsync(api, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<LicenceDetails, PanelRefusalReason>> IssueLicenceAsync(
        LicenceIssueContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedLicence(), (api, _) => _issue.IssueAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<LicenceDetails, PanelRefusalReason>> GetLicenceAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            DeniedLicence(),
            (api, _) => _reads.GetAsync(api, context.Service.ProvisioningRef, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<LicenceDetails, PanelRefusalReason>> RebindLicenceAsync(
        LicenceRebindContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedLicence(), (api, _) => _issue.RebindAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> SuspendLicenceAsync(PanelSuspendContext context, CancellationToken ct)
    {
        // Manage2 has no function that suspends a licence, so there is nothing to call.
        return Task.FromResult(PanelActionResult.NotSupported());
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> UnsuspendLicenceAsync(PanelAccountContext context, CancellationToken ct)
    {
        // Nothing can be suspended, so nothing can be lifted.
        return Task.FromResult(PanelActionResult.NotSupported());
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> CancelLicenceAsync(PanelTerminateContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            PanelActionResult.Refused(PanelRefusalReason.AccessDenied),
            (api, _) => _cancel.CancelAsync(api, context.Service.ProvisioningRef, ct));
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestLicenceConnectionAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured),
            (api, endpoint) => _reads.TestConnectionAsync(api, endpoint.GroupId, ct));
    }

    /// <summary>
    /// Builds the answer of an operation that returns a licence when the saved server cannot be called.
    /// </summary>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    private static ValueResult<LicenceDetails, PanelRefusalReason> DeniedLicence()
    {
        return ValueResult<LicenceDetails, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Runs an operation against the account a saved server points to.
    /// </summary>
    /// <typeparam name="TResult">The kind of answer the operation gives.</typeparam>
    /// <param name="server">The server record the host saved.</param>
    /// <param name="unusable">
    /// The answer when the record cannot be called: no credentials, no SSL, a group id that is not one, or a host name
    /// or port other than the API's. Nothing is sent then.
    /// </param>
    /// <param name="run">The operation, given the account and its endpoint.</param>
    /// <returns>The answer of the operation, or <paramref name="unusable"/>.</returns>
    private Task<TResult> OnAccountAsync<TResult>(
        PanelServerConnection server,
        TResult unusable,
        Func<IManage2Api, Manage2Endpoint, Task<TResult>> run)
    {
        var endpoint = Manage2Endpoint.TryCreate(server);
        return endpoint is null
            ? Task.FromResult(unusable)
            : run(new Manage2ApiClient(_transport.CreateClient(), endpoint, _time, Logger, Manage2Limits.Default), endpoint);
    }
}
