using System.Linq;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class StartupSteps
{
    [Then("RimWorld created a Local Weather mod instance")]
    public static void LocalWeatherModWasCreated(PickleContext ctx)
    {
        int count = LoadedModManager.ModHandles.Count(mod =>
            mod.Content?.PackageId == "iamkifojp.planetsmithlocalweather");
        ctx.Assert(count == 1, $"Expected one Local Weather mod instance, found {count}.");
    }
}
