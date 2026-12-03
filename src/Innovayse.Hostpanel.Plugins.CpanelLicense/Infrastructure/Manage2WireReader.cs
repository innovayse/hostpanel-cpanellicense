using System.Globalization;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure;

/// <summary>
/// Reads the JSON the Manage2 functions answer into Domain types. The documentation shows the same member as a number in
/// one example and as a string in another (<c>licenseid</c>, <c>status</c>, <c>groupid</c>), so a value is read as text
/// from either, and a member that is missing or null is simply absent. Nothing the platform wrote in prose
/// (<c>reason</c>) is ever read.
/// </summary>
internal static class Manage2WireReader
{
    /// <summary>
    /// The member that is 1 for a success and 0 for a failure.
    /// </summary>
    private const string StatusMember = "status";

    /// <summary>
    /// The member of an expiry answer that is <c>OK</c> when the licence expired.
    /// </summary>
    private const string ResultMember = "result";

    /// <summary>
    /// The value of <see cref="ResultMember"/> that says the licence expired.
    /// </summary>
    private const string ResultOk = "OK";

    /// <summary>
    /// The member that holds the licence id.
    /// </summary>
    private const string LicenceIdMember = "licenseid";

    /// <summary>
    /// The member of a lookup answer that holds the licences.
    /// </summary>
    private const string LookupMember = "license";

    /// <summary>
    /// The member of a licence list answer that holds the licences, keyed by name.
    /// </summary>
    private const string InfoMember = "licenses";

    /// <summary>
    /// The member of a package list answer, with <c>expand</c>, that holds the packages.
    /// </summary>
    private const string PackageMember = "package";

    /// <summary>
    /// The member of a group list answer, with <c>expand</c>, that holds the groups.
    /// </summary>
    private const string GroupMember = "group";

    /// <summary>
    /// The value that stands for a flag that is off, in a member that is otherwise a date.
    /// </summary>
    private const string Zero = "0";

    /// <summary>
    /// Tells whether an answer says it succeeded.
    /// </summary>
    /// <param name="root">The root of the answer.</param>
    /// <returns><see langword="true"/> when <c>status</c> is 1.</returns>
    public static bool Succeeded(JsonElement root)
    {
        return root.TryGetProperty(StatusMember, out var status) && IsOne(status);
    }

    /// <summary>
    /// Tells whether an expiry answer says the licence expired: it succeeded and <c>result</c> is <c>OK</c>.
    /// </summary>
    /// <param name="root">The root of the answer.</param>
    /// <returns><see langword="true"/> when the licence expired.</returns>
    public static bool Expired(JsonElement root)
    {
        return Succeeded(root) && string.Equals(Text(root, ResultMember), ResultOk, StringComparison.Ordinal);
    }

    /// <summary>
    /// Reads the id of the licence an add answered.
    /// </summary>
    /// <param name="operation">The label of the call, for a failure.</param>
    /// <param name="root">The root of the answer.</param>
    /// <returns>The licence id.</returns>
    /// <exception cref="Manage2ApiException">The answer holds no licence id.</exception>
    public static string ReadAddedLicenceId(string operation, JsonElement root)
    {
        return Text(root, LicenceIdMember)
            ?? throw new Manage2ApiException(Manage2FailureKind.Unexpected, operation, "the answer holds no licence id");
    }

    /// <summary>
    /// Reads the licences of a lookup by IP address: the <c>license</c> members, an array of objects.
    /// </summary>
    /// <param name="operation">The label of the call, for a failure.</param>
    /// <param name="root">The root of the answer.</param>
    /// <returns>The licences; empty when the answer holds none.</returns>
    /// <exception cref="Manage2ApiException">A licence is incomplete.</exception>
    public static IReadOnlyList<Manage2Licence> ReadLookup(string operation, JsonElement root)
    {
        return Objects(root, LookupMember).Select(item => ReadLicence(operation, item)).ToList();
    }

    /// <summary>
    /// Reads the licences of a licence list: the <c>licenses</c> member, an object keyed by licence name.
    /// </summary>
    /// <param name="operation">The label of the call, for a failure.</param>
    /// <param name="root">The root of the answer.</param>
    /// <returns>The licences; empty when the answer holds none.</returns>
    /// <exception cref="Manage2ApiException">A licence is incomplete.</exception>
    public static IReadOnlyList<Manage2Licence> ReadInfo(string operation, JsonElement root)
    {
        return Objects(root, InfoMember).Select(item => ReadLicence(operation, item)).ToList();
    }

