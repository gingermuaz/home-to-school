using System.Globalization;
using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Synthetic;

/// <summary>
/// Builds a made-up scenario for demos and tests. Nothing here is real: homes are
/// random points inside a box drawn around Birmingham, schools are invented, and
/// the day rates are illustrative. The same seed always gives the same scenario.
/// Most pupils travel every school day; some have a part-week pattern, and when a
/// week is given a few are away on odd days, so each day's plan differs a little.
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

    private static readonly DayOfWeek[] Weekdays =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

    /// <summary>Absences are made up for this many school days, starting on the Monday of the week given.</summary>
    public const int AbsenceWindowSchoolDays = 10;

    /// <param name="weekOf">
    /// Any date in the week the scenario is for. With it, a few pupils are away on odd days in
    /// the fortnight starting that Monday, and the fleet has compliance records as of that
    /// Monday, a few of them lapsed. Without it, there are no absences and no records.
    /// </param>
    /// <param name="area">
    /// A West Midlands authority, or <see cref="RealSchools.WholeRegion"/>, to plan around its real
    /// special schools (see <see cref="RealSchools"/>). Without it, the schools are made up too.
    /// </param>
    public static Scenario Generate(int pupilCount = 60, int seed = 42, DateOnly? weekOf = null, string? area = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pupilCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pupilCount, ScenarioValidator.MaxPupils);

        if (area is not null)
        {
            return GenerateAround(RealSchools.In(area), area, pupilCount, seed, weekOf);
        }

        var random = new Random(seed);

        var depot = new Depot("Operator depot (synthetic)", PointAt(0.45 + Jitter(random), 0.42 + Jitter(random)));
        var schools = BuildSchools(random, Math.Clamp(pupilCount / 10, 2, SchoolAnchors.Length));
        var pupils = WithAttendance(BuildPupils(random, pupilCount, schools), seed, weekOf);
        var monday = weekOf is DateOnly week ? MondayOf(week) : (DateOnly?)null;
        var fleet = monday is DateOnly m ? WithCompliance(BuildFleet(pupilCount), seed, m) : BuildFleet(pupilCount);
        var (fleetWithCallSigns, drivers) = WithDrivers(fleet, seed, monday);

        return new Scenario($"Synthetic scenario ({pupilCount} pupils, seed {seed})", depot, schools, pupils, fleetWithCallSigns)
        {
            Drivers = drivers,
        };
    }

    /// <summary>
    /// Builds a scenario around real schools. A cluster of them is chosen, as one operator's
    /// work would be; each made-up pupil is given one of those schools and a made-up home a few
    /// kilometres from it. The homes are random points, not addresses, and the bell times, the
    /// depot, the fleet, the drivers and the prices are all made up as in the other mode.
    /// </summary>
    /// <param name="pool">The real schools to choose from, all in the area named.</param>
    public static Scenario GenerateAround(IReadOnlyList<RealSchool> pool, string area, int pupilCount = 60, int seed = 42, DateOnly? weekOf = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pupilCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pupilCount, ScenarioValidator.MaxPupils);
        if (pool.Count == 0) throw new ArgumentException("There are no schools to plan around.", nameof(pool));

        var random = new Random(unchecked(seed * 2_654_435 + 101));

        // One operator serves a cluster of schools: one picked at random, and those nearest it.
        var count = Math.Min(pool.Count, Math.Clamp(pupilCount / 8, 2, 10));
        var centre = pool[random.Next(pool.Count)];
        var chosen = pool
            .OrderBy(school => school.Location.DistanceMetresTo(centre.Location))
            .ThenBy(school => school.Urn, StringComparer.Ordinal)
            .Take(count)
            .ToList();

        var schools = chosen
            .Select(school => new School(school.Urn, school.Name, school.Location, MadeUpBellTime(random)))
            .ToList();

        var depot = new Depot("Operator depot (synthetic)", Offset(Centroid(chosen), random, 1.0, 2.5));
        var pupils = WithAttendance(BuildPupilsAround(random, pupilCount, chosen), seed, weekOf);

        var monday = weekOf is DateOnly week ? MondayOf(week) : (DateOnly?)null;
        var fleet = monday is DateOnly m ? WithCompliance(BuildFleet(pupilCount), seed, m) : BuildFleet(pupilCount);
        var (fleetWithCallSigns, drivers) = WithDrivers(fleet, seed, monday);

        return new Scenario($"{area} special schools ({pupilCount} pupils, seed {seed})", depot, schools, pupils, fleetWithCallSigns)
        {
            Drivers = drivers,
            SchoolSource = RealSchools.Source,
        };
    }

    /// <summary>Made-up pupils, each at one of the schools given, living a few kilometres from it.</summary>
    private static List<Pupil> BuildPupilsAround(Random random, int count, List<RealSchool> schools)
    {
        var pupils = new List<Pupil>(count);
        for (var i = 0; i < count; i++)
        {
            var school = schools[random.Next(schools.Count)];

            // Most live within five kilometres; about one in five lives further out.
            var distanceKm = 0.8 + random.NextDouble() * 4.2 + (random.NextDouble() < 0.2 ? random.NextDouble() * 6 : 0);
            var home = Offset(school.Location, random, distanceKm, distanceKm);

            var usesWheelchair = random.NextDouble() < 0.12;
            var needsAssistant = random.NextDouble() < (usesWheelchair ? 0.6 : 0.3);
            var mustTravelAlone = random.NextDouble() < 0.08;

            // Guideline journey times: 45 minutes for primary age, 75 for secondary age.
            // The school's age range says which; an all-through school could be either.
            var maxRideMinutes = school switch
            {
                { HighAge: > 0 and <= 11 } => 45,
                { LowAge: >= 11 } => 75,
                _ => random.NextDouble() < 0.5 ? 45 : 75,
            };

            pupils.Add(new Pupil($"P-{i + 1:000}", home, school.Urn, usesWheelchair, needsAssistant, mustTravelAlone, maxRideMinutes));
        }

        return pupils;
    }

    /// <summary>A start of the school day between 08:40 and 09:10. Real bell times are not in the register.</summary>
    private static TimeOnly MadeUpBellTime(Random random) => new TimeOnly(8, 40).AddMinutes(5 * random.Next(7));

    private static GeoPoint Centroid(List<RealSchool> schools) => new(
        schools.Average(school => school.Location.Latitude),
        schools.Average(school => school.Location.Longitude));

    /// <summary>A point a random distance (between the two given, in kilometres) and direction away.</summary>
    private static GeoPoint Offset(GeoPoint from, Random random, double minKm, double maxKm)
    {
        var distanceKm = minKm + random.NextDouble() * (maxKm - minKm);
        var bearing = random.NextDouble() * 2 * Math.PI;
        var latitude = from.Latitude + distanceKm * Math.Cos(bearing) / 111.32;
        var longitude = from.Longitude + distanceKm * Math.Sin(bearing) / (111.32 * Math.Cos(from.Latitude * Math.PI / 180));
        return new GeoPoint(Math.Round(latitude, 6), Math.Round(longitude, 6));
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

    /// <summary>
    /// Gives each pupil their travel days and, when a week is given, perhaps an absence or two.
    /// This draws from its own stream of random numbers, and the same count for every pupil,
    /// so the homes, schools and fleet for a seed are exactly what they were before
    /// attendance existed, and one pupil's pattern never shifts another's.
    /// </summary>
    private static List<Pupil> WithAttendance(List<Pupil> pupils, int seed, DateOnly? weekOf)
    {
        var random = new Random(unchecked(seed * 7919 + 17));
        var monday = weekOf is DateOnly date ? MondayOf(date) : (DateOnly?)null;
        var result = new List<Pupil>(pupils.Count);

        foreach (var pupil in pupils)
        {
            var patternRoll = random.NextDouble();
            var dayOff = Weekdays[random.Next(Weekdays.Length)];
            var absenceRoll = random.NextDouble();
            var absencePick = random.Next(AbsenceWindowSchoolDays);
            var secondDayRoll = random.NextDouble();

            DayOfWeek[] travelDays = patternRoll switch
            {
                < 0.78 => [],
                < 0.90 => [.. Weekdays.Where(day => day != dayOff)],
                < 0.96 => [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
                _ => [DayOfWeek.Tuesday, DayOfWeek.Thursday],
            };

            var withPattern = pupil with { TravelDays = travelDays };
            var absences = new List<DateOnly>();

            if (monday is DateOnly start && absenceRoll < 0.30)
            {
                // Only a day the pupil would otherwise travel counts as an absence.
                var theirDays = Enumerable.Range(0, AbsenceWindowSchoolDays)
                    .Select(index => start.AddDays(index / 5 * 7 + index % 5))
                    .Where(day => withPattern.HasTravelDay(day.DayOfWeek))
                    .ToList();

                var first = absencePick % theirDays.Count;
                absences.Add(theirDays[first]);
                if (secondDayRoll < 0.35 && first + 1 < theirDays.Count)
                {
                    absences.Add(theirDays[first + 1]);
                }
            }

            result.Add(withPattern with { Absences = absences });
        }

        return result;
    }

    /// <summary>
    /// Gives every vehicle made-up compliance records as of the Monday given, again from a
    /// random stream of its own. Most are in date, so planning for a day in that week leaves
    /// a few vehicles out, as a real fleet's paperwork would.
    /// </summary>
    private static List<Vehicle> WithCompliance(List<Vehicle> fleet, int seed, DateOnly monday)
    {
        var random = new Random(unchecked(seed * 104729 + 3));
        return fleet.Select(vehicle => SyntheticComplianceGenerator.WithSyntheticCompliance(vehicle, random, monday)).ToList();
    }

    // Made-up driver names. These are staff, not children, and every combination here is invented.
    private static readonly string[] FirstNames =
        ["Amir", "Grace", "Hassan", "Priya", "Liam", "Fatima", "Daniel", "Aisha", "Michael", "Sofia", "Omar", "Chloe", "Raj", "Ellie", "Yusuf", "Nadia"];

    private static readonly string[] LastNames =
        ["Khan", "Walsh", "Begum", "Clarke", "Ahmed", "Doyle", "Patel", "Osei", "Nowak", "Reid", "Hussain", "Brooks", "Ali", "Shah", "Murphy", "Flynn"];

    /// <summary>
    /// Gives each vehicle a call sign and a driver on it, from a random stream of its own so the
    /// rest of the scenario is unchanged. When a week is given the drivers have badge records as
    /// of that Monday, a few of them lapsed, so the dispatch rule leaves a few vehicles out.
    /// </summary>
    private static (List<Vehicle> Fleet, List<Driver> Drivers) WithDrivers(List<Vehicle> fleet, int seed, DateOnly? monday)
    {
        var random = new Random(unchecked(seed * 15485863 + 11));
        var fleetOut = new List<Vehicle>(fleet.Count);
        var drivers = new List<Driver>(fleet.Count);

        for (var i = 0; i < fleet.Count; i++)
        {
            var callSign = (101 + i).ToString(CultureInfo.InvariantCulture);
            fleetOut.Add(fleet[i] with { CallSign = callSign });

            var name = $"{FirstNames[random.Next(FirstNames.Length)]} {LastNames[random.Next(LastNames.Length)]}";
            var driver = new Driver($"DRV-{i + 1:000}", name, callSign);
            drivers.Add(monday is DateOnly m ? WithDriverCompliance(driver, random, m) : driver);
        }

        return (fleetOut, drivers);
    }

    private static Driver WithDriverCompliance(Driver driver, Random random, DateOnly anchor)
    {
        var kinds = ComplianceKinds.RequiredForDriver();
        var expiry = kinds.ToDictionary(kind => kind, _ => anchor.AddDays(random.Next(60, 365)));

        // At most one badge has a problem, and lapses are rarer than for vehicles.
        var affected = kinds[random.Next(kinds.Count)];
        var roll = random.NextDouble();
        if (roll < 0.10)
        {
            expiry[affected] = anchor.AddDays(-random.Next(1, 120));
        }
        else if (roll < 0.25)
        {
            expiry[affected] = anchor.AddDays(random.Next(0, 30));
        }

        var checks = kinds.Where(expiry.ContainsKey).Select(kind => new ComplianceCheck(kind, expiry[kind])).ToList();
        return driver with { Compliance = checks };
    }

    private static DateOnly MondayOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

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
