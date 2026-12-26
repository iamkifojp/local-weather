// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using Planetsmith;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using Verse.Profile;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class AtmosphereTrialSteps
{
    private const int Site = 314338;
    private static float vanillaOffset;
    private static bool devMode;
    private static WeatherDef? before;

    private static Map Map => Find.CurrentMap;

    private static TrialReplay Replay(PickleContext ctx)
    {
        ctx.Require(AtmosphereTrial.Controls(Map, out var replay), "The trial does not control this map.");
        return replay!;
    }

    [Given("a new summer colony at the Beijing twin", TimeoutSeconds = 280)]
    public static async Task Start(PickleContext ctx)
    {
        ctx.Require(ModsConfig.IsActive("mrk.earthlikeplanet"), "The earth30 fixture needs Earth-like planet.");
        devMode = Prefs.DevMode;
        Prefs.DevMode = true;
        StormSwitches.TestsDecide = false;      // the player's own settings, as in real play
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);
        Game? previous = Current.Game;
        var settings = PlanetsmithWorldParameters.Pending;
        LongEventHandler.QueueLongEvent(() =>
        {
            MemoryUtility.ClearAllMapsAndWorld();
            Rand.PushState(5122);
            try
            {
                Current.ProgramState = ProgramState.Entry;
                Current.Game = new Game { InitData = new GameInitData(), Scenario = ScenarioDefOf.Crashlanded.scenario };
                Find.Scenario.PreConfigure();
                Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
                PlanetsmithWorldParameters.Pending = new PlanetsmithWorldSettings
                    { isSeaLevelControlEnabled = true, targetLandFraction = .3f };
                Current.Game.World = WorldGenerator.GenerateWorld(1f, "local-weather-11-dev", OverallRainfall.Normal,
                    OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
                Find.GameInitData.startingTile = new PlanetTile(Site);
                Find.GameInitData.startingSeason = Season.Summer;
                Find.GameInitData.mapSize = 200;
                Find.Scenario.PostIdeoChosen();
                PageUtility.InitGameStart();
            }
            finally
            {
                Rand.PopState();
                PlanetsmithWorldParameters.Pending = settings;
            }
        }, "GeneratingMap", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);
        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, previous) &&
            Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
            Find.CurrentMap != null, 200f);
        await ctx.WaitTicks(2);
        ctx.Require(Map.Tile.tileId == Site, $"Landed on {Map.Tile}.");
        Log.Message($"[T2] Landed at hour {GenTicks.TicksAbs / 2500}, {GenDate.DateFullStringAt(GenTicks.TicksAbs, Find.WorldGrid.LongLatOf(Map.Tile))}");
    }

    [Then("the trial is off, with none of its hooks, until a developer starts it")]
    public static void StartsOff(PickleContext ctx)
    {
        ctx.Assert(!AtmosphereTrial.IsEnabled && !AtmosphereTrialPatches.Installed && StormSwitches.Storms(false),
            "The trial left something on, or 1.1 storms are off.");
        vanillaOffset = GenTemperature.OffsetFromSunCycle(GenTicks.TicksAbs, Map.Tile);
        before = Map.weatherManager.curWeather;
        // Lets T3 open the same colony.
        GameDataSaveLoader.SaveGame("T2 Beijing twin");
        ctx.Require(AtmosphereTrial.TryEnable(Map.Tile, out _), "The trial would not start.");
        ctx.Assert(AtmosphereTrialPatches.Installed && !StormSwitches.Storms(false), "1.1 storms still run beside the trial.");
    }

    /// <summary>Moves the clock to the first later hour with this sign and checks the live map against the export.</summary>
    [When("the trial reaches its next {string} hour")]
    public static void Reach(PickleContext ctx, string sign)
    {
        TrialReplay replay = Replay(ctx);
        int from = GenTicks.TicksAbs / 2500 + 1, hour = from;
        // Daylight, and at least three hours into a wet spell so its overlay has arrived.
        while (hour < TrialReplay.Hours && !Fits(hour))
            hour++;
        ctx.Require(hour < TrialReplay.Hours, $"No later {sign} hour.");
        Find.TickManager.DebugSetTicksGame(GenTicks.TicksGame + hour * 2500 + 1200 - GenTicks.TicksAbs);
        for (int i = 0; i < 62; i++)
            Find.TickManager.DoSingleTick();

        TrialMoment now = replay.HourAt(GenTicks.TicksAbs);
        string expected = now.Phase == TrialPhase.Rain ? "Rain" : now.Phase == TrialPhase.Snow ? now.Mm < 6f ? "SnowGentle" : "SnowHard" : "Clear";
        WeatherManager weather = Map.weatherManager;
        ctx.Assert(weather.curWeather.defName == expected && !AtmosphereTrial.Held && !AtmosphereTrial.Yielding,
            $"Hour {hour} should be {expected}, got {weather.curWeather} held={AtmosphereTrial.Held} yielding={AtmosphereTrial.Yielding}.");
        float season = Map.TileInfo.temperature + GenTemperature.OffsetFromSeasonCycle(GenTicks.TicksAbs, Map.Tile) +
            (float)AccessTools.Method(typeof(GameConditionManager), "AggregateTemperatureOffset").Invoke(Map.gameConditionManager, null)!;
        ctx.Assert(Math.Abs(Map.mapTemperature.OutdoorTemp - season - replay.At(GenTicks.TicksAbs).AnomalyC) < .1f,
            $"Outdoors {Map.mapTemperature.OutdoorTemp:F2} C, season {season:F2}, export {replay.At(GenTicks.TicksAbs).AnomalyC:F2}.");
        // Show the settled weather, not the first moments of its fade.
        weather.lastWeather = weather.curWeather;
        weather.curWeatherAge = 4000;
        Map.skyManager.SkyManagerUpdate();
        Color sky = Map.skyManager.CurSky.colors.sky;
        Log.Message($"[T2] {sign} hour {hour}, {replay.TextOf(now)}, {weather.curWeather}, {Map.mapTemperature.OutdoorTemp:F1} C, " +
            $"wind {now.WindMs:F1} m/s -> {Map.windManager.WindSpeed:F2}, shade {now.Shade:F2}, sky {sky.r:F2} {sky.g:F2} {sky.b:F2}, glow {Map.skyManager.CurSkyGlow:F2}");

        bool Fits(int h)
        {
            TrialMoment m = replay.HourAt(h * 2500L);
            if (sign == "night")
                return m.Sun < -.3f && m.Sign == "clear";
            if (sign == "dusk")
                return m.Sun is > .02f and < .15f && replay.HourAt((h + 1) * 2500L).Sun < m.Sun;
            if (m.Sun < .25f)
                return false;
            if (sign is not ("rain" or "snow"))
                return m.Sign == sign;
            TrialPhase phase = sign == "rain" ? TrialPhase.Rain : TrialPhase.Snow;
            return m.Phase == phase && replay.HourAt((h - 3) * 2500L).Phase == phase;
        }
    }

    [Then("the loaded colony starts with the trial off and can start it again")]
    public static void AfterLoad(PickleContext ctx)
    {
        ctx.Assert(!AtmosphereTrial.IsEnabled && !AtmosphereTrialPatches.Installed && !AtmosphereTrial.Controls(Map, out _) && StormSwitches.Storms(false),
            "The trial survived the load.");
        ctx.Require(AtmosphereTrial.TryEnable(Map.Tile, out _), "The trial would not start in the loaded colony.");
    }

    [Then("a ban on rain holds the shower back and says so")]
    public static void RainBan(PickleContext ctx)
    {
        TrialReplay replay = Replay(ctx);
        ctx.Require(replay.HourAt(GenTicks.TicksAbs + 10).Phase == TrialPhase.Rain, "Needs a wet hour.");
        Map.weatherDecider.DisableRainFor(5);
        Find.TickManager.DoSingleTick();
        string title = AtmosphereTrialHud.Words(Map, replay.TextOf(replay.HourAt(GenTicks.TicksAbs))).Title;
        ctx.Assert(Map.weatherManager.curWeather == WeatherDefOf.Clear && AtmosphereTrial.Held && title == "Rain is being held back",
            $"Got {Map.weatherManager.curWeather}, held={AtmosphereTrial.Held}, '{title}'.");
        for (int i = 0; i < 6; i++)
            Find.TickManager.DoSingleTick();
        ctx.Assert(Map.weatherManager.curWeather.defName == "Rain" && !AtmosphereTrial.Held, "The rain did not come back.");
    }

    [Then("switching the trial off gives the game its weather back")]
    public static void SwitchOff(PickleContext ctx)
    {
        int tick = GenTicks.TicksAbs;
        float trial = GenTemperature.OffsetFromSunCycle(tick, Map.Tile);
        AtmosphereTrial.Disable();
        float swing = TemperatureSwing.ForTile(Map.Tile).Factor;
        float day = GenDate.DayPercent(tick, Find.WorldGrid.LongLatOf(Map.Tile).x);
        float expected = MathF.Cos(MathF.PI * 2f * (day + .32f)) * 7f * swing;
        float actual = GenTemperature.OffsetFromSunCycle(tick, Map.Tile);
        ctx.Assert(!AtmosphereTrialPatches.Installed && StormSwitches.Storms(false) && Math.Abs(actual - expected) < .001f,
            $"Offset {actual}, expected {expected}, was {trial} in the trial and {vanillaOffset} at landing ({before}).");
        FieldInfo duration = AccessTools.Field(typeof(WeatherDecider), "curWeatherDuration");
        ctx.Assert((int)duration.GetValue(Map.weatherDecider)! <= Map.weatherManager.curWeatherAge + 2500,
            "The trial left a long weather timer behind.");
        Prefs.DevMode = devMode;
    }
}
