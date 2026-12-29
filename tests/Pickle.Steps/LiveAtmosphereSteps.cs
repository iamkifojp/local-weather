// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>4A-5: the new weather in real colonies. The marks are in docs/atmosphere/4a-runtime.md.</summary>
[PickleSteps]
public static class LiveAtmosphereSteps
{
    private const int Twin = 314338, Coast = 72375, YearHours = 1440;
    private static WeatherMoment[][] noted = [];
    private static long notedFrom;
    // Missed numbers are kept for the last step, so that one run still measures everything.
    private static readonly List<string> missed = [];

    private static void Mark(bool ok, string what)
    {
        if (ok)
            return;
        missed.Add(what);
        Log.Message("[4A-5] MISS " + what);
    }

    private static Map MapAt(PickleContext ctx, int tile)
    {
        Map? map = Find.Maps.Find(m => m.Tile.tileId == tile && !m.IsPocketMap);
        ctx.Require(map != null, $"No colony at {tile}.");
        return map!;
    }

    private static WeatherSource Source(PickleContext ctx, int tile)
    {
        ctx.Require(AtmosphereColonies.Controls(MapAt(ctx, tile), out var source), $"The new weather does not control {tile}.");
        return source!;
    }

    private static double Mebibytes() => GC.GetTotalMemory(true) / 1048576.0;

    private static void Ticks(int count)
    {
        for (int i = 0; i < count; i++)
            Find.TickManager.DoSingleTick();
    }

    private static void GoTo(long hour) =>
        Find.TickManager.DebugSetTicksGame((int)(GenTicks.TicksGame + hour * 2500 + 1200 - GenTicks.TicksAbs));

    /// <summary>Median and longest of single game ticks, in milliseconds.</summary>
    private static (double Median, double Longest) TimeTicks(int count)
    {
        var times = new double[count];
        for (int i = 0; i < count; i++)
        {
            long start = Stopwatch.GetTimestamp();
            Find.TickManager.DoSingleTick();
            times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        Array.Sort(times);
        return (times[count / 2], times[^1]);
    }

    [Then("the colony has 1.1 weather while the box is clear")]
    public static void StartsOnOld(PickleContext ctx) =>
        ctx.Assert(!LocalWeatherMod.Settings.NewWeather && !AtmosphereColonies.Active && !AtmospherePatches.Installed && StormSwitches.Storms(false),
            "The new weather is on without the box, or 1.1 storms are off.");

    [When("the new weather box is ticked", TimeoutSeconds = 60)]
    public static async Task TickBox(PickleContext ctx)
    {
        missed.Clear();
        double before = Mebibytes();
        long start = Stopwatch.GetTimestamp();
        LocalWeatherMod.Settings.NewWeather = true;
        LiveAtmosphere.SettingsChanged();
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LongEventHandler.AnyEventNowOrWaiting, 40f);
        double waited = Stopwatch.GetElapsedTime(start).TotalMilliseconds, kept = Mebibytes() - before;
        var (copy, work) = LiveAtmosphere.Took;
        Log.Message($"[4A-5] Ready {waited:F0} ms after ticking the box: {copy:F0} ms to read the world, {work:F0} ms to work it out. Keeps {kept:F1} MiB.");
        Mark(copy + work < 15000 && kept < 100, $"Took {copy + work:F0} ms and keeps {kept:F1} MiB.");
        ctx.Assert(AtmospherePatches.Installed && !StormSwitches.Storms(false), "1.1 storms still run beside the new weather.");
    }

    [Then("the Beijing twin has the hours the console worked out")]
    public static void TwinMatches(PickleContext ctx) => Match(ctx, Twin);

