// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Planetsmith;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather;

/// <summary>How often typhoons reach a tile, and when, for the Weather tab.</summary>
internal enum TyphoonRisk { None, Rare, SummerAndAutumn, AnySeason }

/// <summary>The planet's dated typhoons. Queries need no loaded map, game RNG, letters or saved references.</summary>
internal static class TileTyphoons
{
    private static readonly ConditionalWeakTable<World, Calendar> Calendars = new();

    internal static List<TyphoonPass> Between(PlanetTile tile, long from, long to)
    {
        List<TyphoonPass> result = [];
        if (to <= from || !TileStormReader.TryRead(tile, out var inputs, out _) ||
            !TileClimateReader.TryGetRootSurface(tile, out var world, out var surface)) return result;
        var calendar = CalendarFor(world, surface);
        double lon = surface.LongLatOf(tile).x;
        // A storm that formed days ago may still be crossing.
        for (long year = FloorDiv(from - ((long)TyphoonTrack.Days + 1) * Day, TyphoonSchedule.Year);
            year <= FloorDiv(to + 12 * Hour, TyphoonSchedule.Year); year++)
            foreach (var track in calendar.Tracks(world.info.Seed, year))
                if (track.Project(lon, inputs.Belt, inputs.Inland) is { } p &&
                    p.Warning < to && p.Departure > from) result.Add(p);
        result.Sort(static (a, b) => a.Arrival != b.Arrival ? a.Arrival.CompareTo(b.Arrival) : a.Id.CompareTo(b.Id));
        return result;
    }

    /// <summary>
    /// What the planet's own tracks bring this tile over the years the rain estimate samples. The Cyclone climate flag
    /// only marks coasts near where storms form, so it misses temperate, west and inland sites.
    /// </summary>
    internal static TyphoonRisk RiskAt(PlanetTile tile) =>
        TileStormReader.TryRead(tile, out var inputs, out _) ? RiskAt(tile, inputs) : TyphoonRisk.None;

    /// <summary>The same answer from inputs already read. Quick enough for a site filter to ask for every tile.</summary>
    internal static TyphoonRisk RiskAt(PlanetTile tile, in StormRegionInputs inputs)
    {
        // A typhoon's stages are rain. A biome without any never shows one.
        if (!inputs.Supported.HasFlag(StormPotential.Monsoon) ||
            !TileClimateReader.TryGetRootSurface(tile, out var world, out var surface)) return TyphoonRisk.None;
        var at = surface.LongLatOf(tile);
        long start = TyphoonSchedule.Year - GenDate.LocalTicksOffsetFromLongitude(at.x);
        long end = start + TileRain.StormYears * (long)TyphoonSchedule.Year;
        int total = 0, warm = 0;
        foreach (var track in CalendarFor(world, surface).Near(world.info.Seed, at.x, inputs.Belt))
        {
            if (track.Project(at.x, inputs.Belt, inputs.Inland) is not { } pass ||
                pass.Arrival < start || pass.Arrival >= end) continue;
            total++;
            if (GenDate.Season(pass.Arrival, at) is Season.Summer or Season.Fall) warm++;
        }
        // Fewer than one in four years is rare. Name the seasons only when they hold most of the storms.
        return total == 0 ? TyphoonRisk.None : total * 4 < TileRain.StormYears ? TyphoonRisk.Rare :
            warm * 4 >= total * 3 ? TyphoonRisk.SummerAndAutumn : TyphoonRisk.AnySeason;
    }

    private static Calendar CalendarFor(World world, PlanetLayer surface)
    {
        if (!Calendars.TryGetValue(world, out var calendar) || !calendar.Current)
        {
            calendar = new Calendar(surface);
            Calendars.AddOrUpdate(world, calendar);
        }
        return calendar;
    }

    /// <summary>One storm by its ID and formation date, or null.</summary>
    internal static TyphoonTrack? Track(ulong id, long formed) =>
        FormedIn(FloorDiv(formed, TyphoonSchedule.Year)).Find(t => t.Id == id);

    /// <summary>Every storm that forms on the surface in a year. The list is shared, so don't change it.</summary>
    internal static List<TyphoonTrack> FormedIn(long year) =>
        TileClimateReader.TryGetRootSurface(new PlanetTile(0), out var world, out var surface)
            ? CalendarFor(world, surface).Tracks(world.info.Seed, year) : [];

