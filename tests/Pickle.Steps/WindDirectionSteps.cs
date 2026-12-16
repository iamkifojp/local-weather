using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using HarmonyLib;
using Planetsmith.Generation;
using Planetsmith.Overlay;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class LandingAndWeatherSteps
{
    private static readonly Dictionary<int, (int From, int Neighbor, bool Water, string Text)> windPreview = [];
    private static string? windLine;
    private static StormTrack? expectedTrack;

    private static void CaptureWindLine(string __0, string __1)
    {
        if (__0 == "Planetsmith_TileWind".Translate().ToString())
            windLine = __1;
    }

    [Then("I record Terrain winds with a {word} track", TimeoutSeconds = 90)]
    public static async Task RecordWinds(PickleContext ctx, string shape)
    {
        windPreview.Clear();
        var layer = Find.WorldGrid.Surface;
        var track = PlanetsmithClimateCache.StormTrack;
        if (shape == "straight")
        {
            // Simulate old belts in this disposable world before saving without the fields.
            ctx.Require(track != StormTrack.STRAIGHT, "Expected a newly generated track.");
            Array.Clear(track.North);
            Array.Clear(track.South);
        }
        // Predict the save round trip independently of the loaded world.
        static float HalfSample(float value) => Mathf.HalfToFloat(Mathf.FloatToHalf(value));
        expectedTrack = shape == "straight" ? StormTrack.STRAIGHT :
            new StormTrack(Array.ConvertAll(track.North, HalfSample), Array.ConvertAll(track.South, HalfSample));
        foreach (int sign in new[] { -1, 1 })
        {
            Vector3 pole = sign * layer.NorthPolePos;
            var wind = WindModel.PrevailingWind(pole, new Vector2(0, sign * 90), track);
            ctx.Assert(!TileWindReader.TrySourceHeading(layer, pole, wind, out _), $"Pole {sign} returned a heading.");
        }
        ctx.Assert(TileWindReader.Read(PlanetTile.Invalid) == null, "Invalid tile returned a heading.");

        // Fixed land pairs immediately below and above each transition on parity-beta.
        int[] boundaries = shape switch
        {
            "global" => [256266, 429098, 540818, 203348, 383346, 283107],
            "curved" => [24726, 62899, 40550, 2768, 53860, 43924],
            "straight" => [28063, 77723, 22485, 16543],
            _ => throw new ArgumentException(shape)
        };
        for (int i = 0; i < boundaries.Length; i++)
        {
            int id = boundaries[i];
            Vector2 ll = layer.LongLatOf(id);
            if (shape == "global")
                ctx.Require(ll.y < 0 && track.BeltLatitude(ll) < 0, $"Expected southern boundary at {id}.");
            float delta = Math.Abs(track.BeltLatitude(ll)) - (i < 2 ? 30f : 60f);
            if (i >= 4)
            {
                var center = layer.GetTileCenter(id);
                var toward = WindModel.PrevailingWind(center, ll, track);
                delta = layer.GetHeadingFromTo(center, center - toward * layer.Radius * 0.01f) % 45f - 22.5f;
            }
            ctx.Require(Math.Abs(delta) < 0.02f && (i % 2 == 0 ? delta < 0 : delta > 0),
                $"Tile {id} no longer brackets the transition: {delta}°.");
        }
        int[] sites = shape == "global"
            ? [.. boundaries, .. evidenceSites, siteControl.tileId]
            : [.. boundaries, 65731, siteControl.tileId];
        ctx.Require(sites.Any(id => layer.LongLatOf(id).y < 0) && sites.Any(id => layer.LongLatOf(id).y > 0),
            "Missing hemisphere.");
        await CompareWinds(ctx, sites, true);
    }

    [Then("Terrain winds match the first reload", TimeoutSeconds = 90)]
    public static Task VerifyRepeatedWinds(PickleContext ctx) => VerifyWinds(ctx);

    [Then("Terrain winds match the landing preview", TimeoutSeconds = 90)]
    public static Task VerifyWinds(PickleContext ctx)
    {
        ctx.Require(Find.CurrentMap != null && windPreview.Count > 0, "Expected colony and landing samples.");
        return CompareWinds(ctx, windPreview.Keys.ToArray(), false);
    }

    [Then("Terrain winds match the saved track", TimeoutSeconds = 90)]
    public static Task VerifySavedWinds(PickleContext ctx)
    {
        var track = PlanetsmithClimateCache.StormTrack;
        ctx.Require(Find.CurrentMap != null && windPreview.Count > 0 && expectedTrack != null &&
            track.North.SequenceEqual(expectedTrack.North) && track.South.SequenceEqual(expectedTrack.South) &&
            (expectedTrack != StormTrack.STRAIGHT || track == StormTrack.STRAIGHT),
            "Reload did not restore the expected half-precision track or straight fallback.");
        return CompareWinds(ctx, windPreview.Keys.ToArray(), false, reloaded: true);
    }

    private static async Task CompareWinds(PickleContext ctx, int[] sites, bool record, bool reloaded = false)
    {
        Harmony probe = new("localweather.tests.wind-line");
        var label = AccessTools.DeclaredMethod(typeof(Listing_Standard), "LabelDouble", [typeof(string), typeof(string), typeof(string)]);
        probe.Patch(label, postfix: new HarmonyMethod(typeof(LandingAndWeatherSteps), nameof(CaptureWindLine)));
        try
        {
            foreach (int id in sites)
            {
                PlanetTile tile = new(id);
                await OpenWorldTerrainTab(ctx, tile, Prefs.UIScale);
                windLine = null;
                await ctx.WaitUntil(() => windLine != null, 5f);
                var wind = TileWindReader.Read(tile);
                ctx.Require(wind?.Upwind != null, $"No wind for {id}.");
                var sample = wind!.Value;
                var adjacent = sample.Upwind!.Value;
                string suffix = ", from " + ((Direction8Way)sample.FromOctant).LabelShort();
                var reading = (sample.FromOctant, adjacent.Id, adjacent.Water, windLine!);
                Log.Message($"[Wind parity] {id} {tile.Layer.LongLatOf(tile)} {reading} delta={adjacent.ElevationDelta} shadow={sample.RainShadow}");
                ctx.Assert(windLine!.EndsWith(suffix, StringComparison.Ordinal), $"{id}: {windLine} expected {suffix}");
                if (id is 53860 or 283107)
                {
                    var center = tile.Layer.GetTileCenter(tile);
                    var ll = tile.Layer.LongLatOf(tile);
                    float Heading(StormTrack track) => tile.Layer.GetHeadingFromTo(center,
                        center - WindModel.PrevailingWind(center, ll, track) * tile.Layer.Radius * 0.01f);
                    float saved = Heading(expectedTrack!);
                    Log.Message($"[Wind boundary] {id} now={Heading(PlanetsmithClimateCache.StormTrack)} saved={saved}");
                    if (reloaded)
                        ctx.Assert(Mathf.RoundToInt(saved / 45f) % 8 == sample.FromOctant, $"Unexpected saved heading at {id}.");
                }
                if (evidenceSites.Contains(id))
                    CheckWindEvidence(ctx, tile, sample);
                if (record) windPreview.Add(id, reading);
                else if (windPreview[id] != reading)
                {
                    var before = windPreview[id];
                    // Limit the first-save exception to the two measured Terrain crossings.
                    bool crossing = (id, before.From, sample.FromOctant) is (53860, 6, 7) or (283107, 6, 5);
                    ctx.Assert(reloaded && crossing &&
                        before.Text != windLine && before.Neighbor == adjacent.Id && before.Water == adjacent.Water,
                        $"{id}: {before} changed to {reading}");
                    windPreview[id] = reading;
                    Log.Message($"[Wind precision] {id}: {before.Text} -> {windLine}");
                }
            }
        }
        finally
        {
            probe.Unpatch(label, HarmonyPatchType.All, probe.Id);
        }
    }

    [When("I prepare a copy without storm track fields", TimeoutSeconds = 30)]
    public static void PrepareLegacyWind(PickleContext ctx)
    {
        GameDataSaveLoader.SaveGame("lw-wind-source");
        var xml = XDocument.Load(GenFilePaths.FilePathForSavedGame("lw-wind-source"));
        foreach (string key in new[] { "stormTrackNorthDeflate", "stormTrackSouthDeflate" })
            xml.Descendants(key).Single().Remove();
        xml.Save(GenFilePaths.FilePathForSavedGame("lw-wind-legacy"));
    }

    [Given("the starting-site page is open on the wind globe", TimeoutSeconds = 240)]
    public static Task StartWindGlobe(PickleContext ctx)
    {
        Settings.ResetAll();
        return StartFixtureWorld(ctx, beforeLanding: true, coverage: 1f);
    }

    // Matched coasts, plain, windward slope, summit, lee and two distant shadows.
    private static readonly int[] evidenceSites = [382205, 247961, 337268, 93356, 224577, 494549, 142641, 501532];

    private static void CheckWindEvidence(PickleContext ctx, PlanetTile tile, PrevailingWind wind)
    {
        int id = tile.tileId;
        var layer = tile.Layer;
        var data = tile.Tile;
        var up = wind.Upwind!.Value;
        var ll = layer.LongLatOf(tile);
        var center = layer.GetTileCenter(tile);
        var toward = WindModel.PrevailingWind(center, ll, PlanetsmithClimateCache.StormTrack);
        var neighbors = Enumerable.Range(0, layer.GetTileNeighborCount(tile))
            .Select(i => layer.GetTileNeighbor(tile, i)).ToArray();
        var water = neighbors.Where(n => n.Tile.WaterCovered).ToArray();
        float relief = neighbors.Max(n => n.Tile.elevation) - data.elevation;
        string seas = string.Join(",", water.Select(n =>
            $"{n.tileId}/{n.Tile.PrimaryBiome.defName}/{Vector3.Dot(toward, (layer.GetTileCenter(n) - center).normalized):F3}"));

        // Test-only access to the overlay's actual tile colours. Restore the previous mode.
        var previous = PlanetsmithOverlay.Mode;
        Color32 belt, shadow;
        try
        {
            PlanetsmithOverlay.SetMode(OverlayMode.Wind);
            belt = PlanetsmithOverlay.ColorFor(layer, id, data);
            PlanetsmithOverlay.SetMode(OverlayMode.RainShadow);
            shadow = PlanetsmithOverlay.ColorFor(layer, id, data);
        }
        finally
        {
            PlanetsmithOverlay.SetMode(previous);
        }
        string description = WindMapMode.Describe(layer, id);
        Log.Message($"[Wind evidence] {id} {ll.x:F4},{ll.y:F4} {description} belt={belt} shadow={shadow} " +
            $"elev={data.elevation} rain={data.rainfall} relief={relief} water=[{seas}] align={up.Alignment} len={toward.magnitude}");
        ctx.Assert(description == windLine && belt.Equals(WindMapMode.ColorFor(layer, id, data)) &&
            wind.RainShadow.HasValue && Mathf.Abs(toward.magnitude - 1f) < 0.0001f, $"Invalid overlay at {id}.");
        ctx.Assert(id switch
        {
            382205 => up.Water && layer.Tiles[up.Id].PrimaryBiome == BiomeDefOf.Ocean,
            247961 => !up.Water && water.Any(n => n.Tile.PrimaryBiome == BiomeDefOf.Ocean &&
                Vector3.Dot(toward, (layer.GetTileCenter(n) - center).normalized) > 0.95f),
            337268 => Math.Abs(up.ElevationDelta) < 10 && relief < 25,
            93356 => up.ElevationDelta < -250,
            224577 => data.elevation > 2700 && relief < 0 && wind.RainShadow > 0.7f,
            494549 => up.ElevationDelta > 250,
            _ => relief < 25 && data.rainfall < 200 && wind.RainShadow > 0.02f
        } && (id is 382205 or 247961 || water.Length == 0), $"Wind fixture changed at {id}.");
    }
}
