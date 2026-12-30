// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using static PlanetsmithLocalWeather.AtmosphereGrid;

namespace PlanetsmithLocalWeather;

/// <summary>What the weather needs to know about one place. Temperatures are at ground level.</summary>
/// <param name="Dampness">The world's own ratio of rain to evaporation. 1.2 and above counts as fully damp.</param>
/// <param name="Inland">0 at the sea to 1 deep inside a continent.</param>
internal readonly record struct AtmospherePlace(
    double LongitudeDeg, double LatitudeDeg, double ElevationM, double WinterC, double SummerC,
    double AnnualRainMm, double Dampness, double Inland, double Monsoon);

internal enum FallingKind : byte { None, Rain, Snow }

/// <summary>What someone outside would notice, most important first.</summary>
internal enum SkySign : byte { Rain, DarkBank, Towers, Veil, Streaks, Clearing, WindTurn, Puffs, Mist, Grey, Clear }

/// <summary>Small changes to the accepted offline rules. Without them the weather repeats those rules exactly.</summary>
[Flags]
internal enum WeatherCorrections
{
    None = 0,
    /// <summary>Snow falls only at or near freezing, as in the game's own weather.</summary>
    Snow = 1,
    /// <summary>Daytime showers start up to two hours earlier or later from day to day.</summary>
    Timing = 2,
    /// <summary>Heaped cloud grows for three hours before a daytime shower.</summary>
    Buildup = 4,
    All = Snow | Timing | Buildup,
}

/// <summary>A high, low or front going past one place. Hours count from the start of year 0.</summary>
internal sealed record Passing(
    MovingSystem System, double Hour, double? WarmFront, double? ColdFront, double ApproachHour, double ClearingHour, double AirChangeC);

/// <summary>The weather at one place for a run of whole hours. Arrays share one index.</summary>
internal sealed class SiteWeather
{
    internal required long FirstHour { get; init; }
    internal required double[] RainMm { get; init; }
    internal required FallingKind[] Falling { get; init; }
    /// <summary>The seasonal average, and how far this hour is from it.</summary>
    internal required double[] UsualC { get; init; }
    internal required double[] ChangeC { get; init; }
    /// <summary>Where the upper wind comes from, in degrees.</summary>
    internal double[] HighFrom { get; init; } = [];
    internal required double[] WindMs { get; init; }
    /// <summary>The direction the wind comes from, clockwise from north. Not a number in still air.</summary>
    internal required double[] WindFrom { get; init; }
    internal required double[] HighMs { get; init; }
    internal required double[] PressureHpa { get; init; }
    internal required double[] Moisture { get; init; }
    internal required double[] Lift { get; init; }
    /// <summary>Extra pressure drop from winter cyclones at this site, 0 or positive in hPa.</summary>
    internal double[] WinterDropHpa { get; init; } = [];
    internal required List<Passing> Passings { get; init; }
    internal required SiteSky Sky { get; init; }

    internal int Count => RainMm.Length;
}

/// <summary>
/// Rain, snow, temperature, wind and sky at a place, hour by hour. The world decides how much falls in a year and this
/// decides when. With <see cref="WindRules.Frozen"/> it repeats the accepted offline rules (fronts_v2 in
/// tools/atmosphere/weather_2b.py) step for step, apart from
/// <see cref="WeatherCorrections"/>.
/// Uses no game objects. Safe on any thread.
/// </summary>
internal static class AtmosphereWeather
{
    private const int YearHours = AtmosphereSystems.YearHours, BlockHours = 360, Margin = 2 * BlockHours;
    private const double Tau = 2 * Math.PI, Calm = .08;

    internal static double Unit(double x) => Math.Clamp(x, 0, 1);

    /// <summary>
    /// One game year. It is always worked out with the same 30 days on either side, so the answer never depends on what
    /// else was asked for.
    /// </summary>
    internal static SiteWeather Year(AtmosphereSystems systems, in AtmospherePlace place, int year,
        WeatherCorrections corrections = WeatherCorrections.All) =>
        Calculate(systems, place, (long)year * YearHours - Margin, YearHours + 2 * Margin, Margin, YearHours, corrections);

