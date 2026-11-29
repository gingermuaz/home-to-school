using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Synthetic;
using HomeToSchool.Optimisation;

namespace HomeToSchool.Tests;

/// <summary>
/// Building a scenario around real schools, proven here against made-up "fixture" schools so
/// the logic does not depend on what the real list holds. The real list itself is checked in
/// <see cref="RealSchoolDataTests"/>.
/// </summary>
public class RealSchoolTests
{
    private static readonly DateOnly Monday = new(2026, 6, 1);

    // Made-up schools at made-up positions around Birmingham. Not real establishments.
    private static readonly RealSchool[] Fixture =
    [
        new("900001", "Fixture Primary Special", "Fixtureshire", "Town A", "ZZ1 1AA", new GeoPoint(52.480, -1.900), 4, 11),
        new("900002", "Fixture Secondary Special", "Fixtureshire", "Town B", "ZZ1 1AB", new GeoPoint(52.495, -1.870), 11, 19),
        new("900003", "Fixture All-through Special", "Fixtureshire", "Town C", "ZZ1 1AC", new GeoPoint(52.460, -1.930), 3, 19),
        new("900004", "Fixture Far Special", "Fixtureshire", "Town D", "ZZ1 1AD", new GeoPoint(52.600, -2.100), 5, 19),
    ];

    private static readonly string FixtureList = string.Join('\n',
        "Urn\tName\tAuthority\tTown\tPostcode\tLatitude\tLongitude\tLowAge\tHighAge\tType",
        "900001\tFixture Primary Special\tFixtureshire\tTown A\tZZ1 1AA\t52.480000\t-1.900000\t4\t11\tCommunity special school",
        "900002\tFixture Secondary Special\tFixtureshire\tTown B\tZZ1 1AB\t52.495000\t-1.870000\t11\t19\tAcademy special converter",
        "",
        "900003\tFixture All-through Special\tFixtureshire\tTown C\tZZ1 1AC\t52.460000\t-1.930000\t\t\tFoundation special school");

    // ---- Reading the list ----

    [Fact]
    public void The_list_is_read_with_its_positions_and_ages()
    {
        var schools = RealSchools.Parse(new StringReader(FixtureList));

        Assert.Equal(3, schools.Count);
        Assert.Equal(new RealSchool("900001", "Fixture Primary Special", "Fixtureshire", "Town A", "ZZ1 1AA", new GeoPoint(52.48, -1.9), 4, 11), schools[0]);
        Assert.Equal(0, schools[2].LowAge);
        Assert.Equal(0, schools[2].HighAge);
    }

    [Fact]
    public void A_list_with_the_wrong_columns_or_a_broken_line_is_refused()
    {
        Assert.Throws<InvalidDataException>(() => RealSchools.Parse(new StringReader("Urn\tName\n1\tA")));
        Assert.Throws<InvalidDataException>(() => RealSchools.Parse(new StringReader(FixtureList + "\n900005\tToo few cells")));
    }

    // ---- Building a scenario around real schools ----

    [Fact]
    public void A_scenario_around_real_schools_uses_only_those_schools_by_their_urn()
    {
        var scenario = SyntheticScenarioGenerator.GenerateAround(Fixture, "Fixtureshire", pupilCount: 40, seed: 7);
        var urns = Fixture.Select(school => school.Urn).ToHashSet();

        Assert.True(scenario.Schools.All(school => urns.Contains(school.Id)));
        Assert.True(scenario.Schools.All(school => Fixture.Single(f => f.Urn == school.Id) is var real && real.Name == school.Name && real.Location == school.Location));
        Assert.True(scenario.Pupils.All(pupil => urns.Contains(pupil.SchoolId)));
        Assert.Equal(RealSchools.Source, scenario.SchoolSource);
        Assert.StartsWith("Fixtureshire special schools", scenario.Name);
        Assert.Empty(ScenarioValidator.Validate(scenario));
    }

