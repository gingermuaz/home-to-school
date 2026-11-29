using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Storage;

namespace HomeToSchool.Tests;

/// <summary>
/// Covers the in-memory store and the JSON round trip that the PostgreSQL store
/// relies on. The PostgreSQL store itself is exercised against a real database in
/// the pipeline.
/// </summary>
public class PlanStoreTests
{
    private static readonly PlanningOptions Options = new();

    /// <summary>A small but complete run, built by hand so no optimiser is needed.</summary>
    private static (Scenario Scenario, PlanResult Result) SampleRun()
    {
        var scenario = TestData.Scenario(
            [TestData.Pupil("P-001", 52.49, -1.89), TestData.Pupil("P-002", 52.492, -1.885)],
            [TestData.Taxi()]);
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, Options);
        var solution = TestData.SolutionVisiting(problem, 0, 0, 1, 3, 2, 4, 0);

        var plan = PlanBuilder.Build(scenario, problem, solution, Options);
        var baseline = SingleOccupancyBaseline.Build(scenario, matrix, Options);
        var summary = PlanSummary.From(plan, baseline, scenario.Pupils.Count, Options);

        return (scenario, new PlanResult(plan, baseline, summary, matrix.Source, "hand-built", 12, ["A warning."], []));
    }

    private static Task<SavedRun> Save(IPlanStore store, string name)
    {
        var (scenario, result) = SampleRun();
        return store.SaveAsync(name, scenario, Options, result, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_saved_run_can_be_fetched_back()
    {
        var store = new InMemoryPlanStore();

        var saved = await Save(store, "Monday morning");
        var fetched = await store.GetAsync(saved.Id, TestContext.Current.CancellationToken);

        Assert.NotNull(fetched);
        Assert.Equal(saved.Id, fetched.Id);
        Assert.Equal("Monday morning", fetched.Name);
        Assert.Equal(2, fetched.Scenario.Pupils.Count);
        Assert.Equal(2, fetched.Result.Summary.PupilsAssigned);
        Assert.Equal(DateTimeKind.Utc, fetched.CreatedAtUtc.Kind);
    }

    [Fact]
    public async Task A_blank_name_becomes_untitled_and_a_long_one_is_cut()
    {
        var store = new InMemoryPlanStore();

        var blank = await Save(store, "   ");
        var padded = await Save(store, "  Tuesday  ");
        var tooLong = await Save(store, new string('x', RunNames.MaxLength + 50));

        Assert.Equal("Untitled run", blank.Name);
        Assert.Equal("Tuesday", padded.Name);
        Assert.Equal(RunNames.MaxLength, tooLong.Name.Length);
    }

    [Fact]
    public async Task Runs_are_listed_most_recent_first_and_the_limit_is_respected()
    {
        var store = new InMemoryPlanStore();
        await Save(store, "first");
        await Save(store, "second");
        await Save(store, "third");

        var all = await store.ListAsync(cancellationToken: TestContext.Current.CancellationToken);
        var latestTwo = await store.ListAsync(2, TestContext.Current.CancellationToken);

        Assert.Equal(new[] { "third", "second", "first" }, all.Select(run => run.Name));
        Assert.Equal(new[] { "third", "second" }, latestTwo.Select(run => run.Name));
    }

    [Fact]
    public async Task The_list_carries_the_headline_figures_of_each_run()
    {
        var store = new InMemoryPlanStore();
        var saved = await Save(store, "Figures");

        var listed = Assert.Single(await store.ListAsync(cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(saved.Id, listed.Id);
        Assert.Equal(saved.Result.Summary.Pupils, listed.Pupils);
        Assert.Equal(saved.Result.Summary.VehiclesUsed, listed.VehiclesUsed);
        Assert.Equal(saved.Result.Summary.DailyCost, listed.DailyCost);
        Assert.Equal(saved.Result.Summary.DailySaving, listed.DailySaving);
        Assert.Equal(saved.Result.TravelSource, listed.TravelSource);
    }

    [Fact]
    public async Task A_deleted_run_is_gone_and_an_unknown_one_is_reported_as_missing()
    {
        var store = new InMemoryPlanStore();
        var saved = await Save(store, "Short-lived");

        Assert.True(await store.DeleteAsync(saved.Id, TestContext.Current.CancellationToken));
        Assert.Null(await store.GetAsync(saved.Id, TestContext.Current.CancellationToken));
        Assert.Empty(await store.ListAsync(cancellationToken: TestContext.Current.CancellationToken));

        Assert.False(await store.DeleteAsync(saved.Id, TestContext.Current.CancellationToken));
        Assert.Null(await store.GetAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void A_run_survives_the_round_trip_through_json_unchanged()
    {
        var (scenario, result) = SampleRun();

        var scenarioJson = RunJson.Serialize(scenario);
        var optionsJson = RunJson.Serialize(Options);
        var resultJson = RunJson.Serialize(result);

        var restoredScenario = RunJson.Deserialize<Scenario>(scenarioJson);
        var restoredOptions = RunJson.Deserialize<PlanningOptions>(optionsJson);
        var restoredResult = RunJson.Deserialize<PlanResult>(resultJson);

        // Writing the restored objects out again must give exactly the same JSON.
        Assert.Equal(scenarioJson, RunJson.Serialize(restoredScenario));
        Assert.Equal(optionsJson, RunJson.Serialize(restoredOptions));
        Assert.Equal(resultJson, RunJson.Serialize(restoredResult));

        // And a few values checked directly, including a time, a coordinate and an enum.
        var stop = result.Plan.Routes[0].Stops[1];
        var restoredStop = restoredResult.Plan.Routes[0].Stops[1];
        Assert.Equal(stop.Arrival, restoredStop.Arrival);
        Assert.Equal(stop.Location, restoredStop.Location);
        Assert.Equal(StopKind.Pickup, restoredStop.Kind);
        Assert.Contains("\"Pickup\"", resultJson);
        Assert.Equal(Options.DayStart, restoredOptions.DayStart);
        Assert.Equal(result.Summary.DailyCost, restoredResult.Summary.DailyCost);
    }

    [Fact]
    public void Compliance_records_and_the_service_date_survive_the_round_trip()
    {
        var vehicle = TestData.Taxi() with
        {
            Compliance =
            [
                new ComplianceCheck(ComplianceKind.VehicleMot, new DateOnly(2027, 3, 31)),
                new ComplianceCheck(ComplianceKind.DriverDbs, new DateOnly(2026, 12, 1)),
            ],
        };
        var scenario = TestData.Scenario([TestData.Pupil("P-001", 52.49, -1.89)], [vehicle]);
        var options = new PlanningOptions { ServiceDate = new DateOnly(2026, 12, 15) };

        var scenarioJson = RunJson.Serialize(scenario);
        var restoredScenario = RunJson.Deserialize<Scenario>(scenarioJson);
        var restoredOptions = RunJson.Deserialize<PlanningOptions>(RunJson.Serialize(options));

        Assert.Equal(vehicle.Compliance, restoredScenario.Fleet[0].Compliance);
        Assert.Equal(new DateOnly(2026, 12, 15), restoredOptions.ServiceDate);
        Assert.Contains("\"VehicleMot\"", scenarioJson);
    }
}
