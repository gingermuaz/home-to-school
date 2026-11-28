using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Travel;

/// <summary>Answers "how long and how far is it to drive between these points?".</summary>
public interface IRoadNetwork
{
    string Name { get; }

    Task<TravelMatrix> GetMatrixAsync(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken = default);

    /// <summary>The line to draw on a map for a drive through the waypoints in order.</summary>
    Task<IReadOnlyList<GeoPoint>> GetPathAsync(IReadOnlyList<GeoPoint> waypoints, CancellationToken cancellationToken = default);
}
