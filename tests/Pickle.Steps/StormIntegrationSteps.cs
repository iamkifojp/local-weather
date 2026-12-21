using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Task 11i-1: the shipped path. The player's settings decide here, not the trial switches.</summary>
public static partial class StormScheduleSteps
{
    private static LocalWeatherSettings Choices => LocalWeatherMod.Settings;
    private static int inlandTile, steadyTile;

    [Given("three colonies play with the default storm settings", TimeoutSeconds = 400)]
    public static async Task DefaultColonies(PickleContext ctx)
    {
        Choices.ResetAll();
        StormSwitches.TestsDecide = false;
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed, StormFixtureBaseline.DevWorldCoverage, Coast);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        ElapsedWeatherMatrix.ConfigureAnomaly(ctx);
        NoIncidents();
        var surface = Find.WorldGrid.Surface;
        // The widest and narrowest day-to-day temperatures on flat land, so the two colonies must differ.
        var flat = Enumerable.Range(0, surface.TilesCount).Where(i => i != Coast && surface.Tiles[i] is { WaterCovered: false, hilliness: Hilliness.Flat } &&
                TileFinder.IsValidTileForNewSettlement(new PlanetTile(i)) && TemperatureExtremes.TryMultiplier(new(i), out _))
            .Select(i => (i, m: TemperatureExtremes.TryMultiplier(new(i), out float m) ? m : 1f)).OrderBy(x => x.m).ToList();
        // Some biomes have never had a rain estimate. One that lacks it only with the new features on is a fault.
        bool Estimated(int i)
        {
            if (TileRain.ForTile(new(i), out _, out string? why) != null) return true;
            Choices.RegionalStorms = Choices.TemperatureVariation = false;
            bool before = TileRain.ForTile(new(i)) != null;
            Choices.RegionalStorms = Choices.TemperatureVariation = true;
            Log.Message($"[Storm integration] {i} {surface.Tiles[i].PrimaryBiome.defName} has no estimate: {why}, with the new features off: {before}");
            ctx.Assert(!before, $"{i} lost its rain estimate to the new features");
            return false;
        }
        var steady = flat.First(x => Estimated(x.i));
        var inland = Enumerable.Reverse(flat).First(x => Estimated(x.i));
        (steadyTile, inlandTile) = (steady.i, inland.i);
        Land(inlandTile);
        Land(steadyTile);
        foreach (Map map in Find.Maps) Ordinary(map, "Clear");
        WarmStart();
        Log.Message($"[Storm integration] coast {Coast}, inland {inlandTile} m={inland.m:F2}, steady {steadyTile} m={steady.m:F2}");
        ctx.Require(Find.Maps.Count == 3 && ScheduledWeather.IsActive, "Three colonies with storms on by default");
    }

    private static readonly FieldInfo[] Storm = new[]
    {
        "RegionalStorms", "Typhoons", "Tornadoes", "StormWind", "StormColours", "StormDimming", "HeavyThunderRain",
        "StormFloods", "FloodSeasons", "TemperatureVariation", "IncidentStrength",
    }.Select(n => AccessTools.DeclaredField(typeof(LocalWeatherSettings), n)).ToArray();

    private static Dictionary<string, bool> Reach() => new()
    {
        ["RegionalStorms"] = ScheduledWeather.IsActive && ScheduledWeather.ExtendedTrial,
        ["Typhoons"] = ScheduledWeather.TyphoonTrial,
        ["Tornadoes"] = TyphoonTornado.TrialEnabled && TornadoLetter.Enabled,
        ["StormWind"] = StormPresentationState.WindTrialEnabled,
        ["StormColours"] = StormPresentationState.VisualTrialEnabled,
        ["StormDimming"] = StormPresentationState.DimmingTrialEnabled,
        ["HeavyThunderRain"] = StormPresentationState.HeavyRainTrialEnabled,
        ["StormFloods"] = RiverFlood.EpisodeTrialEnabled,
        ["FloodSeasons"] = RiverFlood.SeasonTrialEnabled,
        ["TemperatureVariation"] = TemperatureExtremes.VariationEnabled,
        ["IncidentStrength"] = TemperatureExtremes.IncidentsEnabled,
    };

    [Then("every storm switch and API only reach the features they name")]
    public static void Switches(PickleContext ctx)
    {
        string[] alone = ["FloodSeasons", "TemperatureVariation", "IncidentStrength"];
        ctx.Assert(Reach().Values.All(on => on) && TyphoonWorldLayer.TrialEnabled && !StormPresentationState.WindBoundedToTask10,
            $"Off by default: {string.Join(", ", Reach().Where(x => !x.Value).Select(x => x.Key))}");
        foreach (FieldInfo field in Storm)
        {
            field.SetValue(Choices, false);
            var off = Reach().Where(x => !x.Value).Select(x => x.Key).ToHashSet();
            var expected = field.Name == "RegionalStorms" ? Storm.Select(f => f.Name).Except(alone).ToHashSet() : [field.Name];
            ctx.Assert(off.SetEquals(expected) && Choices.Preset == WeatherPreset.Balanced,
                $"{field.Name} off also changed {string.Join(", ", off)}, preset {Choices.Preset}");
            field.SetValue(Choices, true);
        }
        const WeatherCapabilities play = WeatherCapabilities.RegionalStorms | WeatherCapabilities.Typhoons |
            WeatherCapabilities.TemperatureVariation | WeatherCapabilities.TemperatureIncidents;
        ctx.Assert((LocalWeatherAPI.Capabilities.Active & play) == play, $"Capabilities {LocalWeatherAPI.Capabilities}");
        Choices.ApplyPreset(WeatherPreset.ApiOnly);
        ctx.Assert(Reach().Values.All(on => !on) && !TyphoonWorldLayer.TrialEnabled && (LocalWeatherAPI.Capabilities.Active & play) == 0 &&
            LocalWeatherAPI.TryGetStormClimate(new(Coast), out var still) && still.Summer.Climate != 0 && still.Summer.Active == 0,
            "API only left a storm feature on or lost the climate query");
        Run(3);
        ctx.Assert(Find.Maps.All(m => !ScheduledWeather.TryGetActiveEffect(m, out _)), "API only runs a storm");
        Choices.ApplyPreset(WeatherPreset.Balanced);
        ctx.Assert(Reach().Values.All(on => on), "Leaving API only should bring the choices back");
    }

    private static readonly Func<GameConditionManager, float> Aggregate =
        AccessTools.MethodDelegate<Func<GameConditionManager, float>>(AccessTools.Method(typeof(GameConditionManager), "AggregateTemperatureOffset"));
    private static float Sum(Map map) => Aggregate(map.gameConditionManager);

    [Then("temperatures and incidents follow each colony's own climate", TimeoutSeconds = 120)]
    public static void Temperatures(PickleContext ctx)
    {
        var temperatures = Find.World.tileTemperatures;
        foreach (int id in new[] { Coast, inlandTile, steadyTile })
        {
            PlanetTile tile = new(id);
            ctx.Require(TileStormReader.TryRead(tile, out var inputs, out _) && TemperatureRange.TryModel(inputs.Belt, inputs.Inland, out _), "No climate");
            TemperatureRange.TryModel(inputs.Belt, inputs.Inland, out var model);
            ctx.Assert(TemperatureExtremes.VariationFor(tile) == model.Variation, $"{id} uses {TemperatureExtremes.VariationFor(tile)}, calibrated {model.Variation}");
            var landing = LandingTemperature.ForTile(tile)!;
            for (int t = 5000; t < GenDate.TicksPerYear; t += 47_000)
            {
                int tick = GenTicks.TicksAbs + t;
                float on = temperatures.OffsetFromDailyRandomVariation(tile, tick), whole = temperatures.OutdoorTemperatureAt(tile, tick);
                float before = landing(tick);
                Choices.TemperatureVariation = false;
                float off = temperatures.OffsetFromDailyRandomVariation(tile, tick), plain = temperatures.OutdoorTemperatureAt(tile, tick);
                Choices.TemperatureVariation = true;
                ctx.Assert(Math.Abs(on - off * model.Variation) < 1e-4f && before == on && Math.Abs(whole - plain - (on - off)) < 1e-3f,
                    $"{id} at {tick}: {off} → {on} (m {model.Variation}), landing {before}, outdoor {plain} → {whole}");
            }

            // Each incident's own ramp, sampled going in, at full strength and going out.
            Map map = MapAt(id);
            foreach (var (def, full) in new[] { (GameConditionDefOf.HeatWave, model.HeatWave), (GameConditionDefOf.ColdSnap, model.ColdSnap),
                (GameConditionDefOf.VolcanicWinter, model.VolcanicWinter) })
            {
                var condition = GameConditionMaker.MakeCondition(def, 20 * Day);
                map.gameConditionManager.RegisterCondition(condition);
                int began = condition.startTick;
                foreach (int age in new[] { condition.TransitionTicks / 3, 10 * Day, 20 * Day - condition.TransitionTicks / 4 })
                {
                    condition.startTick = GenTicks.TicksGame - age;
                    float on = condition.TemperatureOffset(), sum = Sum(map);
                    Choices.IncidentStrength = false;
                    float off = condition.TemperatureOffset();
                    Choices.IncidentStrength = true;
                    ctx.Assert(Math.Abs(on - off * TemperatureExtremes.IncidentFor(map)) < 1e-3f && Math.Abs(sum - on) < 1e-4f &&
                        (age != 10 * Day || Math.Abs(on - full) < .01f), $"{id} {def.defName} at age {age}: {off} → {on}, sum {sum}, full {full}");
                    ctx.Assert(Find.Maps.Where(m => m != map).All(m => Sum(m) == 0f), "Another colony felt it");
                }
                condition.startTick = began;
                map.gameConditionManager.ActiveConditions.Remove(condition);
            }
            // Odyssey's deep freeze shares the cold snap's class and keeps the game's strength.
            if (DefDatabase<GameConditionDef>.GetNamedSilentFail("DeepFreeze") is { } freeze)
            {
                var condition = GameConditionMaker.MakeCondition(freeze, 20 * Day);
                map.gameConditionManager.RegisterCondition(condition);
                condition.startTick = GenTicks.TicksGame - 10 * Day;
                float on = condition.TemperatureOffset();
                Choices.IncidentStrength = false;
                ctx.Assert(on != 0f && on == condition.TemperatureOffset(), $"Deep freeze changed to {on}");
                Choices.IncidentStrength = true;
                map.gameConditionManager.ActiveConditions.Remove(condition);
            }
            Log.Message($"[Storm integration] {id} m={model.Variation:F2} heat {model.HeatWave:F1} cold {model.ColdSnap:F1} volcanic {model.VolcanicWinter:F1}");
        }
        ctx.Assert(TemperatureExtremes.VariationFor(PlanetTile.Invalid) == 1f && TemperatureExtremes.IncidentFor(null) == 1f, "Unknown places should keep the game's temperatures");
        Find.World.tileTemperatures.ClearCaches();
    }

    [Then("the storm climate query, rain estimate and forecast access agree with the settings", TimeoutSeconds = 200)]
    public static void Queries(PickleContext ctx)
    {
        var rand = SettlementTimingProbe.getRandState();
        foreach (int id in new[] { Coast, inlandTile, steadyTile })
        {
            PlanetTile tile = new(id);
            ctx.Assert(LocalWeatherAPI.TryGetStormClimate(tile, out var s) && s.HasTemperatureOffsets && s.HeatWaveCelsius > 0 && s.ColdSnapCelsius < 0, $"{id} has no storm climate");
            foreach (var season in new[] { s.Spring, s.Summer, s.Autumn, s.Winter })
                ctx.Assert((season.Climate & ~season.Available) == 0 && season.Active == (season.Climate & season.Supported), $"{id}: {season}");
            Log.Message($"[Storm integration] {id} {s}");
            var year = TileRain.ForTile(tile);
            Choices.TemperatureVariation = false;
            var calm = TileRain.ForTile(tile);
            Choices.TemperatureVariation = true;
            Choices.RegionalStorms = false;
            var ordinary = TileRain.ForTile(tile);
            Choices.RegionalStorms = true;
            ctx.Require(year != null && calm != null && ordinary != null, $"{id} has no rain estimate");
            // The year without Local Weather must not notice our own temperature setting.
            for (int q = 0; q < 4; q++)
                ctx.Assert(year!.Absent[q].Reliable == calm!.Absent[q].Reliable &&
                    Math.Abs((year.Absent[q].TypicalRain ?? 0) - (calm.Absent[q].TypicalRain ?? 0)) < .002,
                    $"{id} quarter {q}: {year.Absent[q]} vs {calm.Absent[q]}");
            ctx.Assert(year!.WithoutEpisodes != null && ordinary!.WithoutEpisodes == null, "The estimate ignores the storm setting");
        }
        ctx.Assert(rand.Equals(SettlementTimingProbe.getRandState()), "A query moved the game's random numbers");
        ctx.Assert(!LocalWeatherAPI.TryGetStormClimate(PlanetTile.Invalid, out _) &&
            !Task.Run(() => LocalWeatherAPI.TryGetStormClimate(new(Coast), out _)).Result, "Invalid tile or thread should be unavailable");

        PlanetTile here = new(Coast);
        var read = AccessTools.Method(AccessTools.Inner(typeof(WeatherTab), "Site"), "Read");
        object site = read.Invoke(null, [here, null])!;
        string? Row(int i) => (string?)AccessTools.Method(site.GetType(), "Row").Invoke(site, [i]);
        string[] open = Enumerable.Range(0, 9).Select(i => Row(i) ?? "").ToArray();
        WeatherAccessRequest asked = default;
        try
        {
            LocalWeatherAPI.InformationAccess = r =>
            {
                asked = r;
                return r.Section == WeatherSection.Quarters ? WeatherAccess.Locked("Needs a weather station")
                    : r.Section == WeatherSection.WetAndDrySeasons ? WeatherAccess.Hidden : WeatherAccess.Shown;
            };
            ctx.Assert(Row(4) == "Needs a weather station" && Row(5) == null && Row(2) == null && Row(1) != open[1] && Row(1)!.EndsWith(RainText.WithRange("", TileRain.ForTile(here)!, false)) && Row(3) == open[3],
                "The tab should lock the quarters, give the yearly average instead of their range, hide the seasons and keep the rest");
            ctx.Assert(asked is { ChoosingSite: false, PlayerTechLevel: TechLevel.Industrial } && asked.Tile == here, $"Asked {asked}");
            LocalWeatherAPI.InformationAccess = r => r.Section == WeatherSection.YearlyRain ? WeatherAccess.Hidden : WeatherAccess.Shown;
            ctx.Assert(Row(1) is { } trait && !trait.Contains('%') && Row(3) == null, $"Rain numbers leaked: {Row(1)}");
            LocalWeatherAPI.InformationAccess = _ => WeatherAccess.Hidden;
            ctx.Assert(!WeatherInformation.AnyShown(here), "A fully hidden forecast should hide the tab");
            LocalWeatherAPI.InformationAccess = null;
            ctx.Assert(Enumerable.Range(0, 9).All(i => (Row(i) ?? "") == open[i]), "Unlocking should bring everything back");
        }
        finally { LocalWeatherAPI.InformationAccess = null; }
        LocalWeatherAPI.ForecastHours = 999;
        int most = LocalWeatherAPI.ForecastHours;
        LocalWeatherAPI.ForecastHours = -1;
        int least = LocalWeatherAPI.ForecastHours;
        LocalWeatherAPI.ForecastHours = TyphoonWorldLayer.DefaultAhead;
        ctx.Assert(most == 120 && least == 0 && LocalWeatherAPI.ForecastHours == TyphoonWorldLayer.DefaultAhead, $"Forecast hours {least}–{most}");
    }

    [Then("a new colony's own tile has no typhoon stripes for its first 8 days", TimeoutSeconds = 200)]
    public static void Spared(PickleContext ctx)
    {
        var passes = TileTyphoons.Between(new(Coast), First, First + 20 * TyphoonSchedule.Year);
        ctx.Require(passes.Count > 0, "No typhoon reaches the coast in 20 years");
        var pass = passes.OrderByDescending(p => p.Strength).First();
        Log.Message($"[Storm integration] {passes.Count} passes in 20 years, strongest {pass.Strength:F2}");
        var settled = AccessTools.FieldRefAccess<TickManager, int>("lastSettleTicksInt");
        int original = settled(Find.TickManager);
        SetAbs(pass.Arrival + 2 * Hour);
        long now = GenTicks.TicksAbs;
        var old = TileTyphoons.Footprint(now, 6 * Hour);
        long oldKey = TileTyphoons.GraceKey;
        Find.TickManager.ResetSettlementTicks();
        var clock = Stopwatch.StartNew();
        var spared = TileTyphoons.Footprint(now, 6 * Hour);
        double ms = clock.Elapsed.TotalMilliseconds;
        long newKey = TileTyphoons.GraceKey;
        settled(Find.TickManager) = original;
        var colonies = Find.Maps.Select(m => m.Tile.tileId).ToHashSet();
        ctx.Assert(old.Any(t => t.Tile == Coast) && spared.All(t => t.Tile != Coast) && oldKey == 0 && newKey != 0 &&
            spared.Count == old.Count(t => !colonies.Contains(t.Tile)), $"Stripes {old.Count} → {spared.Count}, keys {oldKey}, {newKey}");
        Log.Message($"[Storm integration] stripes {old.Count} → {spared.Count}, redraw scan {ms:F1} ms");
        TyphoonWorldLayer.Draw();
        var held = AccessTools.DeclaredField(typeof(TyphoonWorldLayer), "current");
        ctx.Assert(held.GetValue(null) != null, "The stripes should draw with default settings");
        Choices.Typhoons = false;
        TyphoonWorldLayer.Draw();
        Choices.Typhoons = true;
        ctx.Assert(held.GetValue(null) == null, "Typhoons off should clear the stripes");
    }

    private static int Warnings() => Find.Archive.ArchivablesListForReading.OfType<Letter>()
        .Count(l => l.Label.RawText == "LocalWeather_TornadoLetter".Translate().CapitalizeFirst());

    [When("a typhoon core brings tornadoes to a colony", TimeoutSeconds = 300)]
    public static void BringTornadoes(PickleContext ctx)
    {
        Map map = MapAt(Coast);
        Prefs.AutomaticPauseMode = AutomaticPauseMode.Never;
        WarmStart();
        int before = Warnings();
        long start = GenTicks.TicksAbs;
        HoldCore(map, start, start + 40 * Hour);
        // Numbers follow map area, so this small map gets one of its own. Two more take the same path by hand.
        for (int i = 0; i < 12 * Hour && Ours(map).Count == 0; i++) Find.TickManager.DoSingleTick();
        ctx.Require(Ours(map).Count == 1 && Warnings() - before == 1, $"{Ours(map).Count} scheduled tornadoes, {Warnings() - before} letters");
        int formed = 1;
        for (int seed = 70; seed < 90 && formed < 3; seed++)
            if (TyphoonTornado.TrySpawn(map, seed) is { } more) { TornadoLetter.Formed(map, more, StormType.Typhoon); formed++; }
        float lively = map.windManager.WindSpeed;
        Log.Message($"[Storm integration] {formed} tornadoes, {Warnings() - before} letters, {map.weatherManager.curWeather.defName}, wind {lively:F2}");
        ctx.Assert(formed == 3 && Warnings() - before == 1, $"{formed} tornadoes sent {Warnings() - before} letters");
        var letter = Find.LetterStack.LettersListForReading.Last(l => l.def == LetterDefOf.ThreatBig);
        ctx.Assert(letter.lookTargets.PrimaryTarget.Thing is Tornado, "The letter should jump to the tornado");
        ctx.Assert(map.weatherManager.curWeather.defName == "RainyThunderstorm" && StormPresentationState.CurrentVisual(map) != StormVisualSample.Neutral,
            "The storm is not running with its colours");
    }

    [Then("one letter warns of them")]
    public static void OneLetter(PickleContext ctx) =>
        ctx.Assert(Warnings() == 1 && Find.LetterStack.LettersListForReading.Count(l => l.def == LetterDefOf.ThreatBig) == 1, $"{Warnings()} letters");

    [Then("the same storm sends no second letter and its tornadoes end with the setting", TimeoutSeconds = 200)]
    public static void NoSecondLetter(PickleContext ctx)
    {
        ctx.Assert(!StormSwitches.TestsDecide && Warnings() == 1, $"After loading: {Warnings()} letters");
        Map map = MapAt(Coast);
        Run(2);
        ctx.Require(ScheduledWeather.Current(map) is { Type: StormType.Typhoon }, "The storm did not resume");
        var extra = TyphoonTornado.TrySpawn(map, 77);
        ctx.Require(extra != null, "No room for another tornado");
        TornadoLetter.Formed(map, extra!, StormType.Typhoon);
        ctx.Assert(Warnings() == 1, "Loading repeated the warning");
        // A different storm, later, warns again.
        ctx.Require(Ours(map).Count > 0, "No tornado left to end");
        Choices.RegionalStorms = false;
        Run(130);
        ctx.Assert(Ours(map).Count == 0 && !ScheduledWeather.TryGetActiveEffect(map, out _), "Turning storms off left a tornado");
        Choices.RegionalStorms = true;
        SetAbs(GenTicks.TicksAbs + 3 * Day);
        HoldCore(map, GenTicks.TicksAbs, GenTicks.TicksAbs + 12 * Hour);
        Run(4);
        var next = TyphoonTornado.TrySpawn(map, 78);
        TornadoLetter.Formed(map, next!, StormType.Typhoon);
        ctx.Assert(Warnings() == 2, $"The next storm should warn once, {Warnings()} letters in all");
        ScheduledWeather.PlanOverride = null;
        Choices.Tornadoes = false;
        ctx.Assert(!TornadoLetter.Enabled, "The letter outlived its setting");
        Choices.Tornadoes = true;
        foreach (var t in Ours(map)) t.Destroy();
    }

    [Then("I measure what storms cost one and three colonies", TimeoutSeconds = 600)]
    public static void StormCost(PickleContext ctx)
    {
        double Measure(bool on)
        {
            if (on) Choices.ResetStorms();
            else foreach (FieldInfo field in Storm) field.SetValue(Choices, false);
            Run(30);
            var clock = Stopwatch.StartNew();
            Run(600);
            return clock.Elapsed.TotalMilliseconds / 600;
        }
        void Report(string name)
        {
            List<double> off = [], on = [];
            Measure(true);
            for (int i = 0; i < 8; i++)
            {
                // Alternate which goes first, so warming up favours neither.
                if (i % 2 == 0) { off.Add(Measure(false)); on.Add(Measure(true)); }
                else { on.Add(Measure(true)); off.Add(Measure(false)); }
            }
            double a = off.OrderBy(x => x).Skip(3).Take(2).Average(), b = on.OrderBy(x => x).Skip(3).Take(2).Average();
            Log.Message($"[Storm integration] cost {name}: off {a:F3} ms/tick ({off.Min():F3}-{off.Max():F3}), on {b:F3} ({on.Min():F3}-{on.Max():F3}), {(b / a - 1) * 100:+0.0;-0.0}%");
        }
        foreach (Map map in Find.Maps) Ordinary(map, "Clear");
        Report($"{Find.Maps.Count} colonies");
        Map keep = MapAt(Coast);
        AbandonSafely(MapAt(inlandTile), keep);
        AbandonSafely(MapAt(steadyTile), keep);
        Report($"{Find.Maps.Count} colony");
        Choices.ResetStorms();
        ctx.Assert(ScheduledWeather.IsActive, "Storms should be back on");
    }

    // ---- Codex review of 11i-1 ----

    [Then("overlapping storms over a colony each send their own letter")]
    public static void OverlappingLetters(PickleContext ctx)
    {
        Map map = MapAt(Coast);
        map.windManager.WindManagerTick();
        long t = GenTicks.TicksAbs + 10;
        ulong a = nextEp++, b = nextEp++;
        // A, then B over the top of it, then A again. Both episodes span the whole time.
        ScheduledWeather.PlanOverride = (tile, now) => tile.tileId != Coast && tile.tileId != steadyTile || now < t || now >= t + 12 * Hour ? null
            : new StormSegment(now >= t + 4 * Hour && now < t + 8 * Hour ? b : a, 1, StormWeather.RainyThunderstorm,
                t + (now - t) / (4 * Hour) * 4 * Hour, t + ((now - t) / (4 * Hour) + 1) * 4 * Hour, false, StormType.Typhoon, 1f, t, t + 12 * Hour, 4, t);
        int before = Warnings(), step = 0;
        void Form(Map where, long at, int expected)
        {
            SetAbs(at);
            Run(2);
            var tornado = TyphoonTornado.TrySpawn(where, 200 + step++);
            ctx.Require(tornado != null, "No room for a tornado");
            TornadoLetter.Formed(where, tornado!, StormType.Typhoon);
            ctx.Assert(Warnings() - before == expected, $"Tornado {step}: {Warnings() - before} letters, expected {expected}");
            foreach (var x in Ours(where)) x.Destroy();
        }
        Form(map, t + Hour, 1);
        Form(map, t + 5 * Hour, 2);
        Form(map, t + 6 * Hour, 2);
        Form(map, t + 9 * Hour, 2);
        // The other colony meets storm A later, and was warned of it already.
        Form(MapAt(steadyTile), t + 10 * Hour, 2);
        ScheduledWeather.PlanOverride = null;
    }

    [Then("a new colony's spared typhoon is left out of its storm history")]
    public static void SparedHistory(PickleContext ctx)
    {
        PlanetTile coast = new(Coast);
        var passes = TileTyphoons.Between(coast, First, First + 20 * TyphoonSchedule.Year);
        ctx.Require(passes.Count > 0, "No typhoon reaches the coast");
        var settled = AccessTools.FieldRefAccess<TickManager, int>("lastSettleTicksInt");
        int original = settled(Find.TickManager);
        var pass = passes[0];
        long at = pass.Arrival + 2 * Hour;
        SetAbs(at);
        ctx.Assert(ScheduledWeather.ColonySegmentAt(coast, at) is { Type: StormType.Typhoon } old && ScheduledWeather.SegmentAt(coast, at) == old, "The typhoon should be the colony's storm");
        Run(2);
        ctx.Assert(ScheduledWeather.Current(MapAt(Coast))?.Episode == ScheduledWeather.ColonySegmentAt(coast, GenTicks.TicksAbs)?.Episode, "The map and its history disagree");
        Find.TickManager.ResetSettlementTicks();
        Run(2);
        ctx.Assert(ScheduledWeather.ColonySegmentAt(coast, at)?.Type != StormType.Typhoon && ScheduledWeather.SegmentAt(coast, at)?.Type == StormType.Typhoon &&
            ScheduledWeather.Current(MapAt(Coast))?.Episode == ScheduledWeather.ColonySegmentAt(coast, GenTicks.TicksAbs)?.Episode, "The spared typhoon is in the history");
        settled(Find.TickManager) = original;
    }

    [Then("the Terrain line and tooltip keep back locked rain numbers")]
    public static void LockedTerrain(PickleContext ctx)
    {
        PlanetTile tile = new(Coast);
        var year = TileRain.ForTile(tile)!;
        string[] quarters = Enumerable.Range(0, 4).Select(i => RainText.Quarter(year, i)).ToArray();
        string average = "LocalWeather_AnnualRain".Translate(RainText.Percent(RainText.Annual(year)!.Value));
        string range = RainText.WithRange("", year), yearly = RainText.WithRange("", year, false);
        var read = AccessTools.Method(AccessTools.Inner(typeof(WeatherTab), "Site"), "Read");
        object site = read.Invoke(null, [tile, null])!;
        string Row(int i) => (string?)AccessTools.Method(site.GetType(), "Row").Invoke(site, [i]) ?? "";
        ctx.Assert(TileWeatherReadout.TryFormatAllowed(tile, tile.Tile, out string openLine, out string openTip) &&
            openLine.EndsWith(range) && openTip.Contains(average) && quarters.All(openTip.Contains), $"Open: {openLine} / {openTip}");
        try
        {
            foreach (var kept in new[] { WeatherAccess.Hidden, WeatherAccess.Locked("Needs a weather station") })
                foreach (bool fallback in new[] { false, true })
                    foreach (var (hideYear, hideQuarters) in new[] { (false, true), (true, false), (true, true) })
                    {
                        LocalWeatherAPI.InformationAccess = q => q.Section == WeatherSection.YearlyRain && hideYear ||
                            q.Section == WeatherSection.Quarters && hideQuarters ? kept : WeatherAccess.Shown;
                        if (!TileWeatherReadout.TryFormatAllowed(tile, tile.Tile, out string line, out string tip, fallback))
                        {
                            ctx.Assert(fallback, "No Terrain line");
                            continue;
                        }
                        string state = $"{kept.Kind}, fallback {fallback}, year kept {hideYear}, quarters kept {hideQuarters}: {line} / {tip}";
                        ctx.Assert(tip.Contains(average) == !hideYear && quarters.All(x => tip.Contains(x) == !hideQuarters), state);
                        ctx.Assert(fallback ? !line.Contains('%') : hideYear ? !line.Contains('%') : line.EndsWith(yearly), state);
                        ctx.Assert(Row(1) == TileWeatherReadoutLine(tile), $"The Weather tab differs: {Row(1)}");
                    }
        }
        finally { LocalWeatherAPI.InformationAccess = null; }
        ctx.Assert(TileWeatherReadout.TryFormatAllowed(tile, tile.Tile, out string again, out string tipAgain) && again == openLine && tipAgain == openTip,
            "Unlocking should bring everything back");
        Log.Message($"[Storm integration] terrain open '{openLine}', quarters kept back '{yearly}'");
    }

    private static string TileWeatherReadoutLine(PlanetTile tile) =>
        TileWeatherReadout.TryFormatAllowed(tile, tile.Tile, out string line, out _) ? line : "";

    /// <summary>The offset with the setting on over the game's own.</summary>
    private static float Strength(GameCondition condition)
    {
        float on = condition.TemperatureOffset();
        Choices.IncidentStrength = false;
        float off = condition.TemperatureOffset();
        Choices.IncidentStrength = true;
        return on / off;
    }

    [Then("quests, pocket maps and orbit keep the right temperature strength", TimeoutSeconds = 200)]
    public static void QuestsAndPlaces(PickleContext ctx)
    {
        GameCondition Aged(GameCondition c) { c.startTick = GenTicks.TicksGame - 10 * Day; return c; }
        foreach (bool world in new[] { false, true })
        {
            // The game's own quest part starts it, on one colony or on the whole world.
            var condition = GameConditionMaker.MakeCondition(GameConditionDefOf.ColdSnap, 20 * Day);
            var part = new QuestPart_GameCondition
            {
                inSignal = "LocalWeatherTest", quest = Quest.MakeRaw(), gameCondition = condition, targetWorld = world,
                mapParent = MapAt(inlandTile).Parent, sendStandardLetter = false,
            };
            part.Notify_QuestSignalReceived(new Signal("LocalWeatherTest"));
            var manager = world ? Find.World.gameConditionManager : MapAt(inlandTile).gameConditionManager;
            ctx.Require(manager.ActiveConditions.Contains(condition), "The quest did not start its cold snap");
            float strength = Strength(Aged(condition)), expected = world ? 1f : TemperatureExtremes.IncidentFor(MapAt(inlandTile));
            ctx.Assert(Math.Abs(strength - expected) < 1e-4f, $"Quest cold snap, world {world}: {strength}, expected {expected}");
            manager.ActiveConditions.Remove(condition);
        }

        Map surface = MapAt(Coast);
        IntVec3 entrance = surface.AllCells.First(cell => CellRect.CenteredOn(cell, 1).All(c => c.InBounds(surface) && c.Standable(surface) && !c.Roofed(surface)));
        var hatch = (AncientHatch)GenSpawn.Spawn(ThingDef.Named("AncientHatch"), entrance, surface);
        Map pocket = hatch.GetOtherMap();
        var layer = Find.WorldGrid.Orbit;
        PlanetTile high = Enumerable.Range(0, layer.TilesCount).Select(i => new PlanetTile(i, layer)).First(x => !Find.WorldObjects.AnyMapParentAt(x));
        var asteroid = DefDatabase<WorldObjectDef>.GetNamed("AsteroidBasic");
        Map orbit = GetOrGenerateMapUtility.GetOrGenerateMap(high, asteroid.overrideMapSize ?? new IntVec3(150, 1, 150), asteroid);
        foreach (Map map in new[] { pocket, orbit })
        {
            var condition = GameConditionMaker.MakeCondition(GameConditionDefOf.HeatWave, 20 * Day);
            map.gameConditionManager.RegisterCondition(condition);
            ctx.Assert(Strength(Aged(condition)) == 1f && TemperatureExtremes.VariationFor(map.Tile) == 1f, $"{map} changed");
            map.gameConditionManager.ActiveConditions.Remove(condition);
        }
        PocketMapUtility.DestroyPocketMap(pocket);
        hatch.DeSpawn();
        AbandonSafely(orbit, surface);
    }

    private static readonly Dictionary<int, (GameConditionDef Def, int Start, float Strength)> building = [];

    [When("a heat wave and a cold snap are still building up")]
    public static void BuildUp(PickleContext ctx)
    {
        building.Clear();
        foreach (var (id, def) in new[] { (inlandTile, GameConditionDefOf.HeatWave), (steadyTile, GameConditionDefOf.ColdSnap) })
        {
            Map map = MapAt(id);
            var condition = GameConditionMaker.MakeCondition(def, 20 * Day);
            map.gameConditionManager.RegisterCondition(condition);
            condition.startTick = GenTicks.TicksGame - condition.TransitionTicks / 3;
            building[id] = (def, condition.startTick, TemperatureExtremes.IncidentFor(map));
        }
        ctx.Assert(building[inlandTile].Strength > 1.5f * building[steadyTile].Strength, "The two colonies should differ");
    }

    [Then("both go on building up at their own colony's strength")]
    public static void BuildUpContinues(PickleContext ctx)
    {
        foreach (var (id, (def, start, strength)) in building)
        {
            Map map = MapAt(id);
            var condition = map.gameConditionManager.ActiveConditions.Single(c => c.def == def);
            ctx.Assert(condition.startTick == start && condition.TicksPassed < condition.TransitionTicks, "The build-up did not survive the save");
            float full = def == GameConditionDefOf.HeatWave ? 17f : -20f;
            for (int i = 0; i < 3; i++)
            {
                float expected = full * strength * condition.TicksPassed / condition.TransitionTicks, actual = condition.TemperatureOffset();
                ctx.Assert(Math.Abs(actual - expected) < .02f && Math.Abs(Sum(map) - actual) < 1e-4f, $"{id} {def.defName}: {actual}, expected {expected}, sum {Sum(map)}");
                Run(500);
            }
            Log.Message($"[Storm integration] {id} {def.defName} after loading: {condition.TemperatureOffset():F2} at {condition.TicksPassed}/{condition.TransitionTicks}, strength {strength:F2}");
        }
    }

    private static float[] oldPlanet = [];

    [When("another planet replaces this one", TimeoutSeconds = 400)]
    public static async Task AnotherPlanet(PickleContext ctx)
    {
        oldPlanet = Enumerable.Range(0, Find.WorldGrid.Surface.TilesCount).Select(i => TemperatureExtremes.VariationFor(new(i))).ToArray();
        await StormFixtureSteps.GenerateWorldAndStart(ctx, "local-weather-parity-beta", 1f, EarthForest);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
    }

    [Then("temperatures follow the new planet's climate")]
    public static void NewPlanet(PickleContext ctx)
    {
        int land = 0, both = 0, moved = 0;
        for (int i = 0; i < Find.WorldGrid.Surface.TilesCount; i += 7)
        {
            PlanetTile tile = new(i);
            if (!TileStormReader.TryRead(tile, out var inputs, out _) || !TemperatureRange.TryModel(inputs.Belt, inputs.Inland, out var model)) continue;
            land++;
            float now = TemperatureExtremes.VariationFor(tile);
            ctx.Assert(now == model.Variation, $"{i}: {now}, expected {model.Variation}");
            // The new planet is larger. Only a tile that had a different number before can show an old one being kept.
            if (i >= oldPlanet.Length) continue;
            both++;
            if (Math.Abs(oldPlanet[i] - now) > .01f) moved++;
        }
        ctx.Assert(land > 1000 && moved > 1000, $"Only {moved} of {both} shared tiles changed");
        Log.Message($"[Storm integration] new planet: {land} land tiles match its climate, {moved} of the {both} also on the old planet changed");
    }
}

