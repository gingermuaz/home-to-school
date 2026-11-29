namespace HomeToSchool.Persistence;

/// <summary>
/// One saved run as a database row. The headline figures have their own columns so
/// a list of runs can be read without opening the JSON; the scenario, options and
/// result are kept whole as JSON text.
/// </summary>
public sealed class StoredRun
{
    public Guid Id { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public string Name { get; set; } = "";

    public int Pupils { get; set; }

    public int PupilsAssigned { get; set; }

    public int VehiclesUsed { get; set; }

    public decimal DailyCost { get; set; }

    public decimal DailySaving { get; set; }

    public string TravelSource { get; set; } = "";

    public string ScenarioJson { get; set; } = "";

    public string OptionsJson { get; set; } = "";

    public string ResultJson { get; set; } = "";
}
