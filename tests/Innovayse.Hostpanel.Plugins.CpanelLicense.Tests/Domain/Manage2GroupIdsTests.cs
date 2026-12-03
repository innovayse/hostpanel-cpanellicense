using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Domain;

/// <summary>
/// The rule for the group id of the server record.
/// </summary>
public sealed class Manage2GroupIdsTests
{
    /// <summary>
    /// The forms the documentation shows are accepted.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("G294658")]
    [InlineData("013")]
    [InlineData("13")]
    public void IsValid_ForADocumentedForm_IsTrue(string text)
    {
        Assert.True(Manage2GroupIds.IsValid(text));
    }

    /// <summary>
    /// Anything that could change the meaning of an argument is not a group id.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("13&packageid=1")]
    [InlineData("gé")]
    public void IsValid_ForAnythingElse_IsFalse(string? text)
    {
        Assert.False(Manage2GroupIds.IsValid(text));
    }

    /// <summary>
    /// A group id longer than the limit is not accepted.
    /// </summary>
    [Fact]
    public void IsValid_ForATooLongId_IsFalse()
    {
        Assert.False(Manage2GroupIds.IsValid(new string('1', Manage2GroupIds.MaxLength + 1)));
        Assert.True(Manage2GroupIds.IsValid(new string('1', Manage2GroupIds.MaxLength)));
    }
}
