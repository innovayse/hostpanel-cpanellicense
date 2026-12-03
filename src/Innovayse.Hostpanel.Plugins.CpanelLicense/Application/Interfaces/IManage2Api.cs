using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to one Manage2 reseller account. Every method returns the value, or a clear, final failure
/// as a <see cref="Manage2Result"/>; an answer that leaves the outcome unknown (a rate limit, a server error, any other
/// client error, an answer that is too large, too slow or not JSON, a platform that cannot be reached) is thrown as a
/// <see cref="Domain.Exceptions.Manage2ApiException"/>. A read whose reply says it failed is thrown too, except where a
/// method says otherwise, so a read that did not work is never taken for an empty list.
/// </summary>
public interface IManage2Api
{
    /// <summary>
    /// Lists the packages of the account.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every package, or <c>Rejected</c> when Manage2 says the call failed.</returns>
    Task<Manage2Result<IReadOnlyList<Manage2Package>>> ListPackagesAsync(CancellationToken ct);

    /// <summary>
    /// Lists the groups of the account. A call with no argument that Manage2 says failed means the credentials do not
    /// work, so <c>Rejected</c> is an answer here, not an exception.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every group, or a failure.</returns>
    Task<Manage2Result<IReadOnlyList<Manage2Group>>> ListGroupsAsync(CancellationToken ct);

    /// <summary>
    /// Finds the licences of an IP address, expired ones included.
    /// </summary>
    /// <param name="ip">The IP address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The licences; empty when the address has none. A lookup that Manage2 answers with status 0 and no licence is an
    /// address with nothing on it, not a fault.
    /// </returns>
    Task<Manage2Result<IReadOnlyList<Manage2Licence>>> FindByIpAsync(string ip, CancellationToken ct);

    /// <summary>
    /// Finds a licence of the account by its id.
    /// </summary>
    /// <param name="licenceId">The licence id.</param>
    /// <param name="expired"><see langword="true"/> to look among the expired licences, <see langword="false"/> among the active ones.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence; an empty list when the account holds no such licence in that state.</returns>
    Task<Manage2Result<IReadOnlyList<Manage2Licence>>> FindByIdAsync(string licenceId, bool expired, CancellationToken ct);

    /// <summary>
    /// Adds a licence for an IP address to the configured group, or to the default group.
    /// </summary>
    /// <param name="ip">The IP address.</param>
    /// <param name="packageId">The package id.</param>
    /// <param name="notes">The external notes to store on the licence.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The id of the new licence, or <c>Rejected</c> when Manage2 did not add it.</returns>
    Task<Manage2Result<string>> AddLicenceAsync(string ip, string packageId, string notes, CancellationToken ct);

    /// <summary>
    /// Expires a licence for good.
    /// </summary>
    /// <param name="licenceId">The licence id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Rejected</c> when Manage2 did not expire it.</returns>
    Task<Manage2Result> ExpireLicenceAsync(string licenceId, CancellationToken ct);

    /// <summary>
    /// Moves the licence of a package from one IP address to another. The reply of the move is not trusted to say whether
    /// it worked (the documentation's own examples contradict each other), so the caller reads the state afterwards.
    /// </summary>
    /// <param name="oldIp">The current IP address.</param>
    /// <param name="newIp">The new IP address.</param>
    /// <param name="packageId">The package id; always sent, so no other licence of the address moves.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Rejected</c> when the reply does not say it succeeded.</returns>
    Task<Manage2Result> TransferLicenceAsync(string oldIp, string newIp, string packageId, CancellationToken ct);
}