    /// <summary>
    /// Every tile, sea included, in the rain of a storm that has already formed, now or within the time ahead. Core
    /// marks the tiles that have or will get the core in that time, and Here those under the storm already.
    /// </summary>
    /// <remarks>Fade is how strong the storm is at the tile, 0 to 1, and less the longer it takes to get there.</remarks>
    internal static List<(int Tile, bool Core, bool Here, float Fade)> Footprint(long now, long ahead)
    {
        List<(int, bool, bool, float)> result = [];
        // The same global weather owner vetoes live stages on every map.
        if (StormStagePatch.HasOtherOwner()) return result;
        if (!TileClimateReader.TryGetRootSurface(new PlanetTile(0), out var world, out var surface)) return result;
        var calendar = CalendarFor(world, surface);
        var tiles = new Dictionary<int, (bool Core, bool Here, float Fade)>();
        var cancelled = Cancelled(calendar, world, surface);
        long earliest = now - ((long)TyphoonTrack.Days + 1) * Day;
        for (long year = FloorDiv(earliest, TyphoonSchedule.Year); year <= FloorDiv(now, TyphoonSchedule.Year); year++)
            foreach (var track in calendar.Tracks(world.info.Seed, year))
            {
                if (track.Start > now || track.Start < earliest || cancelled.Contains(track.Id)) continue;
                foreach (var (tile, pass) in calendar.Crossed(track, surface))
                {
                    var (rain, coreStart, coreEnd) = pass.Rain;
                    if (pass.Arrival > now + ahead || rain <= now) continue;
                    // Owner decision, 19 December 2026: a new colony's own tile stays clear while it is spared.
                    if (IsSpared(pass) && IsColony(tile)) continue;
                    var old = tiles.GetValueOrDefault(tile);
                    float fade = pass.Strength * (1f - .4f * Math.Clamp((pass.Arrival - now) / (float)(TyphoonTrack.Days * Day), 0f, 1f));
                    tiles[tile] = (old.Core || coreStart < coreEnd && coreStart <= now + ahead && coreEnd > now,
                        old.Here || pass.Arrival <= now, Math.Max(old.Fade, fade));
                }
            }
        foreach (var (tile, (core, here, fade)) in tiles) result.Add((tile, core, here, fade));
        return result;
    }

    /// <summary>
    /// The centre of each storm and its last trailing rain on the surface, as longitude and latitude, with its strength and the radius in
    /// degrees of the eye to draw. The eye grows with strength, but stays inside the band a slow storm is raining on.
    /// </summary>
    internal readonly record struct Centre(Vector2 LongLat, float Strength, float Eye, TyphoonTrack Track, float Remaining);

    internal static List<Centre> Centres(long now)
    {
        List<Centre> result = [];
        if (StormStagePatch.HasOtherOwner()) return result;
        if (!TileClimateReader.TryGetRootSurface(new PlanetTile(0), out var world, out var surface)) return result;
        var calendar = CalendarFor(world, surface);
        var saved = TileWindFactor.SavedTrack(PlanetsmithClimateCache.StormTrack);
        var cancelled = Cancelled(calendar, world, surface);
        for (long year = FloorDiv(now - ((long)TyphoonTrack.Days + 1) * Day, TyphoonSchedule.Year); year <= FloorDiv(now, TyphoonSchedule.Year); year++)
            foreach (var track in calendar.Tracks(world.info.Seed, year))
            {
                if (cancelled.Contains(track.Id)) continue;
                long atTick = Math.Min(now, track.EndTick - 1);
                if (track.CentreAt(atTick) is not { } c) continue;
                // A track can end while its last rain bands are still visible. Close the
                // ring at the last position without extending the actual storm or its path.
                double remaining = 1;
                if (now > atTick)
                {
                    if (track.Project(c.Longitude, c.Belt, 0) is not { } tail || now >= tail.Rain.End) continue;
                    remaining = (tail.Rain.End - now) / (double)(tail.Rain.End - atTick);
                }
                var at = SurfacePosition(saved, c.Longitude, c.Belt);
                var later = track.CentreAt(atTick + Hour) ?? track.CentreAt(atTick - Hour) ?? c;
                double band = 15 * TyphoonSchedule.Degrees(c.Longitude, c.Belt, later.Longitude, later.Belt);
                result.Add(new(at, (float)c.Strength, (float)(remaining * Math.Clamp(.3 * band, .35, .4 + .6 * c.Strength)), track, (float)remaining));
            }
        return result;
    }

    internal static Vector2 SurfacePosition(StormTrack saved, double longitude, double belt)
    {
        // Undo the bend of the belts for both the observed centre and forecast positions.
        var at = new Vector2((float)longitude, (float)belt);
        for (int i = 0; i < 8; i++) at.y += (float)belt - saved.BeltLatitude(at);
        return at;
    }

