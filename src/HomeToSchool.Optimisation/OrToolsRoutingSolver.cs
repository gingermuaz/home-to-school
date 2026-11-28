using Google.OrTools.ConstraintSolver;
using Duration = Google.Protobuf.WellKnownTypes.Duration;
using HomeToSchool.Core.Planning;

namespace HomeToSchool.Optimisation;

/// <summary>
/// Solves a <see cref="RoutingProblem"/> with the routing library in Google OR-Tools.
/// The problem is a pickup-and-delivery problem with time windows:
/// <list type="bullet">
/// <item>the objective is money: a fixed cost per vehicle used plus a cost per kilometre;</item>
/// <item>a time dimension enforces school arrival windows and each pupil's ride-time limit;</item>
/// <item>three capacity dimensions enforce seats, wheelchair spaces and "must travel alone";</item>
/// <item>pupils may be left unassigned, at a penalty far higher than any real cost.</item>
/// </list>
/// </summary>
public sealed class OrToolsRoutingSolver : IRoutingSolver
{
    private const string TimeDimension = "Time";

    public RoutingSolution Solve(RoutingProblem problem, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var manager = new RoutingIndexManager(problem.NodeCount, problem.VehicleCount, RoutingProblem.DepotNode);
        var routing = new RoutingModel(manager);

        AddCosts(problem, manager, routing);
        var time = AddTime(problem, manager, routing);
        AddCapacity(routing, manager, "Seats", problem.SeatDemand, problem.VehicleSeats);
        AddCapacity(routing, manager, "Wheelchairs", problem.WheelchairDemand, problem.VehicleWheelchairSpaces);
        AddCapacity(routing, manager, "Exclusive", problem.ExclusiveDemand, Enumerable.Repeat(problem.ExclusiveCapacity, problem.VehicleCount).ToArray());
        AddRequests(problem, manager, routing, time);
        FixTimetable(problem, manager, routing, time);

        RoutingSearchParameters parameters = operations_research_constraint_solver.DefaultRoutingSearchParameters();

        // Insertion heuristics cope with pickup-and-delivery pairs; the simpler "cheapest arc" start does not.
        parameters.FirstSolutionStrategy = FirstSolutionStrategy.Types.Value.LocalCheapestInsertion;
        parameters.LocalSearchMetaheuristic = LocalSearchMetaheuristic.Types.Value.GuidedLocalSearch;
        parameters.TimeLimit = new Duration { Seconds = problem.TimeLimitSeconds };

        Assignment? solution = routing.SolveWithParameters(parameters);
        var status = routing.GetStatus().ToString();

        if (solution is null)
        {
            return new RoutingSolution(status, 0, [], Enumerable.Range(0, problem.Requests.Length).ToList());
        }

        return new RoutingSolution(
            status,
            solution.ObjectiveValue(),
            ReadRoutes(problem, manager, routing, time, solution),
            ReadUnassigned(problem, manager, routing, solution));
    }

    /// <summary>Each vehicle costs a fixed amount to use, plus its own rate per kilometre.</summary>
    private static void AddCosts(RoutingProblem problem, RoutingIndexManager manager, RoutingModel routing)
    {
        var callbackByRate = new Dictionary<long, int>();

        for (var vehicle = 0; vehicle < problem.VehicleCount; vehicle++)
        {
            var rate = problem.VehiclePencePerKm[vehicle];
            if (!callbackByRate.TryGetValue(rate, out var callback))
            {
                var costVehicle = vehicle;
                callback = routing.RegisterTransitCallback((long fromIndex, long toIndex) =>
                    problem.ArcCostPence(costVehicle, manager.IndexToNode(fromIndex), manager.IndexToNode(toIndex)));
                callbackByRate[rate] = callback;
            }

            routing.SetArcCostEvaluatorOfVehicle(callback, vehicle);
            routing.SetFixedCostOfVehicle(problem.VehicleFixedCostPence[vehicle], vehicle);
        }
    }

    /// <summary>Tracks the clock along each route and applies the arrival windows.</summary>
    private static RoutingDimension AddTime(RoutingProblem problem, RoutingIndexManager manager, RoutingModel routing)
    {
        int callback = routing.RegisterTransitCallback((long fromIndex, long toIndex) =>
            problem.TransitSeconds(manager.IndexToNode(fromIndex), manager.IndexToNode(toIndex)));

        routing.AddDimension(
            callback,
            problem.MaxWaitSeconds,   // how long a vehicle may wait at a stop
            problem.HorizonSeconds,   // latest time of day anything may happen
            false,                    // vehicles need not leave the depot at time zero
            TimeDimension);

        RoutingDimension time = routing.GetMutableDimension(TimeDimension);

        for (var node = 1; node < problem.NodeCount; node++)
        {
            time.CumulVar(manager.NodeToIndex(node)).SetRange(problem.EarliestSeconds[node], problem.LatestSeconds[node]);
        }

        for (var vehicle = 0; vehicle < problem.VehicleCount; vehicle++)
        {
            time.CumulVar(routing.Start(vehicle)).SetRange(problem.DayStartSeconds, problem.HorizonSeconds);
            time.CumulVar(routing.End(vehicle)).SetRange(problem.DayStartSeconds, problem.HorizonSeconds);
        }

        return time;
    }

