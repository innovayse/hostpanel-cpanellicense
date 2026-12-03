using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;

/// <summary>
/// The answer of a call that returns nothing: a success, or a clear, final failure.
/// </summary>
/// <param name="Failure">The failure, or <see langword="null"/> for a success.</param>
public sealed record Manage2Result(Manage2Failure? Failure)
{
    /// <summary>
    /// Gets a value telling whether the call succeeded.
    /// </summary>
    public bool Succeeded => Failure is null;

    /// <summary>
    /// Builds the answer of a success.
    /// </summary>
    /// <returns>The success.</returns>
    public static Manage2Result Accept()
    {
        return new Manage2Result((Manage2Failure?)null);
    }

    /// <summary>
    /// Builds the answer of a failure.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The failure.</returns>
    public static Manage2Result Fail(Manage2Failure failure)
    {
        return new Manage2Result(failure);
    }
}
