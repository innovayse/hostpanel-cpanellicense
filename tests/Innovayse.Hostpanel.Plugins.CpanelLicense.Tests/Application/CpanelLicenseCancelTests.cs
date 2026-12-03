using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Application;

/// <summary>
/// Cancelling a licence: it is expired once, a repeat is safe, and a vendor that fails never makes a licence look
/// cancelled.
/// </summary>
public sealed class CpanelLicenseCancelTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A cancel expires the licence with a fixed reason and the normal code, so no text of the client reaches the vendor.
    /// </summary>
    [Fact]
    public async Task Cancel_ActiveLicence_ExpiresItWithAFixedReason()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);

        var result = await Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel(licence.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(licence.Expired);
        var expire = Assert.Single(Harness.Stub.Requests, request => request.Path == "/XMLlicenseExpire.cgi");
        Assert.Equal(HttpMethod.Post, expire.Method);
        Assert.Equal(licence.Id, expire.Parameters["liscid"]);
        Assert.Equal("normal", expire.Parameters["expcode"]);
        Assert.DoesNotContain("client typed words", expire.Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// A repeated cancel expires once; the repeats are safe and say so.
    /// </summary>
    [Fact]
    public async Task Cancel_Repeated_ExpiresOnce()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);

        var first = await LicenceContract.AssertCancelIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.Cancel(licence.Id),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, Harness.Stub.Count(HttpMethod.Post, "XMLlicenseExpire.cgi"));
    }

    /// <summary>
    /// A licence that is already expired, never existed, or whose service has no reference is already cancelled, never
    /// not found.
    /// </summary>
    [Fact]
    public async Task Cancel_OfAGoneLicence_IsAlreadyApplied()
    {
        var expired = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference, expired: true);

        var ofExpired = await Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel(expired.Id), CancellationToken.None);
        var ofUnknown = await Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel("424242"), CancellationToken.None);
        var ofNone = await Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel(null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, ofExpired.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, ofUnknown.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, ofNone.Outcome);
        Assert.Equal(0, Harness.Stub.Count(HttpMethod.Post, "XMLlicenseExpire.cgi"));
    }

    /// <summary>
    /// An expiry the vendor does not carry out, while the licence is still active, is refused, never reported done.
    /// </summary>
    [Fact]
    public async Task Cancel_WhenTheVendorDoesNotExpireIt_IsRefused()
    {
        Harness.Stub.RejectExpire = true;
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);

        var result = await Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel(licence.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.False(licence.Expired);
    }

    /// <summary>
    /// A vendor that cannot be reached, or fails, is thrown: the licence is not reported cancelled.
    /// </summary>
    [Fact]
    public async Task Cancel_WhenTheVendorFails_Throws()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);
        Harness.Stub.FailPath("XMLlicenseExpire.cgi", HttpStatusCode.BadGateway);

        var thrown = await Assert.ThrowsAsync<Manage2ApiException>(
            () => Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel(licence.Id), CancellationToken.None));

        Assert.Equal(Manage2FailureKind.ServerError, thrown.Kind);
        Assert.False(licence.Expired);
    }

    /// <summary>
    /// Credentials the vendor refuses are an outcome: the cancel is refused as access denied.
    /// </summary>
    [Fact]
    public async Task Cancel_WithCredentialsTheVendorRefuses_IsRefusedAsAccessDenied()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);
        var server = ProviderHarness.Server(password: "Wrong-pass-0000");

        var result = await Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel(licence.Id, server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.False(licence.Expired);
    }
}
