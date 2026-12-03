using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Support;

/// <summary>
/// The provider wired the way the host wires it, with the real classes and only the outside faked: a stub Manage2 server
/// behind a fake transport, a recording logger and a clock the test controls. It is the one place a provider is built in
/// the tests, and it also builds the contexts the tests send. The host name is the real one of the API, as the plugin sends
/// nothing anywhere else; the stub answers in its place.
/// </summary>
internal sealed class ProviderHarness
{
    /// <summary>
    /// The host name of the saved server: the API's own, which the stub answers.
    /// </summary>
    public const string Host = "manage2.cpanel.net";

    /// <summary>
    /// The package every sample order is for; a cPanel and WHM package of the stub account.
    /// </summary>
    public const string PackageId = "8";

    /// <summary>
    /// The address every sample licence is for; a public address that stands for no real server.
    /// </summary>
    public const string SampleIp = "11.33.22.11";

    /// <summary>
    /// A second address, for a move.
    /// </summary>
    public const string OtherIp = "11.33.22.12";

    /// <summary>
    /// The host's reference of the sample service.
    /// </summary>
    public const string Reference = "service-42";

    /// <summary>
    /// The moment the clock starts at.
    /// </summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 30, 0, TimeSpan.Zero);

    /// <summary>
    /// Initializes the harness with an empty account.
    /// </summary>
    public ProviderHarness()
    {
        Stub = new StubManage2Server();
        Transport = new FakePanelTransport(Stub);
        Log = new RecordingLogger<CpanelLicenseProvisioningProvider>();
        Clock = new FakeTimeProvider(Now);
        Provider = new CpanelLicenseProvisioningProvider(
            new ConfigurationBuilder().Build(),
            Log,
            Transport,
            Clock);
    }

    /// <summary>
    /// Gets the stub Manage2 server.
    /// </summary>
    public StubManage2Server Stub { get; }

    /// <summary>
    /// Gets the fake transport.
    /// </summary>
    public FakePanelTransport Transport { get; }

    /// <summary>
    /// Gets the logger the provider writes to.
    /// </summary>
    public RecordingLogger<CpanelLicenseProvisioningProvider> Log { get; }

    /// <summary>
    /// Gets the clock.
    /// </summary>
    public FakeTimeProvider Clock { get; }

    /// <summary>
    /// Gets the provider under test.
    /// </summary>
    public CpanelLicenseProvisioningProvider Provider { get; }

    /// <summary>
    /// Builds the saved server of the stub, reached over HTTPS on the default port.
    /// </summary>
    /// <param name="user">The Manage2 user name; the stub accepts <see cref="StubManage2Server.User"/>.</param>
    /// <param name="password">The Manage2 password; the stub accepts <see cref="StubManage2Server.Password"/>.</param>
    /// <param name="groupId">The group id of the account id field, or <see langword="null"/> for none.</param>
    /// <param name="useSsl">The server's SSL setting.</param>
    /// <param name="host">The host name of the server record.</param>
    /// <returns>The server.</returns>
    public static PanelServerConnection Server(
        string? user = StubManage2Server.User,
        string? password = StubManage2Server.Password,
        string? groupId = null,
        bool useSsl = true,
        string host = Host)
    {
        return new PanelServerConnection(7, "reseller-one", host, null, null, useSsl, user, null, null, groupId, password);
    }

    /// <summary>
    /// Builds the service of a reference.
    /// </summary>
    /// <param name="reference">The licence's reference, or <see langword="null"/> for an order.</param>
    /// <returns>The service.</returns>
    public static PanelService Service(string? reference)
    {
        return new PanelService(42, reference);
    }

    /// <summary>
    /// Reads an address as the host does.
    /// </summary>
    /// <param name="text">The address or host name.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="InvalidOperationException">The text is not an acceptable address.</exception>
    public static LicenceBinding Binding(string text)
    {
        return LicenceBinding.TryParse(text, out var binding)
            ? binding
            : throw new InvalidOperationException("The sample address is not acceptable.");
    }

    /// <summary>
    /// Builds an order for the sample client.
    /// </summary>
    /// <param name="address">The address or host name to bind to.</param>
    /// <param name="product">The package id.</param>
    /// <param name="reference">The host's reference of the service.</param>
    /// <param name="server">The saved server, or <see langword="null"/> for the sample one.</param>
    /// <returns>The context.</returns>
    public static LicenceIssueContext Issue(
        string address = SampleIp,
        string product = PackageId,
        string reference = Reference,
        PanelServerConnection? server = null)
    {
        return new LicenceIssueContext(
            server ?? Server(),
            Service(null),
            new PanelClientRef("client-1", "owner@example.test", "Sample Client"),
            product,
            Binding(address),
            reference);
    }

    /// <summary>
    /// Builds the context of a licence the host holds a reference for.
    /// </summary>
    /// <param name="licenceId">The licence id, or <see langword="null"/> when the host has none.</param>
    /// <param name="server">The saved server, or <see langword="null"/> for the sample one.</param>
    /// <returns>The context.</returns>
    public static PanelAccountContext On(string? licenceId, PanelServerConnection? server = null)
    {
        return new PanelAccountContext(server ?? Server(), Service(licenceId));
    }

    /// <summary>
    /// Builds a move of a licence to an address.
    /// </summary>
    /// <param name="licenceId">The licence id, or <see langword="null"/> when the host has none.</param>
    /// <param name="address">The address or host name to move to.</param>
    /// <returns>The context.</returns>
    public static LicenceRebindContext Rebind(string? licenceId, string address)
    {
        return new LicenceRebindContext(Server(), Service(licenceId), PackageId, Binding(address), Reference);
    }

    /// <summary>
    /// Builds the cancel of a licence.
    /// </summary>
    /// <param name="licenceId">The licence id, or <see langword="null"/> when the host has none.</param>
    /// <param name="server">The saved server, or <see langword="null"/> for the sample one.</param>
    /// <returns>The context.</returns>
    public static PanelTerminateContext Cancel(string? licenceId, PanelServerConnection? server = null)
    {
        return new PanelTerminateContext(server ?? Server(), Service(licenceId), "client typed words that must not reach the vendor");
    }
}
