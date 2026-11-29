namespace HomeToSchool.Core.Planning;

/// <summary>
/// Headline figures for a plan, compared with the single-occupancy baseline.
/// The comparison only counts pupils the plan actually carries, so an incomplete
/// plan cannot look cheap by leaving pupils behind.
/// </summary>
/// <param name="Pupils">Pupils due to travel: everyone, or with a service date, those travelling that day.</param>
public sealed record PlanSummary(
    int Pupils,
    int PupilsAssigned,
    int VehiclesUsed,
    int BaselineVehicles,
    int PassengerAssistants,
    int BaselinePassengerAssistants,
    int SoloRoutes,
    double AveragePupilsPerVehicle,
    decimal DailyCost,
    decimal BaselineDailyCost,
    decimal DailySaving,
    decimal AnnualSaving,
    double SavingPercent,
    decimal AnnualCostPerPupil,
    decimal BaselineAnnualCostPerPupil,
    double DistanceKm,
    double BaselineDistanceKm,
    double AverageRideMinutes,
    int LongestRideMinutes,
    double BaselineAverageRideMinutes)
{
    public static PlanSummary From(RoutePlan plan, BaselinePlan baseline, int pupilCount, PlanningOptions options)
    {
        var rides = plan.Routes.SelectMany(r => r.Rides).ToList();
        var assigned = rides.Select(r => r.PupilId).ToHashSet();
        var comparable = baseline.Runs.Where(r => assigned.Contains(r.PupilId)).ToList();

        var dailyCost = plan.Routes.Sum(r => r.DailyCost);
        var baselineCost = comparable.Sum(r => r.DailyCost);
        var saving = baselineCost - dailyCost;
        var days = options.SchoolDaysPerYear;

        return new PlanSummary(
            Pupils: pupilCount,
            PupilsAssigned: assigned.Count,
            VehiclesUsed: plan.Routes.Count,
            BaselineVehicles: comparable.Count,
            PassengerAssistants: plan.Routes.Count(r => r.HasPassengerAssistant),
            BaselinePassengerAssistants: comparable.Count(r => r.HasPassengerAssistant),
            SoloRoutes: plan.Routes.Count(r => r.Rides.Count == 1),
            AveragePupilsPerVehicle: plan.Routes.Count == 0 ? 0 : Math.Round(assigned.Count / (double)plan.Routes.Count, 2),
            DailyCost: dailyCost,
            BaselineDailyCost: baselineCost,
            DailySaving: saving,
            AnnualSaving: saving * days,
            SavingPercent: baselineCost == 0 ? 0 : Math.Round((double)(saving / baselineCost) * 100, 1),
            AnnualCostPerPupil: assigned.Count == 0 ? 0 : Math.Round(dailyCost * days / assigned.Count, 0),
            BaselineAnnualCostPerPupil: comparable.Count == 0 ? 0 : Math.Round(baselineCost * days / comparable.Count, 0),
            DistanceKm: Math.Round(plan.Routes.Sum(r => r.DistanceKm), 1),
            BaselineDistanceKm: Math.Round(comparable.Sum(r => r.DistanceKm), 1),
            AverageRideMinutes: rides.Count == 0 ? 0 : Math.Round(rides.Average(r => r.RideMinutes), 1),
            LongestRideMinutes: rides.Count == 0 ? 0 : rides.Max(r => r.RideMinutes),
            BaselineAverageRideMinutes: comparable.Count == 0 ? 0 : Math.Round(comparable.Average(r => r.RideMinutes), 1));
    }
}
