namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure.Configuration;

/// <summary>
/// How much of an answer is read and for how long, so a slow or endless answer cannot hold a worker.
/// </summary>
/// <param name="Deadline">The time one call has for its headers, and again for its body.</param>
/// <param name="MaxBodyBytes">The most bytes of a body that are read.</param>
internal sealed record Manage2Limits(TimeSpan Deadline, int MaxBodyBytes)
{
    /// <summary>
    /// The deadline of one call, in seconds.
    /// </summary>
    private const int DeadlineSeconds = 30;

    /// <summary>
    /// The size of the largest body read, in bytes: 8 MiB, room for a reseller with many licences.
    /// </summary>
    private const int BodyBytes = 8 * 1024 * 1024;

    /// <summary>
    /// Gets the limits the plugin works with.
    /// </summary>
    public static Manage2Limits Default { get; } = new(TimeSpan.FromSeconds(DeadlineSeconds), BodyBytes);
}
