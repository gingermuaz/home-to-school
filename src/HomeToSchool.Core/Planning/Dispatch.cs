using HomeToSchool.Core.Compliance;
using HomeToSchool.Core.Domain;

namespace HomeToSchool.Core.Planning;

/// <summary>
/// The link between a vehicle and the driver on its call sign, and the rule that follows:
/// a vehicle can only be sent out if a driver is on its call sign and, for the day in
/// question, that driver's own checks are in date. This mirrors how a dispatch system
/// will not give a booking to a call sign with no valid driver assigned to it.
/// </summary>
public static class Dispatch
{
    /// <summary>Whether the scenario models drivers at all. With none, the call-sign rule is off.</summary>
    public static bool UsesDrivers(Scenario scenario) => scenario.Drivers.Count > 0;

    /// <summary>The driver on a vehicle's call sign, or null. Call signs are unique, so there is at most one.</summary>
    public static Driver? DriverFor(Scenario scenario, Vehicle vehicle) =>
        string.IsNullOrEmpty(vehicle.CallSign) ? null : scenario.Drivers.FirstOrDefault(driver => driver.CallSign == vehicle.CallSign);

    /// <summary>
    /// Whether a vehicle can be sent out. With no drivers in the scenario, every vehicle can.
    /// Otherwise it needs a driver on its call sign, and when a date is given that driver's
    /// checks must be in date on it.
    /// </summary>
    public static bool IsDispatchable(Scenario scenario, Vehicle vehicle, DateOnly? on)
    {
        if (!UsesDrivers(scenario)) return true;

        var driver = DriverFor(scenario, vehicle);
        if (driver is null) return false;

        return on is not DateOnly date || ComplianceEvaluator.IsUsableOn(driver, date);
    }
}
