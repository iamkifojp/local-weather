using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>
/// Task 11h: frozen-tuning held-out confirmation on local-weather-11-confirm (50% coverage, seed 5122).
/// Zero edits to src/ and zero retuning. Records every role separately, including misses, unavailable cases,
/// zeros, and sample sizes. Restores all 11 trial switches to false in AfterScenario.
/// </summary>
[PickleSteps]
public static class HoldoutConfirmSteps
{
    private const string HarmonyId = "iamkifojp.planetsmithlocalweather.tests.holdout11h";
    private const int NormalMapArea = 250 * 250;
    private const int ConfirmYearStart = 2 * TyphoonSchedule.Year;
    private const int ConfirmYearCount = 20;
    private const int ConfirmYearEnd = ConfirmYearStart + ConfirmYearCount * TyphoonSchedule.Year;

    private static readonly FieldInfo[] SettingsFields = typeof(LocalWeatherSettings)
        .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
    private static readonly AccessTools.FieldRef<WeatherDecider, int> Duration =
        AccessTools.FieldRefAccess<WeatherDecider, int>("curWeatherDuration");
    private static readonly AccessTools.FieldRef<WeatherDecider, int> RainLock =
        AccessTools.FieldRefAccess<WeatherDecider, int>("ticksWhenRainAllowedAgain");

    private static (FieldInfo Field, object? Value)[]? settingsBefore;
    private static readonly string[] RoleCodes = ["1", "2", "3", "4a", "4b", "5", "6", "7", "8"];

    private enum LocalSeason { Spring, Summer, Autumn, Winter }

    private sealed record LockedSite(string Code, string Name, int TileId, bool ForcedSouth, int PoolSize, int SouthPoolSize, string? AllDlcBiome);
    private sealed record LockedSiteBundle(string WorldSeed, float Coverage, int TotalLandTiles, int EligibleCommonTiles, int SouthernSelectedCount, LockedSite[] Sites);

    private sealed record PreReloadSnapshot(
        Dictionary<string, StormFixtureSteps.FixtureMetadata> Meta,
        Dictionary<string, string> ClimateJson,
        Dictionary<string, string> OrdinaryPlanJson,
        Dictionary<string, string> TyphoonPlanJson);

    private static PreReloadSnapshot? preReload;
    private static LockedSiteBundle? lockedBundle;

    private static int GameOffset => GenTicks.TicksAbs - GenTicks.TicksGame;
    private static Map MapAt(int tile) => Find.Maps.Single(m => m.Tile.tileId == tile);
    private static WeatherDef Def(string name) => DefDatabase<WeatherDef>.GetNamed(name);
    private static bool SkipStoryteller() => false;

