using System.Text.Json;
using HomeToSchool.Core.Compliance;
using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Synthetic;

namespace HomeToSchool.Tests;

public class ComplianceTests
{
    private static readonly DateOnly AsOf = new(2026, 6, 1);

    private static ComplianceCheck Check(ComplianceKind kind, int daysFromAsOf) => new(kind, AsOf.AddDays(daysFromAsOf));

    private static CheckStatus StatusOf(VehicleComplianceReport report, ComplianceKind kind) =>
        report.Checks.Single(c => c.Kind == kind);

    /// <summary>A taxi with every required check well in date.</summary>
    private static Vehicle CompliantTaxi() => TestData.Taxi() with
    {
        Compliance = ComplianceKinds.RequiredFor(TestData.Taxi()).Select(k => Check(k, 100)).ToList(),
    };

    [Fact]
    public void An_in_date_check_is_valid_and_the_vehicle_is_usable()
    {
        var report = ComplianceEvaluator.Evaluate(CompliantTaxi(), AsOf);

        Assert.Equal(ComplianceStatus.Valid, report.Overall);
        Assert.True(report.Usable);
        Assert.All(report.Checks, c => Assert.Equal(ComplianceStatus.Valid, c.Status));
    }

    [Fact]
    public void A_lapsed_check_expires_the_vehicle_and_makes_it_unusable()
    {
        var vehicle = CompliantTaxi() with
        {
            Compliance = [Check(ComplianceKind.VehicleMot, -1), Check(ComplianceKind.VehicleInsurance, 100)],
        };

        var report = ComplianceEvaluator.Evaluate(vehicle, AsOf);

        Assert.Equal(ComplianceStatus.Expired, StatusOf(report, ComplianceKind.VehicleMot).Status);
        Assert.Equal(ComplianceStatus.Expired, report.Overall);
        Assert.False(report.Usable);
    }

    [Fact]
    public void A_missing_check_is_shown_but_does_not_block_the_vehicle()
    {
        // Only the MOT is recorded; the other required checks are not.
        var vehicle = TestData.Taxi() with { Compliance = [Check(ComplianceKind.VehicleMot, 100)] };

        var report = ComplianceEvaluator.Evaluate(vehicle, AsOf);

        Assert.Equal(ComplianceStatus.NotRecorded, StatusOf(report, ComplianceKind.DriverDbs).Status);
        Assert.Equal(ComplianceStatus.NotRecorded, report.Overall);
        Assert.True(report.Usable);
    }

    [Theory]
    [InlineData(30, ComplianceStatus.ExpiringSoon)]
    [InlineData(31, ComplianceStatus.Valid)]
    [InlineData(0, ComplianceStatus.ExpiringSoon)]
    [InlineData(-1, ComplianceStatus.Expired)]
    public void The_warning_window_boundary_is_classified_correctly(int days, ComplianceStatus expected)
    {
        var vehicle = TestData.Taxi() with { Compliance = [Check(ComplianceKind.VehicleMot, days)] };

        var status = StatusOf(ComplianceEvaluator.Evaluate(vehicle, AsOf, warnWithinDays: 30), ComplianceKind.VehicleMot);

        Assert.Equal(expected, status.Status);
    }

    [Fact]
    public void A_wheelchair_lift_check_applies_only_to_a_vehicle_with_a_lift()
    {
        Assert.Contains(ComplianceKind.WheelchairLiftInspection, ComplianceKinds.RequiredFor(TestData.WheelchairVehicle()));
        Assert.DoesNotContain(ComplianceKind.WheelchairLiftInspection, ComplianceKinds.RequiredFor(TestData.Taxi()));
    }

    [Fact]
    public void A_passenger_assistant_dbs_applies_only_to_a_crewed_vehicle()
    {
        Assert.Contains(ComplianceKind.PassengerAssistantDbs, ComplianceKinds.RequiredFor(TestData.TaxiWithAssistant()));
        Assert.DoesNotContain(ComplianceKind.PassengerAssistantDbs, ComplianceKinds.RequiredFor(TestData.Taxi()));
    }

    /// <summary>A taxi with every required check in date, except one set to lapse on a given day.</summary>
    private static Vehicle TaxiWithOneCheckAt(string id, ComplianceKind kind, int daysFromAsOf) => TestData.Taxi(id) with
    {
        Compliance = ComplianceKinds.RequiredFor(TestData.Taxi())
            .Select(k => Check(k, k == kind ? daysFromAsOf : 100)).ToList(),
    };

    [Fact]
    public void A_fleet_report_counts_each_vehicle_once_by_its_worst_check()
    {
        var valid = TaxiWithOneCheckAt("V-OK", ComplianceKind.VehicleMot, 100);
        var expiring = TaxiWithOneCheckAt("V-SOON", ComplianceKind.VehicleMot, 10);
        var expired = TaxiWithOneCheckAt("V-BAD", ComplianceKind.VehicleMot, -5);

        var report = ComplianceEvaluator.ForFleet([valid, expiring, expired], AsOf, warnWithinDays: 30);

        Assert.Equal(3, report.Vehicles.Count);
        Assert.Equal(1, report.Valid);
        Assert.Equal(1, report.ExpiringSoon);
        Assert.Equal(1, report.Expired);
        Assert.Equal(1, report.Unusable);
        Assert.Equal(report.Vehicles.Count, report.Valid + report.ExpiringSoon + report.Expired + report.NotFullyRecorded);
    }

    [Fact]
    public void The_generated_fleet_is_deterministic_and_well_formed()
    {
        var anchor = AsOf;
        var first = SyntheticComplianceGenerator.Fleet(12, seed: 5, anchor);
        var same = SyntheticComplianceGenerator.Fleet(12, seed: 5, anchor);
        var different = SyntheticComplianceGenerator.Fleet(12, seed: 6, anchor);

        Assert.Equal(JsonSerializer.Serialize(first), JsonSerializer.Serialize(same));
        Assert.NotEqual(JsonSerializer.Serialize(first), JsonSerializer.Serialize(different));

        Assert.Equal(12, first.Count);
        Assert.Equal(12, first.Select(v => v.Id).Distinct().Count());
        Assert.All(first, v => Assert.All(v.Compliance, c => Assert.True(ComplianceKinds.AppliesTo(c.Kind, v))));
    }
}
