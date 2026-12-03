using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Application;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests;

/// <summary>
/// The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.
/// </summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names matched exactly, numbers read from numbers
    /// only, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Loads the manifest as written in the repository.
    /// </summary>
    /// <returns>The manifest.</returns>
    /// <exception cref="InvalidOperationException">The text is not a manifest.</exception>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(RepositoryFiles.ReadManifestText(), Options)
            ?? throw new InvalidOperationException("plugin.json is empty.");
    }

    /// <summary>
    /// The manifest declares version 2, a provisioning plugin owned by Innovayse, and the id the provider names.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresAV2ProvisioningPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Provisioning, manifest.Type);
        Assert.Equal(CpanelLicenseProvisioningProvider.PluginId, manifest.Id);
        Assert.Equal("cpanellicense", manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("Innovayse", manifest.Author);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The manifest promises the licence capability and nothing else, and lists a well formed server module.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheLicenceCapabilityAndAServerModule()
    {
        var manifest = Load();

        Assert.Equal(new[] { PluginCapabilities.Licence }, manifest.Capabilities.ToArray());
        Assert.Equal("licence", PluginCapabilities.Licence);
        Assert.Equal(new[] { "cpanellicense" }, manifest.ServerModules.ToArray());
        Assert.Empty(PluginServerModules.Validate(manifest.ServerModules));
    }

    /// <summary>
    /// The account id of the server form is labelled as the group id, which is what the plugin reads it as.
    /// </summary>
    [Fact]
    public void Manifest_LabelsTheAccountIdAsTheGroupId()
    {
        var label = Load().ServerAccountIdLabel;

        Assert.NotNull(label);
        Assert.Equal("Group ID", label);
        Assert.InRange(label.Length, 1, PluginManifest.MaxServerAccountIdLabelLength);
    }

    /// <summary>
    /// The entry point names the provider class, which implements the licence interface and no panel contract.
    /// </summary>
    [Fact]
    public void Manifest_EntryPointIsTheLicenceProvider()
    {
        var type = typeof(CpanelLicenseProvisioningProvider).Assembly.GetType(Load().EntryPoint);

        Assert.Equal(typeof(CpanelLicenseProvisioningProvider), type);
        Assert.True(typeof(ILicenceProviderPlugin).IsAssignableFrom(type));
        Assert.True(typeof(IProvisioningPlugin).IsAssignableFrom(type));
        Assert.False(typeof(IProvisioningPanelPlugin).IsAssignableFrom(type));
    }

    /// <summary>
    /// The provider has the one public constructor the host activates, and it takes the configuration and the transport
    /// the host always hands over.
    /// </summary>
    [Fact]
    public void Provider_HasOnePublicConstructorThatTakesTheConfigurationAndTheTransport()
    {
        var constructor = Assert.Single(typeof(CpanelLicenseProvisioningProvider).GetConstructors());

        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType.Name == "IConfiguration");
        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType == typeof(IPanelTransport));
    }

    /// <summary>
    /// The plugin has no settings of its own: everything it needs is in the server record.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresNoSettings()
    {
        using var manifest = RepositoryFiles.ReadManifest();

        Assert.False(manifest.RootElement.TryGetProperty("settings", out _));
    }

    /// <summary>
    /// The manifest version equals the assembly version, so a release cannot ship a stale manifest.
    /// </summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(CpanelLicenseProvisioningProvider).Assembly.GetName().Version;

        Assert.NotNull(assemblyVersion);
        Assert.Equal(
            Version.Parse(Load().Version),
            new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>
    /// The plugin compiles against the SDK major the host requires.
    /// </summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(CpanelLicenseProvisioningProvider).Assembly
            .GetReferencedAssemblies()
            .Single(name => name.Name == "Hostpanel.Sdk");

        Assert.NotNull(sdk.Version);
        Assert.Equal(3, sdk.Version.Major);
    }

    /// <summary>
    /// The manifest the build copies beside the plugin is the one written in the repository.
    /// </summary>
    [Fact]
    public void Manifest_CopiedBesideTheAssembly_IsTheRepositoryManifest()
    {
        var copied = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json"));

        Assert.Equal(RepositoryFiles.ReadManifestText(), copied);
    }
}