    internal static Vector3 Direction(Vector2 at)
    {
        float lon = at.x * Mathf.Deg2Rad, lat = at.y * Mathf.Deg2Rad;
        return new(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), -Mathf.Cos(lat) * Mathf.Cos(lon));
    }

    // The range belongs to this colony and storm. Always finish the local passage,
    // then lose contact on the first outward crossing, even if the track turns back.
    internal static long TrackUntil(PlanetTile tile, TyphoonPass pass)
    {
        if (Track(pass.Id, pass.Formed) is not { } track || track.EndTick <= pass.Departure ||
            track.CentreAt(pass.Warning) is not { } warning) return pass.Departure;
        var belts = TileWindFactor.SavedTrack(PlanetsmithClimateCache.StormTrack);
        Vector3 home = tile.Layer.GetTileCenter(tile).normalized;
        float Distance((double Longitude, double Belt, double Strength) c) =>
            Vector3.Angle(home, Direction(SurfacePosition(belts, c.Longitude, c.Belt)));

        float range = Distance(warning);
        // Sample at the same cadence as the moving map symbol.
        for (long t = pass.Departure; t < track.EndTick; t += Hour / 2)
            if (track.CentreAt(t) is not { } centre || Distance(centre) > range) return t;
        return track.EndTick;
    }

    internal static TyphoonOutlook Outlook(PlanetTile tile, long tick) =>
        TyphoonSchedule.Outlook(Reaching(tile, tick, tick + 1), tick);

    /// <summary>
    /// The dated list a colony lives through. It leaves out typhoons that would form after the landing and reach the
    /// starting tile within 8 days (owner decision, 20 December 2026). Moving the colony
    /// starts 8 days without any, as there is no such view then. The game saves both dates. A gravship landing changes neither.
    /// Before a colony exists, as on the landing screen, every storm counts.
    /// </summary>
    internal static List<TyphoonPass> Reaching(PlanetTile tile, long from, long to)
    {
        var passes = Between(tile, from, to);
        if (passes.Count == 0 || !TileClimateReader.TryGetRootSurface(tile, out var world, out var surface)) return passes;
        var cancelled = Cancelled(CalendarFor(world, surface), world, surface);
        passes.RemoveAll(p => cancelled.Contains(p.Id) || IsSpared(p));
        return passes;
    }

    /// <summary>True on the starting screen, where the ship still tracks every typhoon. The date is that of a landing at the selected tile.</summary>
    internal static bool BeforeLanding => Current.ProgramState == ProgramState.Entry && Current.Game?.InitData is { } init && init.gameToLoad.NullOrEmpty();

    /// <summary>When the first colony landed, or null before that and once it has been moved.</summary>
    private static long? FirstLanding =>
        Current.ProgramState == ProgramState.Playing && Find.TickManager is { gameStartAbsTick: > 0, SettleTick: 0 } clock
            ? clock.gameStartAbsTick : null;

    /// <summary>
    /// The 8 days without typhoons after moving the colony. After a first landing the storms that would break them are
    /// missing from the planet, and every other one reaches whatever lies in its way, a second colony included.
    /// </summary>
    private static bool IsSpared(in TyphoonPass pass) => pass.Arrival < EarliestArrival && FirstLanding == null;

    private static readonly HashSet<ulong> Nothing = [];

    /// <summary>
    /// Storms that would form after the landing and reach the starting tile within 8 days. They never form (owner
    /// decision), so they are missing everywhere on the planet. Left out only where storms are shown or felt: the calendar
    /// itself, the climate and the rain estimates stay the same for every landing. Nothing is saved, because the game
    /// keeps the starting tile and date.
    /// </summary>
    private static HashSet<ulong> Cancelled(Calendar calendar, World world, PlanetLayer surface)
    {
        if (FirstLanding is not { } landed) return Nothing;
        var home = Find.GameInfo.startingTile;
        if (calendar.Cancelled is { } known && known.Tile == home && known.Landed == landed)
            return known.Ids;
        HashSet<ulong> ids = [];
        if (home.Valid && TileStormReader.TryRead(home, out var inputs, out _))
        {
            double longitude = surface.LongLatOf(home).x;
            long until = landed + GraceDays * Day;
            for (long year = FloorDiv(landed, TyphoonSchedule.Year); year <= FloorDiv(until, TyphoonSchedule.Year); year++)
                foreach (var track in calendar.Tracks(world.info.Seed, year))
                    if (track.Start > landed && track.Start < until &&
                        track.Project(longitude, inputs.Belt, inputs.Inland) is { } pass && pass.Arrival < until) ids.Add(track.Id);
        }
        calendar.Cancelled = (home, landed, ids);
        return ids;
    }

    /// <summary>When the first 8 days end. Before a colony exists nothing is spared.</summary>
    private static long EarliestArrival =>
        Current.ProgramState == ProgramState.Playing && Find.TickManager is { gameStartAbsTick: > 0 } clock
            ? (long)clock.gameStartAbsTick + clock.SettleTick + GraceDays * Day : long.MinValue;

    private static bool IsColony(int tile)
    {
        List<Map> maps = Find.Maps;
        for (int i = 0; i < maps.Count; i++)
            if (maps[i].IsPlayerHome && maps[i].Tile.tileId == tile && maps[i].Tile.Layer.IsRootSurface) return true;
        return false;
    }

    /// <summary>Changes when the spared tiles do, so the world map can redraw at once. 0 when none are.</summary>
    internal static long GraceKey
    {
        get
        {
            long earliest = EarliestArrival;
            // A slow storm that arrived in the spared days can still be overhead when they end.
            if (GenTicks.TicksAbs >= earliest + (long)TyphoonTrack.Days * Day) return 0;
            long key = earliest;
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
                if (maps[i].IsPlayerHome) key = key * 31 + maps[i].Tile.tileId + 1;
            return key;
        }
    }

    private const int GraceDays = 8;

    private sealed record Source(int Tile, double Longitude, double Belt, float Winter, float Summer, double Distance);

    private sealed class Calendar
    {
        private readonly StormTrack track = PlanetsmithClimateCache.StormTrack;
        private readonly float[]? summer = PlanetsmithClimateCache.SummerMaximumTemperature;
        private readonly float[]? winter = PlanetsmithClimateCache.WinterMinimumTemperature;
        private readonly Source?[] sources = new Source[144];
        private readonly float[,] phases = new float[144, 60];
        private readonly double formationScale;
        private readonly Dictionary<long, List<TyphoonTrack>> years = [], spaced = [];
        private readonly TyphoonSurface map;
        // For the world map only, filled when it is first drawn.
        private (float Longitude, float Belt, float Inland)[]? tiles;
        private readonly Dictionary<ulong, List<(int, TyphoonPass)>> crossed = [];
        // Storms that never form, for the landing they were worked out for.
        internal (PlanetTile Tile, long Landed, HashSet<ulong> Ids)? Cancelled;

        /// <summary>Every tile a storm rains on, with its dates. One scan per storm, then kept while it lives.</summary>
        internal List<(int Tile, TyphoonPass Pass)> Crossed(TyphoonTrack storm, PlanetLayer surface)
        {
            if (crossed.TryGetValue(storm.Id, out var list)) return list;
            if (tiles == null)
            {
                var saved = TileWindFactor.SavedTrack(track);
                float[]? inland = PlanetsmithClimateCache.Continentality;
                tiles = new (float, float, float)[surface.TilesCount];
                for (int i = 0; i < tiles.Length; i++)
                {
                    var ll = surface.LongLatOf(new PlanetTile(i));
                    float share = !surface.Tiles[i].WaterCovered && inland != null && i < inland.Length ? RegionalWind.QuantizeHalf(inland[i]) : 0f;
                    tiles[i] = (ll.x, saved.BeltLatitude(ll), share is >= 0f and <= 1f ? share : 0f);
                }
            }
            list = [];
            for (int i = 0; i < tiles.Length; i++)
                if (storm.Project(tiles[i].Longitude, tiles[i].Belt, tiles[i].Inland) is { } pass) list.Add((i, pass));
            if (crossed.Count >= 64) crossed.Clear();
            crossed.Add(storm.Id, list);
            return list;
        }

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
            List<(int Region, double Latitude, Source Place)> places = [];
            for (int i = 0; i < surface.TilesCount && i < summer.Length && i < winter.Length; i++)
            {
                bool ocean = surface.Tiles[i].PrimaryBiome == BiomeDefOf.Ocean;
                if (!ocean && surface.Tiles[i].WaterCovered) continue;
                var ll = surface.LongLatOf(new PlanetTile(i));
                double belt = saved.BeltLatitude(ll), lat = Math.Abs(belt);
                if (!ocean)
                {
                    map.AddLand(ll.x, belt);
                    map.AddShore(ll.x, ll.y);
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
                // Rounded exactly as the game saves it, so a loaded world keeps its birthplaces.
                if (Mathf.RoundToInt(surface.Tiles[i].elevation + 8192f) - 8192 > -TyphoonSchedule.DeepSea) continue;
                places.Add((region, ll.y, new(i, ll.x, belt, lo, hi, distance)));
            }
            // The warm, deep, open sea nearest each 10 by 6 degree cell centre. Ascending ID breaks ties. Open sea can be
            // judged only once the whole map is in. A cell without any has no birthplace.
            places.Sort(static (a, b) => a.Place.Distance != b.Place.Distance ? a.Place.Distance.CompareTo(b.Place.Distance) : a.Place.Tile.CompareTo(b.Place.Tile));
            foreach (var (region, latitude, place) in places)
                if (sources[region] == null && map.OpenSea(place.Longitude, latitude)) sources[region] = place;
            map.ForgetShores();

            // The seasonal cycle repeats every 60 days. Reuse the same phases for
            // the rate estimate and every calendar year, including partial worlds.
            double expected = 0;
            for (int region = 0; region < sources.Length; region++)
            {
                if (sources[region] is not { } s) continue;
                double openness = map.Openness(s.Longitude, s.Belt);
                for (int d = 0; d < 60; d++)
                {
                    float phase = phases[region, d] = TileWindFactor.SummerPhaseAt(new PlanetTile(s.Tile),
                        (d - TyphoonSchedule.SeaLagDays) * Day + Day / 2, out _);
                    expected += TyphoonSchedule.FormationChance(TyphoonSchedule.SeaAt(s.Winter, s.Summer, phase), openness);
                }
            }
            double coverage = (1 - Math.Cos(surface.ViewAngle * Math.PI / 180)) / 2;
            formationScale = TyphoonSchedule.FormationScale(expected, coverage);
        }

        private const int StripDegrees = 5;
        private List<TyphoonTrack>[]? strips;

        /// <summary>
        /// Every storm of the sampled years that could reach a place, by hemisphere and strip of longitude, and some
        /// that miss it. A local year starts up to 12 hours either side of the calendar's, so this covers one more.
        /// </summary>
        internal List<TyphoonTrack> Near(int seed, double longitude, double belt)
        {
            const int count = 360 / StripDegrees;
            if (strips == null)
            {
                var filled = new List<TyphoonTrack>[2 * count];
                for (int i = 0; i < filled.Length; i++) filled[i] = [];
                for (long year = 0; year <= TileRain.StormYears + 1; year++)
                    foreach (var storm in Tracks(seed, year))
                        for (int i = 0; i < count; i++)
                            if (storm.MayReach((i + .5) * StripDegrees - 180, StripDegrees / 2.0 + .01))
                                filled[(storm.Belt < 0 ? count : 0) + i].Add(storm);
                strips = filled;
            }
            int strip = Math.Clamp((int)((longitude + 180) / StripDegrees), 0, count - 1);
            return strips[(belt < 0 ? count : 0) + strip];
        }

        internal List<TyphoonTrack> Tracks(int seed, long year)
        {
            if (years.TryGetValue(year, out var tracks)) return tracks;
            // A storm can meet one from the year before or after, so all three years are settled together.
            var own = Spaced(seed, year);
            var all = TyphoonSchedule.Met([.. own, .. Spaced(seed, year - 1), .. Spaced(seed, year + 1)]);
            tracks = all.GetRange(0, own.Count);
            if (years.Count >= 32) years.Clear();
            years.Add(year, tracks);
            return tracks;
        }

        private List<TyphoonTrack> Spaced(int seed, long year)
        {
            if (spaced.TryGetValue(year, out var tracks)) return tracks;
            tracks = TyphoonSchedule.Spaced(Rolled(seed, year, 0), Rolled(seed, year - 1, 59 - (int)TyphoonTrack.Days));
            if (spaced.Count >= 40) spaced.Clear();
            spaced.Add(year, tracks);
            return tracks;
        }

        private List<TyphoonTrack> Rolled(int seed, long year, int firstDay)
        {
            List<TyphoonTrack> tracks = [];
            for (int region = 0; region < sources.Length; region++)
            {
                if (sources[region] is not { } s) continue;
                for (int d = firstDay; d < 60; d++)
                {
                    float phase = phases[region, d];
                    if (TyphoonSchedule.Roll(seed, region, s.Tile, s.Longitude, s.Belt, year * 60 + d, phase,
                        TyphoonSchedule.SeaAt(s.Winter, s.Summer, phase), map, formationScale) is { } storm) tracks.Add(storm);
                }
            }
            return tracks;
        }
    }
}