    /// <summary>
    /// The hours from <paramref name="first"/>, a whole number of 15-day blocks. Keeps only the part asked for. Amounts of
    /// rain are right only in years that lie wholly inside.
    /// </summary>
    internal static SiteWeather Calculate(AtmosphereSystems world, in AtmospherePlace place, long first, int count, int keepFrom, int keep,
        WeatherCorrections corrections = WeatherCorrections.All)
    {
        if (first % BlockHours != 0 || count % BlockHours != 0)
            throw new ArgumentException("Weather is worked out in whole blocks of 15 days.");
        List<MovingSystem> systems = world.Between(first, first + count);
        SiteAir air = SiteAir.Read(world, systems, place, first, count);
        List<Passing> passings = Passings(systems, place, first - AtmosphereSystems.LongestLife, first + count + AtmosphereSystems.LongestLife);

        var rules = new PlaceRules(world, place, corrections.HasFlag(WeatherCorrections.Timing));
        double humid = rules.Humid, inland = place.Inland, hottest = double.MinValue;
        double[] usual = new double[count], moisture = new double[count], lift = new double[count], raw = new double[count];
        double[] range = new double[count], change = new double[count], solar = new double[count];
        double[] frontal = FrontalLift(air.Lift, air.WarmBreak, air.DrySlot), heat = new double[count], other = new double[count];
        for (int i = 0; i < count; i++)
        {
            RisingAir up = rules.At(first + i, air.RainEast[i], air.RainNorth[i], frontal[i], air.Squall[i]);
            usual[i] = up.UsualC;
            solar[i] = up.Solar;
            (moisture[i], lift[i], heat[i], other[i]) = (up.Moisture, up.Lift, up.Heat, up.Other);
            hottest = Math.Max(hottest, usual[i]);
            double amount = Math.Max(0, lift[i] * Math.Sqrt(moisture[i]) - rules.Threshold);
            raw[i] = moisture[i] * (amount > 0 ? .2 * Math.Pow(amount / .2, .6) : 0) * (1 + 3 * up.Surge) *
                (1 + 2.0 * air.Squall[i] + .9 * air.WinterShield[i]);
            range[i] = Math.Clamp((11 + 6 * inland + 6 * (1 - humid)) * (1 + .32 * up.Season * Math.Sin(Math.Abs(place.LatitudeDeg) * Math.PI / 180)) *
                (1 - .35 * moisture[i]) * (1 - .38 * Unit(lift[i]) * moisture[i] - .10 * Unit(up.LowMs / 10)), 3, 26);
        }

        foreach (Passing p in passings)
        {
            // A cold front that arrives first leaves no warm air behind it to feel.
            if (p.WarmFront is { } warmFront && !(p.ColdFront <= warmFront))
                AddAir(change, first, warmFront, Math.Abs(p.AirChangeC));
            if (p.ColdFront is { } coldFront)
                AddAir(change, first, coldFront, -Math.Abs(p.AirChangeC));
        }
        for (int i = 0; i < count; i++)
        {
            // Cold inland air holds little water.
            raw[i] *= Math.Exp(Math.Max(.15 * inland * (usual[i] - hottest), -2.2));
            change[i] = .5 * range[i] * solar[i] + Math.Clamp(change[i], -6, 6) - 3 * Unit(2 * raw[i]);
        }
        Centre(change);

        AtmospherePlace here = place;
        double[] mm = Amounts(raw, first, year => here.AnnualRainMm * YearFactor(world.Seed, here, year));
        // Snow survives a little above freezing, and further in dry air, where falling flakes cool.
        double melt = corrections.HasFlag(WeatherCorrections.Snow) ? 1 : Math.Min(5, 1 + 27 * (1 - humid) * (1 - humid));
        var falling = new FallingKind[count];
        for (int i = 0; i < count; i++)
            falling[i] = !(mm[i] > 0) ? FallingKind.None : usual[i] + change[i] <= melt ? FallingKind.Snow : FallingKind.Rain;

        SiteSky sky = SiteSky.Read(world, systems, place, air, first, rules.Threshold, moisture, lift, heat, other, mm,
            corrections.HasFlag(WeatherCorrections.Buildup));
        T[] Kept<T>(T[] all) => all.AsSpan(keepFrom, keep).ToArray();
        long from = first + keepFrom;
        return new()
        {
            FirstHour = from, RainMm = Kept(mm), Falling = Kept(falling), UsualC = Kept(usual), ChangeC = Kept(change),
            WindMs = Kept(air.WindMs), WindFrom = Kept(air.WindFrom), HighMs = Kept(air.HighMs), HighFrom = Kept(air.HighFrom()), PressureHpa = Kept(air.Pressure), Moisture = Kept(moisture),
            Lift = Kept(lift), WinterDropHpa = Kept(air.WinterDropHpa), Sky = sky.Kept(keepFrom, keep),
            Passings = passings.FindAll(p => p.ClearingHour > from && p.ApproachHour < from + keep),
        };
    }

    /// <summary>What lifts the air at a place in one hour, and how damp that air is.</summary>
    /// <param name="Solar">The sun's daily rhythm, from -1 to 1.</param>
    /// <param name="Heat">The part of the lift that comes from daytime heat and makes separate heaps.</param>
    /// <param name="Other">The strongest of the forces that make even cloud.</param>
    internal readonly record struct RisingAir(
        double UsualC, double Season, double Solar, double LowMs, double Moisture, double Surge, double Lift, double Heat, double Other);

    /// <summary>
    /// The rising air at one place. The colony's weather and the planet's cloud both ask here, so they never disagree. Ask for
    /// hours in order. Not safe to share between threads.
    /// </summary>
    internal sealed class PlaceRules
    {
        private readonly AtmosphereSystems world;
        private readonly AtmospherePlace place;
        private readonly bool timing;
        private readonly double lat, gale, side, coldPlace, dry, belt, shift, slowShift;
        private long localDay = long.MinValue;
        private double delay;

