using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Synthetic;

/// <summary>
/// Builds a made-up scenario for demos and tests. Nothing here is real: homes are
/// random points inside a box drawn around Birmingham, schools are invented, and
/// the day rates are illustrative. The same seed always gives the same scenario.
/// </summary>
public static class SyntheticScenarioGenerator
{
    private const double South = 52.42, North = 52.54, West = -1.98, East = -1.78;

    private static readonly (double X, double Y)[] SchoolAnchors =
        [(0.25, 0.30), (0.72, 0.25), (0.50, 0.58), (0.20, 0.78), (0.78, 0.80)];

    private static readonly TimeOnly[] BellTimes =
        [new(8, 45), new(8, 50), new(9, 0), new(8, 55), new(9, 5)];

    private static readonly (string Code, string Name, int Seats, int WheelchairSpaces, decimal DayRate, decimal PerKm, int PupilsPerVehicle)[] VehicleTypes =
    [
        ("TAXI", "Saloon taxi", 4, 0, 95m, 0.50m, 6),
        ("MPV", "People carrier", 6, 0, 120m, 0.60m, 8),
        ("WAV", "Wheelchair-accessible vehicle", 3, 1, 140m, 0.65m, 8),
        ("BUS", "Accessible minibus", 10, 2, 210m, 0.90m, 15),
    ];

    private const decimal PassengerAssistantDayRate = 70m;

    public static Scenario Generate(int pupilCount = 60, int seed = 42)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pupilCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pupilCount, ScenarioValidator.MaxPupils);

        var random = new Random(seed);

        var depot = new Depot("Operator depot (synthetic)", PointAt(0.45 + Jitter(random), 0.42 + Jitter(random)));
        var schools = BuildSchools(random, Math.Clamp(pupilCount / 10, 2, SchoolAnchors.Length));
        var pupils = BuildPupils(random, pupilCount, schools);
        var fleet = BuildFleet(pupilCount);

        return new Scenario($"Synthetic scenario ({pupilCount} pupils, seed {seed})", depot, schools, pupils, fleet);
    }

    private static List<School> BuildSchools(Random random, int count)
    {
        var schools = new List<School>(count);
        for (var i = 0; i < count; i++)
        {
            var (x, y) = SchoolAnchors[i];
            var letter = (char)('A' + i);
            schools.Add(new School(
                $"SCH-{letter}",
                $"Demo School {letter}",
                PointAt(x + Jitter(random), y + Jitter(random)),
                BellTimes[i]));
        }

        return schools;
    }

    private static List<Pupil> BuildPupils(Random random, int count, List<School> schools)
    {
        var pupils = new List<Pupil>(count);
        for (var i = 0; i < count; i++)
        {
            var home = PointAt(random.NextDouble(), random.NextDouble());

            // SEND pupils often attend a specialist school that is not their nearest one.
            var school = random.NextDouble() < 0.7
                ? schools.MinBy(s => s.Location.DistanceMetresTo(home))!
                : schools[random.Next(schools.Count)];

            var usesWheelchair = random.NextDouble() < 0.12;
            var needsAssistant = random.NextDouble() < (usesWheelchair ? 0.6 : 0.3);
            var mustTravelAlone = random.NextDouble() < 0.08;

            // Guideline journey times: 45 minutes for primary age, 75 for secondary age.
            var maxRideMinutes = random.NextDouble() < 0.5 ? 45 : 75;

            pupils.Add(new Pupil($"P-{i + 1:000}", home, school.Id, usesWheelchair, needsAssistant, mustTravelAlone, maxRideMinutes));
        }

        return pupils;
    }

    private static List<Vehicle> BuildFleet(int pupilCount)
    {
        var fleet = new List<Vehicle>();
        foreach (var type in VehicleTypes)
        {
            var count = Math.Max(2, (int)Math.Ceiling(pupilCount / (double)type.PupilsPerVehicle));
            for (var i = 1; i <= count; i++)
            {
                fleet.Add(new Vehicle($"{type.Code}-{i:00}", type.Name, type.Seats, type.WheelchairSpaces, false, type.DayRate, type.PerKm));

                // The passenger assistant takes one of the seats and adds to the day rate.
                fleet.Add(new Vehicle($"{type.Code}-PA-{i:00}", type.Name, type.Seats - 1, type.WheelchairSpaces, true, type.DayRate + PassengerAssistantDayRate, type.PerKm));
            }
        }

        return fleet;
    }

    private static double Jitter(Random random) => (random.NextDouble() - 0.5) * 0.08;

    private static GeoPoint PointAt(double x, double y) => new(
        Math.Round(South + Math.Clamp(y, 0, 1) * (North - South), 6),
        Math.Round(West + Math.Clamp(x, 0, 1) * (East - West), 6));
}
