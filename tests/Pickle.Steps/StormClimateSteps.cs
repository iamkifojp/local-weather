using System;
using System.Collections.Generic;
using System.Linq;
using LocalWeatherReleaseChecks;
using Planetsmith;
using Planetsmith.Generation;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class StormClimateSteps
{
    [Then("I survey the fresh storm regions", TimeoutSeconds = 120)]
    public static void Fresh(PickleContext ctx) => Survey(ctx, "fresh");

    [Then("I survey the reloaded storm regions", TimeoutSeconds = 120)]
    public static void Reload(PickleContext ctx) => Survey(ctx, "reload");

    private static void Survey(PickleContext ctx, string stage)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(Environment.GetEnvironmentVariable("LW_STORM_DISCOVER") != "1", "Locked sites only");
        var layer = Find.WorldGrid.Surface;
        var scale = PlanetsmithClimateCache.TileScale;
        var cooling = Find.World.GetComponent<PlanetsmithWorldComponent>().Settings.tuning.elevationCooling;
        var track = StormFixtureSteps.SavedTrack(PlanetsmithClimateCache.StormTrack);
        foreach (float lat in new[] { -90f, -45f, 0f, 45f, 90f })
        {
            var west = new Vector2(-180, lat);
            var east = new Vector2(180, lat);
            float belt = track.BeltLatitude(west);
            ctx.Assert(float.IsFinite(belt) && belt == track.BeltLatitude(east), $"Track seam {lat}");
            ctx.Assert(StormTrack.STRAIGHT.BeltLatitude(west) == lat, $"Straight belt {lat}");
        }
        foreach (float width in new[] { .5f, 1f, 2f })
        foreach (int distance in new[] { 1, 3, 6, 12 })
        {
            int steps = new TileScale(width).TilesToCover(distance);
            ctx.Assert((steps - 1) * width < distance && steps * width >= distance, "Tile scaling");
        }
        var sites = StormFixtureBaseline.DevSites.Select(StormFixtureSteps.ReadMetadata).ToArray();
        var probes = sites.ToDictionary(s => s.Code, s => s.TileId);
        for (int i = 0; i < layer.TilesCount; i++)
        {
            var ll = layer.LongLatOf(new PlanetTile(i));
            if (Math.Abs(ll.y) > 85) probes.TryAdd("polar", i);
            if (layer.Tiles[i].PrimaryBiome.defName == "Ocean" && Math.Abs(ll.y) < 30)
                probes.TryAdd("ocean", i);
            if (layer.GetTileNeighborCount(new PlanetTile(i)) < 5) probes.TryAdd("edge", i);
            if (probes.Count == sites.Length + 3) break;
        }

        ctx.Require(probes.Count == sites.Length + 3, "Missing ocean, pole or partial edge");
        var samples = new List<object>();
        foreach (var (code, id) in probes)
        {
            Vector3 origin = layer.GetTileCenter(new PlanetTile(id)).normalized;
            Vector3 axis = Math.Abs(origin.y) > .95f ? Vector3.right : Vector3.up;
            Vector3 x = Vector3.Cross(axis, origin).normalized, y = Vector3.Cross(origin, x);
            void Add(PlanetTile tile, int sector, int radius)
            {
                int i = tile.tileId;
                var t = layer.Tiles[i];
                float elev = WindSurveyModel.QuantizeElevation(t.elevation, t.WaterCovered);
                float winter = PlanetsmithClimateCache.WinterMinimumTemperature![i];
                float summer = PlanetsmithClimateCache.SummerMaximumTemperature![i];
                float moisture = PlanetsmithClimateCache.AridityIndex![i];
                if (!(Math.Abs(winter) < 999 && Math.Abs(summer) < 999 && float.IsFinite(moisture))) return;
                samples.Add(new { code, sector, radius, i, t.WaterCovered,
                    winter = WindSurveyModel.SeaLevelTemperature((float)(Half)winter, elev, cooling),
                    summer = WindSurveyModel.SeaLevelTemperature((float)(Half)summer, elev, cooling),
                    moisture = (float)(Half)moisture });
            }
            Add(new PlanetTile(id), -1, 0);
            for (int sector = 0; sector < 8; sector++)
            {
                float angle = sector * MathF.PI / 4;
                Vector3 ray = x * MathF.Cos(angle) + y * MathF.Sin(angle);
                PlanetTile current = new(id);
                int hops = 0;
                foreach (int radius in new[] { 1, 3, 6, 12 })
                {
                    int target = scale.TilesToCover(radius);
                    if (target > 48) break;
                    while (hops < target)
                    {
                        Vector3 center = layer.GetTileCenter(current);
                        PlanetTile next = current;
                        float best = .5f;
                        for (int k = 0; k < layer.GetTileNeighborCount(current); k++)
                        {
                            var other = layer.GetTileNeighbor(current, k);
                            float score = Vector3.Dot(ray, (layer.GetTileCenter(other) - center).normalized);
                            if (score > best) { best = score; next = other; }
                        }
                        if (next == current) break;
                        current = next;
                        hops++;
                    }
                    if (hops != target) break;
                    Add(current, sector, radius);
                }
            }
        }
        StormFixtureBaseline.WriteJson($"regions-{profile}-{stage}.json",
            new { profile, stage, scale.Width, cooling, sites, samples });
    }
}
