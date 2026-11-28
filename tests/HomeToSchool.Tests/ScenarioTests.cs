using System.Text.Json;
using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Synthetic;

namespace HomeToSchool.Tests;

public class ScenarioTests
{
    [Fact]
    public void The_same_seed_always_gives_the_same_scenario()
    {
        var first = JsonSerializer.Serialize(SyntheticScenarioGenerator.Generate(30, seed: 5));
        var second = JsonSerializer.Serialize(SyntheticScenarioGenerator.Generate(30, seed: 5));
        var different = JsonSerializer.Serialize(SyntheticScenarioGenerator.Generate(30, seed: 6));

        Assert.Equal(first, second);
        Assert.NotEqual(first, different);
    }

    [Fact]
    public void Generated_scenarios_pass_validation()
    {
        foreach (var pupils in new[] { 1, 8, 60, ScenarioValidator.MaxPupils })
        {
            var scenario = SyntheticScenarioGenerator.Generate(pupils, seed: pupils);

            Assert.Equal(pupils, scenario.Pupils.Count);
            Assert.Empty(ScenarioValidator.Validate(scenario));
        }
    }

    [Fact]
    public void A_pupil_at_an_unknown_school_is_rejected()
    {
        var pupil = TestData.Pupil("P-001", 52.49, -1.89) with { SchoolId = "NOT-A-SCHOOL" };
        var scenario = TestData.Scenario([pupil], [TestData.Taxi()]);

        Assert.Contains(ScenarioValidator.Validate(scenario), error => error.Contains("unknown school"));
    }

    [Fact]
    public void A_pupil_no_vehicle_can_carry_is_rejected()
    {
        var wheelchairUser = TestData.Pupil("P-001", 52.49, -1.89, wheelchair: true);
        var scenario = TestData.Scenario([wheelchairUser], [TestData.Taxi()]);

        Assert.Contains(ScenarioValidator.Validate(scenario), error => error.Contains("No vehicle in the fleet can carry pupil P-001"));
    }

    [Fact]
    public void A_missing_scenario_is_rejected_rather_than_crashing()
    {
        Assert.NotEmpty(ScenarioValidator.Validate(null));
        Assert.NotEmpty(ScenarioValidator.Validate(new Scenario("Empty", TestData.Depot, [], [], [])));
    }
}
