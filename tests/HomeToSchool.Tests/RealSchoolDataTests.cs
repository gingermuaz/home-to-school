using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Synthetic;
using HomeToSchool.Optimisation;

namespace HomeToSchool.Tests;

/// <summary>
/// Checks on the real schools list built into the app. These hold whatever the register says
/// when the list is next rebuilt, so they test its shape rather than exact counts or names.
/// </summary>
public class RealSchoolDataTests
{
    // The seven metropolitan boroughs and the three shire counties around them, in the order the list is sorted.
    private static readonly string[] Authorities =
    [
        "Birmingham", "Coventry", "Dudley", "Sandwell", "Solihull", "Staffordshire",
        "Walsall", "Warwickshire", "Wolverhampton", "Worcestershire",
    ];

    [Fact]
    public void The_list_is_built_in_with_schools_in_every_authority()
    {
        string[] areas = [.. Authorities, RealSchools.WholeRegion];

        Assert.NotEmpty(RealSchools.All);
        Assert.Equal(areas, RealSchools.Areas);
        Assert.True(Authorities.All(authority => RealSchools.In(authority).Count > 0));
        Assert.Equal(RealSchools.All.Count, RealSchools.In(RealSchools.WholeRegion).Count);
    }

    [Fact]
    public void Every_school_has_its_own_urn_a_name_and_a_place_in_the_west_midlands()
    {
        Assert.Equal(RealSchools.All.Count, RealSchools.All.Select(school => school.Urn).Distinct().Count());

        foreach (var school in RealSchools.All)
        {
            Assert.Matches("^[0-9]{6}$", school.Urn);
            Assert.False(string.IsNullOrWhiteSpace(school.Name));
            // From north Staffordshire to south Worcestershire and Warwickshire.
            Assert.InRange(school.Location.Latitude, 51.9, 53.3);
            Assert.InRange(school.Location.Longitude, -2.8, -1.0);
        }
    }

    [Fact]
    public void A_scenario_for_each_area_is_valid_and_uses_its_real_schools()
    {
        foreach (var area in RealSchools.Areas)
        {
            var scenario = SyntheticScenarioGenerator.Generate(pupilCount: 40, seed: 11, weekOf: new DateOnly(2026, 6, 1), area: area);
            var urns = RealSchools.In(area).Select(school => school.Urn).ToHashSet();

            Assert.Empty(ScenarioValidator.Validate(scenario));
            Assert.True(scenario.Schools.All(school => urns.Contains(school.Id)));
            Assert.Equal(RealSchools.Source, scenario.SchoolSource);
        }
    }

    [Fact]
    public void The_optimiser_plans_a_day_around_real_birmingham_schools_with_every_rule_held()
    {
        var monday = new DateOnly(2026, 6, 1);
        var scenario = SyntheticScenarioGenerator.Generate(pupilCount: 40, seed: 42, weekOf: monday, area: "Birmingham");
        var options = new PlanningOptions { SolverTimeLimitSeconds = 3, ServiceDate = monday };
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, options);

        var plan = PlanBuilder.Build(scenario, problem, new OrToolsRoutingSolver().Solve(problem, TestContext.Current.CancellationToken), options);

        Assert.Empty(plan.UnassignedPupilIds);
        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, options));
    }
}
