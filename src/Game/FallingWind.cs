// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Turns the game's rain and snow to the wind on the ground at the colony on screen. The whole sheet is turned, so the streaks
/// and their movement always agree. Only draws, and gives the game's own look back when the game has the weather.
/// </summary>
internal static class FallingWind
{
    // The game moves its rain 14 degrees to the left, but the streaks in its picture lean 9.5. Ours moves along its streaks.
    private const float Streaks = -9.5f;
    private const float DegreesPerFrame = 1f, ReturnPerFrame = .02f;

    private static readonly int RenderLayer = LayerMask.NameToLayer("GravshipExclude");
    private static int lastMap = -1, lastFrame = -1;
    private static float rain, snow, rainSpeed = 1f, snowSpeed = 1f, share;

    /// <summary>What was last drawn, for tests: degrees from straight down, positive to the east, and the share that is ours.</summary>
    internal static (float Rain, float Snow, float Share) Shown => (rain, snow, share);

    private static bool Ours(object overlay) => overlay.GetType() is var type &&
        (type == typeof(WeatherOverlay_Rain) || type == typeof(WeatherOverlay_SnowGentle) || type == typeof(WeatherOverlay_SnowHard));

    private static void Follow(Map map, WeatherSource source)
    {
        if (Time.frameCount == lastFrame && map.uniqueID == lastMap)
            return;
        WeatherMoment now = source.At(GenTicks.TicksAbs);
        float wanted = AtmosphereAuthority.IsYielding(map) ? 0f : 1f;
        var (r, rs) = FallingLean.At(false, now.LocalMs, now.LocalFrom);
        var (s, ss) = FallingLean.At(true, now.LocalMs, now.LocalFrom);
        if (map.uniqueID != lastMap)
            (rain, snow, share) = (r, s, wanted);
        else
            (rain, snow, share) = (Mathf.MoveTowards(rain, r, DegreesPerFrame), Mathf.MoveTowards(snow, s, DegreesPerFrame),
                Mathf.MoveTowards(share, wanted, ReturnPerFrame));
        (rainSpeed, snowSpeed, lastMap, lastFrame) = (rs, ss, map.uniqueID, Time.frameCount);
    }

    /// <summary>Returns true when the game should draw the overlay itself.</summary>
    internal static bool Draw(WeatherOverlayDualPanner overlay, Map map, Vector2 falls)
    {
        if (!Ours(overlay) || overlay.worldOverlayMat == null || !AtmosphereColonies.Controls(map, out WeatherSource? source))
            return true;
        Follow(map, source);
        if (share <= 0f)
            return true;
        // The picture leans by itself, and flakes have no lean but the way the game moves them.
        float turn = share * (overlay is WeatherOverlay_Rain ? rain - Streaks : snow - Mathf.Atan2(falls.x, -falls.y) * Mathf.Rad2Deg);
        Graphics.DrawMesh(MeshPool.wholeMapPlane, map.Center.ToVector3Shifted().WithY(AltitudeLayer.Weather.AltitudeFor()),
            Quaternion.AngleAxis(-turn, Vector3.up), overlay.worldOverlayMat, RenderLayer);
        if (overlay.screenOverlayMat != null)
            SkyOverlay.DrawScreenOverlay(overlay.screenOverlayMat, RenderLayer);
        return false;
    }

    /// <summary>
    /// How fast the overlay should move this tick, or null to leave it still. Colonies share one picture, so only the one on
    /// screen may move it.
    /// </summary>
    internal static float? Speed(WeatherOverlayDualPanner overlay, Map map)
    {
        if (!Ours(overlay) || Find.CurrentMap is not { } shown || !AtmosphereColonies.Controls(shown, out _))
            return 1f;
        if (map != shown)
            return null;
        return Mathf.Lerp(1f, overlay is WeatherOverlay_Rain ? rainSpeed : snowSpeed, share);
    }

    /// <summary>The way our rain moves within its picture. The two layers part slightly, as the game's do.</summary>
    internal static void Along(WeatherOverlayDualPanner overlay, ref Vector2 first, ref Vector2 second)
    {
        if (overlay is not WeatherOverlay_Rain || share <= 0f || !Ours(overlay) || !AtmosphereColonies.Controls(Find.CurrentMap, out _))
            return;
        static Vector2 At(float degrees) => new(Mathf.Sin(degrees * Mathf.Deg2Rad), -Mathf.Cos(degrees * Mathf.Deg2Rad));
        (first, second) = (Vector2.Lerp(first, At(Streaks - .25f), share), Vector2.Lerp(second, At(Streaks + .25f), share));
    }
}