    /// <summary>
    /// Reads the packages of a package list asked with <c>expand</c>.
    /// </summary>
    /// <param name="operation">The label of the call, for a failure.</param>
    /// <param name="root">The root of the answer.</param>
    /// <returns>The packages; empty when the answer holds none.</returns>
    /// <exception cref="Manage2ApiException">A package has no id.</exception>
    public static IReadOnlyList<Manage2Package> ReadPackages(string operation, JsonElement root)
    {
        var packages = new List<Manage2Package>();
        foreach (var item in Objects(root, PackageMember))
        {
            var id = Text(item, "packageid")
                ?? throw new Manage2ApiException(Manage2FailureKind.Unexpected, operation, "a package has no id");
            var productType = int.TryParse(Text(item, "producttype"), NumberStyles.None, CultureInfo.InvariantCulture, out var type)
                ? type
                : (int?)null;
            var valid = item.TryGetProperty("valid", out var flag) && IsOne(flag);
            packages.Add(new Manage2Package(id, Text(item, "name") ?? id, productType, valid));
        }

        return packages;
    }

    /// <summary>
    /// Reads the groups of a group list asked with <c>expand</c>.
    /// </summary>
    /// <param name="operation">The label of the call, for a failure.</param>
    /// <param name="root">The root of the answer.</param>
    /// <returns>The groups; empty when the answer holds none.</returns>
    /// <exception cref="Manage2ApiException">A group has no id.</exception>
    public static IReadOnlyList<Manage2Group> ReadGroups(string operation, JsonElement root)
    {
        var groups = new List<Manage2Group>();
        foreach (var item in Objects(root, GroupMember))
        {
            var id = Text(item, "groupid")
                ?? throw new Manage2ApiException(Manage2FailureKind.Unexpected, operation, "a group has no id");
            groups.Add(new Manage2Group(id, Text(item, "name") ?? string.Empty));
        }

        return groups;
    }

    /// <summary>
    /// Reads one licence from an object of a lookup or a licence list. A lookup writes the package as <c>package</c>, a
    /// list as <c>packageid</c>; both are accepted.
    /// </summary>
    /// <param name="operation">The label of the call, for a failure.</param>
    /// <param name="item">The licence object.</param>
    /// <returns>The licence.</returns>
    /// <exception cref="Manage2ApiException">The licence has no id, address or package.</exception>
    private static Manage2Licence ReadLicence(string operation, JsonElement item)
    {
        var id = Text(item, LicenceIdMember);
        var ip = Text(item, "ip");
        var package = Text(item, "packageid") ?? Text(item, PackageMember);
        if (id is null || ip is null || package is null)
        {
            throw new Manage2ApiException(Manage2FailureKind.Unexpected, operation, "a licence in the answer is incomplete");
        }

        var expiredOn = Text(item, "expiredon");
        var expired = expiredOn is not null && !string.Equals(expiredOn, Zero, StringComparison.Ordinal);
        return new Manage2Licence(id, ip, package, expired, Text(item, "external_notes"), TermEnd(item));
    }

    /// <summary>
    /// Reads the end of the current term, a Unix time in seconds.
    /// </summary>
    /// <param name="item">The licence object.</param>
    /// <returns>The end, or <see langword="null"/> when there is none or it is not a time.</returns>
    private static DateTimeOffset? TermEnd(JsonElement item)
    {
        if (!long.TryParse(Text(item, "termexpires_unixtime"), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            || seconds is <= 0 or > 253402300799)
        {
            return null;
        }

        return DateTimeOffset.FromUnixTimeSeconds(seconds);
    }

    /// <summary>
    /// Lists the objects below a member: the elements of an array, the values of an object that are objects, or the
    /// object itself when it is a single licence.
    /// </summary>
    /// <param name="parent">The object that holds the member.</param>
    /// <param name="member">The member name.</param>
    /// <returns>The objects; empty when the member is missing or null.</returns>
    private static IEnumerable<JsonElement> Objects(JsonElement parent, string member)
    {
        if (!parent.TryGetProperty(member, out var value))
        {
            return Array.Empty<JsonElement>();
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.Array:
                return value.EnumerateArray().Where(element => element.ValueKind == JsonValueKind.Object).ToList();
            case JsonValueKind.Object when value.TryGetProperty(LicenceIdMember, out _):
                return new[] { value };
            case JsonValueKind.Object:
                return value
                    .EnumerateObject()
                    .Select(property => property.Value)
                    .Where(element => element.ValueKind == JsonValueKind.Object)
                    .ToList();
            default:
                return Array.Empty<JsonElement>();
        }
    }

    /// <summary>
    /// Reads a member as text, from a string or a number.
    /// </summary>
    /// <param name="parent">The object that holds the member.</param>
    /// <param name="member">The member name.</param>
    /// <returns>The trimmed text, or <see langword="null"/> when the member is missing, null, empty or another kind.</returns>
    private static string? Text(JsonElement parent, string member)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(member, out var value))
        {
            return null;
        }

        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString()?.Trim(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>
    /// Tells whether a value is the flag 1: the number 1, the text <c>1</c> or <see langword="true"/>.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> for 1.</returns>
    private static bool IsOne(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetInt32(out var number) && number == 1,
            JsonValueKind.String => string.Equals(value.GetString(), "1", StringComparison.Ordinal),
            JsonValueKind.True => true,
            _ => false,
        };
    }
}
