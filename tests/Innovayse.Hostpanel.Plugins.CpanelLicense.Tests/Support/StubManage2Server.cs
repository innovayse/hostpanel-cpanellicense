using System.Globalization;
using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Support;

/// <summary>
/// An in-process stand-in for the Manage2 server: a handler the fake transport hands to the plugin's client, so no test
/// touches a network. It keeps the licences, packages and groups of a reseller account, answers the seven functions the
/// plugin calls with the bodies of <see cref="Manage2Replies"/> (shaped like the vendor documentation's examples), checks
/// the Basic credentials, and records every request. The SDK ships no stub HTTP server for plugin tests, so this is the
/// repository's own, as the fake platforms of the other plugins are.
/// </summary>
internal sealed class StubManage2Server : HttpMessageHandler
{
    /// <summary>
    /// The user name the stub accepts; synthetic.
    /// </summary>
    public const string User = "sample-partner";

    /// <summary>
    /// The password the stub accepts; synthetic.
    /// </summary>
    public const string Password = "Sample-pass-4471";

    /// <summary>
    /// The licences, in the order they were added.
    /// </summary>
    private readonly List<StubLicence> _licences = [];

    /// <summary>
    /// The requests received, in order.
    /// </summary>
    private readonly List<RecordedRequest> _requests = [];

    /// <summary>
    /// The HTTP status to answer for a path instead of the normal answer.
    /// </summary>
    private readonly Dictionary<string, HttpStatusCode> _statusByPath = new(StringComparer.Ordinal);

    /// <summary>
    /// The number the next licence id is built from.
    /// </summary>
    private int _nextId = 7000001;

    /// <summary>
    /// Initializes the stub with the packages and groups of a sample reseller account.
    /// </summary>
    public StubManage2Server()
    {
        Packages =
        [
            ("8", "cPanel Premier", 1, 1),
            ("9", "cPanel Solo", 1, 1),
            ("12", "Business Email", 4, 1),
            ("13", "cPanel Retired", 1, 0),
        ];
        Groups = [("013", "main"), ("G294658", "second")];
    }

    /// <summary>
    /// Gets or sets the packages the account sells, as id, name, product type and valid flag.
    /// </summary>
    public List<(string Id, string Name, int ProductType, int Valid)> Packages { get; set; }

