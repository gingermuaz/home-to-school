using HomeToSchool.Core.Compliance;
using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Synthetic;
using HomeToSchool.Optimisation;

namespace HomeToSchool.Tests;

/// <summary>
/// The compliance planning rule lives in two places: the problem builder keeps an
/// out-of-compliance vehicle out of planning, and the validator independently flags
/// any plan that uses one. These tests exercise both.
/// </summary>
public class CompliancePlanningTests
{
    private static readonly DateOnly ServiceDate = new(2026, 6, 1);

    private static Vehicle Taxi(string id, int motDaysFromServiceDate) =>
        TestData.Taxi(id) with { Compliance = [new ComplianceCheck(ComplianceKind.VehicleMot, ServiceDate.AddDays(motDaysFromServiceDate))] };

    [Fact]
    public void The_validator_flags_a_plan_that_uses_a_vehicle_out_of_compliance_on_the_service_date()
    {
        var scenario = TestData.Scenario([TestData.Pupil("P-001", 52.49, -1.89)], [Taxi("TAXI-01", motDaysFromServiceDate: -1)]);
        var options = new PlanningOptions { ServiceDate = ServiceDate };
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, options);

        // A hand-built plan that uses the expired vehicle anyway, to prove the check is independent of the solver.
        var solution = TestData.SolutionVisiting(problem, 0, 0, 1, 2, 0);
        var plan = PlanBuilder.Build(scenario, problem, solution, options);

        Assert.Contains(PlanValidator.Validate(scenario, plan, matrix, options), issue => issue.Contains("out of compliance"));
    }

    [Fact]
    public void The_same_plan_is_clean_when_no_service_date_is_set()
    {
        var scenario = TestData.Scenario([TestData.Pupil("P-001", 52.49, -1.89)], [Taxi("TAXI-01", motDaysFromServiceDate: -1)]);
        var options = new PlanningOptions();
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, options);
        var solution = TestData.SolutionVisiting(problem, 0, 0, 1, 2, 0);
        var plan = PlanBuilder.Build(scenario, problem, solution, options);

        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, options));
    }

    [Fact]
    public void The_optimiser_leaves_out_a_vehicle_that_is_out_of_compliance_on_the_service_date()
    {
        // Fleet order puts the expired taxi first, so a correct plan must skip it for the valid one.
        var scenario = TestData.Scenario(
            [TestData.Pupil("P-001", 52.49, -1.89)],
            [Taxi("TAXI-BAD", motDaysFromServiceDate: -1), Taxi("TAXI-OK", motDaysFromServiceDate: 100)]);
        var options = new PlanningOptions { SolverTimeLimitSeconds = 2, ServiceDate = ServiceDate };
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, options);

        var solution = new OrToolsRoutingSolver().Solve(problem, TestContext.Current.CancellationToken);
        var plan = PlanBuilder.Build(scenario, problem, solution, options);

        Assert.Empty(plan.UnassignedPupilIds);
        Assert.DoesNotContain(plan.Routes, route => route.VehicleId == "TAXI-BAD");
        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, options));
    }

    [Fact]
    public void A_made_up_scenario_for_a_week_has_some_lapsed_vehicles_and_the_optimiser_plans_without_them()
    {
        // 1 June 2026 is a Monday, so pupils travel and the fleet's records are as of that day.
        var scenario = SyntheticScenarioGenerator.Generate(pupilCount: 24, seed: 11, weekOf: ServiceDate);
        var options = new PlanningOptions { SolverTimeLimitSeconds = 2, ServiceDate = ServiceDate };
        var lapsed = scenario.Fleet.Where(vehicle => !ComplianceEvaluator.IsUsableOn(vehicle, ServiceDate)).Select(vehicle => vehicle.Id).ToHashSet();

        Assert.NotEmpty(lapsed);
        Assert.True(lapsed.Count < scenario.Fleet.Count / 2);

        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, options);
        var solution = new OrToolsRoutingSolver().Solve(problem, TestContext.Current.CancellationToken);
        var plan = PlanBuilder.Build(scenario, problem, solution, options);

        Assert.Empty(plan.UnassignedPupilIds);
        Assert.DoesNotContain(plan.Routes, route => lapsed.Contains(route.VehicleId));
        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, options));
    }

    [Fact]
    public void A_made_up_scenario_with_no_week_has_no_compliance_records_so_nothing_is_ever_left_out()
    {
        var scenario = SyntheticScenarioGenerator.Generate(pupilCount: 24, seed: 11);

        Assert.True(scenario.Fleet.All(vehicle => vehicle.Compliance.Count == 0));
        Assert.True(scenario.Fleet.All(vehicle => ComplianceEvaluator.IsUsableOn(vehicle, ServiceDate)));
    }
}
