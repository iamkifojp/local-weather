using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Planetsmith;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Parity;

[PickleSteps]
public static class SettlementParitySteps
{
    private static readonly string[] Seeds =
    [
        "local-weather-parity-alpha",
        "local-weather-parity-beta",
        "local-weather-parity-gamma",
    ];

    private const float PlanetCoverage = 0.3f;
    private const int SeasonalSampleCount = 60;
    private const int DesirabilitySampleCount = 24;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    [Then("settlement parity snapshots match across repeated generations of three fixed seeds", TimeoutSeconds = 180)]
    public static void CaptureAndVerifyParitySnapshots(PickleContext ctx)
    {
        ctx.Require(UnityData.IsInMainThread, "Settlement parity fixtures must run on the game thread.");

        bool localWeatherLoaded = LoadedModManager.RunningMods.Any(m =>
            string.Equals(m.PackageId, "iamkifojp.planetsmithlocalweather", StringComparison.OrdinalIgnoreCase));
        bool locationMattersLoaded = LoadedModManager.RunningMods.Any(m =>
            string.Equals(m.PackageId, "BlackPhoenix.locationmatters", StringComparison.OrdinalIgnoreCase));

        LocationMattersBridge? lm = locationMattersLoaded ? LocationMattersBridge.Create(ctx) : null;
        var previousSettings = PlanetsmithWorldParameters.Pending;
        var worldsToDispose = new List<World>();

        try
        {
            var modes = new List<ModeResult>
            {
                RunMode(ctx, "default", lm, worldsToDispose, zeroTemperateForest: false),
            };

            if (lm != null)
            {
                Dictionary<string, float> savedOverrides = lm.SnapshotBiomeWeights();
                try
                {
                    lm.SetBiomeWeightOverride("TemperateForest", 0f);
                    BiomeDef temperateForest = DefDatabase<BiomeDef>.GetNamed("TemperateForest");
                    ctx.Require(temperateForest.settlementSelectionWeight == 0f,
                        $"Expected TemperateForest settlementSelectionWeight == 0f after override, got {temperateForest.settlementSelectionWeight}.");

                    ModeResult zeroMode = RunMode(ctx, "zero_temperate_forest", lm, worldsToDispose, zeroTemperateForest: true);
                    foreach (WorldSnapshot snapshot in zeroMode.Worlds)
                    {
                        ctx.Assert(snapshot.TemperateForestTileCount > 0,
                            $"Expected TemperateForest tiles on {snapshot.Seed} in zero_temperate_forest mode.");
                        int settlementsInForest = snapshot.NpcSettlements.Count(s => s.BiomeDef == "TemperateForest");
                        ctx.Assert(settlementsInForest == 0,
                            $"Expected 0 NPC settlements in TemperateForest when weight=0 on {snapshot.Seed}, found {settlementsInForest}.");
                    }

                    modes.Add(zeroMode);
                }
                finally
                {
                    lm.RestoreBiomeWeights(savedOverrides);
                }
            }

            ParityRunReport report = new(
                GameVersion: VersionControl.CurrentVersionStringWithRev,
                PlanetsmithLoaded: LoadedModManager.RunningMods.Any(m =>
                    string.Equals(m.PackageId, "aspctt.planetsmith", StringComparison.OrdinalIgnoreCase)),
                LocalWeatherLoaded: localWeatherLoaded,
                LocationMattersLoaded: locationMattersLoaded,
                ActivePackageIds: LoadedModManager.RunningModsListForReading.Select(m => m.PackageId).ToList(),
                Modes: modes);

            string outputPath = Path.Combine(GenFilePaths.SaveDataFolderPath, "parity-snapshot.json");
            File.WriteAllText(outputPath, JsonSerializer.Serialize(report, JsonOptions));
            Log.Message($"[Local Weather parity] Wrote snapshot to {outputPath} (modes={modes.Count}, LW={localWeatherLoaded}, LM={locationMattersLoaded}).");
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

    private static ModeResult RunMode(
        PickleContext ctx,
        string modeName,
        LocationMattersBridge? lm,
        List<World> worldsToDispose,
        bool zeroTemperateForest)
    {
        var canonicalWorlds = new List<WorldSnapshot>(Seeds.Length);

        foreach (string seed in Seeds)
        {
            WorldSnapshot run1 = GenerateAndCapture(seed, lm, worldsToDispose);
            WorldSnapshot run2 = GenerateAndCapture(seed, lm, worldsToDispose);

            string? diff = FindFirstDiff(run1, run2);
            ctx.Assert(diff == null,
                $"Repeatability mismatch in mode '{modeName}' for seed '{seed}': {diff}");

            ctx.Assert(run1.NpcSettlements.Count > 0,
                $"Expected NPC settlements for seed '{seed}' in mode '{modeName}', found 0.");

            Log.Message($"[Local Weather parity] mode={modeName} seed={seed} tiles={run1.TilesCount} " +
                        $"npc={run1.NpcSettlements.Count} biomes={run1.BiomeDigestSha256[..12]} " +
                        $"rain={run1.RainfallDigestSha256[..12]} temp={run1.TemperatureDigestSha256[..12]} " +
                        $"seasonal={run1.SampledSeasonalDigestSha256[..12]} dayNightChange={run1.LargestDayNightChange:F3}");

            canonicalWorlds.Add(run1);
        }

        return new ModeResult(
            Mode: modeName,
            TemperateForestZeroed: zeroTemperateForest,
            RepeatabilityVerified: true,
            Worlds: canonicalWorlds);
    }

    private static WorldSnapshot GenerateAndCapture(string seed, LocationMattersBridge? lm, List<World> worldsToDispose)
    {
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

        lm?.ClearCache();
        return CaptureWorldSnapshot(seed, world, lm);
    }

    internal static WorldSnapshot CaptureWorldSnapshot(string seed, World world, LocationMattersBridge? lm)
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

            byte[] biomeBytes = Encoding.UTF8.GetBytes(biomeDef + "\n");
            biomeHasher.AppendData(biomeBytes);

            BitConverter.TryWriteBytes(intBuffer, BitConverter.SingleToInt32Bits(tile.rainfall));
            rainHasher.AppendData(intBuffer);

            BitConverter.TryWriteBytes(intBuffer, BitConverter.SingleToInt32Bits(tile.temperature));
            tempHasher.AppendData(intBuffer);
        }

        List<SettlementSnapshot> npcSettlements = world.worldObjects.Settlements
            .Where(s => s.Faction is { IsPlayer: false })
            .OrderBy(s => s.ID)
            .Select(s => CaptureSettlement(s, surface, lm))
            .ToList();

        List<int> seasonalTiles = PickEvenlySpaced(landTileIds, SeasonalSampleCount);
        foreach (SettlementSnapshot s in npcSettlements)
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

        // Proof of which temperature code ran: the largest gap from the unmodified game's day–night formula.
        float swingChange = 0f;
        foreach (int tileId in seasonalTiles)
        {
            PlanetTile pt = new(tileId, surface);
            for (int hour = 0; hour < 24; hour++)
            {
                float day = GenDate.DayPercent(hour * GenDate.TicksPerHour, world.grid.LongLatOf(pt).x);
                float usual = MathF.Cos(MathF.PI * 2f * (day + 0.32f)) * 7f;
                swingChange = Math.Max(swingChange, Math.Abs(GenTemperature.OffsetFromSunCycle(hour * GenDate.TicksPerHour, pt) - usual));
            }
        }

        List<DesirabilitySample> desirabilitySamples = [];
        if (lm != null)
        {
            foreach (int tileId in PickEvenlySpaced(landTileIds, DesirabilitySampleCount))
            {
                PlanetTile pt = new(tileId, surface);
                string biomeDef = surface.Tiles[tileId].PrimaryBiome?.defName ?? "<null>";
                desirabilitySamples.Add(new DesirabilitySample(
                    TileId: tileId,
                    BiomeDef: biomeDef,
                    Desirability: lm.GetDesirability(pt),
                    Explain: lm.ExplainDesirability(pt)));
            }
        }

        return new WorldSnapshot(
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
            SampledDesirability: desirabilitySamples,
            LargestDayNightChange: swingChange);
    }

