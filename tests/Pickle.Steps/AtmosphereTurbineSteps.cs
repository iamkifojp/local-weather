// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>4F review verification: live turbine transpiler, settings migration, placement banner, and 1.2 Wind card.</summary>
[PickleSteps]
public static class AtmosphereTurbineSteps
{
    private const int Twin = 314338, YearHours = 1440;
    private const string ShotDir = ".local/atmosphere/4f/verify";

    private static readonly FieldInfo NoiseField = AccessTools.DeclaredField(typeof(TurbineWindInput), "noise");
    private static readonly FieldInfo FactorField = AccessTools.DeclaredField(typeof(TurbineWindInput), "factor");
    private static readonly FieldInfo OffsetField = AccessTools.DeclaredField(typeof(TurbineWindInput), "offset");
    private static readonly FieldInfo InputsField = AccessTools.DeclaredField(typeof(TurbineWindInput), "inputs");
    private static readonly FieldInfo WindPreviewField = AccessTools.DeclaredField(typeof(WeatherTab), "windPreview");

    private static Map TwinMap(PickleContext ctx)
    {
        Map? map = Find.Maps.Find(m => m.Tile.tileId == Twin && !m.IsPocketMap);
        ctx.Require(map != null, $"No colony at {Twin}.");
        return map!;
    }

    private static void ClearWindPlants(Map map, IntVec3 pos, Rot4 rot, ThingDef def)
    {
        foreach (IntVec3 cell in WindTurbineUtility.CalculateWindCells(pos, rot, def.size))
            foreach (Plant plant in cell.GetThingList(map).OfType<Plant>().ToArray())
                plant.Destroy();
        foreach (IntVec3 cell in GenAdj.OccupiedRect(pos, rot, def.size))
            foreach (Plant plant in cell.GetThingList(map).OfType<Plant>().ToArray())
                plant.Destroy();
    }

    private static ThingWithComps SpawnTurbine(Map map, IntVec3 pos, Rot4 rot, ThingDef def)
    {
        ClearWindPlants(map, pos, rot, def);
        ThingWithComps thing = (ThingWithComps)ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
        thing.SetFactionDirect(Faction.OfPlayer);
        return (ThingWithComps)GenSpawn.Spawn(thing, pos, map, rot);
    }

    private static float ExpectedWatts(Map map, WeatherSource source, TurbineMode speed, TurbineMode direction, bool horizontal, int tick)
    {
        var table = (System.Runtime.CompilerServices.ConditionalWeakTable<Map, TurbineWindInput>)InputsField.GetValue(null)!;
        if (!table.TryGetValue(map, out TurbineWindInput? input))
            throw new InvalidOperationException("TurbineWindInput has no captured map wind sample.");
        float noise = (float)NoiseField.GetValue(input)!;
        float factor = (float)FactorField.GetValue(input)!;
        float offset = (float)OffsetField.GetValue(input)!;
        float condition = 0f;
        var list = new System.Collections.Generic.List<GameCondition>();
        map.gameConditionManager.GetAllGameConditionsAffectingMap(map, list);
        foreach (GameCondition c in list)
            condition = Math.Max(condition, c.MinWindSpeed());
        float artificial = 0f;
        foreach (Thing t in map.listerThings.ThingsInGroup(ThingRequestGroup.WindSource))
            artificial = Math.Max(artificial, t.TryGetComp<CompWindSource>().wind);
        float native = Math.Max(artificial, TurbinePower.NativeWind(noise, factor, Math.Max(offset, condition)));
        if (speed == TurbineMode.Vanilla && direction == TurbineMode.Vanilla)
            return 2300f * Math.Min(native, 1.5f);
        WeatherMoment local = source.At(tick);
        float wind = TurbinePower.Speed(speed, native, local.LocalMs, Math.Max(condition, artificial));
        return 2300f * TurbinePower.Output(direction, wind, local.LocalFrom, horizontal);
    }

