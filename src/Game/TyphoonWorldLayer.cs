using System;
using System.Collections;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Task 11g-2 trial, off in every shipped build. Pink diagonal stripes on the tiles a typhoon is over now or will
/// reach in the next few hours, denser where it brings its core. Only storms that have formed are drawn, and never
/// further ahead, so the rest of the path stays unknown. The stripes follow the same dated list as the weather.
/// Drawn beside the game's own layers instead of being added to a Def, so nothing is left without the mod.
/// </summary>
internal sealed class TyphoonWorldLayer : WorldDrawLayer
{
    internal static bool TrialEnabled { get; set; }

    /// <summary>How far ahead the stripes reach. A later forecasting add-on could extend it.</summary>
    internal const int DefaultAhead = 6;
    internal static int HoursAhead { get; set; } = DefaultAhead;

    /// <summary>Stripes round the planet. A whole number keeps them unbroken across the date line.</summary>
    private const int Stripes = 300;

    private static readonly Color Pink = new(1f, .36f, .72f);
    private static TyphoonWorldLayer? current;

    private readonly List<Vector3> corners = [];
    private readonly Material[] materials;
    private (long Hour, int Ahead, object? Track) drawn;

    private TyphoonWorldLayer()
    {
        // Outer rain and core, each for tiles under the storm now and tiles it has yet to reach.
        materials = [Stripe(.30f, .62f, 0f), Stripe(.58f, .85f, .22f), Stripe(.30f, .34f, 0f), Stripe(.58f, .50f, .10f)];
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
        if (current == null) return;
        current.Dispose();
        foreach (Material material in current.materials)
        {
            UnityEngine.Object.Destroy(material.mainTexture);
            UnityEngine.Object.Destroy(material);
        }
        current = null;
    }

    public override bool VisibleInBackground => false;

    public override bool ShouldRegenerate => Visible && Key != drawn;

    private static (long, int, object?) Key =>
        (GenTicks.TicksAbs / GenDate.TicksPerHour, HoursAhead, Planetsmith.Generation.PlanetsmithClimateCache.StormTrack);

    public override IEnumerable Regenerate()
    {
        foreach (object item in base.Regenerate()) yield return item;
        drawn = Key;
        long now = GenTicks.TicksAbs;
        foreach (var (tile, core, here) in TileTyphoons.Footprint(now, HoursAhead * GenDate.TicksPerHour))
            Add(tile, materials[(core ? 1 : 0) + (here ? 0 : 2)]);
        FinalizeMesh(MeshParts.All);
    }

    private void Add(int tile, Material material)
    {
        LayerSubMesh mesh = GetSubMesh(material);
        planetLayer.GetTileVertices(tile, corners);
        float middle = planetLayer.LongLatOf(new PlanetTile(tile, planetLayer)).x;
        int first = mesh.verts.Count;
        for (int i = 0; i < corners.Count; i++)
        {
            Vector3 up = corners[i].normalized;
            mesh.verts.Add(corners[i] + up * WorldAltitudeOffsets.MiscTileOverlay);
            float lat = Mathf.Asin(Mathf.Clamp(up.y, -1f, 1f)) * Mathf.Rad2Deg;
            // Measured from the tile's middle, so a tile on the date line is not smeared round the planet.
            float lon = middle + Mathf.DeltaAngle(middle, Mathf.Atan2(up.x, -up.z) * Mathf.Rad2Deg);
            mesh.uvs.Add(new Vector3((lon + lat) * Stripes / 360f, 0f));
            if (i >= corners.Count - 2) continue;
            mesh.tris.Add(first + i + 2);
            mesh.tris.Add(first + i + 1);
            mesh.tris.Add(first);
        }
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
