using HomeToSchool.Core.Compliance;
using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Travel;

namespace HomeToSchool.Core.Planning;

/// <summary>
/// Checks a finished plan against every rule, working only from the scenario and
/// the travel matrix. It shares no code with the optimiser, so a bug in how the
/// problem was modelled or solved shows up here rather than in front of a user.
/// </summary>
public static class PlanValidator
{
    private const int ToleranceSeconds = 1;

    public static IReadOnlyList<string> Validate(Scenario scenario, RoutePlan plan, TravelMatrix matrix, PlanningOptions options)
    {
        var issues = new List<string>();
        var locations = new ScenarioLocations(scenario);
        var pupilsById = scenario.Pupils.Select((pupil, index) => (pupil, index)).ToDictionary(x => x.pupil.Id);
        var schoolsById = scenario.Schools.ToDictionary(s => s.Id);
        var fleetById = scenario.Fleet.ToDictionary(v => v.Id);
        var delivered = new HashSet<string>();

        foreach (var vehicleId in plan.Routes.GroupBy(r => r.VehicleId).Where(g => g.Count() > 1).Select(g => g.Key))
        {
            issues.Add($"Vehicle {vehicleId} is used on more than one route.");
        }

        foreach (var route in plan.Routes)
        {
            var name = $"Route {route.Number} ({route.VehicleId})";
            if (!fleetById.TryGetValue(route.VehicleId, out var vehicle))
            {
                issues.Add($"{name}: vehicle is not in the fleet.");
                continue;
            }

            if (route.Stops.Count < 3 || route.Stops[0].Kind != StopKind.Depot || route.Stops[^1].Kind != StopKind.Depot)
            {
                issues.Add($"{name}: must start and end at the depot and call somewhere in between.");
                continue;
            }

            if (options.ServiceDate is DateOnly serviceDate && !ComplianceEvaluator.IsUsableOn(vehicle, serviceDate))
            {
                issues.Add($"{name}: vehicle is out of compliance on {serviceDate:d MMMM yyyy} and should not be used.");
            }

            CheckDispatch(issues, name, route, vehicle, scenario, options);
            CheckStops(issues, name, route, vehicle, pupilsById, schoolsById, locations, matrix, options, delivered);
            CheckRides(issues, name, route, pupilsById, schoolsById, locations, matrix, options);
            CheckTotals(issues, name, route, vehicle, locations, matrix, pupilsById, schoolsById, options);
        }

        foreach (var pupil in scenario.Pupils)
        {
            var isDelivered = delivered.Contains(pupil.Id);
            var isUnassigned = plan.UnassignedPupilIds.Contains(pupil.Id);

            // A pupil who is not travelling on the service date belongs nowhere in the plan.
            // Being picked up anyway is flagged where the route is checked.
            if (options.ServiceDate is DateOnly serviceDate && !pupil.TravelsOn(serviceDate))
            {
                if (isUnassigned)
                {
                    issues.Add($"{pupil.Id} is listed as unassigned but is not travelling on {serviceDate:d MMMM yyyy}.");
                }

                continue;
            }

            if (isDelivered == isUnassigned)
            {
                issues.Add(isDelivered
                    ? $"{pupil.Id} is both on a route and listed as unassigned."
                    : $"{pupil.Id} is neither on a route nor listed as unassigned.");
            }
        }

        return issues;
    }

