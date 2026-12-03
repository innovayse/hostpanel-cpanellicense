namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Support;

/// <summary>
/// One request the plugin sent to the stub Manage2 server, captured for assertions.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Scheme">The scheme of the address, <c>https</c> or <c>http</c>.</param>
/// <param name="Host">The host the request was addressed to.</param>
/// <param name="Port">The port the request was addressed to.</param>
/// <param name="Path">The absolute path, such as <c>/XMLlicenseAdd.cgi</c>.</param>
/// <param name="RawQuery">The query exactly as sent.</param>
/// <param name="Parameters">
/// The arguments of the call, names and values decoded: the query of a read, the form body of a change.
/// </param>
/// <param name="Body">The body as sent; empty when there was none.</param>
/// <param name="Authorization">The authorization header as sent; empty when the request carried none.</param>
internal sealed record RecordedRequest(
    HttpMethod Method,
    string Scheme,
    string Host,
    int Port,
    string Path,
    string RawQuery,
    IReadOnlyDictionary<string, string> Parameters,
    string Body,
    string Authorization);
