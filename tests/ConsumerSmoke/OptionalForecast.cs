using System;
using System.IO;
using System.Runtime.CompilerServices;
using PlanetsmithLocalWeather;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace LocalWeatherConsumer;

/// <summary>A sample weather technology add-on: it locks the forecast, then unlocks it. Works without Local Weather.</summary>
internal static class OptionalForecast
{
    internal static bool Researched;
    internal static bool SawLanding;
    internal static string SawTechLevel = "";

    /// <summary>False without Local Weather, or with a version too old to have the hooks.</summary>
    internal static bool Install()
    {
        if (ModLister.GetActiveModWithIdentifier("iamkifojp.planetsmithlocalweather") == null)
            return false;
        try { return InstallV1(); }
        catch (Exception error) when (error is FileNotFoundException or TypeLoadException or MissingMethodException) { return false; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool InstallV1()
    {
        if (LocalWeatherAPI.ApiVersion != 1 || (LocalWeatherAPI.Capabilities.Supported & WeatherCapabilities.InformationAccess) == 0)
            return false;
        LocalWeatherAPI.InformationAccess = request =>
        {
            SawLanding = request.ChoosingSite;
            SawTechLevel = request.PlayerTechLevel.ToString();
            return Researched ? WeatherAccess.Shown : WeatherAccess.Locked("Needs a weather station");
        };
        LocalWeatherAPI.ForecastHours = 24;
        return true;
    }
}

[PickleSteps]
public static class ForecastConsumerSteps
{
    [Then("the sample add-on finds no forecast to lock")]
    public static void Missing(PickleContext ctx) =>
        ctx.Assert(!OptionalForecast.Install(), "The sample add-on should do nothing without Local Weather.");

    [Then("the sample add-on locks the forecast while choosing a site, then unlocks it", TimeoutSeconds = 90)]
    public static void Lock(PickleContext ctx)
    {
        Game? previous = Current.Game;
        Rand.PushState(5122);
        try
        {
            Current.Game = new Game
            {
                InitData = new GameInitData(),
                Scenario = DefDatabase<ScenarioDef>.GetNamed("LostTribe").scenario,
                storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Rough),
            };
            Find.Scenario.PreConfigure();
            Current.Game.World = WorldGenerator.GenerateWorld(0.3f, "local-weather-consumer", OverallRainfall.Normal,
                OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
            PlanetTile tile = new(4000);
            for (int i = 4000; Find.WorldGrid[tile].WaterCovered; i++) tile = new(i);
            bool before = LocalWeatherAPI.TryGetStormClimate(tile, out StormClimateSample storms);
            ctx.Assert(before && storms.HasTemperatureOffsets, "The storm climate should be known before landing.");
            ctx.Require(OptionalForecast.Install(), "The sample add-on should bind.");
            foreach (WeatherSection section in Enum.GetValues<WeatherSection>())
                ctx.Assert(LocalWeatherAPI.GetInformationAccess(tile, section) is
                    { Kind: WeatherAccessKind.Locked, Reason: "Needs a weather station" }, $"{section} should be locked with the reason.");
            ctx.Assert(OptionalForecast.SawLanding && OptionalForecast.SawTechLevel == "Neolithic",
                $"The rule should know a tribal player is choosing a site, got {OptionalForecast.SawLanding}, {OptionalForecast.SawTechLevel}.");
            ctx.Assert(LocalWeatherAPI.TryGetStormClimate(tile, out StormClimateSample locked) && locked == storms,
                "Locking changes what is shown, never an API result.");
            OptionalForecast.Researched = true;
            ctx.Assert(LocalWeatherAPI.GetInformationAccess(tile, WeatherSection.Climograph).Kind == WeatherAccessKind.Shown && LocalWeatherAPI.ForecastHours == 24,
                "Research should unlock the forecast.");
        }
        finally
        {
            OptionalForecast.Researched = false;
            LocalWeatherAPI.InformationAccess = null;
            LocalWeatherAPI.ForecastHours = 6;
            Find.World?.Dispose();
            Current.Game = previous;
            Rand.PopState();
            Game.ClearCaches();
        }
    }
}