    /// <summary>
    /// Independently checks the dispatch rule: when the scenario uses drivers, the route's
    /// vehicle must have a driver on its call sign, the route must name that driver, and on a
    /// service date the driver's own checks must be in date.
    /// </summary>
    private static void CheckDispatch(List<string> issues, string name, PlannedRoute route, Vehicle vehicle, Scenario scenario, PlanningOptions options)
    {
        if (!Dispatch.UsesDrivers(scenario)) return;

        var driver = Dispatch.DriverFor(scenario, vehicle);
        if (driver is null)
        {
            issues.Add($"{name}: no driver is assigned to call sign '{vehicle.CallSign}'.");
            return;
        }

        if (route.CallSign != vehicle.CallSign)
        {
            issues.Add($"{name}: route call sign '{route.CallSign}' does not match the vehicle's '{vehicle.CallSign}'.");
        }

        if (route.DriverId != driver.Id)
        {
            issues.Add($"{name}: route names driver '{route.DriverId}' but call sign '{vehicle.CallSign}' belongs to '{driver.Id}'.");
        }

        if (options.ServiceDate is DateOnly serviceDate && !ComplianceEvaluator.IsUsableOn(driver, serviceDate))
        {
            issues.Add($"{name}: driver {driver.Id} is out of compliance on {serviceDate:d MMMM yyyy} and should not be driving.");
        }
    }

    private static void CheckStops(
        List<string> issues,
        string name,
        PlannedRoute route,
        Vehicle vehicle,
        Dictionary<string, (Pupil pupil, int index)> pupilsById,
        Dictionary<string, School> schoolsById,
        ScenarioLocations locations,
        TravelMatrix matrix,
        PlanningOptions options,
        HashSet<string> delivered)
    {
        var onBoard = new List<Pupil>();
        var dayStart = options.DayStart;

        for (var i = 0; i < route.Stops.Count; i++)
        {
            var stop = route.Stops[i];

            if (stop.Arrival < dayStart)
            {
                issues.Add($"{name}: arrives at '{stop.Label}' before the day starts.");
            }

            if (i > 0)
            {
                var previous = route.Stops[i - 1];
                var drive = matrix.Seconds(LocationOf(previous, pupilsById, schoolsById, locations), LocationOf(stop, pupilsById, schoolsById, locations));
                var gap = (stop.Arrival - previous.Departure).TotalSeconds;
                if (gap + ToleranceSeconds < drive)
                {
                    issues.Add($"{name}: reaches '{stop.Label}' {Math.Round(drive - gap)}s sooner than the drive allows.");
                }
            }

            foreach (var pupilId in stop.PupilIds)
            {
                if (!pupilsById.TryGetValue(pupilId, out var entry))
                {
                    issues.Add($"{name}: unknown pupil {pupilId}.");
                    continue;
                }

                var pupil = entry.pupil;
                if (stop.Kind == StopKind.Pickup)
                {
                    if (stop.Location != pupil.Home) issues.Add($"{name}: {pupilId} is picked up away from home.");
                    if (options.ServiceDate is DateOnly serviceDate && !pupil.TravelsOn(serviceDate))
                    {
                        issues.Add($"{name}: {pupilId} is not travelling on {serviceDate:d MMMM yyyy} and should not be picked up.");
                    }

                    if (!vehicle.CanCarry(pupil)) issues.Add($"{name}: vehicle cannot carry {pupilId}.");
                    onBoard.Add(pupil);
                }
                else if (stop.Kind == StopKind.School)
                {
                    if (!onBoard.Remove(pupil)) issues.Add($"{name}: {pupilId} is dropped off without being picked up.");
                    if (stop.Location != schoolsById[pupil.SchoolId].Location) issues.Add($"{name}: {pupilId} is dropped at the wrong school.");
                    if (!delivered.Add(pupilId)) issues.Add($"{name}: {pupilId} is delivered more than once.");
                }
            }

            var seatsUsed = onBoard.Count(p => !p.UsesWheelchair);
            var wheelchairSpacesUsed = onBoard.Count(p => p.UsesWheelchair);
            if (seatsUsed > vehicle.Seats) issues.Add($"{name}: {seatsUsed} seated pupils after '{stop.Label}' but only {vehicle.Seats} seats.");
            if (wheelchairSpacesUsed > vehicle.WheelchairSpaces) issues.Add($"{name}: {wheelchairSpacesUsed} wheelchair users after '{stop.Label}' but only {vehicle.WheelchairSpaces} spaces.");
            if (onBoard.Count > 1 && onBoard.Any(p => p.MustTravelAlone)) issues.Add($"{name}: a pupil who must travel alone is sharing after '{stop.Label}'.");
            if (stop.OnBoardAfter != onBoard.Count) issues.Add($"{name}: on-board count after '{stop.Label}' is wrong.");
        }

        if (onBoard.Count > 0)
        {
            issues.Add($"{name}: returns to the depot with pupils still on board.");
        }
    }

