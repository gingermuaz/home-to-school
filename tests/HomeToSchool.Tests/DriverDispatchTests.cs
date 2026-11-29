using System.Text.Json.Nodes;
using HomeToSchool.Core.Compliance;
using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Storage;
using HomeToSchool.Core.Synthetic;
using HomeToSchool.Core.Travel;
using HomeToSchool.Optimisation;

namespace HomeToSchool.Tests;

/// <summary>
/// A driver is linked to a vehicle and its routes by a call sign. A vehicle can only be
/// used if a driver is on its call sign and, on the service date, that driver's badges are
/// in date. Like every planning rule this lives in two places: the builder keeps
/// undispatchable vehicles out, and the validator flags any plan that breaks it by hand.
/// </summary>
public class DriverDispatchTests
{
    private static readonly DateOnly Monday = new(2026, 6, 1);

    private static Driver Driver(string id, string callSign, params ComplianceCheck[] checks) =>
        new(id, $"Driver {id}", callSign) { Compliance = checks };

    private static ComplianceCheck Badge(DateOnly expiresOn) => new(ComplianceKind.DriverBadge, expiresOn);

    /// <summary>Two taxis on call signs 501 and 502, one pupil, and the drivers passed in.</summary>
    private static Scenario Scenario(params Driver[] drivers) => TestData.Scenario(
        [TestData.Pupil("P-001", 52.49, -1.89)],
        [TestData.Taxi("TAXI-01") with { CallSign = "501" }, TestData.Taxi("TAXI-02") with { CallSign = "502" }]) with
    {
        Drivers = drivers,
    };

    // ---- The rule itself ----

    [Fact]
    public void With_no_drivers_every_vehicle_is_dispatchable()
    {
        var scenario = TestData.Scenario([TestData.Pupil("P-001", 52.49, -1.89)], [TestData.Taxi()]);

        Assert.False(Dispatch.UsesDrivers(scenario));
        Assert.True(Dispatch.IsDispatchable(scenario, scenario.Fleet[0], Monday));
    }

    [Fact]
    public void A_vehicle_is_dispatchable_only_with_a_compliant_driver_on_its_call_sign()
    {
        var scenario = Scenario(Driver("DRV-1", "501", Badge(Monday.AddMonths(2))), Driver("DRV-2", "502", Badge(Monday.AddDays(-1))));
        var withDriver = scenario.Fleet[0];
        var lapsedDriver = scenario.Fleet[1];
        var noDriver = TestData.Taxi("TAXI-03") with { CallSign = "999" };

        Assert.Equal("DRV-1", Dispatch.DriverFor(scenario, withDriver)!.Id);
        Assert.True(Dispatch.IsDispatchable(scenario, withDriver, Monday));

        // The driver on 502 is lapsed on the Monday, but fine when no date is given.
        Assert.False(Dispatch.IsDispatchable(scenario, lapsedDriver, Monday));
        Assert.True(Dispatch.IsDispatchable(scenario, lapsedDriver, null));

        Assert.Null(Dispatch.DriverFor(scenario, noDriver));
        Assert.False(Dispatch.IsDispatchable(scenario, noDriver, null));
    }

    // ---- First place: the builder ----

    [Fact]
    public void The_builder_offers_only_vehicles_with_a_driver_on_their_call_sign()
    {
        // A driver on 501 but none on 502.
        var scenario = Scenario(Driver("DRV-1", "501", Badge(Monday.AddMonths(3))));
        var problem = RoutingProblemBuilder.Build(scenario, TestData.MatrixFor(scenario), new PlanningOptions { ServiceDate = Monday });

        Assert.Equal(new[] { 0 }, problem.Requests[0].AllowedVehicles);
    }

    [Fact]
    public void The_builder_warns_how_many_vehicles_had_no_driver()
    {
        var scenario = Scenario(Driver("DRV-1", "501", Badge(Monday.AddMonths(3))));
        var warnings = new List<string>();

        RoutingProblemBuilder.Build(scenario, TestData.MatrixFor(scenario), new PlanningOptions { ServiceDate = Monday }, warnings);

        Assert.Contains(warnings, warning => warning.Contains("1 vehicle(s) had no available driver"));
    }

    [Fact]
    public void A_planned_route_carries_its_call_sign_and_driver()
    {
        var scenario = Scenario(Driver("DRV-1", "501", Badge(Monday.AddMonths(3))));
        var options = new PlanningOptions { ServiceDate = Monday };
        var problem = RoutingProblemBuilder.Build(scenario, TestData.MatrixFor(scenario), options);

        var route = Assert.Single(PlanBuilder.Build(scenario, problem, TestData.SolutionVisiting(problem, 0, 0, 1, 2, 0), options).Routes);

        Assert.Equal("501", route.CallSign);
        Assert.Equal("DRV-1", route.DriverId);
        Assert.Equal("Driver DRV-1", route.DriverName);
    }

