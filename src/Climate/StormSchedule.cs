// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;

namespace PlanetsmithLocalWeather;

/// <summary>Scheduled families. The numbers feed the hash and must never change or be reused.</summary>
internal enum StormType : byte {
    Thunder = 1, Settled = 2, Monsoon = 3, Marine = 4, CoastalSnow = 5,
    InlandSnow = 6, Squall = 7, DryLightning = 8, Dust = 9,
    /// <summary>Follows ocean tracks in TyphoonSchedule, never the regional families.</summary>
    Typhoon = 0x80
}

/// <summary>The weather a stage asks for. The live map decides whether it can have it.</summary>
internal enum StormWeather : byte { Clear, RainyThunderstorm, Rain, FoggyRain, SnowGentle, SnowHard, Blizzard, DryThunderstorm, Sandstorm, TorrentialRain }

internal readonly record struct StormStage(StormWeather Weather, int Ticks);

/// <summary>
/// One episode, fixed when the world is made: where, when, what and in which order. Roll is compared with each
/// tile's own climate chance, so nearby tiles with similar climates agree on whether it reaches them.
/// </summary>
internal sealed record StormEpisode(ulong Id, StormType Type, int Region, long Start, long End,
    double X, double Y, double Z, double CosRadius, float Roll, float Strength, StormStage[] Stages);

/// <summary>
/// The stage in effect from Start up to, but not including, End. Peak is the middle of the whole stage, before a
/// stronger storm cuts it short, so it is the same however much of the calendar is in view.
/// </summary>
internal readonly record struct StormSegment(
    ulong Episode, int Stage, StormWeather Weather, long Start, long End,
    bool Coastal = false, StormType Type = default, float Strength = 0.5f,
    long EpisodeStart = 0, long EpisodeEnd = 0, int StageCount = 1, long Peak = 0);

/// <summary>A point on the unit sphere. Y is north, as in the game.</summary>
internal readonly record struct StormSite(double X, double Y, double Z)
{
    internal static StormSite At(double longitude, double latitude)
    {
        double lon = longitude * Math.PI / 180, lat = latitude * Math.PI / 180, c = Math.Cos(lat);
        return new(c * Math.Sin(lon), Math.Sin(lat), c * Math.Cos(lon));
    }

    internal double Dot(in StormSite other) => X * other.X + Y * other.Y + Z * other.Z;
}

/// <summary>
/// The regional storm calendar. Everything comes from the world seed, a coarse region, the date and a slot, so any
/// map can rebuild the same episode at any time without replaying history or saving anything. It never draws from
/// the game's random numbers. Times are absolute ticks.
/// </summary>
internal static class StormSchedule
{
    internal const int Day = 60000;
    internal const int Hour = 2500;
    internal const int Bands = 18;
    private const double BandDegrees = 180.0 / Bands;

    /// <summary>Opportunities per region and day. Climate, not the slot count, limits how often storms happen.</summary>
    private readonly record struct Family(StormType Type, int Slots, double MinRadius, double MaxRadius, int MaxTicks, int Priority);

    private static readonly Family[] Original =
    [
        new(StormType.Thunder, 2, 5, 9, 24500, 2),
        new(StormType.Settled, 1, 8, 14, 5 * Day, 1),
    ];

    // Opt in only for 11d replay. Keep the 11c driver and its frozen calendar intact.
    private static readonly Family[] Families =
    [
        .. Original,
        new(StormType.Monsoon, 1, 8, 13, 2 * Day, 3),
        new(StormType.Marine, 1, 7, 12, Day, 2),
        new(StormType.CoastalSnow, 1, 6, 10, Day, 2),
        new(StormType.InlandSnow, 1, 8, 13, 2 * Day, 3),
        new(StormType.Squall, 1, 5, 9, 24000, 3),
        new(StormType.DryLightning, 1, 5, 8, 9000, 3),
        new(StormType.Dust, 1, 6, 11, Day, 2),
    ];

    /// <summary>The longest any episode lasts, and so how far back a lookup must reach.</summary>
    internal const int MaximumSpan = 5 * Day;
    internal const double MaximumRadius = 14;

    private static readonly int[] FirstRegion = BuildRegions();
    internal static int RegionCount => FirstRegion[Bands];

