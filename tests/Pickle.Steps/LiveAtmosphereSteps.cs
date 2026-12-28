// SPDX-License-Identifier: GPL-3.0-or-later

using System;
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
        double before = Mebibytes();
        long start = Stopwatch.GetTimestamp();
        LocalWeatherMod.Settings.NewWeather = true;
        LiveAtmosphere.SettingsChanged();
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LongEventHandler.AnyEventNowOrWaiting, 40f);
        double waited = Stopwatch.GetElapsedTime(start).TotalMilliseconds, kept = Mebibytes() - before;
        var (copy, work) = LiveAtmosphere.Took;
        Log.Message($"[4A-5] Ready {waited:F0} ms after ticking the box: {copy:F0} ms to read the world, {work:F0} ms to work it out. Keeps {kept:F1} MiB.");
        ctx.Assert(copy + work < 15000 && kept < 100, $"Took {copy + work:F0} ms and keeps {kept:F1} MiB.");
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
        string found = $"{tile}: rain or snow the same in {same} of {YearHours} hours, worst rain {mm:F4} mm, temperature {warmth:F4} C, wind {wind:F4} m/s, shade {shade:F4}";
        Log.Message("[4A-5] " + found);
        ctx.Assert(same == YearHours && mm <= .02f && warmth <= .01f && wind <= .02f && shade <= .01f, found);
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
        string expected = now.Falling == FallingKind.Rain ? "Rain" : now.Falling == FallingKind.Snow ? now.Mm < 6f ? "SnowGentle" : "SnowHard" : "Clear";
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
        map.weatherDecider.DisableRainFor(5);
        Ticks(1);
        ctx.Assert(map.weatherManager.curWeather == WeatherDefOf.Clear, $"Got {map.weatherManager.curWeather} during the ban.");
        Ticks(6);
        ctx.Assert(map.weatherManager.curWeather.defName == "Rain", "The rain did not come back.");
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
        ctx.Assert((on.Median - off.Median) * 1000 / 2 <= 3, $"Adds {(on.Median - off.Median) * 500:F2} microseconds a tick for each colony.");
        ctx.Assert(newYear.Longest - Math.Max(off.Longest, jump.Longest) <= 5 && busy.Longest - Math.Max(off.Longest, jump.Longest) <= 5, "A tick was held up by more than 5 ms.");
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
        ctx.Assert(copy + work < 15000, $"Loading added {copy + work:F0} ms.");
        ctx.Assert(noted[0].SequenceEqual(Hours(ctx, Twin)) && noted[1].SequenceEqual(Hours(ctx, Coast)), "A loaded game has different weather.");
    }

    [Then("clearing the box gives both colonies their 1.1 weather back")]
    public static void ClearBox(PickleContext ctx)
    {
        LocalWeatherMod.Settings.NewWeather = false;
        LiveAtmosphere.SettingsChanged();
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
}
