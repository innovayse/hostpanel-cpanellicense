using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Tests.Domain;

/// <summary>
/// The external notes a licence carries as the mark of its service.
/// </summary>
public sealed class Manage2NotesTests
{
    /// <summary>
    /// A short printable reference is written as it is.
    /// </summary>
    [Fact]
    public void For_AShortPrintableReference_IsTheReference()
    {
        Assert.Equal("service-42", Manage2Notes.For("service-42"));
    }

    /// <summary>
    /// A reference of exactly the longest length still fits.
    /// </summary>
    [Fact]
    public void For_AReferenceOfTheLongestLength_IsTheReference()
    {
        var reference = new string('a', Manage2Notes.MaxLength);

        Assert.Equal(reference, Manage2Notes.For(reference));
    }

    /// <summary>
    /// A reference that is too long, or not printable ASCII, becomes a fixed length hash that is always the same for the
    /// same reference and differs between references.
    /// </summary>
    /// <param name="reference">The reference.</param>
    [Theory]
    [InlineData("service-with-a-reference-that-is-much-too-long-to-fit-in-sixty-four-characters")]
    [InlineData("service-é")]
    public void For_ALongOrNonAsciiReference_IsAStableHash(string reference)
    {
        var notes = Manage2Notes.For(reference);

        Assert.Equal(Manage2Notes.MaxLength, notes.Length);
        Assert.Matches("^[0-9a-f]{64}$", notes);
        Assert.Equal(notes, Manage2Notes.For(reference));
        Assert.NotEqual(notes, Manage2Notes.For(reference + "x"));
    }

    /// <summary>
    /// An empty reference is a programming error.
    /// </summary>
    /// <param name="reference">The reference.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void For_AnEmptyReference_Throws(string reference)
    {
        Assert.ThrowsAny<ArgumentException>(() => Manage2Notes.For(reference));
    }
}
