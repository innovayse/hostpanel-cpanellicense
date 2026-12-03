using System.Text;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Infrastructure;

/// <summary>
/// The endpoint: where the credentials may go, how they are sent, and that they never print.
/// </summary>
public sealed class Manage2EndpointTests
{
    /// <summary>
    /// A server record that names the API gets an endpoint at the API's one address, with the group id it holds.
    /// </summary>
    [Fact]
    public void TryCreate_ForTheApiServer_BuildsTheEndpoint()
    {
        var endpoint = Manage2Endpoint.TryCreate(ProviderHarness.Server(groupId: " 013 "));

        Assert.NotNull(endpoint);
        Assert.Equal(new Uri("https://manage2.cpanel.net/"), endpoint.BaseAddress);
        Assert.Equal("013", endpoint.GroupId);
    }

    /// <summary>
    /// The port may be left empty or be the standard one, and the host name is compared without regard to case.
    /// </summary>
    [Fact]
    public void TryCreate_AcceptsTheStandardPortAndAnyCaseOfTheHost()
    {
        var server = new PanelServerConnection(7, "r", "MANAGE2.cpanel.net", null, 443, true, "user", null, null, null, "password");

        Assert.NotNull(Manage2Endpoint.TryCreate(server));
    }

    /// <summary>
    /// A record that would send the credentials somewhere else, or in clear text, or that has none, gets no endpoint.
    /// </summary>
    /// <param name="host">The host name.</param>
    /// <param name="port">The port.</param>
    /// <param name="useSsl">The SSL setting.</param>
    /// <param name="user">The user name.</param>
    /// <param name="password">The password.</param>
    [Theory]
    [InlineData("other.example.com", null, true, "user", "password")]
    [InlineData("manage2.cpanel.net", 8443, true, "user", "password")]
    [InlineData("manage2.cpanel.net", null, false, "user", "password")]
    [InlineData("manage2.cpanel.net", null, true, null, "password")]
    [InlineData("manage2.cpanel.net", null, true, "  ", "password")]
    [InlineData("manage2.cpanel.net", null, true, "us:er", "password")]
    [InlineData("manage2.cpanel.net", null, true, "us\ner", "password")]
    [InlineData("manage2.cpanel.net", null, true, "user", null)]
    [InlineData("manage2.cpanel.net", null, true, "user", "pass\nword")]
    public void TryCreate_ForAnUnsafeOrIncompleteRecord_BuildsNothing(string host, int? port, bool useSsl, string? user, string? password)
    {
        var server = new PanelServerConnection(7, "r", host, null, port, useSsl, user, null, null, null, password);

        Assert.Null(Manage2Endpoint.TryCreate(server));
    }

    /// <summary>
    /// A password that holds a colon or a space is kept whole in the Basic credential, which is read back as it was.
    /// </summary>
    [Fact]
    public void Authorization_IsTheBasicCredentialOfUserAndPassword()
    {
        var server = new PanelServerConnection(7, "r", "manage2.cpanel.net", null, null, true, "partner", null, null, null, "pa:ss word");

        var header = Manage2Endpoint.TryCreate(server)?.Authorization();

        Assert.NotNull(header);
        Assert.Equal("Basic", header.Scheme);
        Assert.Equal("partner:pa:ss word", Encoding.UTF8.GetString(Convert.FromBase64String(header.Parameter ?? string.Empty)));
    }

    /// <summary>
    /// The printed form of an endpoint holds neither the password nor the encoded credential.
    /// </summary>
    [Fact]
    public void ToString_HidesTheCredentials()
    {
        var endpoint = Manage2Endpoint.TryCreate(ProviderHarness.Server());

        var text = endpoint?.ToString() ?? string.Empty;

        Assert.DoesNotContain(StubManage2Server.Password, text, StringComparison.Ordinal);
        Assert.DoesNotContain(StubManage2Server.ExpectedAuthorization()[6..], text, StringComparison.Ordinal);
        Assert.Contains("***", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// A flag has no value and is written as its name alone; other arguments are escaped.
    /// </summary>
    [Fact]
    public void Encode_WritesAFlagAsItsNameAndEscapesTheRest()
    {
        var text = Manage2Endpoint.Encode(
        [
            new KeyValuePair<string, string>("expand", string.Empty),
            new KeyValuePair<string, string>("external_notes", "a b&c"),
        ]);

        Assert.Equal("expand&external_notes=a%20b%26c", text);
    }
}
