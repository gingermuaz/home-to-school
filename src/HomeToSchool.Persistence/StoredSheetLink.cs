namespace HomeToSchool.Persistence;

/// <summary>A link to one route's run sheet, as a database row, kept under the hash of its token.</summary>
public sealed class StoredSheetLink
{
    public string TokenHash { get; set; } = "";

    public Guid RunId { get; set; }

    public int RouteNumber { get; set; }

    public DateTime ExpiresAtUtc { get; set; }
}
