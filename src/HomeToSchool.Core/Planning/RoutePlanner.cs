using System.Diagnostics;
using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Travel;

namespace HomeToSchool.Core.Planning;

/// <summary>Everything the caller gets back from one planning run.</summary>
/// <param name="TravelSource">Where travel times came from, so estimates are never mistaken for real road data.</param>
/// <param name="Warnings">Things the user should know, such as a relaxed ride limit.</param>
/// <param name="ValidationIssues">Rule breaches found by the independent check. Should always be empty.</param>
public sealed record PlanResult(
    RoutePlan Plan,
    BaselinePlan Baseline,
    PlanSummary Summary,
    string TravelSource,
    string SolverStatus,
    long ElapsedMilliseconds,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> ValidationIssues);

/// <summary>
/// Runs a planning request end to end: travel matrix, optimisation, readable
/// routes, independent validation, baseline and summary.
/// </summary>
public sealed class RoutePlanner(IRoadNetwork roadNetwork, IRoutingSolver solver)
{
    public async Task<PlanResult> PlanAsync(Scenario scenario, PlanningOptions options, CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var warnings = new List<string>();

        var locations = new ScenarioLocations(scenario);
        var matrix = await roadNetwork.GetMatrixAsync(locations.Points, cancellationToken);
        if (matrix.Source != roadNetwork.Name)
        {
            warnings.Add($"{roadNetwork.Name} was not available, so travel times are a {matrix.Source}.");
        }

        var problem = RoutingProblemBuilder.Build(scenario, matrix, options, warnings);

        // The optimiser is CPU-bound and can run for many seconds, so keep it off the request thread.
        var solution = await Task.Run(() => solver.Solve(problem, cancellationToken), cancellationToken);

        var plan = PlanBuilder.Build(scenario, problem, solution, options);
        if (plan.UnassignedPupilIds.Count > 0)
        {
            warnings.Add($"{plan.UnassignedPupilIds.Count} pupil(s) could not be fitted into the available fleet and time windows.");
        }

        var issues = PlanValidator.Validate(scenario, plan, matrix, options);
        plan = await WithPathsAsync(plan, cancellationToken);

        var baseline = SingleOccupancyBaseline.Build(scenario, matrix, options);
        var summary = PlanSummary.From(plan, baseline, scenario.Pupils.Count, options);

        return new PlanResult(plan, baseline, summary, matrix.Source, solution.Status, stopwatch.ElapsedMilliseconds, warnings, issues);
    }

    private async Task<RoutePlan> WithPathsAsync(RoutePlan plan, CancellationToken cancellationToken)
    {
        var routes = new List<PlannedRoute>(plan.Routes.Count);
        foreach (var route in plan.Routes)
        {
            var waypoints = route.Stops.Select(s => s.Location).ToList();
            var path = await roadNetwork.GetPathAsync(waypoints, cancellationToken);
            routes.Add(route with { Path = path });
        }

        return plan with { Routes = routes };
    }
}
