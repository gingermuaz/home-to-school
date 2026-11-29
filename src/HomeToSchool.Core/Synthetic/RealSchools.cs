using System.Globalization;
using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Synthetic;

/// <summary>A real special school, as the public GIAS register records it.</summary>
/// <param name="Urn">The school's unique reference number in GIAS.</param>
/// <param name="LowAge">The youngest statutory age it takes, or 0 if not recorded.</param>
/// <param name="HighAge">The oldest statutory age it takes, or 0 if not recorded.</param>
public sealed record RealSchool(string Urn, string Name, string Authority, string Town, string Postcode, GeoPoint Location, int LowAge, int HighAge);

/// <summary>
/// The real special schools of the seven West Midlands boroughs and the three shire counties
/// around them (Staffordshire, Warwickshire, Worcestershire), built from the Department
/// for Education's public register by scripts/schools and embedded in this assembly. Only
/// facts about the schools are held. Everything about the pupils, homes, drivers and prices
/// put around them is made up.
/// </summary>
public static class RealSchools
{
    /// <summary>The area that takes in every authority at once.</summary>
    public const string WholeRegion = "West Midlands";

    /// <summary>Where the schools come from, for anything that shows them.</summary>
    public const string Source = "Get Information about Schools, Department for Education. Contains public sector information licensed under the Open Government Licence v3.0.";

    private const string ResourceName = "Synthetic/Data/west-midlands-special-schools.tsv";

    private static readonly string[] Columns =
        ["Urn", "Name", "Authority", "Town", "Postcode", "Latitude", "Longitude", "LowAge", "HighAge", "Type"];

    private static readonly Lazy<IReadOnlyList<RealSchool>> Embedded = new(LoadEmbedded);

    /// <summary>Every school in the list, sorted by authority and then name. Empty if the list is not built.</summary>
    public static IReadOnlyList<RealSchool> All => Embedded.Value;

    /// <summary>The areas a scenario can be made for: each authority with schools, then the whole region.</summary>
    public static IReadOnlyList<string> Areas =>
        All.Count == 0 ? [] : [.. All.Select(school => school.Authority).Distinct().Order(StringComparer.Ordinal), WholeRegion];

    /// <summary>The schools in an area: one authority, or the whole region.</summary>
    /// <exception cref="ArgumentException">The area is not one of <see cref="Areas"/>.</exception>
    public static IReadOnlyList<RealSchool> In(string area)
    {
        if (!Areas.Contains(area, StringComparer.Ordinal))
        {
            throw new ArgumentException($"'{area}' is not an area with real schools. Choose one of: {string.Join(", ", Areas)}.", nameof(area));
        }

        return area == WholeRegion ? All : All.Where(school => school.Authority == area).ToList();
    }

    /// <summary>Reads the tab-separated list that scripts/schools writes.</summary>
    public static IReadOnlyList<RealSchool> Parse(TextReader reader)
    {
        var header = reader.ReadLine()?.Split('\t');
        if (header is null || !header.SequenceEqual(Columns))
        {
            throw new InvalidDataException($"The schools list does not start with the expected columns: {string.Join(", ", Columns)}.");
        }

        var schools = new List<RealSchool>();
        for (var line = reader.ReadLine(); line is not null; line = reader.ReadLine())
        {
            if (line.Length == 0) continue;

            var cells = line.Split('\t');
            if (cells.Length != Columns.Length)
            {
                throw new InvalidDataException($"A line in the schools list has {cells.Length} cells instead of {Columns.Length}: {line}");
            }

            schools.Add(new RealSchool(
                cells[0],
                cells[1],
                cells[2],
                cells[3],
                cells[4],
                new GeoPoint(double.Parse(cells[5], CultureInfo.InvariantCulture), double.Parse(cells[6], CultureInfo.InvariantCulture)),
                int.TryParse(cells[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out var low) ? low : 0,
                int.TryParse(cells[8], NumberStyles.Integer, CultureInfo.InvariantCulture, out var high) ? high : 0));
        }

        return schools;
    }

    private static IReadOnlyList<RealSchool> LoadEmbedded()
    {
        using var stream = typeof(RealSchools).Assembly.GetManifestResourceStream(ResourceName);
        if (stream is null) return [];

        using var reader = new StreamReader(stream);
        return Parse(reader);
    }
}
