using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Support;

/// <summary>
/// The bodies the stub Manage2 server answers with. Each has the members, and the kind of values, of the JSON example in
/// the Manage2 documentation for that function (docs.cpanel.net, "Manage2 API Function" pages: Add Licenses, List License
/// Information, Raw Lookup, Expire Licenses, Change a License IP Address, List Package Information, Display Groups), with
/// synthetic values. The documentation shows some members as numbers in one example and as strings in another, so the
/// bodies mix both, as the real answers may.
/// </summary>
internal static class Manage2Replies
{
    /// <summary>
    /// A sentence of the vendor that must never reach a result, an exception message or a log line.
    /// </summary>
    public const string VendorSentence = "Vendor sentence that the plugin must never repeat";

    /// <summary>
    /// Writes a value as the JSON text of an answer.
    /// </summary>
    /// <param name="body">The members of the answer.</param>
    /// <returns>The JSON text.</returns>
    public static string Json(IReadOnlyDictionary<string, object?> body)
    {
        return JsonSerializer.Serialize(body);
    }

    /// <summary>
    /// The answer of an add that worked (Add Licenses, JSON example).
    /// </summary>
    /// <param name="licenceId">The new licence id.</param>
    /// <param name="ip">The address.</param>
    /// <returns>The body.</returns>
    public static string Added(string licenceId, string ip)
    {
        return Json(new Dictionary<string, object?>
        {
            ["monthly_price"] = "21.34",
            ["status"] = 1,
            ["yearly"] = 0,
            ["reason"] = $"Activated EXAMPLECOMPANY license on {ip} in the 'example' group.",
            ["price"] = "100.00",
            ["promoinfo"] = string.Empty,
            ["licenseid"] = licenceId,
        });
    }

    /// <summary>
    /// The answer of a call Manage2 did not carry out: <c>status</c> 0 and a sentence.
    /// </summary>
    /// <returns>The body.</returns>
    public static string Failed()
    {
        return Json(new Dictionary<string, object?> { ["status"] = 0, ["reason"] = VendorSentence });
    }

    /// <summary>
    /// The answer of a lookup by IP address (Raw Lookup, JSON example): a <c>license</c> array.
    /// </summary>
    /// <param name="licences">The licences of the address.</param>
    /// <returns>The body.</returns>
    public static string Lookup(IEnumerable<StubLicence> licences)
    {
        return Json(new Dictionary<string, object?>
        {
            ["status"] = 1,
            ["reason"] = "OK",
            ["license"] = licences.Select(LookupLicence).ToList(),
        });
    }

    /// <summary>
    /// The answer of a licence list (List License Information, JSON example): a <c>licenses</c> object keyed by name.
    /// </summary>
    /// <param name="licences">The licences listed.</param>
    /// <returns>The body.</returns>
    public static string Info(IEnumerable<StubLicence> licences)
    {
        var listed = new Dictionary<string, object?>();
        foreach (var licence in licences)
        {
            listed["L" + licence.Id] = InfoLicence(licence);
        }

        return Json(new Dictionary<string, object?>
        {
            ["licenses"] = listed,
            ["reason"] = "OK",
            ["status"] = 1,
            ["version"] = 0.7,
        });
    }

    /// <summary>
    /// The answer of an expiry that worked (Expire Licenses, JSON example).
    /// </summary>
    /// <param name="licenceId">The licence id.</param>
    /// <returns>The body.</returns>
    public static string Expired(string licenceId)
    {
        return Json(new Dictionary<string, object?>
        {
            ["status"] = 1,
            ["reason"] = "Expired the license for the example group.",
            ["result"] = "OK",
            ["licenseid"] = licenceId,
        });
    }

    /// <summary>
    /// The answer of a move (Change a License IP Address, JSON example).
    /// </summary>
    /// <param name="status">The <c>status</c>; the documentation's own JSON example shows 0 for a move that happened.</param>
    /// <param name="oldIp">The address the licence left.</param>
    /// <param name="newIp">The address the licence went to.</param>
    /// <returns>The body.</returns>
    public static string Transferred(int status, string oldIp, string newIp)
    {
        return Json(new Dictionary<string, object?>
        {
            ["status"] = status,
            ["reason"] = $"Transferred EXAMPLECOMPANY license in the 'Test Group' group on {oldIp} to {newIp}.",
            ["oldip"] = oldIp,
            ["newip"] = newIp,
        });
    }