    // ---- Second place: the validator, on plans broken by hand ----

    [Fact]
    public void The_validator_flags_a_route_whose_driver_is_lapsed_on_the_day()
    {
        var scenario = Scenario(Driver("DRV-1", "501", Badge(Monday.AddDays(-1))));
        var matrix = TestData.MatrixFor(scenario);
        var plan = PlanCarrying(scenario, matrix);

        Assert.Contains(
            PlanValidator.Validate(scenario, plan, matrix, new PlanningOptions { ServiceDate = Monday }),
            issue => issue.Contains("driver DRV-1 is out of compliance"));
        // The same plan is clean on a day the badge is still in date.
        Assert.DoesNotContain(
            PlanValidator.Validate(scenario, plan, matrix, new PlanningOptions { ServiceDate = Monday.AddDays(-2) }),
            issue => issue.Contains("out of compliance"));
    }

    [Fact]
    public void The_validator_flags_a_route_with_no_driver_on_its_call_sign()
    {
        // The vehicle used (call sign 501) has no driver; the one driver is on 502.
        var scenario = Scenario(Driver("DRV-2", "502", Badge(Monday.AddMonths(3))));
        var matrix = TestData.MatrixFor(scenario);

        Assert.Contains(
            PlanValidator.Validate(scenario, PlanCarrying(scenario, matrix), matrix, new PlanningOptions()),
            issue => issue.Contains("no driver is assigned to call sign '501'"));
    }

    [Fact]
    public void The_validator_flags_a_route_that_names_the_wrong_driver()
    {
        var scenario = Scenario(Driver("DRV-1", "501", Badge(Monday.AddMonths(3))));
        var matrix = TestData.MatrixFor(scenario);
        var plan = PlanCarrying(scenario, matrix);

        // Tamper with the route so it claims a different driver than the call sign's.
        var tampered = new RoutePlan([plan.Routes[0] with { DriverId = "DRV-9" }], plan.UnassignedPupilIds);

        Assert.Contains(
            PlanValidator.Validate(scenario, tampered, matrix, new PlanningOptions()),
            issue => issue.Contains("names driver 'DRV-9'"));
    }

    [Fact]
    public void A_well_formed_plan_with_a_compliant_driver_is_clean()
    {
        var scenario = Scenario(Driver("DRV-1", "501", Badge(Monday.AddMonths(3))));
        var matrix = TestData.MatrixFor(scenario);

        Assert.Empty(PlanValidator.Validate(scenario, PlanCarrying(scenario, matrix), matrix, new PlanningOptions { ServiceDate = Monday }));
    }

    private static RoutePlan PlanCarrying(Scenario scenario, TravelMatrix matrix)
    {
        // Built with no date so the pupil is carried on the first vehicle (call sign 501).
        var options = new PlanningOptions();
        var problem = RoutingProblemBuilder.Build(scenario, matrix, options);
        return PlanBuilder.Build(scenario, problem, TestData.SolutionVisiting(problem, 0, 0, 1, 2, 0), options);
    }

    // ---- Scenario integrity ----

    [Fact]
    public void Clashing_call_signs_and_empty_ones_are_rejected()
    {
        var scenario = TestData.Scenario(
            [TestData.Pupil("P-001", 52.49, -1.89)],
            [TestData.Taxi("TAXI-01") with { CallSign = "501" }, TestData.Taxi("TAXI-02") with { CallSign = "501" }]) with
        {
            Drivers = [Driver("DRV-1", "501"), Driver("DRV-1", "502"), Driver("DRV-3", "")],
        };

        var errors = ScenarioValidator.Validate(scenario);

        Assert.Contains(errors, e => e.Contains("Two vehicles share a call sign: 501"));
        Assert.Contains(errors, e => e.Contains("Duplicate driver ids: DRV-1"));
        Assert.Contains(errors, e => e.Contains("Driver DRV-3 has no call sign"));
    }

    // ---- The real optimiser ----

    [Fact]
    public void The_optimiser_plans_without_a_vehicle_whose_driver_is_lapsed()
    {
        var scenario = SyntheticScenarioGenerator.Generate(pupilCount: 24, seed: 11, weekOf: Monday);
        var options = new PlanningOptions { SolverTimeLimitSeconds = 2, ServiceDate = Monday };

        var lapsedDrivers = scenario.Fleet
            .Where(v => Dispatch.DriverFor(scenario, v) is { } d && !ComplianceEvaluator.IsUsableOn(d, Monday))
            .Select(v => v.Id)
            .ToHashSet();
        Assert.NotEmpty(lapsedDrivers);

        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, options);
        var plan = PlanBuilder.Build(scenario, problem, new OrToolsRoutingSolver().Solve(problem, TestContext.Current.CancellationToken), options);

