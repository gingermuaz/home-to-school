using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Travel;

namespace HomeToSchool.Core.Storage;

/// <summary>One line of a driver's run sheet.</summary>
/// <param name="Index">The stop's place on the route, counting from 0 at the depot.</param>
/// <param name="Time">When to be there. For the first stop it is when to leave.</param>
/// <param name="Needs">What the driver needs to know about a pupil boarding here, for example "P-014: wheelchair".</param>
public sealed record SheetStop(int Index, TimeOnly Time, StopKind Kind, string Title, string Detail, IReadOnlyList<string> Needs, bool Done);

/// <summary>
/// Everything a driver needs for one route of a saved run, and nothing about any other
/// route. It is built here, not in the browser, so a driver's phone is never sent the
/// homes of pupils that driver does not carry.
/// </summary>
/// <param name="TimesAreEstimates">True when the plan was made without real road times.</param>
public sealed record DriverSheet(
    string RunName,
    int RouteNumber,
    DateOnly? Date,
    string? CallSign,
    string? DriverName,
    string Vehicle,
    string VehicleId,
    int Pupils,
    int Schools,
    TimeOnly Leaves,
    TimeOnly Back,
    bool TimesAreEstimates,
    IReadOnlyList<SheetStop> Stops)
{
    /// <summary>The sheet for one route, with the stops already marked as done. Null if the run has no such route.</summary>
    public static DriverSheet? For(SavedRun run, int routeNumber, IReadOnlyList<StopTick> ticks)
    {
        var route = run.Result.Plan.Routes.FirstOrDefault(candidate => candidate.Number == routeNumber);
        if (route is null || route.Stops.Count < 2) return null;

        var pupilsById = run.Scenario.Pupils.ToDictionary(pupil => pupil.Id);
        var schoolsById = run.Scenario.Schools.ToDictionary(school => school.Id);
        var schoolOf = route.Rides.ToDictionary(ride => ride.PupilId, ride => ride.SchoolId);
        var done = ticks.Where(tick => tick.RouteNumber == routeNumber).Select(tick => tick.StopIndex).ToHashSet();
        var last = route.Stops.Count - 1;

        var stops = route.Stops.Select((stop, index) =>
        {
            var isDone = done.Contains(index);

            if (stop.Kind == StopKind.Depot)
            {
                return index == 0
                    ? new SheetStop(index, stop.Departure, stop.Kind, "Leave the depot", stop.Label, [], isDone)
                    : new SheetStop(index, stop.Arrival, stop.Kind, "Back at the depot", stop.Label, [], isDone);
            }

            if (stop.Kind == StopKind.Pickup)
            {
                var needs = stop.PupilIds
                    .Select(id => (Id: id, Needs: pupilsById.TryGetValue(id, out var pupil) ? NeedsOf(pupil) : []))
                    .Where(entry => entry.Needs.Count > 0)
                    .Select(entry => $"{entry.Id}: {string.Join(", ", entry.Needs)}")
                    .ToList();

                return new SheetStop(
                    index,
                    stop.Arrival,
                    stop.Kind,
                    $"Pick up {string.Join(", ", stop.PupilIds)}",
                    $"{stop.OnBoardAfter} on board after this stop",
                    needs,
                    isDone);
            }

            var starts = stop.PupilIds.Count > 0
                && schoolOf.TryGetValue(stop.PupilIds[0], out var schoolId)
                && schoolsById.TryGetValue(schoolId, out var school)
                    ? $" School starts at {school.BellTime:HH:mm}."
                    : "";

            return new SheetStop(index, stop.Arrival, stop.Kind, stop.Label, $"Drop off {string.Join(", ", stop.PupilIds)}.{starts}", [], isDone);
        }).ToList();

        return new DriverSheet(
            run.Name,
            routeNumber,
            run.Options.ServiceDate,
            string.IsNullOrEmpty(route.CallSign) ? null : route.CallSign,
            route.DriverName,
            route.VehicleType + (route.HasPassengerAssistant ? " with passenger assistant" : ""),
            route.VehicleId,
            route.Rides.Count,
            route.Rides.Select(ride => ride.SchoolId).Distinct().Count(),
            stops[0].Time,
            stops[last].Time,
            run.Result.TravelSource != OsrmRoadNetwork.SourceName,
            stops);
    }

    private static List<string> NeedsOf(Domain.Pupil pupil)
    {
        var needs = new List<string>();
        if (pupil.UsesWheelchair) needs.Add("wheelchair");
        if (pupil.NeedsPassengerAssistant) needs.Add("needs the assistant");
        if (pupil.MustTravelAlone) needs.Add("travels alone");
        return needs;
    }
}
