// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using RimWorld.Planet;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather;

[Flags]
internal enum TyphoonSigns { None = 0, Swells = 1, Cirrus = 2, Sunset = 4 }

/// <summary>Both alerts use the colony calendar, independently of Weather tab access and map overlays.</summary>
internal static class TyphoonNotice
{
    private const int HintLead = 36 * Hour;
    private static readonly ConditionalWeakTable<Map, Calendar> Calendars = new();

    private sealed class Calendar
    {
        internal PlanetTile Tile;
        internal long DayStart = long.MinValue, Grace;
        internal bool Coast;
        internal int Dusk = -Day;
        internal List<TyphoonPass> Passes = [];
        internal List<(ulong Id, long Departure, long Lost)>? Contacts;
    }

    // The new weather's storms, as 1.1 passes so that the alerts and the sunset are the same for both.
    private sealed class Watch
    {
        internal TyphoonApproach.Cache Approach = new(Hour / 10);
        internal TyphoonPass? Next;
        internal PlanetTile Tile = PlanetTile.Invalid;
        internal bool Coast;
        internal int Dusk = -Day;
    }

    private static readonly ConditionalWeakTable<Map, Watch> Watches = new();

    private static (TyphoonPass? Warning, TyphoonSigns Signs) ReadLive(Map map, WeatherSource source, out float weight)
    {
        weight = 0f;
        if (!ScheduledWeather.LiveTyphoons || !map.IsPlayerHome ||
            AtmosphereAuthority.Read(map).Reason == AuthorityReason.ExternalWeatherMod)
            return default;
        int now = GenTicks.TicksAbs;
        var watch = Watches.GetOrCreateValue(map);
        if (watch.Tile != map.Tile)
            (watch.Tile, watch.Coast, watch.Approach) = (map.Tile, BesideOcean(map.Tile), new TyphoonApproach.Cache(Hour / 10));
        if (watch.Approach.Refresh(source, now))
        {
            watch.Next = watch.Approach.Value is { } a
                ? new TyphoonPass(a.Passage.Id, 0, a.Arrival, a.Strong ? 1f : 0f, a.HasEye(source), a.Passage.Formed) : null;
        }
        if (watch.Next is not { } pass || now >= pass.Arrival)
            return default;
        if (now >= pass.Warning)
            return (pass, TyphoonSigns.None);
        WeatherMoment sky = source.HourAt(now);
        if (sky.InTyphoon)
            return default;
        // Owner decision, 30 December 2026: high cloud is only a hint, because ordinary weather and typhoons that pass by bring it
        // too. The Sky HUD shows it. Naming it here, where only real arrivals count, would give the storm away.
        var signs = VisibleSigns(map, watch.Coast, now) & ~TyphoonSigns.Cirrus;
        if (sky.Low >= .6f || CloudTypes.Middle(sky) == CloudType.Altostratus)
            signs &= ~TyphoonSigns.Sunset;
        if ((signs & TyphoonSigns.Sunset) != 0)
            weight = Redness(map, pass, now, ref watch.Dusk);
        return (null, signs);
    }

    internal static (TyphoonPass? Warning, TyphoonSigns Signs) Read(Map map) => Read(map, out _);

    internal static float SunsetWeight(Map map)
    {
        Read(map, out float weight);
        return weight;
    }

    // The map and the critical alert must agree even between half-hour map updates.
    internal static void AddTracked(Map map, Dictionary<ulong, long> visible)
    {
        var outlook = Outlook(map, out var dates);
        if (dates == null) return;
        // Cache the same end tick for both the forecast and the outgoing contact.
        if (dates.Contacts == null)
        {
            dates.Contacts = [];
            long created = (long)GenTicks.TicksAbs - GenTicks.TicksGame + map.generationTick;
            foreach (var p in dates.Passes)
            {
                if (p.Departure <= created || p.Warning >= dates.DayStart + Day) continue;
                long lost = TileTyphoons.TrackUntil(map.Tile, p);
                if (lost > dates.DayStart) dates.Contacts.Add((p.Id, p.Departure, lost));
            }
        }
        int now = GenTicks.TicksAbs;
        foreach (var contact in dates.Contacts)
        {
            if (now >= contact.Lost || (now < contact.Departure &&
                outlook.Next?.Id != contact.Id && outlook.Current?.Id != contact.Id)) continue;
            // A second colony can keep observing, but only once it has its own contact.
            if (!visible.TryGetValue(contact.Id, out long until) || contact.Lost > until)
                visible[contact.Id] = contact.Lost;
        }
    }

