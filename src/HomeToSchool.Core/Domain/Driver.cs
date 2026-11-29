namespace HomeToSchool.Core.Domain;

/// <summary>
/// A driver, linked to a vehicle and to the routes they drive by a shared call sign.
/// The name is of a member of staff, not a child; in the synthetic data it is made up.
/// </summary>
public sealed record Driver(string Id, string Name, string CallSign)
{
    /// <summary>
    /// The driver's own checks, such as their council badge. Empty means driver compliance
    /// is not being tracked, which never blocks the driver, just as for a vehicle.
    /// </summary>
    public IReadOnlyList<ComplianceCheck> Compliance { get; init; } = [];
}
