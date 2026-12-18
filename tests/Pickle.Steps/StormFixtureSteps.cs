using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using LocalWeatherReleaseChecks;
using Planetsmith;
using Planetsmith.Generation;
using Planetsmith.Generation.Passes;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using Verse.Profile;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Task 11a-3: deterministic nine-role fixture discovery, reload parity, and present baselines.</summary>
[PickleSteps]
public static class StormFixtureSteps
{
    private static readonly FieldInfo[] SettingsFields = typeof(LocalWeatherSettings)
        .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

    private static (FieldInfo Field, object? Value)[]? settingsBefore;
    private static bool discoverMode;
    private static Dictionary<string, FixtureMetadata>? preReloadMeta;

    private sealed record CandidateInfo(
        int TileId,
        float Score,
        string Biome,
        float Longitude,
        float Latitude,
        float BeltLat,
        float BeltScore,
        bool HasRiver,
        bool HasAdjacentOcean,
        bool HasAdjacentEastOcean,
        string UpwindBiome,
        float FromHeading,
        float OceanSummerMax,
        float AnnualRainfallMm,
        float AnnualMeanC,
        float WinterMinC,
        float SummerMaxC,
        float Continentality,
        float AridityRatio,
        float RainShadow,
        float CoastalAnomaly,
        float MonsoonShare);

    private sealed record RoleSelectionReport(
        string Code,
        string Name,
        int TotalCandidates,
        int SouthernCandidates,
        int SelectedTileId,
        bool ForcedSouth,
        CandidateInfo[] TopCandidates);

    private sealed record SelectionReport(
        string WorldSeed,
        float Coverage,
        string Profile,
        int TotalLandTiles,
        int EligibleCommonTiles,
        int SouthernSelectedCount,
        RoleSelectionReport[] Roles);

    internal sealed record RainSummary(
        double AbsentAnnualRain,
        double AbsentAnnualSnow,
        double LocalAnnualRain,
        double LocalAnnualSnow,
        double[] LocalQuadrumRain,
        double[] LocalQuadrumSnow,
        bool[] LocalQuadrumReliable);

    internal sealed record FixtureMetadata(
        string Code,
        string Name,
        int TileId,
        string Biome,
        float Longitude,
        float Latitude,
        float Elevation,
        string Hilliness,
        bool HasRiver,
        bool Settleable,
        string[] Mutators,
        bool HasAdjacentOcean,
        bool HasAdjacentEastOcean,
        string UpwindBiome,
        float FromHeading,
        int PrevailingOctant,
        float BeltLatitude,
        float BeltScore,
        float ExposureScore,
        float MonsoonWinter,
        float MonsoonSummer,
        float RegionalWindWinter10,
        float RegionalWindSummer10,
        float DiurnalSwingFactor,
        float OceanMeanC,
        float OceanWinterMinC,
        float OceanSummerMaxC,
        float AnnualRainfallMm,
        float AnnualMeanC,
        float WinterMinC,
        float SummerMaxC,
        float Continentality,
        float AridityRatio,
        float RainShadow,
        float CoastalAnomaly,
        float MonsoonStrength,
        float MonsoonShare,
        float QuantizedContinentality,
        float QuantizedAridity,
        float QuantizedRainShadow,
        float QuantizedCoastalAnomaly,
        float QuantizedMonsoonStrength,
        float QuantizedWinterMinC,
        float QuantizedSummerMaxC,
        RainSummary? TileRainSummary,
        Dictionary<string, float> WeatherWeights);

    private sealed record MetaBundle(
        string Profile,
        string WorldSeed,
        float Coverage,
        bool OdysseyActive,
        bool AnomalyActive,
        double MaxReloadRainDrift,
        double MaxReloadSnowDrift,
        FixtureMetadata[] Sites,
        StormFixtureBaseline.VisitedNpcSettlementCheck? VisitedNpcSettlement);

    [BeforeScenario("@storm-fixtures")]
    public static void SaveSettings()
    {
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        settingsBefore = SettingsFields.Select(f => (f, f.GetValue(settings))).ToArray();
        TileWindFactor.ClearOverride();
        discoverMode = Environment.GetEnvironmentVariable("LW_STORM_DISCOVER") == "1" ||
            StormFixtureBaseline.DevSites.Any(s => s.TileId < 0);
        preReloadMeta = null;
    }

    [AfterScenario("@storm-fixtures")]
    public static void RestoreSettings()
    {
        TileWindFactor.ClearOverride();
        if (settingsBefore == null)
            return;
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        foreach (var (field, value) in settingsBefore)
            field.SetValue(settings, value);
    }

    internal static StormTrack SavedTrack(StormTrack track)
    {
        if (track == StormTrack.STRAIGHT)
            return StormTrack.STRAIGHT;
        static float H(float v) => RegionalWind.QuantizeHalf(v);
        return new StormTrack(Array.ConvertAll(track.North, H), Array.ConvertAll(track.South, H));
    }

