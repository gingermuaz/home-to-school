using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Travel;

/// <summary>
/// Estimates driving distance as straight-line distance multiplied by a circuity
/// factor, and time from an average urban speed. Needs no external service, so it
/// is used for tests and as the fallback when no routing server is available.
/// </summary>
public sealed class StraightLineRoadNetwork(double circuityFactor = 1.3, double averageSpeedKmh = 28) : IRoadNetwork
{
    public const string SourceName = "straight-line estimate";

    public string Name => SourceName;

    public Task<TravelMatrix> GetMatrixAsync(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken = default)
    {
        var metresPerSecond = averageSpeedKmh * 1000 / 3600;
        var seconds = new int[points.Count][];
        var metres = new int[points.Count][];

        for (var from = 0; from < points.Count; from++)
        {
            seconds[from] = new int[points.Count];
            metres[from] = new int[points.Count];
            for (var to = 0; to < points.Count; to++)
            {
                if (from == to) continue;

                var distance = points[from].DistanceMetresTo(points[to]) * circuityFactor;
                metres[from][to] = (int)Math.Round(distance);
                seconds[from][to] = (int)Math.Ceiling(distance / metresPerSecond);
            }
        }

        return Task.FromResult(new TravelMatrix(points, seconds, metres, SourceName));
    }

    public Task<IReadOnlyList<GeoPoint>> GetPathAsync(IReadOnlyList<GeoPoint> waypoints, CancellationToken cancellationToken = default) =>
        Task.FromResult(waypoints);
}
