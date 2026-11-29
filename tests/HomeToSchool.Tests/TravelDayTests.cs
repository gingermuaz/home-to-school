using System.Text.Json.Nodes;
using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Storage;
using HomeToSchool.Core.Synthetic;
using HomeToSchool.Core.Travel;
using HomeToSchool.Optimisation;

namespace HomeToSchool.Tests;

/// <summary>
/// Pupils have travel days (a standing booking) and absences (a day away). With a
/// service date, only pupils travelling that day are planned. Like every planning
/// rule this lives in two places: the problem builder leaves the others out, and
/// the validator independently flags any plan that carries one of them.
/// </summary>
public class TravelDayTests
{
    private static readonly DateOnly Monday = new(2026, 6, 1);
    private static readonly DateOnly Tuesday = Monday.AddDays(1);
    private static readonly DateOnly Saturday = Monday.AddDays(5);

    private static readonly Pupil EveryDay = TestData.Pupil("P-EVERY", 52.490, -1.890);

    private static Pupil OnlyOn(string id, double latitude, double longitude, params DayOfWeek[] days) =>
        TestData.Pupil(id, latitude, longitude) with { TravelDays = days };

    private static Pupil AwayOn(string id, double latitude, double longitude, params DateOnly[] dates) =>
        TestData.Pupil(id, latitude, longitude) with { Absences = dates };

    /// <summary>Tuesdays only, every day, and away on the Monday: one of each kind.</summary>
    private static Scenario MixedScenario() => TestData.Scenario(
        [
            OnlyOn("P-001", 52.490, -1.890, DayOfWeek.Tuesday),
            TestData.Pupil("P-002", 52.492, -1.885),
            AwayOn("P-003", 52.494, -1.892, Monday),
        ],
        [TestData.Taxi()]);

    // ---- The rule itself ----

    [Fact]
    public void A_pupil_with_no_pattern_travels_every_weekday_and_never_at_the_weekend()
    {
        Assert.Equal(DayOfWeek.Monday, Monday.DayOfWeek);

        for (var offset = 0; offset < 5; offset++)
        {
            Assert.True(EveryDay.TravelsOn(Monday.AddDays(offset)));
        }

        Assert.False(EveryDay.TravelsOn(Saturday));
        Assert.False(EveryDay.TravelsOn(Saturday.AddDays(1)));
    }

    [Fact]
    public void A_pupil_with_a_pattern_travels_only_on_those_days()
    {
        var pupil = OnlyOn("P-001", 52.49, -1.89, DayOfWeek.Monday, DayOfWeek.Wednesday);

        Assert.True(pupil.TravelsOn(Monday));
        Assert.False(pupil.TravelsOn(Tuesday));
        Assert.True(pupil.TravelsOn(Monday.AddDays(2)));
        Assert.True(pupil.TravelsOn(Monday.AddDays(7)));
    }

    [Fact]
    public void An_absence_takes_a_pupil_out_for_that_date_only()
    {
        var pupil = AwayOn("P-001", 52.49, -1.89, Tuesday);

        Assert.True(pupil.TravelsOn(Monday));
        Assert.False(pupil.TravelsOn(Tuesday));
        Assert.True(pupil.TravelsOn(Tuesday.AddDays(7)));
    }

    [Fact]
    public void The_reason_a_pupil_is_left_out_is_reported()
    {
        var leftOut = Attendance.NotTravelling(MixedScenario(), Monday);

        Assert.Equal(
            new[] { new NotTravellingPupil("P-001", NotTravellingReason.NotATravelDay), new NotTravellingPupil("P-003", NotTravellingReason.Absent) },
            leftOut);
        Assert.Empty(Attendance.NotTravelling(MixedScenario(), null));
    }

    // ---- First place: the problem builder ----

