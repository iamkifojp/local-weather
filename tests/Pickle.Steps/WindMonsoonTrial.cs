using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class WindSurveySteps
{
    private const float TrialWeight = 0.60f;

    private sealed class SummerLimit(float weight)
    {
        public float Weight => weight;
        public int Clipped { get; private set; }
        public double Removed { get; private set; }
        public double Total { get; private set; }
        public double MaximumLoss { get; private set; }

        public void Observe(RegionalWindScores s)
        {
            double contribution = weight * s.MonsoonSummer;
            Total += contribution;
            double excess = SummerScore(s, weight) - 1f;
            if (excess <= 0) return;
            Clipped++;
            Removed += excess;
            MaximumLoss = Math.Max(MaximumLoss, excess);
        }
    }

    private static float SummerScore(RegionalWindScores s, float weight) =>
        RegionalWind.BeltWeight * s.Belt + RegionalWind.ExposureWeight * s.Exposure + weight * s.MonsoonSummer;

    private sealed record Site(int Id, float Longitude, float Latitude, RegionalWindScores Scores)
    {
        public float Peak => SummerScore(Scores, TrialWeight);
    }

    [Then("I freeze the 10d Monsoon sites and measure the revised weight", TimeoutSeconds = 1100)]
    public static async Task MeasureMonsoon(PickleContext ctx)
    {
        string dir = OutputDir("10d-2");
        int[] tuning = [38364, 12004, 1262];
        var frozen = new Dictionary<string, List<FixtureInfo>>();
        var manifest = new List<object>();
        int south = 0;
        for (int index = 0; index < SurveySeeds30.Length + 4; index++)
        {
            int fresh = index - SurveySeeds30.Length + 1;
            if (fresh > 2 && south >= 2) break;
            string seed = fresh <= 0 ? SurveySeeds30[index] : $"local-weather-10d-monsoon-{fresh:00}";
            await GenerateWorldOnly(ctx, seed, 0.3f);
            var buf = new WorldBuffers(Find.WorldGrid.Surface);
            var layer = buf.Layer;
            var candidates = new List<Site>();
            int land = 0;
            SummerLimit[] limits = [new(0.45f), new(TrialWeight)];
            float[] phases = [-1f, 0f, 1f];
            float[] strengths = [0.10f, 0.30f];
            for (int id = 0; id < layer.TilesCount; id++)
            {
                if (buf.IsWater[id]) continue;
                land++;
                PlanetTile tile = new(id, layer);
                if (!TileWindFactor.TryGetScores(tile, out var s))
                    throw new InvalidOperationException($"Missing scores on {seed}/{id}");
                foreach (var limit in limits) limit.Observe(s);
                foreach (float phase in phases)
                foreach (float k in strengths)
                {
                    float runtime = RegionalWind.Factor(s, phase, true, k);
                    // Gate B shipped the trialled weight, so the runtime must equal it.
                    float shipped = RegionalWind.Factor(s, phase, true, k, TrialWeight);
                    if (BitConverter.SingleToInt32Bits(runtime) != BitConverter.SingleToInt32Bits(shipped))
                        throw new InvalidOperationException($"Runtime differs from the trialled weight on {seed}/{id}");
                }
                if (s.MonsoonSummer < 0.45f || (fresh <= 0 && id != tuning[index]) ||
                    tile.Tile.PrimaryBiome?.canBuildBase != true || tile.Tile.hilliness == Hilliness.Impassable ||
                    !TileFinder.IsValidTileForNewSettlement(tile)) continue;
                var ll = layer.LongLatOf(tile);
                candidates.Add(new Site(id, ll.x, ll.y, s));
            }

            var roles = new Dictionary<string, Site>();
            if (fresh <= 0) roles.Add("tuning", candidates.Single());
            else
            {
                // Scan order is ascending tile ID. Stable ordering keeps the first tie.
                var ranked = candidates.OrderByDescending(c => c.Scores.MonsoonSummer);
                if (ranked.FirstOrDefault(c => c.Latitude > 0) is { } north) roles.Add("north", north);
                if (ranked.FirstOrDefault(c => c.Latitude < 0) is { } southern)
                {
                    roles.Add("south", southern);
                    south++;
                }
                if (candidates.Where(c => c.Scores.Exposure == 1f).OrderByDescending(c => c.Peak).FirstOrDefault() is { } coast)
                    roles.Add("exposed", coast);
            }

            var fixtures = new List<FixtureInfo>();
            foreach (var group in roles.GroupBy(r => r.Value))
            {
                var site = group.Key;
                int id = site.Id;
                var (scores, up, water, belt, temp) = buf.EvaluateTile(id, 2, new WindNeighborSample[128]);
                fixtures.Add(new FixtureInfo(string.Join("_", group.Select(r => r.Key)), id, site.Longitude,
                    site.Latitude, belt, layer.Tiles[id].PrimaryBiome.defName, buf.ElevationQ[id],
                    buf.ContinentalityQ[id], buf.MonsoonQ[id], up, water, temp, scores));
            }
            if (fixtures.Count > 0) frozen.Add(seed, fixtures);
            manifest.Add(new { seed, land, limits, roles });
        }

        File.WriteAllText(Path.Combine(dir, "sites.json"),
            JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        Log.Message($"[Wind 10d-2] Frozen {frozen.Values.Sum(f => f.Count)} sites, {south} southern selections.");
        await MeasureWorlds(ctx, true, frozen);
    }
}
