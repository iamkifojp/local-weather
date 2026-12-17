using RimWorks.Pickle;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Tests pin regional wind with an unsaved override. Clear it after every scenario, so the next one reads the settings.</summary>
[PickleSteps]
public static class WindOverrideHooks
{
    [AfterScenario]
    public static void ClearWindOverride() => TileWindFactor.ClearOverride();
}
