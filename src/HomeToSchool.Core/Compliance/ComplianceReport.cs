using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Compliance;

/// <summary>The state of one check, or of a whole vehicle, on a given date.</summary>
public enum ComplianceStatus
{
    /// <summary>In date, with more than the warning window left.</summary>
    Valid,

    /// <summary>In date, but lapses within the warning window.</summary>
    ExpiringSoon,

    /// <summary>Lapsed on or before the date in question.</summary>
    Expired,

    /// <summary>Expected for this vehicle but not recorded. Shown, but does not block use.</summary>
    NotRecorded,
}

/// <summary>One check's state on the report date.</summary>
public sealed record CheckStatus(
    ComplianceKind Kind,
    string Label,
    ComplianceSubject Subject,
    DateOnly? ExpiresOn,
    int? DaysRemaining,
    ComplianceStatus Status);

/// <summary>A vehicle's whole compliance picture on the report date.</summary>
/// <param name="Usable">False only when a recorded check has lapsed. A missing check does not make a vehicle unusable.</param>
public sealed record VehicleComplianceReport(
    string VehicleId,
    string VehicleType,
    ComplianceStatus Overall,
    bool Usable,
    IReadOnlyList<CheckStatus> Checks);

/// <summary>Fleet-wide compliance on the report date.</summary>
public sealed record ComplianceReport(
    DateOnly AsOf,
    int WarnWithinDays,
    IReadOnlyList<VehicleComplianceReport> Vehicles)
{
    public int Valid => Vehicles.Count(v => v.Overall == ComplianceStatus.Valid);

    public int ExpiringSoon => Vehicles.Count(v => v.Overall == ComplianceStatus.ExpiringSoon);

    public int Expired => Vehicles.Count(v => v.Overall == ComplianceStatus.Expired);

    public int NotFullyRecorded => Vehicles.Count(v => v.Overall == ComplianceStatus.NotRecorded);

    /// <summary>Vehicles kept out of planning because a check has lapsed.</summary>
    public int Unusable => Vehicles.Count(v => !v.Usable);
}
