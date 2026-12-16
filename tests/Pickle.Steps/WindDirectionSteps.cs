using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using HarmonyLib;
using Planetsmith.Generation;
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
        int[] sites = shape == "curved"
            ? [24726, 62899, 40550, 2768, 53860, 43924, 65731, siteControl.tileId]
            : [28063, 77723, 22485, 16543, 65731, siteControl.tileId];
        for (int i = 0; i < sites.Length - 2; i++)
        {
            int id = sites[i];
            Vector2 ll = layer.LongLatOf(id);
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
                if (record) windPreview.Add(id, reading);
                else if (windPreview[id] != reading)
                {
                    var before = windPreview[id];
                    // Only this measured first-save crossing is allowed. All subsequent reads must agree.
                    ctx.Assert(reloaded && id == 53860 && before.From == 6 && sample.FromOctant == 7 &&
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
}