    private static float WeatherWeight(PlanetTile tile, Tile data, WeatherDef def)
    {
        float weight = 0f;
        var records = data.PrimaryBiome?.baseWeatherCommonalities;
        if (records != null)
        {
            for (int i = 0; i < records.Count; i++)
            {
                if (records[i].weather != def) continue;
                weight = records[i].commonality * (def.commonalityRainfallFactor?.Evaluate(data.rainfall) ?? 1f);
                break;
            }
        }
        foreach (var mutator in data.Mutators)
            mutator.Worker?.MutateWeatherCommonalityFor(def, tile, ref weight);
        return weight;
    }

    private static Dictionary<string, float> AllTrackedWeights(PlanetTile tile, Tile data)
    {
        Dictionary<string, float> weights = [];
        foreach (string name in StormFixtureBaseline.TrackedWeathers)
        {
            WeatherDef? def = DefDatabase<WeatherDef>.GetNamedSilentFail(name);
            weights[name] = def != null ? WeatherWeight(tile, data, def) : 0f;
        }
        return weights;
    }

    private static void ReadOceanTemps(PlanetLayer surface, int tileId, out float meanC, out float winterMinC, out float summerMaxC)
    {
        Tile tile = surface.Tiles[tileId];
        meanC = tile.temperature;
        float[]? wArr = PlanetsmithClimateCache.WinterMinimumTemperature;
        float[]? sArr = PlanetsmithClimateCache.SummerMaximumTemperature;
        float w = wArr != null && tileId < wArr.Length ? RegionalWind.QuantizeHalf(wArr[tileId]) : float.NaN;
        float s = sArr != null && tileId < sArr.Length ? RegionalWind.QuantizeHalf(sArr[tileId]) : float.NaN;
        if (float.IsFinite(w) && float.IsFinite(s) && w <= s && s < GenerationContext.UNSET_SEASONAL_TEMPERATURE)
        {
            winterMinC = w;
            summerMaxC = s;
        }
        else
        {
            winterMinC = meanC;
            summerMaxC = meanC;
        }
    }

    private static void AnalyzeNeighbors(
        PlanetLayer surface,
        PlanetTile tile,
        StormTrack savedTrack,
        out bool hasAdjacentOcean,
        out bool hasAdjacentEastOcean,
        out int upwindId,
        out string upwindBiome,
        out float fromHeading,
        out float oceanMeanC,
        out float oceanWinterMinC,
        out float oceanSummerMaxC)
    {
        hasAdjacentOcean = false;
        hasAdjacentEastOcean = false;
        upwindId = -1;
        upwindBiome = "None";
        fromHeading = float.NaN;
        oceanMeanC = float.NaN;
        oceanWinterMinC = float.NaN;
        oceanSummerMaxC = float.NaN;

        Vector2 ll = surface.LongLatOf(tile);
        Vector3 center = surface.GetTileCenter(tile);
        Vector3 toward = WindModel.PrevailingWind(center, ll, savedTrack);
        TileWindReader.TrySourceHeading(surface, center, toward, out fromHeading);

        Vector3 normal = center.normalized;
        int count = surface.GetTileNeighborCount(tile);
        float bestAlign = 0f;
        int warmestEastOceanId = -1;
        float warmestEastSummer = float.NegativeInfinity;
        int warmestAnyOceanId = -1;
        float warmestAnySummer = float.NegativeInfinity;

        for (int i = 0; i < count; i++)
        {
            PlanetTile other = surface.GetTileNeighbor(tile, i);
            Tile otherTile = surface.Tiles[other.tileId];
            string bName = otherTile.PrimaryBiome?.defName ?? "None";
            Vector3 otherCenter = surface.GetTileCenter(other);

            if (bName == "Ocean")
            {
                hasAdjacentOcean = true;
                ReadOceanTemps(surface, other.tileId, out _, out _, out float oSum);
                if (oSum > warmestAnySummer)
                {
                    warmestAnySummer = oSum;
                    warmestAnyOceanId = other.tileId;
                }
                float headingToOther = surface.GetHeadingFromTo(center, otherCenter);
                if (float.IsFinite(headingToOther) && headingToOther >= 30f && headingToOther <= 150f)
                {
                    hasAdjacentEastOcean = true;
                    if (oSum > warmestEastSummer)
                    {
                        warmestEastSummer = oSum;
                        warmestEastOceanId = other.tileId;
                    }
                }
            }

            if (toward.sqrMagnitude > 0f && float.IsFinite(toward.sqrMagnitude))
            {
                Vector3 tangent = (otherCenter - normal * Vector3.Dot(otherCenter, normal)).normalized;
                float align = Vector3.Dot(-toward, tangent);
                if (align > 0f && float.IsFinite(align) &&
                    (upwindId < 0 || align > bestAlign || (align == bestAlign && other.tileId < upwindId)))
                {
                    bestAlign = align;
                    upwindId = other.tileId;
                    upwindBiome = bName;
                }
            }
        }

        int refOcean = upwindId >= 0 && upwindBiome == "Ocean" ? upwindId
            : warmestEastOceanId >= 0 ? warmestEastOceanId
            : warmestAnyOceanId;
        if (refOcean >= 0)
            ReadOceanTemps(surface, refOcean, out oceanMeanC, out oceanWinterMinC, out oceanSummerMaxC);
    }

