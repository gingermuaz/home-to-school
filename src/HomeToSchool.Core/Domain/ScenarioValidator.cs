namespace HomeToSchool.Core.Domain;

/// <summary>Checks a scenario is internally consistent before any planning is attempted.</summary>
public static class ScenarioValidator
{
    public const int MaxPupils = 250;

    public const int MaxAbsencesPerPupil = 400;

    public static IReadOnlyList<string> Validate(Scenario? scenario)
    {
        var errors = new List<string>();
        if (scenario is null)
        {
            errors.Add("A scenario is required.");
            return errors;
        }

        if (scenario.Depot is null)
        {
            errors.Add("A depot is required.");
        }
        else if (!IsValid(scenario.Depot.Location))
        {
            errors.Add("The depot location is not a valid coordinate.");
        }

        var schools = scenario.Schools ?? [];
        var pupils = scenario.Pupils ?? [];
        var fleet = scenario.Fleet ?? [];

        if (schools.Count == 0) errors.Add("At least one school is required.");
        if (pupils.Count == 0) errors.Add("At least one pupil is required.");
        if (fleet.Count == 0) errors.Add("At least one vehicle is required.");
        if (pupils.Count > MaxPupils) errors.Add($"At most {MaxPupils} pupils can be planned in one request.");

        if (schools.Any(s => s is null) || pupils.Any(p => p is null) || fleet.Any(v => v is null))
        {
            errors.Add("Schools, pupils and vehicles cannot contain empty entries.");
        }

        // Nothing below is meaningful until the basics are right.
        if (errors.Count > 0) return errors;

        AddDuplicateErrors(errors, "school", schools.Select(s => s.Id));
        AddDuplicateErrors(errors, "pupil", pupils.Select(p => p.Id));
        AddDuplicateErrors(errors, "vehicle", fleet.Select(v => v.Id));

        foreach (var school in schools.Where(s => !IsValid(s.Location)))
        {
            errors.Add($"School {school.Id} does not have a valid coordinate.");
        }

        foreach (var vehicle in fleet)
        {
            if (vehicle.Seats < 0 || vehicle.WheelchairSpaces < 0 || vehicle.Seats + vehicle.WheelchairSpaces == 0)
            {
                errors.Add($"Vehicle {vehicle.Id} has no usable capacity.");
            }

            if (vehicle.DailyFixedCost < 0 || vehicle.CostPerKm < 0)
            {
                errors.Add($"Vehicle {vehicle.Id} has a negative cost.");
            }
        }

        var schoolIds = schools.Select(s => s.Id).ToHashSet();
        foreach (var pupil in pupils)
        {
            if (!IsValid(pupil.Home))
            {
                errors.Add($"Pupil {pupil.Id} does not have a valid home coordinate.");
            }

            if (!schoolIds.Contains(pupil.SchoolId))
            {
                errors.Add($"Pupil {pupil.Id} attends unknown school '{pupil.SchoolId}'.");
            }

            if (pupil.MaxRideMinutes <= 0)
            {
                errors.Add($"Pupil {pupil.Id} must have a positive maximum ride time.");
            }

            var travelDays = pupil.TravelDays ?? [];
            if (travelDays.Any(day => !Enum.IsDefined(day)))
            {
                errors.Add($"Pupil {pupil.Id} has a travel day that is not a day of the week.");
            }
            else if (travelDays.Distinct().Count() != travelDays.Count)
            {
                errors.Add($"Pupil {pupil.Id} lists the same travel day more than once.");
            }

            if ((pupil.Absences?.Count ?? 0) > MaxAbsencesPerPupil)
            {
                errors.Add($"Pupil {pupil.Id} has more than {MaxAbsencesPerPupil} absences.");
            }

            if (fleet.Count > 0 && !fleet.Any(v => v.CanCarry(pupil)))
            {
                errors.Add($"No vehicle in the fleet can carry pupil {pupil.Id}.");
            }
        }

        ValidateDrivers(errors, scenario.Drivers ?? [], fleet);

        return errors;
    }

    private static void ValidateDrivers(List<string> errors, IReadOnlyList<Driver> drivers, IReadOnlyList<Vehicle> fleet)
    {
        if (drivers.Any(d => d is null))
        {
            errors.Add("Drivers cannot contain empty entries.");
            return;
        }

        AddDuplicateErrors(errors, "driver", drivers.Select(d => d.Id));

        foreach (var driver in drivers)
        {
            if (string.IsNullOrWhiteSpace(driver.Id)) errors.Add("A driver has no id.");
            if (string.IsNullOrWhiteSpace(driver.CallSign)) errors.Add($"Driver {driver.Id} has no call sign.");
        }

        AddDuplicateCallSigns(errors, "driver", drivers.Select(d => d.CallSign));
        AddDuplicateCallSigns(errors, "vehicle", fleet.Select(v => v.CallSign));
    }

    private static void AddDuplicateCallSigns(List<string> errors, string kind, IEnumerable<string> callSigns)
    {
        var duplicates = callSigns
            .Where(callSign => !string.IsNullOrWhiteSpace(callSign))
            .GroupBy(callSign => callSign)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();

        if (duplicates.Count > 0)
        {
            errors.Add($"Two {kind}s share a call sign: {string.Join(", ", duplicates)}.");
        }
    }

    private static bool IsValid(GeoPoint point) =>
        point.Latitude is >= -90 and <= 90 && point.Longitude is >= -180 and <= 180
        && !(point.Latitude == 0 && point.Longitude == 0);

    private static void AddDuplicateErrors(List<string> errors, string kind, IEnumerable<string> ids)
    {
        var duplicates = ids.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (duplicates.Count > 0)
        {
            errors.Add($"Duplicate {kind} ids: {string.Join(", ", duplicates)}.");
        }
    }
}
