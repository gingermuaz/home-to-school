namespace HomeToSchool.Core.Domain;

/// <summary>Where vehicles start and finish their day.</summary>
public sealed record Depot(string Name, GeoPoint Location);

/// <summary>A school and the time its day starts.</summary>
public sealed record School(string Id, string Name, GeoPoint Location, TimeOnly BellTime);

/// <summary>
/// A pupil who needs transport. Only the facts that affect routing are held:
/// no names, dates of birth or diagnoses.
/// </summary>
/// <param name="UsesWheelchair">Travels in their wheelchair, so needs a wheelchair space rather than a seat.</param>
/// <param name="NeedsPassengerAssistant">Can only travel on a vehicle crewed with a passenger assistant.</param>
/// <param name="MustTravelAlone">Cannot share a vehicle with other pupils.</param>
/// <param name="MaxRideMinutes">Longest acceptable journey from pick-up to arrival at school.</param>
public sealed record Pupil(
    string Id,
    GeoPoint Home,
    string SchoolId,
    bool UsesWheelchair,
    bool NeedsPassengerAssistant,
    bool MustTravelAlone,
    int MaxRideMinutes)
{
    /// <summary>
    /// The days of the week the pupil travels: their standing booking.
    /// Empty means every school day, Monday to Friday.
    /// </summary>
    public IReadOnlyList<DayOfWeek> TravelDays { get; init; } = [];

    /// <summary>
    /// Dates on which the pupil will not travel, although it is one of their days.
    /// Only the date is held, never the reason.
    /// </summary>
    public IReadOnlyList<DateOnly> Absences { get; init; } = [];

    public bool HasTravelDay(DayOfWeek day) =>
        TravelDays is null or { Count: 0 }
            ? day is not (DayOfWeek.Saturday or DayOfWeek.Sunday)
            : TravelDays.Contains(day);

    public bool TravelsOn(DateOnly date) =>
        HasTravelDay(date.DayOfWeek) && (Absences is null || !Absences.Contains(date));
}

/// <summary>
/// A vehicle together with its crew for the day. A vehicle with a passenger
/// assistant is listed separately from the same vehicle type without one,
/// because the assistant takes a seat and adds to the day rate.
/// </summary>
/// <param name="Seats">Seats available to pupils (excludes driver and assistant).</param>
/// <param name="DailyFixedCost">Day rate for the vehicle and crew, in pounds.</param>
/// <param name="CostPerKm">Running cost per kilometre, in pounds.</param>
public sealed record Vehicle(
    string Id,
    string TypeName,
    int Seats,
    int WheelchairSpaces,
    bool HasPassengerAssistant,
    decimal DailyFixedCost,
    decimal CostPerKm)
{
    /// <summary>
    /// The call sign that links this vehicle to a driver and to the bookings it runs.
    /// Empty when drivers and call signs are not being used.
    /// </summary>
    public string CallSign { get; init; } = "";

    public bool CanCarry(Pupil pupil) =>
        (pupil.UsesWheelchair ? WheelchairSpaces >= 1 : Seats >= 1)
        && (!pupil.NeedsPassengerAssistant || HasPassengerAssistant);

    /// <summary>
    /// The vehicle's and crew's certificates and checks (MOT, insurance, DBS and so on).
    /// Empty means compliance is not being tracked for this vehicle, which never blocks its use.
    /// </summary>
    public IReadOnlyList<ComplianceCheck> Compliance { get; init; } = [];
}

/// <summary>Everything needed to plan one morning's transport.</summary>
public sealed record Scenario(
    string Name,
    Depot Depot,
    IReadOnlyList<School> Schools,
    IReadOnlyList<Pupil> Pupils,
    IReadOnlyList<Vehicle> Fleet)
{
    /// <summary>
    /// The drivers, each on a call sign. Empty means drivers are not being modelled, and
    /// then any vehicle may be used; otherwise a vehicle needs a driver on its call sign.
    /// </summary>
    public IReadOnlyList<Driver> Drivers { get; init; } = [];

    /// <summary>
    /// Where the schools come from, when they are real; null when they are made up. Shown
    /// alongside a plan, because real schools come with an attribution the licence asks for.
    /// </summary>
    public string? SchoolSource { get; init; }
}
