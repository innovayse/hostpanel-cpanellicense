namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

/// <summary>
/// Compares package ids. The Manage2 documentation writes the same kind of id in different forms (<c>P2</c>,
/// <c>008</c>, <c>21159</c>), so two ids are the same when they are equal ignoring case and, for ids made of digits only,
/// ignoring leading zeros.
/// </summary>
public static class Manage2PackageIds
{
    /// <summary>
    /// Tells whether two package ids name the same package.
    /// </summary>
    /// <param name="first">The first id.</param>
    /// <param name="second">The second id.</param>
    /// <returns><see langword="true"/> when the ids are the same.</returns>
    public static bool Same(string first, string second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        return string.Equals(Normalise(first), Normalise(second), StringComparison.Ordinal);
    }

    /// <summary>
    /// Writes an id in the one form two ids are compared in.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <returns>The trimmed, upper case id; an id of digits only has no leading zeros (<c>0</c> stays <c>0</c>).</returns>
    private static string Normalise(string id)
    {
        var text = id.Trim();
        if (text.Length > 0 && text.All(char.IsAsciiDigit))
        {
            var stripped = text.TrimStart('0');
            return stripped.Length == 0 ? "0" : stripped;
        }

        return text.ToUpperInvariant();
    }
}