    [Fact]
    public void With_a_service_date_only_pupils_travelling_that_day_are_given_a_request()
    {
        var scenario = MixedScenario();
        var locations = new ScenarioLocations(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, TestData.MatrixFor(scenario), new PlanningOptions { ServiceDate = Monday });

        Assert.Single(problem.Requests);
        Assert.Equal(3, problem.NodeCount);
        Assert.Equal(new[] { 1 }, problem.RequestPupil);

        // The one request is for P-002, so its pickup is at P-002's home.
        Assert.Equal(locations.Home(1), problem.NodeLocation[problem.Requests[0].PickupNode]);
    }

    [Fact]
    public void Without_a_service_date_everyone_is_planned()
    {
        var scenario = MixedScenario();
        var problem = RoutingProblemBuilder.Build(scenario, TestData.MatrixFor(scenario), new PlanningOptions());

        Assert.Equal(3, problem.Requests.Length);
        Assert.Equal(new[] { 0, 1, 2 }, problem.RequestPupil);
    }

    [Fact]
    public void Routes_name_the_right_pupil_when_others_are_left_out()
    {
        var scenario = MixedScenario();
        var options = new PlanningOptions { ServiceDate = Monday };
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, options);

        var plan = PlanBuilder.Build(scenario, problem, TestData.SolutionVisiting(problem, 0, 0, 1, 2, 0), options);

