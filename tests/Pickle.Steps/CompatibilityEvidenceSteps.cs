using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class ReleaseMatrixSteps
{
    private static void MeasureDbhRainOutput(PickleContext ctx, Map map, object settings, FieldInfo irrigationSetting)
    {
        Type storageType = AccessTools.TypeByName("DubsBadHygiene.CompWaterStorage");
        Type hygieneType = AccessTools.TypeByName("DubsBadHygiene.MapComponent_Hygiene");
        MapComponent hygiene = map.components.Single(hygieneType.IsInstanceOfType);
        object grid = AccessTools.Field(hygieneType, "IrrigationGrid").GetValue(hygiene)!;
        MethodInfo readGrid = AccessTools.Method(grid.GetType(), "ValueAtFloat", [typeof(IntVec3)]);
        MethodInfo writeGrid = AccessTools.Method(grid.GetType(), "SetAt");
        MethodInfo cellTick = AccessTools.Method(hygieneType, "DoCellSteadyEffects");
        FieldInfo storedWater = AccessTools.Field(storageType, "WaterStorage");

        IntVec3 ground = map.AllCells.First(c => c.Standable(map) && !c.Roofed(map) &&
            c.GetTerrain(map).fertility > 0f && c.GetThingList(map).Count == 0);
        IntVec3 collectorCell = map.AllCells.First(c => c != ground && c.Standable(map) &&
            !c.Roofed(map) && c.GetThingList(map).Count == 0);
        var collector = (ThingWithComps)GenSpawn.Spawn(ThingMaker.MakeThing(
            ThingDef.Named("WaterButt"), ThingDefOf.WoodLog), collectorCell, map);
        ThingComp storage = collector.AllComps.Single(storageType.IsInstanceOfType);
        int period = (int)AccessTools.Field(storage.props.GetType(), "Tickrate").GetValue(storage.props)!;
        float waterPerRainRate = (float)AccessTools.Field(storage.props.GetType(), "AutoGenRate").GetValue(storage.props)!;

        WeatherManager manager = map.weatherManager;
        var originalWeather = (manager.lastWeather, manager.curWeather, manager.curWeatherAge);
        bool originalSetting = (bool)irrigationSetting.GetValue(settings)!;
        bool originalSeasonal = Settings.SeasonalRain;
        int start = Find.TickManager.TicksGame;
        float originalIrrigation = (float)readGrid.Invoke(grid, [ground])!;
        try
        {
            foreach (bool irrigation in new[] { false, true })
            {
                irrigationSetting.SetValue(settings, irrigation);
                var dry = Sample(WeatherDefOf.Clear, seasonal: true);
                var off = Sample(WeatherDef.Named("Rain"), seasonal: false);
                var on = Sample(WeatherDef.Named("Rain"), seasonal: true);
                ctx.Assert(dry == (0f, 0f, 0f) && off.Rain > 0f && on == off &&
                    Math.Abs(on.Water - on.Rain * waterPerRainRate) < 0.0001f &&
                    (irrigation ? on.Irrigation > 0f : on.Irrigation == 0f),
                    $"DBH irrigation {irrigation}: clear {dry}, rain with seasonal odds off {off}, on {on}.");
                Log.Message($"[Local Weather compat] DBH irrigation={irrigation}: (rain rate, stored water, irrigation) " +
                    $"clear {dry}, rain with seasonal odds off {off}, on {on}.");
            }
        }
        finally
        {
            (manager.lastWeather, manager.curWeather, manager.curWeatherAge) = originalWeather;
            irrigationSetting.SetValue(settings, originalSetting);
            Settings.SeasonalRain = originalSeasonal;
            Find.TickManager.DebugSetTicksGame(start);
            writeGrid.Invoke(grid, [ground, originalIrrigation, true, false, null]);
            collector.Destroy();
        }

        (float Rain, float Water, float Irrigation) Sample(WeatherDef weather, bool seasonal)
        {
            Settings.SeasonalRain = seasonal;
            manager.lastWeather = manager.curWeather = weather;
            manager.curWeatherAge = 4000;
            writeGrid.Invoke(grid, [ground, 0f, true, false, null]);
            storedWater.SetValue(storage, 0f);
            for (int tick = start; tick < start + period; tick++)
            {
                Find.TickManager.DebugSetTicksGame(tick);
                storage.CompTick();
            }
            float rainRate = manager.RainRate;
            cellTick.Invoke(hygiene, [ground, rainRate > 0f]);
            return (rainRate, (float)storedWater.GetValue(storage)!, (float)readGrid.Invoke(grid, [ground])!);
        }
    }

    [Then("Odyssey storm odds stay at the game values")]
    public static void VerifyOdysseyStormOdds(PickleContext ctx)
    {
        Map map = Find.Maps.Single(m => !m.IsPocketMap && m.Tile.Layer.IsRootSurface);
        int start = Find.TickManager.TicksGame;
        try
        {
            Find.TickManager.DebugSetTicksGame(start + 10 * GenDate.TicksPerDay);
            foreach (string name in new[] { "Sandstorm", "Blizzard", "TorrentialRain" })
            {
                WeatherDef storm = WeatherDef.Named(name);
                CheckOdds(storm, positiveFixture: false);
                if (UnpatchedOdds(map.weatherDecider, storm) <= 0f)
                {
                    // Give rare storms a positive biome weight and make the current temperature eligible.
                    // This exercises the hook's positive-odds path as well as the untouched natural zero.
                    var weights = map.Biome.baseWeatherCommonalities;
                    var added = new WeatherCommonalityRecord { weather = storm, commonality = 2f };
                    FloatRange originalRange = storm.temperatureRange;
                    try
                    {
                        weights.Insert(0, added);
                        storm.temperatureRange = new FloatRange(-120f, 120f);
                        CheckOdds(storm, positiveFixture: true);
                    }
                    finally
                    {
                        storm.temperatureRange = originalRange;
                        weights.Remove(added);
                    }
                }
            }
        }
        finally
        {
            Find.TickManager.DebugSetTicksGame(start);
            Find.World.tileTemperatures.ClearCaches();
        }

        void CheckOdds(WeatherDef storm, bool positiveFixture)
        {
            float game = UnpatchedOdds(map.weatherDecider, storm);
            float live = (float)oddsMethod.Invoke(map.weatherDecider, [storm])!;
            ctx.Assert((!positiveFixture || game > 0f) && live == game &&
                LocalWeatherAPI.TryGetModifiers(map, storm, out Modifiers modifiers) &&
                modifiers is { WeatherFactor: 1f, WeatherReason: FactorReason.WeatherNotAdjusted },
                $"Odyssey {storm.defName} on {map.Tile}: game odds {game}, live {live}, controlled positive fixture {positiveFixture}.");
            Log.Message($"[Local Weather compat] Odyssey {storm.defName} on {map.Tile}: game odds {game}, " +
                $"live {live}, controlled positive fixture {positiveFixture}.");
        }
    }
}
