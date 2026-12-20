using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather.Tests;

public static partial class StormScheduleSteps
{
    [Given("the development river coast is open with normal storm settings", TimeoutSeconds = 300)]
    public static async Task OpenRiverCoast(PickleContext ctx)
    {
        StormSwitches.TestsDecide = false;
        Choices.ApplyPreset(WeatherPreset.Balanced);
        Choices.ResetStorms();
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed,
            StormFixtureBaseline.DevWorldCoverage, StormFixtureBaseline.DevSites[0].TileId);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        ElapsedWeatherMatrix.ConfigureAnomaly(ctx);
        Current.Game.CurrentMap = Land(Coast, RiverMapSize);
    }

    [Then("the coastal forecast and resumed rain agree with the river colony", TimeoutSeconds = 300)]
    public static async Task CheckCoastForecast(PickleContext ctx)
    {
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        // Map-generation postfixes can queue work that pauses normal play and defers
        // tornado sound setup. Our direct DoSingleTick calls bypass that pause.
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 120f);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        NoIncidents();
        var map = MapAt(Coast);
        var tile = map.Tile;
        var enabled = TileRain.ForTile(tile);
        Choices.Typhoons = false;
        var disabled = TileRain.ForTile(tile);
        Choices.Typhoons = true;
        var restored = TileRain.ForTile(tile);
        if (enabled == null || disabled == null || restored == null)
            throw new InvalidOperationException("No coastal estimate");
        ctx.Assert(!enabled.Local.SequenceEqual(disabled.Local) && restored.Local.SequenceEqual(enabled.Local) &&
            enabled.WithoutEpisodes!.SequenceEqual(disabled.WithoutEpisodes!), "Typhoon switch or matched baseline");
        Log.Message($"[Coast] rain off/on {disabled.Local.Average(p => p.Rain):P3}/{enabled.Local.Average(p => p.Rain):P3}");
        try
        {
            LocalWeatherAPI.InformationAccess = r => r.Section == WeatherSection.Summary ? WeatherAccess.Locked("Station") : WeatherAccess.Shown;
            ctx.Assert(LiveWeatherReadout.BuildTooltip(map) == "Station", "Live tooltip did not lock");
            LocalWeatherAPI.InformationAccess = _ => WeatherAccess.Hidden;
            ctx.Assert(LiveWeatherReadout.BuildTooltip(map) == null, "Hidden tooltip leaked");
        }
        finally { LocalWeatherAPI.InformationAccess = null; }

        // Natural rain on the development coast. Query the same stripes and eye radii as the world view.
        var passes = TileTyphoons.Between(tile, First, Last);
        var natural = passes.First();
        long during = natural.Arrival + Hour;
        ctx.Assert(TileTyphoons.Footprint(during, 0).Any(t => t.Tile == Coast && t.Here), "No coastal stripe");
        // A centre can outlive its rain (Spent < Weakest). Check the first stripe
        // above independently, then require a real trailing band for the closing eye.
        bool checkedTail = false;
        foreach (var passAtCoast in passes)
        {
            var track = TileTyphoons.Track(passAtCoast.Id, passAtCoast.Formed)!;
            long last = track.EndTick - 1;
            var centre = track.CentreAt(last) ?? throw new InvalidOperationException($"No final centre for {track.Id}");
            float Radius(long tick) => TileTyphoons.Centres(tick)
                .Where(c => Math.Abs(c.LongLat.x - centre.Longitude) < .001 && c.Strength == (float)centre.Strength)
                .Select(c => c.Eye).FirstOrDefault();
            if (track.Project(centre.Longitude, centre.Belt, 0) is not { } final)
            {
                Log.Message($"[Coast] {track.Id} ends without rain at strength {centre.Strength}");
                ctx.Assert(centre.Strength < TyphoonSchedule.Weakest && Radius(last + 1) == 0,
                    "A dry centre should disappear at the end of its track");
                continue;
            }
            long tail = final.Rain.End;
            float open = Radius(last), closing = Radius((last + tail) / 2), closed = Radius(tail);
            Log.Message($"[Coast] stripe {natural.Id} at {during}, trailing eye {track.Id} {open}/{closing}/{closed}");
            ctx.Assert(open > closing && closing > 0 && closed == 0, "Trailing eye did not close");
            checkedTail = true;
            break;
        }
        ctx.Require(checkedTail, "No coastal storm with trailing rain");
        var other = new Harmony(HarmonyId + ".coast");
        var next = AccessTools.DeclaredMethod(typeof(WeatherDecider), "StartNextWeather");
        other.Patch(next, postfix: new HarmonyMethod(typeof(StormScheduleSteps), nameof(OtherOwner)));
        try { ctx.Assert(TileTyphoons.Footprint(during, 0).Count == 0, "Stripes with another weather owner"); }
        finally { other.Unpatch(next, HarmonyPatchType.All, other.Id); }

        // Stage only the pass. The real flood roll, weather veto, workers and presentation still run.
        var pass = passes.Select(p => p with { Strength = 1f, Eye = false })
            .Where(p => StormFlood.Floods(p.Id, RiverFlood.ChanceAt(tile, StormType.Typhoon, p.Strength, (int)(p.Arrival + 6 * Hour))))
            .OrderByDescending(p => GenCelestial.CelestialSunGlow(map, (int)(p.Arrival + 7 * Hour))).First();
        ScheduledWeather.PlanOverride = (t, tick) => t == tile ? TyphoonSchedule.Over([pass], null, tick, out _) : null;
        FireDanger(map.fireWatcher) = 0;
        RainLock(map.weatherDecider) = 0;
        long start = pass.Rain.CoreStart;
        SetAbs(start - 3);
        Ordinary(map, "Clear", 5000);
        ctx.Require(RiverFlood.CanStart(map), "The coast has no open river bank");
        var rain = Def("TorrentialRain");
        int Letters() => Find.Archive.ArchivablesListForReading.OfType<Letter>().Count(l =>
            l.Label.RawText == rain.letterLabel && l.arrivalTick >= start - GameOffset);
        Run(5);
        ctx.Require(map.weatherManager.curWeather == rain && Letters() == 1, "First torrential letter");
        // Simulate a competing transition during a brief rain veto, then let the real stage resume.
        RainLock(map.weatherDecider) = GenTicks.TicksGame + 40;
        Ordinary(map, "Clear");
        Run(50);
        ctx.Assert(map.weatherManager.curWeather == rain && Letters() == 1 &&
            map.listerThings.ThingsOfDef(ThingDefOf.TorrentialRainFlood).Count == 1, "Restart lost flood or repeated letter");
        Run(Hour + Hour * 3 / 4);
        var visual = StormPresentationState.CurrentVisual(map);
        int wet = Wet(map);
        Log.Message($"[Coast] {pass} river={RiverFloods(map).Count} wet={wet} letters={Letters()} tint={visual.Tint.BlendWeight} glow factor={visual.GlowMultiplier}");
        ctx.Assert(RiverFloods(map).Count == 1 && wet > 0 && visual.Tint.BlendWeight > 0 && visual.GlowMultiplier < 1,
            "Expected real floodwater and storm visuals at the core");
        var dir = Path.GetFullPath(".local/11i/coast");
        Directory.CreateDirectory(dir);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Find.CameraDriver.JumpToCurrentMapLoc(map.Center);
        Find.CameraDriver.SetRootPosAndSize(map.Center.ToVector3Shifted(), 21f);
        Find.ScreenshotModeHandler.Active = true;
        try
        {
            await ctx.WaitFrames(15);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "core.png"));
            await ctx.WaitFrames(6);
        }
        finally { Find.ScreenshotModeHandler.Active = false; }
    }
}
