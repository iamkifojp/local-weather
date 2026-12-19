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

/// <summary>Both alerts use the colony calendar, independently of Weather tab access and map stripes.</summary>
internal static class TyphoonNotice
{
    private const int HintLead = 36 * Hour;
    private static readonly ConditionalWeakTable<Map, Calendar> Calendars = new();

    private sealed class Calendar
    {
        internal PlanetTile Tile;
        internal long DayStart = long.MinValue, Grace;
        internal bool Coast;
        internal List<TyphoonPass> Passes = [];
    }

    internal static (TyphoonPass? Warning, TyphoonSigns Signs) Read(Map map)
    {
        if (!ScheduledWeather.IsActive || !ScheduledWeather.TyphoonTrial || map.Disposed ||
            !map.IsPlayerHome || map.IsPocketMap || !map.Tile.Layer.IsRootSurface)
            return default;

        int now = GenTicks.TicksAbs;
        long start = FloorDiv(now, Day) * Day;
        long grace = TileTyphoons.GraceKey;
        var dates = Calendars.GetOrCreateValue(map);
        if (dates.DayStart != start || dates.Tile != map.Tile || dates.Grace != grace)
        {
            dates.Tile = map.Tile;
            dates.DayStart = start;
            dates.Grace = grace;
            dates.Coast = BesideOcean(map.Tile);
            dates.Passes = StormStagePatch.HasOtherOwner() ? [] :
                TileTyphoons.Reaching(map.Tile, start, start + Day + HintLead);
        }

        var outlook = TyphoonSchedule.Outlook(dates.Passes, now);
        if (outlook.Next is { } next) return (next, TyphoonSigns.None);
        if (outlook.Current != null) return default;
        foreach (var p in dates.Passes)
            if (now >= p.Formed && now >= p.Arrival - HintLead && now < p.Warning)
                return (null, VisibleSigns(map, dates.Coast, now));
        return default;
    }

    private static bool BesideOcean(PlanetTile tile)
    {
        var surface = Find.WorldGrid.Surface;
        for (int i = 0; i < surface.GetTileNeighborCount(tile); i++)
            if (surface.GetTileNeighbor(tile, i).Tile.PrimaryBiome == BiomeDefOf.Ocean) return true;
        return false;
    }

    internal static TyphoonSigns VisibleSigns(Map map, bool coast, int now)
    {
        var result = coast ? TyphoonSigns.Swells : TyphoonSigns.None;
        var weather = map.weatherManager;
        if (weather.RainRate > 0f || weather.SnowRate > 0f || ObscuresSky(weather.curWeather) ||
            weather.TransitionLerpFactor < 1f && ObscuresSky(weather.lastWeather))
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

    private static bool ObscuresSky(WeatherDef weather) =>
        weather.defName is "Fog" or "BlindFog" or "UnnaturalFog" or "Overcast" or "Sandstorm" or "GrayPall" ||
        weather.overlayClasses.Contains(typeof(WeatherOverlay_Fog));
}
