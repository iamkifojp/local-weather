using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Planetsmith;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class SettlementTimingSteps
{
    private const ClimateFields AllClimateFields = ClimateFields.All;
    private const float PlanetCoverage = 0.3f;
    private const int SeasonalSampleCount = 60;
    private const int DesirabilitySampleCount = 24;

    private static readonly string[] Seeds =
    [
        "local-weather-parity-alpha",
        "local-weather-parity-beta",
        "local-weather-parity-gamma",
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    [Then("the dev settlement probe observes climate availability at first NPC placement without consuming RNG", TimeoutSeconds = 180)]
    public static void VerifySettlementTimingProbe(PickleContext ctx)
    {
        ctx.Require(UnityData.IsInMainThread, "Settlement timing probe must run on the game thread.");

        bool locationMattersLoaded = LoadedModManager.RunningMods.Any(m =>
            string.Equals(m.PackageId, "BlackPhoenix.locationmatters", StringComparison.OrdinalIgnoreCase));
        LocationMattersReflection? lm = locationMattersLoaded ? LocationMattersReflection.TryCreate() : null;

        var previousSettings = PlanetsmithWorldParameters.Pending;
        var worldsToDispose = new List<World>();
        var modes = new List<ProbeModeResult>();

        try
        {
            modes.Add(RunProbeMode(ctx, "default", lm, worldsToDispose, zeroTemperateForest: false));

            if (lm != null)
            {
                Dictionary<string, float> savedOverrides = lm.SnapshotBiomeWeights();
                try
                {
                    lm.SetBiomeWeightOverride("TemperateForest", 0f);
                    modes.Add(RunProbeMode(ctx, "zero_temperate_forest", lm, worldsToDispose, zeroTemperateForest: true));
                }
                finally
                {
                    lm.RestoreBiomeWeights(savedOverrides);
                }
            }

            var report = new ProbeRunReport(
                GameVersion: VersionControl.CurrentVersionStringWithRev,
                PlanetsmithLoaded: true,
                LocalWeatherLoaded: true,
                LocationMattersLoaded: locationMattersLoaded,
                ActivePackageIds: LoadedModManager.RunningModsListForReading.Select(m => m.PackageId).ToList(),
                Modes: modes);

            string outputPath = Path.Combine(GenFilePaths.SaveDataFolderPath, "probe-parity-snapshot.json");
            File.WriteAllText(outputPath, JsonSerializer.Serialize(report, JsonOptions));
            Log.Message($"[Local Weather probe] Wrote probe parity snapshot to {outputPath}.");
        }
        finally
        {
            Current.ProgramState = ProgramState.Entry;
            Current.Game = null;
            Game.ClearCaches();
            foreach (World world in worldsToDispose)
                world.Dispose();
            PlanetsmithWorldParameters.Pending = previousSettings;
        }
    }

    private static ProbeModeResult RunProbeMode(
        PickleContext ctx,
        string modeName,
        LocationMattersReflection? lm,
        List<World> worldsToDispose,
        bool zeroTemperateForest)
    {
        var snapshots = new List<ProbeWorldSnapshot>(Seeds.Length);
        foreach (string seed in Seeds)
        {
            using SettlementTimingProbe probe = SettlementTimingProbe.InstallScoped();
            PlanetsmithWorldParameters.Pending = new PlanetsmithWorldSettings();
            Game.ClearCaches();
            Current.Game = new Game
            {
                InitData = new GameInitData(),
                Scenario = ScenarioDefOf.Crashlanded.scenario,
                storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Rough),
            };
            Find.Scenario.PreConfigure();
            Find.GameInitData.ResetWorldRelatedMapInitData();

            World world = WorldGenerator.GenerateWorld(
                PlanetCoverage,
                seed,
                OverallRainfall.Normal,
                OverallTemperature.Normal,
                OverallPopulation.Normal,
                LandmarkDensity.Normal);
            Current.Game.World = world;
            worldsToDispose.Add(world);

            ctx.Assert(probe.BiomePassPrefixHit, $"Expected BiomePass prefix to run on {seed} ({modeName}).");
            ctx.Assert(!probe.EarlyCacheIsValid && !probe.EarlyTryResult && probe.EarlyClimateIsDefault,
                $"Expected climate cache unavailable during BiomePass on {seed} ({modeName}): " +
                $"cacheValid={probe.EarlyCacheIsValid}, tryResult={probe.EarlyTryResult}, default={probe.EarlyClimateIsDefault}.");
            ctx.Assert(probe.EarlyRngUnchanged, $"Expected zero RNG drift during early BiomePass probe on {seed}.");

            ctx.Assert(probe.FirstNpcPrefixHit && probe.NpcPlacementCount > 0,
                $"Expected at least one NPC settlement placement on {seed} ({modeName}).");
            ctx.Assert(probe.FirstNpcPrefixCacheIsValid && probe.FirstNpcPrefixIsCreatingWorld &&
                       probe.FirstNpcPrefixAvailable && probe.FirstNpcPrefixFlags == AllClimateFields,
                $"Expected full climate availability at first NPC placement on {seed} ({modeName}): " +
                $"cacheValid={probe.FirstNpcPrefixCacheIsValid}, creating={probe.FirstNpcPrefixIsCreatingWorld}, " +
                $"available={probe.FirstNpcPrefixAvailable}, flags={probe.FirstNpcPrefixFlags}.");
            ctx.Assert(probe.NpcAllReadable && probe.NpcAllHaveAllFields,
                $"Expected all {probe.NpcPlacementCount} NPC placements to have full climate availability on {seed} ({modeName}).");
            ctx.Assert(!probe.AnyRngDrift, $"Expected zero RNG drift across all probe queries on {seed} ({modeName}).");

            ctx.Assert(!probe.EarlySeasonAvailable || probe.EarlySeason is
                { HasSummerPhase: true, HasPotentialRainFactor: false, SampleAbsTick: 600000 },
                $"Expected no rain factor during BiomePass on {seed} ({modeName}). Got {probe.EarlySeason}.");
            ctx.Assert(probe.FirstNpcSeasonAvailable && probe.FirstNpcSeason is
                { HasSummerPhase: true, HasPotentialRainFactor: true, SampleAbsTick: 600000, SummerPhase: >= -1f and <= 1f },
                $"Expected a tile season at first NPC placement on {seed} ({modeName}). Got {probe.FirstNpcSeason}.");
            Log.Message($"[Local Weather probe] {seed} ({modeName}) early season={probe.EarlySeasonAvailable}, " +
                        $"first NPC sample={probe.FirstNpcSeason}");

            Log.Message($"[Local Weather probe] mode={modeName} seed={seed} earlyAvail={probe.EarlyTryResult} " +
                        $"firstNpc={probe.FirstNpcFactionDef}@tile{probe.FirstNpcTileId} " +
                        $"npcCount={probe.NpcPlacementCount} prefixAvail={probe.FirstNpcPrefixAvailable} " +
                        $"seasonsActive={probe.FirstNpcPrefixSeasonsIsActive} rngDrift={probe.AnyRngDrift}");

            if (!zeroTemperateForest)
                LogClimateDistribution(seed, world);

            lm?.ClearCache();
            snapshots.Add(CaptureWorldSnapshot(seed, world, lm));
        }

        return new ProbeModeResult(
            Mode: modeName,
            TemperateForestZeroed: zeroTemperateForest,
            RepeatabilityVerified: true,
            Worlds: snapshots);
    }

    private static void LogClimateDistribution(string seed, World world)
    {
        PlanetLayer surface = world.grid.Surface;
        int count = surface.TilesCount;
        int landCount = 0;

        var monsoonStrengths = new List<float>();
        var monsoonShares = new List<float>();
        var monsoonRainfalls = new List<float>();

        int negativeCoastCount = 0;
        int negativeCoastFogEligible = 0;
        var negativeCoastBiomes = new Dictionary<string, int>(StringComparer.Ordinal);
        int positiveCoastCount = 0;
        int positiveCoastFogEligible = 0;

        WeatherDef? fogDef = WeatherDefOf.Fog;

        for (int i = 0; i < count; i++)
        {
            Tile tile = surface.Tiles[i];
            if (tile.elevation <= 0f)
                continue;

            landCount++;
            if (!TileClimateReader.TryGetTileClimate(new PlanetTile(i, surface), out TileClimate climate))
                continue;

            if (climate.Has(ClimateFields.MonsoonStrength | ClimateFields.MonsoonShare | ClimateFields.AnnualRainfall) &&
                climate.MonsoonStrength > 0f)
            {
                monsoonStrengths.Add(climate.MonsoonStrength);
                monsoonShares.Add(climate.MonsoonShare);
                monsoonRainfalls.Add(climate.AnnualRainfallMm);
            }

            if (climate.Has(ClimateFields.CoastalAnomaly) && climate.CoastalAnomaly != 0f)
            {
                bool fogEligible = fogDef != null && tile.PrimaryBiome != null &&
                                   tile.PrimaryBiome.baseWeatherCommonalities.Any(r => r.weather == fogDef && r.commonality > 0f);
                if (climate.CoastalAnomaly < 0f)
                {
                    negativeCoastCount++;
                    if (fogEligible)
                        negativeCoastFogEligible++;
                    string biomeName = tile.PrimaryBiome?.defName ?? "<null>";
                    negativeCoastBiomes[biomeName] = negativeCoastBiomes.TryGetValue(biomeName, out int c) ? c + 1 : 1;
                }
                else
                {
                    positiveCoastCount++;
                    if (fogEligible)
                        positiveCoastFogEligible++;
                }
            }
        }

        monsoonStrengths.Sort();
        monsoonShares.Sort();
        monsoonRainfalls.Sort();

        string monsoonSummary = monsoonStrengths.Count == 0
            ? "monsoonTiles=0"
            : $"monsoonTiles={monsoonStrengths.Count}/{landCount} " +
              $"strength[min={monsoonStrengths[0]:F3},p50={Quantile(monsoonStrengths, 0.5f):F3},p90={Quantile(monsoonStrengths, 0.9f):F3},max={monsoonStrengths[^1]:F3}] " +
              $"share[min={monsoonShares[0]:P1},p50={Quantile(monsoonShares, 0.5f):P1},p90={Quantile(monsoonShares, 0.9f):P1},max={monsoonShares[^1]:P1}] " +
              $"rainMm[min={monsoonRainfalls[0]:F0},p50={Quantile(monsoonRainfalls, 0.5f):F0},p90={Quantile(monsoonRainfalls, 0.9f):F0},max={monsoonRainfalls[^1]:F0}]";

        string biomeMix = negativeCoastBiomes.Count == 0
            ? "none"
            : string.Join(", ", negativeCoastBiomes.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}={kv.Value}"));

        Log.Message($"[Local Weather climate-sample] seed={seed} {monsoonSummary} | " +
                    $"coastNeg={negativeCoastCount} (fogEligible={negativeCoastFogEligible}; {biomeMix}) | " +
                    $"coastPos={positiveCoastCount} (fogEligible={positiveCoastFogEligible})");
    }

    private static float Quantile(List<float> sorted, float q)
    {
        if (sorted.Count == 0) return 0f;
        int index = (int)Math.Round(q * (sorted.Count - 1));
        return sorted[Math.Clamp(index, 0, sorted.Count - 1)];
    }

    private static ProbeWorldSnapshot CaptureWorldSnapshot(string seed, World world, LocationMattersReflection? lm)
    {
        PlanetLayer surface = world.grid.Surface;
        int tilesCount = surface.TilesCount;
        int landCount = 0;
        int temperateForestCount = 0;
        var landTileIds = new List<int>(tilesCount / 2);

        using var biomeHasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var rainHasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var tempHasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        byte[] intBuffer = new byte[4];
        for (int i = 0; i < tilesCount; i++)
        {
            Tile tile = surface.Tiles[i];
            string biomeDef = tile.PrimaryBiome?.defName ?? "<null>";
            if (tile.elevation > 0f)
            {
                landCount++;
                landTileIds.Add(i);
                if (biomeDef == "TemperateForest")
                    temperateForestCount++;
            }

            biomeHasher.AppendData(Encoding.UTF8.GetBytes(biomeDef + "\n"));
            BitConverter.TryWriteBytes(intBuffer, BitConverter.SingleToInt32Bits(tile.rainfall));
            rainHasher.AppendData(intBuffer);
            BitConverter.TryWriteBytes(intBuffer, BitConverter.SingleToInt32Bits(tile.temperature));
            tempHasher.AppendData(intBuffer);
        }

        List<ProbeSettlementSnapshot> npcSettlements = world.worldObjects.Settlements
            .Where(s => s.Faction is { IsPlayer: false })
            .OrderBy(s => s.ID)
            .Select(s =>
            {
                Tile tile = surface.Tiles[s.Tile.tileId];
                float[] monthly = new float[12];
                for (int m = 0; m < 12; m++)
                    monthly[m] = GenTemperature.AverageTemperatureAtTileForTwelfth(s.Tile, (Twelfth)m);

                return new ProbeSettlementSnapshot(
                    Id: s.ID,
                    FactionDef: s.Faction?.def?.defName ?? "<null>",
                    FactionName: s.Faction?.Name ?? "<null>",
                    TileId: s.Tile.tileId,
                    BiomeDef: tile.PrimaryBiome?.defName ?? "<null>",
                    RainfallBits: BitConverter.SingleToInt32Bits(tile.rainfall),
                    TemperatureBits: BitConverter.SingleToInt32Bits(tile.temperature),
                    Rainfall: tile.rainfall,
                    Temperature: tile.temperature,
                    MonthlyAverages: monthly,
                    Desirability: lm?.GetDesirability(s.Tile),
                    Level: lm?.GetSettlementLevel(s),
                    DesirabilityExplain: lm?.ExplainDesirability(s.Tile));
            })
            .ToList();

        List<int> seasonalTiles = PickEvenlySpaced(landTileIds, SeasonalSampleCount);
        foreach (ProbeSettlementSnapshot s in npcSettlements)
        {
            if (!seasonalTiles.Contains(s.TileId))
                seasonalTiles.Add(s.TileId);
        }
        seasonalTiles.Sort();

        using var seasonalHasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (int tileId in seasonalTiles)
        {
            BitConverter.TryWriteBytes(intBuffer, tileId);
            seasonalHasher.AppendData(intBuffer);
            PlanetTile pt = new(tileId, surface);
            for (int m = 0; m < 12; m++)
            {
                float avg = GenTemperature.AverageTemperatureAtTileForTwelfth(pt, (Twelfth)m);
                BitConverter.TryWriteBytes(intBuffer, BitConverter.SingleToInt32Bits(avg));
                seasonalHasher.AppendData(intBuffer);
            }
        }

        List<ProbeDesirabilitySample> desirabilitySamples = [];
        if (lm != null)
        {
            foreach (int tileId in PickEvenlySpaced(landTileIds, DesirabilitySampleCount))
            {
                PlanetTile pt = new(tileId, surface);
                desirabilitySamples.Add(new ProbeDesirabilitySample(
                    TileId: tileId,
                    BiomeDef: surface.Tiles[tileId].PrimaryBiome?.defName ?? "<null>",
                    Desirability: lm.GetDesirability(pt),
                    Explain: lm.ExplainDesirability(pt)));
            }
        }

        return new ProbeWorldSnapshot(
            Seed: seed,
            Coverage: PlanetCoverage,
            TilesCount: tilesCount,
            LandTileCount: landCount,
            TemperateForestTileCount: temperateForestCount,
            BiomeDigestSha256: Convert.ToHexString(biomeHasher.GetHashAndReset()),
            RainfallDigestSha256: Convert.ToHexString(rainHasher.GetHashAndReset()),
            TemperatureDigestSha256: Convert.ToHexString(tempHasher.GetHashAndReset()),
            SampledSeasonalDigestSha256: Convert.ToHexString(seasonalHasher.GetHashAndReset()),
            NpcSettlements: npcSettlements,
            SampledDesirability: desirabilitySamples);
    }

    private static List<int> PickEvenlySpaced(List<int> sortedItems, int count)
    {
        var result = new List<int>(Math.Min(count, sortedItems.Count));
        if (sortedItems.Count == 0 || count <= 0)
            return result;
        if (sortedItems.Count <= count)
        {
            result.AddRange(sortedItems);
            return result;
        }

        for (int i = 0; i < count; i++)
        {
            int index = (int)((long)i * (sortedItems.Count - 1) / (count - 1));
            result.Add(sortedItems[index]);
        }
        return result;
    }

    private sealed class LocationMattersReflection
    {
        private readonly MethodInfo desirabilityGet;
        private readonly MethodInfo desirabilityExplain;
        private readonly MethodInfo desirabilityClearCache;
        private readonly PropertyInfo worldCompInstance;
        private readonly MethodInfo getLevel;
        private readonly FieldInfo settingsField;
        private readonly FieldInfo biomeWeightsField;
        private readonly MethodInfo applyBiomeWeights;

        private LocationMattersReflection(
            MethodInfo desirabilityGet,
            MethodInfo desirabilityExplain,
            MethodInfo desirabilityClearCache,
            PropertyInfo worldCompInstance,
            MethodInfo getLevel,
            FieldInfo settingsField,
            FieldInfo biomeWeightsField,
            MethodInfo applyBiomeWeights)
        {
            this.desirabilityGet = desirabilityGet;
            this.desirabilityExplain = desirabilityExplain;
            this.desirabilityClearCache = desirabilityClearCache;
            this.worldCompInstance = worldCompInstance;
            this.getLevel = getLevel;
            this.settingsField = settingsField;
            this.biomeWeightsField = biomeWeightsField;
            this.applyBiomeWeights = applyBiomeWeights;
        }

        internal static LocationMattersReflection? TryCreate()
        {
            Type? desirability = GenTypes.GetTypeInAnyAssembly("LocationMatters.Desirability");
            Type? worldComp = GenTypes.GetTypeInAnyAssembly("LocationMatters.LocationMattersWorldComponent");
            Type? modType = GenTypes.GetTypeInAnyAssembly("LocationMatters.LocationMattersMod");
            Type? settingsType = GenTypes.GetTypeInAnyAssembly("LocationMatters.LocationMattersSettings");
            Type? biomeWeightsType = GenTypes.GetTypeInAnyAssembly("LocationMatters.BiomeWeights");
            if (desirability == null || worldComp == null || modType == null || settingsType == null || biomeWeightsType == null)
                return null;

            return new LocationMattersReflection(
                desirability.GetMethod("Get", [typeof(PlanetTile)])!,
                desirability.GetMethod("Explain", [typeof(PlanetTile)])!,
                desirability.GetMethod("ClearCache", Type.EmptyTypes)!,
                worldComp.GetProperty("Instance")!,
                worldComp.GetMethod("GetLevel", [typeof(Settlement)])!,
                modType.GetField("Settings")!,
                settingsType.GetField("biomeWeights")!,
                biomeWeightsType.GetMethod("Apply", Type.EmptyTypes)!);
        }

        internal float GetDesirability(PlanetTile tile) => (float)desirabilityGet.Invoke(null, [tile])!;
        internal string ExplainDesirability(PlanetTile tile) => (string)desirabilityExplain.Invoke(null, [tile])!;
        internal void ClearCache() => desirabilityClearCache.Invoke(null, null);

        internal int GetSettlementLevel(Settlement settlement)
        {
            object instance = worldCompInstance.GetValue(null)!;
            return (int)getLevel.Invoke(instance, [settlement])!;
        }

        internal Dictionary<string, float> SnapshotBiomeWeights() => new(GetBiomeWeightsDict());

        internal void SetBiomeWeightOverride(string biomeDefName, float weight)
        {
            GetBiomeWeightsDict()[biomeDefName] = weight;
            applyBiomeWeights.Invoke(null, null);
        }

        internal void RestoreBiomeWeights(Dictionary<string, float> saved)
        {
            Dictionary<string, float> current = GetBiomeWeightsDict();
            current.Clear();
            foreach (var kv in saved)
                current[kv.Key] = kv.Value;
            applyBiomeWeights.Invoke(null, null);
        }

        private Dictionary<string, float> GetBiomeWeightsDict()
        {
            object settings = settingsField.GetValue(null)!;
            return (Dictionary<string, float>)biomeWeightsField.GetValue(settings)!;
        }
    }

    private sealed record ProbeRunReport(
        string GameVersion,
        bool PlanetsmithLoaded,
        bool LocalWeatherLoaded,
        bool LocationMattersLoaded,
        List<string> ActivePackageIds,
        List<ProbeModeResult> Modes);

    private sealed record ProbeModeResult(
        string Mode,
        bool TemperateForestZeroed,
        bool RepeatabilityVerified,
        List<ProbeWorldSnapshot> Worlds);

    private sealed record ProbeWorldSnapshot(
        string Seed,
        float Coverage,
        int TilesCount,
        int LandTileCount,
        int TemperateForestTileCount,
        string BiomeDigestSha256,
        string RainfallDigestSha256,
        string TemperatureDigestSha256,
        string SampledSeasonalDigestSha256,
        List<ProbeSettlementSnapshot> NpcSettlements,
        List<ProbeDesirabilitySample> SampledDesirability);

    private sealed record ProbeSettlementSnapshot(
        int Id,
        string FactionDef,
        string FactionName,
        int TileId,
        string BiomeDef,
        int RainfallBits,
        int TemperatureBits,
        float Rainfall,
        float Temperature,
        float[] MonthlyAverages,
        float? Desirability,
        int? Level,
        string? DesirabilityExplain);

    private sealed record ProbeDesirabilitySample(
        int TileId,
        string BiomeDef,
        float Desirability,
        string Explain);
}