    [Then("a second colony on a stormy coast has its own hours", TimeoutSeconds = 180)]
    public static async Task SecondColony(PickleContext ctx)
    {
        PlanetTile tile = new(Coast);
        SettleUtility.AddNewHome(tile, Faction.OfPlayer);
        GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(150, 1, 150), null);
        Find.TickManager.DoSingleTick();
        long start = Stopwatch.GetTimestamp();
        await ctx.WaitUntil(() => AtmosphereColonies.Controls(MapAt(ctx, Coast), out _), 20f);
        Log.Message($"[4A-5] The second colony had its weather {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F0} ms after its first tick.");
        Match(ctx, Coast);
        WeatherSource one = Source(ctx, Twin), two = Source(ctx, Coast);
        int differ = Enumerable.Range(0, YearHours).Count(h => one.HourAt(h * 2500L).Falling != two.HourAt(h * 2500L).Falling);
        ctx.Assert(differ > 100, $"The two colonies differ in only {differ} hours.");
    }

    private static void Match(PickleContext ctx, int tile)
    {
        WeatherSource source = Source(ctx, tile);
        string[] lines = File.ReadAllLines(Path.Combine(LoadedModManager.GetMod<LocalWeatherMod>().Content.RootDir, "Pickle", "Live", $"{tile}.tsv"));
        ctx.Require(lines.Length == YearHours, $"Expected {YearHours} hours for {tile}.");
        int same = 0;
        float mm = 0, warmth = 0, wind = 0, shade = 0;
        for (int h = 0; h < YearHours; h++)
        {
            string[] f = lines[h].Split('\t');
            float N(int i) => float.Parse(f[i], CultureInfo.InvariantCulture);
            WeatherMoment m = source.HourAt(h * 2500L);
            if (m.Falling.ToString() == f[1]) same++;
            mm = Math.Max(mm, Math.Abs(m.Mm - N(2)));
            warmth = Math.Max(warmth, Math.Abs(m.AnomalyC - N(3)));
            wind = Math.Max(wind, Math.Abs(m.WindMs - N(4)));
            shade = Math.Max(shade, Math.Abs(m.Shade - N(5)));
        }
        Save(ctx, "LiveWeather", tile, source, tile == Twin);
        string found = $"{tile}: rain or snow the same in {same} of {YearHours} hours, worst rain {mm:F4} mm, temperature {warmth:F4} C, wind {wind:F4} m/s, shade {shade:F4}";
        Log.Message("[4A-5] " + found);
        Mark(same == YearHours && mm <= .02f && warmth <= .01f && wind <= .02f && shade <= .01f, found);
    }

    /// <summary>Writes the exact values the game copied, and its hours, for the console to repeat.</summary>
    internal static void Save(PickleContext ctx, string name, int tile, WeatherSource source, bool first)
    {
        string folder = Path.Combine(GenFilePaths.SaveDataFolderPath, name);
        Directory.CreateDirectory(folder);
        string world = Path.Combine(folder, "world.bin");
        using (var file = new BinaryWriter(File.Open(world, first ? FileMode.Create : FileMode.Append)))
        {
            void Put(string name, double[] values)
            {
                file.Write(name.Length);
                file.Write(System.Text.Encoding.ASCII.GetBytes(name));
                file.Write(values.Length);
                file.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(values.AsSpan()));
            }
            if (first)
            {
                ctx.Require(PlanetsmithWorldTiles.TryCopy(out var t, out string why), why);
                double[] Flags(bool[] all) => Array.ConvertAll(all, v => v ? 1.0 : 0);
                Put("seed", [Find.World.info.Seed]);
                Put("tile.lon_deg", t!.LongitudeDeg); Put("tile.lat_deg", t.LatitudeDeg);
                Put("tile.is_land", Flags(t.IsLand)); Put("tile.is_ocean", Flags(t.IsOcean));
                Put("tile.elevation_m", t.ElevationM); Put("tile.winter_temp_c", t.WinterC); Put("tile.summer_temp_c", t.SummerC);
                Put("track.north", t.TrackNorth); Put("track.south", t.TrackSouth);
            }
            ctx.Require(PlanetsmithWorldTiles.TryPlace(new PlanetTile(tile), out var p), $"No climate at {tile}.");
            Put($"place.{tile}", [p.LongitudeDeg, p.LatitudeDeg, p.ElevationM, p.WinterC, p.SummerC, p.AnnualRainMm, p.Dampness, p.Inland, p.Monsoon]);
            ctx.Require(PlanetsmithWorldTiles.TryNearby(new PlanetTile(tile), out int hills, out var nearby), $"No surroundings at {tile}.");
            Put($"hills.{tile}", [hills]);
            Put($"near.{tile}", [.. nearby.SelectMany(n => new double[] { n.LongitudeDeg, n.LatitudeDeg, n.ElevationM, n.Hills, n.Water ? 1 : 0, n.WinterC, n.SummerC, n.Steps })]);
        }
        File.WriteAllLines(Path.Combine(folder, $"colony-{tile}.tsv"), Enumerable.Range(0, YearHours).Select(h =>
        {
            WeatherMoment m = source.HourAt(h * 2500L);
            string R(float v) => v.ToString("R", CultureInfo.InvariantCulture);
            return string.Join('\t', h.ToString(CultureInfo.InvariantCulture), m.Falling.ToString(), R(m.Mm), R(m.AnomalyC), R(m.WindMs), R(m.Shade), R(m.LocalMs), R(m.LocalFrom));
        }));
    }

    [When("the twin reaches its next wet afternoon")]
    public static void Wet(PickleContext ctx)
    {
        WeatherSource source = Source(ctx, Twin);
        long hour = GenTicks.TicksAbs / 2500 + 1;
        while (hour < YearHours && !(source.HourAt(hour * 2500).Falling == FallingKind.Rain && source.HourAt((hour - 1) * 2500).Falling == FallingKind.Rain &&
            source.HourAt(hour * 2500).Sun > .25f))
            hour++;
        ctx.Require(hour < YearHours, "No wet afternoon is left this year.");
        Arrive(ctx, Twin, hour);
    }

    [When("the coast reaches its typhoon")]
    public static void Typhoon(PickleContext ctx)
    {
        WeatherSource source = Source(ctx, Coast);
        long now = GenTicks.TicksAbs / 2500 + 1;
        long worst = Enumerable.Range(0, YearHours).Select(h => (long)h).OrderByDescending(h => source.HourAt(h * 2500).WindMs).First();
        ctx.Require(worst > now, $"The typhoon at hour {worst} is already past.");
        CameraJumper.TryJump(MapAt(ctx, Coast).Center, MapAt(ctx, Coast));
        Arrive(ctx, Coast, worst);
    }

    /// <summary>Moves the clock and checks that the running map really has the hour's weather.</summary>
    private static void Arrive(PickleContext ctx, int tile, long hour)
    {
        GoTo(hour);
        Ticks(62);
        Map map = MapAt(ctx, tile);
        WeatherSource source = Source(ctx, tile);
        WeatherMoment now = source.HourAt(GenTicks.TicksAbs), smooth = source.At(GenTicks.TicksAbs);
        // Storms can bring lightning, so ask for the hour's resolved weather and not only whether it rains.
        string expected = (KnownWeather.ForStage(LiveStorms.At(map, source, GenTicks.TicksAbs).Weather) ?? WeatherDefOf.Clear).defName;
        float season = map.TileInfo.temperature + GenTemperature.OffsetFromSeasonCycle(GenTicks.TicksAbs, map.Tile) +
            (float)AccessTools.Method(typeof(GameConditionManager), "AggregateTemperatureOffset").Invoke(map.gameConditionManager, null)!;
        string found = $"{tile} at hour {hour}: {map.weatherManager.curWeather.defName}, {map.mapTemperature.OutdoorTemp:F1} C, {now.Mm:F1} mm, wind {now.WindMs:F1} m/s -> {map.windManager.WindSpeed:F2}, shade {now.Shade:F2}";
        Log.Message("[4A-5] " + found);
        ctx.Assert(map.weatherManager.curWeather.defName == expected, $"Expected {expected}. {found}");
        ctx.Assert(Math.Abs(map.mapTemperature.OutdoorTemp - season - smooth.AnomalyC) < .1f, $"Season {season:F2}, change {smooth.AnomalyC:F2}. {found}");
        map.weatherManager.lastWeather = map.weatherManager.curWeather;
        map.weatherManager.curWeatherAge = 4000;
        map.skyManager.SkyManagerUpdate();
    }

    [Then("a ban on rain holds the live rain back")]
    public static void RainBan(PickleContext ctx)
    {
        Map map = MapAt(ctx, Twin);
        WeatherDef before = map.weatherManager.curWeather;
        ctx.Require(before.rainRate > 0f, $"Expected rain before the ban, got {before.defName}.");
        map.weatherDecider.DisableRainFor(5);
        Ticks(1);
        ctx.Assert(map.weatherManager.curWeather == WeatherDefOf.Clear, $"Got {map.weatherManager.curWeather} during the ban.");
        Ticks(6);
        ctx.Assert(map.weatherManager.curWeather == before, $"{before.defName} did not come back.");
    }

    [Then("the next year is ready before New Year and no tick is held up", TimeoutSeconds = 120)]
    public static async Task NextYear(PickleContext ctx)
    {
        await ctx.WaitUntil(() => Ready(Twin) && Ready(Coast), 20f);
        GoTo(YearHours - 1);
        Ticks(200);
        var newYear = TimeTicks(3000);
        ctx.Assert(GenTicks.TicksAbs / 2500 >= YearHours && AtmosphereColonies.Controls(MapAt(ctx, Twin), out _) &&
            AtmosphereColonies.Controls(MapAt(ctx, Coast), out _), "The weather stopped at New Year.");

        // The same colonies and hours with and without, one after the other.
        var on = TimeTicks(2500);
        LocalWeatherMod.Settings.NewWeather = false;
        LiveAtmosphere.SettingsChanged();
        var off = TimeTicks(2500);
        // The game has its own catching up to do after a jump, so measure that without the new weather too.
        GoTo(YearHours + 30 * 24);
        var jump = TimeTicks(1500);
        LocalWeatherMod.Settings.NewWeather = true;
        LiveAtmosphere.SettingsChanged();
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LongEventHandler.AnyEventNowOrWaiting, 40f);
        // Working out a year while the game runs. A new colony object starts with only this year.
        GoTo(YearHours + 50 * 24);
        var busy = TimeTicks(1500);
        Log.Message($"[4A-5] Tick in ms, median and longest. On {on.Median:F4} {on.Longest:F2}, off {off.Median:F4} {off.Longest:F2}, off after a jump {jump.Median:F4} {jump.Longest:F2}, over New Year {newYear.Median:F4} {newYear.Longest:F2}, while a year is made {busy.Median:F4} {busy.Longest:F2}.");
        Mark((on.Median - off.Median) * 1000 / 2 <= 3, $"Adds {(on.Median - off.Median) * 500:F2} microseconds a tick for each colony.");
        Mark(newYear.Longest - Math.Max(off.Longest, jump.Longest) <= 5 && busy.Longest - Math.Max(off.Longest, jump.Longest) <= 5, "A tick was held up by more than 5 ms.");
        await ctx.WaitUntil(() => ReadyFor(Twin, 2) && ReadyFor(Coast, 2), 20f);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;

        bool Ready(int tile) => ReadyFor(tile, 1);
        bool ReadyFor(int tile, int year)
        {
            Find.TickManager.DoSingleTick();
            return AtmosphereColonies.Controls(MapAt(ctx, tile), out var source) && source.Covers(year * YearHours * 2500L);
        }
    }

    [When("I note the weather to come")]
    public static void Note(PickleContext ctx)
    {
        notedFrom = GenTicks.TicksAbs / 2500 / YearHours * YearHours;
        noted = [Hours(ctx, Twin), Hours(ctx, Coast)];
    }

    private static WeatherMoment[] Hours(PickleContext ctx, int tile)
    {
        WeatherSource source = Source(ctx, tile);
        return [.. Enumerable.Range(0, YearHours).Select(h => source.HourAt((notedFrom + h) * 2500))];
    }

    [Then("the loaded colonies have the same weather to come", TimeoutSeconds = 60)]
    public static async Task AfterLoad(PickleContext ctx)
    {
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LongEventHandler.AnyEventNowOrWaiting, 40f);
        var (copy, work) = LiveAtmosphere.Took;
        Log.Message($"[4A-5] Loading added {copy + work:F0} ms.");
        Mark(copy + work < 15000, $"Loading added {copy + work:F0} ms.");
        ctx.Assert(noted[0].SequenceEqual(Hours(ctx, Twin)) && noted[1].SequenceEqual(Hours(ctx, Coast)), "A loaded game has different weather.");
    }

    [Then("clearing the box gives both colonies their 1.1 weather back")]
    public static void ClearBox(PickleContext ctx)
    {
        double with = Mebibytes();
        LocalWeatherMod.Settings.NewWeather = false;
        LiveAtmosphere.SettingsChanged();
        Log.Message($"[4A-5] Stopping the weather of both colonies frees {with - Mebibytes():F1} MiB.");
        ctx.Assert(!AtmosphereColonies.Active && !AtmospherePatches.Installed && StormSwitches.Storms(false), "Something of the new weather is left.");
        FieldInfo duration = AccessTools.Field(typeof(WeatherDecider), "curWeatherDuration");
        foreach (int tile in new[] { Twin, Coast })
        {
            Map map = MapAt(ctx, tile);
            int tick = GenTicks.TicksAbs;
            float day = GenDate.DayPercent(tick, Find.WorldGrid.LongLatOf(map.Tile).x);
            float expected = MathF.Cos(MathF.PI * 2f * (day + .32f)) * 7f * TemperatureSwing.ForTile(map.Tile).Factor;
            float actual = GenTemperature.OffsetFromSunCycle(tick, map.Tile);
            ctx.Assert(Math.Abs(actual - expected) < .001f, $"{tile}: day and night {actual}, expected {expected}.");
            ctx.Assert((int)duration.GetValue(map.weatherDecider)! <= map.weatherManager.curWeatherAge + 2500, $"{tile} was left with a long weather timer.");
        }
    }
    [Then("every number is within its limit")]
    public static void Numbers(PickleContext ctx) => ctx.Assert(missed.Count == 0, string.Join(" ", missed));

    private const string TimingSave = "4A-5 timing";

    [When("both colonies are saved shortly before New Year")]
    public static void SaveBeforeNewYear(PickleContext ctx)
    {
        missed.Clear();      // the hours and memory were scored by the other scenario
        GoTo(YearHours - 2);
        Ticks(400);
        GameDataSaveLoader.SaveGame(TimingSave);
    }

    /// <summary>
    /// Adds and removes only the hooks, in turns of 200 ticks. The weather on the map stays, because the game waits an hour
    /// before it picks its own, and 1.1 storms stay paused. So both sides have the same hours, weather and colonists.
    /// </summary>
    [Then("the weather's own code adds little to each tick", TimeoutSeconds = 120)]
    public static void HookCost(PickleContext ctx)
    {
        List<double> with = [], without = [], gaps = [];
        for (int turn = 0; turn < 24; turn++)
        {
            double gap = 0;
            // The order alternates, so that a slow drift falls on both sides alike.
            foreach (bool hooks in turn % 2 == 0 ? new[] { true, false } : new[] { false, true })
            {
                if (hooks) AtmospherePatches.Install(); else AtmospherePatches.Remove();
                Ticks(60);
                double median = TimeTicks(200).Median;
                (hooks ? with : without).Add(median);
                gap += hooks ? median : -median;
            }
            gaps.Add(gap);
        }
        AtmospherePatches.Install();
        gaps.Sort();
        double each = (gaps[11] + gaps[12]) / 2 * 1000 / 2;
        Log.Message($"[4A-5] Hooks: median tick {with.Average():F4} ms with, {without.Average():F4} without. Adds {each:F2} microseconds for each colony (most turns from {gaps[2] * 500:F2} to {gaps[21] * 500:F2}).");
        Mark(each <= 3, $"The hooks add {each:F2} microseconds a tick for each colony.");
    }

    [Then("New Year from the same save is no slower than without it", TimeoutSeconds = 280)]
    public static async Task NewYearCost(PickleContext ctx)
    {
        double[] longest = [double.MaxValue, double.MaxValue], median = [0, 0];
        foreach (bool on in new[] { true, false, false, true })
        {
            LocalWeatherMod.Settings.NewWeather = on;
            Game? before = Current.Game;
            LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame(TimingSave), "LoadingGame", false, null);
            await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, before) && Current.ProgramState == ProgramState.Playing &&
                !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null && LiveAtmosphere.Active == on, 60f);
            // Loaded in the last days of a year, so the next one has to come from the loading screen.
            ctx.Assert(!on || new[] { Twin, Coast }.All(t => Source(ctx, t).Covers(YearHours * 2500L)), "The next year was not ready after loading.");
            Ticks(100);
            int start = GenTicks.TicksAbs, slowest = 0;
            var times = new double[9000];
            for (int i = 0; i < times.Length; i++)
            {
                long from = Stopwatch.GetTimestamp();
                Find.TickManager.DoSingleTick();
                times[i] = Stopwatch.GetElapsedTime(from).TotalMilliseconds;
                if (times[i] > times[slowest]) slowest = i;
            }
            int newYear = YearHours * 2500 - start;
            ctx.Require(newYear > 0 && newYear < times.Length, $"New Year is {newYear} ticks away.");
            double top = times[slowest], around = times[Math.Max(0, newYear - 50)..Math.Min(times.Length, newYear + 50)].Max();
            Array.Sort(times);
            int k = on ? 0 : 1;
            (longest[k], median[k]) = (Math.Min(longest[k], top), median[k] + times[4500] / 2);
            Map coast = MapAt(ctx, Coast);
            IntVec3 outside = coast.AllCells.First(c => !c.Roofed(coast) && c.Walkable(coast) && c.UsesOutdoorTemperature(coast));
            float cell = outside.GetTemperature(coast), air = coast.mapTemperature.OutdoorTemp;
            Log.Message($"[4A-5] {(on ? "On" : "Off")}: median {times[4500]:F4} ms, 99.9% under {times[8991]:F2}, longest {top:F2} at {slowest - newYear} ticks from New Year, {around:F2} within 50 ticks of it. Coast ground {cell:F1} C, outdoor {air:F1} C.");
            if (on)
                Mark(Math.Abs(cell - air) < 1, $"The ground outside reads {cell:F1} C with {air:F1} C outdoors.");
        }
        LocalWeatherMod.Settings.NewWeather = false;
        LiveAtmosphere.SettingsChanged();
        Log.Message($"[4A-5] Same save: longest tick {longest[0]:F2} ms on, {longest[1]:F2} off. Median {median[0]:F4} on, {median[1]:F4} off.");
        Mark(longest[0] - longest[1] <= 5, $"The longest tick is {longest[0]:F2} ms with the new weather and {longest[1]:F2} without.");
    }

    private static async Task Restart(PickleContext ctx)
    {
        LocalWeatherMod.Settings.NewWeather = true;
        LiveAtmosphere.SettingsChanged();
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LongEventHandler.AnyEventNowOrWaiting, 40f);
    }

    /// <summary>Reads the fields, because asking whether it is active would itself clear up a world that has gone.</summary>
    private static bool Stopped() => !AtmospherePatches.Installed && AccessTools.Field(typeof(LiveAtmosphere), "atmosphere").GetValue(null) == null;

    /// <summary>One colony loses its climate for a moment, first before the weather starts and then as if it were newly founded.</summary>
    [Then("a colony without a complete climate keeps the whole world on 1.1", TimeoutSeconds = 120)]
    public static async Task Incomplete(PickleContext ctx)
    {
        float[] dryness = Planetsmith.Generation.PlanetsmithClimateCache.AridityIndex!;
        float real = dryness[Coast];
        try
        {
            dryness[Coast] = float.NaN;
            LocalWeatherMod.Settings.NewWeather = true;
            LiveAtmosphere.SettingsChanged();
            await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 40f);
            ctx.Assert(Stopped() && StormSwitches.Storms(false), "The new weather started with an incomplete colony.");

            dryness[Coast] = real;
            await Restart(ctx);
            ctx.Assert(!StormSwitches.Storms(false), "1.1 storms run beside the new weather.");
            FieldInfo colonies = AccessTools.Field(typeof(LiveAtmosphere), "colonies");
            var known = (Array)colonies.GetValue(null)!;
            colonies.SetValue(null, Array.CreateInstance(known.GetType().GetElementType()!, 0));
            dryness[Coast] = float.NaN;
            Ticks(1);
            ctx.Assert(Stopped() && StormSwitches.Storms(false), "The new weather went on beside an incomplete new colony.");
            Ticks(60);
        }
        finally
        {
            dryness[Coast] = real;
        }
    }

    [Then("quitting to the main menu leaves nothing of the new weather", TimeoutSeconds = 120)]
    public static async Task Quit(PickleContext ctx)
    {
        await Restart(ctx);
        GenScene.GoToMainMenu();
        bool stopped = Stopped();
        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Entry && Current.Game == null && !LongEventHandler.AnyEventNowOrWaiting, 40f);
        LocalWeatherMod.Settings.NewWeather = false;
        ctx.Assert(stopped && Stopped(), "The new weather was still there after quitting.");
        Log.Message("[4A-5] Quitting to the main menu stopped the new weather at once.");
    }
}
