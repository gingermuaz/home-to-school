using HomeToSchool.Core.Compliance;
using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Travel;

namespace HomeToSchool.Core.Planning;

/// <summary>Turns a scenario and its travel matrix into a <see cref="RoutingProblem"/>.</summary>
public static class RoutingProblemBuilder
{
    private const long ExclusiveCapacity = 1000;
    private const long UnassignedPenaltyPence = 5_000_000;
    private const int SecondsAfterLastBell = 2 * 60 * 60;

    public static int PickupNode(int requestIndex) => 1 + 2 * requestIndex;

    public static int DeliveryNode(int requestIndex) => 2 + 2 * requestIndex;

    /// <summary>The request a pickup or delivery node belongs to.</summary>
    public static int RequestOf(int node) => (node - 1) / 2;

    public static RoutingProblem Build(Scenario scenario, TravelMatrix matrix, PlanningOptions options, ICollection<string>? warnings = null)
    {
        var locations = new ScenarioLocations(scenario);
        if (matrix.Size != locations.Points.Count)
        {
            throw new ArgumentException("The travel matrix does not match the scenario's locations.", nameof(matrix));
        }

        var schoolsById = scenario.Schools.ToDictionary(s => s.Id);

        // When a service date is given, only pupils travelling that day are planned: one
        // request each, numbered in scenario order. PlanValidator checks this independently.
        var travelling = Enumerable.Range(0, scenario.Pupils.Count)
            .Where(i => options.ServiceDate is not DateOnly date || scenario.Pupils[i].TravelsOn(date))
            .ToArray();
        var requestCount = travelling.Length;
        var nodeCount = 1 + 2 * requestCount;

        var dayStart = (long)options.DayStart.ToTimeSpan().TotalSeconds;
        var horizon = (long)scenario.Schools.Max(s => s.BellTime.ToTimeSpan().TotalSeconds) + SecondsAfterLastBell;

        var nodeLocation = new int[nodeCount];
        var service = new long[nodeCount];
        var earliest = new long[nodeCount];
        var latest = new long[nodeCount];
        var seats = new long[nodeCount];
        var wheelchairs = new long[nodeCount];
        var exclusive = new long[nodeCount];
        var requests = new RideRequest[requestCount];

        // Two reasons a vehicle is kept out of planning, each checked independently by PlanValidator:
        // its own compliance has lapsed on the service date, or no compliant driver is on its call sign.
        bool VehicleCompliant(Vehicle vehicle) =>
            options.ServiceDate is not DateOnly date || ComplianceEvaluator.IsUsableOn(vehicle, date);

        bool IsAvailable(Vehicle vehicle) =>
            VehicleCompliant(vehicle) && Dispatch.IsDispatchable(scenario, vehicle, options.ServiceDate);

        if (options.ServiceDate is DateOnly serviceDate)
        {
            var blocked = scenario.Fleet.Count(v => !ComplianceEvaluator.IsUsableOn(v, serviceDate));
            if (blocked > 0)
            {
                warnings?.Add($"{blocked} vehicle(s) are out of compliance on {serviceDate:d MMMM yyyy} and were left out of planning.");
            }
        }

        if (Dispatch.UsesDrivers(scenario))
        {
            // Count only vehicles that are themselves fine but have no driver to take them out.
            var noDriver = scenario.Fleet.Count(v => VehicleCompliant(v) && !Dispatch.IsDispatchable(scenario, v, options.ServiceDate));
            if (noDriver > 0)
            {
                warnings?.Add($"{noDriver} vehicle(s) had no available driver on their call sign and were left out of planning.");
            }
        }

        nodeLocation[RoutingProblem.DepotNode] = ScenarioLocations.Depot;
        earliest[RoutingProblem.DepotNode] = dayStart;
        latest[RoutingProblem.DepotNode] = horizon;

        for (var request = 0; request < requestCount; request++)
        {
            var i = travelling[request];
            var pupil = scenario.Pupils[i];
            var school = schoolsById[pupil.SchoolId];
            var pickup = PickupNode(request);
            var delivery = DeliveryNode(request);
            var (windowStart, windowEnd) = RideLimits.ArrivalWindow(school, options);

            nodeLocation[pickup] = locations.Home(i);
            nodeLocation[delivery] = locations.School(school.Id);

            service[pickup] = RideLimits.BoardingSeconds(pupil, options);
            service[delivery] = RideLimits.AlightingSeconds(pupil, options);

            earliest[pickup] = dayStart;
            latest[pickup] = windowEnd;
            earliest[delivery] = windowStart;
            latest[delivery] = windowEnd;

            seats[pickup] = pupil.UsesWheelchair ? 0 : 1;
            wheelchairs[pickup] = pupil.UsesWheelchair ? 1 : 0;
            exclusive[pickup] = pupil.MustTravelAlone ? ExclusiveCapacity : 1;
            seats[delivery] = -seats[pickup];
            wheelchairs[delivery] = -wheelchairs[pickup];
            exclusive[delivery] = -exclusive[pickup];

            var directSeconds = matrix.Seconds(locations.Home(i), locations.School(school.Id));
            if (RideLimits.IsRelaxed(pupil, directSeconds, options))
            {
                warnings?.Add(
                    $"{pupil.Id}: a direct journey takes about {Math.Ceiling(directSeconds / 60.0)} minutes, longer than the " +
                    $"{pupil.MaxRideMinutes}-minute limit, so the limit was relaxed for this pupil.");
            }

            var allowed = Enumerable.Range(0, scenario.Fleet.Count)
                .Where(v => scenario.Fleet[v].CanCarry(pupil) && IsAvailable(scenario.Fleet[v]))
                .ToArray();
            requests[request] = new RideRequest(
                pickup,
                delivery,
                RideLimits.EffectiveMaxRideSeconds(pupil, directSeconds, options),
                allowed.Length == scenario.Fleet.Count ? null : allowed);
        }

        return new RoutingProblem
        {
            NodeCount = nodeCount,
            VehicleCount = scenario.Fleet.Count,
            NodeLocation = nodeLocation,
            TravelSeconds = ToJagged(matrix, matrix.Seconds),
            TravelMetres = ToJagged(matrix, matrix.Metres),
            ServiceSeconds = service,
            EarliestSeconds = earliest,
            LatestSeconds = latest,
            SeatDemand = seats,
            WheelchairDemand = wheelchairs,
            ExclusiveDemand = exclusive,
            ExclusiveCapacity = ExclusiveCapacity,
            VehicleSeats = scenario.Fleet.Select(v => (long)v.Seats).ToArray(),
            VehicleWheelchairSpaces = scenario.Fleet.Select(v => (long)v.WheelchairSpaces).ToArray(),
            VehicleFixedCostPence = scenario.Fleet.Select(v => ToPence(v.DailyFixedCost)).ToArray(),
            VehiclePencePerKm = scenario.Fleet.Select(v => ToPence(v.CostPerKm * options.ReturnTripFactor)).ToArray(),
            Requests = requests,
            RequestPupil = travelling,
            DayStartSeconds = dayStart,
            HorizonSeconds = horizon,
            MaxWaitSeconds = options.MaxWaitSeconds,
            UnassignedPenaltyPence = UnassignedPenaltyPence,
            TimeLimitSeconds = options.SolverTimeLimitSeconds,
        };
    }

    private static long ToPence(decimal pounds) => (long)Math.Round(pounds * 100m, MidpointRounding.AwayFromZero);

    private static long[][] ToJagged(TravelMatrix matrix, Func<int, int, int> value)
    {
        var rows = new long[matrix.Size][];
        for (var from = 0; from < matrix.Size; from++)
        {
            rows[from] = new long[matrix.Size];
            for (var to = 0; to < matrix.Size; to++)
            {
                rows[from][to] = value(from, to);
            }
        }

        return rows;
    }
}
