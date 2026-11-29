using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Planning;

public enum StopKind
{
    Depot,
    Pickup,
    School,
}

/// <summary>One place a vehicle calls at, with the pupils who board or alight there.</summary>
/// <param name="OnBoardAfter">Pupils on the vehicle as it leaves this stop.</param>
public sealed record RouteStop(
    StopKind Kind,
    string Label,
    GeoPoint Location,
    TimeOnly Arrival,
    TimeOnly Departure,
    IReadOnlyList<string> PupilIds,
    int OnBoardAfter);

/// <summary>One pupil's journey on a route.</summary>
/// <param name="DirectMinutes">How long the journey would take with no other stops.</param>
public sealed record PupilRide(
    string PupilId,
    string SchoolId,
    TimeOnly PickupTime,
    TimeOnly ArrivalTime,
    int RideMinutes,
    int DirectMinutes);

/// <summary>One vehicle's morning run, from leaving the depot to returning to it.</summary>
public sealed record PlannedRoute(
    int Number,
    string VehicleId,
    string VehicleType,
    bool HasPassengerAssistant,
    IReadOnlyList<RouteStop> Stops,
    IReadOnlyList<PupilRide> Rides,
    double DistanceKm,
    int DurationMinutes,
    decimal DailyCost)
{
    /// <summary>The call sign the route runs under. Empty when drivers are not in use.</summary>
    public string CallSign { get; init; } = "";

    /// <summary>The driver on the call sign, or null when drivers are not in use.</summary>
    public string? DriverId { get; init; }

    public string? DriverName { get; init; }

    /// <summary>The line to draw on a map. Filled in after planning.</summary>
    public IReadOnlyList<GeoPoint> Path { get; init; } = [];
}

public sealed record RoutePlan(IReadOnlyList<PlannedRoute> Routes, IReadOnlyList<string> UnassignedPupilIds);