        internal double Humid { get; }
        /// <summary>The lift of damp air at which rain begins.</summary>
        internal double Threshold => .14 + .12 * (1 - Humid);

        internal PlaceRules(AtmosphereSystems world, in AtmospherePlace place, bool timing)
        {
            (this.world, this.place, this.timing) = (world, place, timing);
            (lat, Humid, gale) = (place.LatitudeDeg, Unit(place.Dampness / 1.2), Unit(place.Monsoon));
            side = Math.Sign(lat);
            coldPlace = Unit((-3 - (Math.Min(place.WinterC, place.SummerC) + world.MilderC)) / 12);
            dry = .45 * Unit((.85 - Humid) / .45) + .12 * Unit((.2 - Humid) / .1);
            belt = 1 - .6 * Unit((Math.Abs(lat) - 10) / 20);
            byte[] spells = AtmosphereRandom.Hash($"{world.Seed}|spells", 8);
            (shift, slowShift) = (Part(spells, 0), Part(spells, 4));
        }

        /// <param name="east">The lower wind, in the model's own units.</param>
        /// <param name="frontal">Lift from the nearest front or low.</param>
        /// <param name="squall">Narrow convective squall lift from a winter cyclone cold front.</param>
        internal RisingAir At(long hour, double east, double north, double frontal, double squall = 0)
        {
            double humid = Humid, inland = place.Inland;
            double day = hour / 24.0;
            double season = Math.Cos(Tau * (day - 20) / 60) * side, warm = Unit(.5 + .5 * season);
            double usual = place.WinterC * (1 - warm) + place.SummerC * warm;
            // Only what times the rain. Snow, temperature and wind keep the true value.
            double baseline = usual + world.MilderC;
            double local = SolarHour(hour, place.LongitudeDeg), solar = Math.Cos(Tau * (local - 15) / 24), heating = solar;
            if (timing)
            {
                // The delay changes at 3:00, when there is never any heating to shift.
                long today = (long)Math.Floor((hour + place.LongitudeDeg / 15 - 3) / 24);
                if (today != localDay)
                    (localDay, delay) = (today, ShowerDelay(world.Seed, place, today));
                heating = Math.Cos(Tau * (local - 15 - delay) / 24);
            }
            double speed = Math.Sqrt(east * east + north * north) * AtmosphereWinds.LowerMs;

            var (supply, slope, ocean, warmestSea, ridge) = Supply(world, place, east, north, hour);
            double flux = supply * (.45 + .55 * Unit(speed / 9)) * (1 - .65 * ridge);
            double moist = Unit(.08 + .45 * humid + (.20 + .33 * humid) * flux);
            // Wet and quiet spells travel around the planet in two overlapping waves.
            double wave = .5 + .3 * Math.Sin(Tau * (day / 3.7 - place.LongitudeDeg / 90 + shift)) +
                .2 * Math.Sin(Tau * (day / 2.15 + lat / 73 + slowShift));
            double surge = place.Monsoon * warm * (.3 + .7 * wave) * (.55 + .45 * Unit(speed / 8));
            double instability = Unit((baseline + 3) / 28) * Math.Max(0, heating) * (.25 + .75 * wave);
            double terrain = slope * Unit(speed / 8) * (.15 + .35 * wave);

            // The warm, humid tropics and an active monsoon keep a steady rhythm. Other places have longer quiet spells.
            double wait = Unit(1 - 1.5 * gale * (1 - warm));
            double rhythm = humid * Unit((baseline - 5) / 15) * Math.Max(belt * wait, gale * warm);
            // Where winters are bitter, the short warm season is the rainy one even if it stays cool.
            rhythm = Math.Max(rhythm, .8 * coldPlace * Unit((warm - .35) / .4));
            double activity = Unit((wave - .30 * (1 - dry) - .50 * (1 - dry) * (1 - rhythm)) / .45);
            // Weak lows in sea air bring light rain, and freezing air over warmer sea brings showers of snow.
            double drizzle = .30 * Unit((Math.Abs(lat) - 38) / 5) * Unit(ocean / .4) * wave;
            double seaSnow = Unit((warmestSea - baseline - 4) / 8) * Unit((3 - baseline) / 5) * Unit(ocean / .4);
            double showers = Math.Max(drizzle, .45 * seaSnow * (.4 + .6 * wave)) * Unit((.6 - inland) / .4);

            double calm = 1;
            foreach (double force in (ReadOnlySpan<double>)[frontal, surge * activity, instability * activity,
                terrain * activity, Math.Max(.32 * wave * wave * wave * activity, showers), squall])
                calm *= 1 - Unit(force);
            double lift = 1 - calm;
            return new(usual, season, solar, speed, moist, surge, lift, Math.Max(instability * activity, squall),
                Math.Max(Math.Max(frontal * (1 - .85 * squall), surge), Math.Max(slope, showers)));
        }
    }

