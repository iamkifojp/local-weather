using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class WildAnimalTemperatureSteps
{
    private static float outdoor;

    private static void ForceOutdoor(ref float __result) => __result = outdoor;

    [Then("I check wildlife selection in safe and dangerous temperatures", TimeoutSeconds = 300)]
    public static async Task CheckSelection(PickleContext ctx)
    {
        ctx.Require(WildAnimalTemperaturePatch.IsActive && LocalWeatherMod.Settings.WildlifeTemperature,
            "Expected the wildlife filter to default on.");
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed,
            StormFixtureBaseline.DevWorldCoverage, StormFixtureBaseline.DevSites[0].TileId);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        Map map = Find.CurrentMap;
        var spawner = map.wildAnimalSpawner;
        var temperature = map.mapTemperature;
        var cell = map.Center;
        var candidates = map.BiomeAt(cell).AllWildAnimals
            .Where(k => temperature.SeasonAcceptableFor(k.race) && map.BiomeAt(cell).CommonalityOfAnimal(k) > 0)
            .ToArray();
        ctx.Require(candidates.Length > 0, "Expected a seasonally suitable species.");
        var kind = candidates[0];
        var safe = GenTemperature.SafeTemperatureRange(kind.race);
        var weight = AccessTools.DeclaredMethod(typeof(WildAnimalSpawner), "CommonalityOfAnimalNow");
        float Weight() => (float)weight.Invoke(spawner, [kind, cell])!;
        const string id = "iamkifojp.planetsmithlocalweather.tests.wildlife";
        var harmony = new Harmony(id);
        var settings = LocalWeatherMod.Settings;
        bool daily = settings.DailyTemperature;
        var preset = settings.Preset;
        ctx.Require(preset == WeatherPreset.Balanced, "Expected the Balanced test profile.");
        outdoor = temperature.SeasonalTemp;
        try
        {
            harmony.Patch(AccessTools.PropertyGetter(typeof(MapTemperature), nameof(MapTemperature.OutdoorTemp)),
                postfix: new HarmonyMethod(typeof(WildAnimalTemperatureSteps), nameof(ForceOutdoor)));
            float normal = Weight();
            ctx.Require(normal > 0, $"Expected positive weight for {kind}.");
            outdoor = safe.max;
            ctx.Assert(Weight() == normal, "Safe upper boundary must preserve the original weight.");
            outdoor = safe.min;
            ctx.Assert(Weight() == normal, "Safe lower boundary must preserve the original weight.");
            outdoor = safe.min - 1f;
            ctx.Assert(Weight() == 0f, "Unsafe cold left a positive weight.");
            outdoor = safe.max + 1f;
            ctx.Assert(Weight() == 0f, "Unsafe heat left a positive weight.");
            settings.DailyTemperature = false;
            ctx.Assert(Weight() == 0f, "Disabling daily swings also disabled wildlife screening.");
            settings.WildlifeTemperature = false;
            ctx.Assert(Weight() == normal, "Wildlife opt-out changed vanilla weight.");
            settings.ApplyPreset(WeatherPreset.ApiOnly);
            ctx.Assert(!settings.WildlifeTemperature, "Preset overwrote wildlife preference.");
            settings.WildlifeTemperature = true;
            ctx.Assert(Weight() == normal, "API-only changed vanilla weight.");
            settings.ApplyPreset(preset);
            outdoor = map.BiomeAt(cell).AllWildAnimals.Max(k => GenTemperature.SafeTemperatureRange(k.race).max) + 1f;
            ctx.Assert(!spawner.SpawnRandomWildAnimalAt(cell, false), "Map generation selected an unsafe kind.");
            ctx.Assert(!spawner.SpawnRandomWildAnimalAt(cell, true), "Periodic entry selected an unsafe kind.");
            ctx.Assert(spawner.SpawnRandomWildAnimalAt(cell, false, kind), "Explicit animal kind was blocked.");
            outdoor = temperature.SeasonalTemp;
            ctx.Assert(spawner.SpawnRandomWildAnimalAt(cell, false), "No wildlife returned in safe conditions.");
            ctx.Assert(WildAnimalTemperaturePatch.IsActive, "Wildlife hook disabled during selection.");
            Log.Message($"[Wildlife] {kind} on {map.Tile}, safe {safe.min} to {safe.max} C, vanilla weight {normal}.");
        }
        finally
        {
            settings.ApplyPreset(preset);
            settings.DailyTemperature = daily;
            settings.WildlifeTemperature = true;
            harmony.UnpatchAll(id);
        }
    }
}