    /// <summary>Steps up to 260 ticks until the turbine power output refreshes, returning outputs at that exact tick.</summary>
    private static (float NorthW, float EastW, float ExpNorthW, float ExpEastW) MeasureRefresh(
        Map map, WeatherSource source, CompPowerPlantWind north, CompPowerPlantWind east,
        TurbineMode speed, TurbineMode direction)
    {
        LocalWeatherMod.Settings.TurbineSpeed = speed;
        LocalWeatherMod.Settings.TurbineDirection = direction;
        // Prefer catching an exact refresh via CompPowerPlantWind's private timer when present.
        FieldInfo? timerField = AccessTools.DeclaredField(typeof(CompPowerPlantWind), "ticksSinceWeatherUpdate")
            ?? AccessTools.DeclaredField(typeof(CompPowerPlantWind), "ticksSincePowerUpdate");
        if (timerField != null)
        {
            // Force both turbines to refresh on the next update cycle together.
            timerField.SetValue(north, 249);
            timerField.SetValue(east, 249);
            Find.TickManager.DoSingleTick();
            Find.TickManager.DoSingleTick();
        }
        else
        {
            // Fallback: advance through one full 250-tick refresh cycle.
            for (int i = 0; i < 252; i++)
                Find.TickManager.DoSingleTick();
        }
        int tick = GenTicks.TicksAbs;
        return (north.PowerOutput, east.PowerOutput,
            ExpectedWatts(map, source, speed, direction, false, tick),
            ExpectedWatts(map, source, speed, direction, true, tick));
    }

