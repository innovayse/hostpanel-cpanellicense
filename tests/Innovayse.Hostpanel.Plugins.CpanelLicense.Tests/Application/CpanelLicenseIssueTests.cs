using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Application;

/// <summary>
/// Ordering a licence: a new order, a duplicate order, a refusal, and a vendor that fails. The vendor is the stub Manage2
/// server, whose bodies are shaped like the vendor documentation's examples.
/// </summary>
public sealed class CpanelLicenseIssueTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// An order for a free address adds one licence, bound to the address, carrying the host's reference as its notes and
    /// the configured group, and sends the credentials only in the header of a form POST.
    /// </summary>
    [Fact]
    public async Task Issue_FreeAddress_AddsOneLicenceInTheConfiguredGroup()
    {
        var server = ProviderHarness.Server(groupId: "013");

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(server: server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var licence = Assert.Single(Harness.Stub.Licences);
        Assert.NotNull(result.Value);
        Assert.Equal(licence.Id, result.Value.ProvisioningRef);
        Assert.Equal(ProviderHarness.PackageId, result.Value.ProductId);
        Assert.Equal(LicenceStatus.Active, result.Value.Status);
        Assert.Equal(new LicenceBinding(LicenceBindingKind.IpAddress, ProviderHarness.SampleIp), result.Value.Binding);
        Assert.Equal(ProviderHarness.Reference, licence.Notes);
        Assert.Equal("013", Harness.Stub.LastGroupId);

        var add = Assert.Single(Harness.Stub.Requests, request => request.Path == "/XMLlicenseAdd.cgi");
        Assert.Equal(HttpMethod.Post, add.Method);
        Assert.Equal("https", add.Scheme);
        Assert.Equal("manage2.cpanel.net", add.Host);
        Assert.Equal(443, add.Port);
        Assert.Equal(string.Empty, add.RawQuery);
        Assert.Equal(StubManage2Server.ExpectedAuthorization(), add.Authorization);
        Assert.Equal(ProviderHarness.SampleIp, add.Parameters["ip"]);
        Assert.Equal(ProviderHarness.PackageId, add.Parameters["packageid"]);
        Assert.Equal("0", add.Parameters["force"]);
        Assert.Equal("0", add.Parameters["dryrun"]);
        Assert.Equal("json", add.Parameters["output"]);
    }

    /// <summary>
    /// An order for an account with no group id in the server record names no group, so Manage2 uses the default one.
    /// </summary>
    [Fact]
    public async Task Issue_WithoutAGroup_NamesNoGroup()
    {
        await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        var add = Assert.Single(Harness.Stub.Requests, request => request.Path == "/XMLlicenseAdd.cgi");
        Assert.DoesNotContain("groupid", add.Parameters.Keys);
        Assert.Null(Harness.Stub.LastGroupId);
    }

    /// <summary>
    /// A repeated order buys one licence and answers the same reference every time, as the SDK contract demands.
    /// </summary>
    [Fact]
    public async Task Issue_Repeated_BuysOnceAndKeepsTheReference()
    {
        var first = await LicenceContract.AssertIssueIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.Issue(),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, Harness.Stub.Count(HttpMethod.Post, "XMLlicenseAdd.cgi"));
        Assert.Single(Harness.Stub.Licences);
    }

    /// <summary>
    /// A duplicate order, whose first answer was lost, finds the licence of this service on the address and sends no add.
    /// </summary>
    [Fact]
    public async Task Issue_ForAnAddressThatHoldsThisServicesLicence_AnswersAlreadyApplied()
    {
        var existing = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, ProviderHarness.Reference);

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(existing.Id, result.Value?.ProvisioningRef);
        Assert.Equal(0, Harness.Stub.Count(HttpMethod.Post, "XMLlicenseAdd.cgi"));
    }

    /// <summary>
    /// A licence on the address that carries other notes is another holder's, so the order is refused and nothing is
    /// bought.
    /// </summary>
    [Fact]
    public async Task Issue_ForAnAddressThatHoldsAnotherHoldersLicence_IsRefusedAsTaken()
    {
        Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, "another-service");

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AddressTaken, result.Reason);
        Assert.Equal(0, Harness.Stub.Count(HttpMethod.Post, "XMLlicenseAdd.cgi"));
    }

    /// <summary>
    /// A licence of another package on the address is refused as taken, even with the notes of this service.
    /// </summary>
    [Fact]
    public async Task Issue_ForAnAddressThatHoldsAnotherPackage_IsRefusedAsTaken()
    {
        Harness.Stub.AddLicence(ProviderHarness.SampleIp, "9", ProviderHarness.Reference);

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AddressTaken, result.Reason);
    }

    /// <summary>
    /// An expired licence frees its address: a new order is added.
    /// </summary>
    [Fact]
    public async Task Issue_ForAnAddressWithOnlyAnExpiredLicence_AddsANewOne()
    {
        Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.PackageId, "old-service", expired: true);

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(1, Harness.Stub.Count(HttpMethod.Post, "XMLlicenseAdd.cgi"));
    }

    /// <summary>
    /// A lookup that answers status 0 for an address with nothing on it is an empty address, not a fault.
    /// </summary>
    [Fact]
    public async Task Issue_WhenTheLookupAnswersStatusZeroForAnEmptyAddress_StillOrders()
    {
        Harness.Stub.EmptyLookupAnswersStatusZero = true;

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
    }

    /// <summary>
    /// A host name is refused before anything is sent: a cPanel licence is bound to an IP address.
    /// </summary>
    [Fact]
    public async Task Issue_ForAHostName_IsRefusedAsAnInvalidAddressAndSendsNothing()
    {
        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue("server.example.com"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AddressInvalid, result.Reason);
        Assert.Empty(Harness.Stub.Requests);
    }

    /// <summary>
    /// Manage2 licenses IPv4 addresses only, so an IPv6 address is refused before anything is sent.
    /// </summary>
    [Fact]
    public async Task Issue_ForAnIpv6Address_IsRefusedAsAnInvalidAddressAndSendsNothing()
    {
        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue("2606:4700:4700::1111"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AddressInvalid, result.Reason);
        Assert.Empty(Harness.Stub.Requests);
    }

    /// <summary>
    /// A binding built with the public constructor instead of the shared parser is checked again: a private or malformed
    /// value marked as an IP address is refused before anything is sent.
    /// </summary>
    /// <param name="value">The forged value.</param>
    [Theory]
    [InlineData("10.0.0.5")]
    [InlineData("127.0.0.1")]
    [InlineData("1.2.3.4&force=1")]
    [InlineData("")]
    public async Task Issue_ForABindingThatSkippedTheSharedRule_IsRefusedAndSendsNothing(string value)
    {
        var context = ProviderHarness.Issue() with { Binding = new LicenceBinding(LicenceBindingKind.IpAddress, value) };

        var result = await Harness.Provider.IssueLicenceAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AddressInvalid, result.Reason);
        Assert.Empty(Harness.Stub.Requests);
    }

    /// <summary>
    /// A package the account does not sell is told apart from other refusals by reading the package list, never the
    /// vendor's sentence.
    /// </summary>
    [Fact]
    public async Task Issue_ForAPackageTheAccountDoesNotSell_IsRefusedAsUnknown()
    {
        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(product: "999"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Empty(Harness.Stub.Licences);
    }

    /// <summary>
    /// A refusal Manage2 does not explain in a way that can be read is <c>Other</c>, and the vendor's sentence appears
    /// nowhere in the answer or the logs.
    /// </summary>
    [Fact]
    public async Task Issue_WhenTheVendorRejectsTheOrder_IsRefusedWithoutTheVendorsSentence()
    {
        Harness.Stub.RejectAdd = true;

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.DoesNotContain(Manage2Replies.VendorSentence, result.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Harness.Log.Lines, line => line.Contains(Manage2Replies.VendorSentence, StringComparison.Ordinal));
    }

    /// <summary>
    /// A vendor that cannot be reached is thrown, so the host keeps the service pending; nothing is reported active.
    /// </summary>
    [Fact]
    public async Task Issue_WhenTheVendorIsUnreachable_Throws()
    {
        Harness.Stub.Unreachable = true;

        var thrown = await Assert.ThrowsAsync<Manage2ApiException>(
            () => Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None));

        Assert.Equal(Manage2FailureKind.Unreachable, thrown.Kind);
        Assert.DoesNotContain("sample-host-that-must-not-leak", thrown.Message, StringComparison.Ordinal);
        Assert.Empty(Harness.Stub.Licences);
    }

    /// <summary>
    /// A vendor error on the add (a server error, a rate limit) is thrown with its kind, not turned into an outcome.
    /// </summary>
    /// <param name="status">The HTTP status the vendor answers.</param>
    /// <param name="kind">The kind the exception carries.</param>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, Manage2FailureKind.ServerError)]
    [InlineData(HttpStatusCode.TooManyRequests, Manage2FailureKind.RateLimited)]
    [InlineData(HttpStatusCode.BadRequest, Manage2FailureKind.Unexpected)]
    public async Task Issue_WhenTheVendorFailsTheAdd_Throws(HttpStatusCode status, Manage2FailureKind kind)
    {
        Harness.Stub.FailPath("XMLlicenseAdd.cgi", status);

        var thrown = await Assert.ThrowsAsync<Manage2ApiException>(
            () => Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None));

        Assert.Equal(kind, thrown.Kind);
        Assert.Empty(Harness.Stub.Licences);
    }

    /// <summary>
    /// Credentials the vendor refuses (HTTP 401) are an outcome: the order is refused as access denied.
    /// </summary>
    [Fact]
    public async Task Issue_WithCredentialsTheVendorRefuses_IsRefusedAsAccessDenied()
    {
        var server = ProviderHarness.Server(password: "Wrong-pass-0000");

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(server: server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// A server record that cannot be called safely (no credentials, no SSL, another host, a group id that is not one) is
    /// refused as access denied and nothing is sent.
    /// </summary>
    /// <param name="user">The user name.</param>
    /// <param name="password">The password.</param>
    /// <param name="useSsl">The SSL setting.</param>
    /// <param name="host">The host name.</param>
    /// <param name="groupId">The group id.</param>
    [Theory]
    [InlineData(null, StubManage2Server.Password, true, "manage2.cpanel.net", null)]
    [InlineData(StubManage2Server.User, null, true, "manage2.cpanel.net", null)]
    [InlineData("user:name", StubManage2Server.Password, true, "manage2.cpanel.net", null)]
    [InlineData(StubManage2Server.User, StubManage2Server.Password, false, "manage2.cpanel.net", null)]
    [InlineData(StubManage2Server.User, StubManage2Server.Password, true, "other.example.com", null)]
    [InlineData(StubManage2Server.User, StubManage2Server.Password, true, "manage2.cpanel.net", "not a group")]
    public async Task Issue_WithAnUnusableServerRecord_IsRefusedAndSendsNothing(
        string? user,
        string? password,
        bool useSsl,
        string host,
        string? groupId)
    {
        var server = ProviderHarness.Server(user, password, groupId, useSsl, host);

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(server: server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(Harness.Stub.Requests);
        Assert.Equal(0, Harness.Transport.ClientsCreated);
    }
}