    internal static double SolarHour(long hour, double lon)
    {
        double local = (hour + lon / 15) % 24;
        return local < 0 ? local + 24 : local;
    }

    /// <summary>
    /// How many hours later than usual the day's heat makes showers, evenly spread from -2 to 2. Neighbours share it.
    /// </summary>
    private static double ShowerDelay(int seed, in AtmospherePlace place, long day)
    {
        double x = AtmosphereRandom.Share($"{seed}|shower_start|{day}") + place.LongitudeDeg / 90 + place.LatitudeDeg / 45;
        return 4 * Math.Abs(2 * (x - Math.Floor(x)) - 1) - 2;
    }

    private static double Part(byte[] hash, int at) => BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(at)) / 4294967296.0;

    /// <summary>Some years are wetter than others, by up to 18%, and neighbours share them.</summary>
    internal static double YearFactor(int seed, in AtmospherePlace place, long year)
    {
        byte[] hash = AtmosphereRandom.Hash($"{seed}|year_rain|{year}", 8);
        double lon = place.LongitudeDeg * Math.PI / 180, lat = place.LatitudeDeg * Math.PI / 180;
        double value = .6 * Math.Sin(lon + Part(hash, 0) * Tau) * Math.Cos(lat) + .4 * Math.Sin(2 * lat + Part(hash, 4) * Tau);
        return 1 + .18 * Math.Clamp(value / .7, -1, 1);
    }

    /// <summary>A front's rain reaches several hours to either side of its strongest lift.</summary>
    internal static double[] Shield(double[] lift)
    {
        var wide = new double[lift.Length];
        for (int i = 0; i < lift.Length; i++)
        {
            double near = 0;
            for (int k = Math.Max(-9, -i); k <= 9 && i + k < lift.Length; k++)
                near = Math.Max(near, lift[i + k] * (1 - Math.Abs(k) / 10.0));
            wide[i] = Math.Max(lift[i], .5 * near);
        }
        return wide;
    }

    /// <summary>Frontal shield damped in a winter cyclone's warm-sector mild break and post-cold-front dry slot.</summary>
    internal static double[] FrontalLift(double[] lift, double[] warmBreak, double[] drySlot)
    {
        double[] wide = Shield(lift);
        for (int i = 0; i < wide.Length; i++)
            wide[i] *= (1 - .80 * warmBreak[i]) * (1 - .85 * drySlot[i]);
        return wide;
    }

    /// <summary>Air changes with the front, then settles over about half a day.</summary>
    private static void AddAir(double[] change, long first, double at, double size)
    {
        for (int i = (int)Math.Max(0, Math.Floor(at - 2 - first)); i < change.Length; i++)
        {
            double since = first + i - at;
            if (since > 14 * 40)
                break;
            change[i] += size * Unit((since + 2) / 4) * Math.Exp(-Math.Max(0, since) / 14);
        }
    }

    /// <summary>
    /// Takes away a smooth line so that every 15 days average to nothing, and the seasonal average stays the world's own.
    /// </summary>
    private static void Centre(double[] signal)
    {
        int blocks = signal.Length / BlockHours;
        double[] level = new double[blocks], ratio = new double[blocks];
        double Own(int b) => .75 + (b == 0 ? .125 : 0) + (b == blocks - 1 ? .125 : 0);
        for (int b = 0; b < blocks; b++)
        {
            double sum = 0;
            for (int i = b * BlockHours; i < (b + 1) * BlockHours; i++)
                sum += signal[i];
            double below = b > 0 ? .125 : 0, bottom = Own(b) - below * (b > 0 ? ratio[b - 1] : 0);
            ratio[b] = .125 / bottom;
            level[b] = (sum / BlockHours - below * (b > 0 ? level[b - 1] : 0)) / bottom;
        }
        for (int b = blocks - 2; b >= 0; b--)
            level[b] -= ratio[b] * level[b + 1];
        for (int i = 0; i < signal.Length; i++)
        {
            int b = i / BlockHours;
            double part = (i % BlockHours + .5) / BlockHours - .5;
            int next = Math.Clamp(b + Math.Sign(part), 0, blocks - 1);
            signal[i] -= level[b] * (1 - Math.Abs(part)) + level[next] * Math.Abs(part);
        }
    }

    /// <summary>
    /// Shares each year's rain over its wet hours. An hour takes at most a tenth of the year or 100 mm, and the rest
    /// moves to other wet hours. Hours of a year that is cut off are only marked as wet.
    /// </summary>
    private static double[] Amounts(double[] raw, long first, Func<long, double> yearly)
    {
        var mm = new double[raw.Length];
        int at = 0;
        while (at < raw.Length)
        {
            long year = Math.DivRem(first + at, YearHours, out long into);
            if (into < 0)
                (year, into) = (year - 1, into + YearHours);
            int length = (int)Math.Min(YearHours - into, raw.Length - at);
            double budget = yearly(year);
            Span<double> part = mm.AsSpan(at, length);
            ReadOnlySpan<double> weights = raw.AsSpan(at, length);
            at += length;
            if (!(budget > 0))
                continue;
            if (length < YearHours)
            {
                weights.CopyTo(part);
                continue;
            }
            double limit = Math.Min(100, .1 * budget), left = budget;
            var full = new bool[length];
            while (true)
            {
                double sum = 0;
                for (int i = 0; i < length; i++)
                    if (!full[i])
                        sum += weights[i];
                if (!(sum > 0))
                    break;
                double scale = left / sum;
                bool over = false;
                for (int i = 0; i < length; i++)
                    if (!full[i] && weights[i] * scale > limit)
                    {
                        (full[i], over) = (true, true);
                        part[i] = limit;
                        left -= limit;
                    }
                if (over)
                    continue;
                for (int i = 0; i < length; i++)
                    if (!full[i])
                        part[i] = weights[i] * scale;
                break;
            }
        }
        return mm;
    }

    /// <summary>Follows the lower wind back over six steps of 2.5° to see what sea and mountains the air crossed.</summary>
    private static (double Supply, double Upslope, double Ocean, double WarmestSeaC, double Ridge) Supply(
        AtmosphereSystems world, in AtmospherePlace place, double east, double north, long hour)
    {
        double speed = Math.Sqrt(east * east + north * north);
        if (speed < Calm)
            return (0, 0, 0, -999, 0);
        AtmosphereWinds winds = world.Winds;
        AtmosphereGrid grid = winds.Grid;
        var (a, b, share) = AtmosphereSystems.Season(hour);
        double cos = Math.Max(.15, Math.Cos(place.LatitudeDeg * Math.PI / 180));
        double all = 0, delivered = 0, crest = 0, oceans = 0, warmest = -999, nearest = 0;
        for (int step = 6; step >= 1; step--)
        {
            double lat = place.LatitudeDeg - step * CellDeg * north / speed;
            double lon = (place.LongitudeDeg - step * CellDeg * east / speed / cos + 180) % 360;
            int k = Math.Clamp((int)((lat + 90) / CellDeg), 0, Rows - 1) * Columns +
                Math.Min((int)((lon < 0 ? lon + 360 : lon) / CellDeg), Columns - 1);
            double sea = grid.Ocean[k], height = grid.LandElevationM[k] * grid.Land[k];
            double temperature = winds.SeaC[a][k] * (1 - share) + winds.SeaC[b][k] * share + world.MilderC;
            double source = sea * (.35 + .65 * Unit((temperature + 5) / 35)), keep = 1 - .14 * (1 - sea) - sea;
            all = all * keep + source;
            delivered = delivered * keep + source;
            crest *= 1 - sea;
            double higher = Math.Max(crest, Unit((height - place.ElevationM) / 1800));
            delivered = delivered * (1 - .65 * higher) / (1 - .65 * crest);
            crest = higher;
            oceans += sea / 6;
            if (sea > 0)
                warmest = Math.Max(warmest, temperature);
            nearest = height;
        }
        return (all, Unit((place.ElevationM - nearest) / 1200), oceans, warmest, Unit((1 - (all > 0 ? delivered / all : 1)) / .65));
    }

    /// <summary>Every high, low and front that passes, by the hour of its main change.</summary>
    internal static List<Passing> Passings(List<MovingSystem> systems, in AtmospherePlace place, long from, long to)
    {
        Direction site = Direction.At(place.LongitudeDeg, place.LatitudeDeg);
        var found = new List<Passing>();
        foreach (MovingSystem system in systems)
            if (system.Middle.Dot(site) >= Math.Cos(Math.Min(179.9, system.ReachDeg) * Math.PI / 180) &&
                Pass(system, site) is { } pass && pass.Hour >= from && pass.Hour < to)
                found.Add(pass);
        found.Sort(static (a, b) => a.Hour.CompareTo(b.Hour));
        return found;
    }

    private static Passing? Pass(MovingSystem system, Direction site)
    {
        int count = system.Hours.Length, begin = -1, end = -1, peak = 0, warm = -1, cold = -1;
        var felt = new double[count];
        MovingSystem.Position before = default;
        bool wasWarm = false, wasCold = false;
        double warmHour = 0, coldHour = 0, peakWinterHpa = 0;
        WinterDepth? winter = system.Winter;
        for (int k = 0; k < count; k++)
        {
            ref readonly SystemHour hour = ref system.Hours[k];
            MovingSystem.Position at = MovingSystem.Locate(hour, site);
            double core = system.Core(at.Distance).Share;
            double extra = winter is { } w ? -w.Hpa[k] * MovingSystem.Bowl(at.Distance, w.RadiusDeg).Share : 0;
            peakWinterHpa = Math.Max(peakWinterHpa, extra);
            felt[k] = Math.Abs(system.PeakHpa * hour.Strength * core + system.Trough(hour, at, core)) + extra;
            if (felt[k] > felt[peak])
                peak = k;
            bool fronts = system.IsLow && hour.HasFronts;
            bool deepWinter = winter is { } wd && wd.Hpa[k] < -2;
            bool alongWarm = fronts && (deepWinter ? MovingSystem.AlongWinterWarm(at, winter!.RadiusDeg) : system.AlongWarm(at));
            bool alongCold = fronts && (deepWinter ? MovingSystem.AlongWinterCold(at, winter!.RadiusDeg) : system.AlongCold(at));
            if (felt[k] >= 1 || alongWarm && Math.Abs(at.WarmAhead) <= MovingSystem.WarmHalfWidth ||
                alongCold && Math.Abs(at.ColdAhead) <= MovingSystem.ColdHalfWidth)
            {
                if (begin < 0)
                    begin = k;
                end = k;
            }
            if (k > 0 && system.IsLow)
            {
                if (warm < 0 && before.WarmAhead > 0 && at.WarmAhead <= 0 && (wasWarm || alongWarm))
                    (warm, warmHour) = (k - 1, Crossing(k - 1, before.WarmAhead, at.WarmAhead));
                if (cold < 0 && before.ColdAhead > 0 && at.ColdAhead <= 0 && (wasCold || alongCold))
                    (cold, coldHour) = (k - 1, Crossing(k - 1, before.ColdAhead, at.ColdAhead));
            }
            (before, wasWarm, wasCold) = (at, alongWarm, alongCold);
        }
        if (begin < 0 || felt[peak] < 2 && warm < 0 && cold < 0)
            return null;

        double when = system.FirstHour + peak, change = 0;
        double winterScale = 1 + .35 * Math.Clamp(peakWinterHpa / 20.0, 0, 1);
        if (cold >= 0)
            (when, change) = (coldHour, -system.Hours[cold].ContrastC * system.ContrastShare * winterScale);
        else if (warm >= 0)
            (when, change) = (warmHour, system.Hours[warm].ContrastC * system.ContrastShare * winterScale);
        else if (peak > 0 && peak < count - 1 && felt[peak - 1] - 2 * felt[peak] + felt[peak + 1] is var bend && Math.Abs(bend) > 1e-12)
            when += Math.Clamp(.5 * (felt[peak - 1] - felt[peak + 1]) / bend, -.5, .5);
        return new(system, when, warm >= 0 ? warmHour : null, cold >= 0 ? coldHour : null,
            system.FirstHour + begin, system.FirstHour + end + 1, change);

        double Crossing(int k, double ahead, double behind) =>
            system.FirstHour + k + (ahead - behind > 1e-12 ? ahead / (ahead - behind) : .5);
    }
}