    /// <summary>Demand is positive at a pickup and negative at a delivery, so the load is what is on board.</summary>
    private static void AddCapacity(RoutingModel routing, RoutingIndexManager manager, string name, long[] demand, long[] vehicleCapacities)
    {
        int callback = routing.RegisterUnaryTransitCallback((long fromIndex) => demand[manager.IndexToNode(fromIndex)]);

        routing.AddDimensionWithVehicleCapacity(
            callback,
            0,                   // no slack: load only changes at stops
            vehicleCapacities,
            true,                // vehicles leave the depot empty
            name);
    }

    private static void AddRequests(RoutingProblem problem, RoutingIndexManager manager, RoutingModel routing, RoutingDimension time)
    {
        Solver solver = routing.solver();

        foreach (var request in problem.Requests)
        {
            long pickup = manager.NodeToIndex(request.PickupNode);
            long delivery = manager.NodeToIndex(request.DeliveryNode);

            // Same vehicle, home before school.
            routing.AddPickupAndDelivery(pickup, delivery);
            solver.Add(solver.MakeEquality(routing.VehicleVar(pickup), routing.VehicleVar(delivery)));
            solver.Add(solver.MakeLessOrEqual(time.CumulVar(pickup), time.CumulVar(delivery)));

            // Ride-time limit: arrival at school minus arrival at home.
            solver.Add(solver.MakeLessOrEqual(
                solver.MakeDifference(time.CumulVar(delivery), time.CumulVar(pickup)),
                request.MaxRideSeconds));

            // Vehicles that cannot carry this pupil (no passenger assistant, no wheelchair space).
            if (request.AllowedVehicles is not null)
            {
                var allowed = request.AllowedVehicles.ToHashSet();
                for (var vehicle = 0; vehicle < problem.VehicleCount; vehicle++)
                {
                    if (allowed.Contains(vehicle)) continue;

                    routing.VehicleVar(pickup).RemoveValue(vehicle);
                    routing.VehicleVar(delivery).RemoveValue(vehicle);
                }
            }

            // Leaving a pupil out is allowed but very expensive, so a plan is still
            // returned when the fleet or the time windows make a full one impossible.
            routing.AddDisjunction(new long[] { pickup }, problem.UnassignedPenaltyPence);
            routing.AddDisjunction(new long[] { delivery }, problem.UnassignedPenaltyPence);
        }
    }

    /// <summary>
    /// The optimiser only needs to know a timetable exists. This pins down a
    /// sensible one: reach each school as early as its window allows, then pick
    /// each pupil up as late as possible so nobody sits on a vehicle needlessly.
    /// </summary>
    private static void FixTimetable(RoutingProblem problem, RoutingIndexManager manager, RoutingModel routing, RoutingDimension time)
    {
        foreach (var request in problem.Requests)
        {
            routing.AddVariableMinimizedByFinalizer(time.CumulVar(manager.NodeToIndex(request.DeliveryNode)));
        }

        foreach (var request in problem.Requests)
        {
            routing.AddVariableMaximizedByFinalizer(time.CumulVar(manager.NodeToIndex(request.PickupNode)));
        }

        for (var vehicle = 0; vehicle < problem.VehicleCount; vehicle++)
        {
            routing.AddVariableMaximizedByFinalizer(time.CumulVar(routing.Start(vehicle)));
            routing.AddVariableMinimizedByFinalizer(time.CumulVar(routing.End(vehicle)));
        }
    }

    private static List<SolvedRoute> ReadRoutes(RoutingProblem problem, RoutingIndexManager manager, RoutingModel routing, RoutingDimension time, Assignment solution)
    {
        var routes = new List<SolvedRoute>();

        for (var vehicle = 0; vehicle < problem.VehicleCount; vehicle++)
        {
            if (!routing.IsVehicleUsed(solution, vehicle)) continue;

            var nodes = new List<int>();
            var arrivals = new List<long>();
            long index = routing.Start(vehicle);

            while (true)
            {
                nodes.Add(manager.IndexToNode(index));
                arrivals.Add(solution.Min(time.CumulVar(index)));

                if (routing.IsEnd(index)) break;
                index = solution.Value(routing.NextVar(index));
            }

            routes.Add(new SolvedRoute(vehicle, nodes.ToArray(), arrivals.ToArray()));
        }

        return routes;
    }

    /// <summary>A node that points at itself was skipped.</summary>
    private static List<int> ReadUnassigned(RoutingProblem problem, RoutingIndexManager manager, RoutingModel routing, Assignment solution)
    {
        var unassigned = new List<int>();

        for (var i = 0; i < problem.Requests.Length; i++)
        {
            long pickup = manager.NodeToIndex(problem.Requests[i].PickupNode);
            if (solution.Value(routing.NextVar(pickup)) == pickup)
            {
                unassigned.Add(i);
            }
        }

        return unassigned;
    }
}
