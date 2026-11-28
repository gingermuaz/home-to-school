using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Planning;

/// <summary>Works out the ride-time limit and arrival window that apply to a pupil.</summary>
public static class RideLimits
{
    /// <summary>
    /// How much longer than a direct drive a relaxed limit allows. Applies only to
    /// pupils who live too far away for the guideline time to be possible at all.
    /// </summary>
    public const double RelaxedDetourFactor = 1.15;

    public static int BoardingSeconds(Pupil pupil, PlanningOptions options) =>
        pupil.UsesWheelchair ? options.WheelchairBoardingSeconds : options.BoardingSeconds;

    public static int AlightingSeconds(Pupil pupil, PlanningOptions options) =>
        pupil.UsesWheelchair ? options.WheelchairAlightingSeconds : options.AlightingSeconds;

    /// <summary>
    /// The pupil's own limit, unless even a direct drive would break it. In that
    /// case the limit is relaxed just enough to make the journey possible.
    /// </summary>
    public static int EffectiveMaxRideSeconds(Pupil pupil, int directSeconds, PlanningOptions options)
    {
        var requested = pupil.MaxRideMinutes * 60;
        var shortestPossible = BoardingSeconds(pupil, options) + directSeconds;
        return shortestPossible <= requested
            ? requested
            : BoardingSeconds(pupil, options) + (int)Math.Ceiling(directSeconds * RelaxedDetourFactor);
    }

    public static bool IsRelaxed(Pupil pupil, int directSeconds, PlanningOptions options) =>
        EffectiveMaxRideSeconds(pupil, directSeconds, options) > pupil.MaxRideMinutes * 60;

    public static (int EarliestSeconds, int LatestSeconds) ArrivalWindow(School school, PlanningOptions options)
    {
        var bell = (int)school.BellTime.ToTimeSpan().TotalSeconds;
        return (bell - options.EarliestArrivalMinutesBeforeBell * 60, bell - options.LatestArrivalMinutesBeforeBell * 60);
    }
}
