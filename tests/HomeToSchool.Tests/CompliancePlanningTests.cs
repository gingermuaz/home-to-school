using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;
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
}
