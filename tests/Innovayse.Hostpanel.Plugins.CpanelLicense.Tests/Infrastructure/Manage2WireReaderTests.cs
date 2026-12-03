using System.Text.Json;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Infrastructure;

/// <summary>
/// Reading the JSON of the Manage2 functions, in the shapes the vendor documentation shows, including the members it
/// shows as a number in one example and as a string in another.
/// </summary>
public sealed class Manage2WireReaderTests
{
    /// <summary>
    /// Parses a JSON text for a test.
    /// </summary>
    /// <param name="json">The text.</param>
    /// <returns>The root element.</returns>
    private static JsonElement Root(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    /// <summary>
    /// A licence list, whose licence id and package are numbers, is read.
    /// </summary>
    [Fact]
    public void ReadInfo_ReadsTheLicencesKeyedByName()
    {
        var root = Root("""
            {"licenses":{"L1234567":{"ip":"11.33.22.11","licenseid":1234567,"packageid":21159,"expiredon":null,
            "external_notes":"service-42","termexpires_unixtime":1893456000}},"reason":"OK","status":1,"version":0.7}
            """);

        var licence = Assert.Single(Manage2WireReader.ReadInfo("test", root));

        Assert.Equal("1234567", licence.LicenceId);
        Assert.Equal("11.33.22.11", licence.Ip);
        Assert.Equal("21159", licence.PackageId);
        Assert.False(licence.Expired);
        Assert.Equal("service-42", licence.Notes);
        Assert.Equal(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero), licence.TermEnds);
    }

    /// <summary>
    /// A lookup, whose licences are an array of strings, is read, and a licence with <c>expiredon</c> set is expired.
    /// </summary>
    [Fact]
    public void ReadLookup_ReadsTheLicenceArrayAndTheExpiry()
    {
        var root = Root("""
            {"status":1,"reason":"OK","license":[
            {"licenseid":"8719562","ip":"11.33.22.11","package":"1706","expiredon":null,"external_notes":null},
            {"licenseid":"8719563","ip":"11.33.22.11","package":"1706","expiredon":"1700000000"},
            {"licenseid":"8719564","ip":"11.33.22.11","package":"1706","expiredon":"0"}]}
            """);

        var licences = Manage2WireReader.ReadLookup("test", root);

        Assert.Equal(new[] { false, true, false }, licences.Select(licence => licence.Expired).ToArray());
        Assert.Equal("1706", licences[0].PackageId);
        Assert.Null(licences[0].Notes);
    }

    /// <summary>
    /// An answer with no licence member is an empty list.
    /// </summary>
    [Fact]
    public void ReadLookup_ForAnAnswerWithNoLicences_IsEmpty()
    {
        Assert.Empty(Manage2WireReader.ReadLookup("test", Root("""{"status":1,"reason":"OK"}""")));
        Assert.Empty(Manage2WireReader.ReadInfo("test", Root("""{"status":1,"licenses":null}""")));
    }

    /// <summary>
    /// A licence without an id, an address or a package is not guessed at: it is an unusable answer.
    /// </summary>
    /// <param name="licence">The licence object.</param>
    [Theory]
    [InlineData("""{"ip":"11.33.22.11","package":"8"}""")]
    [InlineData("""{"licenseid":"1","package":"8"}""")]
    [InlineData("""{"licenseid":"1","ip":"11.33.22.11"}""")]
    public void ReadLookup_ForAnIncompleteLicence_Throws(string licence)
    {
        var root = Root("{\"status\":1,\"license\":[" + licence + "]}");

        Assert.Throws<Manage2ApiException>(() => Manage2WireReader.ReadLookup("test", root));
    }

    /// <summary>
    /// The status is a success for the number 1 and the text <c>1</c>, and for nothing else.
    /// </summary>
    /// <param name="json">The answer.</param>
    /// <param name="expected">Whether it is a success.</param>
    [Theory]
    [InlineData("""{"status":1}""", true)]
    [InlineData("""{"status":"1"}""", true)]
    [InlineData("""{"status":0}""", false)]
    [InlineData("""{"status":"0"}""", false)]
    [InlineData("""{"reason":"OK"}""", false)]
    public void Succeeded_ReadsTheStatus(string json, bool expected)
    {
        Assert.Equal(expected, Manage2WireReader.Succeeded(Root(json)));
    }

    /// <summary>
    /// An expiry counts only when the status is 1 and the result is <c>OK</c>.
    /// </summary>
    /// <param name="json">The answer.</param>
    /// <param name="expected">Whether the licence expired.</param>
    [Theory]
    [InlineData("""{"status":1,"result":"OK","licenseid":"1"}""", true)]
    [InlineData("""{"status":1,"result":"","licenseid":"1"}""", false)]
    [InlineData("""{"status":0,"result":"OK"}""", false)]
    public void Expired_NeedsStatusOneAndResultOk(string json, bool expected)
    {
        Assert.Equal(expected, Manage2WireReader.Expired(Root(json)));
    }

    /// <summary>
    /// An add answer with no licence id is unusable, never a licence with an empty id.
    /// </summary>
    [Fact]
    public void ReadAddedLicenceId_WithoutAnId_Throws()
    {
        Assert.Equal("6793969", Manage2WireReader.ReadAddedLicenceId("test", Root("""{"status":1,"licenseid":"6793969"}""")));
        Assert.Throws<Manage2ApiException>(() => Manage2WireReader.ReadAddedLicenceId("test", Root("""{"status":1}""")));
    }

    /// <summary>
    /// Packages and groups asked with <c>expand</c> are read, with the product type and the valid flag.
    /// </summary>
    [Fact]
    public void ReadPackagesAndGroups_ReadTheExpandedLists()
    {
        var packages = Manage2WireReader.ReadPackages("test", Root("""
            {"package":[{"packageid":"P2","name":"2-HOUR-DEPLOYMENT","producttype":1,"valid":1},
            {"packageid":"P3","producttype":null,"valid":0}],"reason":"OK","status":1,"version":0.3}
            """));
        var groups = Manage2WireReader.ReadGroups("test", Root("""
            {"group":[{"name":"testgroupone","groupid":"G294658"}],"version":"0.5","status":1,"reason":"OK"}
            """));

        Assert.Equal(1, packages[0].ProductType);
        Assert.True(packages[0].Valid);
        Assert.Null(packages[1].ProductType);
        Assert.False(packages[1].Valid);
        Assert.Equal("P3", packages[1].Name);
        Assert.Equal("G294658", Assert.Single(groups).Id);
    }
}
