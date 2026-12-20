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

/// <summary>
/// Pink diagonal stripes on the tiles a typhoon is over now or will
/// reach in the next few hours, denser where it brings its core. Only storms that have formed are drawn, and never
/// further ahead, so the rest of the path stays unknown. Before landing the ship tracks every storm, so the whole path
/// shows and fades as the storm weakens. The stripes follow the same dated list as the weather.
/// A round hole with a thin rim marks the eye, or the centre of a storm too weak to have one, and moves with the clock.
/// Drawn beside the game's own layers instead of being added to a Def, so nothing is left without the mod.
/// </summary>
internal sealed class TyphoonWorldLayer : WorldDrawLayer
{
    private static bool trial;

    /// <summary>On with typhoons, as long as their weather can run. Setting it has an effect only while tests decide.</summary>
    internal static bool TrialEnabled
    {
        get => StormSwitches.Typhoons(trial) && (StormSwitches.TestsDecide || StormStagePatch.IsActive);
        set => trial = value;
    }

    /// <summary>How far ahead the stripes reach. A forecasting add-on can change it through the API.</summary>
    internal const int DefaultAhead = 6;
    /// <summary>The longest a storm lives. Nothing further ahead has formed yet.</summary>
    internal const int MostAhead = (int)TyphoonTrack.Days * 24;
    internal static int HoursAhead { get; set; } = DefaultAhead;

    /// <summary>On the starting screen the whole path shows, unless an add-on keeps the selected site's storms back or no site is selected to ask it about.</summary>
    private static bool WholePath => TileTyphoons.BeforeLanding && (Current.Game.InitData.startingTile is { Valid: true } site
        ? WeatherInformation.IsShown(site, WeatherSection.Storms) : WeatherInformation.Rule == null);

    /// <summary>Stripes round the planet. A whole number keeps them unbroken across the date line.</summary>
    private const int Stripes = 300;

    private static readonly Color Pink = new(1f, .36f, .72f);
    private static TyphoonWorldLayer? current;

    private readonly List<Vector3> corners = [];
    private readonly Material[] materials;
    private readonly List<(Vector3 Up, float Degrees)> eyes = [];
    private readonly Material rim = Plain(.55f);
    private const int Fades = 5;
    // For whole paths: outer rain and core, each from faint to strong.
    private readonly Material[] paths = new Material[2 * Fades];
    private (long HalfHour, int Ahead, bool Whole, long Grace, object? Track, object? Summer, object? Winter) drawn;

