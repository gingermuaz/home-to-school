using HomeToSchool.Core.Planning;

namespace HomeToSchool.Tests;

public class BaselineAndSummaryTests
{
    private static readonly PlanningOptions Options = new();

    [Fact]
    public void Each_pupil_gets_the_cheapest_vehicle_that_can_carry_them()
    {
        var scenario = TestData.Scenario(
            [TestData.Pupil("P-001", 52.49, -1.89), TestData.Pupil("P-002", 52.47, -1.91, wheelchair: true), TestData.Pupil("P-003", 52.49, -1.91, assistant: true)],
            [TestData.WheelchairVehicle(), TestData.TaxiWithAssistant(), TestData.Taxi()]);

        var baseline = SingleOccupancyBaseline.Build(scenario, TestData.MatrixFor(scenario), Options);

        Assert.Equal(3, baseline.Runs.Count);
        Assert.Equal("Saloon taxi", baseline.Runs[0].VehicleType);
        Assert.False(baseline.Runs[0].HasPassengerAssistant);
        Assert.Equal("Wheelchair-accessible vehicle", baseline.Runs[1].VehicleType);
        Assert.True(baseline.Runs[2].HasPassengerAssistant);
    }

    [Fact]
    public void A_baseline_run_costs_the_day_rate_plus_mileage_there_and_back()
    {
        var scenario = TestData.Scenario([TestData.Pupil("P-001", 52.49, -1.89)], [TestData.Taxi()]);
        var matrix = TestData.MatrixFor(scenario);

        var run = SingleOccupancyBaseline.Build(scenario, matrix, Options).Runs.Single();

        var metres = matrix.Metres(0, 1) + matrix.Metres(1, 2) + matrix.Metres(2, 0);
        var expected = Math.Round(95m + 0.50m * (metres / 1000m) * 2m, 2, MidpointRounding.AwayFromZero);
        Assert.Equal(expected, run.DailyCost);
    }

    [Fact]
    public void Savings_only_count_pupils_the_plan_actually_carries()
    {
        var scenario = TestData.Scenario(
            [TestData.Pupil("P-001", 52.49, -1.89), TestData.Pupil("P-002", 52.47, -1.91)],
            [TestData.Taxi()]);
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, Options);

        // Only the first pupil is carried; the second is left unassigned.
        var solution = TestData.SolutionVisiting(problem, 0, 0, 1, 2, 0) with { UnassignedRequests = [1] };
        var plan = PlanBuilder.Build(scenario, problem, solution, Options);
        var baseline = SingleOccupancyBaseline.Build(scenario, matrix, Options);

        var summary = PlanSummary.From(plan, baseline, scenario.Pupils.Count, Options);

        Assert.Equal(2, summary.Pupils);
        Assert.Equal(1, summary.PupilsAssigned);
        Assert.Equal(1, summary.BaselineVehicles);
        Assert.Equal(baseline.Runs[0].DailyCost, summary.BaselineDailyCost);

        // One pupil alone in the same taxi on the same roads: nothing to save.
        Assert.Equal(0m, summary.DailySaving);
        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, Options));
    }
}
