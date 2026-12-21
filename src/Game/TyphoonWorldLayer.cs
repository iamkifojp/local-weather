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
    internal const int DefaultAhead = MostAhead;
    /// <summary>Five-day forecast limit, even if storm lifetimes later increase.</summary>
    internal const int MostAhead = 120;
    internal static int HoursAhead { get; set; } = DefaultAhead;

    /// <summary>On the starting screen the five-day forecast shows, unless an add-on keeps the selected site's storms back or no site is selected to ask it about.</summary>
    private static bool WholePath => TileTyphoons.BeforeLanding && (Current.Game.InitData.startingTile is { Valid: true } site
        ? WeatherInformation.IsShown(site, WeatherSection.Storms) : WeatherInformation.Rule == null);

    private const float RimWidth = .08f;
    private static TyphoonWorldLayer? current;
    private readonly Dictionary<ulong, long> shown = [], pending = [];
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

    public override bool ShouldRegenerate
    {
        get
        {
            if (!Visible) return false;
            if (Key != drawn || VisibleStorms().Count != shown.Count) return true;
            foreach (var (id, until) in pending)
                if (!shown.TryGetValue(id, out long previous) || until != previous) return true;
            return false;
        }
    }

    // Compare IDs every frame so a warning can reveal a storm while the map is already open.
    // The daily passes are cached by TyphoonNotice. Early signs alone never reveal a track.
    private Dictionary<ulong, long> VisibleStorms()
    {
        pending.Clear();
        if (!TileTyphoons.BeforeLanding)
            foreach (Map map in Find.Maps) TyphoonNotice.AddTracked(map, pending);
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
        foreach (var (id, until) in VisibleStorms()) shown.Add(id, until);
        if (!drawn.Ship && shown.Count == 0) yield break;
        foreach (var storm in TileTyphoons.Centres(now))
        {
            long until = now + (long)MostAhead * GenDate.TicksPerHour;
            if (drawn.Ship)
            {
                if (!drawn.Whole) until = now;
            }
            else
            {
                if (!shown.TryGetValue(storm.Track.Id, out long lost)) continue;
                until = Math.Min(lost - 1, now + (long)drawn.Ahead * GenDate.TicksPerHour);
            }
            Vector3 centre = TileTyphoons.Direction(storm.LongLat);
            float radius = (float)storm.Track.RainRadius(storm.Strength) * storm.Remaining;
            if (radius > .4f)
            {
                Band(centre, 0, radius - RimWidth, rain);
                Band(centre, radius - RimWidth, radius, edge);
            }
            Forecast(storm.Track, centre, radius, now, until);
            float eye = Mathf.Clamp(storm.Eye, .24f, .52f);
            Band(centre, 0, eye, shadow);
            Band(centre, 0, eye * .65f, white);
        }
        FinalizeMesh(MeshParts.All);
    }

    private readonly record struct Disc(Vector3 Centre, float Radius);

    private void Forecast(TyphoonTrack track, Vector3 from, float currentRadius, long now, long until)
    {
        long end = Math.Min(track.EndTick - 1, until);
        if (end <= now) return;
        var belts = TileWindFactor.SavedTrack(PlanetsmithClimateCache.StormTrack);
        Span<Disc> rainBands = stackalloc Disc[MostAhead + 1];
        rainBands[0] = new(from, currentRadius);
        int count = 1;
        Disc previous = default;
        for (long t = now; t < end && count < rainBands.Length;)
        {
            t = Math.Min(end, t + GenDate.TicksPerHour);
            if (track.CentreAt(t) is not { } c) break;
            float wet = (float)track.RainRadius(c.Strength);
            if (wet <= 0f) continue;
            Vector3 at = TileTyphoons.Direction(TileTyphoons.SurfacePosition(belts, c.Longitude, c.Belt));
            // A schematic allowance for track error, not a measured probability. About
            // 22 km on day one, growing to 555 km on day five. Never alters the weather.
            float lead = (t - now) / (float)GenDate.TicksPerDay;
            float spread = .2f * lead * lead;
            rainBands[count++] = new(at, wet + spread);

            float core = (float)track.CoreRadius(c.Strength);
            if (core <= 0f) continue;
            float r = core + spread;
            // Sample the near term more often. Avoid stacking circles on slow legs.
            long elapsed = t - now;
            if (t != end && elapsed != 6 * GenDate.TicksPerHour && elapsed != 12 * GenDate.TicksPerHour &&
                elapsed % GenDate.TicksPerDay != 0) continue;
            if (r < .25f || (previous.Radius > 0f &&
                Vector3.Angle(previous.Centre, at) < .6f * (previous.Radius + r))) continue;
            Band(at, r - .14f, r + .04f, shadow, dashed: true);
            Band(at, r - .10f, r, white, dashed: true);
            previous = new(at, r);
        }
        // The current disc already has its own solid rim. Draw only the exposed arcs
        // of the future discs, so bends and shrinking storms have no interior seams.
        for (int i = 1; i < count; i++) RainOutline(rainBands[..count], i);
    }

    private void RainOutline(ReadOnlySpan<Disc> discs, int index)
    {
        var (up, radius) = discs[index];
        if (radius < RimWidth) return;
        Vector3 u = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
        Vector3 v = Vector3.Cross(up, u);
        float angle = radius * Mathf.Deg2Rad;
        float sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
        const float turn = 2 * Mathf.PI;
        Span<(float Start, float End)> covered = stackalloc (float, float)[2 * discs.Length];
        int n = 0;
        for (int j = 0; j < discs.Length; j++)
        {
            if (j == index || discs[j].Radius <= 0f) continue;
            var (other, size) = discs[j];
            float distance = Vector3.Angle(up, other);
            if (distance >= radius + size || distance + size < radius) continue;
            if (distance + radius <= size)
            {
                if (radius == size && j > index) continue;
                return;
            }
            // Points on this rim are up*cos + (u*cos(t) + v*sin(t))*sin.
            // Solve the other disc's dot-product threshold for the covered interval.
            float x = Vector3.Dot(other, u), y = Vector3.Dot(other, v);
            float scale = sin * Mathf.Sqrt(x * x + y * y);
            if (scale < 1e-9f) continue;
            float middle = Mathf.Atan2(y, x);
            float limit = (Mathf.Cos(size * Mathf.Deg2Rad) - cos * Vector3.Dot(up, other)) / scale;
            float half = Mathf.Acos(Mathf.Clamp(limit, -1f, 1f));
            float start = Mathf.Repeat(middle - half, turn), stop = start + 2 * half;
            covered[n++] = (start, Mathf.Min(stop, turn));
            if (stop > turn) covered[n++] = (0f, stop - turn);
        }

        covered[..n].Sort();
        float cursor = 0f;
        for (int k = 0; k <= n; k++)
        {
            float stop = k == n ? turn : covered[k].Start;
            if (stop > cursor) Band(up, radius - RimWidth, radius, edge, startAngle: cursor, endAngle: stop);
            if (k < n) cursor = Mathf.Max(cursor, covered[k].End);
        }
    }

    // Concentric strips follow the planet. A flat fan would sink below the terrain.
    private void Band(Vector3 up, float inner, float outer, Material ink, bool dashed = false,
        float startAngle = 0f, float endAngle = 2 * Mathf.PI)
    {
        Vector3 u = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
        Vector3 v = Vector3.Cross(up, u);
        int segments = Math.Max(64, 8 * Mathf.CeilToInt(outer * 2));
        bool complete = startAngle == 0f && endAngle == 2 * Mathf.PI;
        if (!complete) segments = Mathf.CeilToInt(segments * (endAngle - startAngle) / (2 * Mathf.PI));
        int rows = Mathf.CeilToInt((outer - inner) / .75f);
        for (int row = 0; row < rows; row++)
        {
            float a = Mathf.Lerp(inner, outer, row / (float)rows) * Mathf.Deg2Rad;
            float b = Mathf.Lerp(inner, outer, (row + 1f) / rows) * Mathf.Deg2Rad;
            Vector3 low = up * Mathf.Cos(a), high = up * Mathf.Cos(b);
            float x = Mathf.Sin(a), y = Mathf.Sin(b);
            Vector3 start = complete ? u : u * Mathf.Cos(startAngle) + v * Mathf.Sin(startAngle);
            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.Lerp(startAngle, endAngle, (i + 1f) / segments);
                Vector3 next = complete && i + 1 == segments ? u : u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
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