    private static int[] BuildRegions()
    {
        var first = new int[Bands + 1];
        for (int band = 0; band < Bands; band++)
        {
            double mid = (-90 + (band + 0.5) * BandDegrees) * Math.PI / 180;
            first[band + 1] = first[band] + Math.Max(1, (int)Math.Round(360 / BandDegrees * Math.Cos(mid)));
        }
        return first;
    }

    private static (double South, double West, double Width) Bounds(int region)
    {
        int band = 0;
        while (region >= FirstRegion[band + 1]) band++;
        double width = 360.0 / (FirstRegion[band + 1] - FirstRegion[band]);
        return (-90 + band * BandDegrees, -180 + (region - FirstRegion[band]) * width, width);
    }

    /// <summary>The longitude whose local time every episode of the region follows.</summary>
    internal static double ReferenceLongitude(int region)
    {
        var (_, west, width) = Bounds(region);
        return west + width / 2;
    }

    internal static int RegionAt(double longitude, double latitude)
    {
        int band = Math.Clamp((int)Math.Floor((latitude + 90) / BandDegrees), 0, Bands - 1);
        int columns = FirstRegion[band + 1] - FirstRegion[band];
        double turn = (longitude + 180) / 360;
        return FirstRegion[band] + Math.Clamp((int)((turn - Math.Floor(turn)) * columns), 0, columns - 1);
    }

    /// <summary>Every region that can hold an episode centre close enough to matter at this site.</summary>
    internal static int[] RegionsNear(in StormSite site)
    {
        var near = new List<int>();
        for (int region = 0; region < RegionCount; region++)
        {
            var (south, west, width) = Bounds(region);
            StormSite middle = StormSite.At(west + width / 2, south + BandDegrees / 2);
            double corner = 1;
            foreach (double lat in (ReadOnlySpan<double>)[south, south + BandDegrees])
                corner = Math.Min(corner, middle.Dot(StormSite.At(west, lat)));
            double reach = Math.Acos(Math.Clamp(corner, -1, 1)) + (MaximumRadius + 0.5) * Math.PI / 180;
            if (reach >= Math.PI || middle.Dot(site) >= Math.Cos(reach))
                near.Add(region);
        }
        return near.ToArray();
    }

    /// <summary>
    /// Episodes that reach a site during [from, to). The chance is asked once per nearby opportunity, at its start,
    /// so the answer is fixed for the whole episode. The order of regions and calls never changes the result.
    /// </summary>
    internal static List<StormEpisode> Collect(int worldSeed, in StormSite site, ReadOnlySpan<int> regions,
        long from, long to, Func<StormType, long, float> chance, bool trial = false)
    {
        var found = new List<StormEpisode>();
        foreach (int region in regions)
        {
            long offset = LocalOffset(region);
            foreach (Family family in trial ? Families : Original)
            {
                long last = FloorDiv(to + offset, Day);
                for (long day = FloorDiv(from - family.MaxTicks + offset, Day); day <= last; day++)
                    for (int slot = 0; slot < family.Slots; slot++)
                    {
                        // Draw order is part of the contract: centre, radius, roll, strength, then the timetable.
                        var draw = new Draws(worldSeed, region, day, family.Type, slot);
                        ulong id = draw.Id;
                        StormSite centre = Centre(region, ref draw);
                        double cos = Math.Cos((family.MinRadius + (family.MaxRadius - family.MinRadius) * draw.Next()) * Math.PI / 180);
                        if (centre.Dot(site) < cos)
                            continue;
                        float roll = (float)draw.Next(), strength = (float)draw.Next();
                        long start = Timetable(family.Type, strength, day * Day - offset, ref draw, out StormStage[] stages);
                        if (family.Type == StormType.Monsoon)
                            roll /= MonsoonStrength(worldSeed, region, day);
                        if (trial && family.Type == StormType.Thunder)
                            stages[1] = stages[1] with { Ticks = stages[1].Ticks / 2 };
                        long end = start;
                        foreach (StormStage stage in stages) end += stage.Ticks;
                        if (end <= from || start >= to || !(roll < chance(family.Type, start)))
                            continue;
                        found.Add(new(id, family.Type, region, start, end, centre.X, centre.Y, centre.Z, cos, roll, strength, stages));
                    }
            }
        }
        return found;
    }