    private static SelectionReport RunDiscovery(PickleContext ctx, string profile, string seed, float coverage)
    {
        PlanetLayer surface = Find.WorldGrid.Surface;
        StormTrack savedTrack = SavedTrack(PlanetsmithClimateCache.StormTrack);
        ClimateTuning? tuning = Find.World.GetComponent<PlanetsmithWorldComponent>()?.Settings?.tuning;
        float monsoonTuning = tuning != null && float.IsFinite(tuning.monsoonStrength) ? tuning.monsoonStrength : 1f;

        WeatherDef? wRain = DefDatabase<WeatherDef>.GetNamedSilentFail("Rain");
        WeatherDef? wFoggyRain = DefDatabase<WeatherDef>.GetNamedSilentFail("FoggyRain");
        WeatherDef? wRainyThunder = DefDatabase<WeatherDef>.GetNamedSilentFail("RainyThunderstorm");
        WeatherDef? wDryThunder = DefDatabase<WeatherDef>.GetNamedSilentFail("DryThunderstorm");
        WeatherDef? wSnowGentle = DefDatabase<WeatherDef>.GetNamedSilentFail("SnowGentle");
        WeatherDef? wSnowHard = DefDatabase<WeatherDef>.GetNamedSilentFail("SnowHard");
        WeatherDef? wOvercast = DefDatabase<WeatherDef>.GetNamedSilentFail("Overcast");
        WeatherDef? wWindy = DefDatabase<WeatherDef>.GetNamedSilentFail("Windy");
        WeatherDef? wSandstorm = DefDatabase<WeatherDef>.GetNamedSilentFail("Sandstorm");
        WeatherDef? wBlizzard = DefDatabase<WeatherDef>.GetNamedSilentFail("Blizzard");
        WeatherDef? wTorrential = DefDatabase<WeatherDef>.GetNamedSilentFail("TorrentialRain");

        Dictionary<string, List<CandidateInfo>> pools = new()
        {
            ["1"] = [], ["2"] = [], ["3"] = [], ["4a"] = [], ["4b"] = [],
            ["5"] = [], ["6"] = [], ["7"] = [], ["8"] = [],
        };

        int totalLand = 0;
        int eligibleCommon = 0;

        for (int i = 0; i < surface.TilesCount; i++)
        {
            Tile data = surface.Tiles[i];
            if (data.WaterCovered || data.PrimaryBiome == null)
                continue;
            totalLand++;

            PlanetTile tile = new(i);
            if (!TileFinder.IsValidTileForNewSettlement(tile))
                continue;
            if (data.Mutators.Any(m => m.additionalGameConditions is { Count: > 0 }))
                continue;
            if (data.Mutators.Any(m => m.weathersToAffect is { Count: > 0 }))
                continue;
            if (!TileClimateReader.TryGetTileClimate(tile, out TileClimate climate) || !climate.Has(ClimateFields.All))
                continue;

            eligibleCommon++;

            // Use saved-precision quantized fields so selection is invariant across reload.
            float rain = climate.AnnualRainfallMm;
            float annualMean = climate.AnnualMeanCelsius;
            float winterMin = RegionalWind.QuantizeHalf(climate.WinterMinimumCelsius);
            float summerMax = RegionalWind.QuantizeHalf(climate.SummerMaximumCelsius);
            float inland = RegionalWind.QuantizeHalf(climate.Continentality);
            float aridity = RegionalWind.QuantizeHalf(climate.AridityRatio);
            float rainShadow = RegionalWind.QuantizeHalf(climate.RainShadow);
            float coastalAnom = RegionalWind.QuantizeHalf(climate.CoastalAnomaly);
            float rawMonsoon = RegionalWind.QuantizeHalf(climate.MonsoonStrength);
            float monsoonRain = tuning != null ? MonsoonPass.RainfallAt(rawMonsoon, tuning) : 0f;
            float monsoonShare = rain > 0f && float.IsFinite(monsoonRain)
                ? WeatherTendency.MonsoonShare(monsoonRain, rain) : 0f;

            Vector2 ll = surface.LongLatOf(tile);
            float lon = ll.x;
            float lat = ll.y;
            float beltLat = savedTrack.BeltLatitude(ll);
            float beltScore = RegionalWind.BeltScore(beltLat);
            bool hasRiver = data is SurfaceTile st && !st.Rivers.NullOrEmpty();
            string biome = data.PrimaryBiome.defName;

            AnalyzeNeighbors(surface, tile, savedTrack, out bool hasAdjOcean, out bool hasAdjEastOcean,
                out _, out string upwindBiome, out float fromHeading, out _, out _, out float oceanSummerMax);
            bool upwindOcean = upwindBiome == "Ocean";
            bool upwindWater = upwindBiome is "Ocean" or "Lake" or "SeaIce";

            bool eRain = wRain != null && WeatherWeight(tile, data, wRain) > 0f;
            bool eFoggyRain = wFoggyRain != null && WeatherWeight(tile, data, wFoggyRain) > 0f;
            bool eRainyThunder = wRainyThunder != null && WeatherWeight(tile, data, wRainyThunder) > 0f;
            bool eDryThunder = wDryThunder != null && WeatherWeight(tile, data, wDryThunder) > 0f;
            bool eSnowGentle = wSnowGentle != null && WeatherWeight(tile, data, wSnowGentle) > 0f;
            bool eSnowHard = wSnowHard != null && WeatherWeight(tile, data, wSnowHard) > 0f;
            bool eOvercast = wOvercast != null && WeatherWeight(tile, data, wOvercast) > 0f;
            bool eWindy = wWindy != null && WeatherWeight(tile, data, wWindy) > 0f;
            bool eSandstorm = wSandstorm != null && WeatherWeight(tile, data, wSandstorm) > 0f;
            bool eBlizzard = wBlizzard != null && WeatherWeight(tile, data, wBlizzard) > 0f;
            bool eTorrential = wTorrential != null && WeatherWeight(tile, data, wTorrential) > 0f;

            CandidateInfo Make(float score) => new(
                i, score, biome, lon, lat, beltLat, beltScore, hasRiver, hasAdjOcean, hasAdjEastOcean,
                upwindBiome, float.IsFinite(fromHeading) ? fromHeading : -1f,
                float.IsFinite(oceanSummerMax) ? oceanSummerMax : -999f, rain, annualMean, winterMin, summerMax,
                inland, aridity, rainShadow, coastalAnom, monsoonShare);

            // 1 · Afternoon thunderstorms
            if (MathF.Abs(lat) <= 23.5f && annualMean >= 20f && winterMin >= 12f && rain >= 1200f &&
                aridity >= 0.8f && monsoonShare <= 0.35f && eRainyThunder)
            {
                float score = annualMean / 30f + MathF.Min(aridity, 2f) * 0.5f +
                    (biome is "TropicalRainforest" or "TropicalSwamp" ? 0.5f : 0f);
                pools["1"].Add(Make(score));
            }

            // 2 · Rainy season (required south, river, adjacent ocean, TorrentialRain)
            if (lat < 0f && hasRiver && hasAdjOcean && eTorrential &&
                biome is "TropicalRainforest" or "TropicalSwamp" or "TemperateSwamp" &&
                eRain && eFoggyRain && winterMin >= 5f && monsoonShare >= 0.35f)
            {
                float score = monsoonShare * 2f + MathF.Min(rain / 2500f, 1f);
                pools["2"].Add(Make(score));
            }

            // 3 · Grey, windy rain from the sea
            if (MathF.Abs(beltLat) is >= 35f and <= 60f && upwindOcean &&
                float.IsFinite(fromHeading) && fromHeading is >= 180f and <= 360f &&
                annualMean is >= 2f and <= 18f && monsoonShare <= 0.25f && eRain && eFoggyRain)
            {
                float score = beltScore + MathF.Min(rain / 2000f, 1f) +
                    (eOvercast ? 0.3f : 0f) + (eWindy ? 0.3f : 0f);
                pools["3"].Add(Make(score));
            }

            // 4a · Snowy windward coasts
            if (upwindOcean && winterMin <= -5f && annualMean <= 8f && rain >= 400f && eSnowGentle && eSnowHard)
            {
                float score = MathF.Min(-winterMin, 30f) / 30f + MathF.Min(rain / 1500f, 1f) +
                    MathF.Max(beltScore, 0f) * 0.5f;
                pools["4a"].Add(Make(score));
            }

            // 4b · Cold continental blizzards (+ summer squall lines)
            if (biome is "BorealForest" or "Tundra" && eBlizzard && eSnowGentle && eSnowHard && eRainyThunder &&
                inland >= 0.50f && winterMin <= -15f && summerMax >= 10f && rain >= 300f && !hasAdjOcean)
            {
                float score = (hasRiver ? 2.0f : 0f) + inland + MathF.Min(-winterMin, 45f) / 45f +
                    (summerMax >= 12f ? 0.3f : 0f);
                pools["4b"].Add(Make(score));
            }

            // 5 · Dry thunderstorms
            if (eDryThunder && inland >= 0.40f && !hasAdjOcean && summerMax >= 25f &&
                aridity <= 0.65f && rain is >= 100f and <= 700f && monsoonShare <= 0.40f)
            {
                float score = summerMax / 40f + (1f - aridity) + rainShadow * 0.5f +
                    (biome is "AridShrubland" or "Grasslands" ? 0.3f : 0f);
                pools["5"].Add(Make(score));
            }

            // 6 · Dust storms
            if (eSandstorm && biome is "Desert" or "ExtremeDesert" && annualMean >= 15f && summerMax >= 28f &&
                !upwindWater && rain <= 350f)
            {
                float score = (1f - aridity) + beltScore * 0.5f + summerMax / 50f;
                pools["6"].Add(Make(score));
            }

            // 7 · Typhoons / hurricanes (river, east-facing warm coast, TorrentialRain)
            if (MathF.Abs(lat) is >= 10f and <= 35f && hasRiver && eTorrential &&
                biome is "TropicalRainforest" or "TropicalSwamp" or "TemperateSwamp" &&
                hasAdjEastOcean &&
                ((float.IsFinite(fromHeading) && fromHeading is >= 15f and <= 165f) || upwindOcean) &&
                float.IsFinite(oceanSummerMax) && oceanSummerMax >= 22f && winterMin >= 5f)
            {
                float score = (oceanSummerMax - 20f) / 10f +
                    (float.IsFinite(fromHeading) && fromHeading is >= 45f and <= 135f ? 0.5f : 0f) +
                    (upwindOcean ? 0.5f : 0f);
                pools["7"].Add(Make(score));
            }

            // 8 · Settled weather
            if (inland >= 0.40f && !hasAdjOcean && !upwindWater && monsoonShare <= 0.15f && beltScore <= -0.25f)
            {
                float score = -beltScore * 2f + rainShadow * 0.5f + inland * 0.5f +
                    (biome is "AridShrubland" or "TemperateForest" or "Grasslands" ? 0.3f : 0f);
                pools["8"].Add(Make(score));
            }
        }

        // Sort each pool deterministically: highest score, then lowest tileId.
        foreach (var list in pools.Values)
            list.Sort((a, b) =>
            {
                int cmp = b.Score.CompareTo(a.Score);
                return cmp != 0 ? cmp : a.TileId.CompareTo(b.TileId);
            });

        // Select scarcest roles first, ensuring distinct tiles.
        string[] pickOrder = ["2", "7", "4b", "3", "4a", "6", "1", "5", "8"];
        Dictionary<string, CandidateInfo?> chosen = [];
        Dictionary<string, bool> forcedSouth = [];
        HashSet<int> usedTiles = [];

        foreach (string code in pickOrder)
        {
            CandidateInfo? pick = pools[code].FirstOrDefault(c => !usedTiles.Contains(c.TileId));
            chosen[code] = pick;
            forcedSouth[code] = false;
            if (pick != null) usedTiles.Add(pick.TileId);
        }

        // Guarantee >= 3 southern roles (including role 2).
        int SouthCount() => chosen.Values.Count(c => c != null && c.Latitude < 0f);
        string[] southPriority = ["3", "6", "8", "5", "1", "4a", "4b", "7"];
        foreach (string code in southPriority)
        {
            if (SouthCount() >= 3) break;
            if (chosen[code] != null && chosen[code]!.Latitude < 0f) continue;
            CandidateInfo? southPick = pools[code].FirstOrDefault(c => c.Latitude < 0f && !usedTiles.Contains(c.TileId));
            if (southPick == null) continue;
            if (chosen[code] != null) usedTiles.Remove(chosen[code]!.TileId);
            chosen[code] = southPick;
            forcedSouth[code] = true;
            usedTiles.Add(southPick.TileId);
        }

        var roleReports = StormFixtureBaseline.DevSites.Select(s =>
        {
            var pool = pools[s.Code];
            int southN = pool.Count(c => c.Latitude < 0f);
            int sel = chosen[s.Code]?.TileId ?? -1;
            Log.Message($"[Storm discovery] {seed} ({coverage:P0}) role={s.Code} ({s.Name}) pool={pool.Count} south={southN} selected={sel} forcedSouth={forcedSouth[s.Code]}");
            return new RoleSelectionReport(
                s.Code, s.Name, pool.Count, southN, sel, forcedSouth[s.Code],
                pool.Take(3).ToArray());
        }).ToArray();

        return new SelectionReport(seed, coverage, profile, totalLand, eligibleCommon, SouthCount(), roleReports);
    }

