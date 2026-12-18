using System;
using System.IO;
using System.Runtime.CompilerServices;
using PlanetsmithLocalWeather;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace LocalWeatherConsumer;

internal static class OptionalClimate
{
    private static readonly Func<PlanetTile, float?>? annualRainfall = Bind();

    internal static float? AnnualRainfall(PlanetTile tile) => annualRainfall?.Invoke(tile);

    private static Func<PlanetTile, float?>? Bind()
    {
        if (ModLister.GetActiveModWithIdentifier("iamkifojp.planetsmithlocalweather") == null)
            return null;

        try
        {
            return BindV1();
        }
        catch (Exception error) when (error is FileNotFoundException or TypeLoadException or MissingMethodException)
        {
            return null;
        }
    }

    // Keep optional assembly types out of signatures and out of the caller's JIT path when the mod is absent.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Func<PlanetTile, float?>? BindV1() => LocalWeatherAPI.ApiVersion == 1 ? ReadV1 : null;

    private static float? ReadV1(PlanetTile tile) =>
        LocalWeatherAPI.TryGetTileClimate(tile, out TileClimate climate) && climate.Has(ClimateFields.AnnualRainfall)
            ? climate.AnnualRainfallMm : null;
}

internal static class OptionalWind
{
    private static readonly Func<bool>? hasWindCap = BindCapability();
    private static readonly Func<Map?, float?>? readFactor = BindFactor();

    internal static bool HasWindCapability() => hasWindCap?.Invoke() ?? false;
    internal static float? ReadFactor(Map? map) => readFactor?.Invoke(map);

    private static Func<bool>? BindCapability()
    {
        if (ModLister.GetActiveModWithIdentifier("iamkifojp.planetsmithlocalweather") == null)
            return null;
        try { return BindCapabilityV1(); }
        catch (Exception error) when (error is FileNotFoundException or TypeLoadException or MissingMethodException) { return null; }
    }

    private static Func<Map?, float?>? BindFactor()
    {
        if (ModLister.GetActiveModWithIdentifier("iamkifojp.planetsmithlocalweather") == null)
            return null;
        try { return BindFactorV1(); }
        catch (Exception error) when (error is FileNotFoundException or TypeLoadException or MissingMethodException) { return null; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Func<bool>? BindCapabilityV1() =>
        LocalWeatherAPI.ApiVersion == 1
            ? () => (LocalWeatherAPI.Capabilities.Supported & (WeatherCapabilities.Wind | WeatherCapabilities.RegionalWind)) ==
                    (WeatherCapabilities.Wind | WeatherCapabilities.RegionalWind)
            : null;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Func<Map?, float?>? BindFactorV1() =>
        LocalWeatherAPI.ApiVersion == 1 ? ReadV1 : null;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float? ReadV1(Map? map) =>
        LocalWeatherAPI.TryGetWind(map, out WindSample sample) ? sample.RegionalFactor : null;
}

[PickleSteps]
public static class ConsumerSteps
{
    [Then("the independent Local Weather binding returns unavailable")]
    public static void CheckMissing(PickleContext ctx)
    {
        ctx.Assert(OptionalClimate.AnnualRainfall(PlanetTile.Invalid) == null,
            "An optional consumer should work with Local Weather absent.");
        ctx.Assert(!OptionalWind.HasWindCapability() && OptionalWind.ReadFactor(null) == null,
            "Optional wind binding should degrade cleanly when Local Weather is absent.");
    }

    [Then("the independent Local Weather binding reads a generated tile", TimeoutSeconds = 90)]
    public static void CheckPresent(PickleContext ctx)
    {
        ctx.Require(Find.World == null, "Start from the main menu without a generated world.");
        ctx.Assert(OptionalClimate.AnnualRainfall(PlanetTile.Invalid) == null, "An early query should be unavailable.");
        ctx.Assert(OptionalWind.HasWindCapability() && OptionalWind.ReadFactor(null) == null,
            "v1 consumer should see Wind capabilities and null for a null map.");
        Game? previous = Current.Game;
        Rand.PushState(5122);
        try
        {
            Current.Game = new Game
            {
                InitData = new GameInitData(),
                Scenario = ScenarioDefOf.Crashlanded.scenario,
                storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Rough),
            };
            Find.Scenario.PreConfigure();
            Current.Game.World = WorldGenerator.GenerateWorld(0.3f, "local-weather-consumer", OverallRainfall.Normal,
                OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
            ctx.Assert(Find.CurrentMap == null, "The geographic query should work without a colony.");
            PlanetTile tile = new(4000);
            float? rainfall = OptionalClimate.AnnualRainfall(tile);
            ctx.Assert(rainfall == Find.WorldGrid[tile].rainfall, $"Consumer read {rainfall}, expected {Find.WorldGrid[tile].rainfall} mm/year.");
        }
        finally
        {
            Find.World?.Dispose();
            Current.Game = previous;
            Rand.PopState();
            Game.ClearCaches();
        }
    }
}
