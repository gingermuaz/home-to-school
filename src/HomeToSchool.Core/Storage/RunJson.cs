using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeToSchool.Core.Storage;

/// <summary>
/// Turns a run's scenario, options and result into JSON for storage, and back.
/// It lives here, away from any database, so the round trip can be tested on its own.
/// </summary>
public static class RunJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, Options)
        ?? throw new InvalidOperationException($"The stored JSON for {typeof(T).Name} was empty.");
}
