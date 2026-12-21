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
    internal const int DefaultAhead = 0;
    /// <summary>The longest a storm lives. Nothing further ahead has formed yet.</summary>
    internal const int MostAhead = (int)TyphoonTrack.Days * 24;
    internal static int HoursAhead { get; set; } = DefaultAhead;

    /// <summary>On the starting screen the whole path shows, unless an add-on keeps the selected site's storms back or no site is selected to ask it about.</summary>
    private static bool WholePath => TileTyphoons.BeforeLanding && (Current.Game.InitData.startingTile is { Valid: true } site
        ? WeatherInformation.IsShown(site, WeatherSection.Storms) : WeatherInformation.Rule == null);

    private const float RimWidth = .08f;
    private static TyphoonWorldLayer? current;
    private readonly HashSet<ulong> shown = [], pending = [];
    private readonly Material rain = Ink(new(1f, .12f, .12f), .16f, 1);
    private readonly Material edge = Ink(new(1f, .16f, .13f), .78f, 2);
    private readonly Material shadow = Ink(new(.18f, .04f, .08f), .80f, 3);
    private readonly Material white = Ink(Color.white, .96f, 4);
    private (long HalfHour, int Ahead, bool Whole, long Grace, bool Ship, object? Track, object? Summer, object? Winter) drawn;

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
            foreach (Material material in new[] { layer.rain, layer.edge, layer.shadow, layer.white })
            {
                if (material == null) continue;
                UnityEngine.Object.Destroy(material.mainTexture);
                UnityEngine.Object.Destroy(material);
            }
        }
    }

    public override bool VisibleInBackground => false;

    public override bool ShouldRegenerate => Visible && (Key != drawn || !shown.SetEquals(VisibleStorms()));

    // Compare IDs every frame so a warning can reveal a storm while the map is already open.
    // The daily passes are cached by TyphoonNotice. Early signs alone never reveal a track.
    private HashSet<ulong> VisibleStorms()
    {
        pending.Clear();
        if (!TileTyphoons.BeforeLanding)
            foreach (Map map in Find.Maps)
            {
                var outlook = TyphoonNotice.Outlook(map);
                if (outlook.Next is { } warning) pending.Add(warning.Id);
                if (outlook.Current is { } currentPass) pending.Add(currentPass.Id);
            }
        return pending;
    }

    private static (long, int, bool, long, bool, object?, object?, object?) Key =>
        (GenTicks.TicksAbs / (GenDate.TicksPerHour / 2), HoursAhead, WholePath, TileTyphoons.GraceKey, TileTyphoons.BeforeLanding,
            PlanetsmithClimateCache.StormTrack, PlanetsmithClimateCache.SummerMaximumTemperature,
            PlanetsmithClimateCache.WinterMinimumTemperature);

    public override IEnumerable Regenerate()
    {
        foreach (object item in base.Regenerate()) yield return item;
        drawn = Key;
        long now = GenTicks.TicksAbs;
        shown.Clear();
        shown.UnionWith(VisibleStorms());
        if (!drawn.Ship && shown.Count == 0) yield break;
        foreach (var storm in TileTyphoons.Centres(now))
        {
            if (!drawn.Ship && !shown.Contains(storm.Track.Id)) continue;
            Vector3 centre = Direction(storm.LongLat);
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
        // Follow the actual track on the sphere, including turns across the date line.
        Span<Vector3> points = stackalloc Vector3[MostAhead + 1];
        points[0] = from;
        int count = 0;
        for (long t = now; t < end && count < MostAhead;)
        {
            t = Math.Min(end, t + GenDate.TicksPerHour);
            if (track.CentreAt(t) is not { } c) break;
            points[++count] = Direction(TileTyphoons.SurfacePosition(belts, c.Longitude, c.Belt));
        }
        if (count == 0) return;

        // The envelope and dashed circles are diagram symbols, not simulated probabilities.
        // Limit the spread on slow tracks so that successive marks remain distinct.
        float length = 0f, lastMark = 0f, lastRadius = 0f;
        Vector3 left = from, right = from, side = default;
        float dash = 0f;
        for (int i = 1; i <= count; i++)
        {
            Vector3 at = points[i];
            float step = Vector3.Angle(points[i - 1], at);
            length += step;
            if (length < .01f) continue;
            float lead = Mathf.Min(i, (end - now) / (float)GenDate.TicksPerHour);
            float r = Mathf.Min(.32f * length, .35f + .055f * lead);
            // Average neighbouring headings so the border rounds the bends between legs.
            side = Vector3.Cross(at, points[Math.Min(count, i + 3)] - points[Math.Max(0, i - 3)]).normalized;
            float width = r + Mathf.Min(.50f, .18f * length);
            Vector3 offset = side * Mathf.Tan(width * Mathf.Deg2Rad);
            Vector3 nextLeft = (at + offset).normalized, nextRight = (at - offset).normalized;
            Line(left, nextLeft, .10f, edge);
            Line(right, nextRight, .10f, edge);
            left = nextLeft;
            right = nextRight;

            // Use angular dash lengths to keep the spacing even as the storm speeds up.
            for (float d = 0f; d < step;)
            {
                float part = Mathf.Min(step - d, .65f - dash);
                if (dash < .42f)
                {
                    Vector3 a = Vector3.Lerp(points[i - 1], at, d / step).normalized;
                    Vector3 b = Vector3.Lerp(points[i - 1], at, (d + Mathf.Min(part, .42f - dash)) / step).normalized;
                    Line(a, b, .20f, shadow);
                    Line(a, b, .11f, white);
                }
                d += part;
                dash += part;
                if (dash >= .64999f) dash = 0f;
            }

            if (i == count)
            {
                // Round off the far end of the forecast corridor.
                Vector3 forward = Vector3.Cross(side, at);
                for (int k = 1; k <= 48; k++)
                {
                    float angle = Mathf.PI * k / 48;
                    Vector3 dir = side * Mathf.Cos(angle) + forward * Mathf.Sin(angle);
                    Vector3 next = (at + dir * Mathf.Tan(width * Mathf.Deg2Rad)).normalized;
                    Line(left, next, .10f, edge);
                    left = next;
                }
            }
            else if (i != 6 && i != 12 && i % 24 != 0) continue;
            if (r < .32f || length - lastMark < lastRadius + r + .18f) continue;
            if (i != count && count - i < 4) continue;
            Band(at, r - .14f, r + .04f, shadow, dashed: true);
            Band(at, r - .10f, r, white, dashed: true);
            Band(at, 0, .16f, white);
            lastMark = length;
            lastRadius = r;
        }
    }

    private void Line(Vector3 a, Vector3 b, float width, Material ink)
    {
        Vector3 side = Vector3.Cross(a, b).normalized;
        if (side.sqrMagnitude == 0f) return;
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
