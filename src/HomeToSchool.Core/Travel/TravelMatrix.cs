using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Travel;

/// <summary>Driving time and distance between every pair of points in a list.</summary>
public sealed class TravelMatrix
{
    private readonly int[][] _seconds;
    private readonly int[][] _metres;

    public TravelMatrix(IReadOnlyList<GeoPoint> points, int[][] seconds, int[][] metres, string source)
    {
        if (seconds.Length != points.Count || metres.Length != points.Count
            || seconds.Any(row => row.Length != points.Count) || metres.Any(row => row.Length != points.Count))
        {
            throw new ArgumentException("The matrix must be square and match the number of points.");
        }

        Points = points;
        _seconds = seconds;
        _metres = metres;
        Source = source;
    }

    public IReadOnlyList<GeoPoint> Points { get; }

    /// <summary>Where the figures came from, for example "OSRM" or "straight-line estimate".</summary>
    public string Source { get; }

    public int Size => Points.Count;

    public int Seconds(int from, int to) => _seconds[from][to];

    public int Metres(int from, int to) => _metres[from][to];
}