        var ride = Assert.Single(Assert.Single(plan.Routes).Rides);
        Assert.Equal("P-002", ride.PupilId);
        Assert.Equal(scenario.Pupils[1].Home, plan.Routes[0].Stops[1].Location);
        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, options));
    }

    [Fact]
    public void A_request_that_could_not_be_served_is_reported_against_the_right_pupil()
    {
        var scenario = MixedScenario();
        var options = new PlanningOptions { ServiceDate = Monday };
        var problem = RoutingProblemBuilder.Build(scenario, TestData.MatrixFor(scenario), options);

        var plan = PlanBuilder.Build(scenario, problem, new RoutingSolution("hand-built", 0, [], [0]), options);

        Assert.Equal(new[] { "P-002" }, plan.UnassignedPupilIds);
    }

    // ---- Second place: the validator, on plans that break the rule by hand ----

    [Fact]
    public void The_validator_flags_a_plan_that_picks_up_a_pupil_on_a_day_they_do_not_travel()
    {
        var scenario = TestData.Scenario(
            [OnlyOn("P-001", 52.490, -1.890, DayOfWeek.Tuesday), TestData.Pupil("P-002", 52.492, -1.885)],
            [TestData.Taxi()]);
        var matrix = TestData.MatrixFor(scenario);

        // Built with no date, so both pupils are carried. Checked against the Monday, when P-001 does not travel.
        var plan = PlanCarryingBoth(scenario, matrix);
        var issues = PlanValidator.Validate(scenario, plan, matrix, new PlanningOptions { ServiceDate = Monday });

        Assert.Contains(issues, issue => issue.Contains("P-001 is not travelling"));
        Assert.DoesNotContain(issues, issue => issue.Contains("P-002"));
    }

    [Fact]
    public void The_validator_flags_a_plan_that_picks_up_a_pupil_who_is_away_that_day()
    {
        var scenario = TestData.Scenario(
            [AwayOn("P-001", 52.490, -1.890, Monday), TestData.Pupil("P-002", 52.492, -1.885)],
            [TestData.Taxi()]);
        var matrix = TestData.MatrixFor(scenario);

        var plan = PlanCarryingBoth(scenario, matrix);

        Assert.Contains(
            PlanValidator.Validate(scenario, plan, matrix, new PlanningOptions { ServiceDate = Monday }),
            issue => issue.Contains("P-001 is not travelling"));
    }

    [Fact]
    public void The_same_plan_is_clean_on_a_day_both_pupils_travel_and_when_no_date_is_set()
    {
        var scenario = TestData.Scenario(
            [OnlyOn("P-001", 52.490, -1.890, DayOfWeek.Tuesday), TestData.Pupil("P-002", 52.492, -1.885)],
            [TestData.Taxi()]);
        var matrix = TestData.MatrixFor(scenario);

        var plan = PlanCarryingBoth(scenario, matrix);

        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, new PlanningOptions { ServiceDate = Tuesday }));
        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, new PlanningOptions()));
    }

    [Fact]
    public void The_validator_flags_a_pupil_listed_as_unassigned_who_was_never_due_to_travel()
    {
        var scenario = TestData.Scenario(
            [OnlyOn("P-001", 52.490, -1.890, DayOfWeek.Tuesday), TestData.Pupil("P-002", 52.492, -1.885)],
            [TestData.Taxi()]);
        var plan = new RoutePlan([], ["P-001", "P-002"]);

        var issues = PlanValidator.Validate(scenario, plan, TestData.MatrixFor(scenario), new PlanningOptions { ServiceDate = Monday });

        // P-002 is due to travel and honestly listed as unassigned. P-001 should not be in the plan at all.
        Assert.Contains("P-001 is listed as unassigned but is not travelling", Assert.Single(issues));
    }

    private static RoutePlan PlanCarryingBoth(Scenario scenario, TravelMatrix matrix)
    {
        var options = new PlanningOptions();
        var problem = RoutingProblemBuilder.Build(scenario, matrix, options);
        return PlanBuilder.Build(scenario, problem, TestData.SolutionVisiting(problem, 0, 0, 1, 3, 2, 4, 0), options);
    }

    // ---- The figures ----

    [Fact]
    public void The_baseline_and_the_summary_count_only_pupils_travelling_that_day()
    {
        var scenario = MixedScenario();
        var options = new PlanningOptions { ServiceDate = Monday };
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, options);
        var plan = PlanBuilder.Build(scenario, problem, TestData.SolutionVisiting(problem, 0, 0, 1, 2, 0), options);

        var baseline = SingleOccupancyBaseline.Build(scenario, matrix, options);
        var summary = PlanSummary.From(plan, baseline, problem.Requests.Length, options);

        Assert.Equal("P-002", Assert.Single(baseline.Runs).PupilId);
        Assert.Equal(3, SingleOccupancyBaseline.Build(scenario, matrix, new PlanningOptions()).Runs.Count);
        Assert.Equal(1, summary.Pupils);
        Assert.Equal(1, summary.PupilsAssigned);
        Assert.Equal(1, summary.BaselineVehicles);
    }

    // ---- The real optimiser ----

    [Fact]
    public void The_optimiser_plans_exactly_the_pupils_travelling_on_the_service_date()
    {
        var scenario = SyntheticScenarioGenerator.Generate(pupilCount: 24, seed: 11, weekOf: Monday);
        var options = new PlanningOptions { SolverTimeLimitSeconds = 2, ServiceDate = Monday };
        var leftOut = Attendance.NotTravelling(scenario, Monday).Select(pupil => pupil.PupilId).ToHashSet();
        Assert.NotEmpty(leftOut);

        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, options);
        var solution = new OrToolsRoutingSolver().Solve(problem, TestContext.Current.CancellationToken);
        var plan = PlanBuilder.Build(scenario, problem, solution, options);

        var carried = plan.Routes.SelectMany(route => route.Rides).Select(ride => ride.PupilId).ToHashSet();

        Assert.Empty(plan.UnassignedPupilIds);
        Assert.Equal(scenario.Pupils.Count - leftOut.Count, carried.Count);
        Assert.False(carried.Overlaps(leftOut));
        Assert.Empty(PlanValidator.Validate(scenario, plan, matrix, options));
    }

    [Fact]
    public async Task The_planner_reports_who_was_left_out_and_counts_only_those_due_to_travel()
    {
        var planner = new RoutePlanner(new StraightLineRoadNetwork(), new OrToolsRoutingSolver());
        var options = new PlanningOptions { SolverTimeLimitSeconds = 1, ServiceDate = Monday };

        var result = await planner.PlanAsync(MixedScenario(), options, TestContext.Current.CancellationToken);

        Assert.Equal(new[] { "P-001", "P-003" }, result.NotTravelling.Select(pupil => pupil.PupilId));
        Assert.Equal(1, result.Summary.Pupils);
        Assert.Equal(1, result.Summary.PupilsAssigned);
        Assert.Empty(result.Plan.UnassignedPupilIds);
        Assert.Empty(result.ValidationIssues);
    }

    [Fact]
    public async Task A_date_when_nobody_travels_gives_an_empty_plan_without_running_the_optimiser()
    {
        var planner = new RoutePlanner(new StraightLineRoadNetwork(), new SolverThatMustNotRun());
        var scenario = MixedScenario();

        var result = await planner.PlanAsync(scenario, new PlanningOptions { ServiceDate = Saturday }, TestContext.Current.CancellationToken);

        Assert.Empty(result.Plan.Routes);
        Assert.Empty(result.Plan.UnassignedPupilIds);
        Assert.Empty(result.ValidationIssues);
        Assert.Equal(0, result.Summary.Pupils);
        Assert.Equal(scenario.Pupils.Count, result.NotTravelling.Count);
        Assert.True(result.NotTravelling.All(pupil => pupil.Reason == NotTravellingReason.NotATravelDay));
        Assert.Contains(result.Warnings, warning => warning.Contains("Nobody is travelling on Saturday 6 June 2026"));
    }

    private sealed class SolverThatMustNotRun : IRoutingSolver
    {
        public RoutingSolution Solve(RoutingProblem problem, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The optimiser should not be asked to plan a day with nobody travelling.");
    }

    // ---- Made-up data ----

    [Fact]
    public void Most_made_up_pupils_travel_every_school_day_and_some_have_a_part_week_pattern()
    {
        var scenario = SyntheticScenarioGenerator.Generate(pupilCount: 120, seed: 42);

        var everyDay = scenario.Pupils.Count(pupil => pupil.TravelDays.Count == 0);
        var partWeek = scenario.Pupils.Where(pupil => pupil.TravelDays.Count > 0).ToList();

        Assert.True(everyDay > scenario.Pupils.Count / 2);
        Assert.NotEmpty(partWeek);
        Assert.True(partWeek.All(pupil => pupil.TravelDays.All(day => day is not (DayOfWeek.Saturday or DayOfWeek.Sunday))));
        Assert.True(scenario.Pupils.All(pupil => pupil.Absences.Count == 0));
        Assert.Empty(ScenarioValidator.Validate(scenario));
    }

    [Fact]
    public void Made_up_absences_fall_on_the_pupils_own_travel_days_within_the_fortnight()
    {
        var wednesday = Monday.AddDays(2);
        var scenario = SyntheticScenarioGenerator.Generate(pupilCount: 120, seed: 3, weekOf: wednesday);
        var lastDay = Monday.AddDays(11);

        var absences = scenario.Pupils.SelectMany(pupil => pupil.Absences.Select(date => (pupil, date))).ToList();

        Assert.NotEmpty(absences);
        Assert.True(absences.All(x => x.date >= Monday && x.date <= lastDay));
        Assert.True(absences.All(x => x.pupil.HasTravelDay(x.date.DayOfWeek)));
        Assert.Empty(ScenarioValidator.Validate(scenario));
    }

    [Fact]
    public void Asking_for_a_week_leaves_the_homes_schools_and_vehicles_of_a_made_up_scenario_as_they_were()
    {
        var plain = SyntheticScenarioGenerator.Generate(pupilCount: 40, seed: 9);
        var withAbsences = SyntheticScenarioGenerator.Generate(pupilCount: 40, seed: 9, weekOf: Monday);

        Assert.Equal(plain.Pupils.Select(Routing), withAbsences.Pupils.Select(Routing));
        Assert.Equal(plain.Pupils.Select(Pattern), withAbsences.Pupils.Select(Pattern));
        Assert.Equal(plain.Fleet.Select(vehicle => vehicle.Id), withAbsences.Fleet.Select(vehicle => vehicle.Id));
        Assert.Equal(plain.Schools, withAbsences.Schools);
        Assert.NotEmpty(withAbsences.Pupils.SelectMany(pupil => pupil.Absences));

        static string Routing(Pupil pupil) =>
            $"{pupil.Id} {pupil.Home} {pupil.SchoolId} {pupil.UsesWheelchair} {pupil.NeedsPassengerAssistant} {pupil.MustTravelAlone} {pupil.MaxRideMinutes}";

        static string Pattern(Pupil pupil) => string.Join(",", pupil.TravelDays);
    }

    // ---- Checking and storing ----

    [Fact]
    public void A_repeated_or_impossible_travel_day_is_rejected()
    {
        var repeated = OnlyOn("P-001", 52.49, -1.89, DayOfWeek.Monday, DayOfWeek.Monday);
        var impossible = OnlyOn("P-002", 52.49, -1.89, (DayOfWeek)9);
        var scenario = TestData.Scenario([repeated, impossible], [TestData.Taxi()]);

        var errors = ScenarioValidator.Validate(scenario);

        Assert.Contains(errors, error => error.Contains("P-001 lists the same travel day more than once"));
        Assert.Contains(errors, error => error.Contains("P-002 has a travel day that is not a day of the week"));
    }

    [Fact]
    public void Travel_days_absences_and_who_was_left_out_survive_being_stored()
    {
        var pupil = TestData.Pupil("P-001", 52.49, -1.89) with
        {
            TravelDays = [DayOfWeek.Monday, DayOfWeek.Thursday],
            Absences = [new DateOnly(2026, 6, 4)],
        };
        var scenarioJson = RunJson.Serialize(TestData.Scenario([pupil], [TestData.Taxi()]));
        var restored = RunJson.Deserialize<Scenario>(scenarioJson).Pupils[0];

        Assert.Equal(pupil.TravelDays, restored.TravelDays);
        Assert.Equal(pupil.Absences, restored.Absences);
        Assert.Contains("\"Thursday\"", scenarioJson);

        var result = EmptyResult() with { NotTravelling = [new NotTravellingPupil("P-001", NotTravellingReason.Absent)] };
        Assert.Equal(result.NotTravelling, RunJson.Deserialize<PlanResult>(RunJson.Serialize(result)).NotTravelling);
    }

    [Fact]
    public void A_run_stored_before_travel_days_existed_still_reads_back()
    {
        // What an older run looks like: no travel days or absences on a pupil, and no list of who was left out.
        var scenario = JsonNode.Parse(RunJson.Serialize(TestData.Scenario([EveryDay], [TestData.Taxi()])))!;
        var pupil = scenario["pupils"]![0]!.AsObject();
        Assert.True(pupil.Remove("travelDays"));
        Assert.True(pupil.Remove("absences"));

        var result = JsonNode.Parse(RunJson.Serialize(EmptyResult()))!.AsObject();
        Assert.True(result.Remove("notTravelling"));

        var restoredPupil = RunJson.Deserialize<Scenario>(scenario.ToJsonString()).Pupils[0];
        var restoredResult = RunJson.Deserialize<PlanResult>(result.ToJsonString());

        Assert.Empty(restoredPupil.TravelDays);
        Assert.Empty(restoredPupil.Absences);
        Assert.True(restoredPupil.TravelsOn(Monday));
        Assert.Empty(restoredResult.NotTravelling);
    }

    private static PlanResult EmptyResult()
    {
        var plan = new RoutePlan([], []);
        var baseline = new BaselinePlan([]);
        return new PlanResult(plan, baseline, PlanSummary.From(plan, baseline, 0, new PlanningOptions()), "test", "ok", 0, [], []);
    }
}
