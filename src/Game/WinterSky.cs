// SPDX-License-Identifier: GPL-3.0-or-later

using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Draws a winter storm's early signs over the colony on screen: faint cirrus streaks racing one way, and a red sunrise. The ring
/// round the sun or moon shows only in the sky panel. Draws only, and saves nothing.
/// </summary>
internal static class WinterSky
{
    // How many cells one picture of streaks covers, and how strong they are at most.
    private const float Span = 150f, StreakAlpha = .30f;
    // The game's fog shader repeats a picture every 8 cells at scale 1.
    private const float FogCells = 8f;

    private static Material? streaks;
    private static float moved;
    private static int lastTick = -1;

    /// <summary>Fixed signs and an upper wind for judging the looks, or null.</summary>
    internal static (WinterSigns Signs, float From)? Test;

    internal static WinterSigns Signs(Map map) => Test?.Signs ?? WinterNotice.Signs(map);

    internal static void Draw(Map map)
    {
        int tick = GenTicks.TicksGame, step = lastTick < 0 ? 0 : Mathf.Clamp(tick - lastTick, 0, 250);
        lastTick = tick;
        if (!StormPresentationState.VisualTrialEnabled || !AtmosphereColonies.Controls(map, out WeatherSource? source))
            return;
        WinterSigns signs = Signs(map);
        float day = Mathf.Clamp01((map.skyManager.CurSkyGlow - .3f) / .3f);
        if (signs.Streaks * day > .01f)
        {
            WeatherMoment now = source.HourAt(GenTicks.TicksAbs);
            // Much faster than any low cloud, yet slow enough to follow.
            moved = Mathf.Repeat(moved + step * Mathf.Clamp(now.HighMs, 15f, 60f) / 170f, Span);
            Streaks(map, StreakAlpha * signs.Streaks * day, Test?.From ?? now.HighFrom);
        }
    }

    private static void Streaks(Map map, float alpha, float from)
    {
        if (!float.IsFinite(from))
            from = 270f;
        if (streaks == null)
        {
            Texture2D picture = new(CirrusPattern.Size, CirrusPattern.Size, TextureFormat.RGBA32, true)
                { name = "LocalWeather_Cirrus", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            picture.SetPixels32(System.Array.ConvertAll(CirrusPattern.Streaks(), static v => new Color32(255, 255, 255, (byte)(255f * v + .5f))));
            picture.Apply(true);
            streaks = CloudShadows.NewSheet(picture);
        }
        streaks.color = new Color(1f, 1f, 1f, alpha);
        streaks.mainTextureScale = Vector2.one * (FogCells / Span);
        // The sheet is turned so that its own north points downwind. Then it only has to slide along itself.
        streaks.mainTextureOffset = new Vector2(0f, -moved / Span);
        Graphics.DrawMesh(MeshPool.wholeMapPlane, map.Center.ToVector3Shifted().WithY(AltitudeLayer.Weather.AltitudeFor() - .005f),
            Quaternion.AngleAxis(from + 180f, Vector3.up), streaks, LayerMask.NameToLayer("GravshipExclude"));
    }

    /// <summary>The sky's colours at a red sunrise. Glow stays the game's.</summary>
    internal static void Colour(Map map, ref SkyTarget sky)
    {
        WinterSigns signs = Signs(map);
        if (signs.Sunrise > 0f)
        {
            // Lighter than a typhoon's sunset, because the game's own dawn is already dark and warm.
            sky.colors.sky = Blend(sky.colors.sky, new Color(1f, .42f, .36f), .34f * signs.Sunrise);
            sky.colors.shadow = Blend(sky.colors.shadow, new Color(.69f, .34f, .38f), .25f * signs.Sunrise);
        }
    }

    private static Color Blend(Color from, Color to, float t) => Color.Lerp(from, to, t) with { a = from.a };
}