    internal static string HoldoutDir()
    {
        string dir = Path.GetFullPath(Path.Combine(GenFilePaths.SaveDataFolderPath, "..", "..", "..", "11h"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void WriteJson<T>(string fileName, T data)
    {
        string path = Path.Combine(HoldoutDir(), fileName);
        File.WriteAllText(path, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static LockedSiteBundle LoadLockedBundle()
    {
        string path = Path.Combine(HoldoutDir(), "confirm-sites.json");
        return JsonSerializer.Deserialize<LockedSiteBundle>(File.ReadAllText(path))
            ?? throw new InvalidDataException($"Could not deserialize {path}");
    }

    private static void ResetAllTrialSwitches()
    {
        ScheduledWeather.TrialEnabled = false;
        ScheduledWeather.ExtendedTrial = false;
        ScheduledWeather.TyphoonTrial = false;
        ScheduledWeather.PlanOverride = null;
        StormPresentationState.Reset();
        RiverFlood.EpisodeTrialEnabled = false;
        RiverFlood.SeasonTrialEnabled = false;
        TyphoonTornado.TrialEnabled = false;
        TyphoonWorldLayer.TrialEnabled = false;
    }

    private static void SuppressIncidents()
    {
        var target = AccessTools.DeclaredMethod(typeof(Storyteller), nameof(Storyteller.StorytellerTick));
        if (Harmony.GetPatchInfo(target)?.Owners.Contains(HarmonyId) != true)
            new Harmony(HarmonyId).Patch(target, prefix: new HarmonyMethod(typeof(HoldoutConfirmSteps), nameof(SkipStoryteller)));
    }

    [BeforeScenario("@holdout-confirm")]
    public static void BeforeHoldout()
    {
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        settingsBefore = SettingsFields.Select(f => (f, f.GetValue(settings))).ToArray();
        TileWindFactor.ClearOverride();
        ResetAllTrialSwitches();
        preReload = null;
        lockedBundle = null;
    }

    [AfterScenario("@holdout-confirm")]
    public static void AfterHoldout()
    {
        ResetAllTrialSwitches();
        TileWindFactor.ClearOverride();
        new Harmony(HarmonyId).UnpatchAll(HarmonyId);
        if (settingsBefore == null)
            return;
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        foreach (var (field, value) in settingsBefore)
            field.SetValue(settings, value);
    }

    private static void EnsureBalanced10g()
    {
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        settings.ApplyPreset(WeatherPreset.Balanced);
        settings.RegionalWind = true;
    }

    private static async Task SaveAndReload(PickleContext ctx, string saveName)
    {
        GameDataSaveLoader.SaveGame(saveName);
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 60f);
        LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame(saveName), null, false, null);
        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Playing &&
            !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null &&
            PlanetsmithClimateCache.IsValid, 120f);
        await ctx.WaitTicks(2);
    }

    private static string ClimateSignature(PlanetTile tile)
    {
        if (!TileStormReader.TryRead(tile, out var inputs, out _))
            return "UNAVAILABLE";
        var parts = new List<string>();
        foreach (var season in Enum.GetValues<LocalSeason>())
        {
            bool summer = season == LocalSeason.Summer;
            float phase = summer ? 1f : season == LocalSeason.Winter ? -1f : 0f;
            bool ok = StormClimate.TryClassify(inputs, StormClimate.SeasonalTemperature(inputs, phase), summer,
                out var climate, out var known, autumn: season == LocalSeason.Autumn);
            parts.Add($"{season}:{ok}:{(int)known}:{(int)climate}:{(int)inputs.Supported}");
        }
        return string.Join("|", parts);
    }

    private static string OrdinaryPlanSignature(PlanetTile tile)
    {
        bool prev = ScheduledWeather.ExtendedTrial;
        ScheduledWeather.ExtendedTrial = true;
        try
        {
            if (!ScheduledWeather.TryPlan(tile, ConfirmYearStart, ConfirmYearEnd, out var episodes))
                return "UNAVAILABLE";
            return string.Join(";", episodes.Select(e =>
                $"{e.Id:x}/{(int)e.Type}/{e.Start}/{e.Strength:F6}/" +
                string.Join(",", e.Stages.Select(s => $"{(int)s.Weather}:{s.Ticks}"))));
        }
        finally { ScheduledWeather.ExtendedTrial = prev; }
    }

    private static string TyphoonPlanSignature(PlanetTile tile)
    {
        var passes = TileTyphoons.Between(tile, ConfirmYearStart, ConfirmYearEnd);
        return string.Join(";", passes.Select(p => $"{p.Id:x}/{p.Source}/{p.Arrival}/{p.Strength:F6}/{p.Eye}/{p.Formed}"));
    }

    private static PreReloadSnapshot CapturePreReload(PickleContext ctx, LockedSite[] sites)
    {
        var meta = new Dictionary<string, StormFixtureSteps.FixtureMetadata>();
        var clim = new Dictionary<string, string>();
        var ord = new Dictionary<string, string>();
        var typh = new Dictionary<string, string>();

        foreach (var s in sites)
        {
            if (s.TileId < 0) continue;
            PlanetTile tile = new(s.TileId);
            if (Current.Game.FindMap(tile) == null && !TileFinder.IsValidTileForNewSettlement(tile)) continue;
            var spec = new StormFixtureBaseline.SiteSpec(s.Code, s.Name, s.TileId);
            var m = StormFixtureSteps.ReadMetadata(spec);
            ctx.Require(m.TileRainSummary != null, $"TileRain.ForTile returned null for {s.Code} ({s.TileId}).");
            meta[s.Code] = m;
            clim[s.Code] = ClimateSignature(tile);
            ord[s.Code] = OrdinaryPlanSignature(tile);
            typh[s.Code] = TyphoonPlanSignature(tile);
        }
        return new(meta, clim, ord, typh);
    }

    private static object CheckReloadParity(PickleContext ctx, LockedSite[] sites, PreReloadSnapshot before)
    {
        double maxRainDrift = 0.0, maxSnowDrift = 0.0;
        var postMeta = new List<StormFixtureSteps.FixtureMetadata>();
        var roleParity = new List<object>();

        foreach (var s in sites)
        {
            if (s.TileId < 0 || !before.Meta.TryGetValue(s.Code, out var b))
            {
                roleParity.Add(new { s.Code, s.TileId, Available = false });
                continue;
            }
            PlanetTile tile = new(s.TileId);
            var a = StormFixtureSteps.ReadMetadata(new(s.Code, s.Name, s.TileId));
            postMeta.Add(a);

            bool fieldsOk = a.QuantizedContinentality == b.QuantizedContinentality &&
                a.QuantizedAridity == b.QuantizedAridity &&
                a.QuantizedRainShadow == b.QuantizedRainShadow &&
                a.QuantizedCoastalAnomaly == b.QuantizedCoastalAnomaly &&
                a.QuantizedMonsoonStrength == b.QuantizedMonsoonStrength &&
                a.QuantizedWinterMinC == b.QuantizedWinterMinC &&
                a.QuantizedSummerMaxC == b.QuantizedSummerMaxC;
            bool windOk = a.BeltScore == b.BeltScore && a.ExposureScore == b.ExposureScore &&
                a.MonsoonWinter == b.MonsoonWinter && a.MonsoonSummer == b.MonsoonSummer &&
                a.PrevailingOctant == b.PrevailingOctant;
            double rDrift = Math.Abs(a.TileRainSummary!.LocalAnnualRain - b.TileRainSummary!.LocalAnnualRain);
            double sDrift = Math.Abs(a.TileRainSummary.LocalAnnualSnow - b.TileRainSummary.LocalAnnualSnow);
            maxRainDrift = Math.Max(maxRainDrift, rDrift);
            maxSnowDrift = Math.Max(maxSnowDrift, sDrift);

            bool climOk = ClimateSignature(tile) == before.ClimateJson[s.Code];
            bool ordOk = OrdinaryPlanSignature(tile) == before.OrdinaryPlanJson[s.Code];
            bool typhOk = TyphoonPlanSignature(tile) == before.TyphoonPlanJson[s.Code];

            roleParity.Add(new
            {
                s.Code,
                s.TileId,
                Available = true,
                FieldsExact = fieldsOk,
                WindExact = windOk,
                RainDrift = rDrift,
                SnowDrift = sDrift,
                Climate11bExact = climOk,
                OrdinaryCalendarExact = ordOk,
                TyphoonCalendarExact = typhOk,
            });
            ctx.Assert(fieldsOk && windOk && climOk && ordOk && typhOk,
                $"Reload drift at {s.Code} ({s.TileId}): fields={fieldsOk} wind={windOk} clim={climOk} ord={ordOk} typh={typhOk}");
        }

        return new
        {
            MaxReloadRainDrift = maxRainDrift,
            MaxReloadSnowDrift = maxSnowDrift,
            Roles = roleParity,
            Sites = postMeta,
        };
    }

    private static (object Census, List<object> TempRows, List<object> Whiskers) CaptureTemperaturesAndCensus(
        PickleContext ctx, string profile, LockedSite[] sites, Dictionary<string, Map> maps)
    {
        var surface = Find.WorldGrid.Surface;
        var track = StormFixtureSteps.SavedTrack(PlanetsmithClimateCache.StormTrack);
        int totalSettleable = 0, calm = 0, middle = 0, volatileCount = 0;

        for (int id = 0; id < surface.TilesCount; id++)
        {
            PlanetTile tile = new(id);
            if (!TileFinder.IsValidTileForNewSettlement(tile)) continue;
            if (!TileClimateReader.TryGetTileClimate(tile, out var c) || !c.Has(ClimateFields.Continentality)) continue;
            float belt = track.BeltLatitude(surface.LongLatOf(tile));
            if (!TemperatureRange.TryModel(belt, c.Continentality, out var m)) continue;
            totalSettleable++;
            if (m.Variation < 0.75f) calm++;
            else if (m.Variation > 1.25f) volatileCount++;
            else middle++;
        }

        const int years = TemperatureRange.SampleYears;
        const int hours = TemperatureRange.HoursPerYear;
        var rows = new List<object>();
        var whiskers = new List<object>();

        foreach (var s in sites)
        {
            if (s.TileId < 0 || !maps.ContainsKey(s.Code))
            {
                whiskers.Add(new { s.Code, s.TileId, Available = false });
                continue;
            }
            PlanetTile tile = new(s.TileId);
            bool isFixed = tile.Tile.PrimaryBiome.constantOutdoorTemperature.HasValue;
            if (isFixed)
            {
                float cTemp = tile.Tile.PrimaryBiome.constantOutdoorTemperature!.Value;
                TemperatureRange.TryFixed(cTemp, out var fixedW);
                whiskers.Add(new { s.Code, s.TileId, Available = true, IsFixed = true, Whiskers = fixedW });
                continue;
            }

            ctx.Require(TileClimateReader.TryGetTileClimate(tile, out var climate) &&
                climate.Has(ClimateFields.Continentality | ClimateFields.Aridity), $"Missing climate inputs at {s.Code}");
            var graph = new Climograph(tile, null);
            int start = GenDate.TicksPerYear - (int)GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(tile).x);
            float[] seasonal = new float[hours];
            float[] outdoor = new float[hours * years];
            float[] baseNoNoise = new float[hours];
            double[] means = new double[8];
            float swing = TemperatureSwing.ForTile(tile).Factor;

            for (int i = 0; i < outdoor.Length; i++)
            {
                int tick = start + i * GenDate.TicksPerHour + GenDate.TicksPerHour / 2;
                outdoor[i] = Find.World.tileTemperatures.OutdoorTemperatureAt(tile, tick);
                ctx.Require(float.IsFinite(outdoor[i]), $"Non-finite outdoor sample at {s.Code}");
                if (i >= hours) continue;
                seasonal[i] = GenTemperature.GetTemperatureFromSeasonAtTile(tick, tile);
                float sun = GenTemperature.OffsetFromSunCycle(tick, tile);
                baseNoNoise[i] = seasonal[i] + sun;
                int bin = 2 * (i / TemperatureRange.HoursPerQuadrum) + (i % 24 is >= 6 and < 18 ? 0 : 1);
                means[bin] += baseNoNoise[i] / 180.0;
            }
            for (int q = 0; q < 4; q++)
            {
                var d = graph.Values(q);
                ctx.Assert(Math.Abs(means[2 * q] - d.Day) < 0.001 && Math.Abs(means[2 * q + 1] - d.Night) < 0.001,
                    $"Climograph mismatch {s.Code}/Q{q + 1}");
            }

            float belt = track.BeltLatitude(surface.LongLatOf(tile));
            ctx.Require(TemperatureRange.TryModel(belt, climate.Continentality, out var model), $"TryModel failed at {s.Code}");
            float[] scaled = new float[outdoor.Length];
            ctx.Require(TemperatureRange.TryScaleHourlySeries(baseNoNoise, outdoor, model.Variation, scaled), $"Scale failed at {s.Code}");
            ctx.Require(TemperatureRange.TryCalculate(seasonal, scaled, model.HeatWave, model.ColdSnap, model.VolcanicWinter, out var w),
                $"TryCalculate failed at {s.Code}");

            rows.Add(new
            {
                s.Code,
                s.TileId,
                Continentality = climate.Continentality,
                AridityRatio = climate.AridityRatio,
                BeltLatitude = belt,
                DiurnalSwingFactor = swing,
                seasonal,
                outdoor,
                means,
            });
            whiskers.Add(new
            {
                s.Code,
                s.TileId,
                Available = true,
                IsFixed = false,
                Model = model,
                Quadrums = Enumerable.Range(0, 4).Select(q => new
                {
                    Quadrum = q + 1,
                    OrdinaryLow = w[q].OrdinaryLow,
                    OrdinaryHigh = w[q].OrdinaryHigh,
                    HeatHigh = w[q].HeatHigh,
                    ColdLow = w[q].ColdLow,
                    VolcanicLow = w[q].VolcanicLow,
                }).ToArray(),
            });
        }

        var census = new
        {
            TotalSettleable = totalSettleable,
            Calm = calm,
            Middle = middle,
            Volatile = volatileCount,
            CalmPct = totalSettleable > 0 ? 100.0 * calm / totalSettleable : 0.0,
            MiddlePct = totalSettleable > 0 ? 100.0 * middle / totalSettleable : 0.0,
            VolatilePct = totalSettleable > 0 ? 100.0 * volatileCount / totalSettleable : 0.0,
        };
        return (census, rows, whiskers);
    }

    private static object CaptureStormsTyphoonsTornadoesFloods(
        PickleContext ctx, LockedSite[] sites, Dictionary<string, Map> maps, bool includeWorldCensus)
    {
        int worldSeed = Find.World.info.Seed;
        var surface = Find.WorldGrid.Surface;
        var roleResults = new List<object>();

        bool prevExt = ScheduledWeather.ExtendedTrial;
        ScheduledWeather.ExtendedTrial = true;
        try
        {
            foreach (var s in sites)
            {
                if (s.TileId < 0 || !maps.TryGetValue(s.Code, out var map))
                {
                    roleResults.Add(new { s.Code, s.TileId, Available = false });
                    continue;
                }
                PlanetTile tile = new(s.TileId);
                bool hasInputs = TileStormReader.TryRead(tile, out var inputs, out _);
                var seasons11b = new List<object>();
                if (hasInputs)
                {
                    foreach (var season in Enum.GetValues<LocalSeason>())
                    {
                        bool summer = season == LocalSeason.Summer;
                        float phase = summer ? 1f : season == LocalSeason.Winter ? -1f : 0f;
                        StormClimate.TryClassify(inputs, StormClimate.SeasonalTemperature(inputs, phase), summer,
                            out var climate, out var known, autumn: season == LocalSeason.Autumn);
                        var active = climate & inputs.Supported;
                        seasons11b.Add(new
                        {
                            Season = season.ToString(),
                            Available = (int)known,
                            Climate = (int)climate,
                            Supported = (int)(inputs.Supported & StormPotential.All),
                            TorrentialSupported = inputs.Supported.HasFlag(StormPotential.Torrential),
                            Names = Enum.GetValues<StormPotential>()
                                .Where(f => f != StormPotential.None && f != StormPotential.All && f != StormPotential.Torrential &&
                                    ((int)f & ((int)f - 1)) == 0 && active.HasFlag(f))
                                .Select(f => f.ToString()).ToArray(),
                        });
                    }
                }

                // 20-year ordinary storm calendar
                var epCounts = new Dictionary<string, int>();
                var epHours = new Dictionary<string, double>();
                var squallEpisodes = new List<StormEpisode>();
                int monsoonFloods = 0, marineFloods = 0, monsoonCount = 0, marineCount = 0;

                if (ScheduledWeather.TryPlan(tile, ConfirmYearStart, ConfirmYearEnd, out var episodes))
                {
                    foreach (var e in episodes)
                    {
                        if (e.Start < ConfirmYearStart || e.Start >= ConfirmYearEnd) continue;
                        string key = e.Type.ToString();
                        epCounts[key] = epCounts.GetValueOrDefault(key) + 1;
                        epHours[key] = epHours.GetValueOrDefault(key) + (e.End - e.Start) / (double)StormSchedule.Hour;
                        if (e.Type == StormType.Squall) squallEpisodes.Add(e);
                        if (hasInputs && e.Type is StormType.Monsoon or StormType.Marine)
                        {
                            float fChance = RiverFlood.ChanceAt(tile, e.Type, e.Strength, (int)e.Start);
                            bool floods = StormFlood.Floods(e.Id, fChance);
                            if (e.Type == StormType.Monsoon) { monsoonCount++; if (floods) monsoonFloods++; }
                            else { marineCount++; if (floods) marineFloods++; }
                        }
                    }
                }

                // 20-year typhoons & typhoon spin-up tornadoes (250x250 basis)
                var passes = TileTyphoons.Between(tile, ConfirmYearStart, ConfirmYearEnd)
                    .Where(p => p.Arrival >= ConfirmYearStart && p.Arrival < ConfirmYearEnd).ToArray();
                int cores = 0, eyes = 0, tyTornadoes = 0, maxCoreTornadoes = 0, typhoonFloods = 0;
                float maxStrength = 0f;
                var tySeasons = new Dictionary<string, int> { ["Spring"] = 0, ["Summer"] = 0, ["Autumn"] = 0, ["Winter"] = 0 };
                var ll = Find.WorldGrid.LongLatOf(tile);
                foreach (var p in passes)
                {
                    maxStrength = MathF.Max(maxStrength, p.Strength);
                    if (p.Strength >= 0.4f)
                    {
                        cores++;
                        int tc = TornadoProfile.TyphoonCount(p.Strength, NormalMapArea);
                        tyTornadoes += tc;
                        if (tc > maxCoreTornadoes) maxCoreTornadoes = tc;
                    }
                    if (p.Eye) eyes++;
                    var seas = GenDate.Season(p.Arrival, ll);
                    string sk = seas is Season.Summer or Season.PermanentSummer ? "Summer"
                        : seas is Season.Winter or Season.PermanentWinter ? "Winter"
                        : seas == Season.Fall ? "Autumn" : "Spring";
                    tySeasons[sk]++;
                    if (hasInputs)
                    {
                        float fChance = RiverFlood.ChanceAt(tile, StormType.Typhoon, p.Strength, (int)p.Arrival);
                        if (StormFlood.Floods(p.Id, fChance)) typhoonFloods++;
                    }
                }

                // 20-year mid-latitude supercell tornadoes
                float scPotActual = TyphoonTornado.SupercellPotential(map);
                float scPotFlat = hasInputs ? TornadoProfile.SupercellPotential(inputs, 1f) : 0f;
                int scSpawns = 0;
                int[] scTiers = new int[4];
                if (scPotActual > 0.1f)
                {
                    foreach (var e in squallEpisodes)
                    {
                        double roll = new StormSchedule.Draws(worldSeed, s.TileId, e.Start, StormType.Squall, 1).Next();
                        if (roll < TyphoonTornado.SupercellChance * scPotActual * e.Strength)
                        {
                            scSpawns++;
                            int tier = TornadoProfile.SupercellTier(0.55f * scPotActual + 0.45f * e.Strength);
                            scTiers[tier]++;
                        }
                    }
                }

                // 11f flood season across 12 dates/year
                bool hasRiver = surface.Tiles[s.TileId] is SurfaceTile st && !st.Rivers.NullOrEmpty();
                var floodSeasonCounts = new Dictionary<string, int>();
                if (hasInputs)
                {
                    for (int m = 0; m < 12; m++)
                    {
                        int tick = ConfirmYearStart + m * (GenDate.TicksPerYear / 12);
                        float phase = TileWindFactor.SummerPhaseAt(tile, tick, out bool hasSeason);
                        bool cooling = hasSeason && TileWindFactor.SummerPhaseAt(tile, tick - GenDate.TicksPerDay, out _) > phase;
                        string fs = StormFlood.SeasonAt(inputs, phase, hasSeason, cooling).ToString();
                        floodSeasonCounts[fs] = floodSeasonCounts.GetValueOrDefault(fs) + 1;
                    }
                }

                roleResults.Add(new
                {
                    s.Code,
                    s.TileId,
                    Available = true,
                    HasRiver = hasRiver,
                    Hilliness = surface.Tiles[s.TileId].hilliness.ToString(),
                    Seasons11b = seasons11b,
                    OrdinaryEpisodes20y = epCounts,
                    OrdinaryHours20y = epHours,
                    Typhoons20y = new
                    {
                        Passages = passes.Length,
                        Cores = cores,
                        Eyes = eyes,
                        MaxStrength = maxStrength,
                        Seasons = tySeasons,
                        Tornadoes250 = tyTornadoes,
                        MaxTornadoesInOneCore = maxCoreTornadoes,
                        MeanTornadoesPerCore = cores > 0 ? (double)tyTornadoes / cores : 0.0,
                        MeanTornadoesPerYear = tyTornadoes / (double)ConfirmYearCount,
                    },
                    Supercells20y = new
                    {
                        PotentialActual = scPotActual,
                        PotentialFlatRef = scPotFlat,
                        SquallEpisodes = squallEpisodes.Count,
                        Spawns = scSpawns,
                        PerYear = scSpawns / (double)ConfirmYearCount,
                        Tiers = scTiers,
                    },
                    // Pre-eligibility calendar rolls only: live RiverFlood.Tick/CanStart checks (peak-stage liquid rain,
                    // outdoor temp >= -7 C, open riverbank, no active flood, no incident blocker) are not simulated here.
                    Flooding = new
                    {
                        HasRiver = hasRiver,
                        OdysseyActive = ModsConfig.OdysseyActive,
                        PreEligibilityOnly = true,
                        SeasonDatesOf12 = floodSeasonCounts,
                        MonsoonEpisodes = monsoonCount,
                        MonsoonFloods20y = monsoonFloods,
                        MarineEpisodes = marineCount,
                        MarineFloods20y = marineFloods,
                        TyphoonPassages = passes.Length,
                        TyphoonFloods20y = typhoonFloods,
                        TheoreticalFloodRollsPerYear = (monsoonFloods + marineFloods + typhoonFloods) / (double)ConfirmYearCount,
                    },
                });
            }
        }
        finally { ScheduledWeather.ExtendedTrial = prevExt; }

        object? worldCensus = null;
        if (includeWorldCensus)
        {
            worldCensus = ComputeWorldTyphoonAndSupercellCensus(worldSeed);
        }

        return new { Roles = roleResults, WorldCensus = worldCensus };
    }

    private static object ComputeWorldTyphoonAndSupercellCensus(int worldSeed)
    {
        var surface = Find.WorldGrid.Surface;
        var track = StormFixtureSteps.SavedTrack(PlanetsmithClimateCache.StormTrack);
        (string Name, float Min, float Max)[] belts =
        [
            ("8-20 east", 8f, 20f),
            ("20-30 east", 20f, 30f),
            ("30-36 east", 30f, 36f),
            ("36-44 east", 36f, 44f),
        ];
        var coastTiles = belts.ToDictionary(b => b.Name, _ => new List<int>());
        int scEligibleActual = 0, scEligibleFlat = 0, totalSettleable = 0, evaluatedLand = 0;
        var scSampleTiles = new List<(int TileId, float Potential)>();

        for (int i = 0; i < surface.TilesCount; i++)
        {
            var data = surface.Tiles[i];
            if (data.WaterCovered || data.PrimaryBiome == null) continue;
            PlanetTile tile = new(i);
            if (!TileFinder.IsValidTileForNewSettlement(tile)) continue;
            totalSettleable++;

            if (i % 4 == 0 && TileStormReader.TryRead(tile, out var inputs, out _))
            {
                evaluatedLand++;
                float absBelt = MathF.Abs(inputs.Belt);
                if (inputs.EastOcean == true && inputs.Inland < 0.25f)
                {
                    foreach (var b in belts)
                        if (absBelt >= b.Min && absBelt < b.Max)
                            coastTiles[b.Name].Add(i);
                }

                float terrain = data.hilliness switch { Hilliness.Flat => 1f, Hilliness.SmallHills => 0.75f, _ => 0f };
                float potFlat = TornadoProfile.SupercellPotential(inputs, 1f);
                float potAct = TornadoProfile.SupercellPotential(inputs, terrain);
                if (potFlat > 0.1f) scEligibleFlat++;
                if (potAct > 0.1f)
                {
                    scEligibleActual++;
                    scSampleTiles.Add((i, potAct));
                }
            }
        }

        var coastSummary = new List<object>();
        foreach (var b in belts)
        {
            var pool = coastTiles[b.Name];
            var sample = pool.Take(40).ToArray();
            int passages = 0, cores = 0, tornadoes = 0;
            foreach (int id in sample)
            {
                foreach (var p in TileTyphoons.Between(new(id), ConfirmYearStart, ConfirmYearEnd))
                {
                    if (p.Arrival < ConfirmYearStart || p.Arrival >= ConfirmYearEnd) continue;
                    passages++;
                    if (p.Strength >= 0.4f)
                    {
                        cores++;
                        tornadoes += TornadoProfile.TyphoonCount(p.Strength, NormalMapArea);
                    }
                }
            }
            double denom = sample.Length * (double)ConfirmYearCount;
            coastSummary.Add(new
            {
                Belt = b.Name,
                PoolSampled = pool.Count,
                EvaluatedTiles = sample.Length,
                PassagesPerYear = denom > 0 ? passages / denom : 0.0,
                CoresPerYear = denom > 0 ? cores / denom : 0.0,
                Tornadoes250PerYear = denom > 0 ? tornadoes / denom : 0.0,
                MeanTornadoesPerCore = cores > 0 ? (double)tornadoes / cores : 0.0,
            });
        }

        // Deterministic sample of up to 50 actual-eligible supercell tiles
        int scSampled = 0, scSpawns = 0, scPeakT3 = 0, scMaxTile20y = 0;
        bool prevExt = ScheduledWeather.ExtendedTrial;
        ScheduledWeather.ExtendedTrial = true;
        try
        {
            int step = Math.Max(1, scSampleTiles.Count / 50);
            for (int idx = 0; idx < scSampleTiles.Count && scSampled < 50; idx += step)
            {
                var (id, pot) = scSampleTiles[idx];
                scSampled++;
                int tileSpawns = 0;
                if (ScheduledWeather.TryPlan(new(id), ConfirmYearStart, ConfirmYearEnd, out var eps))
                {
                    foreach (var e in eps)
                    {
                        if (e.Type != StormType.Squall || e.Start < ConfirmYearStart || e.Start >= ConfirmYearEnd) continue;
                        double roll = new StormSchedule.Draws(worldSeed, id, e.Start, StormType.Squall, 1).Next();
                        if (roll < TyphoonTornado.SupercellChance * pot * e.Strength)
                        {
                            tileSpawns++;
                            int tier = TornadoProfile.SupercellTier(0.55f * pot + 0.45f * e.Strength);
                            if (tier == 3) scPeakT3++;
                        }
                    }
                }
                scSpawns += tileSpawns;
                if (tileSpawns > scMaxTile20y) scMaxTile20y = tileSpawns;
            }
        }
        finally { ScheduledWeather.ExtendedTrial = prevExt; }

        return new
        {
            EastCoastTyphoons = coastSummary,
            SupercellWorld = new
            {
                TotalSettleableLand = totalSettleable,
                ScannedEvery4thLand = evaluatedLand,
                DenominatorIsExact = true,
                EligibleFlatCount = scEligibleFlat,
                EligibleFlatSharePct = evaluatedLand > 0 ? 100.0 * scEligibleFlat / evaluatedLand : 0.0,
                EligibleActualCount = scEligibleActual,
                EligibleActualSharePct = evaluatedLand > 0 ? 100.0 * scEligibleActual / evaluatedLand : 0.0,
                EvaluatedTiles = scSampled,
                TotalSpawns20y = scSpawns,
                MeanPerYearOnEligible = scSampled > 0 ? scSpawns / (scSampled * (double)ConfirmYearCount) : 0.0,
                MaxPerYearOnSampled = scMaxTile20y / (double)ConfirmYearCount,
                PeakT3SharePct = scSpawns > 0 ? 100.0 * scPeakT3 / scSpawns : 0.0,
            },
        };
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
            if (tick % 250 != 0 || GenCelestial.CurCelestialSunGlow(map) <= 0.6f) return;
            Daylight++;
            map.skyManager.SkyManagerUpdate();
            if (map.skyManager.CurSkyGlow < 0.6f) Dark++;
        }
    }

