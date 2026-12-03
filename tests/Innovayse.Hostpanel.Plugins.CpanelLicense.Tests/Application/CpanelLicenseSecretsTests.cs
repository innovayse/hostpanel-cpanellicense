using System.Net;
using System.Text;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Application;

/// <summary>
/// The credentials never leave the authorization header: not into an address, a result, an exception message or a log
/// line. Neither does a sentence of the vendor.
/// </summary>
public sealed class CpanelLicenseSecretsTests
{
    /// <summary>
    /// The Basic credential as it travels, which is also a secret.
    /// </summary>
    private static readonly string Encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(StubManage2Server.User + ":" + StubManage2Server.Password));

    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Whatever the plugin does, including every failure, no address, log line, result or exception message holds the
    /// password, the encoded credential or a sentence of the vendor, and only the authorization header carries them.
    /// </summary>
    [Fact]
    public async Task EveryOperation_KeepsTheCredentialsAndTheVendorsSentencesOutOfEverythingButTheHeader()
    {
        var outputs = new List<string>();
        var licence = Harness.Stub.AddLicence(ProviderHarness.OtherIp, ProviderHarness.PackageId, "other");
        outputs.Add((await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None)).ToString());
        outputs.Add((await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(ProviderHarness.OtherIp), CancellationToken.None)).ToString());
        outputs.Add((await Harness.Provider.GetLicenceAsync(ProviderHarness.On(licence.Id), CancellationToken.None)).ToString());
        outputs.Add((await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind(licence.Id, "11.33.22.13"), CancellationToken.None)).ToString());
        outputs.Add((await Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel(licence.Id), CancellationToken.None)).ToString());
        outputs.Add((await Harness.Provider.ListLicenceProductsAsync(new LicenceCatalogContext(ProviderHarness.Server()), CancellationToken.None)).ToString());
        outputs.Add((await Harness.Provider.TestLicenceConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server()), CancellationToken.None)).ToString());

        Harness.Stub.RejectAdd = true;
        outputs.Add((await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue("11.33.22.14"), CancellationToken.None)).ToString());
        Harness.Stub.RejectAdd = false;
        foreach (var status in new[] { HttpStatusCode.InternalServerError, HttpStatusCode.TooManyRequests, HttpStatusCode.Found })
        {
            Harness.Stub.FailPath("XMLRawlookup.cgi", status);
            var thrown = await Assert.ThrowsAsync<Manage2ApiException>(
                () => Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue("11.33.22.15"), CancellationToken.None));
            outputs.Add(thrown.ToString());
        }

        Harness.Stub.Unreachable = true;
        var unreachable = await Assert.ThrowsAsync<Manage2ApiException>(
            () => Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel(licence.Id), CancellationToken.None));
        outputs.Add(unreachable.ToString());
        outputs.AddRange(Harness.Log.Lines);

        foreach (var text in outputs)
        {
            Assert.DoesNotContain(StubManage2Server.Password, text, StringComparison.Ordinal);
            Assert.DoesNotContain(Encoded, text, StringComparison.Ordinal);
            Assert.DoesNotContain(Manage2Replies.VendorSentence, text, StringComparison.Ordinal);
            Assert.DoesNotContain("sample-host-that-must-not-leak", text, StringComparison.Ordinal);
        }

        foreach (var request in Harness.Stub.Requests)
        {
            Assert.DoesNotContain(StubManage2Server.Password, request.RawQuery + request.Body, StringComparison.Ordinal);
            Assert.DoesNotContain(StubManage2Server.User, request.RawQuery + request.Body, StringComparison.Ordinal);
            Assert.DoesNotContain(Encoded, request.RawQuery + request.Body, StringComparison.Ordinal);
            Assert.Equal(StubManage2Server.ExpectedAuthorization(), request.Authorization);
        }
    }

    /// <summary>
    /// The SDK's own check finds no secret in the printed form of the server record or of a result.
    /// </summary>
    [Fact]
    public async Task Results_HoldNoSecret()
    {
        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        LicenceContract.AssertHidesSecrets(result, StubManage2Server.Password, Encoded);
        LicenceContract.AssertHidesSecrets(ProviderHarness.Server(), StubManage2Server.Password, Encoded);
    }

    /// <summary>
    /// The provider logs only fixed words: the label of a call and an HTTP status.
    /// </summary>
    [Fact]
    public async Task Logs_AreFixedWordsOnly()
    {
        var server = ProviderHarness.Server(password: "Wrong-pass-0000");

        await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(server: server), CancellationToken.None);

        var line = Assert.Single(Harness.Log.Lines);
        Assert.Equal("Manage2 find licences was refused (HTTP 401).", line);
    }
}
