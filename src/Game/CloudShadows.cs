// SPDX-License-Identifier: GPL-3.0-or-later

using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Cloud shadows moving over the colony on screen. They are one large sheet under the game's lighting, drawn like its own
/// fog so that rooms stay out of it. Only a test sky draws until 4D-2 connects the live weather.
/// </summary>
internal static class CloudShadows
{
    // At scale 1 the game's fog shader repeats a picture every 8 cells.
    private const float FogCells = 8f;

    private static readonly int SecondTexture = Shader.PropertyToID("_MainTex2");
    private static readonly int Tuning = Shader.PropertyToID("_TuningColor");
    private static readonly int Strength = Shader.PropertyToID("_ColorScale");

    private static readonly float[]?[] fields = new float[2][];
    private static Texture2D? picture;
    private static Material? masked;
    private static CloudShade painted;
    private static int lastTick = -1;

    /// <summary>A fixed sky for judging the looks, or null.</summary>
    internal static CloudShade? Test;

    /// <summary>How far the pattern has moved, in cells east and north.</summary>
    internal static Vector2 Moved { get; private set; }

    internal static void Draw(Map map)
    {
        if (Test is not { } shade || !AtmosphereColonies.Controls(map, out WeatherSource? source))
            return;
        WeatherMoment now = source.At(GenTicks.TicksAbs);
        int tick = GenTicks.TicksGame, step = lastTick < 0 ? 0 : Mathf.Clamp(tick - lastTick, 0, 250);
        lastTick = tick;
        var (east, north) = CloudPattern.Drift(now.WindMs, now.WindFrom);
        Moved += new Vector2(east, north) * step;

        // Gone by dusk, so nights stay readable.
        float dark = shade.Dark * Mathf.Clamp01((map.skyManager.CurSkyGlow - .3f) / .3f);
        if (dark <= .005f || shade.Cover <= 0f)
            return;
        Material sheet = Sheet(shade);
        sheet.color = new Color(0f, 0f, 0f, dark);
        sheet.mainTextureScale = Vector2.one * (FogCells / shade.Span);
        sheet.mainTextureOffset = new Vector2(Mathf.Repeat(-Moved.x / shade.Span, 1f), Mathf.Repeat(-Moved.y / shade.Span, 1f));
        SkyOverlay.DrawWorldOverlay(map, sheet, AltitudeLayer.Weather.AltitudeFor() - .01f, LayerMask.NameToLayer("GravshipExclude"));
    }

    private static Material Sheet(in CloudShade shade)
    {
        if (picture == null)
        {
            picture = new Texture2D(CloudPattern.Size, CloudPattern.Size, TextureFormat.RGBA32, false)
                { name = "LocalWeather_CloudShadow", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            painted = default;
        }
        if (painted != shade)
        {
            float[] field = fields[shade.Rolls ? 1 : 0] ??= CloudPattern.Field(shade.Rolls);
            float[] depth = CloudPattern.Picture(field, shade);
            var pixels = new Color32[depth.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte a = (byte)Mathf.RoundToInt(255f * depth[i]);
                pixels[i] = new Color32(a, a, a, a);
            }
            picture.SetPixels32(pixels);
            picture.Apply(false);
            painted = shade;
        }
        if (masked == null)
        {
            masked = new Material(MatLoader.LoadMat("Weather/FogOverlayWorld")) { mainTexture = picture };
            masked.SetTexture(SecondTexture, Texture2D.whiteTexture);
            // Fog is tuned to be faint. Shadows need their full strength.
            masked.SetColor(Tuning, Color.white);
            masked.SetFloat(Strength, 1f);
        }
        return masked;
    }

    /// <summary>Changes the sky's colours for a test sky. Glow stays the game's.</summary>
    internal static void Light(in CloudShade shade, bool clear, ref SkyTarget sky)
    {
        // Nights are already dark, and the game's rain and snow skies are already grey.
        float k = Mathf.Lerp(1f, clear ? shade.Even : Mathf.Min(1f, shade.Even / .8f), Mathf.Clamp01(sky.glow / .6f));
        Color light = sky.colors.sky, shadow = sky.colors.shadow;
        sky.colors.sky = new Color(light.r * k, light.g * k, light.b * Mathf.Lerp(1f, k, .85f), light.a);
        if (!clear)
            return;
        sky.colors.saturation *= Mathf.Lerp(1f, .78f, shade.Flat);
        Color soft = Color.Lerp(shadow, new Color(.97f, .97f, .97f), shade.Flat);
        sky.colors.shadow = new Color(soft.r, soft.g, soft.b, shadow.a);
    }
}
