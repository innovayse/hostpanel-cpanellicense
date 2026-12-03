using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Domain;

/// <summary>
/// The comparison of package ids, which the documentation writes in more than one form.
/// </summary>
public sealed class Manage2PackageIdsTests
{
    /// <summary>
    /// Ids that differ only in case, white space or the leading zeros of a number are the same.
    /// </summary>
    /// <param name="first">The first id.</param>
    /// <param name="second">The second id.</param>
    [Theory]
    [InlineData("8", "008")]
    [InlineData("P2", "p2")]
    [InlineData(" 21159 ", "21159")]
    [InlineData("0", "000")]
    public void Same_ForTheSamePackage_IsTrue(string first, string second)
    {
        Assert.True(Manage2PackageIds.Same(first, second));
    }

    /// <summary>
    /// Different ids are different, and a prefix is not dropped: <c>P2</c> is not <c>2</c>.
    /// </summary>
    /// <param name="first">The first id.</param>
    /// <param name="second">The second id.</param>
    [Theory]
    [InlineData("8", "9")]
    [InlineData("P2", "2")]
    [InlineData("P2", "P3")]
    public void Same_ForDifferentPackages_IsFalse(string first, string second)
    {
        Assert.False(Manage2PackageIds.Same(first, second));
    }
}
