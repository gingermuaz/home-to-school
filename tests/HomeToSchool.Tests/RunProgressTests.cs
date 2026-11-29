using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Storage;

namespace HomeToSchool.Tests;

/// <summary>
/// Progress is what drivers have marked as done, set against the plan. These tests
/// cover the report the office reads and the in-memory store that keeps the marks.
/// </summary>
public class RunProgressTests
{
    private static readonly PlanningOptions Options = new() { ServiceDate = new DateOnly(2026, 6, 1) };
    private static readonly DateTime Earlier = new(2026, 6, 1, 7, 0, 0, DateTimeKind.Utc);

    /// <summary>A run with one route of five stops: depot, two pick-ups, the school, depot.</summary>
    private static SavedRun Run()
    {
        var scenario = TestData.Scenario(
            [TestData.Pupil("P-001", 52.49, -1.89), TestData.Pupil("P-002", 52.492, -1.885)],
            [TestData.Taxi(), TestData.Taxi("TAXI-02")]);
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, Options);
        var plan = PlanBuilder.Build(scenario, problem, TestData.SolutionVisiting(problem, 0, 0, 1, 3, 2, 4, 0), Options);
        var baseline = SingleOccupancyBaseline.Build(scenario, matrix, Options);
        var summary = PlanSummary.From(plan, baseline, 2, Options);
        var result = new PlanResult(plan, baseline, summary, matrix.Source, "hand-built", 0, [], []);

        return new SavedRun(Guid.NewGuid(), Earlier, "Monday", scenario, Options, result);
    }

    private static StopTick Tick(int stop, int minutesLater = 0, int route = 1) => new(route, stop, Earlier.AddMinutes(minutesLater));

    [Fact]
    public void A_route_nobody_has_touched_has_not_started_and_its_next_stop_is_leaving_the_depot()
    {
        var run = Run();
        var planned = run.Result.Plan.Routes[0];

        var progress = RunProgress.For(run, []);
        var route = Assert.Single(progress.Routes);

        Assert.Equal(RouteStatus.NotStarted, route.Status);
        Assert.Equal(5, route.Stops);
        Assert.Equal(0, route.StopsDone);
        Assert.Equal(new NextStop(0, planned.Stops[0].Departure, "Leave the depot"), route.Next);
        Assert.Null(route.LastDoneAtUtc);
        Assert.Equal(1, progress.RoutesNotStarted);
        Assert.Equal(run.Options.ServiceDate, progress.ServiceDate);
    }

    [Fact]
    public void A_route_part_way_through_is_on_the_road_and_names_the_earliest_stop_still_to_do()
    {
        var run = Run();
        var planned = run.Result.Plan.Routes[0];

        var route = RunProgress.For(run, [Tick(0), Tick(1, minutesLater: 12)]).Routes[0];

        Assert.Equal(RouteStatus.OnTheRoad, route.Status);
        Assert.Equal(2, route.StopsDone);
        Assert.Equal(new[] { 0, 1 }, route.DoneStops);
        Assert.Equal(new NextStop(2, planned.Stops[2].Arrival, "Pick up P-002"), route.Next);
        Assert.Equal(Earlier.AddMinutes(12), route.LastDoneAtUtc);
    }

    [Fact]
    public void Stops_marked_out_of_order_leave_the_skipped_one_as_next()
    {
        var route = RunProgress.For(Run(), [Tick(0), Tick(2)]).Routes[0];

        Assert.Equal(1, route.Next!.StopIndex);
        Assert.Equal("Pick up P-001", route.Next.Label);
    }

    [Fact]
    public void A_route_with_every_stop_done_is_finished_and_has_no_next_stop()
    {
        var progress = RunProgress.For(Run(), [Tick(0), Tick(1), Tick(2), Tick(3), Tick(4)]);

        Assert.Equal(RouteStatus.Finished, progress.Routes[0].Status);
        Assert.Null(progress.Routes[0].Next);
        Assert.Equal(1, progress.RoutesFinished);
        Assert.Equal(0, progress.RoutesOnTheRoad);
    }

    [Fact]
    public void A_mark_for_a_stop_or_route_the_run_does_not_have_is_ignored()
    {
        var run = Run();

        var route = RunProgress.For(run, [Tick(9), Tick(-1), Tick(0, route: 7)]).Routes[0];

        Assert.Equal(RouteStatus.NotStarted, route.Status);
        Assert.True(RunProgress.HasStop(run, 1, 0));
        Assert.True(RunProgress.HasStop(run, 1, 4));
        Assert.False(RunProgress.HasStop(run, 1, 5));
        Assert.False(RunProgress.HasStop(run, 1, -1));
        Assert.False(RunProgress.HasStop(run, 2, 0));
    }

    [Fact]
    public async Task The_in_memory_store_keeps_marks_and_marking_twice_changes_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        var store = new InMemoryPlanStore();
        var run = Run();
        var saved = await store.SaveAsync(run.Name, run.Scenario, run.Options, run.Result, token);

        await store.SetTickAsync(saved.Id, 1, 1, done: true, token);
        await store.SetTickAsync(saved.Id, 1, 0, done: true, token);
        var first = await store.GetTicksAsync(saved.Id, token);
        await store.SetTickAsync(saved.Id, 1, 0, done: true, token);
        var second = await store.GetTicksAsync(saved.Id, token);

        Assert.Equal(new[] { 0, 1 }, first.Select(tick => tick.StopIndex));
        Assert.Equal(first, second);
        Assert.True(first.All(tick => tick.DoneAtUtc.Kind == DateTimeKind.Utc));
    }

    [Fact]
    public async Task A_mark_can_be_taken_back_and_marks_belong_to_their_own_run()
    {
        var token = TestContext.Current.CancellationToken;
        var store = new InMemoryPlanStore();
        var run = Run();
        var one = await store.SaveAsync("One", run.Scenario, run.Options, run.Result, token);
        var other = await store.SaveAsync("Other", run.Scenario, run.Options, run.Result, token);

        await store.SetTickAsync(one.Id, 1, 0, done: true, token);
        await store.SetTickAsync(other.Id, 1, 2, done: true, token);
        await store.SetTickAsync(one.Id, 1, 0, done: false, token);
        await store.SetTickAsync(one.Id, 1, 4, done: false, token);

        Assert.Empty(await store.GetTicksAsync(one.Id, token));
        Assert.Equal(2, Assert.Single(await store.GetTicksAsync(other.Id, token)).StopIndex);
    }

    [Fact]
    public async Task Deleting_a_run_removes_its_marks()
    {
        var token = TestContext.Current.CancellationToken;
        var store = new InMemoryPlanStore();
        var run = Run();
        var saved = await store.SaveAsync(run.Name, run.Scenario, run.Options, run.Result, token);
        await store.SetTickAsync(saved.Id, 1, 0, done: true, token);

        Assert.True(await store.DeleteAsync(saved.Id, token));

        Assert.Empty(await store.GetTicksAsync(saved.Id, token));
    }
}
