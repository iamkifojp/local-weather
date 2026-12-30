// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Concurrent;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Cloud shadows moving over the colony on screen. They are large sheets under the game's lighting, drawn like its own
/// fog so that rooms stay out of them. Draws only, and saves nothing.
/// </summary>
internal static class CloudShadows
{
    // At scale 1 the game's fog shader repeats a picture every 8 cells.
    private const float FogCells = 8f;
    // Every pattern repeats within this many cells, so the distance moved can start again without a jump.
    private const float Around = 1280f;
    // The edge's picture is wider than the map, so that sliding never uncovers its end.
    private const int EdgeSize = 128;
    private const float EdgeWidth = 2.8f;
    // Ticks for shadows to go when the game takes the weather over, and to come back.
    private const float FadeTicks = 300f, DryStormMs = 7f;

    private static readonly int SecondTexture = Shader.PropertyToID("_MainTex2");
    private static readonly int Tuning = Shader.PropertyToID("_TuningColor");
    private static readonly int Strength = Shader.PropertyToID("_ColorScale");

    private static readonly ConcurrentDictionary<CloudShade, byte[]> pictures = new();
    private static readonly Dictionary<CloudShade, Material> sheets = [];
    private static Texture2D? edge;
    private static Material? edgeSheet;
    private static (float East, float North) painted;
    private static int lastTick = -1, lastMap = -1;
    private static float shown = 1f, lastFrom = 270f;

    /// <summary>A fixed sky for judging the looks, or null.</summary>
    internal static CloudShade? Test;

    /// <summary>How far the pattern has moved, in cells east and north.</summary>
    internal static Vector2 Moved { get; set; }

    /// <summary>The share of full strength, below 1 while the game has the weather. For tests.</summary>
    internal static float Shown => shown;

    /// <summary>Works out every pattern while the game loads, so none is made during play. Safe on any thread.</summary>
    internal static void Prepare()
    {
        foreach (CloudLook look in System.Enum.GetValues(typeof(CloudLook)))
            for (byte amount = 0; amount < 3; amount++)
                if (new CloudSky(look, amount).Shade is { Cover: > 0f } shade && !sheets.ContainsKey(shade))
                    Pixels(shade);
    }

    internal static void Draw(Map map)
    {
        if (!AtmosphereColonies.Controls(map, out WeatherSource? source))
            return;
        WeatherMoment now = source.At(GenTicks.TicksAbs);
        int tick = GenTicks.TicksGame, step = lastTick < 0 ? 0 : Mathf.Clamp(tick - lastTick, 0, 250);
        lastTick = tick;
        // In still air clouds creep on the way they last went.
        if (float.IsFinite(now.WindFrom))
            lastFrom = now.WindFrom;
        // A dry storm brings its own gusts, or its shadow would hang still in calm desert air.
        bool gusty = Test == null && source.SkyAt(GenTicks.TicksAbs) is var over && (over.From.IsDryStorm || over.To.IsDryStorm);
        var (east, north) = CloudPattern.Drift(gusty ? Mathf.Max(now.WindMs, DryStormMs) : now.WindMs, lastFrom);
        Vector2 moved = Moved + new Vector2(east, north) * step;
        Moved = new Vector2(Mathf.Repeat(moved.x, Around), Mathf.Repeat(moved.y, Around));

        float wanted = AtmosphereAuthority.IsYielding(map) ? 0f : 1f;
        shown = map.uniqueID == lastMap ? Mathf.MoveTowards(shown, wanted, step / FadeTicks) : wanted;
        lastMap = map.uniqueID;
        if (LocalWeatherMod.Settings is { ShowCloudShadows: false })
            return;
        // Gone by dusk, so nights stay readable.
        float day = shown * Mathf.Clamp01((map.skyManager.CurSkyGlow - .3f) / .3f);
        if (day <= .005f)
            return;
        if (Test is { } test)
        {
            Lay(map, test, day, 0);
            return;
        }
        SkyChange sky = source.SkyAt(GenTicks.TicksAbs);
        if (sky.From == sky.To)
        {
            Lay(map, sky.From.Shade, day, 0);
            return;
        }
        if (!sky.HasEdge)
        {
            Lay(map, sky.From.Shade, day * (1f - sky.Lit), 0);
            Lay(map, sky.To.Shade, day * sky.Lit, 1);
            return;
        }
        // The storm's own pattern and its gloom stop at an edge that crosses the map with the wind.
        PaintEdge(sky);
        CloudShade storm = (sky.Arriving ? sky.To : sky.From).Shade;
        Lay(map, (sky.Arriving ? sky.From : sky.To).Shade, day * (sky.Arriving ? 1f - sky.Lit : sky.Lit), 0);
        Lay(map, storm, day, 1, sky);
        float clear = Clearness(map.weatherManager);
        float gloom = 1f - Falling(Under(map, storm.Even), clear) / Falling(Under(map, sky.Even), clear);
        if (gloom > .005f)
        {
            edgeSheet!.color = new Color(0f, 0f, 0f, gloom * day);
            FitToMap(edgeSheet, map, sky);
            Lay(map, edgeSheet, 2);
        }
    }