    [Then("live turbines follow speed and direction settings on both cardinal axes")]
    public static void VerifyLiveTurbines(PickleContext ctx)
    {
        Map map = TwinMap(ctx);
        ctx.Require(AtmosphereColonies.Controls(map, out WeatherSource? source), "The new weather does not control the Beijing twin.");
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;

        // Find a daytime hour with moderate wind (>= 3.0 m/s) strongly aligned with either N-S or E-W (within 25 deg).
        int minHour = (int)((GenTicks.TicksAbs - GenTicks.TicksGame) / 2500) + 2;
        int chosenHour = -1;
        bool favorsHorizontal = false;
        for (int h = minHour; h < YearHours - 2; h++)
        {
            WeatherMoment m = source!.HourAt(h * 2500L);
            if (!float.IsFinite(m.LocalFrom) || m.LocalMs < 3.0f || m.LocalMs > 7.0f || m.InTyphoon)
                continue;
            float angleNS = MathF.Abs(MathF.IEEERemainder(m.LocalFrom, 180f));
            float angleEW = MathF.Abs(MathF.IEEERemainder(m.LocalFrom - 90f, 180f));
            if (angleNS <= 25f || angleEW <= 25f)
            {
                chosenHour = h;
                favorsHorizontal = angleEW <= 25f;
                break;
            }
        }
        ctx.Require(chosenHour > 0, "No suitable directional wind hour found in year 0 at the Beijing twin.");

        int nextGame = GenTicks.TicksGame + chosenHour * 2500 + 1200 - GenTicks.TicksAbs;
        Find.TickManager.DebugSetTicksGame(nextGame);
        Find.World.tileTemperatures.ClearCaches();
        Find.TickManager.DoSingleTick();
        Find.TickManager.DoSingleTick();

        WeatherMoment atHour = source!.At(GenTicks.TicksAbs);
        Log.Message($"[4F-Verify] Hour {chosenHour}: LocalMs={atHour.LocalMs:F2} m/s, LocalFrom={atHour.LocalFrom:F1}°, favorsEW={favorsHorizontal}");

        ThingDef turbineDef = DefDatabase<ThingDef>.GetNamed("WindTurbine");
        // Find two open, flat, unroofed spots separated enough that wind corridors never overlap.
        IntVec3 basePos = GenRadial.RadialCellsAround(map.Center, 75, true).First(c =>
            c.x + 24 < map.Size.x && c.z + 24 < map.Size.z &&
            CellRect.CenteredOn(c, 10, 10).All(x => !x.Roofed(map) && x.GetEdifice(map) == null &&
                x.GetTerrain(map).affordances.Contains(TerrainAffordanceDefOf.Heavy)) &&
            CellRect.CenteredOn(c + new IntVec3(18, 0, 18), 10, 10).All(x => !x.Roofed(map) && x.GetEdifice(map) == null &&
                x.GetTerrain(map).affordances.Contains(TerrainAffordanceDefOf.Heavy)));

        ThingWithComps northThing = SpawnTurbine(map, basePos, Rot4.North, turbineDef);
        ThingWithComps eastThing = SpawnTurbine(map, basePos + new IntVec3(18, 0, 18), Rot4.East, turbineDef);
        var north = northThing.GetComp<CompPowerPlantWind>();
        var east = eastThing.GetComp<CompPowerPlantWind>();
        ctx.Require(!north.parent.GetComp<CompBreakdownable>().BrokenDown && !east.parent.GetComp<CompBreakdownable>().BrokenDown,
            "Spawned test turbine started broken down.");

        // 1. (Vanilla, Vanilla): both axes should match each other and native wind output.
        var vv = MeasureRefresh(map, source, north, east, TurbineMode.Vanilla, TurbineMode.Vanilla);
        Log.Message($"[4F-Verify] Vanilla/Vanilla: N={vv.NorthW:F1}W (exp {vv.ExpNorthW:F1}), E={vv.EastW:F1}W (exp {vv.ExpEastW:F1})");
        ctx.Assert(Math.Abs(vv.NorthW - vv.EastW) <= 5f, $"Vanilla/Vanilla axes diverged: N={vv.NorthW:F1}, E={vv.EastW:F1}");
        ctx.Assert(Math.Abs(vv.NorthW - vv.ExpNorthW) <= 50f, $"Vanilla/Vanilla N mismatch: {vv.NorthW:F1} vs {vv.ExpNorthW:F1}");
        ctx.Assert(Math.Abs(vv.EastW - vv.ExpEastW) <= 50f, $"Vanilla/Vanilla E mismatch: {vv.EastW:F1} vs {vv.ExpEastW:F1}");

        // 2. (Vanilla, Balanced): aligned turbine beats crosswind turbine.
        var vb = MeasureRefresh(map, source, north, east, TurbineMode.Vanilla, TurbineMode.Balanced);
        Log.Message($"[4F-Verify] Vanilla/Balanced: N={vb.NorthW:F1}W (exp {vb.ExpNorthW:F1}), E={vb.EastW:F1}W (exp {vb.ExpEastW:F1})");
        float vbAligned = favorsHorizontal ? vb.EastW : vb.NorthW;
        float vbCross = favorsHorizontal ? vb.NorthW : vb.EastW;
        ctx.Assert(vbAligned > 50f && vbCross < vbAligned * 0.75f, $"Vanilla/Balanced did not penalize crosswind: aligned={vbAligned:F1}, cross={vbCross:F1}");
        ctx.Assert(Math.Abs(vb.NorthW - vb.ExpNorthW) <= 50f && Math.Abs(vb.EastW - vb.ExpEastW) <= 50f,
            $"Vanilla/Balanced mismatch: N={vb.NorthW:F1}/{vb.ExpNorthW:F1}, E={vb.EastW:F1}/{vb.ExpEastW:F1}");

        // 3. (Vanilla, Realistic): crosswind turbine drops steeply relative to aligned turbine.
        var vr = MeasureRefresh(map, source, north, east, TurbineMode.Vanilla, TurbineMode.Realistic);
        Log.Message($"[4F-Verify] Vanilla/Realistic: N={vr.NorthW:F1}W (exp {vr.ExpNorthW:F1}), E={vr.EastW:F1}W (exp {vr.ExpEastW:F1})");
        float vrAligned = favorsHorizontal ? vr.EastW : vr.NorthW;
        float vrCross = favorsHorizontal ? vr.NorthW : vr.EastW;
        ctx.Assert(vrAligned > 50f && vrCross < vbCross * 0.30f,
            $"Vanilla/Realistic crosswind check failed: aligned={vrAligned:F1}, cross={vrCross:F1}, balancedCross={vbCross:F1}");
        ctx.Assert(Math.Abs(vr.NorthW - vr.ExpNorthW) <= 50f && Math.Abs(vr.EastW - vr.ExpEastW) <= 50f,
            $"Vanilla/Realistic mismatch: N={vr.NorthW:F1}/{vr.ExpNorthW:F1}, E={vr.EastW:F1}/{vr.ExpEastW:F1}");

        // 4. (Balanced, Balanced) and (Realistic, Realistic): local speed modes match formula.
        var bb = MeasureRefresh(map, source, north, east, TurbineMode.Balanced, TurbineMode.Balanced);
        Log.Message($"[4F-Verify] Balanced/Balanced: N={bb.NorthW:F1}W (exp {bb.ExpNorthW:F1}), E={bb.EastW:F1}W (exp {bb.ExpEastW:F1})");
        ctx.Assert(Math.Abs(bb.NorthW - bb.ExpNorthW) <= 50f && Math.Abs(bb.EastW - bb.ExpEastW) <= 50f,
            $"Balanced/Balanced mismatch: N={bb.NorthW:F1}/{bb.ExpNorthW:F1}, E={bb.EastW:F1}/{bb.ExpEastW:F1}");

        var rr = MeasureRefresh(map, source, north, east, TurbineMode.Realistic, TurbineMode.Realistic);
        Log.Message($"[4F-Verify] Realistic/Realistic: N={rr.NorthW:F1}W (exp {rr.ExpNorthW:F1}), E={rr.EastW:F1}W (exp {rr.ExpEastW:F1})");
        ctx.Assert(Math.Abs(rr.NorthW - rr.ExpNorthW) <= 50f && Math.Abs(rr.EastW - rr.ExpEastW) <= 50f,
            $"Realistic/Realistic mismatch: N={rr.NorthW:F1}/{rr.ExpNorthW:F1}, E={rr.EastW:F1}/{rr.ExpEastW:F1}");

        northThing.Destroy();
        eastThing.Destroy();
    }

