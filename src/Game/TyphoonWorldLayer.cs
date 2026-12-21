// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections;
using System.Collections.Generic;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>Storm positions and forecasts on the globe. The tile calendar still decides local weather.</summary>
internal sealed class TyphoonWorldLayer : WorldDrawLayer
{
    private static bool trial;

    /// <summary>On with typhoons, as long as their weather can run. Setting it has an effect only while tests decide.</summary>
    internal static bool TrialEnabled
    {
        get => StormSwitches.Typhoons(trial) && (StormSwitches.TestsDecide || StormStagePatch.IsActive);
        set => trial = value;
    }

    /// <summary>How far ahead the forecast reaches. A forecasting add-on can change it through the API.</summary>
    internal const int DefaultAhead = 6;
    /// <summary>The longest a storm lives. Nothing further ahead has formed yet.</summary>
    internal const int MostAhead = (int)TyphoonTrack.Days * 24;
    internal static int HoursAhead { get; set; } = DefaultAhead;

    /// <summary>On the starting screen the whole path shows, unless an add-on keeps the selected site's storms back or no site is selected to ask it about.</summary>
    private static bool WholePath => TileTyphoons.BeforeLanding && (Current.Game.InitData.startingTile is { Valid: true } site
        ? WeatherInformation.IsShown(site, WeatherSection.Storms) : WeatherInformation.Rule == null);

    // At the schedule's scale of 111 km per degree, about 600 km.
    private const float Range = 5.4f;
    private const float RimWidth = .08f;
    private static TyphoonWorldLayer? current;
    private readonly List<Vector3> homes = [];
    private readonly Material range = Ink(new(.46f, .92f, 1f), .46f, 0);
    private readonly Material rain = Ink(new(1f, .12f, .12f), .16f, 1);
    private readonly Material edge = Ink(new(1f, .16f, .13f), .78f, 2);
    private readonly Material shadow = Ink(new(.18f, .04f, .08f), .80f, 3);
    private readonly Material white = Ink(Color.white, .96f, 4);
    private (long HalfHour, int Ahead, bool Whole, long Grace, long Homes, object? Track, object? Summer, object? Winter) drawn;

    internal static void Draw()
    {
        if (!TrialEnabled)
        {
            Clear();
            return;
        }
        PlanetLayer surface = Find.WorldGrid.Surface;
        if (current == null || current.planetLayer != surface)
        {
            Clear();
            current = new TyphoonWorldLayer();
            current.Initialize(surface);
        }
        current.Render();
    }

    internal static void Clear()
    {
        if (current is not { } layer) return;
        current = null;
        // A world can be dropped from a loading thread. Unity's objects wait for the main one.
        if (UnityData.IsInMainThread) Release();
        else LongEventHandler.ExecuteWhenFinished(Release);

        void Release()
        {
            layer.Dispose();
            foreach (Material material in new[] { layer.range, layer.rain, layer.edge, layer.shadow, layer.white })
            {
                if (material == null) continue;
                UnityEngine.Object.Destroy(material.mainTexture);
                UnityEngine.Object.Destroy(material);
            }
        }
    }

    public override bool VisibleInBackground => false;

    public override bool ShouldRegenerate => Visible && Key != drawn;

    private static long HomeKey
    {
        get
        {
            if (TileTyphoons.BeforeLanding) return -1;
            long key = 0;
            foreach (Map map in Find.Maps)
                if (map.IsPlayerHome && map.Tile.Valid && map.Tile.Layer.IsRootSurface)
                    key = key * 31 + map.Tile.tileId + 1;
            return key;
        }
    }

    private static (long, int, bool, long, long, object?, object?, object?) Key =>
        (GenTicks.TicksAbs / (GenDate.TicksPerHour / 2), HoursAhead, WholePath, TileTyphoons.GraceKey, HomeKey,
            PlanetsmithClimateCache.StormTrack, PlanetsmithClimateCache.SummerMaximumTemperature,
            PlanetsmithClimateCache.WinterMinimumTemperature);

    public override IEnumerable Regenerate()
    {
        foreach (object item in base.Regenerate()) yield return item;
        drawn = Key;
        long now = GenTicks.TicksAbs;
        bool ship = TileTyphoons.BeforeLanding;
        homes.Clear();
        if (!ship)
            foreach (Map map in Find.Maps)
            {
                if (!map.IsPlayerHome || !map.Tile.Valid || map.Tile.Layer != planetLayer) continue;
                Vector3 home = planetLayer.GetTileCenter(map.Tile).normalized;
                homes.Add(home);
                Band(home, Range - .09f, Range, range, dashed: true);
            }

        foreach (var storm in TileTyphoons.Centres(now))
        {
            Vector3 centre = Direction(storm.LongLat);
            // Detect by centre, then show the whole symbol even across the range boundary.
            if (!ship && !homes.Exists(home => Vector3.Angle(home, centre) <= Range)) continue;
            float radius = (float)storm.Track.RainRadius(storm.Strength) * storm.Remaining;
            if (radius > .4f)
            {
                Band(centre, 0, radius - RimWidth, rain);
                Band(centre, radius - RimWidth, radius, edge);
            }
            Forecast(storm.Track, centre, now, drawn.Whole ? MostAhead : drawn.Ahead);
            float eye = Mathf.Clamp(storm.Eye, .24f, .52f);
            Band(centre, 0, eye, shadow);
            Band(centre, 0, eye * .65f, white);
        }
        FinalizeMesh(MeshParts.All);
    }

