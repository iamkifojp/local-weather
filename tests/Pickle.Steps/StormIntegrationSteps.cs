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
            ctx.Assert(Row(4) == "Needs a weather station" && Row(5) == null && Row(2) == null && Row(1) == open[1] && Row(3) == open[3],
                "The tab should lock the quarters, hide the seasons and keep the rest");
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
        ctx.Assert(most == 120 && least == 0 && LocalWeatherAPI.ForecastHours == 6, $"Forecast hours {least}–{most}");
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
