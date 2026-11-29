namespace HomeToSchool.Persistence;

/// <summary>One stop marked as done, as a database row. The three parts of its key say which stop.</summary>
public sealed class StoredStopTick
{
    public Guid RunId { get; set; }

    public int RouteNumber { get; set; }

    public int StopIndex { get; set; }

    public DateTime DoneAtUtc { get; set; }
}
