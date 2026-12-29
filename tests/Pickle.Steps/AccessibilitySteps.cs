// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>5B-3: one look at the Sky HUD and cloud shadows. A miss is kept for the last step, so one launch shows every view.</summary>
[PickleSteps]
public static class AccessibilitySteps
{
    private const int Twin = 314338, Coast = 72375, Last = 1410;
    private static readonly List<string> missed = [];

    private static string Folder => Directory.CreateDirectory(
        Path.GetFullPath(Path.Combine(GenFilePaths.SaveDataFolderPath, "..", "..", "5b", "look"))).FullName;

    private static Task Shoot(PickleContext ctx, string name) => CloudLookSteps.Shoot(ctx, Path.Combine(Folder, name));

    private static void Mark(bool ok, string what)
    {
        Log.Message($"[5B-3] {(ok ? "ok" : "MISS")} {what}");
        if (!ok)
            missed.Add(what);
    }

    private static async Task Wait(PickleContext ctx, float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        await ctx.WaitUntil(() => Time.realtimeSinceStartup >= until, seconds + 10f);
    }

    private static (Map Map, WeatherSource Source) Colony(PickleContext ctx, int tile)
    {
        Map map = Find.Maps.First(m => m.Tile.tileId == tile);
        ctx.Require(AtmosphereColonies.Controls(map, out WeatherSource? source), $"No live weather at {tile}.");
        return (map, source!);
    }

    private static int First => (GenTicks.TicksAbs - GenTicks.TicksGame) / 2500 + 24;
    private static IEnumerable<int> Year => Enumerable.Range(First, Last - First);
    private static WeatherMoment At(WeatherSource source, int h) => source.HourAt(h * 2500L);
    private static SkyChange Sky(WeatherSource source, int h) => source.SkyAt(h * 2500L + 1250);
    private static bool Broken(SkyChange sky) => sky.From == sky.To && (sky.From.Look is CloudLook.Patches or CloudLook.Patterned);
    private static float Sun(Map map, int tick) => GenCelestial.CelestialSunGlow(map.Tile, tick);

    private static void Bare(bool on)
    {
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Find.UIRoot.screenshotMode.Active = on;
        Find.Selector.ClearSelection();
    }

    /// <summary>The same paused view with shadows on, off and on again. The pictures are compared afterwards.</summary>
    private static async Task Pair(PickleContext ctx, string name)
    {
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        try
        {
            foreach (var (on, part) in new[] { (true, "on"), (false, "off"), (true, "again") })
            {
                settings.ShowCloudShadows = on;
                await ctx.WaitFrames(3);
                await Shoot(ctx, $"{name}-{part}.png");
            }
        }
        finally { settings.ShowCloudShadows = true; }
        Map map = Find.CurrentMap;
        Log.Message($"[5B-3] {name}: glow {map.skyManager.CurSkyGlow:F3}, {map.weatherManager.curWeather.defName}.");
    }

    private static async Task Go(PickleContext ctx, Map map, int hour, int more)
    {
        Current.Game.CurrentMap = map;
        CameraJumper.TryHideWorld();
        await CloudLiveSteps.GoTo(ctx, map, hour);
        FallingWindSteps.Tick(more);
        await ctx.WaitFrames(5);
    }

    private static int BrightHour(Map map, WeatherSource source, int hours) => Year.FirstOrDefault(h =>
        Enumerable.Range(h, hours).All(k => Broken(Sky(source, k)) && At(source, k).Falling == FallingKind.None && !At(source, k).InTyphoon && At(source, k).WindMs > 2f &&
            Sun(map, k * 2500) > .85f));