    internal static FixtureMetadata ReadMetadata(StormFixtureBaseline.SiteSpec site)
    {
        PlanetLayer surface = Find.WorldGrid.Surface;
        PlanetTile tile = new(site.TileId);
        Tile data = surface.Tiles[site.TileId];
        Vector2 ll = surface.LongLatOf(tile);
        StormTrack savedTrack = SavedTrack(PlanetsmithClimateCache.StormTrack);

        TileClimateReader.TryGetTileClimate(tile, out TileClimate climate);
        PrevailingWind? wind = TileWindReader.Read(tile);
        TileWindFactor.TryGetScores(tile, out RegionalWindScores scores);
        var swing = TemperatureSwing.ForTile(tile);
        RainYear? rainYear = TileRain.ForTile(tile);

        AnalyzeNeighbors(surface, tile, savedTrack, out bool hasAdjOcean, out bool hasAdjEastOcean,
            out _, out string upwindBiome, out float fromHeading,
            out float oMean, out float oMin, out float oMax);

        RainSummary? rainSummary = null;
        if (rainYear != null)
        {
            double avgAbsRain = rainYear.Absent.Average(p => p.Rain);
            double avgAbsSnow = rainYear.Absent.Average(p => p.Snow);
            double avgLocRain = rainYear.Local.Average(p => p.Rain);
            double avgLocSnow = rainYear.Local.Average(p => p.Snow);
            rainSummary = new RainSummary(
                avgAbsRain, avgAbsSnow, avgLocRain, avgLocSnow,
                rainYear.Local.Select(p => p.Rain).ToArray(),
                rainYear.Local.Select(p => p.Snow).ToArray(),
                rainYear.Local.Select(p => p.Reliable).ToArray());
        }

        return new FixtureMetadata(
            Code: site.Code,
            Name: site.Name,
            TileId: site.TileId,
            Biome: data.PrimaryBiome.defName,
            Longitude: ll.x,
            Latitude: ll.y,
            Elevation: data.elevation,
            Hilliness: data.hilliness.ToString(),
            HasRiver: data is SurfaceTile st && !st.Rivers.NullOrEmpty(),
            Settleable: TileFinder.IsValidTileForNewSettlement(tile),
            Mutators: data.Mutators.Select(m => m.defName).OrderBy(n => n, StringComparer.Ordinal).ToArray(),
            HasAdjacentOcean: hasAdjOcean,
            HasAdjacentEastOcean: hasAdjEastOcean,
            UpwindBiome: upwindBiome,
            FromHeading: float.IsFinite(fromHeading) ? fromHeading : -1f,
            PrevailingOctant: wind?.FromOctant ?? -1,
            BeltLatitude: savedTrack.BeltLatitude(ll),
            BeltScore: scores.Belt,
            ExposureScore: scores.Exposure,
            MonsoonWinter: scores.MonsoonWinter,
            MonsoonSummer: scores.MonsoonSummer,
            RegionalWindWinter10: RegionalWind.Factor(scores, -1f, true, 0.10f),
            RegionalWindSummer10: RegionalWind.Factor(scores, 1f, true, 0.10f),
            DiurnalSwingFactor: swing.Factor,
            OceanMeanC: float.IsFinite(oMean) ? oMean : -999f,
            OceanWinterMinC: float.IsFinite(oMin) ? oMin : -999f,
            OceanSummerMaxC: float.IsFinite(oMax) ? oMax : -999f,
            AnnualRainfallMm: climate.AnnualRainfallMm,
            AnnualMeanC: climate.AnnualMeanCelsius,
            WinterMinC: climate.WinterMinimumCelsius,
            SummerMaxC: climate.SummerMaximumCelsius,
            Continentality: climate.Continentality,
            AridityRatio: climate.AridityRatio,
            RainShadow: climate.RainShadow,
            CoastalAnomaly: climate.CoastalAnomaly,
            MonsoonStrength: climate.MonsoonStrength,
            MonsoonShare: climate.MonsoonShare,
            QuantizedContinentality: RegionalWind.QuantizeHalf(climate.Continentality),
            QuantizedAridity: RegionalWind.QuantizeHalf(climate.AridityRatio),
            QuantizedRainShadow: RegionalWind.QuantizeHalf(climate.RainShadow),
            QuantizedCoastalAnomaly: RegionalWind.QuantizeHalf(climate.CoastalAnomaly),
            QuantizedMonsoonStrength: RegionalWind.QuantizeHalf(climate.MonsoonStrength),
            QuantizedWinterMinC: RegionalWind.QuantizeHalf(climate.WinterMinimumCelsius),
            QuantizedSummerMaxC: RegionalWind.QuantizeHalf(climate.SummerMaximumCelsius),
            TileRainSummary: rainSummary,
            WeatherWeights: AllTrackedWeights(tile, data));
    }

