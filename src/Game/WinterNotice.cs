// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Runtime.CompilerServices;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather;

/// <summary>How much of each early sign shows, from 0 to 1.</summary>
/// <param name="Streaks">High cirrus streaks. Shown only by the sky panel's cirrus, and never named in an alert.</param>
/// <param name="Ring">A ring round the sun or moon. Shown by the sky panel's cirrostratus, never over the map.</param>
/// <param name="Sunrise">A red sunrise. A typhoon's is a red sunset.</param>
internal readonly record struct WinterSigns(float Streaks, float Ring, float Sunrise)
{
    /// <summary>Fainter than this, a sign cannot be made out yet.</summary>
    internal const float Seen = .3f;
}

/// <summary>What a colony is told of the next winter storm, for the alerts, the sky and the Weather tab.</summary>
internal static class WinterNotice
{
    private sealed class Watch
    {
        internal readonly WinterApproach.Cache Approach = new(Hour / 10);
        internal PlanetTile Tile = PlanetTile.Invalid;
        internal HourKind Worst;
        internal ulong Judged;
        internal int Dawn = -Day;
        internal int SkyTick = -1;
        internal WinterSigns Signs;
    }

    private static readonly ConditionalWeakTable<Map, Watch> Watches = new();

    /// <summary>The storm to warn of now, and the worst weather it brings.</summary>
    internal static (WinterApproach Storm, HourKind Worst)? Warning(Map map)
    {
        if (Next(map, out WeatherSource? source, out Watch? watch) is not { } storm || GenTicks.TicksAbs < storm.Warning)
            return null;
        if (watch!.Judged != storm.Passage.Id)
            (watch.Judged, watch.Worst) = (storm.Passage.Id, Worst(map.Tile, source!, storm));
        return (storm, watch.Worst);
    }

    /// <summary>The worst hour between a storm's arrival and its end, as far as is known.</summary>
    internal static HourKind Worst(PlanetTile tile, WeatherSource source, in WinterApproach storm)
    {
        float? same = tile.Tile.PrimaryBiome.constantOutdoorTemperature;
        // A new colony's heavy snow is softened, so it is not told of a blizzard it will not get.
        float settled = Current.ProgramState == ProgramState.Playing ? GenDate.DaysPassedSinceSettle - GenTicks.TicksAbs / (float)Day : float.PositiveInfinity;
        HourKind worst = HourKind.Dry;
        for (long tick = storm.Arrival; tick <= storm.Passage.LastHour * Hour && source.Covers(tick); tick += Hour)
        {
            WeatherMoment m = source.HourAt(tick);
            if (m.Winter?.Id != storm.Passage.Id)
                continue;
            float celsius = same ?? GenTemperature.GetTemperatureFromSeasonAtTile((int)tick, tile) + m.AnomalyC;
            HourKind kind = SiteClimate.Kind(m, source.Place, celsius, early: settled + tick / (float)Day < 8f, sand: false);
            if (kind > worst)
                worst = kind;
        }
        return worst;
    }

    /// <summary>The signs in the sky now. Safe to ask every frame.</summary>
    internal static WinterSigns Signs(Map map)
    {
        if (Next(map, out WeatherSource? source, out Watch? watch) is not { } storm)
            return default;
        int now = GenTicks.TicksAbs;
        if (watch!.SkyTick == now)
            return watch.Signs;
        watch.SkyTick = now;
        watch.Signs = default;
        if (now < storm.Signs || now >= storm.Warning || !TyphoonNotice.SkyIsOpen(map))
            return default;
        WeatherMoment sky = source!.At(now);
        if (sky.InTyphoon || sky.Falling != FallingKind.None)
            return default;
        // Thick low cloud hides the high cloud that all three signs are made of or shine through.
        float open = Mathf.Clamp01((.6f - sky.Low) / .2f);
        float ring = WinterApproach.Fade(now, storm.Rings, storm.Warning) * open * Mathf.Clamp01((sky.High - .32f) / .06f);
        // Streaks are thin cirrus. A full veil hides them behind its own milky light.
        float streaks = WinterApproach.Fade(now, storm.Signs, storm.Rings) * open * Mathf.Clamp01((sky.High - .08f) / .08f);
        float sunrise = CloudTypes.Middle(sky) == CloudType.Altostratus ? 0f
            : WinterApproach.Fade(now, storm.Rings, storm.Warning) * open * Redness(map, now, ref watch.Dawn);
        return watch.Signs = new(streaks, ring, sunrise);
    }

    // Fades in for half an hour before the sun is up and out again after.
    private static float Redness(Map map, int now, ref int dawn)
    {
        if (Math.Abs((long)now - dawn) > Hour / 2)
        {
            if (TyphoonNotice.Daytime(map, now - Hour / 2) || !TyphoonNotice.Daytime(map, now + Hour / 2))
                return 0f;
            dawn = TyphoonNotice.FindCrossing(map, now, rising: true);
        }
        float t = Math.Clamp((Hour / 2 - Math.Abs(now - dawn)) / (Hour / 2f), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static WinterApproach? Next(Map map, out WeatherSource? source, out Watch? watch)
    {
        watch = null;
        if (!AtmosphereColonies.Controls(map, out source) || !ScheduledWeather.LiveStorms || !map.IsPlayerHome ||
            AtmosphereAuthority.Read(map).Reason == AuthorityReason.ExternalWeatherMod)
            return null;
        int now = GenTicks.TicksAbs;
        watch = Watches.GetOrCreateValue(map);
        if (watch.Tile != map.Tile)
        {
            Watches.Remove(map);
            watch = Watches.GetOrCreateValue(map);
            watch.Tile = map.Tile;
        }
        watch.Approach.Refresh(source, now);
        return watch.Approach.Value is { } storm && now < storm.Arrival ? storm : null;
    }
}
