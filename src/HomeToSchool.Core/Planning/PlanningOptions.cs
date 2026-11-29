namespace HomeToSchool.Core.Planning;

/// <summary>The rules and assumptions a plan is built under. Every value has a sensible default.</summary>
public sealed record PlanningOptions
{
    /// <summary>No vehicle leaves the depot before this time.</summary>
    public TimeOnly DayStart { get; init; } = new(6, 0);

    /// <summary>Pupils should not arrive more than this long before the bell.</summary>
    public int EarliestArrivalMinutesBeforeBell { get; init; } = 20;

    /// <summary>Pupils must be at school at least this long before the bell.</summary>
    public int LatestArrivalMinutesBeforeBell { get; init; } = 5;

    public int BoardingSeconds { get; init; } = 120;

    public int WheelchairBoardingSeconds { get; init; } = 300;

    public int AlightingSeconds { get; init; } = 60;

    public int WheelchairAlightingSeconds { get; init; } = 240;

    /// <summary>Longest a vehicle may wait at a stop, for example for a school gate to open.</summary>
    public int MaxWaitSeconds { get; init; } = 1800;

    /// <summary>How long the optimiser may search for a better plan.</summary>
    public int SolverTimeLimitSeconds { get; init; } = 15;

    public int SchoolDaysPerYear { get; init; } = 190;

    /// <summary>
    /// Only the morning run is planned. Mileage is multiplied by this factor on the
    /// assumption that the afternoon run mirrors it.
    /// </summary>
    public decimal ReturnTripFactor { get; init; } = 2m;

    /// <summary>
    /// The date the plan is for. When set, only pupils travelling that day are planned,
    /// and a vehicle whose recorded compliance has lapsed on this date is left out.
    /// When null, every pupil is planned and compliance is ignored.
    /// </summary>
    public DateOnly? ServiceDate { get; init; }

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();

        if (LatestArrivalMinutesBeforeBell < 0 || EarliestArrivalMinutesBeforeBell <= LatestArrivalMinutesBeforeBell)
        {
            errors.Add("The earliest arrival must be further before the bell than the latest arrival.");
        }

        if (BoardingSeconds < 0 || WheelchairBoardingSeconds < 0 || AlightingSeconds < 0 || WheelchairAlightingSeconds < 0)
        {
            errors.Add("Boarding and alighting times cannot be negative.");
        }

        if (MaxWaitSeconds is < 0 or > 7200) errors.Add("The maximum wait must be between 0 and 7200 seconds.");
        if (SolverTimeLimitSeconds is < 1 or > 120) errors.Add("The solver time limit must be between 1 and 120 seconds.");
        if (SchoolDaysPerYear is < 1 or > 366) errors.Add("School days per year must be between 1 and 366.");
        if (ReturnTripFactor is < 1 or > 4) errors.Add("The return trip factor must be between 1 and 4.");

        return errors;
    }
}
