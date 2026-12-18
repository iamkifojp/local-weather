using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class StormScheduleSteps
{
    private static string? ordinaryCalendar;

    private static string FamilyPlan(PickleContext ctx)
    {
        var plan = new StringBuilder();
        var types = new HashSet<StormType>();
        long start = 2L * GenDate.TicksPerYear;
        foreach (var spec in StormFixtureBaseline.DevSites)
        {
            Map map = MapAt(spec.TileId);
            var manager = map.weatherManager;
            var before = (manager.curWeather, manager.curWeatherAge, Duration(map.weatherDecider),
                ScheduledWeather.Current(map), SettlementTimingProbe.getRandState());
            ctx.Require(ScheduledWeather.TryPlan(map.Tile, start, start + 20L * GenDate.TicksPerYear, out var episodes),
                $"No climate for {spec.Code}");
            ctx.Require(TileRain.ForTile(map.Tile) != null && LocalWeatherAPI.TryGetTileClimate(map.Tile, out _) &&
                LocalWeatherAPI.TryGetConditions(map, out _), $"Query failed at {spec.Code}");
            ctx.Assert(before == (manager.curWeather, manager.curWeatherAge, Duration(map.weatherDecider),
                ScheduledWeather.Current(map), SettlementTimingProbe.getRandState()), $"Query changed state at {spec.Code}");
            plan.AppendLine(spec.Code);
            foreach (var e in episodes)
            {
                types.Add(e.Type);
                plan.Append($"{e.Id:x}/{e.Start}/");
                foreach (var stage in e.Stages)
                {
                    ctx.Require(KnownWeather.ForStage(stage.Weather) != null, $"Missing {stage.Weather}");
                    plan.Append($"{stage.Weather}:{stage.Ticks},");
                    if (stage.Weather == StormWeather.Blizzard)
                        ctx.Assert(spec.Code == "4b" && ModsConfig.OdysseyActive, "Blizzard outside the inland trial");
                }
            }
        }
        foreach (var type in Enum.GetValues<StormType>().Where(t => t != StormType.Typhoon))
            ctx.Assert(types.Contains(type) == (type != StormType.Dust || ModsConfig.OdysseyActive), $"Unexpected coverage for {type}");
        return plan.ToString();
    }

    [Given("the ordinary storm family maps are ready", TimeoutSeconds = 300)]
    public static async Task PrepareFamilies(PickleContext ctx)
    {
        StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed,
            StormFixtureBaseline.DevWorldCoverage, StormFixtureBaseline.DevSites[0].TileId);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        StormFixtureBaseline.OpenMaps(ctx, StormFixtureBaseline.DevSites);
        NoIncidents();
        ScheduledWeather.ExtendedTrial = true;
        ScheduledWeather.TrialEnabled = true;
        ordinaryCalendar = FamilyPlan(ctx);
    }

    [Then("the ordinary storm calendars and queries agree", TimeoutSeconds = 120)]
    public static void CheckFamilies(PickleContext ctx)
    {
        ctx.Assert(FamilyPlan(ctx) == ordinaryCalendar, "Changed 20-year plan after loading");
        var band = new StormSegment(1, 1, StormWeather.Rain, 1, 100, true);
        foreach (float temp in new[] { -.5f, -.25f, 0f })
        {
            var def = KnownWeather.ForStage(ScheduledWeather.LocalWeather(band, temp))!;
            ctx.Assert(def.temperatureRange.Includes(temp) == (temp != -.25f) &&
                def.defName == (temp <= -.5f ? "SnowHard" : "Rain"), $"Coastal gap at {temp}");
        }
    }

    [Then("I compare annual rain ranges across regional climates", TimeoutSeconds = 120)]
    public static void RegionalRanges(PickleContext ctx)
    {
        // Spread the sample over tile IDs. Do not replace cold or unsupported sites just to get a number.
        var surface = Find.WorldGrid.Surface;
        var groups = new[] { "TropicalRainforest", "TemperateForest", "BorealForest", "Desert", "ExtremeDesert" };
        foreach (var biome in groups)
        {
            var ids = Enumerable.Range(0, surface.TilesCount)
                .Where(i => !surface.Tiles[i].WaterCovered && surface.Tiles[i].PrimaryBiome?.defName == biome).ToArray();
            const int count = 50;
            ctx.Require(ids.Length >= count, $"Missing {biome} tiles");
            foreach (bool on in new[] { false, true })
            {
                ScheduledWeather.TrialEnabled = on;
                var widths = new List<double>();
                ulong before = SettlementTimingProbe.getRandState();
                for (int i = 0; i < count; i++)
                {
                    var tile = new PlanetTile(ids[(2 * i + 1) * ids.Length / (2 * count)]);
                    if (TileRain.ForTile(tile)?.Range is not { } band ||
                        RainText.Percent(band.Low) == RainText.Percent(band.High)) continue;
                    ctx.Assert(band.Low >= 0 && band.High <= 1 && band.Low <= band.High, $"Invalid range at {tile}");
                    widths.Add((band.High - band.Low) * 100);
                }
                ctx.Assert(before == SettlementTimingProbe.getRandState(), "Range survey advanced game RNG");
                widths.Sort();
                double median = widths.Count == 0 ? double.NaN : (widths[(widths.Count - 1) / 2] + widths[widths.Count / 2]) / 2;
                Log.Message($"[Regional rain] {biome} on={on} available={widths.Count}/{count} medianWidth={median:F2}");
            }
        }
        ScheduledWeather.TrialEnabled = true;
    }

    private sealed class Exposure
    {
        internal readonly HashSet<StormWeather> Entries = [];
        internal int LongestDry, LongestWet, Dark, Daylight, ThunderStarts, WinterStarts;
        internal float ColdestThunder = float.PositiveInfinity;
        internal readonly List<int> AnnualRain = [], AnnualSnow = [];
        private int dry, wet;

        internal void Observe(Map map, WeatherDef weather, int tick)
        {
            if (map.weatherManager.curWeatherAge == 0 && weather.defName is "RainyThunderstorm" or "DryThunderstorm")
            {
                ThunderStarts++;
                ColdestThunder = Math.Min(ColdestThunder, map.mapTemperature.OutdoorTemp);
                if (GenDate.Season(GenTicks.TicksAbs, Find.WorldGrid.LongLatOf(map.Tile)) is Season.Winter or Season.PermanentWinter)
                    WinterStarts++;
            }
            bool liquid = weather.rainRate > 0 && weather.snowRate <= 0;
            if (tick % GenDate.TicksPerYear == 0)
            {
                AnnualRain.Add(0);
                AnnualSnow.Add(0);
                dry = wet = 0;
            }
            if (liquid) AnnualRain[^1]++;
            if (weather.snowRate > 0) AnnualSnow[^1]++;
            dry = liquid || weather.snowRate > 0 ? 0 : dry + 1;
            wet = liquid ? wet + 1 : 0;
            LongestDry = Math.Max(LongestDry, dry);
            LongestWet = Math.Max(LongestWet, wet);
            if (tick % 250 != 0 || GenCelestial.CurCelestialSunGlow(map) <= .6f) return;
            Daylight++;
            map.skyManager.SkyManagerUpdate();
            if (map.skyManager.CurSkyGlow < .6f) Dark++;
        }
    }

    [Then("I compare ordinary storm families against weather without episodes", TimeoutSeconds = 900)]
    public static void CompareFamilies(PickleContext ctx)
    {
        const int years = 5;
        bool increase = false, decrease = false;
        var entered = new HashSet<StormWeather>();
        foreach (var spec in StormFixtureBaseline.DevSites)
        {
            var map = MapAt(spec.TileId);
            RainYear? control = null;
            foreach (bool on in new[] { false, true })
            {
                ScheduledWeather.TrialEnabled = on;
                var estimate = TileRain.ForTile(map.Tile)!;
                if (!on) control = estimate;
                else
                {
                    ctx.Assert(estimate.WithoutEpisodes?.SequenceEqual(control!.Local) == true,
                        $"Unscheduled local forecast changed at {spec.Code}");
                    var chart = new Climograph(map.Tile, estimate);
                    var scale = chart.SharedScale(null);
                    for (int q = 0; q < 4; q++)
                    {
                        if (control!.Local[q].TypicalRain is not double ordinary ||
                            estimate.Local[q].TypicalRain is not double total) continue;
                        increase |= total > ordinary;
                        decrease |= total < ordinary;
                        ctx.Assert(chart.SolidRain(q) == Math.Min(ordinary, total) &&
                            chart.Values(q).Rain == total && total * 100 <= 4 * scale.RainStep,
                            $"Incorrect storm contribution at {spec.Code} Q{q + 1}");
                    }
                }
                var exposure = new Exposure();
                var totals = new Dictionary<string, long>();
                int attempts = 0, vetoes = 0;
                const int seeds = 3;
                for (int seed = 5122; seed < 5122 + seeds; seed++)
                {
                    // Three disjoint five-year blocks after the forecast, paired off/on.
                    var one = Years(map, years, seed, on, exposure: exposure,
                        skipYears: TileRain.StormYears + (seed - 5122) * years);
                    ctx.Assert(wrong == 0, $"Calendar disagreed at {spec.Code} seed {seed}");
                    attempts += starts;
                    vetoes += missed;
                    foreach (var pair in one) totals[pair.Key] = totals.GetValueOrDefault(pair.Key) + pair.Value;
                }
                static double Spread(List<int> counts)
                {
                    double mean = counts.Average();
                    return Math.Sqrt(counts.Average(x => (x - mean) * (x - mean))) * 100 / GenDate.TicksPerYear;
                }
                entered.UnionWith(exposure.Entries);
                long all = totals.Values.Sum();
                double Share(Func<WeatherDef, bool> select) => totals.Where(p => select(Def(p.Key))).Sum(p => p.Value) * 100.0 / all;
                ctx.Assert(wrong == 0 && all == seeds * years * GenDate.TicksPerYear && exposure.Daylight > 0, $"Clock or sky at {spec.Code}: {wrong} mismatches");
                Log.Message($"[Families] {spec.Code} on={on} rain={Share(w => w.rainRate > 0 && w.snowRate <= 0):F2} " +
                    $"snow={Share(w => w.snowRate > 0):F2} dryThunder={Share(w => w.defName == "DryThunderstorm"):F2} " +
                    $"estimate={estimate.Local.Average(p => p.Rain) * 100:F2}/{estimate.Local.Average(p => p.Snow) * 100:F2} " +
                    $"dark={100.0 * exposure.Dark / exposure.Daylight:F2} longestDry={exposure.LongestDry / 2500.0:F1}h " +
                    $"longestRain={exposure.LongestWet / 2500.0:F1}h sd={Spread(exposure.AnnualRain):F2}/{Spread(exposure.AnnualSnow):F2} missed={vetoes}/{attempts} entries={string.Join(",", exposure.Entries)}");
                ctx.Assert(exposure.ColdestThunder >= 0, $"Thunder began below freezing on {spec.Code}");
                string band = "withheld";
                if (estimate.Range is { } range)
                {
                    int inside = exposure.AnnualRain.Count(n => n >= range.Low * GenDate.TicksPerYear && n <= range.High * GenDate.TicksPerYear);
                    band = $"{range.Low * 100:F1}-{range.High * 100:F1} inside={inside}/{exposure.AnnualRain.Count}";
                }
                Log.Message($"[Outlook] {spec.Code} on={on} range={band} winterThunder={exposure.WinterStarts}/{exposure.ThunderStarts} coldest={exposure.ColdestThunder:F2}");
                if (!on) continue;
                double rainError = Share(w => w.rainRate > 0 && w.snowRate <= 0) - 100 * estimate.Local.Average(p => p.Rain);
                double snowError = Share(w => w.snowRate > 0) - 100 * estimate.Local.Average(p => p.Snow);
                ctx.Assert(Math.Abs(rainError) <= 5, $"Rain at {spec.Code} off by {rainError:F3} points");
                if (spec.Code is "4a" or "4b")
                    ctx.Assert(Math.Abs(snowError) <= 5, $"Snow at {spec.Code} off by {snowError:F3} points");
            }
        }
        ctx.Assert(increase && decrease, "Exercise both added and displaced rain");
        foreach (var weather in Enum.GetValues<StormWeather>().Where(w => w != StormWeather.TorrentialRain))
            ctx.Assert(entered.Contains(weather) == (ModsConfig.OdysseyActive || weather is not (StormWeather.Blizzard or StormWeather.Sandstorm)),
                $"Unexpected live stage coverage for {weather}");
    }

    [Given("a fresh year of ordinary storms begins", TimeoutSeconds = 300)]
    public static async Task StartYear(PickleContext ctx)
    {
        StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed,
            StormFixtureBaseline.DevWorldCoverage, StormFixtureBaseline.DevSites[0].TileId);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        StormFixtureBaseline.OpenMaps(ctx, StormFixtureBaseline.DevSites);
        ScheduledWeather.ExtendedTrial = true;
        ScheduledWeather.TrialEnabled = true;
    }

    [Then("I record a full year including the opening and interruptions", TimeoutSeconds = 1150)]
    public static void RecordPlay(PickleContext ctx)
    {
        // No clock jumps, storyteller patches, weather overrides or exclusions. These maps have no player orders.
        var sites = StormFixtureBaseline.DevSites;
        var maps = sites.Select(s => MapAt(s.TileId)).ToArray();
        var counts = new (int Wet, int Frozen, int Forced, int Fire, int Active, int Total)[maps.Length];
        int first = GenTicks.TicksAbs;
        for (int t = 0; t < GenDate.TicksPerYear; t++)
        {
            Find.TickManager.DoSingleTick();
            for (int i = 0; i < maps.Length; i++)
            {
                var map = maps[i];
                if (map.Disposed) continue;
                var weather = map.weatherManager.curWeather;
                ref var count = ref counts[i];
                count.Total++;
                if (weather.snowRate > 0) count.Frozen++;
                else if (weather.rainRate > 0) count.Wet++;
                if (map.fireWatcher.LargeFireDangerPresent) count.Fire++;
                if (map.weatherDecider.ForcedWeather != null) count.Forced++;
                if (ScheduledWeather.Current(map) != null) count.Active++;
            }
            if ((t + 1) % GenDate.TicksPerQuadrum == 0)
                Log.Message($"[Storm year] elapsed {(t + 1) / GenDate.TicksPerDay} days");
        }
        for (int i = 0; i < maps.Length; i++)
        {
            var c = counts[i];
            Log.Message($"[Storm year] {sites[i].Code} first={first} total={c.Total} wet={c.Wet} frozen={c.Frozen} forced={c.Forced} fire={c.Fire} scheduled={c.Active}");
            ctx.Assert(c.Total == GenDate.TicksPerYear, $"Incomplete map year at {sites[i].Code}");
        }
        ctx.Assert(StormStagePatch.IsActive && GenTicks.TicksAbs - first == GenDate.TicksPerYear, "Interrupted clock or hook");
    }
}