    // Regional storm centres share a wet-year draw and a four-day pulse. Shift the
    // year boundary to local winter so a southern summer never splits at New Year.
    internal static float MonsoonStrength(int seed, int region, long day)
    {
        long seasonDay = day - (Bounds(region).South < 0 ? 30 : 0);
        var year = new Draws(seed, region, FloorDiv(seasonDay, 60), StormType.Monsoon, 1);
        var pulse = new Draws(seed, region, FloorDiv(seasonDay, 4), StormType.Monsoon, 2);
        // Both factors have unit expectation. Neither one forces an episode or a break.
        double u = year.Next();
        return (float)((.2 + 2.4 * u * u) * (pulse.Next() < .4 ? 2.2 : .2));
    }

    /// <summary>
    /// The weather a stage asks for on one tile. The middle monsoon band thunders when the storm's own draw falls
    /// under the tile's thunder chance, so a warmer or wetter colony can have thunder where its neighbour has rain.
    /// </summary>
    internal static StormWeather PlannedWeather(StormEpisode e, int index, in StormRegionInputs tile, float temperature)
    {
        if (e.Type == StormType.InlandSnow && index == 2 && e.Strength >= .75f && tile.Supported.HasFlag(StormPotential.Blizzard))
            return StormWeather.Blizzard;
        if (e.Type != StormType.Monsoon || index != 1) return e.Stages[index].Weather;
        // Owner decision: only the strongest quarter, so torrential rain stays special. Below freezing the game refuses it.
        if (e.Strength >= .75f && temperature > 0f && tile.Supported.HasFlag(StormPotential.Torrential))
            return StormWeather.TorrentialRain;
        return (e.Id >> 11) * (1.0 / (1UL << 53)) < StormClimate.ThunderChance(tile, temperature, e.Strength)
            ? StormWeather.RainyThunderstorm : StormWeather.Rain;
    }