    private static void Lay(Map map, in CloudShade shade, float strength, int order, SkyChange? toEdge = null)
    {
        float dark = shade.Dark * strength;
        if (dark <= .003f || shade.Cover <= 0f)
            return;
        Material sheet = Sheet(shade);
        sheet.color = new Color(0f, 0f, 0f, dark);
        sheet.mainTextureScale = Vector2.one * (FogCells / shade.Span);
        sheet.mainTextureOffset = new Vector2(Mathf.Repeat(-Moved.x / shade.Span, 1f), Mathf.Repeat(-Moved.y / shade.Span, 1f));
        if (toEdge is { } sky)
            FitToMap(sheet, map, sky);
        else
            sheet.SetTexture(SecondTexture, Texture2D.whiteTexture);
        Lay(map, sheet, order);
    }

    private static void Lay(Map map, Material sheet, int order) => SkyOverlay.DrawWorldOverlay(map, sheet,
        AltitudeLayer.Weather.AltitudeFor() - .01f - .001f * order, LayerMask.NameToLayer("GravshipExclude"));

    private static void FitToMap(Material sheet, Map map, in SkyChange sky)
    {
        var (east, north) = sky.Slide;
        sheet.SetTexture(SecondTexture, edge);
        sheet.SetTextureScale(SecondTexture, new Vector2(FogCells / (map.Size.x * EdgeWidth), FogCells / (map.Size.z * EdgeWidth)));
        sheet.SetTextureOffset(SecondTexture, new Vector2(.5f + east / EdgeWidth, .5f + north / EdgeWidth));
    }

    /// <summary>Paints the edge through the middle, once for each storm. After that the picture only slides.</summary>
    private static void PaintEdge(in SkyChange sky)
    {
        if (edge == null)
        {
            edge = new Texture2D(EdgeSize, EdgeSize, TextureFormat.RGBA32, false)
                { name = "LocalWeather_StormEdge", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            painted = default;
        }
        if (edgeSheet == null)
            edgeSheet = NewSheet(Texture2D.whiteTexture);
        var (east, north, _) = sky.Edge;
        if (painted == (east, north))
            return;
        var pixels = new Color32[EdgeSize * EdgeSize];
        for (int y = 0; y < EdgeSize; y++)
            for (int x = 0; x < EdgeSize; x++)
            {
                float across = ((x + .5f) / EdgeSize - .5f) * EdgeWidth, up = ((y + .5f) / EdgeSize - .5f) * EdgeWidth;
                byte a = (byte)(255f * SkyChange.Soft(.5f + east * across + north * up) + .5f);
                pixels[y * EdgeSize + x] = new Color32(a, a, a, a);
            }
        edge.SetPixels32(pixels);
        edge.Apply(false);
        painted = (east, north);
    }

    private static byte[] Pixels(CloudShade shade) => pictures.GetOrAdd(shade, static s =>
    {
        float[] depth = CloudPattern.Picture(CloudPattern.Field(s.Rolls), s);
        return System.Array.ConvertAll(depth, static d => (byte)(255f * d + .5f));
    });

    private static Material Sheet(in CloudShade shade)
    {
        if (sheets.TryGetValue(shade, out Material? known) && known != null && known.mainTexture != null)
            return known;
        Texture2D picture = new(CloudPattern.Size, CloudPattern.Size, TextureFormat.RGBA32, false)
            { name = "LocalWeather_CloudShadow", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        picture.SetPixels32(System.Array.ConvertAll(Pixels(shade), static a => new Color32(a, a, a, a)));
        picture.Apply(false);
        pictures.TryRemove(shade, out _);
        return sheets[shade] = NewSheet(picture);
    }

    internal static Material NewSheet(Texture2D picture)
    {
        Material sheet = new(MatLoader.LoadMat("Weather/FogOverlayWorld")) { mainTexture = picture };
        sheet.SetTexture(SecondTexture, Texture2D.whiteTexture);
        // Fog is tuned to be faint. Shadows need their full strength.
        sheet.SetColor(Tuning, Color.white);
        sheet.SetFloat(Strength, 1f);
        return sheet;
    }

    /// <summary>1 under the game's clear sky, 0 under its rain or snow, and between while one turns into the other.</summary>
    private static float Clearness(WeatherManager weather)
    {
        float now = weather.curWeather == WeatherDefOf.Clear ? 1f : 0f, before = weather.lastWeather == WeatherDefOf.Clear ? 1f : 0f;
        return Mathf.Lerp(before, now, weather.TransitionLerpFactor);
    }

    /// <summary>The light our colours leave. The game's rain and snow skies are already grey.</summary>
    private static float Falling(float even, float clear) => Mathf.Lerp(Mathf.Min(1f, even / .8f), even, clear);

    /// <summary>A storm's own colours already darken the sky, so the cloud's evenness gives way to them.</summary>
    internal static float Under(Map map, float even) =>
        Mathf.Lerp(even, 1f, StormPresentationState.CurrentVisual(map).Tint.BlendWeight / .85f);

    /// <summary>Changes the sky's colours. Glow stays the game's.</summary>
    internal static void Light(float even, float flat, bool clear, ref SkyTarget sky)
    {
        // Nights are already dark.
        float k = Mathf.Lerp(1f, Falling(even, clear ? 1f : 0f), Mathf.Clamp01(sky.glow / .6f));
        Color light = sky.colors.sky, shadow = sky.colors.shadow;
        sky.colors.sky = new Color(light.r * k, light.g * k, light.b * Mathf.Lerp(1f, k, .85f), light.a);
        if (!clear)
            return;
        sky.colors.saturation *= Mathf.Lerp(1f, .78f, flat);
        Color soft = Color.Lerp(shadow, new Color(.97f, .97f, .97f), flat);
        sky.colors.shadow = new Color(soft.r, soft.g, soft.b, shadow.a);
    }
}