    private static Vector3 Direction(Vector2 at)
    {
        float lon = at.x * Mathf.Deg2Rad, lat = at.y * Mathf.Deg2Rad;
        return new(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), -Mathf.Cos(lat) * Mathf.Cos(lon));
    }

    private void Forecast(TyphoonTrack track, Vector3 from, long now, int hours)
    {
        long end = Math.Min(track.EndTick - 1, now + (long)hours * GenDate.TicksPerHour);
        if (end <= now) return;
        var belts = TileWindFactor.SavedTrack(PlanetsmithClimateCache.StormTrack);
        // Hourly samples follow the bends. Space the daily marks far enough apart on slow legs.
        Vector3 lastMark = from;
        for (long t = now; t < end;)
        {
            t = Math.Min(end, t + GenDate.TicksPerHour);
            if (track.CentreAt(t) is not { } c) break;
            Vector3 to = Direction(TileTyphoons.SurfacePosition(belts, c.Longitude, c.Belt));
            Vector3 side = Vector3.Cross(from, to).normalized;
            if (side.sqrMagnitude > 0f)
            {
                Stroke(from, to, side, .22f, shadow);
                Stroke(from, to, side, .11f, white);
            }
            from = to;
            float ahead = (t - now) / (float)GenDate.TicksPerHour;
            if (t != end && (t - now) % GenDate.TicksPerDay != 0) continue;
            float distance = Vector3.Angle(lastMark, to);
            if (distance < .65f) continue;
            float r = Mathf.Min(.42f * distance, .55f + .018f * ahead);
            Band(to, r - .17f, r + .05f, shadow, dashed: true);
            Band(to, r - .12f, r, white, dashed: true);
            Band(to, 0, .18f, white);
            lastMark = to;
        }
    }

    private void Stroke(Vector3 a, Vector3 b, Vector3 side, float width, Material ink)
    {
        Vector3 offset = side * (width * .5f * Mathf.Deg2Rad);
        Quad(a - offset, b - offset, b + offset, a + offset, ink);
    }

    // Concentric strips follow the planet. A flat fan would sink below the terrain.
    private void Band(Vector3 up, float inner, float outer, Material ink, bool dashed = false)
    {
        Vector3 u = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
        Vector3 v = Vector3.Cross(up, u);
        int segments = Math.Max(64, 8 * Mathf.CeilToInt(outer * 2));
        int rows = Mathf.CeilToInt((outer - inner) / .75f);
        for (int row = 0; row < rows; row++)
        {
            float a = Mathf.Lerp(inner, outer, row / (float)rows) * Mathf.Deg2Rad;
            float b = Mathf.Lerp(inner, outer, (row + 1f) / rows) * Mathf.Deg2Rad;
            Vector3 low = up * Mathf.Cos(a), high = up * Mathf.Cos(b);
            float x = Mathf.Sin(a), y = Mathf.Sin(b);
            Vector3 start = u;
            for (int i = 0; i < segments; i++)
            {
                float angle = (i + 1) * (2 * Mathf.PI / segments);
                Vector3 next = i + 1 == segments ? u : u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                if (!dashed || i % 4 < 2)
                    Quad(low + start * x, high + start * y, high + next * y, low + next * x, ink);
                start = next;
            }
        }
    }

    private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Material ink)
    {
        if (planetLayer.ViewAngle < 180f &&
            Vector3.Angle(planetLayer.ViewCenter, a + b + c + d) > planetLayer.ViewAngle) return;
        LayerSubMesh mesh = GetSubMesh(ink);
        int first = mesh.verts.Count;
        float radius = planetLayer.Radius + WorldAltitudeOffsets.MiscTileOverlay;
        mesh.verts.Add(a.normalized * radius);
        mesh.verts.Add(b.normalized * radius);
        mesh.verts.Add(c.normalized * radius);
        mesh.verts.Add(d.normalized * radius);
        for (int i = 0; i < 4; i++) mesh.uvs.Add(Vector3.zero);
        mesh.tris.Add(first);
        mesh.tris.Add(first + 1);
        mesh.tris.Add(first + 2);
        mesh.tris.Add(first);
        mesh.tris.Add(first + 2);
        mesh.tris.Add(first + 3);
    }

    private static Material Ink(Color color, float alpha, int order)
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "LocalWeatherTyphoon" };
        texture.SetPixel(0, 0, new Color(1f, 1f, 1f, alpha));
        texture.Apply();
        return new Material(ShaderDatabase.WorldOverlayTransparent)
            { mainTexture = texture, color = color, renderQueue = WorldMaterials.DebugTileRenderQueue + order };
    }
}
