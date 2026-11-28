using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;

namespace HomeToSchool.Tests;

/// <summary>
/// These tests build plans by hand, without the optimiser, to prove the validator
/// catches broken rules on its own.
/// </summary>
public class PlanValidatorTests
{
    private static readonly PlanningOptions Options = new();

    private static IReadOnlyList<string> ValidateSharedRun(Pupil first, Pupil second, Vehicle vehicle, long delaySeconds = 0)
    {
        var scenario = TestData.Scenario([first, second], [vehicle]);
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, Options);

        // Depot, both homes, both drop-offs, depot.
        var solution = TestData.SolutionVisiting(problem, 0, 0, 1, 3, 2, 4, 0);
        if (delaySeconds != 0)
        {
            var route = solution.Routes[0];
            solution = solution with { Routes = [route with { ArrivalSeconds = route.ArrivalSeconds.Select(t => t + delaySeconds).ToArray() }] };
        }

        var plan = PlanBuilder.Build(scenario, problem, solution, Options);
        return PlanValidator.Validate(scenario, plan, matrix, Options);
    }

    [Fact]
    public void A_correct_shared_run_has_no_issues()
    {
        var issues = ValidateSharedRun(TestData.Pupil("P-001", 52.49, -1.89), TestData.Pupil("P-002", 52.492, -1.885), TestData.Taxi());

        Assert.Empty(issues);
    }

    [Fact]
    public void Sharing_with_a_pupil_who_must_travel_alone_is_flagged()
    {
        var issues = ValidateSharedRun(TestData.Pupil("P-001", 52.49, -1.89, alone: true), TestData.Pupil("P-002", 52.492, -1.885), TestData.Taxi());

        Assert.Contains(issues, issue => issue.Contains("must travel alone"));
    }

    [Fact]
    public void A_vehicle_without_an_assistant_is_flagged()
    {
        var issues = ValidateSharedRun(TestData.Pupil("P-001", 52.49, -1.89, assistant: true), TestData.Pupil("P-002", 52.492, -1.885), TestData.Taxi());

        Assert.Contains(issues, issue => issue.Contains("cannot carry P-001"));
    }

    [Fact]
    public void Too_many_wheelchair_users_is_flagged()
    {
        var issues = ValidateSharedRun(
            TestData.Pupil("P-001", 52.49, -1.89, wheelchair: true),
            TestData.Pupil("P-002", 52.492, -1.885, wheelchair: true),
            TestData.WheelchairVehicle());

        Assert.Contains(issues, issue => issue.Contains("wheelchair users"));
    }

    [Fact]
    public void Arriving_after_the_window_closes_is_flagged()
    {
        var issues = ValidateSharedRun(TestData.Pupil("P-001", 52.49, -1.89), TestData.Pupil("P-002", 52.492, -1.885), TestData.Taxi(), delaySeconds: 30 * 60);

        Assert.Contains(issues, issue => issue.Contains("outside the school's arrival window"));
    }

    [Fact]
    public void A_pupil_missing_from_the_plan_is_flagged()
    {
        var scenario = TestData.Scenario([TestData.Pupil("P-001", 52.49, -1.89)], [TestData.Taxi()]);
        var emptyPlan = new RoutePlan([], []);

        var issues = PlanValidator.Validate(scenario, emptyPlan, TestData.MatrixFor(scenario), Options);

        Assert.Contains(issues, issue => issue.Contains("P-001 is neither on a route nor listed as unassigned"));
    }
}
