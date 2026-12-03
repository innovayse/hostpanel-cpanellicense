using System.Text.Json;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure;

/// <summary>
/// Calls one Manage2 reseller account over the client the host's transport provides. Reads are GET; every change is a
/// POST with a form body, so no argument of a change is ever in an address. A clear refusal of the credentials is a failed
/// result; a reply that says <c>status</c> 0 is <c>Rejected</c> for a change and an exception for a read (see
/// <see cref="IManage2Api"/>); any other unexpected answer is thrown (see <see cref="Manage2Sender"/>).
/// </summary>
internal sealed class Manage2ApiClient : IManage2Api
{
    /// <summary>
    /// Sends the calls.
    /// </summary>
    private readonly Manage2Sender _sender;

    /// <summary>
    /// The group id new licences are added to, or <see langword="null"/> for the default group.
    /// </summary>
    private readonly string? _groupId;

    /// <summary>
    /// Structured logger; it never receives the credentials or the platform's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the credentials to sign with.</param>
    /// <param name="time">The clock the deadline of a call is measured on.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    public Manage2ApiClient(HttpClient http, Manage2Endpoint endpoint, TimeProvider time, ILogger logger, Manage2Limits limits)
    {
        _sender = new Manage2Sender(http, endpoint, logger, limits, time);
        _groupId = endpoint.GroupId;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<Manage2Result<IReadOnlyList<Manage2Package>>> ListPackagesAsync(CancellationToken ct)
    {
        var call = Manage2Call.Read(Manage2Operations.ListPackages, Manage2Paths.PackageInfo, [Flag(Manage2Query.Expand)]);
        var reply = await _sender.SendAsync(call, ct);
        if (reply.Value is not { } ok)
        {
            return Manage2Result<IReadOnlyList<Manage2Package>>.Fail(FailureOf(reply));
        }

        return Manage2WireReader.Succeeded(ok.Root)
            ? Manage2Result<IReadOnlyList<Manage2Package>>.Accept(Manage2WireReader.ReadPackages(call.Operation, ok.Root))
            : Rejected<IReadOnlyList<Manage2Package>>(call);
    }

    /// <inheritdoc/>
    public async Task<Manage2Result<IReadOnlyList<Manage2Group>>> ListGroupsAsync(CancellationToken ct)
    {
        var call = Manage2Call.Read(Manage2Operations.ListGroups, Manage2Paths.GroupInfo, [Flag(Manage2Query.Expand)]);
        var reply = await _sender.SendAsync(call, ct);
        if (reply.Value is not { } ok)
        {
            return Manage2Result<IReadOnlyList<Manage2Group>>.Fail(FailureOf(reply));
        }

        return Manage2WireReader.Succeeded(ok.Root)
            ? Manage2Result<IReadOnlyList<Manage2Group>>.Accept(Manage2WireReader.ReadGroups(call.Operation, ok.Root))
            : Rejected<IReadOnlyList<Manage2Group>>(call);
    }

    /// <inheritdoc/>
    public async Task<Manage2Result<IReadOnlyList<Manage2Licence>>> FindByIpAsync(string ip, CancellationToken ct)
    {
        var call = Manage2Call.Read(
            Manage2Operations.FindLicences,
            Manage2Paths.RawLookup,
            [Pair(Manage2Query.Ip, ip), Pair(Manage2Query.All, Manage2Query.On)]);
        var reply = await _sender.SendAsync(call, ct);
        if (reply.Value is not { } ok)
        {
            return Manage2Result<IReadOnlyList<Manage2Licence>>.Fail(FailureOf(reply));
        }

        // A lookup of an address that holds no licence may be answered with status 0 and no licence; that is not an
        // error, it is an address with nothing on it, and a real fault would have been an HTTP error.
        IReadOnlyList<Manage2Licence> found = Manage2WireReader.Succeeded(ok.Root)
            ? Manage2WireReader.ReadLookup(call.Operation, ok.Root)
            : Array.Empty<Manage2Licence>();
        return Manage2Result<IReadOnlyList<Manage2Licence>>.Accept(found);
    }

    /// <inheritdoc/>
    public async Task<Manage2Result<IReadOnlyList<Manage2Licence>>> FindByIdAsync(string licenceId, bool expired, CancellationToken ct)
    {
        var parameters = new List<KeyValuePair<string, string>> { Pair(Manage2Query.LicenceId, licenceId) };
        if (expired)
        {
            parameters.Add(Pair(Manage2Query.Expired, Manage2Query.On));
        }

        var call = Manage2Call.Read(Manage2Operations.GetLicence, Manage2Paths.LicenceInfo, parameters);
        var reply = await _sender.SendAsync(call, ct);
        if (reply.Value is not { } ok)
        {
            return Manage2Result<IReadOnlyList<Manage2Licence>>.Fail(FailureOf(reply));
        }

        // The licence id is a filter, but the reply is checked anyway: the plugin never acts on a licence it did not ask for.
        var licences = Manage2WireReader.ReadInfo(call.Operation, RequireSucceeded(call, ok.Root))
            .Where(licence => string.Equals(licence.LicenceId, licenceId, StringComparison.Ordinal))
            .Select(licence => expired ? licence with { Expired = true } : licence)
            .ToList();
        return Manage2Result<IReadOnlyList<Manage2Licence>>.Accept(licences);
    }

    /// <inheritdoc/>
    public async Task<Manage2Result<string>> AddLicenceAsync(string ip, string packageId, string notes, CancellationToken ct)
    {
        var parameters = new List<KeyValuePair<string, string>>
        {
            Pair(Manage2Query.Ip, ip),
            Pair(Manage2Query.PackageId, packageId),
            Pair(Manage2Query.ExternalNotes, notes),
            Pair(Manage2Query.Force, Manage2Query.Off),
            Pair(Manage2Query.DryRun, Manage2Query.Off),
        };
        if (_groupId is not null)
        {
            parameters.Add(Pair(Manage2Query.GroupId, _groupId));
        }

        var call = Manage2Call.Change(Manage2Operations.AddLicence, Manage2Paths.AddLicence, parameters);
        var reply = await _sender.SendAsync(call, ct);
        if (reply.Value is not { } ok)
        {
            return Manage2Result<string>.Fail(FailureOf(reply));
        }

        return Manage2WireReader.Succeeded(ok.Root)
            ? Manage2Result<string>.Accept(Manage2WireReader.ReadAddedLicenceId(call.Operation, ok.Root))
            : Rejected<string>(call);
    }

    /// <inheritdoc/>
    public async Task<Manage2Result> ExpireLicenceAsync(string licenceId, CancellationToken ct)
    {
        var call = Manage2Call.Change(
            Manage2Operations.ExpireLicence,
            Manage2Paths.ExpireLicence,
            [
                Pair(Manage2Query.LicenceId, licenceId),
                Pair(Manage2Query.Reason, Manage2Query.ExpireReason),
                Pair(Manage2Query.ExpireCode, Manage2Query.ExpireCodeNormal),
            ]);
        var reply = await _sender.SendAsync(call, ct);
        if (reply.Value is not { } ok)
        {
            return Manage2Result.Fail(FailureOf(reply));
        }

        if (Manage2WireReader.Expired(ok.Root))
        {
            return Manage2Result.Accept();
        }

        _logger.LogWarning("Manage2 {Operation} was not carried out.", call.Operation);
        return Manage2Result.Fail(Manage2Failure.Rejected);
    }

    /// <inheritdoc/>
    public async Task<Manage2Result> TransferLicenceAsync(string oldIp, string newIp, string packageId, CancellationToken ct)
    {
        var call = Manage2Call.Change(
            Manage2Operations.TransferLicence,
            Manage2Paths.Transfer,
            [
                Pair(Manage2Query.OldIp, oldIp),
                Pair(Manage2Query.NewIp, newIp),
                Pair(Manage2Query.PackageId, packageId),
                Pair(Manage2Query.Force, Manage2Query.Off),
                Pair(Manage2Query.DryRun, Manage2Query.Off),
            ]);
        var reply = await _sender.SendAsync(call, ct);
        if (reply.Value is not { } ok)
        {
            return Manage2Result.Fail(FailureOf(reply));
        }

        if (Manage2WireReader.Succeeded(ok.Root))
        {
            return Manage2Result.Accept();
        }

        _logger.LogWarning("Manage2 {Operation} did not report success.", call.Operation);
        return Manage2Result.Fail(Manage2Failure.Rejected);
    }

    /// <summary>
    /// Builds one argument.
    /// </summary>
    /// <param name="name">The argument name.</param>
    /// <param name="value">The argument value.</param>
    /// <returns>The pair.</returns>
    private static KeyValuePair<string, string> Pair(string name, string value)
    {
        return new KeyValuePair<string, string>(name, value);
    }

    /// <summary>
    /// Builds a flag argument that has no value.
    /// </summary>
    /// <param name="name">The flag name.</param>
    /// <returns>The pair.</returns>
    private static KeyValuePair<string, string> Flag(string name)
    {
        return new KeyValuePair<string, string>(name, string.Empty);
    }

    /// <summary>
    /// Reads the failure of a reply that holds no value; a reply without a value always has one.
    /// </summary>
    /// <typeparam name="T">The kind of value the reply would have held.</typeparam>
    /// <param name="reply">The reply.</param>
    /// <returns>The failure.</returns>
    private static Manage2Failure FailureOf<T>(Manage2Result<T> reply)
        where T : class
    {
        return reply.Failure ?? Manage2Failure.Rejected;
    }

    /// <summary>
    /// Builds the answer of a listing that Manage2 says failed.
    /// </summary>
    /// <typeparam name="T">The kind of value the call returns.</typeparam>
    /// <param name="call">The call.</param>
    /// <returns><c>Rejected</c>.</returns>
    private Manage2Result<T> Rejected<T>(Manage2Call call)
        where T : class
    {
        _logger.LogWarning("Manage2 {Operation} was not carried out.", call.Operation);
        return Manage2Result<T>.Fail(Manage2Failure.Rejected);
    }

    /// <summary>
    /// Makes sure the reply of a read says it succeeded.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="root">The root of the reply.</param>
    /// <returns>The root.</returns>
    /// <exception cref="Manage2ApiException">The reply says the read failed.</exception>
    private static JsonElement RequireSucceeded(Manage2Call call, JsonElement root)
    {
        return Manage2WireReader.Succeeded(root)
            ? root
            : throw new Manage2ApiException(Manage2FailureKind.Unexpected, call.Operation, "the platform did not report success for a read");
    }
}
