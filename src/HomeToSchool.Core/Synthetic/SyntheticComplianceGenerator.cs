using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Synthetic;

/// <summary>
/// Attaches made-up compliance checks to vehicles, and builds a standalone sample
/// fleet for the compliance view. Nothing here is real. The spread is deliberate:
/// most checks are well in date, a few are close to lapsing, and a handful have
/// lapsed or were never recorded, so the dashboard has something worth showing.
/// </summary>
public static class SyntheticComplianceGenerator
{
    private static readonly (string Name, int Seats, int WheelchairSpaces, decimal DayRate, decimal PerKm)[] VehicleTypes =
    [
        ("Saloon taxi", 4, 0, 95m, 0.50m),
        ("People carrier", 6, 0, 120m, 0.60m),
        ("Wheelchair-accessible vehicle", 3, 1, 140m, 0.65m),
        ("Accessible minibus", 10, 2, 210m, 0.90m),
    ];

    private const decimal PassengerAssistantDayRate = 70m;

    /// <summary>A fleet of distinct vehicles, each with its own compliance checks.</summary>
    public static IReadOnlyList<Vehicle> Fleet(int vehicleCount, int seed, DateOnly? anchor = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(vehicleCount, 1);

        var random = new Random(seed);
        var today = anchor ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var fleet = new List<Vehicle>(vehicleCount);

        for (var i = 0; i < vehicleCount; i++)
        {
            var type = VehicleTypes[i % VehicleTypes.Length];
            var hasAssistant = i % 3 == 0; // roughly a third are crewed with an assistant

            var vehicle = new Vehicle(
                $"FLEET-{i + 1:00}",
                type.Name,
                hasAssistant ? type.Seats - 1 : type.Seats,
                type.WheelchairSpaces,
                hasAssistant,
                type.DayRate + (hasAssistant ? PassengerAssistantDayRate : 0),
                type.PerKm);

            fleet.Add(WithSyntheticCompliance(vehicle, random, today));
        }

        return fleet;
    }

    /// <summary>
    /// Returns the vehicle with a realistic set of compliance checks attached. Most
    /// vehicles are fully in date; each has at most one problem, so a fleet looks like
    /// a real one that is mostly compliant with a few things needing attention.
    /// </summary>
    public static Vehicle WithSyntheticCompliance(Vehicle vehicle, Random random, DateOnly anchor)
    {
        var required = ComplianceKinds.RequiredFor(vehicle).ToList();

        // Every required check starts well in date.
        var expiry = required.ToDictionary(kind => kind, _ => anchor.AddDays(random.Next(60, 365)));

        // Then the vehicle gets at most one problem on one of its checks.
        var affected = required[random.Next(required.Count)];
        var roll = random.NextDouble();
        if (roll < 0.15)
        {
            expiry[affected] = anchor.AddDays(-random.Next(1, 120)); // lapsed
        }
        else if (roll < 0.33)
        {
            expiry[affected] = anchor.AddDays(random.Next(0, 30)); // lapsing soon
        }
        else if (roll < 0.43)
        {
            expiry.Remove(affected); // not recorded
        }

        // Emit in the canonical check order, so the data is stable whatever was changed.
        var checks = required.Where(expiry.ContainsKey).Select(kind => new ComplianceCheck(kind, expiry[kind])).ToList();
        return vehicle with { Compliance = checks };
    }
}
