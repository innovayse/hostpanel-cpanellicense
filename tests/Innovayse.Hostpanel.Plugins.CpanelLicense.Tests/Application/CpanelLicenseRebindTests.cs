using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Application;

/// <summary>
/// Changing the address of a licence: Manage2 moves the licence in place, and the plugin reads the new address to learn
/// what happened, because the reply of the move cannot be trusted to say.
/// </summary>
public sealed class CpanelLicenseRebindTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A licence is moved to a free address with one call that names the old address, the new one and the package.
    /// </summary>
    [Fact]
    public async Task Rebind_ToAFreeAddress_MovesTheLicence()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);

        var result = await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind(licence.Id, ProviderHarness.OtherIp), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(ProviderHarness.OtherIp, licence.Ip);
        Assert.Equal(licence.Id, result.Value?.ProvisioningRef);
        Assert.Equal(new LicenceBinding(LicenceBindingKind.IpAddress, ProviderHarness.OtherIp), result.Value?.Binding);
        var transfer = Assert.Single(Harness.Stub.Requests, request => request.Path == "/XMLtransfer.cgi");
        Assert.Equal(HttpMethod.Post, transfer.Method);
        Assert.Equal(ProviderHarness.SampleIp, transfer.Parameters["oldip"]);
        Assert.Equal(ProviderHarness.OtherIp, transfer.Parameters["newip"]);
        Assert.Equal(ProviderHarness.PackageId, transfer.Parameters["packageid"]);
        Assert.Equal("0", transfer.Parameters["force"]);
        Assert.Equal("0", transfer.Parameters["dryrun"]);
    }

    /// <summary>
    /// A repeated move moves once and answers the licence bound to the address every time.
    /// </summary>
    [Fact]
    public async Task Rebind_Repeated_MovesOnce()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);

        var first = await LicenceContract.AssertRebindIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.Rebind(licence.Id, ProviderHarness.OtherIp),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, Harness.Stub.Count(HttpMethod.Post, "XMLtransfer.cgi"));
    }

    /// <summary>
    /// A move whose reply says <c>status</c> 0, as the documentation's own example does for a move that happened, is
    /// still answered from the state that is there.
    /// </summary>
    [Fact]
    public async Task Rebind_WhenTheReplySaysStatusZeroButTheLicenceMoved_Succeeds()
    {
        Harness.Stub.TransferAnswersStatusZero = true;
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);

        var result = await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind(licence.Id, ProviderHarness.OtherIp), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
    }

    /// <summary>
    /// A move that gives the licence a new id answers the new reference, which the host stores.
    /// </summary>
    [Fact]
    public async Task Rebind_WhenTheLicenceGetsANewId_AnswersTheNewReference()
    {
        Harness.Stub.TransferChangesId = true;
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);
        var oldId = licence.Id;

        var result = await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind(oldId, ProviderHarness.OtherIp), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotEqual(oldId, result.Value?.ProvisioningRef);
        Assert.Equal(licence.Id, result.Value?.ProvisioningRef);
    }

    /// <summary>
    /// A retry of a move whose answer was lost, after the licence got a new id, finds the licence at the new address by
    /// the notes of this service.
    /// </summary>
    [Fact]
    public async Task Rebind_AfterALostAnswerWithANewId_FindsTheMovedLicence()
    {
        var moved = Harness.Stub.AddLicence(ProviderHarness.OtherIp, ProviderHarness.PackageId, ProviderHarness.Reference);

        var result = await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind("1234", ProviderHarness.OtherIp), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(moved.Id, result.Value?.ProvisioningRef);
        Assert.Equal(0, Harness.Stub.Count(HttpMethod.Post, "XMLtransfer.cgi"));
    }

    /// <summary>
    /// A move the vendor does not carry out is refused, not reported as done.
    /// </summary>
    [Fact]
    public async Task Rebind_WhenTheLicenceDoesNotMove_IsRefused()
    {
        Harness.Stub.RejectTransfer = true;
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);

        var result = await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind(licence.Id, ProviderHarness.OtherIp), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Equal(ProviderHarness.SampleIp, licence.Ip);
    }

    /// <summary>
    /// A move to an address that holds an active licence is refused as taken and sends no move.
    /// </summary>
    [Fact]
    public async Task Rebind_ToAnAddressThatIsTaken_IsRefusedAsTaken()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);
        Harness.Stub.AddLicence(ProviderHarness.OtherIp, ProviderHarness.PackageId, "another-service");

        var result = await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind(licence.Id, ProviderHarness.OtherIp), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AddressTaken, result.Reason);
        Assert.Equal(0, Harness.Stub.Count(HttpMethod.Post, "XMLtransfer.cgi"));
    }

    /// <summary>
    /// A move to a host name is refused before anything is sent.
    /// </summary>
    [Fact]
    public async Task Rebind_ToAHostName_IsRefusedAsAnInvalidAddress()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);

        var result = await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind(licence.Id, "server.example.com"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AddressInvalid, result.Reason);
        Assert.Empty(Harness.Stub.Requests);
    }

    /// <summary>
    /// A move of a licence the account does not hold is not found, and of a service with no reference too.
    /// </summary>
    /// <param name="licenceId">The licence id the host sends.</param>
    [Theory]
    [InlineData("424242")]
    [InlineData(null)]
    public async Task Rebind_OfAnUnknownLicence_IsNotFound(string? licenceId)
    {
        var result = await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind(licenceId, ProviderHarness.OtherIp), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Equal(0, Harness.Stub.Count(HttpMethod.Post, "XMLtransfer.cgi"));
    }

    /// <summary>
    /// A vendor that cannot be reached during a move is thrown.
    /// </summary>
    [Fact]
    public async Task Rebind_WhenTheVendorIsUnreachable_Throws()
    {
        Harness.Stub.Unreachable = true;

        var thrown = await Assert.ThrowsAsync<Manage2ApiException>(
            () => Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind("1234", ProviderHarness.OtherIp), CancellationToken.None));

        Assert.Equal(Manage2FailureKind.Unreachable, thrown.Kind);
    }
}
