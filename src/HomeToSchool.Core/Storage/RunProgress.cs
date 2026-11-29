using HomeToSchool.Core.Planning;

namespace HomeToSchool.Core.Storage;

/// <summary>A stop on one of a saved run's routes that the driver has marked as done.</summary>
/// <param name="StopIndex">The stop's place on the route, counting from 0 at the depot.</param>
public sealed record StopTick(int RouteNumber, int StopIndex, DateTime DoneAtUtc);

public enum RouteStatus
{
    /// <summary>No stop has been marked as done.</summary>
    NotStarted,

    /// <summary>Some stops are done and some are not.</summary>
    OnTheRoad,

    /// <summary>Every stop is done, including the return to the depot.</summary>
    Finished,
}

/// <summary>The earliest stop on a route that has not been marked as done.</summary>
/// <param name="PlannedTime">When the plan has the vehicle there. Not a forecast: nothing here knows where the vehicle is.</param>
public sealed record NextStop(int StopIndex, TimeOnly PlannedTime, string Label);

/// <summary>How far one route has got, going only by the stops its driver has marked as done.</summary>
public sealed record RouteProgress(
    int Number,
    string? CallSign,
    string? DriverName,
    string VehicleId,
    string VehicleType,
    bool HasPassengerAssistant,
    int Pupils,
    int Stops,
    int StopsDone,
    IReadOnlyList<int> DoneStops,
    RouteStatus Status,
    NextStop? Next,
    DateTime? LastDoneAtUtc);

/// <summary>
/// The progress of every route of a saved run, for the office to see at a glance.
/// It reports what drivers have marked and the times that were planned. It makes
/// no claim about a vehicle being early or late.
/// </summary>
public sealed record RunProgress(
    Guid RunId,
    string Name,
    DateOnly? ServiceDate,
    IReadOnlyList<RouteProgress> Routes,
    int RoutesNotStarted,
    int RoutesOnTheRoad,
    int RoutesFinished)
{
    /// <summary>Whether the run has that route and the route has that stop.</summary>
    public static bool HasStop(SavedRun run, int routeNumber, int stopIndex)
    {
        var route = run.Result.Plan.Routes.FirstOrDefault(candidate => candidate.Number == routeNumber);
        return route is not null && stopIndex >= 0 && stopIndex < route.Stops.Count;
    }

    public static RunProgress For(SavedRun run, IReadOnlyList<StopTick> ticks)
    {
        var routes = run.Result.Plan.Routes.Select(route => ForRoute(route, ticks)).ToList();

        return new RunProgress(
            run.Id,
            run.Name,
            run.Options.ServiceDate,
            routes,
            routes.Count(route => route.Status == RouteStatus.NotStarted),
            routes.Count(route => route.Status == RouteStatus.OnTheRoad),
            routes.Count(route => route.Status == RouteStatus.Finished));
    }

    private static RouteProgress ForRoute(PlannedRoute route, IReadOnlyList<StopTick> ticks)
    {
        // A tick for a stop the route does not have is ignored rather than counted.
        var mine = ticks
            .Where(tick => tick.RouteNumber == route.Number && tick.StopIndex >= 0 && tick.StopIndex < route.Stops.Count)
            .ToList();
        var done = mine.Select(tick => tick.StopIndex).Distinct().Order().ToList();

        var status = done.Count == 0 ? RouteStatus.NotStarted
            : done.Count == route.Stops.Count ? RouteStatus.Finished
            : RouteStatus.OnTheRoad;

        // Drivers may mark stops out of order, so "next" is the earliest stop still to do.
        var nextIndex = Enumerable.Range(0, route.Stops.Count).Where(index => !done.Contains(index)).Cast<int?>().FirstOrDefault();

        return new RouteProgress(
            route.Number,
            string.IsNullOrEmpty(route.CallSign) ? null : route.CallSign,
            route.DriverName,
            route.VehicleId,
            route.VehicleType,
            route.HasPassengerAssistant,
            route.Rides.Count,
            route.Stops.Count,
            done.Count,
            done,
            status,
            nextIndex is int index ? Describe(route, index) : null,
            mine.Count == 0 ? null : mine.Max(tick => tick.DoneAtUtc));
    }

    private static NextStop Describe(PlannedRoute route, int index)
    {
        var stop = route.Stops[index];
        var last = route.Stops.Count - 1;

        return stop.Kind switch
        {
            StopKind.Depot when index == 0 => new NextStop(index, stop.Departure, "Leave the depot"),
            StopKind.Depot when index == last => new NextStop(index, stop.Arrival, "Back at the depot"),
            StopKind.Pickup => new NextStop(index, stop.Arrival, $"Pick up {string.Join(", ", stop.PupilIds)}"),
            _ => new NextStop(index, stop.Arrival, stop.Label),
        };
    }
}