    private static (Dictionary<string, long> Totals, int Starts, int Missed, int UnexpectedMissed, int Wrong)
        SimulateYears(Map map, int years, int seed, bool trial, bool typhoons, Exposure exposure, int skipYears)
    {
        var manager = map.weatherManager;
        var decider = map.weatherDecider;
        var saved = (GenTicks.TicksGame, manager.curWeather, manager.lastWeather, manager.curWeatherAge, Duration(decider), RainLock(decider));
        var totals = new Dictionary<WeatherDef, long>();
        long offset = GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(map.Tile).x);
        int first = (int)((1 + skipYears) * GenDate.TicksPerYear - offset - GameOffset);
        var temperatures = Find.World.tileTemperatures;
        bool supportsTorrential = TileStormReader.TryRead(map.Tile, out var tileInputs, out _) &&
            tileInputs.Supported.HasFlag(StormPotential.Torrential);
        int starts = 0, missed = 0, unexpectedMissed = 0, wrong = 0;

        bool prevTrial = ScheduledWeather.TrialEnabled;
        bool prevExt = ScheduledWeather.ExtendedTrial;
        bool prevTy = ScheduledWeather.TyphoonTrial;
        Rand.PushState(seed);
        try
        {
            ScheduledWeather.PlanOverride = null;
            ScheduledWeather.ExtendedTrial = true;
            ScheduledWeather.TyphoonTrial = typhoons;
            ScheduledWeather.TrialEnabled = trial;
            Duration(decider) = 0;
            RainLock(decider) = 0;
            manager.curWeather = manager.lastWeather = WeatherDefOf.Clear;
            temperatures.ClearCaches();
            const int burn = GenDate.TicksPerQuadrum;
            for (int i = -burn; i < years * GenDate.TicksPerYear; i++)
            {
                Find.TickManager.DebugSetTicksGame(first + i);
                if (i % 60 == 0) temperatures.WorldComponentTick();
                manager.curWeatherAge++;
                decider.WeatherDeciderTick();
                WeatherDef now = manager.curWeather;
                if (trial && i >= 0)
                {
                    StormSegment? live = ScheduledWeather.Current(map);
                    if (live is { } s && s.Start == GenTicks.TicksAbs)
                    {
                        starts++;
                        var expected = ScheduledWeather.LocalWeather(s, map.mapTemperature.OutdoorTemp);
                        if (expected == StormWeather.TorrentialRain && !supportsTorrential)
                            expected = StormWeather.RainyThunderstorm;
                        var expectedDef = KnownWeather.ForStage(expected);
                        if (now != expectedDef)
                        {
                            missed++;
                            if (expectedDef != null && expectedDef.temperatureRange.Includes(map.mapTemperature.OutdoorTemp))
                                unexpectedMissed++;
                        }
                        else exposure.Entries.Add(expected);
                    }
                    if (i % GenDate.TicksPerHour == 0)
                    {
                        StormSegment? fresh = ScheduledWeather.SegmentAt(map.Tile, GenTicks.TicksAbs);
                        if (live?.Episode != fresh?.Episode || live?.Stage != fresh?.Stage || live?.End != fresh?.End) wrong++;
                    }
                }
                if (i >= 0)
                {
                    exposure.Observe(map, now, i);
                    totals.TryGetValue(now, out long n);
                    totals[now] = n + 1;
                }
            }
        }
        finally
        {
            Rand.PopState();
            ScheduledWeather.TrialEnabled = prevTrial;
            ScheduledWeather.ExtendedTrial = prevExt;
            ScheduledWeather.TyphoonTrial = prevTy;
            Find.TickManager.DebugSetTicksGame(saved.TicksGame);
            (manager.curWeather, manager.lastWeather, manager.curWeatherAge) = (saved.curWeather, saved.lastWeather, saved.curWeatherAge);
            Duration(decider) = saved.Item5;
            RainLock(decider) = saved.Item6;
            temperatures.ClearCaches();
        }
        return (totals.ToDictionary(p => p.Key.defName, p => p.Value), starts, missed, unexpectedMissed, wrong);
    }

    private static object RunPairedStorms(PickleContext ctx, LockedSite[] sites, Dictionary<string, Map> maps, bool runTyphoonsAll)
    {
        const int years = 5;
        const int seeds = 3;
        long expectedTicks = seeds * years * (long)GenDate.TicksPerYear;
        var roleReports = new List<object>();

        foreach (var s in sites)
        {
            if (s.TileId < 0 || !maps.TryGetValue(s.Code, out var map))
            {
                roleReports.Add(new { s.Code, s.TileId, Available = false });
                continue;
            }
            // Count typhoon passages in years 21-35 so Core can skip redundant runs when 0 passages exist.
            long y21 = 21L * GenDate.TicksPerYear;
            long y36 = 36L * GenDate.TicksPerYear;
            int tyInWindow = TileTyphoons.Between(map.Tile, y21, y36).Count(p => p.Arrival >= y21 && p.Arrival < y36);

            var arms = new List<object>();
            object? ordinaryArm = null;
            foreach (var (armName, trialOn, tyOn) in new[]
                     {
                         ("off", false, false),
                         ("ordinary", true, false),
                         ("with_typhoons", true, true),
                     })
            {
                if (armName == "with_typhoons" && !runTyphoonsAll && tyInWindow == 0 && ordinaryArm != null)
                {
                    arms.Add(new { Arm = armName, IdenticalToOrdinary = true, TyphoonPassagesInWindow = 0 });
                    continue;
                }

                ScheduledWeather.ExtendedTrial = true;
                ScheduledWeather.TyphoonTrial = tyOn;
                ScheduledWeather.TrialEnabled = trialOn;
                RainYear? estimate = TileRain.ForTile(map.Tile);
                double estRain = estimate != null ? estimate.Local.Average(p => p.Rain) * 100.0 : double.NaN;
                double estSnow = estimate != null ? estimate.Local.Average(p => p.Snow) * 100.0 : double.NaN;
                double estWithoutEpRain = estimate?.WithoutEpisodes != null
                    ? estimate.WithoutEpisodes.Average(p => p.Rain) * 100.0 : double.NaN;

                var exposure = new Exposure();
                var totals = new Dictionary<string, long>();
                int attempts = 0, vetoes = 0, unexpected = 0, wrongCount = 0;

                for (int seed = 5122; seed < 5122 + seeds; seed++)
                {
                    var res = SimulateYears(map, years, seed, trialOn, tyOn, exposure,
                        skipYears: TileRain.StormYears + (seed - 5122) * years);
                    attempts += res.Starts;
                    vetoes += res.Missed;
                    unexpected += res.UnexpectedMissed;
                    wrongCount += res.Wrong;
                    foreach (var pair in res.Totals)
                        totals[pair.Key] = totals.GetValueOrDefault(pair.Key) + pair.Value;
                }

                long all = totals.Values.Sum();
                ctx.Assert(all == expectedTicks, $"Tick count mismatch at {s.Code}/{armName}: {all} != {expectedTicks}");
                ctx.Assert(wrongCount == 0, $"Calendar disagreement at {s.Code}/{armName}: {wrongCount}");
                ctx.Assert(exposure.ColdestThunder >= 0f || exposure.ThunderStarts == 0, $"Thunder below freezing at {s.Code}/{armName}");

                double Share(Func<WeatherDef, bool> pred) =>
                    totals.Where(p => pred(Def(p.Key))).Sum(p => p.Value) * 100.0 / all;
                double rainPct = Share(w => w.rainRate > 0 && w.snowRate <= 0);
                double snowPct = Share(w => w.snowRate > 0);
                double dryThunderPct = Share(w => w.defName == "DryThunderstorm");
                static double Spread(List<int> counts)
                {
                    double mean = counts.Average();
                    return Math.Sqrt(counts.Average(x => (x - mean) * (x - mean))) * 100.0 / GenDate.TicksPerYear;
                }

                int? rangeInside = null;
                double? rangeLow = null, rangeHigh = null;
                if (estimate?.Range is { } range)
                {
                    rangeLow = range.Low * 100.0;
                    rangeHigh = range.High * 100.0;
                    rangeInside = exposure.AnnualRain.Count(n => n >= range.Low * GenDate.TicksPerYear && n <= range.High * GenDate.TicksPerYear);
                }

                var armObj = new
                {
                    Arm = armName,
                    IdenticalToOrdinary = false,
                    TyphoonPassagesInWindow = tyInWindow,
                    TotalTicks = all,
                    YearCount = seeds * years,
                    EstRainPct = double.IsFinite(estRain) ? estRain : (double?)null,
                    EstSnowPct = double.IsFinite(estSnow) ? estSnow : (double?)null,
                    EstWithoutEpisodesRainPct = double.IsFinite(estWithoutEpRain) ? estWithoutEpRain : (double?)null,
                    MeasuredRainPct = rainPct,
                    MeasuredSnowPct = snowPct,
                    DryThunderPct = dryThunderPct,
                    RainErrorPp = double.IsFinite(estRain) ? rainPct - estRain : (double?)null,
                    SnowErrorPp = double.IsFinite(estSnow) ? snowPct - estSnow : (double?)null,
                    SdRainPp = Spread(exposure.AnnualRain),
                    SdSnowPp = Spread(exposure.AnnualSnow),
                    RangeLowPct = rangeLow,
                    RangeHighPct = rangeHigh,
                    RangeInsideYears = rangeInside,
                    LongestDryHours = exposure.LongestDry / 2500.0,
                    LongestWetHours = exposure.LongestWet / 2500.0,
                    ThunderStarts = exposure.ThunderStarts,
                    WinterThunderStarts = exposure.WinterStarts,
                    ColdestThunderC = float.IsFinite(exposure.ColdestThunder) ? exposure.ColdestThunder : (float?)null,
                    DarkDaylightPct = exposure.Daylight > 0 ? 100.0 * exposure.Dark / exposure.Daylight : (double?)null,
                    StageWindowYears = seeds * years,
                    IncludesBurnIn = false,
                    CalendarCheckedSeeds = trialOn ? seeds : 0,
                    StageStarts = attempts,
                    StageMissed = vetoes,
                    UnexpectedMissed = unexpected,
                    CalendarWrong = wrongCount,
                    Entries = exposure.Entries.Select(e => e.ToString()).OrderBy(x => x).ToArray(),
                    WeatherTicks = totals,
                };
                if (armName == "ordinary") ordinaryArm = armObj;
                arms.Add(armObj);

                Log.Message($"[Holdout storms] {s.Code} {armName} rain={rainPct:F2}% (est {estRain:F2}%, err {rainPct - estRain:+0.00;-0.00} pp) " +
                    $"snow={snowPct:F2}% (est {estSnow:F2}%) missed={vetoes}/{attempts} unexpected={unexpected} thunder={exposure.ThunderStarts}");
            }

            roleReports.Add(new { s.Code, s.TileId, Available = true, TyphoonPassagesInYears21to35 = tyInWindow, Arms = arms });
        }

        ResetAllTrialSwitches();
        return new { Seeds = seeds, YearsPerSeed = years, TotalYearsPerArm = seeds * years, Roles = roleReports };
    }

    private static object RunUnfilteredYear(PickleContext ctx, LockedSite[] sites, Dictionary<string, Map> maps)
    {
        var active = sites.Where(s => s.TileId >= 0 && maps.ContainsKey(s.Code)).ToArray();
        var mapArr = active.Select(s => maps[s.Code]).ToArray();
        var counts = new (int Wet, int Frozen, int Forced, int Fire, int Active, int Total)[mapArr.Length];
        int first = GenTicks.TicksAbs;

        ScheduledWeather.ExtendedTrial = true;
        ScheduledWeather.TyphoonTrial = true;
        ScheduledWeather.TrialEnabled = true;
        try
        {
            for (int t = 0; t < GenDate.TicksPerYear; t++)
            {
                Find.TickManager.DoSingleTick();
                for (int i = 0; i < mapArr.Length; i++)
                {
                    var map = mapArr[i];
                    if (map.Disposed) continue;
                    var weather = map.weatherManager.curWeather;
                    ref var c = ref counts[i];
                    c.Total++;
                    if (weather.snowRate > 0) c.Frozen++;
                    else if (weather.rainRate > 0) c.Wet++;
                    if (map.fireWatcher.LargeFireDangerPresent) c.Fire++;
                    if (map.weatherDecider.ForcedWeather != null) c.Forced++;
                    if (ScheduledWeather.Current(map) != null) c.Active++;
                }
                if ((t + 1) % GenDate.TicksPerQuadrum == 0)
                    Log.Message($"[Holdout play-year] elapsed {(t + 1) / GenDate.TicksPerDay} days");
            }
        }
        finally { ResetAllTrialSwitches(); }

        var roles = new List<object>();
        for (int i = 0; i < active.Length; i++)
        {
            var c = counts[i];
            ctx.Assert(c.Total == GenDate.TicksPerYear, $"Incomplete unfiltered year at {active[i].Code}");
            roles.Add(new
            {
                active[i].Code,
                active[i].TileId,
                Available = true,
                TotalTicks = c.Total,
                WetTicks = c.Wet,
                WetPct = 100.0 * c.Wet / c.Total,
                FrozenTicks = c.Frozen,
                FrozenPct = 100.0 * c.Frozen / c.Total,
                ForcedTicks = c.Forced,
                FireTicks = c.Fire,
                FirePct = 100.0 * c.Fire / c.Total,
                ScheduledTicks = c.Active,
                ScheduledPct = 100.0 * c.Active / c.Total,
            });
        }
        return new { FirstAbsTick = first, Roles = roles };
    }

    // ---- Launch 1: Discovery, reload parity, 100y baselines, temps, 11b/typhoons/tornadoes/floods, world census ----

    [Given("the 11h confirmation world is generated and discovered", TimeoutSeconds = 600)]
    public static async Task DiscoverConfirmWorld(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(profile == "all-dlcs", "Discovery must run on all-dlcs.");
        ctx.Require(ModsConfig.IsActive("aspctt.planetsmithaddonsettlements"),
            "Planetsmith - Settlements Addon must be active.");
        EnsureBalanced10g();

        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.ConfirmWorldSeed,
            StormFixtureBaseline.ConfirmWorldCoverage, -1);
        var report = StormFixtureSteps.RunDiscovery(ctx, profile,
            StormFixtureBaseline.ConfirmWorldSeed, StormFixtureBaseline.ConfirmWorldCoverage);
        WriteJson("confirm-selection-all-dlcs.json", report);

        var surface = Find.WorldGrid.Surface;
        var locked = report.Roles.Select(r => new LockedSite(
            r.Code, r.Name, r.SelectedTileId, r.ForcedSouth, r.TotalCandidates, r.SouthernCandidates,
            r.SelectedTileId >= 0 ? surface.Tiles[r.SelectedTileId].PrimaryBiome?.defName : null)).ToArray();
        lockedBundle = new(StormFixtureBaseline.ConfirmWorldSeed, StormFixtureBaseline.ConfirmWorldCoverage,
            report.TotalLandTiles, report.EligibleCommonTiles, report.SouthernSelectedCount, locked);
        WriteJson("confirm-sites.json", lockedBundle);

        int firstValid = locked.First(s => s.TileId >= 0).TileId;
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.ConfirmWorldSeed,
            StormFixtureBaseline.ConfirmWorldCoverage, firstValid);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        StormFixtureBaseline.OpenMaps(ctx, locked.Where(s => s.TileId >= 0)
            .Select(s => new StormFixtureBaseline.SiteSpec(s.Code, s.Name, s.TileId)).ToArray());

        preReload = CapturePreReload(ctx, locked);
    }

    [When("I save and reload the 11h confirmation world", TimeoutSeconds = 180)]
    public static async Task SaveReloadConfirm(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        await SaveAndReload(ctx, $"lw-11h-reload-{profile}");
    }

    [Then("I record 11h confirmation baselines, temperatures, typhoons, tornadoes and world census", TimeoutSeconds = 900)]
    public static void RecordConfirmDiscoveryBundle(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(lockedBundle != null && preReload != null, "Missing pre-reload confirmation state.");
        EnsureBalanced10g();

        var sites = lockedBundle!.Sites;
        var validSpecs = sites.Where(s => s.TileId >= 0)
            .Select(s => new StormFixtureBaseline.SiteSpec(s.Code, s.Name, s.TileId)).ToArray();
        var maps = StormFixtureBaseline.OpenMaps(ctx, validSpecs);

        var reloadParity = CheckReloadParity(ctx, sites, preReload!);

        // Arm 1: API-only 100y
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.ApiOnly);
        ctx.Require(TileWindFactor.ActiveStrength == 0f, "Expected zero wind strength in API-only.");
        var apiRows = validSpecs.Select(s => StormFixtureBaseline.MeasureSite(ctx, "api_only", profile,
            StormFixtureBaseline.ConfirmWorldSeed, StormFixtureBaseline.ConfirmWorldCoverage, s, maps[s.Code])).ToList();
        WriteJson($"api_only-{profile}.json", apiRows);

        // Arm 2: 10g Balanced 100y
        EnsureBalanced10g();
        ctx.Require(MathF.Abs(TileWindFactor.ActiveStrength - 0.10f) < 1e-5f, "Expected 10% wind strength in Balanced.");
        var balRows = validSpecs.Select(s => StormFixtureBaseline.MeasureSite(ctx, "balanced_10g", profile,
            StormFixtureBaseline.ConfirmWorldSeed, StormFixtureBaseline.ConfirmWorldCoverage, s, maps[s.Code])).ToList();
        WriteJson($"balanced_10g-{profile}.json", balRows);

        var visited = StormFixtureBaseline.CheckVisitedNpcSettlement(ctx);
        var (tempCensus, tempRows, whiskers) = CaptureTemperaturesAndCensus(ctx, profile, sites, maps);
        WriteJson($"temperature-{profile}.json", tempRows);

        var stormsAndTyphoons = CaptureStormsTyphoonsTornadoesFloods(ctx, sites, maps, includeWorldCensus: true);

        WriteJson($"discover-{profile}.json", new
        {
            Profile = profile,
            WorldSeed = StormFixtureBaseline.ConfirmWorldSeed,
            Coverage = StormFixtureBaseline.ConfirmWorldCoverage,
            OdysseyActive = ModsConfig.OdysseyActive,
            AnomalyActive = ModsConfig.AnomalyActive,
            ReloadParity = reloadParity,
            VisitedNpcSettlement = visited,
            TemperatureCensus = tempCensus,
            Whiskers = whiskers,
            StormsTyphoonsTornadoesFloods = stormsAndTyphoons,
        });
        Log.Message($"[Holdout discover] {profile} done. south={lockedBundle.SouthernSelectedCount} sites={validSpecs.Length}/9");
    }

    // ---- Launch 2: all-dlcs 15y paired controlled storms + 1y unfiltered play ----

    [Given("the locked 11h confirmation colonies are loaded", TimeoutSeconds = 300)]
    public static async Task LoadLockedConfirmColonies(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(ModsConfig.IsActive("aspctt.planetsmithaddonsettlements"),
            "Planetsmith - Settlements Addon must be active.");
        EnsureBalanced10g();
        lockedBundle = LoadLockedBundle();
        var valid = lockedBundle.Sites.Where(s => s.TileId >= 0)
            .Select(s => new StormFixtureBaseline.SiteSpec(s.Code, s.Name, s.TileId)).ToArray();

        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.ConfirmWorldSeed,
            StormFixtureBaseline.ConfirmWorldCoverage, valid[0].TileId);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        StormFixtureBaseline.OpenMaps(ctx, valid);
    }

    [Then("I record the 11h paired 15-year storm comparison", TimeoutSeconds = 1150)]
    public static void RecordPairedStorms(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(lockedBundle != null, "Missing locked bundle.");
        var valid = lockedBundle!.Sites.Where(s => s.TileId >= 0)
            .Select(s => new StormFixtureBaseline.SiteSpec(s.Code, s.Name, s.TileId)).ToArray();
        var maps = StormFixtureBaseline.OpenMaps(ctx, valid);
        SuppressIncidents();
        object result;
        try
        {
            result = RunPairedStorms(ctx, lockedBundle.Sites, maps, runTyphoonsAll: profile == "all-dlcs");
        }
        finally { new Harmony(HarmonyId).UnpatchAll(HarmonyId); }
        WriteJson($"storms-{profile}.json", new
        {
            Profile = profile,
            WorldSeed = StormFixtureBaseline.ConfirmWorldSeed,
            Coverage = StormFixtureBaseline.ConfirmWorldCoverage,
            Comparison = result,
        });
    }

    [Then("I verify a visited NPC settlement for 11h", TimeoutSeconds = 120)]
    public static void VerifyVisitedNpcConfirm(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        var visited = StormFixtureBaseline.CheckVisitedNpcSettlement(ctx);
        WriteJson($"visited-npc-{profile}.json", visited);
    }

    [Then("I record the 11h unfiltered continuous year", TimeoutSeconds = 1150)]
    public static void RecordUnfilteredConfirmYear(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(lockedBundle != null, "Missing locked bundle.");
        var valid = lockedBundle!.Sites.Where(s => s.TileId >= 0)
            .Select(s => new StormFixtureBaseline.SiteSpec(s.Code, s.Name, s.TileId)).ToArray();
        var maps = new Dictionary<string, Map>();
        foreach (var s in valid)
        {
            var m = Current.Game.FindMap(new PlanetTile(s.TileId));
            if (m != null) maps[s.Code] = m;
        }
        var result = RunUnfilteredYear(ctx, lockedBundle.Sites, maps);
        WriteJson($"play-year-{profile}.json", new
        {
            Profile = profile,
            WorldSeed = StormFixtureBaseline.ConfirmWorldSeed,
            Coverage = StormFixtureBaseline.ConfirmWorldCoverage,
            Year = result,
        });
    }

    // ---- Launch 3: Core parity, 100y baselines, temps, calendars, and 15y paired storms ----

    [Given("the locked 11h confirmation colonies are prepared on Core", TimeoutSeconds = 300)]
    public static async Task PrepareCoreConfirm(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(profile == "core", "Expected core profile.");
        EnsureBalanced10g();
        lockedBundle = LoadLockedBundle();

        var settleable = lockedBundle.Sites.Where(s => s.TileId >= 0).ToArray();
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.ConfirmWorldSeed,
            StormFixtureBaseline.ConfirmWorldCoverage, settleable[0].TileId);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);

        var openSpecs = new List<StormFixtureBaseline.SiteSpec>();
        foreach (var s in settleable)
        {
            PlanetTile tile = new(s.TileId);
            if (TileFinder.IsValidTileForNewSettlement(tile))
                openSpecs.Add(new(s.Code, s.Name, s.TileId));
            else
                Log.Warning($"[Holdout core] locked tile {s.Code} ({s.TileId}) is not settleable on Core.");
        }
        StormFixtureBaseline.OpenMaps(ctx, openSpecs.ToArray());
        preReload = CapturePreReload(ctx, lockedBundle.Sites);
    }

    [Then("I record Core 11h baselines, temperatures, calendars and paired storms", TimeoutSeconds = 1150)]
    public static void RecordCoreConfirmBundle(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(lockedBundle != null && preReload != null, "Missing Core confirmation state.");
        EnsureBalanced10g();

        var sites = lockedBundle!.Sites;
        var surface = Find.WorldGrid.Surface;
        var coreComparison = sites.Select(s =>
        {
            if (s.TileId < 0) return new { s.Code, s.TileId, Available = false, Settleable = false, CoreBiome = (string?)null, SameBiomeAsAllDlc = false };
            PlanetTile tile = new(s.TileId);
            string biome = surface.Tiles[s.TileId].PrimaryBiome?.defName ?? "None";
            bool settleable = Current.Game.FindMap(tile) != null || TileFinder.IsValidTileForNewSettlement(tile);
            return new { s.Code, s.TileId, Available = true, Settleable = settleable, CoreBiome = (string?)biome, SameBiomeAsAllDlc = biome == s.AllDlcBiome };
        }).ToArray();

        var openSpecs = sites.Where(s => s.TileId >= 0 && preReload!.Meta.ContainsKey(s.Code))
            .Select(s => new StormFixtureBaseline.SiteSpec(s.Code, s.Name, s.TileId)).ToArray();
        var maps = StormFixtureBaseline.OpenMaps(ctx, openSpecs);

        var reloadParity = CheckReloadParity(ctx, sites, preReload!);

        // Arm 1: API-only 100y
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.ApiOnly);
        var apiRows = openSpecs.Select(s => StormFixtureBaseline.MeasureSite(ctx, "api_only", profile,
            StormFixtureBaseline.ConfirmWorldSeed, StormFixtureBaseline.ConfirmWorldCoverage, s, maps[s.Code])).ToList();
        WriteJson($"api_only-{profile}.json", apiRows);

        // Arm 2: 10g Balanced 100y
        EnsureBalanced10g();
        var balRows = openSpecs.Select(s => StormFixtureBaseline.MeasureSite(ctx, "balanced_10g", profile,
            StormFixtureBaseline.ConfirmWorldSeed, StormFixtureBaseline.ConfirmWorldCoverage, s, maps[s.Code])).ToList();
        WriteJson($"balanced_10g-{profile}.json", balRows);

        var (tempCensus, tempRows, whiskers) = CaptureTemperaturesAndCensus(ctx, profile, sites, maps);
        WriteJson($"temperature-{profile}.json", tempRows);

        var stormsAndTyphoons = CaptureStormsTyphoonsTornadoesFloods(ctx, sites, maps, includeWorldCensus: false);

        WriteJson($"discover-{profile}.json", new
        {
            Profile = profile,
            WorldSeed = StormFixtureBaseline.ConfirmWorldSeed,
            Coverage = StormFixtureBaseline.ConfirmWorldCoverage,
            OdysseyActive = ModsConfig.OdysseyActive,
            AnomalyActive = ModsConfig.AnomalyActive,
            CoreBiomeParity = coreComparison,
            ReloadParity = reloadParity,
            TemperatureCensus = tempCensus,
            Whiskers = whiskers,
            StormsTyphoonsTornadoesFloods = stormsAndTyphoons,
        });

        SuppressIncidents();
        object stormResult;
        try
        {
            stormResult = RunPairedStorms(ctx, sites, maps, runTyphoonsAll: false);
        }
        finally { new Harmony(HarmonyId).UnpatchAll(HarmonyId); }
        WriteJson($"storms-{profile}.json", new
        {
            Profile = profile,
            WorldSeed = StormFixtureBaseline.ConfirmWorldSeed,
            Coverage = StormFixtureBaseline.ConfirmWorldCoverage,
            Comparison = stormResult,
        });
        Log.Message($"[Holdout core] done. open={openSpecs.Length}/9");
    }
}