    private static TyphoonOutlook Outlook(Map map, out Calendar? dates)
    {
        dates = null;
        if (!ScheduledWeather.IsActive || !ScheduledWeather.TyphoonTrial || map.Disposed ||
            !map.IsPlayerHome || map.IsPocketMap || !map.Tile.Layer.IsRootSurface)
            return default;

        int now = GenTicks.TicksAbs;
        long start = FloorDiv(now, Day) * Day;
        long grace = TileTyphoons.GraceKey;
        dates = Calendars.GetOrCreateValue(map);
        if (dates.DayStart != start || dates.Tile != map.Tile || dates.Grace != grace)
        {
            dates.Dusk = -Day;
            dates.Tile = map.Tile;
            dates.DayStart = start;
            dates.Grace = grace;
            dates.Coast = BesideOcean(map.Tile);
            dates.Contacts = null;
            dates.Passes = StormStagePatch.HasOtherOwner() ? [] :
                TileTyphoons.Reaching(map.Tile, start - TyphoonTrack.Days * Day, start + Day + HintLead);
        }

        return TyphoonSchedule.Outlook(dates.Passes, now);
    }

    private static (TyphoonPass? Warning, TyphoonSigns Signs) Read(Map map, out float weight)
    {
        if (AtmosphereColonies.Controls(map, out var source))
            return ReadLive(map, source, out weight);
        weight = 0f;
        var outlook = Outlook(map, out var dates);
        if (dates == null || dates.Passes.Count == 0) return default;
        int now = GenTicks.TicksAbs;
        if (outlook.Next is { } next) return (next, TyphoonSigns.None);
        if (outlook.Current != null) return default;
        foreach (var p in dates.Passes)
            if (now >= p.Formed && now >= p.Arrival - HintLead && now < p.Warning)
            {
                var signs = VisibleSigns(map, dates.Coast, now);
                if ((signs & TyphoonSigns.Sunset) != 0)
                    weight = Redness(map, p, now, ref dates.Dusk);
                return (null, signs);
            }
        return default;
    }

    private static float Redness(Map map, in TyphoonPass p, int now, ref int dusk)
    {
        // The sign already brackets dusk. Locate the crossing once, then fade
        // on both sides, shortening the fade if the hint itself starts or ends.
        if (Math.Abs((long)now - dusk) > Hour / 2)
            dusk = FindCrossing(map, now, rising: false);
        long edge = Math.Min(now - Math.Max(p.Formed, p.Arrival - HintLead), p.Warning - now);
        float t = Math.Clamp(Math.Min(edge, Hour / 2 - Math.Abs(now - dusk)) / (Hour / 2f), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    internal static bool Daytime(Map map, int tick) => GenCelestial.IsDaytime(GenCelestial.CelestialSunGlow(map, tick));

    /// <summary>The first tick of night, or of day, in the hour around a moment that is known to hold one.</summary>
    internal static int FindCrossing(Map map, int now, bool rising)
    {
        int before = now - Hour / 2, after = now + Hour / 2;
        while (after - before > 1)
        {
            int mid = before + (after - before) / 2;
            if (Daytime(map, mid) != rising) before = mid;
            else after = mid;
        }
        return after;
    }

    private static bool BesideOcean(PlanetTile tile)
    {
        var surface = Find.WorldGrid.Surface;
        for (int i = 0; i < surface.GetTileNeighborCount(tile); i++)
            if (surface.GetTileNeighbor(tile, i).Tile.PrimaryBiome == BiomeDefOf.Ocean) return true;
        return false;
    }

    /// <summary>Whether nothing falls or hangs in the air between the colony and the clouds.</summary>
    internal static bool SkyIsOpen(Map map)
    {
        var weather = map.weatherManager;
        return !(weather.RainRate > 0f || weather.SnowRate > 0f || ObscuresSky(weather.curWeather) ||
            weather.TransitionLerpFactor < 1f && ObscuresSky(weather.lastWeather) || SkyDarkened(map));
    }

    internal static TyphoonSigns VisibleSigns(Map map, bool coast, int now)
    {
        var result = coast ? TyphoonSigns.Swells : TyphoonSigns.None;
        if (!SkyIsOpen(map))
            return result;

        // Bracket the game's daylight-to-dusk crossing at this latitude and season.
        // A polar day or night with no crossing has no sunset sign.
        if (GenCelestial.IsDaytime(GenCelestial.CelestialSunGlow(map, now - Hour / 2)) &&
            !GenCelestial.IsDaytime(GenCelestial.CelestialSunGlow(map, now + Hour / 2)))
            return result | TyphoonSigns.Sunset;
        if (GenCelestial.IsDaytime(GenCelestial.CelestialSunGlow(map, now)))
            result |= TyphoonSigns.Cirrus;
        return result;
    }

    private static bool SkyDarkened(Map map)
    {
        var manager = map.gameConditionManager;
        if (manager == null) return false;
        if (ModsConfig.AnomalyActive && manager.BrightnessChanging) return true;
        foreach (var condition in manager.ActiveConditions)
            if (condition.def == GameConditionDefOf.Eclipse ||
                condition.def.defName is "UnnaturalDarkness" or "DeathPall")
                return true;
        return false;
    }

    private static bool ObscuresSky(WeatherDef weather) =>
        weather.defName is "Fog" or "BlindFog" or "UnnaturalFog" or "Overcast" or "Sandstorm" or "GrayPall" ||
        weather.overlayClasses.Contains(typeof(WeatherOverlay_Fog));
}
