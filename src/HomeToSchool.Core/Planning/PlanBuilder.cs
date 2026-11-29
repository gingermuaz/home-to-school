using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Planning;

/// <summary>Turns an optimiser's node sequences back into routes a person can read.</summary>
public static class PlanBuilder
{
    public static RoutePlan Build(Scenario scenario, RoutingProblem problem, RoutingSolution solution, PlanningOptions options)
    {
        var schoolsById = scenario.Schools.ToDictionary(s => s.Id);
        var routes = new List<PlannedRoute>();

        foreach (var solved in solution.Routes.OrderBy(r => r.Vehicle))
        {
            // A route that only visits the depot twice carries nobody.
            if (solved.Nodes.Length <= 2) continue;

            routes.Add(BuildRoute(routes.Count + 1, scenario, schoolsById, problem, solved, options));
        }

        var unassigned = solution.UnassignedRequests.Select(request => scenario.Pupils[problem.RequestPupil[request]].Id).ToList();
        return new RoutePlan(routes, unassigned);
    }

    public static decimal DailyCost(Vehicle vehicle, long metres, PlanningOptions options) =>
        Math.Round(vehicle.DailyFixedCost + vehicle.CostPerKm * (metres / 1000m) * options.ReturnTripFactor, 2, MidpointRounding.AwayFromZero);

    private static PlannedRoute BuildRoute(
        int number,
        Scenario scenario,
        Dictionary<string, School> schoolsById,
        RoutingProblem problem,
        SolvedRoute solved,
        PlanningOptions options)
    {
        var vehicle = scenario.Fleet[solved.Vehicle];
        var driver = Dispatch.DriverFor(scenario, vehicle);
        var stops = new List<RouteStop>();
        var rides = new List<PupilRide>();
        var pickupTimes = new Dictionary<int, long>();
        var onBoard = 0;
        long metres = 0;

        for (var position = 0; position < solved.Nodes.Length; position++)
        {
            var node = solved.Nodes[position];
            var arrival = solved.ArrivalSeconds[position];
            var departure = arrival + problem.ServiceSeconds[node];

            if (position > 0)
            {
                metres += problem.Metres(solved.Nodes[position - 1], node);
            }

            if (node == RoutingProblem.DepotNode)
            {
                stops.Add(new RouteStop(StopKind.Depot, scenario.Depot.Name, scenario.Depot.Location, ToTime(arrival), ToTime(departure), [], onBoard));
                continue;
            }

            var request = RoutingProblemBuilder.RequestOf(node);
            var pickupNode = RoutingProblemBuilder.PickupNode(request);
            var pupil = scenario.Pupils[problem.RequestPupil[request]];
            var school = schoolsById[pupil.SchoolId];
            var isPickup = node == pickupNode;

            if (isPickup)
            {
                onBoard++;
                pickupTimes[request] = arrival;
                AddOrMerge(stops, StopKind.Pickup, $"Home of {pupil.Id}", pupil.Home, arrival, departure, pupil.Id, onBoard);
            }
            else
            {
                onBoard--;
                var pickedUpAt = pickupTimes[request];
                var direct = problem.ServiceSeconds[pickupNode] + problem.Seconds(pickupNode, node);

                rides.Add(new PupilRide(pupil.Id, school.Id, ToTime(pickedUpAt), ToTime(arrival), CeilingMinutes(arrival - pickedUpAt), CeilingMinutes(direct)));
                AddOrMerge(stops, StopKind.School, school.Name, school.Location, arrival, departure, pupil.Id, onBoard);
            }
        }

        var duration = solved.ArrivalSeconds[^1] - solved.ArrivalSeconds[0];
        return new PlannedRoute(
            number,
            vehicle.Id,
            vehicle.TypeName,
            vehicle.HasPassengerAssistant,
            stops,
            rides,
            Math.Round(metres / 1000.0, 2),
            CeilingMinutes(duration),
            DailyCost(vehicle, metres, options))
        {
            CallSign = vehicle.CallSign,
            DriverId = driver?.Id,
            DriverName = driver?.Name,
        };
    }

    /// <summary>Consecutive visits to the same place (several pupils alighting at one school) become one stop.</summary>
    private static void AddOrMerge(List<RouteStop> stops, StopKind kind, string label, GeoPoint location, long arrival, long departure, string pupilId, int onBoard)
    {
        if (stops.Count > 0 && stops[^1] is { } previous && previous.Kind == kind && previous.Location == location)
        {
            var mergedLabel = kind == StopKind.Pickup ? $"{previous.Label}, {pupilId}" : previous.Label;
            stops[^1] = previous with
            {
                Label = mergedLabel,
                Departure = ToTime(departure),
                PupilIds = [.. previous.PupilIds, pupilId],
                OnBoardAfter = onBoard,
            };
            return;
        }

        stops.Add(new RouteStop(kind, label, location, ToTime(arrival), ToTime(departure), [pupilId], onBoard));
    }

    private static TimeOnly ToTime(long secondsSinceMidnight) =>
        TimeOnly.FromTimeSpan(TimeSpan.FromSeconds(Math.Clamp(secondsSinceMidnight, 0, 24 * 60 * 60 - 1)));

    private static int CeilingMinutes(long seconds) => (int)Math.Ceiling(seconds / 60.0);
}
