using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Storage;

namespace HomeToSchool.Tests;

/// <summary>
/// A driver has no account. They are sent a link whose token opens one route's run
/// sheet and nothing else. These tests cover the sheet, the token, and what a token
/// does and does not open.
/// </summary>
public class DriverSheetTests
{
    private static readonly PlanningOptions Options = new() { ServiceDate = new DateOnly(2026, 6, 1) };
    private static readonly DateTime Now = new(2026, 6, 1, 7, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// A run with two routes. Route 1 carries P-001, who uses a wheelchair and needs the
    /// assistant. Route 2 carries P-002, who travels alone.
    /// </summary>
    private static SavedRun Run(string travelSource = "straight-line estimate")
    {
        var scenario = TestData.Scenario(
            [
                TestData.Pupil("P-001", 52.490, -1.890, wheelchair: true, assistant: true),
                TestData.Pupil("P-002", 52.470, -1.910, alone: true),
            ],
            [TestData.WheelchairVehicle("WAV-PA-01") with { HasPassengerAssistant = true }, TestData.Taxi("TAXI-01")]);
        var matrix = TestData.MatrixFor(scenario);
        var problem = RoutingProblemBuilder.Build(scenario, matrix, Options);
        var first = TestData.SolutionVisiting(problem, 0, 0, 1, 2, 0).Routes[0];
        var second = TestData.SolutionVisiting(problem, 1, 0, 3, 4, 0).Routes[0];
        var plan = PlanBuilder.Build(scenario, problem, new RoutingSolution("hand-built", 0, [first, second], []), Options);
        var baseline = SingleOccupancyBaseline.Build(scenario, matrix, Options);
        var result = new PlanResult(plan, baseline, PlanSummary.From(plan, baseline, 2, Options), travelSource, "hand-built", 0, [], []);

        return new SavedRun(Guid.NewGuid(), Now, "Monday", scenario, Options, result);
    }

    private static async Task<(InMemoryPlanStore Store, SavedRun Saved)> StoreWithRun()
    {
        var store = new InMemoryPlanStore();
        var run = Run();
        var saved = await store.SaveAsync(run.Name, run.Scenario, run.Options, run.Result, TestContext.Current.CancellationToken);
        return (store, saved);
    }

    // ---- The sheet ----

    [Fact]
    public void A_sheet_sets_out_the_route_in_the_order_it_is_driven()
    {
        var run = Run();
        var planned = run.Result.Plan.Routes[0];

        var sheet = DriverSheet.For(run, 1, [])!;

        Assert.Equal(new[] { "Leave the depot", "Pick up P-001", "School A", "Back at the depot" }, sheet.Stops.Select(stop => stop.Title));
        Assert.Equal(new[] { 0, 1, 2, 3 }, sheet.Stops.Select(stop => stop.Index));
        Assert.Equal(planned.Stops[0].Departure, sheet.Leaves);
        Assert.Equal(planned.Stops[1].Arrival, sheet.Stops[1].Time);
        Assert.Equal(planned.Stops[3].Arrival, sheet.Back);
        Assert.Equal("Drop off P-001. School starts at 08:45.", sheet.Stops[2].Detail);
    }

    [Fact]
    public void A_sheet_names_the_vehicle_the_day_and_what_each_pupil_needs()
    {
        var run = Run();

        var first = DriverSheet.For(run, 1, [])!;
        var second = DriverSheet.For(run, 2, [])!;

        Assert.Equal("Wheelchair-accessible vehicle with passenger assistant", first.Vehicle);
        Assert.Equal("WAV-PA-01", first.VehicleId);
        Assert.Equal(Options.ServiceDate, first.Date);
        Assert.Equal(1, first.Pupils);
        Assert.Equal(1, first.Schools);
        Assert.Equal(new[] { "P-001: wheelchair, needs the assistant" }, first.Stops[1].Needs);
        Assert.Equal(new[] { "P-002: travels alone" }, second.Stops[1].Needs);
        Assert.Empty(first.Stops[2].Needs);
    }

    [Fact]
    public void A_sheet_shows_the_stops_already_marked_as_done_on_its_own_route_only()
    {
        var run = Run();
        StopTick[] ticks = [new(1, 0, Now), new(1, 1, Now), new(2, 2, Now)];

        Assert.Equal(new[] { true, true, false, false }, DriverSheet.For(run, 1, ticks)!.Stops.Select(stop => stop.Done));
        Assert.Equal(new[] { false, false, true, false }, DriverSheet.For(run, 2, ticks)!.Stops.Select(stop => stop.Done));
    }

    [Fact]
    public void A_sheet_owns_up_when_its_times_are_estimates_and_only_then()
    {
        Assert.True(DriverSheet.For(Run("straight-line estimate"), 1, [])!.TimesAreEstimates);
        Assert.False(DriverSheet.For(Run("OSRM"), 1, [])!.TimesAreEstimates);
    }

    [Fact]
    public void There_is_no_sheet_for_a_route_the_run_does_not_have()
    {
        Assert.Null(DriverSheet.For(Run(), 3, []));
    }

    [Fact]
    public void A_sheet_carries_nothing_about_another_route_and_no_coordinates_at_all()
    {
        var json = RunJson.Serialize(DriverSheet.For(Run(), 1, [])!);

        Assert.Contains("P-001", json);
        Assert.DoesNotContain("P-002", json);
        Assert.DoesNotContain("TAXI-01", json);
        Assert.DoesNotContain("latitude", json);
        Assert.DoesNotContain("52.", json);
    }

    // ---- The token ----

    [Fact]
    public void A_token_is_long_safe_in_a_web_address_and_never_the_same_twice()
    {
        var tokens = Enumerable.Range(0, 200).Select(_ => SheetTokens.New()).ToList();

        Assert.True(tokens.All(SheetTokens.LooksLikeToken));
        Assert.True(tokens.All(token => token.Length == SheetTokens.Length));
        Assert.Equal(tokens.Count, tokens.Distinct().Count());
        Assert.Equal(SheetTokens.Hash(tokens[0]), SheetTokens.Hash(tokens[0]));
        Assert.NotEqual(SheetTokens.Hash(tokens[0]), SheetTokens.Hash(tokens[1]));
    }

    [Fact]
    public void Text_that_is_not_a_token_does_not_look_like_one()
    {
        var real = SheetTokens.New();

        Assert.False(SheetTokens.LooksLikeToken(null));
        Assert.False(SheetTokens.LooksLikeToken(""));
        Assert.False(SheetTokens.LooksLikeToken(real[..^1]));
        Assert.False(SheetTokens.LooksLikeToken(real + "a"));
        Assert.False(SheetTokens.LooksLikeToken(real[..^1] + "/"));
        Assert.False(SheetTokens.LooksLikeToken(real[..^1] + " "));
    }

    // ---- What a token opens ----

    [Fact]
    public async Task A_new_link_opens_its_own_route_of_its_own_run()
    {
        var token = TestContext.Current.CancellationToken;
        var (store, saved) = await StoreWithRun();

        var (secret, link) = await SheetAccess.CreateAsync(store, saved.Id, 2, Now, token);
        var opened = await SheetAccess.OpenAsync(store, secret, Now.AddDays(1), token);

        Assert.NotNull(opened);
        Assert.Equal(saved.Id, opened.Value.Run.Id);
        Assert.Equal(2, opened.Value.Link.RouteNumber);
        Assert.Equal(Now + SheetAccess.Lifetime, link.ExpiresAtUtc);
    }

    [Fact]
    public async Task The_store_keeps_the_hash_of_a_token_and_not_the_token()
    {
        var token = TestContext.Current.CancellationToken;
        var (store, saved) = await StoreWithRun();

        var (secret, _) = await SheetAccess.CreateAsync(store, saved.Id, 1, Now, token);

        Assert.Null(await store.FindSheetLinkAsync(secret, token));
        Assert.NotNull(await store.FindSheetLinkAsync(SheetTokens.Hash(secret), token));
    }

    [Fact]
    public async Task A_link_stops_working_when_it_expires()
    {
        var token = TestContext.Current.CancellationToken;
        var (store, saved) = await StoreWithRun();
        var (secret, link) = await SheetAccess.CreateAsync(store, saved.Id, 1, Now, token);

        Assert.NotNull(await SheetAccess.OpenAsync(store, secret, link.ExpiresAtUtc.AddSeconds(-1), token));
        Assert.Null(await SheetAccess.OpenAsync(store, secret, link.ExpiresAtUtc, token));
    }

    [Fact]
    public async Task A_made_up_token_or_one_that_is_not_a_token_opens_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        var (store, saved) = await StoreWithRun();
        await SheetAccess.CreateAsync(store, saved.Id, 1, Now, token);

        Assert.Null(await SheetAccess.OpenAsync(store, SheetTokens.New(), Now, token));
        Assert.Null(await SheetAccess.OpenAsync(store, "not-a-token", Now, token));
        Assert.Null(await SheetAccess.OpenAsync(store, null, Now, token));
        Assert.Null(await SheetAccess.OpenAsync(store, saved.Id.ToString(), Now, token));
    }

    [Fact]
    public async Task A_link_dies_with_its_run()
    {
        var token = TestContext.Current.CancellationToken;
        var (store, saved) = await StoreWithRun();
        var (secret, _) = await SheetAccess.CreateAsync(store, saved.Id, 1, Now, token);

        await store.DeleteAsync(saved.Id, token);

        Assert.Null(await SheetAccess.OpenAsync(store, secret, Now, token));
        Assert.Null(await store.FindSheetLinkAsync(SheetTokens.Hash(secret), token));
    }
}
