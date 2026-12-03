namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure;

/// <summary>
/// One call to the API, described before it is sent. A read is a GET with its arguments in the address; a change is a
/// POST with its arguments in a form body, so a change never shows in an address a proxy might log.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Operation">
/// The label of the call, one of <c>Manage2Operations</c>, used in log lines and exception messages.
/// </param>
/// <param name="Path">The script, below the host.</param>
/// <param name="Parameters">The arguments in clear text; the output format is added by the sender.</param>
internal sealed record Manage2Call(
    HttpMethod Method,
    string Operation,
    string Path,
    IReadOnlyList<KeyValuePair<string, string>> Parameters)
{
    /// <summary>
    /// Describes a read.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The script.</param>
    /// <param name="parameters">The arguments.</param>
    /// <returns>The call.</returns>
    public static Manage2Call Read(string operation, string path, IReadOnlyList<KeyValuePair<string, string>> parameters)
    {
        return new Manage2Call(HttpMethod.Get, operation, path, parameters);
    }

    /// <summary>
    /// Describes a call that changes something.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The script.</param>
    /// <param name="parameters">The arguments.</param>
    /// <returns>The call.</returns>
    public static Manage2Call Change(string operation, string path, IReadOnlyList<KeyValuePair<string, string>> parameters)
    {
        return new Manage2Call(HttpMethod.Post, operation, path, parameters);
    }
}