public static partial class WeatherOddsSteps
{
    /// <summary>Owner decision, 19 December 2026: on for everyone, updated and Custom settings included.</summary>
    [Then("storm settings default to on, migrate and survive a round trip")]
    public static void StormMigration(PickleContext ctx)
    {
        var fields = new[]
        {
            "RegionalStorms", "Typhoons", "Tornadoes", "StormWind", "StormColours", "StormDimming", "HeavyThunderRain",
            "StormFloods", "FloodSeasons", "TemperatureVariation", "IncidentStrength",
        }.Select(n => AccessTools.DeclaredField(typeof(LocalWeatherSettings), n)).ToArray();
        bool All(LocalWeatherSettings s, bool on) => fields.All(f => (bool)f.GetValue(s)! == on);
        string? saved = File.Exists(SettingsPath) ? File.ReadAllText(SettingsPath) : null;
        try
        {
            foreach (string old in new[] { "", "<preset>Balanced</preset>", "<preset>ApiOnly</preset>", "<preset>Custom</preset><rainContrast>0.4</rainContrast>", "<seasonalRain>False</seasonalRain>" })
                ctx.Assert(All(ReadSettingsText(old), true) && !ReadSettingsText(old).RegionalWind, $"Updating from '{old}' should turn storms on and leave regional wind off");
            foreach (var field in fields)
            {
                field.SetValue(Settings, false);
                WeatherMod.WriteSettings();
                var read = ReadSettingsFile();
                ctx.Assert(fields.All(f => (bool)f.GetValue(read)! == (f != field)) && read.Preset == WeatherPreset.Balanced, $"Round trip of {field.Name}");
                field.SetValue(Settings, true);
            }
            foreach (var field in fields) field.SetValue(Settings, false);
            foreach (var preset in new[] { WeatherPreset.Extreme, WeatherPreset.ApiOnly, WeatherPreset.Balanced }) Settings.ApplyPreset(preset);
            ctx.Assert(All(Settings, false), "Presets should leave the storm choices alone");
            Settings.ResetAll();
            ctx.Assert(All(Settings, true), "Reset all should turn storms back on");
        }
        finally
        {
            // The scenario goes on with the defaults. Other tests share this profile's file.
            Settings.ResetAll();
            if (saved != null) File.WriteAllText(SettingsPath, saved);
            else File.Delete(SettingsPath);
        }
    }
}