    [Then("the sky panel keeps its size when the interface is enlarged", TimeoutSeconds = 120)]
    public static async Task Scales(PickleContext ctx)
    {
        missed.Clear();
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        settings.ResetDisplay();
        var (map, source) = Colony(ctx, Twin);
        int bright = BrightHour(map, source, 2);
            ctx.Require(bright > 0, "No bright hour with broken cloud.");
            await Go(ctx, map, bright, 100);
        Find.PlaySettings.showLearningHelper = true;
        int wide = Screen.width, high = Screen.height;
        float dense = ResolutionUtility.DpiScale, before = Prefs.UIScalePreference;
        try
        {
            // The game refuses 125% in the usual 1600 x 900 test window. Here it allows both sizes.
            Screen.SetResolution(Mathf.RoundToInt(1920 * dense), Mathf.RoundToInt(1200 * dense), false);
            await Wait(ctx, 2f);
            float plain = 0f;
            foreach (float scale in new[] { 1f, 1.25f, 1.5f })
            {
                if (scale > 1f && !ResolutionUtility.UIScaleSafeWithResolution(scale, Screen.width, Screen.height))
                {
                    Mark(false, $"The game does not allow {scale} at {Screen.width} x {Screen.height}.");
                    continue;
                }
                Prefs.UIScalePreference = scale;
                GenUI.ClearLabelWidthCache();
                await ctx.WaitFrames(3);
                Find.ColonistBar.MarkColonistsDirty();
                await Wait(ctx, 1.5f);
                float icon = 56f * LiveSkyHud.Size * Prefs.UIScale;
                if (scale == 1f)
                    plain = icon;
                Rect panel = new(UI.screenWidth - 8f - 200f * LiveSkyHud.Size, 8f, 200f * LiveSkyHud.Size, 72f * LiveSkyHud.Size);
                var helper = (Rect)AccessTools.DeclaredField(typeof(LearningReadout), "windowRect").GetValue(Find.Tutor.learningReadout)!;
                Vector2 face = Find.ColonistBar.Size;
                bool bar = Find.ColonistBar.DrawLocs.Any(at => new Rect(at, face).Overlaps(panel) || new Rect(at, face).Overlaps(helper));
                Mark(LiveSkyHud.Size == 1f && icon >= plain && !bar && !helper.Overlaps(panel),
                    $"scale {scale}: interface {UI.screenWidth} x {UI.screenHeight}, size {LiveSkyHud.Size}, icon {icon:F0} px, helper {helper}, {Find.ColonistBar.DrawLocs.Count} colonists, bar overlap {bar}");
                await Shoot(ctx, $"scale-{scale * 100:F0}.png");
            }
        }
        finally
        {
            Prefs.UIScalePreference = before;
            Screen.SetResolution(wide, high, false);
            GenUI.ClearLabelWidthCache();
        }
        await Wait(ctx, 2f);
        Find.ColonistBar.MarkColonistsDirty();
    }

    [Then("shadows keep moving at triple speed and stop when paused", TimeoutSeconds = 200)]
    public static async Task Triple(PickleContext ctx)
    {
        var (map, source) = Colony(ctx, Twin);
        int hour = BrightHour(map, source, 3);
        ctx.Require(hour > 0, "No bright hours with broken cloud.");
        try
        {
            Bare(true);
            await Go(ctx, map, hour, 1000);
            await CloudLookSteps.Look(ctx, FallingWindSteps.Open(map), 40f);
            await Pair(ctx, "day");
            // 12 ticks for each of 30 pictures a second is triple speed, however long each picture takes to save.
            float least = float.MaxValue, most = 0f;
            for (int i = 0; i < 300; i++)
            {
                Vector2 from = CloudShadows.Moved;
                FallingWindSteps.Tick(12);
                await Shoot(ctx, $"clip-triple-{i:D3}.jpg");
                Vector2 step = CloudShadows.Moved - from;
                if (Mathf.Abs(step.x) < 600f && Mathf.Abs(step.y) < 600f)      // not where the pattern starts again
                    (least, most) = (Mathf.Min(least, step.magnitude), Mathf.Max(most, step.magnitude));
            }
            Mark(least > 0f && most < 3f * least, $"triple speed: {least:F3} to {most:F3} cells a picture");
            Vector2 still = CloudShadows.Moved;
            for (int i = 300; i < 360; i++)
                await Shoot(ctx, $"clip-triple-{i:D3}.jpg");
            Mark(CloudShadows.Moved == still, "no drift while paused");
            // The game's own triple speed.
            float real = Time.realtimeSinceStartup;
            int tick = GenTicks.TicksGame;
            Vector2 last = CloudShadows.Moved;
            float jump = 0f;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Superfast;
            while (Time.realtimeSinceStartup < real + 3f)
            {
                await ctx.WaitFrames(1);
                Vector2 step = CloudShadows.Moved - last;
                last = CloudShadows.Moved;
                if (step.magnitude < 600f)
                    jump = Mathf.Max(jump, step.magnitude);
            }
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            Log.Message($"[5B-3] Real triple speed: {GenTicks.TicksGame - tick} ticks in 3 s, largest step {jump:F3} cells.");
        }
        finally { Bare(false); }
    }

