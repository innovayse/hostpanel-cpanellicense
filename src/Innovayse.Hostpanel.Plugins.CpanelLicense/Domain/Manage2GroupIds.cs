namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

/// <summary>
/// The rule for the group id the operator saves in the account id field of the server record.
/// </summary>
public static class Manage2GroupIds
{
    /// <summary>
    /// The longest group id accepted, in characters.
    /// </summary>
    public const int MaxLength = 32;

    /// <summary>
    /// Tells whether text is acceptable as a group id: 1 to <see cref="MaxLength"/> ASCII letters or digits. Manage2
    /// shows ids such as <c>G294658</c> and <c>013</c>.
    /// </summary>
    /// <param name="text">The text, already trimmed.</param>
    /// <returns><see langword="true"/> when the text is acceptable.</returns>
    public static bool IsValid(string? text)
    {
        return !string.IsNullOrEmpty(text)
            && text.Length <= MaxLength
            && text.All(char.IsAsciiLetterOrDigit);
    }
}