    /// <summary>
    /// Gets or sets the groups of the account, as id and name.
    /// </summary>
    public List<(string Id, string Name)> Groups { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether the stub behaves as if it could not be reached.
    /// </summary>
    public bool Unreachable { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether an add is answered with <c>status</c> 0.
    /// </summary>
    public bool RejectAdd { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether an expiry is answered with <c>status</c> 0 and changes nothing.
    /// </summary>
    public bool RejectExpire { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether a move is answered with <c>status</c> 0 and changes nothing.
    /// </summary>
    public bool RejectTransfer { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether a move that happened is answered with <c>status</c> 0, as the
    /// documentation's own JSON example does.
    /// </summary>
    public bool TransferAnswersStatusZero { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether a move gives the licence a new id.
    /// </summary>
    public bool TransferChangesId { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether a lookup of an address with no licence is answered with <c>status</c> 0.
    /// </summary>
    public bool EmptyLookupAnswersStatusZero { get; set; }

    /// <summary>
    /// Gets the licences the stub holds.
    /// </summary>
    public IReadOnlyList<StubLicence> Licences => _licences;

    /// <summary>
    /// Gets the requests the stub received, in order.
    /// </summary>
    public IReadOnlyList<RecordedRequest> Requests => _requests;

    /// <summary>
    /// Gets the group id the last add named, or <see langword="null"/> when it named none.
    /// </summary>
    public string? LastGroupId { get; private set; }

    /// <summary>
    /// Adds a licence the account already holds, as if it had been ordered earlier.
    /// </summary>
    /// <param name="ip">The address.</param>
    /// <param name="packageId">The package id.</param>
    /// <param name="notes">The external notes, or <see langword="null"/>.</param>
    /// <param name="expired">Whether the licence is expired.</param>
    /// <returns>The licence.</returns>
    public StubLicence AddLicence(string ip, string packageId, string? notes, bool expired = false)
    {
        var licence = new StubLicence
        {
            Id = NextId(),
            Ip = ip,
            PackageId = packageId,
            Notes = notes,
            Expired = expired,
        };
        _licences.Add(licence);
        return licence;
    }

    /// <summary>
    /// Makes the stub answer a path with an HTTP status instead of its normal answer.
    /// </summary>
    /// <param name="path">The script, such as <c>XMLlicenseAdd.cgi</c>.</param>
    /// <param name="status">The status.</param>
    public void FailPath(string path, HttpStatusCode status)
    {
        _statusByPath["/" + path] = status;
    }

    /// <summary>
    /// Counts the requests sent to a script.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="path">The script, such as <c>XMLlicenseAdd.cgi</c>.</param>
    /// <returns>The number of requests.</returns>
    public int Count(HttpMethod method, string path)
    {
        return _requests.Count(request => request.Method == method && request.Path == "/" + path);
    }

    /// <summary>
    /// Builds the Basic authorization header the stub accepts.
    /// </summary>
    /// <returns>The header value.</returns>
    public static string ExpectedAuthorization()
    {
        return "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(User + ":" + Password));
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Unreachable)
        {
            throw new HttpRequestException("connection refused by sample-host-that-must-not-leak:443");
        }

        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var parameters = Parse(uri.Query.TrimStart('?')).Concat(Parse(body)).ToDictionary(pair => pair.Key, pair => pair.Value);
        var authorization = request.Headers.Authorization?.ToString() ?? string.Empty;
        _requests.Add(new RecordedRequest(
            request.Method,
            uri.Scheme,
            uri.Host,
            uri.Port,
            uri.AbsolutePath,
            uri.Query,
            parameters,
            body,
            authorization));

        if (!string.Equals(authorization, ExpectedAuthorization(), StringComparison.Ordinal))
        {
            return Answer(request, HttpStatusCode.Unauthorized, "unauthorised");
        }

        if (_statusByPath.TryGetValue(uri.AbsolutePath, out var status))
        {
            return Answer(request, status, "error");
        }

        return Answer(request, HttpStatusCode.OK, Route(uri.AbsolutePath, parameters));
    }

    /// <summary>
    /// Builds an answer that came from the request's own address.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Answer(HttpRequestMessage request, HttpStatusCode status, string body)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
            RequestMessage = request,
        };
    }

    /// <summary>
    /// Reads the arguments of a query string or a form body.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The names and values, decoded.</returns>
    private static IEnumerable<KeyValuePair<string, string>> Parse(string text)
    {
        foreach (var part in text.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var at = part.IndexOf('=', StringComparison.Ordinal);
            var name = at < 0 ? part : part[..at];
            var value = at < 0 ? string.Empty : part[(at + 1)..];
            yield return new KeyValuePair<string, string>(
                Uri.UnescapeDataString(name.Replace('+', ' ')),
                Uri.UnescapeDataString(value.Replace('+', ' ')));
        }
    }

    /// <summary>
    /// Answers the function a path names.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <param name="parameters">The arguments.</param>
    /// <returns>The body.</returns>
    private string Route(string path, IReadOnlyDictionary<string, string> parameters)
    {
        return path switch
        {
            "/XMLlicenseAdd.cgi" => Add(parameters),
            "/XMLRawlookup.cgi" => Lookup(parameters),
            "/XMLlicenseInfo.cgi" => Info(parameters),
            "/XMLlicenseExpire.cgi" => Expire(parameters),
            "/XMLtransfer.cgi" => Transfer(parameters),
            "/XMLpackageInfo.cgi" => Manage2Replies.Packages(Packages),
            "/XMLgroupInfo.cgi" => Manage2Replies.Groups(Groups),
            _ => Manage2Replies.Failed(),
        };
    }

    /// <summary>
    /// Adds a licence unless the address already holds an active one, the package is unknown, or the stub is told to
    /// reject it.
    /// </summary>
    /// <param name="parameters">The arguments.</param>
    /// <returns>The body.</returns>
    private string Add(IReadOnlyDictionary<string, string> parameters)
    {
        var ip = parameters.GetValueOrDefault("ip", string.Empty);
        var package = parameters.GetValueOrDefault("packageid", string.Empty);
        var taken = _licences.Any(licence => licence.Ip == ip && !licence.Expired);
        var known = Packages.Any(candidate => candidate.Id == package && candidate.Valid == 1);
        if (RejectAdd || taken || !known)
        {
            return Manage2Replies.Failed();
        }

        LastGroupId = parameters.GetValueOrDefault("groupid");
        var added = AddLicence(ip, package, parameters.GetValueOrDefault("external_notes"));
        return Manage2Replies.Added(added.Id, ip);
    }

    /// <summary>
    /// Looks the licences of an address up.
    /// </summary>
    /// <param name="parameters">The arguments.</param>
    /// <returns>The body.</returns>
    private string Lookup(IReadOnlyDictionary<string, string> parameters)
    {
        var ip = parameters.GetValueOrDefault("ip", string.Empty);
        var found = _licences.Where(licence => licence.Ip == ip).ToList();
        return found.Count == 0 && EmptyLookupAnswersStatusZero ? Manage2Replies.Failed() : Manage2Replies.Lookup(found);
    }

    /// <summary>
    /// Lists the licences of a state, or the one with an id.
    /// </summary>
    /// <param name="parameters">The arguments.</param>
    /// <returns>The body.</returns>
    private string Info(IReadOnlyDictionary<string, string> parameters)
    {
        var expired = parameters.GetValueOrDefault("expired") == "1";
        var id = parameters.GetValueOrDefault("liscid");
        var listed = _licences.Where(licence => licence.Expired == expired && (id is null || licence.Id == id));
        return Manage2Replies.Info(listed);
    }

    /// <summary>
    /// Expires an active licence.
    /// </summary>
    /// <param name="parameters">The arguments.</param>
    /// <returns>The body.</returns>
    private string Expire(IReadOnlyDictionary<string, string> parameters)
    {
        var id = parameters.GetValueOrDefault("liscid", string.Empty);
        var licence = _licences.FirstOrDefault(candidate => candidate.Id == id && !candidate.Expired);
        if (RejectExpire || licence is null)
        {
            return Manage2Replies.Failed();
        }

        licence.Expired = true;
        return Manage2Replies.Expired(id);
    }

    /// <summary>
    /// Moves the licence of a package from one address to another.
    /// </summary>
    /// <param name="parameters">The arguments.</param>
    /// <returns>The body.</returns>
    private string Transfer(IReadOnlyDictionary<string, string> parameters)
    {
        var oldIp = parameters.GetValueOrDefault("oldip", string.Empty);
        var newIp = parameters.GetValueOrDefault("newip", string.Empty);
        var package = parameters.GetValueOrDefault("packageid", string.Empty);
        var licence = _licences.FirstOrDefault(candidate => candidate.Ip == oldIp && candidate.PackageId == package && !candidate.Expired);
        var targetTaken = _licences.Any(candidate => candidate.Ip == newIp && !candidate.Expired);
        if (RejectTransfer || licence is null || targetTaken)
        {
            return Manage2Replies.Failed();
        }

        licence.Ip = newIp;
        if (TransferChangesId)
        {
            licence.Id = NextId();
        }

        return Manage2Replies.Transferred(TransferAnswersStatusZero ? 0 : 1, oldIp, newIp);
    }

    /// <summary>
    /// Builds the id of the next licence.
    /// </summary>
    /// <returns>The id.</returns>
    private string NextId()
    {
        return (_nextId++).ToString(CultureInfo.InvariantCulture);
    }
}