    internal static async Task GenerateWorldAndStart(PickleContext ctx, string seed, float coverage, int startingTileId)
    {
        foreach (Dialog_MessageBox dialog in Find.WindowStack.Windows.OfType<Dialog_MessageBox>().ToList())
            dialog.Close(doCloseSound: false);
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);
        Game? previous = Current.Game;
        var prevSettings = PlanetsmithWorldParameters.Pending;

        LongEventHandler.QueueLongEvent(() =>
        {
            MemoryUtility.ClearAllMapsAndWorld();
            Rand.PushState(StormFixtureBaseline.WorldgenSeed);
            try
            {
                Current.ProgramState = ProgramState.Entry;
                Current.Game = new Game
                {
                    InitData = new GameInitData(),
                    Scenario = ScenarioDefOf.Crashlanded.scenario,
                };
                Find.Scenario.PreConfigure();
                Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
                PlanetsmithWorldParameters.Pending = new PlanetsmithWorldSettings();
                Current.Game.World = WorldGenerator.GenerateWorld(coverage, seed, OverallRainfall.Normal,
                    OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
                if (startingTileId >= 0)
                {
                    Find.GameInitData.startingTile = new PlanetTile(startingTileId);
                    Find.GameInitData.mapSize = StormFixtureBaseline.MapSize;
                    Find.Scenario.PostIdeoChosen();
                    PageUtility.InitGameStart();
                }
            }
            finally
            {
                Rand.PopState();
                PlanetsmithWorldParameters.Pending = prevSettings;
            }
        }, startingTileId >= 0 ? "GeneratingMap" : "GeneratingWorld", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);

        if (startingTileId >= 0)
        {
            await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, previous) &&
                Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
                Find.CurrentMap != null, 180f);
            await ctx.WaitTicks(2);
        }
        else
        {
            await ctx.WaitUntil(() => Find.World != null && !LongEventHandler.AnyEventNowOrWaiting &&
                PlanetsmithClimateCache.IsValid, 180f);
        }
    }

    [Given("the 11a-3 storm fixture world is prepared", TimeoutSeconds = 300)]
    public static async Task PrepareFixtureWorld(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(ModsConfig.IsActive("aspctt.planetsmithaddonsettlements"),
            "Planetsmith - Settlements Addon must be active in Task 11 profiles.");

        string? envSeed = Environment.GetEnvironmentVariable("LW_STORM_SEED");
        string? envCov = Environment.GetEnvironmentVariable("LW_STORM_COVERAGE");
        string seed = StormFixtureBaseline.DevWorldSeed;
        float coverage = StormFixtureBaseline.DevWorldCoverage;

        if (!discoverMode)
        {
            ctx.Require(string.IsNullOrEmpty(envSeed),
                "LW_STORM_SEED is only allowed in discovery mode (LW_STORM_DISCOVER=1).");
            ctx.Require(string.IsNullOrEmpty(envCov),
                "LW_STORM_COVERAGE is only allowed in discovery mode (LW_STORM_DISCOVER=1).");
        }
        else
        {
            if (!string.IsNullOrEmpty(envSeed))
                seed = envSeed;
            if (!string.IsNullOrEmpty(envCov))
            {
                ctx.Require(float.TryParse(envCov, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) &&
                    parsed is > 0f and <= 1f, $"Invalid LW_STORM_COVERAGE '{envCov}'.");
                coverage = parsed;
            }
            ctx.Require(!string.Equals(seed, StormFixtureBaseline.ConfirmWorldSeed, StringComparison.Ordinal),
                "Refusing to generate the reserved confirmation world before 11h.");
        }

        if (discoverMode)
        {
            await GenerateWorldAndStart(ctx, seed, coverage, -1);
            SelectionReport report = RunDiscovery(ctx, profile, seed, coverage);
            StormFixtureBaseline.WriteJson($"selection-{profile}.json", report);
            Log.Message($"[Storm discovery] wrote selection-{profile}.json (south={report.SouthernSelectedCount})");
            return;
        }

        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        settings.ApplyPreset(WeatherPreset.Balanced);
        settings.RegionalWind = true;

        await GenerateWorldAndStart(ctx, seed, coverage, StormFixtureBaseline.DevSites[0].TileId);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        StormFixtureBaseline.OpenMaps(ctx, StormFixtureBaseline.DevSites);

        preReloadMeta = [];
        foreach (var site in StormFixtureBaseline.DevSites)
        {
            FixtureMetadata meta = ReadMetadata(site);
            ctx.Require(meta.TileRainSummary != null, $"TileRain.ForTile returned null for {site.Code} ({site.TileId}).");
            preReloadMeta[site.Code] = meta;
        }
    }

    [When("I verify 11a-3 reload parity and capture present baselines", TimeoutSeconds = 600)]
    public static void VerifyReloadAndCaptureBaselines(PickleContext ctx)
    {
        if (discoverMode)
            return;

        ctx.Require(preReloadMeta != null, "Pre-reload metadata was not recorded.");
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        settings.ApplyPreset(WeatherPreset.Balanced);
        settings.RegionalWind = true;

        double maxRainDrift = 0.0;
        double maxSnowDrift = 0.0;
        List<FixtureMetadata> postMetaList = [];

        foreach (var site in StormFixtureBaseline.DevSites)
        {
            FixtureMetadata before = preReloadMeta![site.Code];
            FixtureMetadata after = ReadMetadata(site);
            postMetaList.Add(after);

            ctx.Assert(after.QuantizedContinentality == before.QuantizedContinentality &&
                after.QuantizedAridity == before.QuantizedAridity &&
                after.QuantizedRainShadow == before.QuantizedRainShadow &&
                after.QuantizedCoastalAnomaly == before.QuantizedCoastalAnomaly &&
                after.QuantizedMonsoonStrength == before.QuantizedMonsoonStrength &&
                after.QuantizedWinterMinC == before.QuantizedWinterMinC &&
                after.QuantizedSummerMaxC == before.QuantizedSummerMaxC,
                $"Quantized climate fields changed across reload on {site.Code} ({site.TileId}).");

            ctx.Assert(after.BeltScore == before.BeltScore &&
                after.ExposureScore == before.ExposureScore &&
                after.MonsoonWinter == before.MonsoonWinter &&
                after.MonsoonSummer == before.MonsoonSummer &&
                after.PrevailingOctant == before.PrevailingOctant,
                $"Wind scores or octant changed across reload on {site.Code} ({site.TileId}).");

            ctx.Require(after.TileRainSummary != null && before.TileRainSummary != null,
                $"Missing TileRainSummary on {site.Code}.");
            double rDrift = Math.Abs(after.TileRainSummary!.LocalAnnualRain - before.TileRainSummary!.LocalAnnualRain);
            double sDrift = Math.Abs(after.TileRainSummary.LocalAnnualSnow - before.TileRainSummary.LocalAnnualSnow);
            if (rDrift > maxRainDrift) maxRainDrift = rDrift;
            if (sDrift > maxSnowDrift) maxSnowDrift = sDrift;
            ctx.Assert(rDrift <= 0.002 && sDrift <= 0.002,
                $"TileRain drifted across reload on {site.Code}: rain={rDrift:F5}, snow={sDrift:F5}.");
        }

        Dictionary<string, Map> maps = StormFixtureBaseline.OpenMaps(ctx, StormFixtureBaseline.DevSites);
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);

        // Arm 1: API-only
        settings.ApplyPreset(WeatherPreset.ApiOnly);
        ctx.Require(TileWindFactor.ActiveStrength == 0f, "Expected zero wind strength in API-only.");
        List<StormFixtureBaseline.SiteBaseline> apiOnlyRows = [];
        foreach (var site in StormFixtureBaseline.DevSites)
            apiOnlyRows.Add(StormFixtureBaseline.MeasureSite(ctx, "api_only", profile,
                StormFixtureBaseline.DevWorldSeed, StormFixtureBaseline.DevWorldCoverage, site, maps[site.Code]));
        StormFixtureBaseline.WriteJson($"api_only-{profile}.json", apiOnlyRows);

        // Arm 2: 10g Balanced (storms off, Regional Wind on at 10%)
        settings.ApplyPreset(WeatherPreset.Balanced);
        settings.RegionalWind = true;
        ctx.Require(MathF.Abs(TileWindFactor.ActiveStrength - 0.10f) < 1e-5f, "Expected 10% wind strength in Balanced 10g.");
        List<StormFixtureBaseline.SiteBaseline> balancedRows = [];
        foreach (var site in StormFixtureBaseline.DevSites)
            balancedRows.Add(StormFixtureBaseline.MeasureSite(ctx, "balanced_10g", profile,
                StormFixtureBaseline.DevWorldSeed, StormFixtureBaseline.DevWorldCoverage, site, maps[site.Code]));
        StormFixtureBaseline.WriteJson($"balanced_10g-{profile}.json", balancedRows);

        // Visited NPC settlement check
        var visited = StormFixtureBaseline.CheckVisitedNpcSettlement(ctx);

        StormFixtureBaseline.WriteJson($"meta-{profile}.json", new MetaBundle(
            profile, StormFixtureBaseline.DevWorldSeed, StormFixtureBaseline.DevWorldCoverage,
            ModsConfig.OdysseyActive, ModsConfig.AnomalyActive, maxRainDrift, maxSnowDrift,
            postMetaList.ToArray(), visited));
        Log.Message($"[Storm fixtures] {profile} done. maxReloadRainDrift={maxRainDrift:F6} maxReloadSnowDrift={maxSnowDrift:F6}");
    }

    [When("I save and reload if 11a-3 is locked", TimeoutSeconds = 180)]
    public static async Task SaveAndReloadIfLocked(PickleContext ctx)
    {
        if (discoverMode)
            return;

        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        string saveName = $"lw-11a3-reload-{profile}";
        GameDataSaveLoader.SaveGame(saveName);
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 60f);

        LongEventHandler.QueueLongEvent(() =>
        {
            GameDataSaveLoader.LoadGame(saveName);
        }, "LoadingLongEvent", false, null);

        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Playing &&
            !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null &&
            PlanetsmithClimateCache.IsValid, 120f);
        await ctx.WaitTicks(2);
    }
}
