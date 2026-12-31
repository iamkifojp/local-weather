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
    private static readonly object Waiting = new(), Playing = new();
    private static TyphoonWorldLayer? current;
    private readonly Dictionary<ulong, long> shown = [], pending = [];
    private readonly Dictionary<ulong, MapStorm> live = [];
    private readonly Material rain = Ink(new(1f, .12f, .12f), .16f, 1);
    private readonly Material edge = Ink(new(1f, .16f, .13f), .78f, 2);
    private readonly Material shadow = Ink(new(.18f, .04f, .08f), .80f, 3);
    private readonly Material forecast = Ink(Color.white, .58f, 4);
    private readonly Material marker = Ink(Color.white, 1f, 5);
    // A winter storm's weather map, in the usual colours. The pale line under each stroke keeps it clear over dark ground and sea.
    private readonly Material under = Ink(new(.95f, .97f, 1f), .80f, 6);
    private readonly Material joined = Ink(new(.52f, .24f, .68f), 1f, 7);
    private readonly Material warm = Ink(new(.86f, .13f, .16f), 1f, 8);
    private readonly Material cold = Ink(new(.12f, .36f, .84f), 1f, 8);
    private const int AboveClouds = 32;
    private const float OverClouds = .027f;
    private (long HalfHour, int Ahead, bool Whole, long Grace, bool Ship, object? Planet, object? Track, object? Summer, object? Winter) drawn;

    internal static void Draw()
    {
        if (!(LiveTyphoonMap.Applies ? ScheduledWeather.LiveStorms || ScheduledWeather.LiveTyphoons : TrialEnabled))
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
            foreach (Material material in new[] { layer.rain, layer.edge, layer.shadow, layer.forecast, layer.marker, layer.under, layer.joined, layer.warm, layer.cold })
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
        live.Clear();
        if (!TileTyphoons.BeforeLanding)
            foreach (Map map in Find.Maps)
                if (LiveTyphoonMap.Applies) LiveTyphoonMap.AddTracked(map, pending, live);
                else TyphoonNotice.AddTracked(map, pending);
        return pending;
    }

    private static (long, int, bool, long, bool, object?, object?, object?, object?) Key =>
        (GenTicks.TicksAbs / (GenDate.TicksPerHour / 2), HoursAhead, WholePath, TileTyphoons.GraceKey, TileTyphoons.BeforeLanding,
            // Redraws when the planet is ready, and when the choice of weather changes.
            LandingPlanet.Applies ? (object?)LandingPlanet.Ready() ?? Waiting : LiveAtmosphere.Active ? Playing : null,
            LiveTyphoonMap.Applies ? WorldClimate.Identity(Find.World) : PlanetsmithClimateCache.StormTrack,
            LiveTyphoonMap.Applies ? null : PlanetsmithClimateCache.SummerMaximumTemperature,
            LiveTyphoonMap.Applies ? null : PlanetsmithClimateCache.WinterMinimumTemperature);

    public override IEnumerable Regenerate()
    {
        foreach (object item in base.Regenerate()) yield return item;
        drawn = Key;
        // The new weather draws clouds above rivers and roads, and the storm signs go above those.
        int lift = WorldMaterials.DebugTileRenderQueue + (LiveTyphoonMap.Applies ? AboveClouds : 0);
        (rain.renderQueue, edge.renderQueue, shadow.renderQueue, forecast.renderQueue, marker.renderQueue) = (lift + 1, lift + 2, lift + 3, lift + 4, lift + 5);
        (under.renderQueue, joined.renderQueue, warm.renderQueue, cold.renderQueue) = (lift + 6, lift + 7, lift + 8, lift + 8);
        long now = GenTicks.TicksAbs;
        shown.Clear();
        foreach (var (id, until) in VisibleStorms()) shown.Add(id, until);
        if (!drawn.Ship && shown.Count == 0) yield break;
        var charts = new List<WinterChart>();
        foreach (var (storm, remaining) in Storms(now, drawn.Ship))
        {
            long until = now + (long)MostAhead * GenDate.TicksPerHour;
            if (drawn.Ship)
            {
                if (!drawn.Whole) until = now;
            }
            else
            {
                if (!shown.TryGetValue(storm.Id, out long lost)) continue;
                until = Math.Min(lost - 1, now + (long)drawn.Ahead * GenDate.TicksPerHour);
            }
            if (!storm.At(Math.Min(now, storm.End - 1), out Vector3 centre, out float strength, out Vector3 middle, out float radius)) continue;
            if (storm.Winter is { } winter)
            {
                charts.Add(winter.ChartAt(Math.Min(now, storm.End - 1)));
                continue;
            }
            radius *= remaining;
            if (radius > .4f)
            {
                Band(middle, 0, radius - RimWidth, rain);
                Band(middle, radius - RimWidth, radius, edge);
            }
            // A circulation centre remains visible even when there is no calm eye.
            float dot = .18f + .36f * Mathf.Clamp01(strength) * remaining;
            Forecast(storm, new Disc(centre, dot), new Disc(middle, radius), now, until);
            Band(centre, dot, dot + .075f, shadow);
            Band(centre, 0, dot, marker);
        }
        // Deepest first. The lines of the others stop before they reach it.
        charts.Sort(static (a, b) => b.Hpa.CompareTo(a.Hpa));
        for (int i = 0; i < charts.Count; i++)
        {
            for (int j = 0; j < i; j++) charts[i] = charts[i].Beside(charts[j]);
            Chart(charts[i]);
        }
        FinalizeMesh(MeshParts.All);
    }

    private IEnumerable<(MapStorm Storm, float Remaining)> Storms(long now, bool ship)
    {
        if (LiveTyphoonMap.Applies)
        {
            foreach (MapStorm storm in ship ? LiveTyphoonMap.BeforeLanding(now) ?? [] : [.. live.Values])
                yield return (storm, 1f);
            yield break;
        }
        var belts = TileWindFactor.SavedTrack(PlanetsmithClimateCache.StormTrack);
        foreach (var storm in TileTyphoons.Centres(now))
            yield return (new ScheduledMapStorm(storm.Track, belts), storm.Remaining);
    }

    private readonly record struct Disc(Vector3 Centre, float Radius);

    private void Forecast(MapStorm storm, Disc from, Disc current, long now, long until)
    {
        long end = Math.Min(storm.End - 1, until);
        if (end <= now) return;
        Span<Disc> rainBands = stackalloc Disc[MostAhead + 1];
        rainBands[0] = current;
        int count = 1;
        // Current position, 6 h, 12 h, daily marks and a possible partial last day.
        Span<Disc> marks = stackalloc Disc[4 + MostAhead / 24];
        marks[0] = from;
        int markCount = 1;
        for (long t = now; t < end && count < rainBands.Length;)
        {
            t = Math.Min(end, t + GenDate.TicksPerHour);
            if (!storm.At(t, out Vector3 at, out _, out Vector3 middle, out float wet)) break;
            float lead = (t - now) / (float)GenDate.TicksPerDay;
            // Position uncertainty grows with lead time, independently of intensity.
            // This is a diagram scale, not a calibrated probability.
            float uncertainty = .55f + .55f * lead + .07f * lead * lead;
            if (wet > 0f)
                rainBands[count++] = new(middle, Mathf.Max(wet + .2f * lead * lead, uncertainty + .2f));

            long elapsed = t - now;
            if (t != end && elapsed != 6 * GenDate.TicksPerHour && elapsed != 12 * GenDate.TicksPerHour &&
                elapsed % GenDate.TicksPerDay != 0) continue;
            Disc next = new(at, uncertainty);
            if (Crowded(next, marks[..markCount])) continue;
            Connect(marks[markCount - 1], next);
            Band(at, uncertainty - .10f, uncertainty, forecast, dashed: true);
            marks[markCount++] = next;
        }
        // The current disc already has its own solid rim. Draw only the exposed arcs
        // of the future discs, so bends and shrinking storms have no interior seams.
        for (int i = 1; i < count; i++) RainOutline(rainBands[..count], i);
    }

    // A simple version of a forecast's weather map: a red L, then the joined, warm and cold fronts in purple, red and blue.
    private void Chart(WinterChart chart)
    {
        const float half = .17f, rim = .09f, apart = 2.5f;
        Vector3 centre = LiveMapStorm.Point(chart.Centre), ahead = Unit(chart.Ahead);
        // A deeper storm has a larger letter.
        float size = Mathf.Lerp(.85f, 1.35f, Mathf.Clamp01((float)chart.Hpa / 32f));
        Front(chart.Joined, joined, 2.4f * size, k => k % 2 == 1);
        Front(chart.Warm, warm, 1.2f, _ => true);
        Front(chart.Cold, cold, 1.2f, _ => false);

        // The letter stands upright, north up.
        if (Mathf.Abs(centre.y) > .999f)
            return;
        Vector3 east = Vector3.Cross(centre, Vector3.up).normalized, north = Vector3.Cross(east, centre);
        Vector3 At(float x, float y) => (centre + (east * x + north * y) * (size * Mathf.Deg2Rad)).normalized;
        Vector3 top = At(-.6f, 1.25f), corner = At(-.6f, -1f), end = At(.75f, -1f);
        float pen = .24f * size;
        foreach (var (ink, wide) in new[] { (under, pen + rim), (warm, pen) })
        {
            Stroke(top, corner, wide, ink);
            Stroke(corner, end, wide, ink);
            foreach (Vector3 tip in new[] { top, corner, end })
                Band(tip, 0f, wide, ink);
        }

        void Front(Direction[] line, Material ink, float first, Func<int, bool> round)
        {
            Vector3[] points = Array.ConvertAll(line, LiveMapStorm.Point);
            for (int i = 1; i < points.Length; i++)
            {
                Stroke(points[i - 1], points[i], half + rim, under);
                Stroke(points[i - 1], points[i], half, ink);
            }
            float walked = 0f, next = first;
            int count = 0;
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 a = points[i - 1], along = (points[i] - a).normalized;
                float step = Vector3.Angle(a, points[i]);
                for (; next < walked + step && i < points.Length - 1; next += apart)
                {
                    Vector3 at = Vector3.Slerp(a, points[i], (next - walked) / step).normalized;
                    // Bumps and triangles point the way the front is moving.
                    Vector3 away = Vector3.Cross(at, along).normalized;
                    if (Vector3.Dot(away, ahead) < 0f)
                        away = -away;
                    Vector3 Spot(float x, float y) => (at + (along * x + away * y) * Mathf.Deg2Rad).normalized;
                    bool bump = round(count++);
                    foreach (var (paint, grow) in new[] { (under, rim), (ink, 0f) })
                    {
                        if (!bump)
                        {
                            Patch(Spot(-.62f - 1.6f * grow, 0f), Spot(0f, 1.15f + 2f * grow), Spot(.62f + 1.6f * grow, 0f), at, paint);
                            continue;
                        }
                        const int slices = 12;
                        float r = .68f + grow;
                        for (int k = 0; k < slices; k++)
                        {
                            float p = Mathf.PI * k / slices, q = Mathf.PI * (k + 1) / slices;
                            Patch(Spot(r * Mathf.Cos(p), r * Mathf.Sin(p)), Spot(r * Mathf.Cos(q), r * Mathf.Sin(q)), at, at, paint);
                        }
                    }
                }
                walked += step;
            }
        }
    }

    // A way along the ground, turned like the places are.
    private static Vector3 Unit(Direction way) => LiveMapStorm.Point(way);

    /// <summary>A line of the given half width, following the planet.</summary>
    private void Stroke(Vector3 from, Vector3 to, float half, Material ink)
    {
        Vector3 side = Vector3.Cross(from, to).normalized * (half * Mathf.Deg2Rad), last = from;
        int pieces = Math.Max(1, Mathf.CeilToInt(Vector3.Angle(from, to) / .75f));
        for (int i = 1; i <= pieces; i++)
        {
            Vector3 next = Vector3.Slerp(from, to, i / (float)pieces);
            Patch(last - side, next - side, next + side, last + side, ink);
            last = next;
        }
    }

    /// <summary>A small area whose corners may run either way round.</summary>
    private void Patch(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Material ink)
    {
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), a) > 0f)
            Quad(a, b, c, d, ink);
        else
            Quad(d, c, b, a, ink);
    }

    // Leave a stroke of daylight between symbols, even when a track bends
    // back toward an earlier circle. Skipping a mark never shortens the rain outline.
    private static bool Crowded(Disc next, ReadOnlySpan<Disc> marks)
    {
        foreach (var mark in marks)
            if (Vector3.Angle(mark.Centre, next.Centre) < mark.Radius + next.Radius + .10f) return true;
        return false;
    }

    // Each outer tangent is a great circle. Its unit normal has dot product
    // sin(radius) with both centres. The two solutions give the two sides.
    private void Connect(Disc a, Disc b)
    {
        Vector3 across = Vector3.Cross(a.Centre, b.Centre);
        float separation = across.magnitude;
        if (separation < 1e-5f) return;
        across /= separation;
        Vector3 forward = Vector3.Cross(across, a.Centre);
        float x = Mathf.Sin((a.Radius - .05f) * Mathf.Deg2Rad);
        float y = Mathf.Sin((b.Radius - .05f) * Mathf.Deg2Rad);
        float slope = (y - x * Vector3.Dot(a.Centre, b.Centre)) / separation;
        float square = 1f - x * x - slope * slope;
        if (square <= 0f) return; // One circle encloses the other.
        Vector3 mid = a.Centre * x + forward * slope;
        Vector3 side = across * Mathf.Sqrt(square);
        Tangent(mid + side);
        Tangent(mid - side);

        void Tangent(Vector3 normal)
        {
            Vector3 start = (a.Centre - normal * x).normalized;
            Vector3 end = (b.Centre - normal * y).normalized;
            int pieces = Mathf.CeilToInt(Vector3.Angle(start, end) / .75f);
            Vector3 offset = normal * (.05f * Mathf.Deg2Rad);
            if (Vector3.Dot(Vector3.Cross(start, end), normal) < 0) offset = -offset;
            Vector3 last = start;
            for (int i = 1; i <= pieces; i++)
            {
                Vector3 next = Vector3.Lerp(start, end, i / (float)pieces).normalized;
                Quad(last - offset, next - offset, next + offset, last + offset, forecast);
                last = next;
            }
        }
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
        float radius = planetLayer.Radius + (LiveTyphoonMap.Applies ? OverClouds : WorldAltitudeOffsets.MiscTileOverlay);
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