    [Then("shadows fade at dusk and are gone at night", TimeoutSeconds = 200)]
    public static async Task Dusk(PickleContext ctx)
    {
        var (map, source) = Colony(ctx, Twin);
        int start = -1, end = -1;
        foreach (int h in Year)
        {
            if (!(Sun(map, h * 2500) > .62f && Sun(map, (h + 1) * 2500) <= .62f))
                continue;
            int from = h * 2500, until = from;
            while (Sun(map, until) > .27f && until < from + 15000)
                until += 50;
            if (Enumerable.Range(h, until / 2500 - h + 1).All(k => Broken(Sky(source, k)) && Sky(source, k).From == Sky(source, h).From && At(source, k).Falling == FallingKind.None))
            {
                (start, end) = (from, until);
                break;
            }
        }
        ctx.Require(start > 0, "No dusk with broken cloud.");
        try
        {
            Bare(true);
            await Go(ctx, map, start / 2500, 0);
            while (Sun(map, GenTicks.TicksAbs) > .62f)
                FallingWindSteps.Tick(25);
            await CloudLookSteps.Look(ctx, FallingWindSteps.Open(map), 40f);
            await Wait(ctx, .5f);
            int each = Math.Max(1, (end - GenTicks.TicksAbs) / 180);
            Log.Message($"[5B-3] Dusk from {GenTicks.TicksAbs / 2500f:F2} to {end / 2500f:F2}, {each} ticks a picture, {Sky(source, start / 2500).From}.");
            float before = map.skyManager.CurSkyGlow, largest = 0f;
            var stops = new Queue<float>([.55f, .45f, .35f, .3f]);
            for (int i = 0; i < 180; i++)
            {
                FallingWindSteps.Tick(each);
                await Shoot(ctx, $"clip-dusk-{i:D3}.jpg");
                float glow = map.skyManager.CurSkyGlow;
                largest = Mathf.Max(largest, Mathf.Abs(glow - before));
                before = glow;
                if (stops.Count > 0 && glow <= stops.Peek())
                    await Pair(ctx, $"dusk-{stops.Dequeue() * 100:F0}");
            }
            Mark(largest < .02f && stops.Count == 0, $"dusk: largest change in light {largest:F4} a picture, ends at {before:F3}");
            int night = Year.FirstOrDefault(h => h > end / 2500 && Broken(Sky(source, h)) && At(source, h).Falling == FallingKind.None && Sun(map, h * 2500) < .02f && Sun(map, (h + 1) * 2500) < .02f);
            ctx.Require(night > 0, "No night with broken cloud.");
            await Go(ctx, map, night, 1000);
            await Pair(ctx, "night");
            Mark(map.skyManager.CurSkyGlow < .3f, $"night glow {map.skyManager.CurSkyGlow:F3}");
        }
        finally { Bare(false); }
    }

