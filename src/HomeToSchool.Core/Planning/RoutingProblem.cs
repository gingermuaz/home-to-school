namespace HomeToSchool.Core.Planning;

/// <summary>
/// The planning problem reduced to plain numbers, ready to hand to an optimiser.
/// It is a pickup-and-delivery problem with time windows: node 0 is the depot and
/// each pupil being planned has a pickup node (home) and a delivery node (school).
/// All times are seconds since midnight and all money is whole pence.
/// </summary>
public sealed record RoutingProblem
{
    public const int DepotNode = 0;

    public required int NodeCount { get; init; }

    public required int VehicleCount { get; init; }

    /// <summary>For each node, its row and column in the travel matrices.</summary>
    public required int[] NodeLocation { get; init; }

    public required long[][] TravelSeconds { get; init; }

    public required long[][] TravelMetres { get; init; }

    /// <summary>Time spent at each node boarding or alighting.</summary>
    public required long[] ServiceSeconds { get; init; }

    /// <summary>Earliest allowed arrival at each node.</summary>
    public required long[] EarliestSeconds { get; init; }

    /// <summary>Latest allowed arrival at each node.</summary>
    public required long[] LatestSeconds { get; init; }

    /// <summary>Seats taken (positive at a pickup) or freed (negative at a delivery) at each node.</summary>
    public required long[] SeatDemand { get; init; }

    public required long[] WheelchairDemand { get; init; }

    /// <summary>
    /// Enforces "must travel alone". Such a pupil takes the vehicle's whole
    /// <see cref="ExclusiveCapacity"/>; every other pupil takes one unit.
    /// </summary>
    public required long[] ExclusiveDemand { get; init; }

    public required long ExclusiveCapacity { get; init; }

    public required long[] VehicleSeats { get; init; }

    public required long[] VehicleWheelchairSpaces { get; init; }

    /// <summary>Cost of using each vehicle at all.</summary>
    public required long[] VehicleFixedCostPence { get; init; }

    /// <summary>Running cost of each vehicle, already including the return trip.</summary>
    public required long[] VehiclePencePerKm { get; init; }

    public required RideRequest[] Requests { get; init; }

    /// <summary>
    /// For each request, where its pupil sits in the scenario's list of pupils.
    /// The two differ when a service date leaves some pupils out of the day's plan.
    /// </summary>
    public required int[] RequestPupil { get; init; }

    public required long DayStartSeconds { get; init; }

    public required long HorizonSeconds { get; init; }

    public required long MaxWaitSeconds { get; init; }

    /// <summary>Charged for each node left unserved, so pupils are only left out when unavoidable.</summary>
    public required long UnassignedPenaltyPence { get; init; }

    public required int TimeLimitSeconds { get; init; }

    public long Seconds(int fromNode, int toNode) => TravelSeconds[NodeLocation[fromNode]][NodeLocation[toNode]];

    public long Metres(int fromNode, int toNode) => TravelMetres[NodeLocation[fromNode]][NodeLocation[toNode]];

    /// <summary>Time from arriving at one node to arriving at the next: service, then the drive.</summary>
    public long TransitSeconds(int fromNode, int toNode) => ServiceSeconds[fromNode] + Seconds(fromNode, toNode);

    public long ArcCostPence(int vehicle, int fromNode, int toNode) =>
        (Metres(fromNode, toNode) * VehiclePencePerKm[vehicle] + 500) / 1000;
}

/// <summary>One pupil's journey.</summary>
/// <param name="AllowedVehicles">Vehicles able to carry this pupil, or null if any can.</param>
public sealed record RideRequest(int PickupNode, int DeliveryNode, long MaxRideSeconds, int[]? AllowedVehicles);

/// <summary>What an optimiser hands back.</summary>
/// <param name="UnassignedRequests">Indexes into <see cref="RoutingProblem.Requests"/> that could not be served.</param>
public sealed record RoutingSolution(
    string Status,
    long ObjectivePence,
    IReadOnlyList<SolvedRoute> Routes,
    IReadOnlyList<int> UnassignedRequests);

/// <param name="Nodes">Nodes in visiting order, starting and ending at the depot.</param>
/// <param name="ArrivalSeconds">Arrival time at each node, in the same order.</param>
public sealed record SolvedRoute(int Vehicle, int[] Nodes, long[] ArrivalSeconds);

/// <summary>An optimiser that can solve a <see cref="RoutingProblem"/>.</summary>
public interface IRoutingSolver
{
    RoutingSolution Solve(RoutingProblem problem, CancellationToken cancellationToken = default);
}
