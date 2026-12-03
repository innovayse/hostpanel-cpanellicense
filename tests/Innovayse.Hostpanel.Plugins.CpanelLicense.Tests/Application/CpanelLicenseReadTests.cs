using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Application;

/// <summary>
/// Reading a licence and the products, an unknown licence, and the operation Manage2 does not have (suspend).
/// </summary>
public sealed class CpanelLicenseReadTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A licence the account holds is read as a well formed, active licence bound to its address.
    /// </summary>
    [Fact]
    public async Task Get_ActiveLicence_IsWellFormedAndActive()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);

        var details = await LicenceContract.AssertLicenceIsWellFormedAsync(
            Harness.Provider,
            ProviderHarness.On(licence.Id),
            CancellationToken.None);

        Assert.Equal(LicenceStatus.Active, details.Status);
        Assert.Equal(ProviderHarness.SampleIp, details.Binding.Value);
        Assert.Equal(ProviderHarness.PackageId, details.ProductId);
        Assert.Null(details.LicenceKey);
        var read = Assert.Single(Harness.Stub.Requests);
        Assert.Equal(HttpMethod.Get, read.Method);
        Assert.Equal(licence.Id, read.Parameters["liscid"]);
    }

    /// <summary>
    /// A licence that was expired is still read, as expired.
    /// </summary>
    [Fact]
    public async Task Get_ExpiredLicence_IsExpired()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference, expired: true);

        var result = await Harness.Provider.GetLicenceAsync(ProviderHarness.On(licence.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(LicenceStatus.Expired, result.Value?.Status);
    }

    /// <summary>
    /// A licence the vendor does not hold is handled as the SDK contract says for every operation.
    /// </summary>
    [Fact]
    public async Task UnknownLicence_FollowsTheContract()
    {
        await LicenceContract.AssertUnknownLicenceIsNotFoundAsync(
            Harness.Provider,
            ProviderHarness.On("424242"),
            ProviderHarness.PackageId,
            ProviderHarness.Binding(ProviderHarness.OtherIp),
            CancellationToken.None);
    }

    /// <summary>
    /// A service with no licence reference reads as not found without a call.
    /// </summary>
    [Fact]
    public async Task Get_WithoutAReference_IsNotFoundAndSendsNothing()
    {
        var result = await Harness.Provider.GetLicenceAsync(ProviderHarness.On(null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Empty(Harness.Stub.Requests);
    }

    /// <summary>
    /// A read against a vendor that cannot be reached is thrown, never answered as a missing licence.
    /// </summary>
    [Fact]
    public async Task Get_WhenTheVendorIsUnreachable_Throws()
    {
        Harness.Stub.Unreachable = true;

        var thrown = await Assert.ThrowsAsync<Manage2ApiException>(
            () => Harness.Provider.GetLicenceAsync(ProviderHarness.On("1234"), CancellationToken.None));

        Assert.Equal(Manage2FailureKind.Unreachable, thrown.Kind);
    }

    /// <summary>
    /// The products are the valid cPanel and WHM packages, each once, bound to an IP address only.
    /// </summary>
    [Fact]
    public async Task ListProducts_ListsTheSoldPackagesForIpAddressesOnly()
    {
        var products = await LicenceContract.AssertProductsAreWellFormedAsync(
            Harness.Provider,
            new LicenceCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(new[] { "8", "9" }, products.Select(product => product.Id).ToArray());
        Assert.All(products, product => Assert.Equal(new[] { LicenceBindingKind.IpAddress }, product.Bindings.ToArray()));
        var read = Assert.Single(Harness.Stub.Requests);
        Assert.Equal("/XMLpackageInfo.cgi", read.Path);
        Assert.Contains("expand", read.RawQuery, StringComparison.Ordinal);
    }

    /// <summary>
    /// Manage2 has no function that suspends a licence, so suspend and unsuspend answer not supported and send nothing.
    /// </summary>
    [Fact]
    public async Task SuspendAndUnsuspend_AreNotSupportedAndSendNothing()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);

        var suspended = await Harness.Provider.SuspendLicenceAsync(
            new PanelSuspendContext(ProviderHarness.Server(), ProviderHarness.Service(licence.Id), "unpaid"),
            CancellationToken.None);
        var lifted = await Harness.Provider.UnsuspendLicenceAsync(ProviderHarness.On(licence.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, suspended.Outcome);
        Assert.Equal(PanelOperationOutcome.NotSupported, lifted.Outcome);
        Assert.Empty(Harness.Stub.Requests);
        Assert.False(licence.Expired);
    }
}