    private TyphoonWorldLayer()
    {
        // Outer rain and core, each for tiles under the storm now and tiles it has yet to reach.
        materials = [Stripe(.28f, .42f, .06f), Stripe(.50f, .48f, .10f), Stripe(.28f, .24f, 0f), Stripe(.50f, .30f, .05f)];
    }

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
            foreach (Material material in (Material[])[.. layer.materials, .. layer.paths, layer.rim])
            {
                if (material == null) continue;
                UnityEngine.Object.Destroy(material.mainTexture);
                UnityEngine.Object.Destroy(material);
            }
        }
    }

    public override bool VisibleInBackground => false;

    public override bool ShouldRegenerate => Visible && Key != drawn;

    // The sea temperatures decide where storms form, so a change to them redraws the stripes too.
    private static (long, int, bool, long, object?, object?, object?) Key =>
        (GenTicks.TicksAbs / (GenDate.TicksPerHour / 2), HoursAhead, WholePath, TileTyphoons.GraceKey, PlanetsmithClimateCache.StormTrack,
            PlanetsmithClimateCache.SummerMaximumTemperature, PlanetsmithClimateCache.WinterMinimumTemperature);

    public override IEnumerable Regenerate()
    {
        foreach (object item in base.Regenerate()) yield return item;
        drawn = Key;
        long now = GenTicks.TicksAbs;
        eyes.Clear();
        foreach (var (at, _, eye) in TileTyphoons.Centres(now))
        {
            float lon = at.x * Mathf.Deg2Rad, lat = at.y * Mathf.Deg2Rad;
            eyes.Add((new(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), -Mathf.Cos(lat) * Mathf.Cos(lon)), eye));
        }
        bool whole = drawn.Whole;
        foreach (var (tile, core, here, fade) in TileTyphoons.Footprint(now, (whole ? MostAhead : HoursAhead) * GenDate.TicksPerHour))
            Add(tile, whole && !here ? Path(core, fade) : materials[(core ? 1 : 0) + (here ? 0 : 2)]);
        FinalizeMesh(MeshParts.All);
    }

    private Material Path(bool core, float fade)
    {
        // A storm is felt from 0.15 and rarely passes 0.75 away from its centre.
        int step = Mathf.Clamp((int)((fade - .1f) / .6f * Fades), 0, Fades - 1);
        float share = .25f + .75f * step / (Fades - 1);
        ref Material material = ref paths[(core ? Fades : 0) + step];
        if (material == null) material = core ? Stripe(.50f, .46f * share, .09f * share) : Stripe(.28f, .40f * share, .05f * share);
        return material;
    }

    private const float Rim = .12f;

    private void Add(int tile, Material material)
    {
        planetLayer.GetTileVertices(tile, corners);
        float middle = planetLayer.LongLatOf(new PlanetTile(tile, planetLayer)).x;
        Vector3 centre = corners[0].normalized;
        (Vector3 Up, float Degrees)? near = null;
        // A tile is about a third of a degree wide.
        foreach (var eye in eyes)
            if (Vector3.Dot(centre, eye.Up) > Mathf.Cos((eye.Degrees + Rim + .6f) * Mathf.Deg2Rad)) near = eye;
        for (int i = 0; i < corners.Count - 2; i++)
            if (near is { } hole) Cut(corners[0], corners[i + 1], corners[i + 2], hole, material, middle, 4);
            else Triangle(corners[0], corners[i + 1], corners[i + 2], material, middle);
    }

    /// <summary>Splits a triangle until each piece is inside the eye (left out), on its rim or outside.</summary>
    private void Cut(Vector3 a, Vector3 b, Vector3 c, (Vector3 Up, float Degrees) eye, Material material, float middle, int depth)
    {
        int Zone(Vector3 v) => Vector3.Angle(v, eye.Up) is var d && d < eye.Degrees ? 0 : d < eye.Degrees + Rim ? 1 : 2;
        int x = Zone(a), y = Zone(b), z = Zone(c);
        // A large eye is nearly straight across one tile, so matching corners mean a whole piece, after one split.
        if (depth == 0 || depth < 4 && x == y && y == z)
        {
            int zone = depth == 0 ? Zone((a + b + c) / 3f) : x;
            if (zone != 0) Triangle(a, b, c, zone == 1 ? rim : material, middle);
            return;
        }
        Vector3 ab = (a + b) / 2f, bc = (b + c) / 2f, ca = (c + a) / 2f;
        Cut(a, ab, ca, eye, material, middle, depth - 1);
        Cut(ab, b, bc, eye, material, middle, depth - 1);
        Cut(ca, bc, c, eye, material, middle, depth - 1);
        Cut(ab, bc, ca, eye, material, middle, depth - 1);
    }

    private void Triangle(Vector3 a, Vector3 b, Vector3 c, Material material, float middle)
    {
        LayerSubMesh mesh = GetSubMesh(material);
        int first = mesh.verts.Count;
        Corner(mesh, a, middle);
        Corner(mesh, b, middle);
        Corner(mesh, c, middle);
        mesh.tris.Add(first + 2);
        mesh.tris.Add(first + 1);
        mesh.tris.Add(first);
    }

    private static void Corner(LayerSubMesh mesh, Vector3 corner, float middle)
    {
        Vector3 up = corner.normalized;
        mesh.verts.Add(corner + up * WorldAltitudeOffsets.MiscTileOverlay);
        float lat = Mathf.Asin(Mathf.Clamp(up.y, -1f, 1f)) * Mathf.Rad2Deg;
        // Measured from the tile's middle, so a tile on the date line is not smeared round the planet.
        float lon = middle + Mathf.DeltaAngle(middle, Mathf.Atan2(up.x, -up.z) * Mathf.Rad2Deg);
        mesh.uvs.Add(new Vector3((lon + lat) * Stripes / 360f, 0f));
    }

    private static Material Plain(float alpha)
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "LocalWeatherTyphoonEye" };
        texture.SetPixel(0, 0, new Color(1f, 1f, 1f, alpha));
        texture.Apply();
        return new Material(ShaderDatabase.WorldOverlayTransparent)
            { mainTexture = texture, color = Pink, renderQueue = WorldMaterials.DebugTileRenderQueue };
    }

    private static Material Stripe(float share, float line, float between)
    {
        const int size = 64;
        var texture = new Texture2D(size, 1, TextureFormat.RGBA32, true)
        {
            name = "LocalWeatherTyphoonStripe", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4,
        };
        for (int x = 0; x < size; x++)
        {
            // Soft edges two texels wide.
            float inside = Mathf.Clamp01((share * size / 2 - Mathf.Abs(x + .5f - size / 2)) / 2 + .5f);
            texture.SetPixel(x, 0, new Color(1f, 1f, 1f, Mathf.Lerp(between, line, inside)));
        }
        texture.Apply();
        return new Material(ShaderDatabase.WorldOverlayTransparent)
            { mainTexture = texture, color = Pink, renderQueue = WorldMaterials.DebugTileRenderQueue };
    }
}
