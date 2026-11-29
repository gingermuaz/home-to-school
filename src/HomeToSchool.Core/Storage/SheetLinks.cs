using System.Security.Cryptography;
using System.Text;

namespace HomeToSchool.Core.Storage;

/// <summary>
/// A private link to one route's run sheet. Whoever holds the link's token can open
/// that route's sheet and mark its stops until the link expires, and can do nothing else.
/// </summary>
public sealed record SheetLink(Guid RunId, int RouteNumber, DateTime ExpiresAtUtc);

/// <summary>
/// The secret part of a run sheet link. A token is 24 random bytes written as 32
/// characters that are safe in a web address. Only its hash is ever stored, so the
/// store does not hold anything that would open a sheet.
/// </summary>
public static class SheetTokens
{
    public const int Length = 32;

    public static string New() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)).Replace('+', '-').Replace('/', '_');

    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>Whether the text has the shape of a token. Anything else is turned away before the store is asked.</summary>
    public static bool LooksLikeToken(string? value) =>
        value is { Length: Length } && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
}

/// <summary>Makes run sheet links and opens them.</summary>
public static class SheetAccess
{
    /// <summary>How long a link works for. A school week and a bit, so a link sent on Friday still works on Monday.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(10);

    /// <summary>Makes a link to a route and records it. The token is handed back once and is not kept.</summary>
    public static async Task<(string Token, SheetLink Link)> CreateAsync(IPlanStore store, Guid runId, int routeNumber, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var token = SheetTokens.New();
        var link = new SheetLink(runId, routeNumber, nowUtc + Lifetime);
        await store.AddSheetLinkAsync(SheetTokens.Hash(token), link, cancellationToken);
        return (token, link);
    }

    /// <summary>
    /// The run and route a token opens, or null if the token is not a real one, has
    /// expired, or its run or route has gone. The caller is told nothing about which.
    /// </summary>
    public static async Task<(SavedRun Run, SheetLink Link)?> OpenAsync(IPlanStore store, string? token, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        if (!SheetTokens.LooksLikeToken(token)) return null;

        var link = await store.FindSheetLinkAsync(SheetTokens.Hash(token!), cancellationToken);
        if (link is null || link.ExpiresAtUtc <= nowUtc) return null;

        var run = await store.GetAsync(link.RunId, cancellationToken);
        if (run is null || !RunProgress.HasStop(run, link.RouteNumber, 0)) return null;

        return (run, link);
    }
}
