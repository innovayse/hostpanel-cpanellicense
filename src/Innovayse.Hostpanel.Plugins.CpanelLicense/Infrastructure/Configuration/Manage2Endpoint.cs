using System.Net.Http.Headers;
using System.Text;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure.Configuration;

/// <summary>
/// Where the Manage2 API answers and the reseller credentials the plugin signs its requests with. The API has one
/// address, <see cref="Manage2ConnectionDefaults.Host"/> over HTTPS on port <see cref="Manage2ConnectionDefaults.Port"/>,
/// and the plugin sends the credentials nowhere else: a server record that names another host or port gets no endpoint, so
/// a saved record can never steer the credentials to a stranger. A server saved without SSL gets no endpoint either, so
/// the credentials can never travel in clear text. The credentials are the Manage2 user name and password of the partner
/// (HTTP Basic authentication); they go only in the authorization header, never in an address, and never appear in
/// <see cref="ToString"/>. The account id of the server record, when set, is the group id new licences are added to.
/// </summary>
public sealed class Manage2Endpoint
{
    /// <summary>
    /// The scheme of the authorization header.
    /// </summary>
    private const string BasicScheme = "Basic";

    /// <summary>
    /// The character that separates the user name and the password in a Basic credential, which is why a user name may
    /// not hold it.
    /// </summary>
    private const char CredentialSeparator = ':';

    /// <summary>
    /// The separator between two query arguments.
    /// </summary>
    private const string ArgumentSeparator = "&";

    /// <summary>
    /// The separator between the name and the value of a query argument.
    /// </summary>
    private const string ValueSeparator = "=";

    /// <summary>
    /// The address of the API: the one host, HTTPS, the standard port.
    /// </summary>
    private static readonly Uri ApiAddress =
        new UriBuilder(Uri.UriSchemeHttps, Manage2ConnectionDefaults.Host, Manage2ConnectionDefaults.Port).Uri;

    /// <summary>
    /// The Basic credential (base 64 of user name, colon and password), kept private so only the header builder can read it.
    /// </summary>
    private readonly string _credential;

    /// <summary>
    /// Initializes the endpoint.
    /// </summary>
    /// <param name="credential">The base 64 Basic credential.</param>
    /// <param name="groupId">The group id licences are added to, or <see langword="null"/> for the default group.</param>
    private Manage2Endpoint(string credential, string? groupId)
    {
        _credential = credential;
        GroupId = groupId;
    }

    /// <summary>
    /// Gets the address of the API, ending at its root.
    /// </summary>
    public Uri BaseAddress => ApiAddress;

    /// <summary>
    /// Gets the group id new licences are added to, or <see langword="null"/> when the account's default group is used.
    /// </summary>
    public string? GroupId { get; }

    /// <summary>
    /// Builds the endpoint of a server the host saved.
    /// </summary>
    /// <param name="server">
    /// The server: host name, optional port, the SSL setting, the Manage2 user name and password, and the optional group
    /// id in the account id.
    /// </param>
    /// <returns>
    /// The endpoint, or <see langword="null"/> when a credential is missing or holds a control character, the user name
    /// holds a colon, the account id is set and is not a group id, the server is not saved with SSL, or the host name or
    /// the port is not the API's.
    /// </returns>
    public static Manage2Endpoint? TryCreate(PanelServerConnection server)
    {
        ArgumentNullException.ThrowIfNull(server);

        if (!server.UseSsl || !IsApiServer(server))
        {
            return null;
        }

        var user = server.Username?.Trim();
        var password = server.Password;
        if (string.IsNullOrEmpty(user) || user.Contains(CredentialSeparator) || user.Any(char.IsControl))
        {
            return null;
        }

        if (string.IsNullOrEmpty(password) || password.Any(char.IsControl))
        {
            return null;
        }

        var group = string.IsNullOrWhiteSpace(server.AccountId) ? null : server.AccountId.Trim();
        if (group is not null && !Manage2GroupIds.IsValid(group))
        {
            return null;
        }

        var credential = Convert.ToBase64String(Encoding.UTF8.GetBytes(user + CredentialSeparator + password));
        return new Manage2Endpoint(credential, group);
    }

    /// <summary>
    /// Builds the address of a call.
    /// </summary>
    /// <param name="path">The script, such as <c>XMLlicenseInfo.cgi</c>.</param>
    /// <param name="query">
    /// The query arguments in clear text; an argument with an empty value is written as its name alone, as the
    /// <c>expand</c> flag is documented.
    /// </param>
    /// <returns>The absolute address with the arguments escaped.</returns>
    public Uri Resolve(string path, IEnumerable<KeyValuePair<string, string>> query)
    {
        return new UriBuilder(BaseAddress) { Path = $"/{path}", Query = Encode(query) }.Uri;
    }

    /// <summary>
    /// Writes arguments as the text of a query string or of a form body.
    /// </summary>
    /// <param name="arguments">The arguments in clear text; an argument with an empty value is written as its name alone.</param>
    /// <returns>The escaped text, without a leading question mark.</returns>
    public static string Encode(IEnumerable<KeyValuePair<string, string>> arguments)
    {
        return string.Join(
            ArgumentSeparator,
            arguments.Select(pair => pair.Value.Length == 0
                ? Uri.EscapeDataString(pair.Key)
                : Uri.EscapeDataString(pair.Key) + ValueSeparator + Uri.EscapeDataString(pair.Value)));
    }

    /// <summary>
    /// Builds the authorization header of a request.
    /// </summary>
    /// <returns>The Basic header; its value is a secret.</returns>
    public AuthenticationHeaderValue Authorization()
    {
        return new AuthenticationHeaderValue(BasicScheme, _credential);
    }

    /// <summary>
    /// Describes the endpoint without its credentials, so a log line or a failed assertion cannot leak them.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"Manage2Endpoint {{ BaseAddress = {BaseAddress}, GroupId = {GroupId}, Credentials = *** }}";
    }

    /// <summary>
    /// Tells whether a saved server names the API: its host name, and no port or the standard one.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns><see langword="true"/> when requests to the server would reach the API and nothing else.</returns>
    private static bool IsApiServer(PanelServerConnection server)
    {
        var isApiHost = string.Equals(server.Hostname, Manage2ConnectionDefaults.Host, StringComparison.OrdinalIgnoreCase);
        return isApiHost && (server.Port is null || server.Port == Manage2ConnectionDefaults.Port);
    }
}
