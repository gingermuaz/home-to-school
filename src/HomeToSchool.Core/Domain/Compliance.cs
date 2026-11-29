namespace HomeToSchool.Core.Domain;

/// <summary>
/// A certificate or check that a vehicle or its crew must keep current. The kinds
/// here are the ones a SEND transport operator is normally asked to evidence; they
/// are generic to the domain, not specific to any one operator's system.
/// </summary>
public enum ComplianceKind
{
    VehicleMot,
    VehicleInsurance,
    VehicleTax,
    WheelchairLiftInspection,
    OperatorLicence,
    DriverLicence,
    DriverDbs,
    PassengerAssistantDbs,
    DriverBadge,
    DriverSchoolBadge,
}

/// <summary>Where a check sits: on the vehicle, on its crew, or on the named driver.</summary>
public enum ComplianceSubject
{
    Vehicle,
    Crew,
    Driver,
}

/// <summary>One recorded check, with the date it lapses.</summary>
public sealed record ComplianceCheck(ComplianceKind Kind, DateOnly ExpiresOn);

/// <summary>Fixed facts about each kind of check: how to label it, and when it applies.</summary>
public static class ComplianceKinds
{
    private sealed record Metadata(string Label, ComplianceSubject Subject, Func<Vehicle, bool> AppliesTo);

    private static readonly IReadOnlyDictionary<ComplianceKind, Metadata> Table = new Dictionary<ComplianceKind, Metadata>
    {
        [ComplianceKind.VehicleMot] = new("MOT", ComplianceSubject.Vehicle, _ => true),
        [ComplianceKind.VehicleInsurance] = new("Insurance", ComplianceSubject.Vehicle, _ => true),
        [ComplianceKind.VehicleTax] = new("Vehicle tax", ComplianceSubject.Vehicle, _ => true),
        [ComplianceKind.WheelchairLiftInspection] = new("Wheelchair lift inspection", ComplianceSubject.Vehicle, v => v.WheelchairSpaces > 0),
        [ComplianceKind.OperatorLicence] = new("Operator licence", ComplianceSubject.Vehicle, _ => true),
        [ComplianceKind.DriverLicence] = new("Driver licence", ComplianceSubject.Crew, _ => true),
        [ComplianceKind.DriverDbs] = new("Driver DBS", ComplianceSubject.Crew, _ => true),
        [ComplianceKind.PassengerAssistantDbs] = new("Passenger assistant DBS", ComplianceSubject.Crew, v => v.HasPassengerAssistant),
        // Driver checks live on the Driver, not the vehicle, so they never apply to a vehicle.
        [ComplianceKind.DriverBadge] = new("Driver badge", ComplianceSubject.Driver, _ => false),
        [ComplianceKind.DriverSchoolBadge] = new("School badge", ComplianceSubject.Driver, _ => false),
    };

    public static readonly IReadOnlyList<ComplianceKind> All = Enum.GetValues<ComplianceKind>();

    public static string Label(ComplianceKind kind) => Table[kind].Label;

    public static ComplianceSubject Subject(ComplianceKind kind) => Table[kind].Subject;

    /// <summary>Whether this kind of check is expected for the given vehicle.</summary>
    public static bool AppliesTo(ComplianceKind kind, Vehicle vehicle) => Table[kind].AppliesTo(vehicle);

    /// <summary>The checks a given vehicle and its crew are expected to hold.</summary>
    public static IEnumerable<ComplianceKind> RequiredFor(Vehicle vehicle) => All.Where(kind => AppliesTo(kind, vehicle));

    /// <summary>The checks a driver is expected to hold.</summary>
    public static IReadOnlyList<ComplianceKind> RequiredForDriver() => All.Where(kind => Subject(kind) == ComplianceSubject.Driver).ToList();
}
