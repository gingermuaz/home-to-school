using HomeToSchool.Core.Planning;

namespace HomeToSchool.Tests;

public class RoutingProblemBuilderTests
{
    private static readonly PlanningOptions Options = new();

    [Fact]
    public void Each_pupil_becomes_a_pickup_and_a_delivery_after_the_depot()
    {
        var scenario = TestData.Scenario(
            [TestData.Pupil("P-001", 52.49, -1.89), TestData.Pupil("P-002", 52.47, -1.91, wheelchair: true)],
            [TestData.Taxi(), TestData.WheelchairVehicle()]);

        var problem = RoutingProblemBuilder.Build(scenario, TestData.MatrixFor(scenario), Options);

        Assert.Equal(5, problem.NodeCount);
        Assert.Equal(2, problem.VehicleCount);
        Assert.Equal(2, problem.Requests.Length);
        Assert.Equal(1, problem.Requests[0].PickupNode);
        Assert.Equal(2, problem.Requests[0].DeliveryNode);

        // Whatever boards must alight again.
        Assert.Equal(0L, problem.SeatDemand.Sum());
        Assert.Equal(0L, problem.WheelchairDemand.Sum());
        Assert.Equal(0L, problem.ExclusiveDemand.Sum());

        // The wheelchair user takes a wheelchair space, not a seat.
        Assert.Equal(0L, problem.SeatDemand[3]);
        Assert.Equal(1L, problem.WheelchairDemand[3]);
    }

    [Fact]
    public void Deliveries_must_arrive_inside_the_window_before_the_bell()
    {
        var scenario = TestData.Scenario([TestData.Pupil("P-001", 52.49, -1.89)], [TestData.Taxi()]);

        var problem = RoutingProblemBuilder.Build(scenario, TestData.MatrixFor(scenario), Options);

        long bell = 8 * 3600 + 45 * 60;
        Assert.Equal(bell - 20 * 60, problem.EarliestSeconds[2]);
        Assert.Equal(bell - 5 * 60, problem.LatestSeconds[2]);
    }

    [Fact]
    public void A_pupil_who_needs_an_assistant_may_only_use_crewed_vehicles()
    {
        var scenario = TestData.Scenario(
            [TestData.Pupil("P-001", 52.49, -1.89, assistant: true), TestData.Pupil("P-002", 52.47, -1.91)],
            [TestData.Taxi(), TestData.TaxiWithAssistant()]);

        var problem = RoutingProblemBuilder.Build(scenario, TestData.MatrixFor(scenario), Options);

        Assert.Equal(new[] { 1 }, problem.Requests[0].AllowedVehicles);
        Assert.Null(problem.Requests[1].AllowedVehicles);
    }

    [Fact]
    public void A_pupil_who_must_travel_alone_fills_the_vehicle()
    {
        var scenario = TestData.Scenario([TestData.Pupil("P-001", 52.49, -1.89, alone: true)], [TestData.Taxi()]);

        var problem = RoutingProblemBuilder.Build(scenario, TestData.MatrixFor(scenario), Options);

        Assert.Equal(problem.ExclusiveCapacity, problem.ExclusiveDemand[1]);
    }

    [Fact]
    public void An_impossible_ride_limit_is_relaxed_with_a_warning()
    {
        var scenario = TestData.Scenario([TestData.Pupil("P-001", 52.42, -1.98, maxRideMinutes: 5)], [TestData.Taxi()]);
        var warnings = new List<string>();

        var problem = RoutingProblemBuilder.Build(scenario, TestData.MatrixFor(scenario), Options, warnings);

        Assert.Single(warnings);
        Assert.Contains("P-001", warnings[0]);
        Assert.True(problem.Requests[0].MaxRideSeconds > 5 * 60);
    }
}
