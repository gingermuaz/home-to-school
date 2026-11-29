using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Travel;

namespace HomeToSchool.Core.Planning;

/// <summary>One pupil's run in the baseline: depot, home, school, depot, in a vehicle of their own.</summary>
public sealed record BaselineRun(string PupilId, string VehicleType, bool HasPassengerAssistant, double DistanceKm, int RideMinutes, decimal DailyCost);

public sealed record BaselinePlan(IReadOnlyList<BaselineRun> Runs)
{
    public decimal DailyCost => Runs.Sum(r => r.DailyCost);

    public double DistanceKm => Math.Round(Runs.Sum(r => r.DistanceKm), 2);
}

/// <summary>
/// The comparison case: every pupil travels alone in the cheapest vehicle type
/// that can carry them. This is a deliberate worst case, not a picture of how any
/// council runs its transport today, and savings against it should be read that way.
/// With a service date, only pupils travelling that day have a run.
/// </summary>
public static class SingleOccupancyBaseline
{
    public static BaselinePlan Build(Scenario scenario, TravelMatrix matrix, PlanningOptions options)
    {
        var locations = new ScenarioLocations(scenario);
        var runs = new List<BaselineRun>(scenario.Pupils.Count);

        for (var i = 0; i < scenario.Pupils.Count; i++)
        {
            var pupil = scenario.Pupils[i];
            if (options.ServiceDate is DateOnly date && !pupil.TravelsOn(date)) continue;

            var home = locations.Home(i);
            var school = locations.School(pupil.SchoolId);

            long metres = matrix.Metres(ScenarioLocations.Depot, home) + matrix.Metres(home, school) + matrix.Metres(school, ScenarioLocations.Depot);
            var rideSeconds = RideLimits.BoardingSeconds(pupil, options) + matrix.Seconds(home, school);

            var cheapest = scenario.Fleet
                .Where(v => v.CanCarry(pupil))
                .Select(v => (Vehicle: v, Cost: PlanBuilder.DailyCost(v, metres, options)))
                .OrderBy(x => x.Cost)
                .FirstOrDefault();

            if (cheapest.Vehicle is null) continue;

            runs.Add(new BaselineRun(
                pupil.Id,
                cheapest.Vehicle.TypeName,
                cheapest.Vehicle.HasPassengerAssistant,
                Math.Round(metres / 1000.0, 2),
                (int)Math.Ceiling(rideSeconds / 60.0),
                cheapest.Cost));
        }

        return new BaselinePlan(runs);
    }
}
