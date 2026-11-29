using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Compliance;

/// <summary>
/// Works out, from a vehicle's recorded checks and a date, what is in date, what is
/// about to lapse and what has lapsed. The planning rule is deliberately simple and
/// safe to explain: a vehicle may not be used on a day when one of its recorded
/// checks has already lapsed. A check that is simply missing is shown to the user
/// but does not block the vehicle, because a gap in records is not proof of a fault.
/// </summary>
public static class ComplianceEvaluator
{
    public const int DefaultWarnWithinDays = 30;

    /// <summary>True unless a recorded check has lapsed on or before <paramref name="asOf"/>.</summary>
    public static bool IsUsableOn(IReadOnlyList<ComplianceCheck> checks, DateOnly asOf) =>
        checks.All(check => check.ExpiresOn >= asOf);

    /// <summary>True unless one of the vehicle's recorded checks has lapsed on or before <paramref name="asOf"/>.</summary>
    public static bool IsUsableOn(Vehicle vehicle, DateOnly asOf) => IsUsableOn(vehicle.Compliance, asOf);

    /// <summary>True unless one of the driver's recorded checks has lapsed on or before <paramref name="asOf"/>.</summary>
    public static bool IsUsableOn(Driver driver, DateOnly asOf) => IsUsableOn(driver.Compliance, asOf);

    public static VehicleComplianceReport Evaluate(Vehicle vehicle, DateOnly asOf, int warnWithinDays = DefaultWarnWithinDays)
    {
        var recorded = vehicle.Compliance.ToDictionary(check => check.Kind, check => check.ExpiresOn);
        var checks = new List<CheckStatus>();

        foreach (var kind in ComplianceKinds.RequiredFor(vehicle))
        {
            if (recorded.TryGetValue(kind, out var expiresOn))
            {
                var daysRemaining = expiresOn.DayNumber - asOf.DayNumber;
                checks.Add(new CheckStatus(
                    kind,
                    ComplianceKinds.Label(kind),
                    ComplianceKinds.Subject(kind),
                    expiresOn,
                    daysRemaining,
                    StatusOf(daysRemaining, warnWithinDays)));
            }
            else
            {
                checks.Add(new CheckStatus(kind, ComplianceKinds.Label(kind), ComplianceKinds.Subject(kind), null, null, ComplianceStatus.NotRecorded));
            }
        }

        // Any recorded check that is not in the expected set (for example a lift
        // inspection left on a vehicle that no longer has a lift) is still honoured.
        foreach (var check in vehicle.Compliance.Where(c => !ComplianceKinds.AppliesTo(c.Kind, vehicle)))
        {
            var daysRemaining = check.ExpiresOn.DayNumber - asOf.DayNumber;
            checks.Add(new CheckStatus(check.Kind, ComplianceKinds.Label(check.Kind), ComplianceKinds.Subject(check.Kind), check.ExpiresOn, daysRemaining, StatusOf(daysRemaining, warnWithinDays)));
        }

        return new VehicleComplianceReport(vehicle.Id, vehicle.TypeName, Overall(checks), IsUsableOn(vehicle, asOf), checks);
    }

    public static ComplianceReport ForFleet(IEnumerable<Vehicle> fleet, DateOnly asOf, int warnWithinDays = DefaultWarnWithinDays) =>
        new(asOf, warnWithinDays, fleet.Select(v => Evaluate(v, asOf, warnWithinDays)).ToList());

    private static ComplianceStatus StatusOf(int daysRemaining, int warnWithinDays) => daysRemaining switch
    {
        < 0 => ComplianceStatus.Expired,
        _ when daysRemaining <= warnWithinDays => ComplianceStatus.ExpiringSoon,
        _ => ComplianceStatus.Valid,
    };

    /// <summary>The worst thing wrong: expired beats missing beats expiring beats valid.</summary>
    private static ComplianceStatus Overall(IReadOnlyList<CheckStatus> checks)
    {
        if (checks.Any(c => c.Status == ComplianceStatus.Expired)) return ComplianceStatus.Expired;
        if (checks.Any(c => c.Status == ComplianceStatus.NotRecorded)) return ComplianceStatus.NotRecorded;
        if (checks.Any(c => c.Status == ComplianceStatus.ExpiringSoon)) return ComplianceStatus.ExpiringSoon;
        return ComplianceStatus.Valid;
    }
}