        Assert.Empty(plan.UnassignedPupilIds);
        Assert.DoesNotContain(plan.Routes, route => lapsedDrivers.Contains(route.VehicleId));
        Assert.All(plan.Routes, route => Assert.False(string.IsNullOrEmpty(route.DriverName)));
        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, options));
    }

    // ---- Made-up data ----

    [Fact]
    public void A_made_up_scenario_has_a_driver_on_every_vehicle_with_unique_call_signs()
    {
        var scenario = SyntheticScenarioGenerator.Generate(pupilCount: 40, seed: 7);

        Assert.Equal(scenario.Fleet.Count, scenario.Drivers.Count);
        Assert.True(scenario.Fleet.All(v => !string.IsNullOrEmpty(v.CallSign)));
        Assert.True(scenario.Fleet.All(v => Dispatch.DriverFor(scenario, v) is not null));
        Assert.Equal(scenario.Drivers.Count, scenario.Drivers.Select(d => d.CallSign).Distinct().Count());
        Assert.True(scenario.Drivers.All(d => d.Compliance.Count == 0));
        Assert.Empty(ScenarioValidator.Validate(scenario));
    }

    [Fact]
    public void A_made_up_scenario_for_a_week_gives_drivers_badges_a_few_of_them_lapsed()
    {
        var scenario = SyntheticScenarioGenerator.Generate(pupilCount: 80, seed: 7, weekOf: Monday);

        Assert.True(scenario.Drivers.All(d => d.Compliance.Count > 0));
        Assert.Contains(scenario.Drivers, d => !ComplianceEvaluator.IsUsableOn(d, Monday));
        Assert.True(scenario.Drivers.Count(d => !ComplianceEvaluator.IsUsableOn(d, Monday)) < scenario.Drivers.Count / 2);
        Assert.Empty(ScenarioValidator.Validate(scenario));
    }

    // ---- Storage ----

    [Fact]
    public void Drivers_call_signs_and_the_route_driver_survive_being_stored()
    {
        var scenario = Scenario(Driver("DRV-1", "501", Badge(Monday.AddMonths(3))));
        var restored = RunJson.Deserialize<Scenario>(RunJson.Serialize(scenario));

        Assert.Equal("501", restored.Fleet[0].CallSign);
        var driver = Assert.Single(restored.Drivers);
        Assert.Equal("Driver DRV-1", driver.Name);
        Assert.Equal(ComplianceKind.DriverBadge, Assert.Single(driver.Compliance).Kind);

        var route = new PlannedRoute(1, "TAXI-01", "Saloon taxi", false, [], [], 0, 0, 0m) { CallSign = "501", DriverId = "DRV-1", DriverName = "Driver DRV-1" };
        var restoredRoute = RunJson.Deserialize<PlannedRoute>(RunJson.Serialize(route));
        Assert.Equal("501", restoredRoute.CallSign);
        Assert.Equal("Driver DRV-1", restoredRoute.DriverName);
    }

    [Fact]
    public void A_scenario_stored_before_drivers_existed_still_reads_back()
    {
        var scenario = JsonNode.Parse(RunJson.Serialize(Scenario(Driver("DRV-1", "501"))))!.AsObject();
        Assert.True(scenario.Remove("drivers"));
        scenario["fleet"]!.AsArray()[0]!.AsObject().Remove("callSign");

        var restored = RunJson.Deserialize<Scenario>(scenario.ToJsonString());

        Assert.Empty(restored.Drivers);
        Assert.Equal("", restored.Fleet[0].CallSign);
        Assert.False(Dispatch.UsesDrivers(restored));
    }

    [Fact]
    public void The_run_sheet_and_the_progress_board_name_the_driver_and_call_sign()
    {
        var scenario = Scenario(Driver("DRV-1", "501", Badge(Monday.AddMonths(3))));
        var options = new PlanningOptions { ServiceDate = Monday };
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, options);
        var plan = PlanBuilder.Build(scenario, problem, TestData.SolutionVisiting(problem, 0, 0, 1, 2, 0), options);
        var baseline = SingleOccupancyBaseline.Build(scenario, matrix, options);
        var result = new PlanResult(plan, baseline, PlanSummary.From(plan, baseline, 1, options), matrix.Source, "ok", 0, [], []);
        var run = new SavedRun(Guid.NewGuid(), DateTime.UtcNow, "Monday", scenario, options, result);

        var sheet = DriverSheet.For(run, 1, [])!;
        Assert.Equal("501", sheet.CallSign);
        Assert.Equal("Driver DRV-1", sheet.DriverName);

        var route = Assert.Single(RunProgress.For(run, []).Routes);
        Assert.Equal("501", route.CallSign);
        Assert.Equal("Driver DRV-1", route.DriverName);
    }
}