    private static SettlementSnapshot CaptureSettlement(Settlement s, PlanetLayer surface, LocationMattersBridge? lm)
    {
        Tile tile = surface.Tiles[s.Tile.tileId];
        float[] monthly = new float[12];
        for (int m = 0; m < 12; m++)
            monthly[m] = GenTemperature.AverageTemperatureAtTileForTwelfth(s.Tile, (Twelfth)m);

        float? desirability = lm?.GetDesirability(s.Tile);
        int? level = lm?.GetSettlementLevel(s);
        string? explain = lm?.ExplainDesirability(s.Tile);

        return new SettlementSnapshot(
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
            Desirability: desirability,
            Level: level,
            DesirabilityExplain: explain);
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

    internal static string? FindFirstDiff(WorldSnapshot a, WorldSnapshot b)
    {
        if (a.Seed != b.Seed) return $"Seed {a.Seed} != {b.Seed}";
        if (a.TilesCount != b.TilesCount) return $"TilesCount {a.TilesCount} != {b.TilesCount}";
        if (a.LandTileCount != b.LandTileCount) return $"LandTileCount {a.LandTileCount} != {b.LandTileCount}";
        if (a.TemperateForestTileCount != b.TemperateForestTileCount)
            return $"TemperateForestTileCount {a.TemperateForestTileCount} != {b.TemperateForestTileCount}";
        if (a.BiomeDigestSha256 != b.BiomeDigestSha256)
            return $"BiomeDigestSha256 {a.BiomeDigestSha256} != {b.BiomeDigestSha256}";
        if (a.RainfallDigestSha256 != b.RainfallDigestSha256)
            return $"RainfallDigestSha256 {a.RainfallDigestSha256} != {b.RainfallDigestSha256}";
        if (a.TemperatureDigestSha256 != b.TemperatureDigestSha256)
            return $"TemperatureDigestSha256 {a.TemperatureDigestSha256} != {b.TemperatureDigestSha256}";
        if (a.SampledSeasonalDigestSha256 != b.SampledSeasonalDigestSha256)
            return $"SampledSeasonalDigestSha256 {a.SampledSeasonalDigestSha256} != {b.SampledSeasonalDigestSha256}";
        if (a.NpcSettlements.Count != b.NpcSettlements.Count)
            return $"NpcSettlements.Count {a.NpcSettlements.Count} != {b.NpcSettlements.Count}";

        for (int i = 0; i < a.NpcSettlements.Count; i++)
        {
            SettlementSnapshot sa = a.NpcSettlements[i];
            SettlementSnapshot sb = b.NpcSettlements[i];
            if (sa.Id != sb.Id || sa.FactionDef != sb.FactionDef || sa.FactionName != sb.FactionName ||
                sa.TileId != sb.TileId || sa.BiomeDef != sb.BiomeDef ||
                sa.RainfallBits != sb.RainfallBits || sa.TemperatureBits != sb.TemperatureBits ||
                sa.Desirability != sb.Desirability || sa.Level != sb.Level ||
                sa.DesirabilityExplain != sb.DesirabilityExplain ||
                !sa.MonthlyAverages.SequenceEqual(sb.MonthlyAverages))
            {
                return $"NpcSettlements[{i}] mismatch: ({sa.Id}, {sa.FactionDef}, {sa.FactionName}, tile {sa.TileId}, " +
                       $"biome {sa.BiomeDef}, D={sa.Desirability}, L={sa.Level}) vs " +
                       $"({sb.Id}, {sb.FactionDef}, {sb.FactionName}, tile {sb.TileId}, " +
                       $"biome {sb.BiomeDef}, D={sb.Desirability}, L={sb.Level})";
            }
        }

        if (a.SampledDesirability.Count != b.SampledDesirability.Count)
            return $"SampledDesirability.Count {a.SampledDesirability.Count} != {b.SampledDesirability.Count}";

        for (int i = 0; i < a.SampledDesirability.Count; i++)
        {
            DesirabilitySample da = a.SampledDesirability[i];
            DesirabilitySample db = b.SampledDesirability[i];
            if (da != db)
                return $"SampledDesirability[{i}] mismatch at tile {da.TileId}: D={da.Desirability} vs {db.Desirability}";
        }

        return null;
    }

    internal sealed class LocationMattersBridge
    {
        private readonly MethodInfo desirabilityGet;
        private readonly MethodInfo desirabilityExplain;
        private readonly MethodInfo desirabilityClearCache;
        private readonly PropertyInfo worldCompInstance;
        private readonly MethodInfo getLevel;
        private readonly FieldInfo settingsField;
        private readonly FieldInfo biomeWeightsField;
        private readonly MethodInfo applyBiomeWeights;

        private LocationMattersBridge(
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

        internal static LocationMattersBridge Create(PickleContext ctx)
        {
            Type desirability = ResolveType(ctx, "LocationMatters.Desirability");
            Type worldComp = ResolveType(ctx, "LocationMatters.LocationMattersWorldComponent");
            Type modType = ResolveType(ctx, "LocationMatters.LocationMattersMod");
            Type settingsType = ResolveType(ctx, "LocationMatters.LocationMattersSettings");
            Type biomeWeightsType = ResolveType(ctx, "LocationMatters.BiomeWeights");

            return new LocationMattersBridge(
                RequireMethod(ctx, desirability, "Get", [typeof(PlanetTile)]),
                RequireMethod(ctx, desirability, "Explain", [typeof(PlanetTile)]),
                RequireMethod(ctx, desirability, "ClearCache", Type.EmptyTypes),
                RequireProperty(ctx, worldComp, "Instance"),
                RequireMethod(ctx, worldComp, "GetLevel", [typeof(Settlement)]),
                RequireField(ctx, modType, "Settings"),
                RequireField(ctx, settingsType, "biomeWeights"),
                RequireMethod(ctx, biomeWeightsType, "Apply", Type.EmptyTypes));
        }

        internal float GetDesirability(PlanetTile tile) => (float)desirabilityGet.Invoke(null, [tile])!;

        internal string ExplainDesirability(PlanetTile tile) => (string)desirabilityExplain.Invoke(null, [tile])!;

        internal void ClearCache() => desirabilityClearCache.Invoke(null, null);

        internal int GetSettlementLevel(Settlement settlement)
        {
            object instance = worldCompInstance.GetValue(null)
                ?? throw new InvalidOperationException("LocationMattersWorldComponent.Instance was null.");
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
            object settings = settingsField.GetValue(null)
                ?? throw new InvalidOperationException("LocationMattersMod.Settings was null.");
            return (Dictionary<string, float>?)biomeWeightsField.GetValue(settings)
                ?? throw new InvalidOperationException("LocationMattersSettings.biomeWeights was null.");
        }

        private static Type ResolveType(PickleContext ctx, string fullName)
        {
            Type? type = GenTypes.GetTypeInAnyAssembly(fullName);
            ctx.Require(type != null, $"Could not resolve Location Matters type '{fullName}'.");
            return type!;
        }

        private static MethodInfo RequireMethod(PickleContext ctx, Type type, string name, Type[] parameters)
        {
            MethodInfo? method = type.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance, null, parameters, null);
            ctx.Require(method != null, $"Could not resolve method {type.FullName}.{name}.");
            return method!;
        }

        private static PropertyInfo RequireProperty(PickleContext ctx, Type type, string name)
        {
            PropertyInfo? prop = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
            ctx.Require(prop != null, $"Could not resolve property {type.FullName}.{name}.");
            return prop!;
        }

        private static FieldInfo RequireField(PickleContext ctx, Type type, string name)
        {
            FieldInfo? field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
            ctx.Require(field != null, $"Could not resolve field {type.FullName}.{name}.");
            return field!;
        }
    }

    internal sealed record ParityRunReport(
        string GameVersion,
        bool PlanetsmithLoaded,
        bool LocalWeatherLoaded,
        bool LocationMattersLoaded,
        List<string> ActivePackageIds,
        List<ModeResult> Modes);

    internal sealed record ModeResult(
        string Mode,
        bool TemperateForestZeroed,
        bool RepeatabilityVerified,
        List<WorldSnapshot> Worlds);

    internal sealed record WorldSnapshot(
        string Seed,
        float Coverage,
        int TilesCount,
        int LandTileCount,
        int TemperateForestTileCount,
        string BiomeDigestSha256,
        string RainfallDigestSha256,
        string TemperatureDigestSha256,
        string SampledSeasonalDigestSha256,
        List<SettlementSnapshot> NpcSettlements,
        List<DesirabilitySample> SampledDesirability,
        float LargestDayNightChange);

    internal sealed record SettlementSnapshot(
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

    internal sealed record DesirabilitySample(
        int TileId,
        string BiomeDef,
        float Desirability,
        string Explain);
}
