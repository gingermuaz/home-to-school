using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Planning;

/// <summary>Why a pupil is left out of the plan for a particular date.</summary>
public enum NotTravellingReason
{
    /// <summary>The date is not one of the days of the week the pupil travels.</summary>
    NotATravelDay,

    /// <summary>The pupil normally travels on this day of the week but is away on this date.</summary>
    Absent,
}

/// <summary>A pupil left out of a day's plan because they are not travelling that day.</summary>
public sealed record NotTravellingPupil(string PupilId, NotTravellingReason Reason);

/// <summary>Works out who is travelling on a given date.</summary>
public static class Attendance
{
    /// <summary>
    /// The pupils left out of a plan for the date, with the reason for each.
    /// Empty when no date is given, because then everyone is planned.
    /// </summary>
    public static IReadOnlyList<NotTravellingPupil> NotTravelling(Scenario scenario, DateOnly? date)
    {
        if (date is not DateOnly day) return [];

        return scenario.Pupils
            .Where(pupil => !pupil.TravelsOn(day))
            .Select(pupil => new NotTravellingPupil(
                pupil.Id,
                pupil.HasTravelDay(day.DayOfWeek) ? NotTravellingReason.Absent : NotTravellingReason.NotATravelDay))
            .ToList();
    }
}
