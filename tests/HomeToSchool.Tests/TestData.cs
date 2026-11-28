using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Travel;

namespace HomeToSchool.Tests;

/// <summary>Small hand-made scenarios, so each test states exactly what it depends on.</summary>
internal static class TestData
{
    public static readonly Depot Depot = new("Depot", new GeoPoint(52.480, -1.900));

    public static readonly School School = new("SCH-A", "School A", new GeoPoint(52.500, -1.880), new TimeOnly(8, 45));

    public static Pupil Pupil(string id, double latitude, double longitude, bool wheelchair = false, bool assistant = false, bool alone = false, int maxRideMinutes = 75) =>
        new(id, new GeoPoint(latitude, longitude), School.Id, wheelchair, assistant, alone, maxRideMinutes);

    public static Vehicle Taxi(string id = "TAXI-01") => new(id, "Saloon taxi", 4, 0, false, 95m, 0.50m);

    public static Vehicle TaxiWithAssistant(string id = "TAXI-PA-01") => new(id, "Saloon taxi", 3, 0, true, 165m, 0.50m);

    public static Vehicle WheelchairVehicle(string id = "WAV-01") => new(id, "Wheelchair-accessible vehicle", 3, 1, false, 140m, 0.65m);

    public static Scenario Scenario(IEnumerable<Pupil> pupils, IEnumerable<Vehicle> fleet) =>
        new("Test scenario", Depot, [School], pupils.ToList(), fleet.ToList());

    public static TravelMatrix MatrixFor(Scenario scenario) =>
        new StraightLineRoadNetwork().GetMatrixAsync(new ScenarioLocations(scenario).Points).GetAwaiter().GetResult();

    /// <summary>
    /// A solution that visits the nodes in the order given with no waiting, timed
    /// so the first school arrival lands exactly when the arrival window opens.
    /// </summary>
    public static RoutingSolution SolutionVisiting(RoutingProblem problem, int vehicle, params int[] nodes)
    {
        var offsets = new long[nodes.Length];
        for (var i = 1; i < nodes.Length; i++)
        {
            offsets[i] = offsets[i - 1] + problem.TransitSeconds(nodes[i - 1], nodes[i]);
        }

        var firstDelivery = Array.FindIndex(nodes, node => node != RoutingProblem.DepotNode && node % 2 == 0);
        var start = problem.EarliestSeconds[nodes[firstDelivery]] - offsets[firstDelivery];
        var arrivals = offsets.Select(offset => start + offset).ToArray();

        return new RoutingSolution("hand-built", 0, [new SolvedRoute(vehicle, nodes, arrivals)], []);
    }
}
