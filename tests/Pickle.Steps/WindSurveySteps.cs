using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using HarmonyLib;
using Planetsmith;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using Verse.Noise;
using Verse.Profile;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static partial class WindSurveySteps
{
    private const int WorldgenSeed = 5122;
    private const int MapSize = 75;
    private const int StepTicks = 250;
    private const int IntervalsPerYear = 14400; // 60 days * 60000 / 250
    private const float TurbineCap = 1.5f;
    private const float LowOutputThreshold = 0.15f;

    private static readonly string[] SurveySeeds30 =
    [
        "local-weather-parity-beta",
        "local-weather-wind-10a-north",
        "local-weather-wind-10a-south",
    ];

    // Active test-only postfix state
    private static WindManager? patchTarget;
    private static Func<int, float, float>? patchTransform;

    private static readonly FieldInfo WindNoiseField = AccessTools.Field(typeof(WindManager), "windNoise")!;
    private static readonly FieldInfo ModuleBaseModulesField = AccessTools.Field(typeof(ModuleBase), "modules")!;
    private static readonly FieldInfo PerlinSeedField = AccessTools.Field(typeof(Perlin), "seed")!;
    private static readonly FieldInfo WeatherDurationField = AccessTools.Field(typeof(WeatherDecider), "curWeatherDuration")!;
    private static readonly FieldInfo RainCooldownField = AccessTools.Field(typeof(WeatherDecider), "ticksWhenRainAllowedAgain")!;
    private static readonly MethodInfo BaseWindSpeedAtMethod = AccessTools.DeclaredMethod(typeof(WindManager), "BaseWindSpeedAt", [typeof(int)])!;

    private readonly record struct WeatherState(WeatherDef Last, WeatherDef Cur, int Age);

    private static int ReadPerlinSeed(WindManager wm, int expectedSeed)
    {
        // Ensure windNoise is initialized
        _ = BaseWindSpeedAtMethod.Invoke(wm, [0]);
        var node = (ModuleBase?)WindNoiseField.GetValue(wm);
        while (node != null && node is not Perlin)
        {
            var children = (ModuleBase[]?)ModuleBaseModulesField.GetValue(node);
            node = children is { Length: > 0 } ? children[0] : null;
        }
        if (node is not Perlin perlin)
            throw new InvalidOperationException("Could not locate Verse.Noise.Perlin inside WindManager.windNoise.");
        int actual = (int)PerlinSeedField.GetValue(perlin)!;
        if (actual != expectedSeed)
            throw new InvalidOperationException($"Perlin seed mismatch: actual={actual}, expected={expectedSeed}.");
        return actual;
    }

    private static void PostfixBaseWind(WindManager __instance, int ticksAbs, ref float __result)
    {
        if (__instance == patchTarget && patchTransform != null)
            __result = patchTransform(ticksAbs, __result);
    }

    private static string OutputDir(string task = "10a")
    {
        string dir = Path.GetFullPath(Path.Combine(GenFilePaths.SaveDataFolderPath, "..", task));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static StormTrack QuantizeTrack(StormTrack track)
    {
        if (track == StormTrack.STRAIGHT)
            return StormTrack.STRAIGHT;
        static float H(float v) => Mathf.HalfToFloat(Mathf.FloatToHalf(v));
        return new StormTrack(Array.ConvertAll(track.North, H), Array.ConvertAll(track.South, H));
    }

    private static float QuantizeCache(float v) => Mathf.HalfToFloat(Mathf.FloatToHalf(v));

    internal static float SummerPhaseForTick(PlanetTile tile, float longitude, int absTick, out bool hasSeason)
    {
        // Keyed purely to the supplied absTick's local day midpoint so future queries never affect past queries.
        long offset = GenDate.LocalTicksOffsetFromLongitude(longitude);
        long localTicks = absTick + offset;
        long localDayIndex = (long)Math.Floor(localTicks / (double)GenDate.TicksPerDay);
        int middayAbsTick = (int)(localDayIndex * GenDate.TicksPerDay + GenDate.TicksPerDay / 2 - offset);
        hasSeason = WeatherTendency.TryGetSummerPhase(
            GenTemperature.OffsetFromSeasonCycle(middayAbsTick, tile),
            GenTemperature.SeasonalShiftAmplitudeAt(tile),
            out float phase);
        return hasSeason ? WindSurveyModel.QuantizeHalf(phase) : 0f;
    }

    internal sealed class WorldBuffers
    {
        internal readonly PlanetLayer Layer;
        internal readonly StormTrack HalfTrack;
        internal readonly float ElevationCooling;
        internal readonly float MonsoonTuning;
        internal readonly float[] WinterSea;
        internal readonly float[] SummerSea;
        internal readonly float[] WinterRaw;
        internal readonly float[] SummerRaw;
        internal readonly float[] AridityQ;
        internal readonly float[] MonsoonQ;
        internal readonly float[] ContinentalityQ;
        internal readonly float[] ElevationQ;
        internal readonly bool[] IsWater;
        internal readonly int[] Stamp;
        internal readonly int[] Queue = new int[128];
        internal readonly int[] Depth = new int[128];
        internal int CurrentStamp;
        internal int OceanCount;
        internal int OceanWithSeasonalTemp;
        internal int OceanFallbackAnnual;
        internal int MissingWinter;
        internal int MissingSummer;
        internal int MissingAridity;
        internal int MissingMonsoon;

        internal WorldBuffers(PlanetLayer layer)
        {
            Layer = layer;
            int n = layer.TilesCount;
            HalfTrack = QuantizeTrack(PlanetsmithClimateCache.StormTrack);
            var tuning = Find.World.GetComponent<PlanetsmithWorldComponent>()?.Settings?.tuning;
            ElevationCooling = tuning != null && float.IsFinite(tuning.elevationCooling) ? tuning.elevationCooling : 1f;
            MonsoonTuning = tuning != null && float.IsFinite(tuning.monsoonStrength) ? tuning.monsoonStrength : 1f;

            WinterSea = new float[n];
            SummerSea = new float[n];
            WinterRaw = new float[n];
            SummerRaw = new float[n];
            AridityQ = new float[n];
            MonsoonQ = new float[n];
            ContinentalityQ = new float[n];
            ElevationQ = new float[n];
            IsWater = new bool[n];
            Stamp = new int[n];

            float[]? wArr = PlanetsmithClimateCache.WinterMinimumTemperature;
            float[]? sArr = PlanetsmithClimateCache.SummerMaximumTemperature;
            float[]? aArr = PlanetsmithClimateCache.AridityIndex;
            float[]? mArr = PlanetsmithClimateCache.MonsoonStrength;
            float[]? cArr = PlanetsmithClimateCache.Continentality;

            for (int i = 0; i < n; i++)
            {
                var tile = layer.Tiles[i];
                bool water = tile.WaterCovered;
                IsWater[i] = water;
                float elev = WindSurveyModel.QuantizeElevation(tile.elevation, water);
                ElevationQ[i] = elev;

                float wRaw = wArr != null && i < wArr.Length ? QuantizeCache(wArr[i]) : float.NaN;
                float sRaw = sArr != null && i < sArr.Length ? QuantizeCache(sArr[i]) : float.NaN;
                bool seasonalValid = float.IsFinite(wRaw) && float.IsFinite(sRaw) && wRaw <= sRaw &&
                                     sRaw < GenerationContext.UNSET_SEASONAL_TEMPERATURE;

                if (water)
                {
                    OceanCount++;
                    if (seasonalValid)
                    {
                        OceanWithSeasonalTemp++;
                        WinterRaw[i] = wRaw;
                        SummerRaw[i] = sRaw;
                    }
                    else
                    {
                        OceanFallbackAnnual++;
                        float ann = WindSurveyModel.QuantizeAnnualTemperature(tile.temperature);
                        WinterRaw[i] = ann;
                        SummerRaw[i] = ann;
                    }
                }
                else
                {
                    if (!seasonalValid)
                    {
                        MissingWinter++;
                        MissingSummer++;
                        WinterRaw[i] = float.NaN;
                        SummerRaw[i] = float.NaN;
                    }
                    else
                    {
                        WinterRaw[i] = wRaw;
                        SummerRaw[i] = sRaw;
                    }
                }

                WinterSea[i] = WindSurveyModel.SeaLevelTemperature(WinterRaw[i], elev, ElevationCooling);
                SummerSea[i] = WindSurveyModel.SeaLevelTemperature(SummerRaw[i], elev, ElevationCooling);

                float ar = aArr != null && i < aArr.Length ? QuantizeCache(aArr[i]) : float.NaN;
                if (!water && (!float.IsFinite(ar) || ar < 0f || ar > 3f)) MissingAridity++;
                AridityQ[i] = ar;

                float mo = mArr != null && i < mArr.Length ? QuantizeCache(mArr[i]) : float.NaN;
                if (!water && (!float.IsFinite(mo) || mo < 0f)) MissingMonsoon++;
                MonsoonQ[i] = mo;

                ContinentalityQ[i] = cArr != null && i < cArr.Length ? QuantizeCache(cArr[i]) : float.NaN;
            }
        }

        internal (WindTileScores Scores, int UpwindId, bool UpwindWater, float BeltLat, float RawTempContrastSummer) EvaluateTile(
            int tileId, int radius, WindNeighborSample[] scratchNeighbors, bool alsoComputeRawTemp = false)
        {
            PlanetTile pt = new(tileId, Layer);
            Vector2 ll = Layer.LongLatOf(tileId);
            Vector3 center = Layer.GetTileCenter(tileId);
            float beltLat = HalfTrack.BeltLatitude(ll);
            float beltScore = WindSurveyModel.BeltScore(beltLat);
            float charGain = WindSurveyModel.CharacterGain(beltLat);

            // Immediate upwind neighbour along half-precision track
            Vector3 toward = WindModel.PrevailingWind(center, ll, HalfTrack);
            int upwindId = -1;
            bool upwindWater = false;
            if (toward.sqrMagnitude > 0f && float.IsFinite(toward.sqrMagnitude))
            {
                Vector3 normal = center.normalized;
                int nc = Layer.GetTileNeighborCount(pt);
                float bestAlign = 0f;
                for (int i = 0; i < nc; i++)
                {
                    PlanetTile other = Layer.GetTileNeighbor(pt, i);
                    Vector3 point = Layer.GetTileCenter(other);
                    Vector3 tangent = (point - normal * Vector3.Dot(point, normal)).normalized;
                    float align = Vector3.Dot(-toward, tangent);
                    if (align > 0f && float.IsFinite(align) &&
                        (upwindId < 0 || align > bestAlign || (align == bestAlign && other.tileId < upwindId)))
                    {
                        bestAlign = align;
                        upwindId = other.tileId;
                        upwindWater = IsWater[other.tileId];
                    }
                }
            }
            float expScore = WindSurveyModel.ExposureScore(upwindId >= 0, upwindWater);
            var (mWin, mSum) = WindSurveyModel.MonsoonPair(MonsoonQ[tileId], MonsoonTuning);

            // Zero-allocation BFS up to `radius`
            CurrentStamp++;
            int head = 0, tail = 0;
            Stamp[tileId] = CurrentStamp;
            Queue[tail] = tileId;
            Depth[tail] = 0;
            tail++;
            int nCount = 0;

            while (head < tail)
            {
                int cur = Queue[head];
                int d = Depth[head];
                head++;
                if (d >= radius)
                    continue;
                PlanetTile curPt = new(cur, Layer);
                int deg = Layer.GetTileNeighborCount(curPt);
                for (int i = 0; i < deg; i++)
                {
                    int nb = Layer.GetTileNeighbor(curPt, i).tileId;
                    if (Stamp[nb] == CurrentStamp)
                        continue;
                    Stamp[nb] = CurrentStamp;
                    int nd = d + 1;
                    if (tail < Queue.Length)
                    {
                        Queue[tail] = nb;
                        Depth[tail] = nd;
                        tail++;
                    }
                    if (nCount < scratchNeighbors.Length)
                    {
                        scratchNeighbors[nCount++] = new WindNeighborSample(
                            WinterSea[nb], SummerSea[nb], AridityQ[nb], nd, IsWater[nb]);
                    }
                }
            }

            ReadOnlySpan<WindNeighborSample> span = scratchNeighbors.AsSpan(0, nCount);
            var (twAll, twLand) = WindSurveyModel.ComputeTempContrast(WinterSea[tileId], span, summer: false);
            var (tsAll, tsLand) = WindSurveyModel.ComputeTempContrast(SummerSea[tileId], span, summer: true);
            var (mAll, mLand) = WindSurveyModel.ComputeMoistureContrast(AridityQ[tileId], span);

            float rawTempSummer = 0f;
            if (alsoComputeRawTemp && float.IsFinite(SummerRaw[tileId]) && nCount > 0)
            {
                double sumSq = 0;
                int cnt = 0;
                for (int k = 1; k < tail; k++)
                {
                    int nb = Queue[k];
                    int nd = Depth[k];
                    if (nd > 0 && float.IsFinite(SummerRaw[nb]))
                    {
                        double g = (SummerRaw[nb] - SummerRaw[tileId]) / nd;
                        sumSq += g * g;
                        cnt++;
                    }
                }
                if (cnt > 0)
                    rawTempSummer = WindSurveyModel.TempContrastScoreFromGradient(MathF.Sqrt((float)(sumSq / cnt)));
            }

            var scores = new WindTileScores(beltScore, expScore, mWin, mSum, twAll, tsAll, twLand, tsLand, mAll, mLand, charGain);
            return (scores, upwindId, upwindWater, beltLat, rawTempSummer);
        }
    }

    private sealed record FixtureInfo(
        string Archetype,
        int TileId,
        float Longitude,
        float Latitude,
        float BeltLat,
        string Biome,
        float Elevation,
        float Continentality,
        float MonsoonQ,
        int UpwindId,
        bool UpwindWater,
        float RawTempSummer,
        WindTileScores Scores);

    private static List<FixtureInfo> SelectFixtures(WorldBuffers buf)
    {
        var layer = buf.Layer;
        int n = layer.TilesCount;
        var scratch = new WindNeighborSample[128];
        var used = new HashSet<int>();
        var list = new List<FixtureInfo>();

        bool IsSettleable(int id)
        {
            if (used.Contains(id) || buf.IsWater[id])
                return false;
            var t = layer.Tiles[id];
            return t.PrimaryBiome != null && t.PrimaryBiome.canBuildBase &&
                   t.hilliness != Hilliness.Impassable &&
                   TileFinder.IsValidTileForNewSettlement(new PlanetTile(id, layer));
        }

        // Pre-scan settleable tiles once
        var candidates = new List<(int Id, Vector2 Ll, float BeltLat, WindTileScores Scores, int UpId, bool UpWater, float RawTemp, float MaxElevDiff, bool HasAnyWater, bool HasDownwindOcean)>();
        for (int i = 0; i < n; i++)
        {
            if (!IsSettleable(i))
                continue;
            var (sc, upId, upWater, beltLat, rawTemp) = buf.EvaluateTile(i, 2, scratch, alsoComputeRawTemp: buf.ElevationQ[i] >= 1500f);
            PlanetTile pt = new(i, layer);
            int deg = layer.GetTileNeighborCount(pt);
            float maxDiff = 0f;
            bool anyWater = false;
            bool downwindOcean = false;
            Vector3 center = layer.GetTileCenter(i);
            Vector3 toward = WindModel.PrevailingWind(center, layer.LongLatOf(i), buf.HalfTrack);
            for (int k = 0; k < deg; k++)
            {
                PlanetTile nb = layer.GetTileNeighbor(pt, k);
                maxDiff = MathF.Max(maxDiff, MathF.Abs(buf.ElevationQ[nb.tileId] - buf.ElevationQ[i]));
                if (buf.IsWater[nb.tileId])
                {
                    anyWater = true;
                    if (nb.Tile.PrimaryBiome == BiomeDefOf.Ocean && toward.sqrMagnitude > 0f)
                    {
                        Vector3 dir = (layer.GetTileCenter(nb) - center).normalized;
                        if (Vector3.Dot(toward, dir) > 0.5f)
                            downwindOcean = true;
                    }
                }
            }
            candidates.Add((i, layer.LongLatOf(i), beltLat, sc, upId, upWater, rawTemp, maxDiff, anyWater, downwindOcean));
        }

        void Pick(string name, Func<(int Id, Vector2 Ll, float BeltLat, WindTileScores Scores, int UpId, bool UpWater, float RawTemp, float MaxElevDiff, bool HasAnyWater, bool HasDownwindOcean), bool> pred,
                  Func<(int Id, Vector2 Ll, float BeltLat, WindTileScores Scores, int UpId, bool UpWater, float RawTemp, float MaxElevDiff, bool HasAnyWater, bool HasDownwindOcean), float> rank)
        {
            var match = candidates.Where(c => !used.Contains(c.Id) && pred(c))
                                  .OrderByDescending(rank)
                                  .ThenBy(c => c.Id)
                                  .FirstOrDefault();
            if (match.Id == 0 && !candidates.Any(c => !used.Contains(c.Id) && pred(c)))
                throw new InvalidOperationException($"Could not find fixture '{name}'");
            used.Add(match.Id);
            var t = layer.Tiles[match.Id];
            list.Add(new FixtureInfo(
                name, match.Id, match.Ll.x, match.Ll.y, match.BeltLat, t.PrimaryBiome.defName,
                buf.ElevationQ[match.Id], buf.ContinentalityQ[match.Id], buf.MonsoonQ[match.Id],
                match.UpId, match.UpWater, match.RawTemp, match.Scores));
        }

        Pick("doldrums", c => MathF.Abs(c.BeltLat) <= 5f, c => -MathF.Abs(c.BeltLat));
        Pick("trade_winds", c => MathF.Abs(c.BeltLat) is >= 12f and <= 18f, c => -MathF.Abs(MathF.Abs(c.BeltLat) - 15f));
        Pick("horse_latitudes", c => MathF.Abs(c.BeltLat) is >= 28f and <= 32f, c => -MathF.Abs(MathF.Abs(c.BeltLat) - 30f));
        Pick("westerlies_stormtrack", c => MathF.Abs(c.BeltLat) is >= 44f and <= 52f, c => -MathF.Abs(MathF.Abs(c.BeltLat) - 47f));
        Pick("polar_easterlies", c => MathF.Abs(c.BeltLat) >= 65f, c => -MathF.Abs(MathF.Abs(c.BeltLat) - 72f));
        Pick("sea_facing_coast", c => c.UpWater && c.UpId >= 0 && layer.Tiles[c.UpId].PrimaryBiome == BiomeDefOf.Ocean, c => c.Scores.Belt);
        Pick("leeward_coast", c => !c.UpWater && c.HasDownwindOcean, c => c.Scores.Belt);
        Pick("strong_monsoon", c => c.Scores.MonsoonSummer >= 0.45f, c => c.Scores.MonsoonSummer);
        Pick("strong_contrast", c => MathF.Max(c.Scores.TempContrastSummer, c.Scores.TempContrastWinter) >= 0.4f,
            c => MathF.Max(c.Scores.TempContrastSummer, c.Scores.TempContrastWinter));
        Pick("inland_plain", c => buf.ContinentalityQ[c.Id] >= 0.6f && !c.HasAnyWater && buf.ElevationQ[c.Id] < 400f && c.MaxElevDiff < 80f,
            c => buf.ContinentalityQ[c.Id] - c.MaxElevDiff * 0.001f);
        Pick("mountain", c => buf.ElevationQ[c.Id] >= 1500f && c.MaxElevDiff >= 300f, c => buf.ElevationQ[c.Id] + c.MaxElevDiff);
        if (!list.Any(f => f.Latitude < 0f) && candidates.Any(c => !used.Contains(c.Id) && c.Ll.y < -10f))
            Pick("southern_control", c => c.Ll.y < -10f, c => MathF.Abs(c.Scores.Belt) + c.Scores.MonsoonSummer);

        return list;
    }

    private static async Task GenerateWorldOnly(PickleContext ctx, string seed, float coverage)
    {
        foreach (Dialog_MessageBox dialog in Find.WindowStack.Windows.OfType<Dialog_MessageBox>().ToList())
            dialog.Close(doCloseSound: false);
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);
        World? previous = Find.World;
        var prevSettings = PlanetsmithWorldParameters.Pending;

        LongEventHandler.QueueLongEvent(() =>
        {
            MemoryUtility.ClearAllMapsAndWorld();
            Rand.PushState(WorldgenSeed);
            try
            {
                Current.ProgramState = ProgramState.Entry;
                Current.Game = new Game
                {
                    InitData = new GameInitData(),
                    Scenario = ScenarioDefOf.Crashlanded.scenario,
                };
                Find.Scenario.PreConfigure();
                Find.GameInitData.ResetWorldRelatedMapInitData();
                Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
                PlanetsmithWorldParameters.Pending = new PlanetsmithWorldSettings();
                Current.Game.World = WorldGenerator.GenerateWorld(coverage, seed, OverallRainfall.Normal,
                    OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
            }
            finally
            {
                Rand.PopState();
                PlanetsmithWorldParameters.Pending = prevSettings;
            }
        }, "GeneratingWorld", false, null);

        await ctx.WaitUntil(() => Find.World != null && !ReferenceEquals(Find.World, previous) &&
            !LongEventHandler.AnyEventNowOrWaiting && PlanetsmithClimateCache.IsValid, 180f);
    }

    // ---- Scenario 1: Save precision, out-of-order ticks, and live turbine check ----

    private readonly record struct QuantizedNeighborInput(int Id, bool Water, float ElevQ, float WinterSea, float SummerSea, float AridityQ);

    private readonly record struct QuantizedTileInput(
        float ElevQ,
        float WinterRaw,
        float SummerRaw,
        float WinterSea,
        float SummerSea,
        float AridityQ,
        float MonsoonQ,
        float ContinentalityQ,
        float BeltLat,
        float ElevCooling,
        float MonsoonTuning,
        QuantizedNeighborInput[] Neighbors);

    private sealed record FixtureSnapshot(
        QuantizedTileInput Inputs,
        WindTileScores Scores,
        int UpId,
        bool UpWater,
        float[] DefaultFactors,
        float[] ProposedFactors);

    private static List<FixtureInfo> previewFixtures = [];
    private static float[] previewTrackNorth = [];
    private static float[] previewTrackSouth = [];
    private static Dictionary<int, FixtureSnapshot> previewSnap = [];
    private static readonly int[] PreviewTestTicks =
        [45 * 60000 + 30000, 5 * 60000 + 30000, 59 * 60000 + 59999, 0, 45 * 60000 + 30000];

    private static Dictionary<int, FixtureSnapshot> SnapshotFixtures(
        PickleContext ctx, WorldBuffers b, List<FixtureInfo> fixtures)
    {
        var dict = new Dictionary<int, FixtureSnapshot>();
        var scratch = new WindNeighborSample[128];
        foreach (var f in fixtures)
        {
            var (sc, upId, upWater, beltLat, _) = b.EvaluateTile(f.TileId, 2, scratch);
            float[] defFacs = new float[PreviewTestTicks.Length];
            float[] propFacs = new float[PreviewTestTicks.Length];
            PlanetTile pt = new(f.TileId, b.Layer);
            for (int t = 0; t < PreviewTestTicks.Length; t++)
            {
                float phase = SummerPhaseForTick(pt, f.Longitude, PreviewTestTicks[t], out bool hasSeason);
                defFacs[t] = WindSurveyModel.CombineFactor(WindWeights.Default, sc, phase, hasSeason, 0.30f);
                propFacs[t] = WindSurveyModel.CombineFactor(WindWeights.Proposed3Score, sc, phase, hasSeason, 0.30f);
            }
            ctx.Assert(defFacs[0] == defFacs[4] && propFacs[0] == propFacs[4],
                $"Out-of-order tick mismatch on tile {f.TileId}");

            int deg = b.Layer.GetTileNeighborCount(pt);
            var nbs = new List<QuantizedNeighborInput>(deg);
            for (int i = 0; i < deg; i++)
            {
                int nbId = b.Layer.GetTileNeighbor(pt, i).tileId;
                nbs.Add(new QuantizedNeighborInput(nbId, b.IsWater[nbId], b.ElevationQ[nbId],
                    b.WinterSea[nbId], b.SummerSea[nbId], b.AridityQ[nbId]));
            }
            nbs.Sort((x, y) => x.Id.CompareTo(y.Id));
            var inputs = new QuantizedTileInput(
                b.ElevationQ[f.TileId], b.WinterRaw[f.TileId], b.SummerRaw[f.TileId],
                b.WinterSea[f.TileId], b.SummerSea[f.TileId], b.AridityQ[f.TileId],
                b.MonsoonQ[f.TileId], b.ContinentalityQ[f.TileId], beltLat,
                b.ElevationCooling, b.MonsoonTuning, nbs.ToArray());

            dict[f.TileId] = new FixtureSnapshot(inputs, sc, upId, upWater, defFacs, propFacs);
        }
        return dict;
    }

    private static void AssertSnapshotsEqual(PickleContext ctx, string stage, WorldBuffers b, Dictionary<int, FixtureSnapshot> actual)
    {
        ctx.Assert(previewTrackNorth.SequenceEqual(b.HalfTrack.North) && previewTrackSouth.SequenceEqual(b.HalfTrack.South),
            $"Preview vs {stage} quantized StormTrack mismatch");
        foreach (var f in previewFixtures)
        {
            var a = previewSnap[f.TileId];
            var c = actual[f.TileId];
            bool inputsMatch =
                a.Inputs.ElevQ == c.Inputs.ElevQ &&
                a.Inputs.WinterRaw == c.Inputs.WinterRaw &&
                a.Inputs.SummerRaw == c.Inputs.SummerRaw &&
                a.Inputs.WinterSea == c.Inputs.WinterSea &&
                a.Inputs.SummerSea == c.Inputs.SummerSea &&
                a.Inputs.AridityQ == c.Inputs.AridityQ &&
                a.Inputs.MonsoonQ == c.Inputs.MonsoonQ &&
                a.Inputs.ContinentalityQ == c.Inputs.ContinentalityQ &&
                a.Inputs.BeltLat == c.Inputs.BeltLat &&
                a.Inputs.ElevCooling == c.Inputs.ElevCooling &&
                a.Inputs.MonsoonTuning == c.Inputs.MonsoonTuning &&
                a.Inputs.Neighbors.SequenceEqual(c.Inputs.Neighbors);
            ctx.Assert(inputsMatch, $"Preview vs {stage} quantized input mismatch on {f.Archetype} ({f.TileId})");
            ctx.Assert(a.Scores == c.Scores && a.UpId == c.UpId && a.UpWater == c.UpWater &&
                a.DefaultFactors.SequenceEqual(c.DefaultFactors) && a.ProposedFactors.SequenceEqual(c.ProposedFactors),
                $"Preview vs {stage} score/factor mismatch on {f.Archetype} ({f.TileId})");
        }
    }

    [Then("I record 10a wind scores before landing", TimeoutSeconds = 120)]
    public static void RecordPreviewScores(PickleContext ctx)
    {
        var bufPreview = new WorldBuffers(Find.WorldGrid.Surface);
        var rawTrack = PlanetsmithClimateCache.StormTrack;
        for (int i = 0; i < rawTrack.North.Length; i++)
        {
            ctx.Assert(WindSurveyModel.QuantizeHalf(rawTrack.North[i]) == Mathf.HalfToFloat(Mathf.FloatToHalf(rawTrack.North[i])),
                $"Half mismatch North[{i}]");
            ctx.Assert(WindSurveyModel.QuantizeHalf(rawTrack.South[i]) == Mathf.HalfToFloat(Mathf.FloatToHalf(rawTrack.South[i])),
                $"Half mismatch South[{i}]");
        }

        previewFixtures = SelectFixtures(bufPreview);
        ctx.Require(previewFixtures.Count >= 11, $"Expected 11 fixtures, got {previewFixtures.Count}");
        ctx.Require(previewFixtures.Any(f => f.Latitude > 0f) && previewFixtures.Any(f => f.Latitude < 0f),
            "Expected fixtures in both hemispheres");

        previewTrackNorth = bufPreview.HalfTrack.North.ToArray();
        previewTrackSouth = bufPreview.HalfTrack.South.ToArray();
        previewSnap = SnapshotFixtures(ctx, bufPreview, previewFixtures);
    }

    [Then("10a wind scores match after landing", TimeoutSeconds = 120)]
    public static void VerifyLandedScores(PickleContext ctx)
    {
        var buf = new WorldBuffers(Find.WorldGrid.Surface);
        AssertSnapshotsEqual(ctx, "landed", buf, SnapshotFixtures(ctx, buf, previewFixtures));
    }

    [Then("10a wind scores match after reload and pass the live turbine check", TimeoutSeconds = 120)]
    public static void VerifyReloadedScoresAndLiveTurbine(PickleContext ctx)
    {
        var buf = new WorldBuffers(Find.WorldGrid.Surface);
        AssertSnapshotsEqual(ctx, "reloaded", buf, SnapshotFixtures(ctx, buf, previewFixtures));

        Map map = Find.CurrentMap;
        var wind = map.windManager;
        var weather = map.weatherManager;
        var def = DefDatabase<ThingDef>.GetNamed("WindTurbine");
        var thing = (ThingWithComps)GenSpawn.Spawn(ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def)),
            map.Center, map, Rot4.North);
        foreach (var cell in WindTurbineUtility.CalculateWindCells(map.Center, Rot4.North, def.size))
        {
            map.roofGrid.SetRoof(cell, null);
            foreach (var blocker in cell.GetThingList(map).Where(t => t.def.blockWind).ToArray())
                blocker.Destroy();
        }
        var turbine = thing.GetComp<CompPowerPlantWind>();

        var harmony = new Harmony("iamkifojp.localweather.tests.wind10a");
        int startTick = Find.TickManager.TicksGame;
        var prevCur = weather.curWeather;
        var prevLast = weather.lastWeather;
        try
        {
            TileWindFactor.Strength = 0f; // pin off: a fresh profile may have opted in
            ctx.Require(TileWindFactor.ActiveStrength == 0f, "Regional wind must be off before a test postfix on base wind.");
            harmony.Patch(BaseWindSpeedAtMethod, postfix: new HarmonyMethod(typeof(WindSurveySteps), nameof(PostfixBaseWind)));
            patchTarget = wind;
            weather.curWeather = weather.lastWeather = WeatherDefOf.Clear;

            foreach (float targetFactor in new[] { 0.70f, 1.00f, 1.30f })
            {
                patchTransform = (_, _) => WindTrial.Adjust(1.0f, targetFactor, 0.30f);
                wind.WindManagerTick();
                ctx.Assert(Math.Abs(wind.WindSpeed - targetFactor) <= 1e-5f,
                    $"Endpoint {targetFactor} produced {wind.WindSpeed}");
            }

            foreach (var (speed, weatherName) in new[] { (0.10f, "Clear"), (0.85f, "Clear"), (1.80f, "Clear"), (0.90f, "Rain") })
            {
                weather.curWeather = weather.lastWeather = DefDatabase<WeatherDef>.GetNamed(weatherName);
                patchTransform = (_, _) => speed;
                wind.WindManagerTick();
                for (int i = 0; i < 250; i++)
                    turbine.CompTick();
                turbine.UpdateDesiredPowerOutput();
                float expected = -turbine.Props.PowerConsumption * Math.Min(wind.WindSpeed, TurbineCap);
                ctx.Assert(Math.Abs(turbine.PowerOutput - expected) <= 0.01f,
                    $"Live turbine mismatch at {speed}/{weatherName}: got {turbine.PowerOutput} expected {expected}");
            }
        }
        finally
        {
            patchTarget = null;
            patchTransform = null;
            harmony.Unpatch(BaseWindSpeedAtMethod, HarmonyPatchType.Postfix, harmony.Id);
            Find.TickManager.DebugSetTicksGame(startTick);
            weather.curWeather = prevCur;
            weather.lastWeather = prevLast;
            wind.WindManagerTick();
        }
        Log.Message("[Wind 10a] Scenario 1 passed: save precision, out-of-order ticks, 0.70/1.30 endpoints, live turbine <= 0.01W.");
    }

    // ---- Scenario 2: Four-world land tile survey ----

    [Then("I run the 10a four-world land tile wind survey", TimeoutSeconds = 600)]
    public static async Task RunFourWorldSurvey(PickleContext ctx)
    {
        var worlds = new (string Seed, float Coverage)[]
        {
            ("local-weather-parity-beta", 0.3f),
            ("local-weather-parity-beta", 1.0f),
            ("local-weather-wind-10a-north", 0.3f),
            ("local-weather-wind-10a-south", 0.3f),
        };

        string outDir = OutputDir();
        var scratch = new WindNeighborSample[128];

        foreach (var (seed, cov) in worlds)
        {
            await GenerateWorldOnly(ctx, seed, cov);
            var buf = new WorldBuffers(Find.WorldGrid.Surface);
            int n = buf.Layer.TilesCount;
            int landCount = 0;
            for (int i = 0; i < n; i++)
                if (!buf.IsWater[i]) landCount++;

            var radiiSummaries = new Dictionary<string, object>();
            foreach (int radius in new[] { 1, 2, 3 })
            {
                var sBelt = new List<float>(landCount);
                var sExp = new List<float>(landCount);
                var sMon = new List<float>(landCount);
                var sTsAll = new List<float>(landCount);
                var sTwAll = new List<float>(landCount);
                var sTsLand = new List<float>(landCount);
                var sTwLand = new List<float>(landCount);
                var sMAll = new List<float>(landCount);
                var sMLand = new List<float>(landCount);
                var sCont = new List<float>(landCount);
                var mtnRaw = new List<float>();
                var mtnSea = new List<float>();

                int gt3Sum = 0, gt7Sum = 0, gt3Eq = 0, gt7Eq = 0, gt3Win = 0, gt7Win = 0;
                int gt3NoMoistSum = 0, gt7NoMoistSum = 0;
                int p3Gt3Sum = 0, p3Gt7Sum = 0, p3Gt3Eq = 0, p3Gt7Eq = 0, p3Gt3Win = 0, p3Gt7Win = 0;

                for (int i = 0; i < n; i++)
                {
                    if (buf.IsWater[i])
                        continue;
                    bool isMtn = radius == 2 && buf.ElevationQ[i] >= 1500f;
                    var (sc, _, _, _, rawTemp) = buf.EvaluateTile(i, radius, scratch, alsoComputeRawTemp: isMtn);
                    sBelt.Add(sc.Belt);
                    sExp.Add(sc.Exposure);
                    sMon.Add(sc.MonsoonSummer);
                    sTsAll.Add(sc.TempContrastSummer);
                    sTwAll.Add(sc.TempContrastWinter);
                    sTsLand.Add(sc.TempContrastLandSummer);
                    sTwLand.Add(sc.TempContrastLandWinter);
                    sMAll.Add(sc.MoistureContrast);
                    sMLand.Add(sc.MoistureContrastLand);
                    sCont.Add(float.IsFinite(buf.ContinentalityQ[i]) ? buf.ContinentalityQ[i] : 0f);
                    if (isMtn)
                    {
                        mtnRaw.Add(rawTemp);
                        mtnSea.Add(sc.TempContrastSummer);
                    }

                    float fSum = WindSurveyModel.CombineFactor(WindWeights.Default, sc, 1f, true, 0.10f);
                    float fEq = WindSurveyModel.CombineFactor(WindWeights.Default, sc, 0f, true, 0.10f);
                    float fWin = WindSurveyModel.CombineFactor(WindWeights.Default, sc, -1f, true, 0.10f);
                    if (MathF.Abs(fSum - 1f) > 0.03f) gt3Sum++;
                    if (MathF.Abs(fSum - 1f) > 0.07f) gt7Sum++;
                    if (MathF.Abs(fEq - 1f) > 0.03f) gt3Eq++;
                    if (MathF.Abs(fEq - 1f) > 0.07f) gt7Eq++;
                    if (MathF.Abs(fWin - 1f) > 0.03f) gt3Win++;
                    if (MathF.Abs(fWin - 1f) > 0.07f) gt7Win++;

                    float fNm = WindSurveyModel.CombineFactor(WindWeights.CombinedNoMoist, sc, 1f, true, 0.10f);
                    if (MathF.Abs(fNm - 1f) > 0.03f) gt3NoMoistSum++;
                    if (MathF.Abs(fNm - 1f) > 0.07f) gt7NoMoistSum++;

                    float fpSum = WindSurveyModel.CombineFactor(WindWeights.Proposed3Score, sc, 1f, true, 0.10f);
                    float fpEq = WindSurveyModel.CombineFactor(WindWeights.Proposed3Score, sc, 0f, true, 0.10f);
                    float fpWin = WindSurveyModel.CombineFactor(WindWeights.Proposed3Score, sc, -1f, true, 0.10f);
                    if (MathF.Abs(fpSum - 1f) > 0.03f) p3Gt3Sum++;
                    if (MathF.Abs(fpSum - 1f) > 0.07f) p3Gt7Sum++;
                    if (MathF.Abs(fpEq - 1f) > 0.03f) p3Gt3Eq++;
                    if (MathF.Abs(fpEq - 1f) > 0.07f) p3Gt7Eq++;
                    if (MathF.Abs(fpWin - 1f) > 0.03f) p3Gt3Win++;
                    if (MathF.Abs(fpWin - 1f) > 0.07f) p3Gt7Win++;
                }

                var named = new (string Name, List<float> Values)[]
                {
                    ("belt", sBelt), ("exposure", sExp), ("monsoon", sMon),
                    ("temp_sum_all", sTsAll), ("temp_win_all", sTwAll),
                    ("temp_sum_land", sTsLand), ("temp_win_land", sTwLand),
                    ("moist_all", sMAll), ("moist_land", sMLand),
                    ("continentality", sCont),
                };

                var dists = named.ToDictionary(x => x.Name, x => Summarize(x.Values));
                var corrs = new Dictionary<string, double>();
                for (int a = 0; a < named.Length; a++)
                    for (int b = a + 1; b < named.Length; b++)
                        corrs[$"{named[a].Name}__{named[b].Name}"] = Pearson(named[a].Values, named[b].Values);

                radiiSummaries[$"R{radius}"] = new
                {
                    distributions = dists,
                    correlations = corrs,
                    balancedDeparture = new
                    {
                        summerGt3Pct = 100.0 * gt3Sum / landCount,
                        summerGt7Pct = 100.0 * gt7Sum / landCount,
                        equinoxGt3Pct = 100.0 * gt3Eq / landCount,
                        equinoxGt7Pct = 100.0 * gt7Eq / landCount,
                        winterGt3Pct = 100.0 * gt3Win / landCount,
                        winterGt7Pct = 100.0 * gt7Win / landCount,
                        noMoistSummerGt3Pct = 100.0 * gt3NoMoistSum / landCount,
                        noMoistSummerGt7Pct = 100.0 * gt7NoMoistSum / landCount,
                        proposed3ScoreSummerGt3Pct = 100.0 * p3Gt3Sum / landCount,
                        proposed3ScoreSummerGt7Pct = 100.0 * p3Gt7Sum / landCount,
                        proposed3ScoreEquinoxGt3Pct = 100.0 * p3Gt3Eq / landCount,
                        proposed3ScoreEquinoxGt7Pct = 100.0 * p3Gt7Eq / landCount,
                        proposed3ScoreWinterGt3Pct = 100.0 * p3Gt3Win / landCount,
                        proposed3ScoreWinterGt7Pct = 100.0 * p3Gt7Win / landCount,
                    },
                    mountainCheck = radius == 2 ? new
                    {
                        count = mtnRaw.Count,
                        rawMean = mtnRaw.Count > 0 ? mtnRaw.Average() : 0.0,
                        seaLevelMean = mtnSea.Count > 0 ? mtnSea.Average() : 0.0,
                    } : null,
                };
            }

            var report = new
            {
                seed,
                coverage = cov,
                pickleSeed = WorldgenSeed,
                totalTiles = n,
                landTiles = landCount,
                oceanTiles = buf.OceanCount,
                oceanWithSeasonalTemp = buf.OceanWithSeasonalTemp,
                oceanFallbackAnnual = buf.OceanFallbackAnnual,
                missing = new
                {
                    winter = buf.MissingWinter,
                    summer = buf.MissingSummer,
                    aridity = buf.MissingAridity,
                    monsoon = buf.MissingMonsoon,
                },
                radii = radiiSummaries,
            };

            string covTag = cov >= 0.99f ? "100" : "30";
            File.WriteAllText(Path.Combine(outDir, $"survey-{seed}-{covTag}.json"),
                JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));

            if (cov < 0.99f)
            {
                var fixtures = SelectFixtures(buf);
                File.WriteAllText(Path.Combine(outDir, $"fixtures-{seed}.json"),
                    JsonSerializer.Serialize(fixtures, new JsonSerializerOptions { WriteIndented = true }));
                Log.Message($"[Wind 10a] Survey {seed} ({covTag}%): land={landCount} ocean={buf.OceanCount} oceanSeasonal={buf.OceanWithSeasonalTemp} fixtures={fixtures.Count}");
            }
            else
            {
                Log.Message($"[Wind 10a] Survey {seed} ({covTag}%): land={landCount} ocean={buf.OceanCount} oceanSeasonal={buf.OceanWithSeasonalTemp}");
            }
        }
    }

    // ---- Scenario 3: Paired 250-tick full-year wind energy runs ----

    [Then("I run the 10a paired full-year wind energy trials", TimeoutSeconds = 900)]
    public static Task RunPairedTrials(PickleContext ctx) => MeasureWorlds(ctx, false);

    [Then("I measure the 10d regional wind energy comparisons", TimeoutSeconds = 1100)]
    public static Task MeasureRegionalEnergy(PickleContext ctx) => MeasureWorlds(ctx, true);

    private static async Task MeasureWorlds(PickleContext ctx, bool regional,
        Dictionary<string, List<FixtureInfo>>? frozen = null)
    {
        bool trial = frozen != null;
        string task = trial ? "10d-2" : regional ? "10d" : "10a";
        string outDir = OutputDir(task);
        var harmony = new Harmony("iamkifojp.localweather.tests.wind10a.paired");
        TileWindFactor.Strength = 0f; // pin off: a fresh profile may have opted in
        ctx.Require(TileWindFactor.ActiveStrength == 0f, "Regional wind must be off before a test postfix on base wind.");
        harmony.Patch(BaseWindSpeedAtMethod, postfix: new HarmonyMethod(typeof(WindSurveySteps), nameof(PostfixBaseWind)));

        try
        {
            foreach (string seed in frozen?.Keys.ToArray() ?? SurveySeeds30)
            {
                List<FixtureInfo> fixtures = [];
                Game? prevGame = Current.Game;
                var prevSettings = PlanetsmithWorldParameters.Pending;
                await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);

                LongEventHandler.QueueLongEvent(() =>
                {
                    MemoryUtility.ClearAllMapsAndWorld();
                    Rand.PushState(WorldgenSeed);
                    try
                    {
                        Current.ProgramState = ProgramState.Entry;
                        Current.Game = new Game
                        {
                            InitData = new GameInitData(),
                            Scenario = ScenarioDefOf.Crashlanded.scenario,
                        };
                        Find.Scenario.PreConfigure();
                        Find.GameInitData.ResetWorldRelatedMapInitData();
                        Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
                        PlanetsmithWorldParameters.Pending = new PlanetsmithWorldSettings();
                        Current.Game.World = WorldGenerator.GenerateWorld(0.3f, seed, OverallRainfall.Normal,
                            OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
                        fixtures = frozen?[seed] ?? SelectFixtures(new WorldBuffers(Find.WorldGrid.Surface));
                        Find.GameInitData.startingTile = new PlanetTile(fixtures[0].TileId, Find.WorldGrid.Surface);
                        Find.GameInitData.mapSize = MapSize;
                        Find.Scenario.PostIdeoChosen();
                        PageUtility.InitGameStart();
                    }
                    finally
                    {
                        Rand.PopState();
                        PlanetsmithWorldParameters.Pending = prevSettings;
                    }
                }, "GeneratingMap", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);

                await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, prevGame) &&
                    Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
                    Find.CurrentMap != null, 180f);
                await ctx.WaitTicks(2);

                File.WriteAllText(Path.Combine(outDir, $"fixtures-{seed}.json"),
                    JsonSerializer.Serialize(fixtures, new JsonSerializerOptions { WriteIndented = true }));

                var csv = new StringBuilder();
                csv.AppendLine("seed,archetype,tileId,lon,lat,beltLat,weatherMode,startAbsTick,phaseOffset,noiseVariant,perlinSeed,arm,strength,annualWh,q0Wh,q1Wh,q2Wh,q3Wh,annualDeltaPct,q0DeltaPct,q1DeltaPct,q2DeltaPct,q3DeltaPct,quadrumSpreadPts,lowOutPct,longestLullHrs,capPct,meanWind,stdWind");

                bool isBeta = seed == "local-weather-parity-beta";
                for (int fi = 0; fi < fixtures.Count; fi++)
                {
                    var fx = fixtures[fi];
                    PlanetTile tile = new(fx.TileId, Find.WorldGrid.Surface);
                    Map map = Current.Game.FindMap(tile);
                    bool spawnedHere = false;
                    if (map == null)
                    {
                        if (Find.WorldObjects.MapParentAt(tile) == null)
                            SettleUtility.AddNewHome(tile, Faction.OfPlayer);
                        map = GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(MapSize, 1, MapSize), null);
                        spawnedHere = true;
                    }

                    // Spot-check live CompPowerPlantWind on the first fixture of each seed
                    float ratedPower = -DefDatabase<ThingDef>.GetNamed("WindTurbine").GetCompProperties<CompProperties_Power>().PowerConsumption;
                    if (fi == 0)
                    {
                        var def = DefDatabase<ThingDef>.GetNamed("WindTurbine");
                        var thing = (ThingWithComps)GenSpawn.Spawn(ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def)),
                            map.Center, map, Rot4.North);
                        foreach (var cell in WindTurbineUtility.CalculateWindCells(map.Center, Rot4.North, def.size))
                        {
                            map.roofGrid.SetRoof(cell, null);
                            foreach (var blocker in cell.GetThingList(map).Where(t => t.def.blockWind).ToArray())
                                blocker.Destroy();
                        }
                        var turb = thing.GetComp<CompPowerPlantWind>();
                        map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
                        map.windManager.WindManagerTick();
                        for (int t = 0; t < 250; t++) turb.CompTick();
                        turb.UpdateDesiredPowerOutput();
                        float expectedW = ratedPower * Math.Min(map.windManager.WindSpeed, TurbineCap);
                        ctx.Assert(Math.Abs(turb.PowerOutput - expectedW) <= 0.01f,
                            $"Live turbine check failed on {seed}/{fx.Archetype}: {turb.PowerOutput} vs {expectedW}");
                        thing.Destroy();
                    }

                    int baseStartTick = 10 * GenDate.TicksPerDay;
                    int savedGameTick = Find.TickManager.TicksGame;
                    var savedCurW = map.weatherManager.curWeather;
                    var savedLastW = map.weatherManager.lastWeather;
                    int savedAge = map.weatherManager.curWeatherAge;
                    var savedNoise = (ModuleBase?)WindNoiseField.GetValue(map.windManager);
                    int defaultExpectedSeed = Gen.HashCombineInt(map.GetHashCode(), 122049541) ^ Find.World.info.Seed;
                    int defaultPerlinSeed = ReadPerlinSeed(map.windManager, defaultExpectedSeed);

                    try
                    {
                        // Mode 1: Fixed Clear weather
                        RunAllArmsForMap(ctx, csv, seed, fx, map, ratedPower, baseStartTick, phaseOffset: 0,
                            noiseVariant: 0, perlinSeed: defaultPerlinSeed, weatherTrace: null, weatherMode: "fixed_clear", regional: regional, trial: trial);

                        // Mode 2: Authentic live-weather replay on parity-beta (WeatherDeciderTick + WeatherManager interpolation)
                        if (isBeta || regional)
                        {
                            var (trace, transitions, lerpedSteps) = RecordLiveWeatherTrace(map, baseStartTick);
                            Log.Message($"[Wind {task}] Live weather {fx.Archetype} ({fx.TileId}): transitions={transitions} interpolatedSteps={lerpedSteps}");
                            if (trial || fx.Archetype is "strong_monsoon" or "sea_facing_coast")
                                ctx.Assert(transitions > 0 && lerpedSteps > 0, $"Expected live weather transitions on {fx.Archetype}");
                            RunAllArmsForMap(ctx, csv, seed, fx, map, ratedPower, baseStartTick, phaseOffset: 0,
                                noiseVariant: 0, perlinSeed: defaultPerlinSeed, weatherTrace: trace, weatherMode: "live_weather", regional: regional, trial: trial);
                            if (regional) continue;

                            // Phase +125 and 2 alternate noise seeds on 3 representative fixtures
                            if (fx.Archetype is "trade_winds" or "westerlies_stormtrack" or "strong_monsoon")
                            {
                                RunAllArmsForMap(ctx, csv, seed, fx, map, ratedPower, baseStartTick, phaseOffset: 125,
                                    noiseVariant: 0, perlinSeed: defaultPerlinSeed, weatherTrace: null, weatherMode: "fixed_clear");
                                foreach (int altSeed in new[] { 101, 202 })
                                {
                                    int actualAltSeed = altSeed ^ Find.World.info.Seed;
                                    ModuleBase altNoise = new Perlin(4e-5, 2.0, 0.5, 4, actualAltSeed, QualityMode.Medium);
                                    altNoise = new ScaleBias(1.5, 0.5, altNoise);
                                    altNoise = new Clamp(0.04, 2.0, altNoise);
                                    WindNoiseField.SetValue(map.windManager, altNoise);
                                    int verifiedAltSeed = ReadPerlinSeed(map.windManager, actualAltSeed);
                                    RunAllArmsForMap(ctx, csv, seed, fx, map, ratedPower, baseStartTick, phaseOffset: 0,
                                        noiseVariant: altSeed, perlinSeed: verifiedAltSeed, weatherTrace: null, weatherMode: "fixed_clear");
                                }
                                WindNoiseField.SetValue(map.windManager, savedNoise);
                            }
                        }
                    }
                    finally
                    {
                        patchTarget = null;
                        patchTransform = null;
                        WindNoiseField.SetValue(map.windManager, savedNoise);
                        Find.TickManager.DebugSetTicksGame(savedGameTick);
                        map.weatherManager.curWeather = savedCurW;
                        map.weatherManager.lastWeather = savedLastW;
                        map.weatherManager.curWeatherAge = savedAge;
                        map.windManager.WindManagerTick();
                        if (spawnedHere)
                        {
                            var parent = map.Parent;
                            Current.Game.DeinitAndRemoveMap(map, false);
                            if (parent != null && Find.WorldObjects.Contains(parent))
                                Find.WorldObjects.Remove(parent);
                        }
                    }
                }

                File.WriteAllText(Path.Combine(outDir, $"paired-{seed}.csv"), csv.ToString());
                Log.Message($"[Wind {task}] Paired runs complete for {seed} ({fixtures.Count} fixtures).");
            }
        }
        finally
        {
            patchTarget = null;
            patchTransform = null;
            harmony.Unpatch(BaseWindSpeedAtMethod, HarmonyPatchType.Postfix, harmony.Id);
        }
    }

    private static (WeatherState[] Trace, int Transitions, int InterpolatedSteps) RecordLiveWeatherTrace(Map map, int startTick)
    {
        var trace = new WeatherState[IntervalsPerYear];
        var wm = map.weatherManager;
        var wd = map.weatherDecider;
        int savedTick = Find.TickManager.TicksGame;
        var savedCur = wm.curWeather;
        var savedLast = wm.lastWeather;
        int savedAge = wm.curWeatherAge;
        int savedDur = (int)WeatherDurationField.GetValue(wd)!;
        int savedCooldown = (int)RainCooldownField.GetValue(wd)!;
        int transitions = 0;
        int lerpedSteps = 0;

        Rand.PushState(WorldgenSeed);
        try
        {
            Find.World.tileTemperatures.ClearCaches();
            RainCooldownField.SetValue(wd, 0);
            wm.curWeather = wm.lastWeather = WeatherDefOf.Clear;
            wm.curWeatherAge = 0;
            WeatherDurationField.SetValue(wd, 10000);

            for (int i = 0; i < IntervalsPerYear; i++)
            {
                Find.TickManager.DebugSetTicksGame(startTick + i * StepTicks);
                Find.World.tileTemperatures.WorldComponentTick();
                trace[i] = new WeatherState(wm.lastWeather, wm.curWeather, wm.curWeatherAge);
                if (wm.lastWeather != wm.curWeather && wm.curWeatherAge < WeatherManager.TransitionTicks)
                    lerpedSteps++;

                WeatherDef before = wm.curWeather;
                wm.curWeatherAge += StepTicks;
                wd.WeatherDeciderTick();
                if (wm.curWeather != before)
                    transitions++;
            }
        }
        finally
        {
            Rand.PopState();
            Find.TickManager.DebugSetTicksGame(savedTick);
            wm.curWeather = savedCur;
            wm.lastWeather = savedLast;
            wm.curWeatherAge = savedAge;
            WeatherDurationField.SetValue(wd, savedDur);
            RainCooldownField.SetValue(wd, savedCooldown);
            Find.World.tileTemperatures.ClearCaches();
        }
        return (trace, transitions, lerpedSteps);
    }

    private readonly record struct RunMetrics(
        double AnnualWh,
        double[] QuadrumWh,
        double LowOutPct,
        double LongestLullHrs,
        double CapPct,
        double MeanWind,
        double StdWind);

    private static void RunAllArmsForMap(
        PickleContext ctx,
        StringBuilder csv,
        string seed,
        FixtureInfo fx,
        Map map,
        float ratedPower,
        int baseStartTick,
        int phaseOffset,
        int noiseVariant,
        int perlinSeed,
        WeatherState[]? weatherTrace,
        string weatherMode,
        bool regional = false,
        bool trial = false)
    {
        PlanetTile tile = map.Tile;
        int absDelta = GenTicks.TicksAbs - Find.TickManager.TicksGame;
        int firstAbs = baseStartTick + phaseOffset + absDelta;

        // Precompute local quadrum and summer phase per interval once (purely from tick)
        int[] quadrums = new int[IntervalsPerYear];
        float[] phases = new float[IntervalsPerYear];
        bool[] hasSeasons = new bool[IntervalsPerYear];
        for (int i = 0; i < IntervalsPerYear; i++)
        {
            int absTick = firstAbs + i * StepTicks;
            quadrums[i] = (int)GenDate.Quadrum(absTick, fx.Longitude);
            phases[i] = regional
                ? TileWindFactor.SummerPhaseAt(tile, absTick, out hasSeasons[i])
                : SummerPhaseForTick(tile, fx.Longitude, absTick, out hasSeasons[i]);
        }

        RunMetrics RunOne(Func<int, float, float>? transform, float[]? captureSpeeds = null)
        {
            patchTarget = transform != null ? map.windManager : null;
            patchTransform = transform;
            var wm = map.weatherManager;
            var wind = map.windManager;
            wm.curWeather = wm.lastWeather = WeatherDefOf.Clear;
            wm.curWeatherAge = 10000;

            double totalWh = 0;
            var qWh = new double[4];
            int lowCount = 0, curLull = 0, maxLull = 0, capCount = 0;
            double sumW = 0, sumW2 = 0;
            double hoursPerStep = StepTicks / (double)GenDate.TicksPerHour;

            for (int i = 0; i < IntervalsPerYear; i++)
            {
                if (weatherTrace != null)
                {
                    var st = weatherTrace[i];
                    wm.lastWeather = st.Last;
                    wm.curWeather = st.Cur;
                    wm.curWeatherAge = st.Age;
                }
                Find.TickManager.DebugSetTicksGame(baseStartTick + phaseOffset + i * StepTicks);
                wind.WindManagerTick();
                float s = wind.WindSpeed;
                if (captureSpeeds != null)
                    captureSpeeds[i] = s;

                float usable = Math.Min(s, TurbineCap);
                double wh = ratedPower * usable * hoursPerStep;
                totalWh += wh;
                qWh[quadrums[i]] += wh;

                if (usable < LowOutputThreshold)
                {
                    lowCount++;
                    curLull++;
                    if (curLull > maxLull) maxLull = curLull;
                }
                else
                {
                    curLull = 0;
                }
                if (s >= TurbineCap) capCount++;
                sumW += s;
                sumW2 += s * s;
            }

            double mean = sumW / IntervalsPerYear;
            double varW = Math.Max(0.0, sumW2 / IntervalsPerYear - mean * mean);
            return new RunMetrics(
                totalWh, qWh,
                100.0 * lowCount / IntervalsPerYear,
                maxLull * hoursPerStep,
                100.0 * capCount / IntervalsPerYear,
                mean, Math.Sqrt(varW));
        }

        float[] vanillaSpeeds = new float[IntervalsPerYear];
        var vanilla = RunOne(null, vanillaSpeeds);
        ctx.Require(vanilla.AnnualWh > 0.0, $"Zero vanilla control energy on {seed}/{fx.Archetype}");

        // Verify off/zero-strength exact bit-for-bit identity
        float[] offSpeeds = new float[IntervalsPerYear];
        _ = RunOne((absTick, speed) =>
        {
            float p = SummerPhaseForTick(tile, fx.Longitude, absTick, out bool hs);
            float f = WindSurveyModel.CombineFactor(WindWeights.Proposed3Score, fx.Scores, p, hs, 0f);
            return WindSurveyModel.ShapeAndScale(speed, f, fx.Scores.CharacterGain, maxStrength: 0f);
        }, offSpeeds);
        ctx.Assert(vanillaSpeeds.SequenceEqual(offSpeeds), $"Zero-strength off check failed on {seed}/{fx.Archetype}");

        void AppendRow(string arm, float strength, RunMetrics m, bool enforceCeiling)
        {
            if (enforceCeiling)
            {
                double ratioErr = Math.Abs(m.AnnualWh / vanilla.AnnualWh - 1.0);
                ctx.Assert(ratioErr <= strength + 1e-12,
                    $"Unrounded ceiling breach on {seed}/{fx.Archetype} {arm} k={strength}: err={ratioErr:F6}");
            }
            double annDelta = vanilla.AnnualWh > 0 ? 100.0 * (m.AnnualWh / vanilla.AnnualWh - 1.0) : 0.0;
            double[] qd = new double[4];
            for (int q = 0; q < 4; q++)
                qd[q] = vanilla.QuadrumWh[q] > 0 ? 100.0 * (m.QuadrumWh[q] / vanilla.QuadrumWh[q] - 1.0) : 0.0;
            double spread = qd.Max() - qd.Min();
            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},{3:F4},{4:F4},{5:F2},{6},{7},{8},{9},{10},{11},{12:F2},{13:F6},{14:F6},{15:F6},{16:F6},{17:F6},{18:F4},{19:F4},{20:F4},{21:F4},{22:F4},{23:F4},{24:F3},{25:F2},{26:F3},{27:F5},{28:F5}",
                seed, fx.Archetype, fx.TileId, fx.Longitude, fx.Latitude, fx.BeltLat,
                weatherMode, firstAbs, phaseOffset, noiseVariant, perlinSeed, arm, strength,
                m.AnnualWh, m.QuadrumWh[0], m.QuadrumWh[1], m.QuadrumWh[2], m.QuadrumWh[3],
                annDelta, qd[0], qd[1], qd[2], qd[3], spread,
                m.LowOutPct, m.LongestLullHrs, m.CapPct, m.MeanWind, m.StdWind));
        }

        AppendRow("vanilla", 0f, vanilla, enforceCeiling: false);

        int IndexFor(int absTick) => Math.Clamp((absTick - firstAbs) / StepTicks, 0, IntervalsPerYear - 1);

        foreach (float k in new[] { 0.10f, 0.30f })
        {
            if (regional)
            {
                string site = $"{seed}/{fx.Archetype}/{weatherMode}/{k}";
                ctx.Require(TileWindFactor.TryGetScores(tile, out var scores), $"Missing scores at {site}");
                if (trial)
                    ctx.Require(scores.Belt == fx.Scores.Belt && scores.Exposure == fx.Scores.Exposure &&
                        scores.MonsoonSummer == fx.Scores.MonsoonSummer, $"Frozen scores changed at {site}");

                float[] Measure(string name, RegionalWindScores input, float weight = RegionalWind.MonsoonWeight)
                {
                    var samples = new float[IntervalsPerYear];
                    var metrics = RunOne((tick, speed) =>
                    {
                        int i = IndexFor(tick);
                        float factor = RegionalWind.Factor(input, phases[i], hasSeasons[i], k, weight);
                        return RegionalWind.Adjust(speed, factor, k);
                    }, samples);
                    AppendRow(name, k, metrics, true);
                    return samples;
                }

                void Ordered(string arm, float[] low, float[] high)
                {
                    for (int i = 0; i < low.Length; i++)
                        if (!(low[i] <= high[i]))
                            throw new InvalidOperationException($"{site} {arm} sample {i}: {low[i]} > {high[i]}");
                }

                float weight = trial ? TrialWeight : RegionalWind.MonsoonWeight;
                var neutral = Measure("neutral", default, weight);
                ctx.Assert(neutral.SequenceEqual(vanillaSpeeds), $"Neutral mismatch at {site}");
                Ordered("belt low", Measure("belt_low", new(-0.8f, 0, 0, 0)), neutral);
                Ordered("belt high", neutral, Measure("belt_high", new(1, 0, 0, 0)));
                Ordered("exposure", neutral, Measure("exposed", new(0, 1, 0, 0)));
                var belt = Measure("belt", new(scores.Belt, 0, 0, 0));
                var pair = Measure("pair", scores with { MonsoonWinter = 0, MonsoonSummer = 0 }, weight);
                Ordered("actual exposure", belt, pair);
                var full = Measure("full", scores);
                Ordered("monsoon", pair, full);
                if (trial)
                {
                    var candidate = Measure("candidate", scores, TrialWeight);
                    Ordered("candidate over pair", pair, candidate);
                    Ordered("candidate over baseline", full, candidate);
                }

                // Remove the test transform and exercise the real map cache and Harmony hook.
                float? savedOverride = TileWindFactor.Override;
                try
                {
                    TileWindFactor.Strength = k;
                    var live = new float[IntervalsPerYear];
                    var metrics = RunOne(null, live);
                    ctx.Assert(live.SequenceEqual(full), $"Live wind mismatch at {site}");
                    AppendRow("live", k, metrics, true);
                }
                finally
                {
                    TileWindFactor.Override = savedOverride;
                }
                continue;
            }

            var arms = new (string Name, bool EnforceCeiling, Func<int, float, float> Fn)[]
            {
                ("proposed_belt", true, (t, s) => { int idx = IndexFor(t); return WindTrial.Adjust(s, WindSurveyModel.CombineFactor(WindWeights.ProposedBeltOnly, fx.Scores, phases[idx], hasSeasons[idx], k), k); }),
                ("proposed_belt_exposure", true, (t, s) => { int idx = IndexFor(t); return WindTrial.Adjust(s, WindSurveyModel.CombineFactor(WindWeights.ProposedBeltExposure, fx.Scores, phases[idx], hasSeasons[idx], k), k); }),
                ("proposed_3score", true, (t, s) => { int idx = IndexFor(t); return WindTrial.Adjust(s, WindSurveyModel.CombineFactor(WindWeights.Proposed3Score, fx.Scores, phases[idx], hasSeasons[idx], k), k); }),
                ("belt", true, (t, s) => { int idx = IndexFor(t); return WindTrial.Adjust(s, WindSurveyModel.CombineFactor(WindWeights.BeltOnly, fx.Scores, phases[idx], hasSeasons[idx], k), k); }),
                ("belt_exposure", true, (t, s) => { int idx = IndexFor(t); return WindTrial.Adjust(s, WindSurveyModel.CombineFactor(WindWeights.BeltExposure, fx.Scores, phases[idx], hasSeasons[idx], k), k); }),
                ("belt_exposure_monsoon", true, (t, s) => { int idx = IndexFor(t); return WindTrial.Adjust(s, WindSurveyModel.CombineFactor(WindWeights.BeltExposureMonsoon, fx.Scores, phases[idx], hasSeasons[idx], k), k); }),
                ("belt_exposure_temp", true, (t, s) => { int idx = IndexFor(t); return WindTrial.Adjust(s, WindSurveyModel.CombineFactor(WindWeights.BeltExposureTemp, fx.Scores, phases[idx], hasSeasons[idx], k), k); }),
                ("belt_exposure_temp_land", true, (t, s) => { int idx = IndexFor(t); return WindTrial.Adjust(s, WindSurveyModel.CombineFactor(WindWeights.BeltExposureTemp, fx.Scores, phases[idx], hasSeasons[idx], k, useLandOnlyContrast: true), k); }),
                ("belt_exposure_moist", true, (t, s) => { int idx = IndexFor(t); return WindTrial.Adjust(s, WindSurveyModel.CombineFactor(WindWeights.BeltExposureMoist, fx.Scores, phases[idx], hasSeasons[idx], k), k); }),
                ("combined", true, (t, s) => { int idx = IndexFor(t); return WindTrial.Adjust(s, WindSurveyModel.CombineFactor(WindWeights.Default, fx.Scores, phases[idx], hasSeasons[idx], k), k); }),
                ("combined_no_moist", true, (t, s) => { int idx = IndexFor(t); return WindTrial.Adjust(s, WindSurveyModel.CombineFactor(WindWeights.CombinedNoMoist, fx.Scores, phases[idx], hasSeasons[idx], k), k); }),
                ("character_only", false, (_, s) => WindSurveyModel.ShapeAndScale(s, 1f, fx.Scores.CharacterGain, maxStrength: k)),
                ("combined_character", false, (t, s) => { int idx = IndexFor(t); float f = WindSurveyModel.CombineFactor(WindWeights.CombinedNoMoist, fx.Scores, phases[idx], hasSeasons[idx], k); return WindSurveyModel.ShapeAndScale(s, f, fx.Scores.CharacterGain, maxStrength: k); }),
                ("continentality", true, (_, s) => WindTrial.Adjust(s, WindTrial.Factor(fx.Continentality, k), k)),
            };

            foreach (var (name, enforceCeiling, fn) in arms)
            {
                var metrics = RunOne(fn);
                if (name == "proposed_3score" &&
                    (MathF.Abs(fx.Scores.Belt) > 0.05f || fx.Scores.Exposure > 0f || fx.Scores.MonsoonSummer > 0.1f))
                {
                    ctx.Assert(metrics.AnnualWh != vanilla.AnnualWh,
                        $"Positive response check failed on {seed}/{fx.Archetype} {name} k={k}: output matched vanilla.");
                }
                AppendRow(name, k, metrics, enforceCeiling);
            }
        }
    }

    private static object Summarize(List<float> values)
    {
        if (values.Count == 0)
            return new { count = 0 };
        var sorted = values.OrderBy(v => v).ToArray();
        float Pct(double p) => sorted[Math.Clamp((int)Math.Floor(p * (sorted.Length - 1)), 0, sorted.Length - 1)];
        double mean = values.Average(v => (double)v);
        int gt0 = values.Count(v => v > 0f);
        int ge03 = values.Count(v => v >= 0.3f);
        int leM03 = values.Count(v => v <= -0.3f);
        return new
        {
            count = sorted.Length,
            min = sorted[0],
            p10 = Pct(0.10),
            p25 = Pct(0.25),
            p50 = Pct(0.50),
            mean,
            p75 = Pct(0.75),
            p90 = Pct(0.90),
            max = sorted[^1],
            gt0Pct = 100.0 * gt0 / sorted.Length,
            ge03Pct = 100.0 * ge03 / sorted.Length,
            leM03Pct = 100.0 * leM03 / sorted.Length,
        };
    }

    private static double Pearson(List<float> x, List<float> y)
    {
        int n = Math.Min(x.Count, y.Count);
        if (n < 2) return 0.0;
        double mx = 0, my = 0;
        for (int i = 0; i < n; i++) { mx += x[i]; my += y[i]; }
        mx /= n; my /= n;
        double num = 0, dx = 0, dy = 0;
        for (int i = 0; i < n; i++)
        {
            double a = x[i] - mx, b = y[i] - my;
            num += a * b; dx += a * a; dy += b * b;
        }
        double denom = Math.Sqrt(dx * dy);
        return denom > 1e-12 ? num / denom : 0.0;
    }
}
