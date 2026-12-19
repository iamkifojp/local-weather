using RimWorks.Pickle;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>
/// Storms are on by default since Task 11i-1. Each older scenario measures one feature, so its own switches decide,
/// as they did before. Scenarios about the settings themselves hand control back with a step.
/// </summary>
[PickleSteps]
public static class StormSwitchHooks
{
    [BeforeScenario(null)]
    public static void LetTestsDecide() => StormSwitches.TestsDecide = true;
}
