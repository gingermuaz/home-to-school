using System.Globalization;
using System.Text.Json;
using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Travel;

/// <summary>
/// Real road times and distances from an OSRM server (https://project-osrm.org).
/// Uses the "table" service for the matrix and the "route" service for map lines.
/// The HttpClient must have its BaseAddress set to the OSRM server.
/// </summary>
public sealed class OsrmRoadNetwork(HttpClient http) : IRoadNetwork
{
    public const string SourceName = "OSRM";

    // Used where OSRM cannot find a route between two points, so the planner never chooses that leg.
    private const int Unreachable = 24 * 60 * 60;

    public string Name => SourceName;

    public async Task<TravelMatrix> GetMatrixAsync(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken = default)
    {
        var url = $"table/v1/driving/{FormatCoordinates(points)}?annotations=duration,distance";
        using var document = await GetAsync(url, cancellationToken);

        var durations = document.RootElement.GetProperty("durations");
        var distances = document.RootElement.GetProperty("distances");

        var seconds = new int[points.Count][];
        var metres = new int[points.Count][];
        for (var from = 0; from < points.Count; from++)
        {
            seconds[from] = new int[points.Count];
            metres[from] = new int[points.Count];
            for (var to = 0; to < points.Count; to++)
            {
                if (from == to) continue;

                var duration = durations[from][to];
                var distance = distances[from][to];
                var reachable = duration.ValueKind == JsonValueKind.Number && distance.ValueKind == JsonValueKind.Number;

                seconds[from][to] = reachable ? (int)Math.Ceiling(duration.GetDouble()) : Unreachable;
                metres[from][to] = reachable ? (int)Math.Round(distance.GetDouble()) : Unreachable * 10;
            }
        }

        return new TravelMatrix(points, seconds, metres, SourceName);
    }

    public async Task<IReadOnlyList<GeoPoint>> GetPathAsync(IReadOnlyList<GeoPoint> waypoints, CancellationToken cancellationToken = default)
    {
        if (waypoints.Count < 2) return waypoints;

        var url = $"route/v1/driving/{FormatCoordinates(waypoints)}?overview=full&geometries=geojson";
        using var document = await GetAsync(url, cancellationToken);

        var coordinates = document.RootElement.GetProperty("routes")[0].GetProperty("geometry").GetProperty("coordinates");
        var path = new List<GeoPoint>(coordinates.GetArrayLength());
        foreach (var coordinate in coordinates.EnumerateArray())
        {
            // GeoJSON order is longitude, latitude.
            path.Add(new GeoPoint(coordinate[1].GetDouble(), coordinate[0].GetDouble()));
        }

        return path;
    }

    private async Task<JsonDocument> GetAsync(string url, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        var code = document.RootElement.TryGetProperty("code", out var codeElement) ? codeElement.GetString() : null;
        if (code != "Ok")
        {
            document.Dispose();
            throw new HttpRequestException($"OSRM returned '{code ?? "no code"}'.");
        }

        return document;
    }

    private static string FormatCoordinates(IReadOnlyList<GeoPoint> points) =>
        string.Join(';', points.Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Longitude:F6},{p.Latitude:F6}")));
}
