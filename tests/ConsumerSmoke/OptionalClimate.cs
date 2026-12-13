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

[PickleSteps]
public static class ConsumerSteps
{
    [Then("the independent Local Weather binding returns unavailable")]
    public static void CheckMissing(PickleContext ctx) =>
        ctx.Assert(OptionalClimate.AnnualRainfall(PlanetTile.Invalid) == null,
            "An optional consumer should work with Local Weather absent.");

    [Then("the independent Local Weather binding reads a generated tile", TimeoutSeconds = 90)]
    public static void CheckPresent(PickleContext ctx)
    {
        ctx.Require(Find.World == null, "Start from the main menu without a generated world.");
        ctx.Assert(OptionalClimate.AnnualRainfall(PlanetTile.Invalid) == null, "An early query should be unavailable.");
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
            Current.Game = null;
            Game.ClearCaches();
        }
    }
}