    [Then("puffy clouds and a typhoon show their rain", TimeoutSeconds = 120)]
    public static async Task Raining(PickleContext ctx)
    {
        LocalWeatherMod.Settings.ResetSkyHudPosition();
        bool found = false;
        foreach (int tile in new[] { Twin, Coast })
        {
            var (map, source) = Colony(ctx, tile);
            bool Heaps(int h) => At(source, h) is { Falling: FallingKind.Rain, InTyphoon: false, Mm: > 3f and < 7.5f, Sun: > .2f } m && Readout(map, source, h) is { LeadingCloud: CloudType.Cumulus, Sunshower: false };
            int hour = Year.FirstOrDefault(h => Heaps(h) && At(source, h - 1).Falling == FallingKind.Rain);
            if (hour == 0)
                continue;
            found = true;
            await Panel(ctx, map, hour, "cumulus-rain");
            break;
        }
        Mark(found, "an hour of rain from puffy clouds");
        var (coast, sea) = Colony(ctx, Coast);
        int worst = Year.Where(h => Enumerable.Range(h - 1, 3).All(k => At(sea, k) is { InTyphoon: true, Falling: FallingKind.Rain })).OrderByDescending(h => At(sea, h).WindMs).FirstOrDefault();
        ctx.Require(worst > 0, "No wet typhoon hour.");
        await Panel(ctx, coast, worst, "typhoon-rain");
    }

    private static SkyReadout Readout(Map map, WeatherSource source, int h)
    {
        WeatherMoment m = At(source, h);
        float celsius = GenTemperature.GetTemperatureFromSeasonAtTile(h * 2500, map.Tile) + m.AnomalyC;
        return SkyReadout.Evaluate(m, StormLookSteps.Plan(m, source.Place, celsius), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official);
    }

    private static async Task Panel(PickleContext ctx, Map map, int hour, string name)
    {
        await Go(ctx, map, hour, 1200);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        await CloudLookSteps.Look(ctx, FallingWindSteps.Open(map), 24f);
        // Long enough for the panel's fades and glows to end.
        await Wait(ctx, 5f);
        string Tip(string method) => ((string)AccessTools.DeclaredMethod(typeof(LiveSkyHud), method).Invoke(null, null)!).Replace("\r", "").Replace("\n", " | ");
        Mark((SkyIcons.Fall(LiveSkyHud.Falls) ?? "").EndsWith("rain"),
            $"{name} at {map.Tile}, hour {hour}: {map.weatherManager.curWeather.defName}, panel {LiveSkyHud.Falls}. {Tip("SkyTip")} / {Tip("ThirdTip")}");
        await Shoot(ctx, name + ".png");
    }

    [Then("shadows show on snowy ground beside colonists", TimeoutSeconds = 120)]
    public static async Task Snowy(PickleContext ctx)
    {
        var (map, source) = Colony(ctx, Twin);
        try
        {
            Bare(true);
            int bright = BrightHour(map, source, 2);
            ctx.Require(bright > 0, "No bright hour with broken cloud.");
            await Go(ctx, map, bright, 1000);
            foreach (IntVec3 c in map.AllCells)
                if (!c.Roofed(map))
                    map.snowGrid.SetDepth(c, 1f);
            IntVec3 open = FallingWindSteps.Open(map);
            int placed = 0;
            foreach (Pawn pawn in map.mapPawns.FreeColonistsSpawned.ToList())
            {
                pawn.Position = CellFinder.StandableCellNear(open + new IntVec3(4 * placed++ - 4, 0, 0), map, 6f);
                pawn.Notify_Teleported();
            }
            await CloudLookSteps.Look(ctx, open, 24f);
            await ctx.WaitFrames(60);
            await Pair(ctx, "snow");
            await CloudLookSteps.Look(ctx, open, 40f);
            await Pair(ctx, "snow-wide");
            Mark(placed > 0, $"{placed} colonists on snow {map.snowGrid.GetDepth(open):F2} deep");
        }
        finally { Bare(false); }
    }

    [Then("every 5B-3 view is as planned")]
    public static void Done(PickleContext ctx) => ctx.Assert(missed.Count == 0, string.Join(" | ", missed));
}