    [Then("turbine settings round-trip and migrate legacy turbinePower XML")]
    public static void VerifySettingsRoundTrip(PickleContext ctx)
    {
        Directory.CreateDirectory(ShotDir);
        string roundTripPath = Path.Combine(ShotDir, "settings-roundtrip.xml");
        string legacyPath = Path.Combine(ShotDir, "settings-legacy.xml");
        try
        {
            var fresh = new LocalWeatherSettings();
            ctx.Assert(fresh.TurbineSpeed == TurbineMode.Balanced && fresh.TurbineDirection == TurbineMode.Balanced,
                $"New settings start at speed={fresh.TurbineSpeed}, dir={fresh.TurbineDirection}");
            var saved = new LocalWeatherSettings
            {
                TurbineSpeed = TurbineMode.Realistic,
                TurbineDirection = TurbineMode.Vanilla,
            };
            Scribe.saver.InitSaving(roundTripPath, "ModSettings");
            saved.ExposeData();
            Scribe.saver.FinalizeSaving();

            var loaded = new LocalWeatherSettings();
            Scribe.loader.InitLoading(roundTripPath);
            loaded.ExposeData();
            Scribe.loader.FinalizeLoading();
            ctx.Assert(loaded.TurbineSpeed == TurbineMode.Realistic && loaded.TurbineDirection == TurbineMode.Vanilla,
                $"Round-trip failed: speed={loaded.TurbineSpeed}, dir={loaded.TurbineDirection}");

            File.WriteAllText(legacyPath, """
                <?xml version="1.0" encoding="utf-8"?>
                <ModSettings>
                  <turbinePower>Realistic</turbinePower>
                </ModSettings>
                """);
            var migrated = new LocalWeatherSettings();
            Scribe.loader.InitLoading(legacyPath);
            migrated.ExposeData();
            Scribe.loader.FinalizeLoading();
            ctx.Assert(migrated.TurbineDirection == TurbineMode.Realistic && migrated.TurbineSpeed == TurbineMode.Balanced,
                $"Legacy migration failed: speed={migrated.TurbineSpeed}, dir={migrated.TurbineDirection}");
            Log.Message("[4F-Verify] Settings round-trip and legacy turbinePower migration passed.");
        }
        finally
        {
            if (File.Exists(roundTripPath)) File.Delete(roundTripPath);
            if (File.Exists(legacyPath)) File.Delete(legacyPath);
        }
    }