/// <summary>Pressure and wind at a place: the base wind of the season plus every passing high and low.</summary>
internal sealed class SiteAir
{
    internal required double[] Pressure, Passing, LowEast, LowNorth, HighEast, HighNorth, WindMs, WindFrom, HighMs;
    /// <summary>The lower wind without the drifting background. Rain reads this one, so that the background leaves rain alone.</summary>
    internal required double[] RainEast, RainNorth;
    /// <summary>How hard the most important system lifts the air.</summary>
    internal required double[] Lift;
    internal required double[] Squall, WarmBreak, DrySlot, WinterShield, WinterDropHpa;

    internal double[] HighFrom()
    {
        var from = new double[HighEast.Length];
        for (int i = 0; i < from.Length; i++)
            from[i] = (Math.Atan2(-HighEast[i], -HighNorth[i]) * 180 / Math.PI + 360) % 360;
        return from;
    }

    /// <summary>A system that only brushes past with no pressure change and no front is left out, as offline.</summary>
    private static bool Reaches(MovingSystem system, Direction site)
    {
        foreach (ref readonly SystemHour hour in system.Hours.AsSpan())
        {
            MovingSystem.Position at = MovingSystem.Locate(hour, site);
            double core = system.Core(at.Distance).Share;
            if (Math.Abs(system.PeakHpa * hour.Strength * core + system.Trough(hour, at, core)) > 1e-6 ||
                system.IsLow && (system.InWarm(at) || system.InCold(at)))
                return true;
        }
        return false;
    }