    /// <summary>
    /// The answer of a package list asked with <c>expand</c> (List Package Information, JSON example).
    /// </summary>
    /// <param name="packages">The packages as id, name, product type and valid flag.</param>
    /// <returns>The body.</returns>
    public static string Packages(IEnumerable<(string Id, string Name, int ProductType, int Valid)> packages)
    {
        return Json(new Dictionary<string, object?>
        {
            ["package"] = packages.Select(package => new Dictionary<string, object?>
            {
                ["autoscale_target"] = 0,
                ["base_price"] = "0.00",
                ["name"] = package.Name,
                ["packageid"] = package.Id,
                ["product_name"] = "cPanel/WHM",
                ["producttype"] = package.ProductType,
                ["host_type"] = "dedicated",
                ["max_accounts"] = null,
                ["term"] = null,
                ["term_seconds"] = 7200,
                ["trial"] = 0,
                ["valid"] = package.Valid,
            }).ToList(),
            ["reason"] = "OK",
            ["status"] = 1,
            ["version"] = 0.3,
        });
    }

    /// <summary>
    /// The answer of a group list asked with <c>expand</c> (Display Groups, JSON example).
    /// </summary>
    /// <param name="groups">The groups as id and name.</param>
    /// <returns>The body.</returns>
    public static string Groups(IEnumerable<(string Id, string Name)> groups)
    {
        return Json(new Dictionary<string, object?>
        {
            ["group"] = groups.Select(group => new Dictionary<string, object?>
            {
                ["name"] = group.Name,
                ["groupid"] = group.Id,
            }).ToList(),
            ["version"] = "0.5",
            ["status"] = 1,
            ["reason"] = "OK",
        });
    }

    /// <summary>
    /// Writes one licence as a Raw Lookup entry, with every member of the documentation's example.
    /// </summary>
    /// <param name="licence">The licence.</param>
    /// <returns>The entry.</returns>
    private static Dictionary<string, object?> LookupLicence(StubLicence licence)
    {
        return new Dictionary<string, object?>
        {
            ["status"] = "1",
            ["ip"] = licence.Ip,
            ["hostname"] = null,
            ["os"] = null,
            ["valid"] = licence.Expired ? "0" : "1",
            ["expiredon"] = licence.Expired ? "1700000000" : null,
            ["isenkompass"] = "0",
            ["groupid"] = "208850",
            ["company"] = "Example Company",
            ["packageqty"] = "1",
            ["adddate"] = "1411420392",
            ["licenseid"] = licence.Id,
            ["expirereason"] = null,
            ["distro"] = null,
            ["version"] = null,
            ["maxusers"] = "0",
            ["package"] = licence.PackageId,
            ["envtype"] = null,
            ["osver"] = null,
            ["updateexpiretime"] = null,
            ["external_notes"] = licence.Notes,
        };
    }

    /// <summary>
    /// Writes one licence as a List License Information entry, with the members of the documentation's example.
    /// </summary>
    /// <param name="licence">The licence.</param>
    /// <returns>The entry.</returns>
    private static Dictionary<string, object?> InfoLicence(StubLicence licence)
    {
        return new Dictionary<string, object?>
        {
            ["accounts"] = 2,
            ["adddate"] = 1616051708,
            ["addedby"] = 101,
            ["expiredon"] = licence.Expired ? 1700000000 : null,
            ["expirereason"] = null,
            ["termexpires_months"] = null,
            ["termexpires_unixtime"] = null,
            ["updateexpiretime"] = null,
            ["distro"] = "centos 7",
            ["envtype"] = "kvm",
            ["host_type"] = "virtual",
            ["hostname"] = "somehost.example.com",
            ["ip"] = licence.Ip,
            ["os"] = "Linux",
            ["groupid"] = 89876,
            ["licenseid"] = long.Parse(licence.Id, System.Globalization.CultureInfo.InvariantCulture),
            ["maxusers"] = "5",
            ["package_name"] = "cPanel Admin Cloud",
            ["packageid"] = licence.PackageId,
            ["packageqty"] = 1,
            ["producttype"] = 1,
            ["status"] = 1,
            ["version"] = "11.110.0.33",
            ["external_notes"] = licence.Notes,
        };
    }
}
