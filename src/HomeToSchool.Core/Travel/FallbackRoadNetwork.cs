using System.Text.Json;
using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Travel;

/// <summary>
/// Tries the primary network and falls back to the secondary one if the primary
/// is unreachable or returns something unusable. The returned matrix says which
/// one supplied the figures, so the caller can tell the user.
/// </summary>
public sealed class FallbackRoadNetwork(IRoadNetwork primary, IRoadNetwork fallback) : IRoadNetwork
{
    public string Name => primary.Name;

    public async Task<TravelMatrix> GetMatrixAsync(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken = default)
    {
        try
        {
            return await primary.GetMatrixAsync(points, cancellationToken);
        }
        catch (Exception ex) when (IsNetworkFailure(ex, cancellationToken))
        {
            return await fallback.GetMatrixAsync(points, cancellationToken);
        }
    }

    public async Task<IReadOnlyList<GeoPoint>> GetPathAsync(IReadOnlyList<GeoPoint> waypoints, CancellationToken cancellationToken = default)
    {
        try
        {
            return await primary.GetPathAsync(waypoints, cancellationToken);
        }
        catch (Exception ex) when (IsNetworkFailure(ex, cancellationToken))
        {
            return await fallback.GetPathAsync(waypoints, cancellationToken);
        }
    }

    private static bool IsNetworkFailure(Exception ex, CancellationToken cancellationToken) =>
        ex is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException
        || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested);
}
