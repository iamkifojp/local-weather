// SPDX-License-Identifier: GPL-3.0-or-later

using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// A winter storm's early signs. Only the red sunrise colours the colony map. High streaks and the ring round the sun or moon show in
/// the sky panel. Draws only, and saves nothing.
/// </summary>
internal static class WinterSky
{
    /// <summary>Fixed signs for judging the looks, or null.</summary>
    internal static WinterSigns? Test;

    internal static WinterSigns Signs(Map map) => Test ?? WinterNotice.Signs(map);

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