    [Then("the turbine placement banner renders below the colonist bar", TimeoutSeconds = 60)]
    public static async Task VerifyPlacementBanner(PickleContext ctx)
    {
        Directory.CreateDirectory(ShotDir);
        LocalWeatherMod.Settings.TurbineSpeed = TurbineMode.Balanced;
        LocalWeatherMod.Settings.TurbineDirection = TurbineMode.Balanced;
        if (WorldRendererUtility.WorldRendered)
            CameraJumper.TryHideWorld();
        ThingDef turbineDef = DefDatabase<ThingDef>.GetNamed("WindTurbine");
        Find.DesignatorManager.Select(new Designator_Build(turbineDef));
        await ctx.WaitFrames(4);
        string shot = Path.GetFullPath(Path.Combine(ShotDir, "turbine-placement.png"));
        if (File.Exists(shot)) File.Delete(shot);
        ScreenCapture.CaptureScreenshot(shot);
        await ctx.WaitUntil(() => File.Exists(shot) && new FileInfo(shot).Length > 0, 10f);
        Find.DesignatorManager.Deselect();
        ctx.Assert(File.Exists(shot), $"Placement screenshot was not saved to {shot}.");
        Log.Message($"[4F-Verify] Saved placement banner screenshot: {shot}");
    }

    [Then("the Weather tab displays the 1.2 Wind card and estimate", TimeoutSeconds = 60)]
    public static async Task VerifyWeatherTabWind(PickleContext ctx)
    {
        Directory.CreateDirectory(ShotDir);
        LocalWeatherMod.Settings.TurbineSpeed = TurbineMode.Balanced;
        LocalWeatherMod.Settings.TurbineDirection = TurbineMode.Balanced;
        CameraJumper.TryShowWorld();
        await ctx.WaitFrames(3);
        var tile = new PlanetTile(Twin);
        Find.WorldSelector.ClearSelection();
        Find.WorldSelector.SelectedTile = tile;
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WeatherTab);
        await ctx.WaitFrames(3);

        var tab = Find.WorldInterface.inspectPane.CurTabs.OfType<WeatherTab>().Single();
        var preview = (TileWindPreview)WindPreviewField.GetValue(tab)!;
        TileWindPreview.Result? result = null;
        await ctx.WaitUntil(() =>
        {
            result = preview.Read(tile);
            return !ReferenceEquals(result, TileWindPreview.Pending);
        }, 20f);
        ctx.Require(result?.Estimate is { } est, "TileWindPreview returned Unavailable for Beijing twin.");
        TurbineEstimate estimate = result!.Estimate!;
        ctx.Assert(estimate.MeanMs > 0f && float.IsFinite(estimate.Best) && estimate.Best > 0f && estimate.SeasonalMs.Length == 4,
            $"Unexpected estimate: mean={estimate.MeanMs}, best={estimate.Best}, quarters={estimate.SeasonalMs.Length}");

        await ctx.WaitFrames(4);
        string shot = Path.GetFullPath(Path.Combine(ShotDir, "weather-tab-wind.png"));
        if (File.Exists(shot)) File.Delete(shot);
        ScreenCapture.CaptureScreenshot(shot);
        await ctx.WaitUntil(() => File.Exists(shot) && new FileInfo(shot).Length > 0, 10f);
        ctx.Assert(File.Exists(shot), $"Weather tab screenshot was not saved to {shot}.");
        Log.Message($"[4F-Verify] Wind card estimate: mean={estimate.MeanMs:F2} m/s, best={estimate.Best:F0} W, from={estimate.From}, screenshot={shot}");
    }

    [Then("turbine test settings are restored cleanly")]
    public static void RestoreSettings(PickleContext ctx)
    {
        LocalWeatherMod.Settings.TurbineSpeed = TurbineMode.Balanced;
        LocalWeatherMod.Settings.TurbineDirection = TurbineMode.Balanced;
        ColonyWeather.Switch(false);
        ctx.Assert(!LiveAtmosphere.Active && !AtmospherePatches.Installed, "LiveAtmosphere failed to stop on cleanup.");
    }
}
