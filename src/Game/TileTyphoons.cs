using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Planetsmith;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather;

/// <summary>Trial only. Queries need no loaded map, game RNG, letters or saved references.</summary>
internal static class TileTyphoons
{
    private static readonly ConditionalWeakTable<World, Calendar> Calendars = new();

    internal static List<TyphoonPass> Between(PlanetTile tile, long from, long to)
    {
        List<TyphoonPass> result = [];
        if (to <= from || !TileStormReader.TryRead(tile, out var inputs, out _) ||
            !TileClimateReader.TryGetRootSurface(tile, out var world, out var surface)) return result;
        if (!Calendars.TryGetValue(world, out var calendar) || !calendar.Current)
        {
            calendar = new Calendar(surface);
            Calendars.AddOrUpdate(world, calendar);
        }
        double lon = surface.LongLatOf(tile).x;
        // Yesterday's track may still be crossing, and tomorrow's warning may already be visible.
        for (long year = FloorDiv(from - 2 * Day, TyphoonSchedule.Year);
            year <= FloorDiv(to + 12 * Hour, TyphoonSchedule.Year); year++)
            foreach (var track in calendar.Tracks(world.info.Seed, year))
                if (track.Project(lon, inputs.Belt, inputs.Inland) is { } p &&
                    p.Warning < to && p.Departure > from) result.Add(p);
        result.Sort(static (a, b) => a.Arrival != b.Arrival ? a.Arrival.CompareTo(b.Arrival) : a.Id.CompareTo(b.Id));
        return result;
    }

    internal static TyphoonOutlook Outlook(PlanetTile tile, long tick) =>
        TyphoonSchedule.Outlook(Reaching(tile, tick, tick + 1), tick);

    /// <summary>
    /// The dated list without storms that arrive in the first 8 days after settling, when the game itself allows no
    /// thunderstorms (owner decision). The game saves that date. It starts again when the colony is moved, not when a gravship lands.
    /// </summary>
    internal static List<TyphoonPass> Reaching(PlanetTile tile, long from, long to)
    {
        var passes = Between(tile, from, to);
        long earliest = (long)GenTicks.TicksAbs - Find.TickManager.TicksSinceSettle + GraceDays * Day;
        passes.RemoveAll(p => p.Arrival < earliest);
        return passes;
    }

    private const int GraceDays = 8;

    private sealed record Source(int Tile, double Longitude, double Belt, float Winter, float Summer, double Distance);

    private sealed class Calendar
    {
        private readonly StormTrack track = PlanetsmithClimateCache.StormTrack;
        private readonly float[]? summer = PlanetsmithClimateCache.SummerMaximumTemperature;
        private readonly float[]? winter = PlanetsmithClimateCache.WinterMinimumTemperature;
        private readonly Source?[] sources = new Source[144];
        private readonly Dictionary<long, List<TyphoonTrack>> years = [];
        private readonly TyphoonSurface map;

        internal bool Current => ReferenceEquals(track, PlanetsmithClimateCache.StormTrack) &&
            ReferenceEquals(summer, PlanetsmithClimateCache.SummerMaximumTemperature) &&
            ReferenceEquals(winter, PlanetsmithClimateCache.WinterMinimumTemperature);

        internal Calendar(PlanetLayer surface)
        {
            // AverageTileSize is the distance between neighbouring centres on a sphere of the layer's radius.
            map = new(surface.AverageTileSize / surface.Radius * 180 / Math.PI);
            if (summer == null || winter == null) return;
            var saved = TileWindFactor.SavedTrack(track);
            map.SetBelts(south: false, saved.North);
            map.SetBelts(south: true, saved.South);
            // Nearest warm ocean to each 10 by 6 degree cell centre. Ascending ID breaks ties.
            for (int i = 0; i < surface.TilesCount && i < summer.Length && i < winter.Length; i++)
            {
                bool ocean = surface.Tiles[i].PrimaryBiome == BiomeDefOf.Ocean;
                if (!ocean && surface.Tiles[i].WaterCovered) continue;
                var ll = surface.LongLatOf(new PlanetTile(i));
                double belt = saved.BeltLatitude(ll), lat = Math.Abs(belt);
                if (!ocean)
                {
                    map.AddLand(ll.x, belt);
                    continue;
                }
                float hi = RegionalWind.QuantizeHalf(summer[i]), lo = RegionalWind.QuantizeHalf(winter[i]);
                map.AddOcean(ll.x, belt, lo, hi);
                if (!(hi is >= (float)TyphoonSchedule.WarmSea and < 999 && lo > -999 && lo <= hi) ||
                    !(lat is >= 8 and < 20) || ll.y * belt <= 0) continue;
                double x = (ll.x + 540) % 360;
                int column = (int)(x / 10), row = lat < 14 ? 0 : 1;
                int region = (belt < 0 ? 72 : 0) + row * 36 + column;
                double dx = x - column * 10 - 5, dy = lat - row * 6 - 11;
                double distance = dx * dx + dy * dy;
                if (sources[region] is { } old && old.Distance <= distance) continue;
                sources[region] = new(i, ll.x, belt, lo, hi, distance);
            }
        }

        internal List<TyphoonTrack> Tracks(int seed, long year)
        {
            if (years.TryGetValue(year, out var tracks)) return tracks;
            tracks = [];
            for (int region = 0; region < sources.Length; region++)
            {
                if (sources[region] is not { } s) continue;
                PlanetTile tile = new(s.Tile);
                for (int d = 0; d < 60; d++)
                {
                    // Without seasons the phase is 0, so a warm sea can bring storms all year.
                    float phase = TileWindFactor.SummerPhaseAt(tile,
                        (d - TyphoonSchedule.SeaLagDays) * Day + Day / 2, out _);
                    if (TyphoonSchedule.Roll(seed, region, s.Tile, s.Longitude, s.Belt, year * 60 + d, phase,
                        TyphoonSchedule.SeaAt(s.Winter, s.Summer, phase), map) is { } storm) tracks.Add(storm);
                }
            }
            if (years.Count >= 32) years.Clear();
            years.Add(year, tracks);
            return tracks;
        }
    }
}
