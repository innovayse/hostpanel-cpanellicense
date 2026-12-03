using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Application;

/// <summary>
/// The connection test: a read that changes nothing, and an answer, never an exception, whatever the vendor does.
/// </summary>
public sealed class CpanelLicenseConnectionTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Working credentials connect, with one read of the group list and no change.
    /// </summary>
    [Fact]
    public async Task Test_WithWorkingCredentials_Connects()
    {
        var result = await LicenceContract.AssertTestConnectionAnswersAsync(
            Harness.Provider,
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        var read = Assert.Single(Harness.Stub.Requests);
        Assert.Equal(HttpMethod.Get, read.Method);
        Assert.Equal("/XMLgroupInfo.cgi", read.Path);
    }

    /// <summary>
    /// A group id of the server record that the account holds still connects.
    /// </summary>
    [Fact]
    public async Task Test_WithAGroupTheAccountHolds_Connects()
    {
        var result = await Harness.Provider.TestLicenceConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server(groupId: "013")),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
    }

    /// <summary>
    /// A group id the account does not hold is a configuration problem.
    /// </summary>
    [Fact]
    public async Task Test_WithAGroupTheAccountDoesNotHold_IsNotConfigured()
    {
        var result = await Harness.Provider.TestLicenceConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server(groupId: "G000000")),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
    }

    /// <summary>
    /// Credentials the vendor refuses fail authentication.
    /// </summary>
    [Fact]
    public async Task Test_WithCredentialsTheVendorRefuses_FailsAuthentication()
    {
        var result = await Harness.Provider.TestLicenceConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server(password: "Wrong-pass-0000")),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
    }

    /// <summary>
    /// A vendor that cannot be reached, or answers with a server error, is an outcome, not an exception.
    /// </summary>
    /// <param name="unreachable">Whether the stub cannot be reached; otherwise it answers HTTP 500.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Test_WhenTheVendorFails_IsUnreachable(bool unreachable)
    {
        Harness.Stub.Unreachable = unreachable;
        Harness.Stub.FailPath("XMLgroupInfo.cgi", HttpStatusCode.InternalServerError);

        var result = await LicenceContract.AssertTestConnectionAnswersAsync(
            Harness.Provider,
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>
    /// A server record without credentials is not configured, and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Test_WithoutCredentials_IsNotConfiguredAndSendsNothing()
    {
        var result = await Harness.Provider.TestLicenceConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server(user: null, password: null)),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
        Assert.Empty(Harness.Stub.Requests);
    }
}