    [Fact]
    public void The_schools_chosen_are_one_school_and_its_nearest_neighbours()
    {
        // 24 pupils plan around three schools: whichever is picked, the other two are the nearest to it.
        for (var seed = 1; seed <= 20; seed++)
        {
            var ids = SyntheticScenarioGenerator.GenerateAround(Fixture, "Fixtureshire", pupilCount: 24, seed: seed)
                .Schools.Select(school => school.Id).ToHashSet();

            Assert.Equal(3, ids.Count);
            Assert.Contains(Fixture, centre => Fixture
                .OrderBy(school => school.Location.DistanceMetresTo(centre.Location))
                .Take(3)
                .Select(school => school.Urn)
                .ToHashSet()
                .SetEquals(ids));
        }
    }

    [Fact]
    public void Made_up_schools_have_no_source()
    {
        Assert.Null(SyntheticScenarioGenerator.Generate(pupilCount: 16, seed: 1).SchoolSource);
    }

    [Fact]
    public void Each_made_up_home_is_a_few_kilometres_from_its_school_and_never_on_it()
    {
        var scenario = SyntheticScenarioGenerator.GenerateAround(Fixture, "Fixtureshire", pupilCount: 120, seed: 3);
        var schoolsById = scenario.Schools.ToDictionary(school => school.Id);

        foreach (var pupil in scenario.Pupils)
        {
            var kilometres = pupil.Home.DistanceMetresTo(schoolsById[pupil.SchoolId].Location) / 1000;
            Assert.InRange(kilometres, 0.6, 11.5);
        }
    }

    [Fact]
    public void A_pupil_s_ride_limit_follows_the_age_range_of_their_school()
    {
        var scenario = SyntheticScenarioGenerator.GenerateAround(Fixture, "Fixtureshire", pupilCount: 80, seed: 5);

        Assert.True(scenario.Pupils.Where(p => p.SchoolId == "900001").All(p => p.MaxRideMinutes == 45));
        Assert.True(scenario.Pupils.Where(p => p.SchoolId == "900002").All(p => p.MaxRideMinutes == 75));
    }

    [Fact]
    public void The_same_seed_gives_the_same_scenario_and_another_seed_a_different_one()
    {
        var first = SyntheticScenarioGenerator.GenerateAround(Fixture, "Fixtureshire", pupilCount: 30, seed: 9);
        var again = SyntheticScenarioGenerator.GenerateAround(Fixture, "Fixtureshire", pupilCount: 30, seed: 9);
        var other = SyntheticScenarioGenerator.GenerateAround(Fixture, "Fixtureshire", pupilCount: 30, seed: 10);

        Assert.Equal(first.Pupils.Select(p => p.Home), again.Pupils.Select(p => p.Home));
        Assert.Equal(first.Schools, again.Schools);
        Assert.NotEqual(first.Pupils[0].Home, other.Pupils[0].Home);
    }

    [Fact]
    public void A_scenario_around_real_schools_for_a_week_has_drivers_absences_and_compliance_like_any_other()
    {
        var scenario = SyntheticScenarioGenerator.GenerateAround(Fixture, "Fixtureshire", pupilCount: 40, seed: 7, weekOf: Monday);

        Assert.Equal(scenario.Fleet.Count, scenario.Drivers.Count);
        Assert.Contains(scenario.Pupils, pupil => pupil.Absences.Count > 0);
        Assert.True(scenario.Fleet.All(vehicle => vehicle.Compliance.Count > 0));
        Assert.Empty(ScenarioValidator.Validate(scenario));
    }

    [Fact]
    public void The_optimiser_plans_a_day_around_real_schools_with_every_rule_held()
    {
        var scenario = SyntheticScenarioGenerator.GenerateAround(Fixture, "Fixtureshire", pupilCount: 30, seed: 7, weekOf: Monday);
        var options = new PlanningOptions { SolverTimeLimitSeconds = 2, ServiceDate = Monday };
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, options);

        var plan = PlanBuilder.Build(scenario, problem, new OrToolsRoutingSolver().Solve(problem, TestContext.Current.CancellationToken), options);

        Assert.Empty(plan.UnassignedPupilIds);
        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, options));
    }

    [Fact]
    public void Asking_for_an_area_without_real_schools_is_refused()
    {
        Assert.Throws<ArgumentException>(() => SyntheticScenarioGenerator.Generate(pupilCount: 10, seed: 1, area: "Atlantis"));
        Assert.Throws<ArgumentException>(() => SyntheticScenarioGenerator.GenerateAround([], "Nowhere", pupilCount: 10));
    }
}