    private static void CheckRides(
        List<string> issues,
        string name,
        PlannedRoute route,
        Dictionary<string, (Pupil pupil, int index)> pupilsById,
        Dictionary<string, School> schoolsById,
        ScenarioLocations locations,
        TravelMatrix matrix,
        PlanningOptions options)
    {
        foreach (var ride in route.Rides)
        {
            if (!pupilsById.TryGetValue(ride.PupilId, out var entry)) continue;

            var (pupil, index) = entry;
            var school = schoolsById[pupil.SchoolId];
            var (windowStart, windowEnd) = RideLimits.ArrivalWindow(school, options);
            var arrival = ride.ArrivalTime.ToTimeSpan().TotalSeconds;

            if (arrival < windowStart - ToleranceSeconds || arrival > windowEnd + ToleranceSeconds)
            {
                issues.Add($"{name}: {pupil.Id} arrives at {ride.ArrivalTime:HH:mm:ss}, outside the school's arrival window.");
            }

            var direct = matrix.Seconds(locations.Home(index), locations.School(school.Id));
            var limit = RideLimits.EffectiveMaxRideSeconds(pupil, direct, options);
            var actual = (ride.ArrivalTime - ride.PickupTime).TotalSeconds;
            if (actual > limit + ToleranceSeconds)
            {
                issues.Add($"{name}: {pupil.Id} rides for {Math.Ceiling(actual / 60)} minutes, over the {limit / 60}-minute limit.");
            }
        }

        var ridden = route.Rides.Select(r => r.PupilId).Order();
        var boarded = route.Stops.Where(s => s.Kind == StopKind.Pickup).SelectMany(s => s.PupilIds).Order();
        if (!ridden.SequenceEqual(boarded))
        {
            issues.Add($"{name}: the list of rides does not match the pupils picked up.");
        }
    }

    private static void CheckTotals(
        List<string> issues,
        string name,
        PlannedRoute route,
        Vehicle vehicle,
        ScenarioLocations locations,
        TravelMatrix matrix,
        Dictionary<string, (Pupil pupil, int index)> pupilsById,
        Dictionary<string, School> schoolsById,
        PlanningOptions options)
    {
        long metres = 0;
        for (var i = 1; i < route.Stops.Count; i++)
        {
            metres += matrix.Metres(
                LocationOf(route.Stops[i - 1], pupilsById, schoolsById, locations),
                LocationOf(route.Stops[i], pupilsById, schoolsById, locations));
        }

        if (Math.Abs(metres / 1000.0 - route.DistanceKm) > 0.02)
        {
            issues.Add($"{name}: distance is {route.DistanceKm} km but the legs add up to {metres / 1000.0:F2} km.");
        }

        var expectedCost = PlanBuilder.DailyCost(vehicle, metres, options);
        if (Math.Abs(expectedCost - route.DailyCost) > 0.02m)
        {
            issues.Add($"{name}: daily cost is £{route.DailyCost} but should be £{expectedCost}.");
        }
    }

    private static int LocationOf(
        RouteStop stop,
        Dictionary<string, (Pupil pupil, int index)> pupilsById,
        Dictionary<string, School> schoolsById,
        ScenarioLocations locations)
    {
        if (stop.Kind == StopKind.Depot || stop.PupilIds.Count == 0 || !pupilsById.TryGetValue(stop.PupilIds[0], out var entry))
        {
            return ScenarioLocations.Depot;
        }

        return stop.Kind == StopKind.Pickup
            ? locations.Home(entry.index)
            : locations.School(schoolsById[entry.pupil.SchoolId].Id);
    }
}
