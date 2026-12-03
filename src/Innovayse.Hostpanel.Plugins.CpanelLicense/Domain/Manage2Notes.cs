using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

/// <summary>
/// Writes the host's reference of a service as the external notes of a licence, the one field of a Manage2 licence the
/// reseller can set and read back. It is how the plugin tells its own earlier attempt from a licence somebody else holds.
/// </summary>
public static class Manage2Notes
{
    /// <summary>
    /// The longest external notes Manage2 accepts, in characters.
    /// </summary>
    public const int MaxLength = 64;

    /// <summary>
    /// Writes a reference as notes: the reference itself when it fits and is printable ASCII, otherwise the lower case
    /// hexadecimal SHA-256 of it, which is exactly <see cref="MaxLength"/> characters. The same reference always gives the
    /// same notes.
    /// </summary>
    /// <param name="reference">The host's reference of the service.</param>
    /// <returns>The notes to write and to compare with.</returns>
    /// <exception cref="ArgumentException"><paramref name="reference"/> is empty or white space.</exception>
    public static string For(string reference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);

        var plain = reference.Length <= MaxLength && reference.All(character => character is >= ' ' and <= '~');
        return plain
            ? reference
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(reference))).ToLowerInvariant();
    }
}