    /// <param name="background">Whether to add the drifting background. Lift and rain never need it.</param>
    internal static SiteAir Read(AtmosphereSystems world, List<MovingSystem> systems, in AtmospherePlace place, long first, int count, bool background = true)
    {
        AtmosphereWinds winds = world.Winds;
        WindRules rules = world.Rules;
        var spot = new GridSpot(place.LongitudeDeg, place.LatitudeDeg);
        double[] Four(Func<WindDate, double[]> part, bool wind = true)
        {
            var values = new double[4];
            for (int n = 0; n < 4; n++)
                values[n] = spot.Of(part(winds.Dates[n]), wind);
            return values;
        }
        double[] usual = Four(d => d.Surface, false);
        double[] east = Four(d => d.SurfaceWind.East), north = Four(d => d.SurfaceWind.North);
        double[]? ease = rules.SouthEase ? Array.ConvertAll(winds.SouthEase, e => spot.Of(e, true)) : null;
        double[] lowEast = Four(d => d.LowerWind.East), lowNorth = Four(d => d.LowerWind.North);
        double[] highEast = Four(d => d.UpperWind.East), highNorth = Four(d => d.UpperWind.North);
        double drag = spot.Of(winds.SurfaceDrag), lowDrag = spot.Of(winds.LowerDrag), highDrag = spot.Of(winds.UpperDrag);

        double[] pressure = new double[count], passing = new double[count], lift = new double[count], best = new double[count];
        double[] u = new double[count], v = new double[count], lowU = new double[count], lowV = new double[count];
        double[] highU = new double[count], highV = new double[count];
        Direction site = Direction.At(place.LongitudeDeg, place.LatitudeDeg);
        var (siteEast, siteNorth) = site.Basis();
        double sin = Math.Sin(place.LatitudeDeg * Math.PI / 180);
        foreach (MovingSystem system in systems)
        {
            if (system.Middle.Dot(site) < Math.Cos(Math.Min(179.9, system.ReachDeg) * Math.PI / 180) || !Reaches(system, site))
                continue;
            for (int k = (int)Math.Max(0, first - system.FirstHour); k < system.Hours.Length; k++)
            {
                long i = system.FirstHour + k - first;
                if (i >= count)
                    break;
                ref readonly SystemHour hour = ref system.Hours[k];
                MovingSystem.Position at = MovingSystem.Locate(hour, site);
                var (core, fall) = system.Core(at.Distance);
                double trough = system.Trough(hour, at, core), dip = system.PeakHpa * hour.Strength * core + trough;
                // The outermost edge of a high is left out, as offline.
                if (!system.IsLow && Math.Abs(dip) < 1e-8)
                    continue;
                if (core == 0 && Math.Abs(dip) < 1e-12 && !system.InWarm(at) && !system.InCold(at))
                    continue;
                double steep = system.PeakHpa * hour.Strength * (fall / system.RadiusDeg);
                double troughSlope = MovingSystem.TroughSlope(trough, at);
                Direction normal = MovingSystem.ColdNormal(hour);
                double slopeEast = steep * at.Away.Dot(siteEast) + troughSlope * normal.Dot(siteEast);
                double slopeNorth = steep * at.Away.Dot(siteNorth) + troughSlope * normal.Dot(siteNorth);
                passing[i] += dip;
                var wind = AtmosphereWinds.Wind(slopeEast, slopeNorth, drag, sin);
                (u[i], v[i]) = (u[i] + wind.East, v[i] + wind.North);
                wind = AtmosphereWinds.Wind(rules.LowerSlope * slopeEast, rules.LowerSlope * slopeNorth, lowDrag, sin);
                (lowU[i], lowV[i]) = (lowU[i] + wind.East, lowV[i] + wind.North);
                wind = AtmosphereWinds.Wind(rules.UpperSlope * slopeEast, rules.UpperSlope * slopeNorth, highDrag, sin);
                (highU[i], highV[i]) = (highU[i] + wind.East, highV[i] + wind.North);

                double up = 0;
                if (system.IsLow)
                {
                    if (hour.HasFronts)
                        up = Math.Max(system.InWarm(at) ? MovingSystem.WarmLift(hour, at, system.FrontStrength) : 0,
                            system.InCold(at) ? system.ColdLift(hour, at, system.FrontStrength) : 0);
                    if (up == 0 && Math.Abs(dip) >= 1)
                        up = .20 * (hour.Strength * hour.Turning) * core;
                }
                double weight = Math.Abs(dip) + 4 * up;
                if (weight > best[i] && (Math.Abs(dip) >= .5 || up >= .05))
                    (best[i], lift[i]) = (weight, up);
            }
        }

        double[] rainU = lowU, rainV = lowV, drifting = new double[count];
        double[] squall = new double[count], warmBreak = new double[count], drySlot = new double[count];
        double[] winterShield = new double[count], winterDrop = new double[count];
        if (background && rules.Background > 0)
        {
            (rainU, rainV) = ((double[])lowU.Clone(), (double[])lowV.Clone());
            double[] slopeEast = new double[count], slopeNorth = new double[count];
            world.Background.Add(rules.Background, place.LongitudeDeg, place.LatitudeDeg, first, drifting, slopeEast, slopeNorth);
            for (int i = 0; i < count; i++)
            {
                var wind = AtmosphereWinds.Wind(slopeEast[i], slopeNorth[i], drag, sin);
                (u[i], v[i]) = (u[i] + wind.East, v[i] + wind.North);
                wind = AtmosphereWinds.Wind(rules.LowerSlope * slopeEast[i], rules.LowerSlope * slopeNorth[i], lowDrag, sin);
                (lowU[i], lowV[i]) = (lowU[i] + wind.East, lowV[i] + wind.North);
            }
        }

        foreach (MovingSystem system in systems)
        {
            if (system.Winter is not { } winter || system.Middle.Dot(site) < Math.Cos(Math.Min(179.9, system.ReachDeg) * Math.PI / 180))
                continue;
            if (background && ReferenceEquals(rainU, lowU))
                (rainU, rainV) = ((double[])lowU.Clone(), (double[])lowV.Clone());
            for (int k = (int)Math.Max(0, first - system.FirstHour); k < system.Hours.Length && system.FirstHour + k - first < count; k++)
            {
                int i = (int)(system.FirstHour + k - first);
                if (winter.Hpa[k] == 0)
                    continue;
                MovingSystem.Position at = MovingSystem.Locate(system.Hours[k], site);
                var (share, fall) = MovingSystem.Bowl(at.Distance, winter.RadiusDeg);
                // Computed even when background is false so SiteSky.Wide matches colony skies.
                var ww = MovingSystem.WinterAt(system.Hours[k], at, winter.RadiusDeg, winter.Hpa[k], place.LatitudeDeg);
                double strat = Math.Max(ww.WarmLift, Math.Max(ww.ColdLift * (1 - .85 * ww.Squall), ww.WrapLift));
                if (strat > lift[i])
                    lift[i] = strat;
                squall[i] = Math.Max(squall[i], ww.Squall);
                warmBreak[i] = Math.Max(warmBreak[i], ww.WarmBreak);
                drySlot[i] = Math.Max(drySlot[i], ww.DrySlot);
                winterShield[i] = Math.Max(winterShield[i], Math.Max(ww.WarmLift, ww.WrapLift));
                winterDrop[i] = Math.Max(winterDrop[i], -winter.Hpa[k] * share);
                if (!background || share == 0)
                    continue;
                drifting[i] += winter.Hpa[k] * share;
                double steep = winter.Hpa[k] * fall / winter.RadiusDeg, slopeEast = steep * at.Away.Dot(siteEast), slopeNorth = steep * at.Away.Dot(siteNorth);
                var wind = AtmosphereWinds.Wind(slopeEast, slopeNorth, drag, sin);
                (u[i], v[i]) = (u[i] + wind.East, v[i] + wind.North);
                var lowWind = AtmosphereWinds.Wind(rules.LowerSlope * slopeEast, rules.LowerSlope * slopeNorth, lowDrag, sin);
                (lowU[i], lowV[i]) = (lowU[i] + lowWind.East, lowV[i] + lowWind.North);
                (rainU[i], rainV[i]) = (rainU[i] + lowWind.East, rainV[i] + lowWind.North);
                wind = AtmosphereWinds.Wind(rules.UpperSlope * slopeEast, rules.UpperSlope * slopeNorth, highDrag, sin);
                (highU[i], highV[i]) = (highU[i] + wind.East, highV[i] + wind.North);
            }
        }

        double[] speed = new double[count], from = new double[count], highSpeed = new double[count];
        for (int i = 0; i < count; i++)
        {
            var (a, b, share) = AtmosphereSystems.Season(first + i);
            double Mix(double[] x) => x[a] * (1 - share) + x[b] * share;
            pressure[i] = Mix(usual) + passing[i] + drifting[i];
            u[i] += Mix(east);
            v[i] += Mix(north);
            if (ease != null)
                v[i] += AtmosphereWinds.SouthSeason(first + i) * Mix(ease);
            double usualEast = Mix(lowEast), usualNorth = Mix(lowNorth);
            lowU[i] += usualEast;
            lowV[i] += usualNorth;
            if (rainU != lowU)
                (rainU[i], rainV[i]) = (rainU[i] + usualEast, rainV[i] + usualNorth);
            highU[i] += Mix(highEast);
            highV[i] += Mix(highNorth);
            double size = Math.Sqrt(u[i] * u[i] + v[i] * v[i]);
            speed[i] = size * AtmosphereWinds.SurfaceMs;
            highSpeed[i] = Math.Sqrt(highU[i] * highU[i] + highV[i] * highV[i]) * AtmosphereWinds.UpperMs;
            double turn = Math.Atan2(-u[i], -v[i]) * 180 / Math.PI;
            from[i] = size < .08 ? double.NaN : turn < 0 ? turn + 360 : turn;
        }
        return new()
        {
            Pressure = pressure, Passing = passing, LowEast = lowU, LowNorth = lowV, HighEast = highU, HighNorth = highV,
            WindMs = speed, WindFrom = from, HighMs = highSpeed, Lift = lift, RainEast = rainU, RainNorth = rainV,
            Squall = squall, WarmBreak = warmBreak, DrySlot = drySlot, WinterShield = winterShield, WinterDropHpa = winterDrop,
        };
    }
}