    private static long Timetable(StormType type, float strength, long localMidnight, ref Draws draw, out StormStage[] stages)
    {
        if (type == StormType.Thunder)
        {
            // Builds through the afternoon, 13:00–17:00 at the region's reference longitude, then clears.
            long start = localMidnight + 13 * Hour + draw.Ticks(0, 4 * Hour);
            stages = [new(StormWeather.RainyThunderstorm, draw.Ticks(6000, 12000)), new(StormWeather.Clear, draw.Ticks(5000, 12500))];
            return start;
        }
        long onset = localMidnight + (type == StormType.Squall ? draw.Ticks(17 * Hour, 21 * Hour) : draw.Ticks(0, Day - 1));
        stages = type switch
        {
            StormType.Settled => [new(StormWeather.Clear, draw.Ticks(2 * Day, 5 * Day))],
            // A stalled front or monsoon surge lasts as long as its supply. Weak ones pass in 13–29 hours with a
            // 2–4 hour heavy band, the strongest hold for 32–48 hours with 8–12 heavy. The mean stays near 30 hours.
            StormType.Monsoon => [new(StormWeather.Rain, draw.Ticks(Scale(10000, 22000), Scale(22000, 32000))),
                new(StormWeather.RainyThunderstorm, draw.Ticks(Scale(5000, 20000), Scale(10000, 30000))),
                new(StormWeather.Rain, draw.Ticks(Scale(18000, 34000), Scale(40000, 58000)))],
            StormType.Marine => [new(StormWeather.FoggyRain, draw.Ticks(5000, 12000)),
                new(StormWeather.Rain, draw.Ticks(18000, 36000)), new(StormWeather.FoggyRain, draw.Ticks(5000, 12000))],
            StormType.CoastalSnow => [new(StormWeather.SnowGentle, draw.Ticks(5000, 14000)),
                new(StormWeather.SnowHard, draw.Ticks(6000, 12000)), new(StormWeather.SnowGentle, draw.Ticks(5000, 14000))],
            // The last band is a candidate for a blizzard on supported inland maps.
            StormType.InlandSnow => [new(StormWeather.SnowGentle, draw.Ticks(12000, 24000)),
                new(StormWeather.SnowHard, draw.Ticks(24000, 54000)), new(StormWeather.SnowHard, draw.Ticks(12000, 36000))],
            StormType.Squall => [new(StormWeather.RainyThunderstorm, draw.Ticks(6000, 12000)),
                new(StormWeather.Rain, draw.Ticks(6000, 12000))],
            StormType.DryLightning => [new(StormWeather.DryThunderstorm, draw.Ticks(4000, 9000))],
            StormType.Dust => [new(StormWeather.Sandstorm, draw.Ticks(12000, Day))],
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
        return onset;

        int Scale(int weak, int strong) => (int)(weak + (strong - weak) * (double)strength);
    }

    /// <summary>
    /// The stage in effect at a tick, or null. Where episodes overlap, the stronger family wins, then the stronger
    /// episode, then the higher ID. That is decided before any map's conditions, so a veto never promotes another storm.
    /// </summary>
    internal static StormSegment? At(List<StormEpisode> episodes, long tick)
    {
        StormEpisode? best = null;
        foreach (StormEpisode e in episodes)
            if (e.Start <= tick && tick < e.End && (best == null || Outranks(e, best)))
                best = e;
        if (best == null)
            return null;

        long start = best.Start, end = start;
        int index = -1;
        do
        {
            start = end;
            end += best.Stages[++index].Ticks;
        }
        while (end <= tick);
        // Torrential water starts covering the banks after 1.6 hours and then no river can rise, so the river goes first.
        long peak = start + (best.Stages[index].Weather == StormWeather.TorrentialRain ? Hour : (end - start) / 2);
        foreach (StormEpisode e in episodes)
        {
            if (ReferenceEquals(e, best) || !Outranks(e, best)) continue;
            if (e.Start > tick) end = Math.Min(end, e.Start);
            else if (e.End <= tick) start = Math.Max(start, e.End);
        }
        return new(best.Id, index, best.Stages[index].Weather, start, end,
            best.Type is StormType.Marine or StormType.CoastalSnow,
            best.Type, best.Strength, best.Start, best.End, best.Stages.Length, peak);
    }

    /// <summary>The first episode start after a tick, or the fallback when there is none.</summary>
    internal static long NextStart(List<StormEpisode> episodes, long tick, long fallback)
    {
        foreach (StormEpisode e in episodes)
            if (e.Start > tick) fallback = Math.Min(fallback, e.Start);
        return fallback;
    }

    private static bool Outranks(StormEpisode a, StormEpisode b)
    {
        int order = Priority(a.Type).CompareTo(Priority(b.Type));
        if (order == 0) order = a.Strength.CompareTo(b.Strength);
        return order != 0 ? order > 0 : a.Id > b.Id;
    }

    private static int Priority(StormType type)
    {
        foreach (Family family in Families)
            if (family.Type == type) return family.Priority;
        return 0;
    }

    private static StormSite Centre(int region, ref Draws draw)
    {
        // Even by area, so no latitude gets more storms from the shape of the grid.
        var (south, west, width) = Bounds(region);
        double low = Math.Sin(south * Math.PI / 180), high = Math.Sin((south + BandDegrees) * Math.PI / 180);
        double y = low + (high - low) * draw.Next(), c = Math.Sqrt(Math.Max(0, 1 - y * y));
        double lon = (west + width * draw.Next()) * Math.PI / 180;
        return new(c * Math.Sin(lon), y, c * Math.Cos(lon));
    }

    private static long LocalOffset(int region) => (long)Math.Round(ReferenceLongitude(region) / 360 * Day);

    internal static long FloorDiv(long value, long divisor) =>
        value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);

    /// <summary>SplitMix64. Written out here because the runtime's own hash codes change between sessions.</summary>
    internal struct Draws
    {
        private ulong state;
        internal readonly ulong Id;

        internal Draws(int seed, int region, long day, StormType type, int slot)
        {
            ulong s = Mix(0x4C57_5354_4F52_4D31UL ^ (uint)seed);
            s = Mix(s ^ (uint)region);
            s = Mix(s ^ (ulong)day);
            Id = state = Mix(s ^ ((ulong)type << 8 | (uint)slot));
        }

        internal double Next()
        {
            state += 0x9E37_79B9_7F4A_7C15UL;
            return (Mix(state) >> 11) * (1.0 / (1UL << 53));
        }

        internal int Ticks(int minimum, int maximum) => minimum + (int)(Next() * (maximum - minimum + 1));

        internal static ulong Mix(ulong z)
        {
            z += 0x9E37_79B9_7F4A_7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58_476D_1CE4_E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D0_49BB_1331_11EBUL;
            return z ^ (z >> 31);
        }
    }
}
