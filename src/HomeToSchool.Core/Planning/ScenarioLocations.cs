using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Planning;

/// <summary>
/// The fixed order in which a scenario's places appear in a travel matrix:
/// the depot first, then each pupil's home, then each school.
/// </summary>
public sealed class ScenarioLocations
{
    private readonly Dictionary<string, int> _schoolIndexById;

    public ScenarioLocations(Scenario scenario)
    {
        var points = new List<GeoPoint>(1 + scenario.Pupils.Count + scenario.Schools.Count) { scenario.Depot.Location };
        points.AddRange(scenario.Pupils.Select(p => p.Home));
        points.AddRange(scenario.Schools.Select(s => s.Location));
        Points = points;

        _schoolIndexById = scenario.Schools
            .Select((school, index) => (school.Id, Index: 1 + scenario.Pupils.Count + index))
            .ToDictionary(x => x.Id, x => x.Index);
    }

    public const int Depot = 0;

    public IReadOnlyList<GeoPoint> Points { get; }

    public int Home(int pupilIndex) => 1 + pupilIndex;

    public int School(string schoolId) => _schoolIndexById[schoolId];
}
