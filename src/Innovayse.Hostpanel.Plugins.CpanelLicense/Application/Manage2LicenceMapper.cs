using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Application;

/// <summary>
/// Turns a licence of Manage2 into the licence the SDK contract answers, and a failure of Manage2 into a refusal.
/// </summary>
internal static class Manage2LicenceMapper
{
    /// <summary>
    /// The label used in the exception for a licence whose address the SDK rule does not accept.
    /// </summary>
    private const string Operation = "read licence";

    /// <summary>
    /// Builds the licence the contract answers. The licence is active, or expired when Manage2 reports an expiry; Manage2
    /// has no suspended or pending state. There is no licence key: a cPanel licence is checked by its address.
    /// </summary>
    /// <param name="licence">The licence of Manage2.</param>
    /// <returns>The licence details, bound to the normalised address.</returns>
    /// <exception cref="Manage2ApiException">The address of the licence is not an address the SDK accepts.</exception>
    public static LicenceDetails ToDetails(Manage2Licence licence)
    {
        ArgumentNullException.ThrowIfNull(licence);

        if (!LicenceBinding.TryParse(licence.Ip, out var binding))
        {
            throw new Manage2ApiException(Manage2FailureKind.Unexpected, Operation, "the licence is bound to an address that is not a public IP address");
        }

        return new LicenceDetails(
            licence.LicenceId,
            licence.PackageId,
            binding,
            licence.Expired ? LicenceStatus.Expired : LicenceStatus.Active)
        {
            ExpiresAt = licence.TermEnds,
        };
    }

    /// <summary>
    /// Tells whether a licence of Manage2 is bound to an address.
    /// </summary>
    /// <param name="licence">The licence.</param>
    /// <param name="binding">The address.</param>
    /// <returns><see langword="true"/> when the licence's address is the same address as the binding.</returns>
    public static bool IsBoundTo(Manage2Licence licence, LicenceBinding binding)
    {
        ArgumentNullException.ThrowIfNull(licence);
        ArgumentNullException.ThrowIfNull(binding);

        return LicenceBinding.TryParse(licence.Ip, out var current) && current == binding;
    }

    /// <summary>
    /// Maps a failure of Manage2 to the reason of a refusal. Manage2 gives no reason that can be read without its prose, so
    /// a refused credential is <c>AccessDenied</c> and every other failure is <c>Other</c>.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The refusal reason.</returns>
    public static PanelRefusalReason ReasonOf(Manage2Failure? failure)
    {
        return failure == Manage2Failure.AccessDenied ? PanelRefusalReason.AccessDenied : PanelRefusalReason.Other;
    }
}
