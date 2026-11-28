using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Synthetic;
using HomeToSchool.Core.Travel;
using HomeToSchool.Optimisation;

namespace HomeToSchool.Tests;

/// <summary>
/// These run the real optimiser. It always searches for its full time limit, so
/// the limits are short and the tests check that the rules hold, not exact routes.
/// </summary>
public class OptimiserTests
{
    private static readonly PlanningOptions Options = new() { SolverTimeLimitSeconds = 2 };

    [Fact]
    public void Every_pupil_is_planned_within_the_rules_and_for_less_than_the_baseline()
    {
        var scenario = SyntheticScenarioGenerator.Generate(pupilCount: 12, seed: 7);
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, Options);

        var solution = new OrToolsRoutingSolver().Solve(problem, TestContext.Current.CancellationToken);
        var plan = PlanBuilder.Build(scenario, problem, solution, Options);

        Assert.Empty(plan.UnassignedPupilIds);
        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, Options));

        var baseline = SingleOccupancyBaseline.Build(scenario, matrix, Options);
        Assert.True(plan.Routes.Sum(r => r.DailyCost) < baseline.DailyCost);
        Assert.True(plan.Routes.Count < scenario.Pupils.Count);
    }

    [Fact]
    public void A_pupil_who_must_travel_alone_never_shares()
    {
        var scenario = TestData.Scenario(
            [
                TestData.Pupil("P-001", 52.490, -1.890, alone: true),
                TestData.Pupil("P-002", 52.491, -1.889),
                TestData.Pupil("P-003", 52.492, -1.888),
            ],
            [TestData.Taxi("TAXI-01"), TestData.Taxi("TAXI-02")]);
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, Options);

        var solution = new OrToolsRoutingSolver().Solve(problem, TestContext.Current.CancellationToken);
        var plan = PlanBuilder.Build(scenario, problem, solution, Options);

        Assert.Empty(plan.UnassignedPupilIds);
        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, Options));
    }

    [Fact]
    public void A_pupil_no_vehicle_may_carry_is_reported_as_unassigned()
    {
        var scenario = TestData.Scenario(
            [TestData.Pupil("P-001", 52.490, -1.890), TestData.Pupil("P-002", 52.491, -1.889)],
            [TestData.Taxi()]);
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, Options);

        // Rule every vehicle out for the second pupil.
        problem = problem with { Requests = [problem.Requests[0], problem.Requests[1] with { AllowedVehicles = [] }] };

        var solution = new OrToolsRoutingSolver().Solve(problem, TestContext.Current.CancellationToken);
        var plan = PlanBuilder.Build(scenario, problem, solution, Options);

        Assert.Equal(new[] { "P-002" }, plan.UnassignedPupilIds);
        Assert.Single(plan.Routes);
        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, Options));
    }

    [Fact]
    public async Task The_planner_runs_end_to_end_and_reports_where_travel_times_came_from()
    {
        var scenario = SyntheticScenarioGenerator.Generate(pupilCount: 10, seed: 3);
        var planner = new RoutePlanner(new StraightLineRoadNetwork(), new OrToolsRoutingSolver());

        var result = await planner.PlanAsync(scenario, Options, TestContext.Current.CancellationToken);

        Assert.Empty(result.ValidationIssues);
        Assert.Equal(10, result.Summary.PupilsAssigned);
        Assert.Equal(StraightLineRoadNetwork.SourceName, result.TravelSource);
        Assert.True(result.Summary.DailySaving > 0);
        Assert.All(result.Plan.Routes, route => Assert.NotEmpty(route.Path));
    }
}
