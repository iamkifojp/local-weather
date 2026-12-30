// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using static System.Math;

namespace PlanetsmithLocalWeather;

/// <summary>A storm at one of its six-hourly fixes.</summary>
/// <param name="WindMs">Strongest wind anywhere in it.</param>
/// <param name="SizeDeg">How wide it has grown. <see cref="AtmosphereStormWinds"/> turns this into real widths.</param>
/// <param name="Northern">0 for a tropical storm to 1 once it has become a mid-latitude one.</param>
internal readonly record struct StormFix(
    long Tick, double Longitude, double Latitude, double East, double North, double WindMs, double SizeDeg, double Northern, double Land, double Damp);

/// <summary>One typhoon from birth to its end.</summary>
internal sealed class AtmosphereStorm
{
    internal const int Hour = 2500, Step = 6 * Hour;
    /// <summary>Degrees moved in an hour at one metre per second, on the game's quick clock.</summary>
    internal const double Pace = .0324;

    /// <summary>One piece of the cooled sea and dried air it leaves behind.</summary>
    internal readonly record struct Trace(long Tick, Direction At, double Cooled, double Dried, double SeaWidth, double AirWidth);

    internal required ulong Id { get; init; }
    internal required string Name { get; init; }
    internal required StormFix[] Path { get; init; }
    /// <summary>When it met a stronger storm and ended, if it did.</summary>
    internal long? Death { get; set; }
    internal Trace[] Trail { get; set; } = [];
    /// <summary>Everything in <see cref="Trail"/> can only be felt within this distance of this point.</summary>
    internal Direction TrailMiddle { get; set; }
    internal double TrailReach { get; set; }
    /// <summary>Its centre at every whole hour from <see cref="FirstHour"/>.</summary>
    internal Direction[] Hours { get; private set; } = [];
    internal long FirstHour { get; private set; }

    internal long Start => Path[0].Tick;
    internal long End => Path[^1].Tick;
    /// <summary>Fixes up to the meeting that ended it.</summary>
    internal int Shown => Death is { } death ? (int)Min(Path.Length, (death - Start) / Step + 1) : Path.Length;

    /// <summary>When it is gone, by itself or in that meeting.</summary>
    internal long ShownEnd => Path[Shown - 1].Tick;

    internal static long HourAfter(long tick) => -FloorDiv(-tick, Hour);
    private static long FloorDiv(long a, long b) => a >= 0 ? a / b : -((b - 1 - a) / b);

    internal void MarkHours()
    {
        FirstHour = HourAfter(Start);
        Hours = new Direction[FloorDiv(End, Hour) - FirstHour + 1];
        for (int i = 0; i < Hours.Length; i++)
            Hours[i] = CentreAt((FirstHour + i) * Hour);
    }

    internal Direction CentreAt(long tick)
    {
        ref readonly StormFix fix = ref Path[(tick - Start) / Step];
        long left = (tick - Start) % Step;
        if (left == 0)
            return Direction.At(fix.Longitude, fix.Latitude);
        var (lon, lat, _, _) = Move(fix.Longitude, fix.Latitude, fix.East, fix.North, 6 * (left / (double)Step) * Pace);
        return Direction.At(lon, lat);
    }

    internal double WindAt(long tick)
    {
        long left = (tick - Start) % Step, at = (tick - Start) / Step;
        double wind = Path[at].WindMs;
        return left == 0 ? wind : wind + left / (double)Step * (Path[at + 1].WindMs - wind);
    }

    /// <summary>Along a great circle. Returns the new place and the same motion seen from there.</summary>
    internal static (double Lon, double Lat, double East, double North) Move(double lon, double lat, double east, double north, double factor)
    {
        double speed = Sqrt(east * east + north * north);
        if (speed == 0)
            return (lon, lat, east, north);
        var (s, c) = SinCos(speed * factor * PI / 180);
        var (sl, cl) = SinCos(lat * PI / 180);
        double e = east / speed, n = north / speed, up = sl * c + cl * s * n;
        double turn = Atan2(e * s, cl * c - sl * s * n), heading = Atan2(e * cl, n * cl * c - sl * s);
        double x = (lon + turn * 180 / PI + 180) % 360;
        return ((x < 0 ? x + 360 : x) - 180, Asin(Clamp(up, -1, 1)) * 180 / PI, speed * Sin(heading), speed * Cos(heading));
    }

    /// <summary>Distance in degrees. Exact for near places too.</summary>
    internal static double Distance(Direction a, Direction b) => 2 * Asin(Min(1, (a - b).Length / 2)) * 180 / PI;
}

/// <summary>
/// Every typhoon of a world, in order of birth from 40 days before year 0. Each one cools the sea and dries the air for those
/// that follow, so years can only be worked out in order. Asking again, or for an earlier year, costs nothing.
/// Repeats the accepted offline storms (tools/atmosphere/start_c2b.py) with <see cref="WindRules.Frozen"/>. Uses no game objects. Safe on any thread.
/// </summary>
internal sealed class AtmosphereStorms
{
    internal const int Day = 24 * AtmosphereStorm.Hour, YearDays = 60;
    private const int Hour = AtmosphereStorm.Hour, WarmUp = 40, Longest = 336;
    private const double Meet = 9;

    // How sea, shear and age set a storm's strength. Fitted on real typhoons, see docs/atmosphere/3e-earth.md.
    private const double Warm = 20.76, Cool = 22.19, ShearWidth = 13.12, Grow = 114.7, Cold = .0019, Tear = .0194, Settle = .0127, Top = 125.8,
        Spread = 3.839, Turn = .9, NorthernMs = 30, Spent = 13, Gust = 13.5, Span = 370, Vary = .6, Wane = .05, SpinDeg = 6, Curl = 2.8,
        PeakMs = 108, Carry = 1.5, Pole = .14;

    private static readonly double Memory = Exp(-6d / 12);
    private static readonly double MeetCos = Cos(Meet * PI / 180);

    private readonly record struct Meeting(long Tick, AtmosphereStorm One, AtmosphereStorm Two);
    private sealed class ByTime : IComparer<Meeting>
    {
        public int Compare(Meeting a, Meeting b) => a.Tick != b.Tick ? a.Tick.CompareTo(b.Tick) :
            string.CompareOrdinal(a.One.Name, b.One.Name) is not 0 and var c ? c : string.CompareOrdinal(a.Two.Name, b.Two.Name);
    }

    private readonly object gate = new();
    private readonly WindRules rules;
    private readonly AtmosphereStormSea sea;
    private readonly AtmosphereStormBirths births;
    private readonly AtmosphereSystems systems;
    private readonly int seed;
    private readonly double apartCos;
    private readonly List<AtmosphereStorm> all = [], living = [], trails = [];
    private readonly PriorityQueue<Meeting, Meeting> meetings = new(new ByTime());
    private readonly Dictionary<(bool, int, int, long), double> phases = [];
    private readonly Dictionary<int, (MovingSystem System, int At)[][]> lows = [];
    private int nextDay = -WarmUp;
    // The planet check's last safety limits. They touch about one storm in a thousand on extreme planets.
    private const double HighPeakMs = 98, PeakRoomMs = 2;
    private readonly bool guard;
    /// <summary>The player's settings. A storm keeps those of its birth.</summary>
    internal TyphoonHistory History { get; } = TyphoonHistory.Normal;

    /// <summary>How many storms so far faded before the equator, had their strongest wind eased, or came after a year was full.</summary>
    internal (int Turned, int Eased, int Refused) Guards { get; private set; }

    internal AtmosphereStormBirths Births => births;
    internal AtmosphereStormSea Sea => sea;

    /// <summary>What the planet check multiplied every chance by. Unlimited typhoons go without it.</summary>
    internal double Eased { get; init; } = 1;

    /// <param name="ordinary">The planet's own winds for passing lows, when typhoons read an eased copy.</param>
    /// <param name="guard">Whether the safety limits apply. Only <see cref="PlanetCheck"/> asks for them.</param>
    internal AtmosphereStorms(AtmosphereWinds winds, AtmosphereTiles tiles, int seed, WindRules? rules = null, AtmosphereWinds? ordinary = null, bool guard = false)
    {
        this.guard = guard;
        this.rules = rules ?? WindRules.Current;
        this.seed = seed;
        apartCos = Cos(this.rules.StormApartDeg * PI / 180);
        sea = new(winds);
        births = new(tiles, winds.Grid, sea, this.rules.StormLate, this.rules.StormRise);
        // Its own copy, so that dropping past years never touches the weather a colony is using.
        systems = new(ordinary ?? winds, seed, this.rules with { Winter = 0 });
    }

    /// <summary>The same sea and rules with other typhoon settings. Works its storms out again from the beginning.</summary>
    internal AtmosphereStorms(AtmosphereStorms planet, TyphoonHistory history)
    {
        (guard, rules, seed, apartCos, sea, births, History) = (planet.guard, planet.rules, planet.seed, planet.apartCos, planet.sea, planet.births, history);
        Eased = planet.Eased;
        systems = new(planet.systems.Winds, seed, planet.systems.Rules);
    }

    /// <summary>
    /// Every storm born from the start of year 0 to the end of a year, with every meeting that can still end one of them
    /// settled. The list holds later storms too if they are already known.
    /// </summary>
    internal AtmosphereStorm[] Through(int year)
    {
        lock (gate)
        {
            // A storm lives two weeks, so none born later than that can meet one of this year.
            int end = (year + 1) * YearDays + Longest / 24 + 1;
            if (nextDay < end)
            {
                RunTo(end);
                SettleTo((long)end * Day);
            }
            return [.. all.FindAll(s => s.Start >= 0 && s.Start < (year + 1L) * YearDays * Day)];
        }
    }

    /// <summary>Drops what is only needed while storms are being made. It comes back by itself, with the same values.</summary>
    internal void Rest()
    {
        lock (gate)
        {
            lows.Clear();
            systems.ForgetAll();
        }
    }

    /// <summary>For the comparison with the offline run, which stops on this day and leaves later meetings open.</summary>
    internal AtmosphereStorm[] Until(int day)
    {
        lock (gate)
        {
            RunTo(day);
            return [.. all.FindAll(s => s.Start >= 0)];
        }
    }

    private void RunTo(int end)
    {
        var draws = new List<(long Tick, int Region, ulong Id)>();
        Span<double> cooled = stackalloc double[64];
        for (; nextDay < end; nextDay++)
        {
            int date = (nextDay % YearDays + YearDays) % YearDays;
            draws.Clear();
            for (int r = 0; r < births.Regions.Length; r++)
                if (births.Plain[r * YearDays + date] > 0)
                {
                    string key = string.Create(CultureInfo.InvariantCulture, $"{seed}:{births.Regions[r].Region}:{nextDay}:");
                    draws.Add(((long)nextDay * Day + (long)(AtmosphereRandom.Number(key + "opp_tick") % Day), r, AtmosphereRandom.Number(key + "opp_id")));
                }
            draws.Sort();
            foreach (var (tick, r, id) in draws)
                Try(tick, r, id, date, cooled);
        }
        ForgetLows((int)((nextDay + YearDays * 1000L) / YearDays - 1000));
    }

    private void Try(long tick, int r, ulong id, int date, Span<double> cooled)
    {
        var (region, first, end) = births.Regions[r];
        string name = id.ToString(CultureInfo.InvariantCulture);
        double Draw(string tag) => AtmosphereRandom.Share(string.Create(CultureInfo.InvariantCulture, $"{seed}:{tick}:{region}:{name}:{tag}"));
        double chance = Draw("opp");
        TyphoonDial dial = History.At(tick);
        bool limited = dial.Many != TyphoonNumber.Unlimited;
        double rate = rules.StormRate * dial.Chance / (limited ? 1 : Eased);
        if (chance >= Min(.95, rate * births.Plain[r * YearDays + date]))
            return;
        SettleTo(tick);
        living.RemoveAll(s => s.Death != null || s.End <= tick);
        trails.RemoveAll(s =>
        {
            if (s.Trail.Length > 0 && s.Trail[^1].Tick >= tick - rules.StormOldestH * (long)Hour)
                return false;
            s.Trail = [];      // too old to be felt by any later storm
            return true;
        });

        double sum = 0;
        for (int p = first; p < end; p++)
        {
            int centre = births.Patches[p].Centre;
            var (dt, dq) = Trailed(Direction.At(births.Longitude(centre), births.Latitude(centre)), tick);
            sum += cooled[p - first] = births.Chance(p, date, dt, dq);
        }
        if (chance >= Min(.95, rate * sum))
            return;
        double target = Draw("loc") * sum, passed = 0;
        int pick = first;
        for (; pick < end - 1; pick++)
            if ((passed += cooled[pick - first]) > target)
                break;
        int[] tiles = births.Patches[pick].Tiles;
        int tile = tiles[(int)(Draw("tile") * tiles.Length)];
        double lon = births.Longitude(tile), lat = births.Latitude(tile);
        Direction at = Direction.At(lon, lat);
        foreach (AtmosphereStorm s in living)
            if (s.CentreAt(tick).Dot(at) > apartCos)
                return;

        if (guard && limited && Full(tick))
        {
            Guards = Guards with { Refused = Guards.Refused + 1 };
            return;
        }
        var storm = new AtmosphereStorm { Id = id, Name = name, Path = Travel(name, lon, lat, tick) };
        storm.MarkHours();
        LeaveTrail(storm);
        if (storm.Trail.Length > 0)
            trails.Add(storm);
        foreach (AtmosphereStorm s in living)
        {
            long from = FloorHour(tick) + 1, stop = AtmosphereStorm.HourAfter(Min(storm.End, s.End));
            for (long hour = from; hour < stop; hour++)
                if (storm.Hours[hour - storm.FirstHour].Dot(s.Hours[hour - s.FirstHour]) > MeetCos)
                {
                    var meeting = new Meeting(hour * Hour, s, storm);
                    meetings.Enqueue(meeting, meeting);
                    break;
                }
        }
        living.Add(storm);
        all.Add(storm);
    }

    /// <summary>Whether this year already has all the storms it may have. They are kept in order of birth.</summary>
    private bool Full(long tick)
    {
        const long year = YearDays * (long)Day;
        int born = 0;
        for (int i = all.Count - 1; tick >= 0 && i >= 0 && all[i].Start >= tick / year * year; i--)
            born++;
        return born >= PlanetCheck.MostStorms;
    }

    private static long FloorHour(long tick) => (tick - AtmosphereStormSea.Mod(tick, Hour)) / Hour;

    /// <summary>When two storms come within 9°, the weaker one ends and its later trail never happened.</summary>
    private void SettleTo(long tick)
    {
        while (meetings.TryPeek(out Meeting next, out _) && next.Tick <= tick)
        {
            meetings.Dequeue();
            var (when, one, two) = next;
            if (one.Death != null || two.Death != null)
                continue;
            double p = one.WindAt(when), q = two.WindAt(when);
            AtmosphereStorm loser = p < q || p == q && one.Id > two.Id ? one : two;
            loser.Death = when;
            loser.Trail = Array.FindAll(loser.Trail, t => t.Tick <= when);
        }
    }

    private static void LeaveTrail(AtmosphereStorm storm)
    {
        var trail = new List<AtmosphereStorm.Trace>();
        Direction middle = default;
        foreach (StormFix f in storm.Path)
        {
            if (f.Land >= .8 || f.WindMs <= 10)
                continue;
            double slow = Clamp(5 / Max(Sqrt(f.East * f.East + f.North * f.North), 2), .55, 2.2), strong = (f.WindMs - 10) / 35;
            Direction at = Direction.At(f.Longitude, f.Latitude);
            middle += at;
            trail.Add(new(f.Tick, at, Clamp(2.8 * Pow(strong, 1.8) * slow * (1 - f.Land), 0, 5.5),
                Clamp(.24 * Pow(strong, 1.2) * (1 - .5 * f.Land), 0, .32), Clamp(.55 * f.SizeDeg, 1.5, 4.5), Clamp(.7 * f.SizeDeg, 2, 5.5)));
        }
        if (trail.Count == 0)
            return;
        storm.TrailMiddle = middle = middle.Length > 1e-8 ? middle.Unit : trail[0].At;
        foreach (AtmosphereStorm.Trace t in trail)
            storm.TrailReach = Max(storm.TrailReach, AtmosphereStorm.Distance(t.At, middle) + 2.5 * t.AirWidth);
        storm.Trail = [.. trail];
    }

    /// <summary>How far earlier storms have cooled the sea and dried the air here.</summary>
    private (double Cooled, double Dried) Trailed(Direction place, long tick)
    {
        double cooled = 0, dried = 0;
        foreach (AtmosphereStorm storm in trails)
        {
            if (AtmosphereStorm.Distance(place, storm.TrailMiddle) > storm.TrailReach + 1e-6)
                continue;
            double mostCooled = 0, mostDried = 0;
            foreach (ref readonly AtmosphereStorm.Trace t in storm.Trail.AsSpan())
            {
                double age = (tick - t.Tick) / (double)Hour;
                if (!(age > 0))
                    break;
                if (age > rules.StormOldestH || (place - t.At).Length * 180 / PI > 2.5 * t.AirWidth)
                    continue;
                double d = AtmosphereStorm.Distance(place, t.At);
                if (d <= 2.5 * t.SeaWidth)
                    mostCooled = Max(mostCooled, t.Cooled * Exp(-.5 * (d / t.SeaWidth) * (d / t.SeaWidth) - age / rules.StormSeaDecayH));
                if (d <= 2.5 * t.AirWidth)
                    mostDried = Max(mostDried, t.Dried * Exp(-.5 * (d / t.AirWidth) * (d / t.AirWidth) - age / rules.StormAirDecayH));
            }
            (cooled, dried) = (cooled + mostCooled, dried + mostDried);
        }
        return (Min(cooled, 6), Min(dried, .4));
    }

    // Passing lows, by hour. Only the years a storm can still reach are kept.
    private (MovingSystem System, int At)[] LowsAt(long hour)
    {
        const int hours = AtmosphereSystems.YearHours;
        int year = (int)((hour + 1000L * hours) / hours - 1000), at = (int)(hour - (long)year * hours);
        if (!lows.TryGetValue(year, out var known))
        {
            var lists = new List<(MovingSystem, int)>[hours];
            foreach (MovingSystem[] born in (MovingSystem[][])[systems.BornIn(year - 1), systems.BornIn(year)])
                foreach (MovingSystem low in born)
                    for (int k = 0; low.IsLow && k < low.Hours.Length; k++)
                        if (low.FirstHour + k - (long)year * hours is >= 0 and < hours and var h)
                            (lists[h] ??= []).Add((low, k));
            lows[year] = known = Array.ConvertAll(lists, l => l == null ? [] : l.ToArray());
        }
        return known[at];
    }

    private void ForgetLows(int year)
    {
        foreach (int known in new List<int>(lows.Keys))
            if (known < year)
                lows.Remove(known);
        // The year before is still needed for lows that live on into this one.
        for (int y = year - 2; y >= year - 100 && systems.Forget(y); y--) { }
    }

    /// <summary>How strongly a passing low's front touches a storm, and the radius of the nearest low.</summary>
    private (double Front, double Radius) Low(Direction place, long tick)
    {
        double front = 0, nearest = 12, radius = 0;
        foreach (var (low, k) in LowsAt((long)Round(tick / (double)Hour)))
        {
            ref readonly SystemHour hour = ref low.Hours[k];
            if (hour.Centre.Dot(place) < .9659)
                continue;
            double d = AtmosphereStorm.Distance(place, hour.Centre);
            if (d < 15)
                front = Max(front, Clamp(hour.Strength * Max(.3, low.FrontStrength) * (1 - d / 15), 0, 1));
            if (d < nearest)
                (nearest, radius) = (d, low.RadiusDeg);
        }
        return (front, radius);
    }

    private double Phase(bool north, int axis, int wave, long knot)
    {
        var key = (north, axis, wave, knot);
        if (!phases.TryGetValue(key, out double phase))
            phases[key] = phase = 2 * PI * AtmosphereRandom.Share(string.Create(CultureInfo.InvariantCulture,
                $"{seed}|{(north ? "True" : "False")}|{(axis == 0 ? "east" : "north")}|{wave}|{knot}"));
        return phase;
    }

    /// <summary>Slow waves in the wind that all storms of a region share.</summary>
    private (double East, double North) Regional(double lon, double lat, long tick)
    {
        double edge = Clamp(Min(Abs(lat) / 8, (45 - Abs(lat)) / 15), 0, 1), gain = edge * edge * (3 - 2 * edge);
        if (gain == 0)
            return (0, 0);
        double Sum(int axis)
        {
            double sum = 0;
            foreach (var (wave, days) in ((int, int)[])[(4, 10), (7, 6)])
            {
                double time = tick / (days * (double)Day), angle = wave * lon * PI / 180;
                long knot = (long)Floor(time);
                double f = .5 - .5 * Cos(PI * (time - knot));
                sum += (1 - f) * Sin(angle + Phase(lat >= 0, axis, wave, knot)) + f * Sin(angle + Phase(lat >= 0, axis, wave, knot + 1));
            }
            return sum;
        }
        return (gain * 1.15 * Sum(0), gain * .80 * Sum(1));
    }

    /// <summary>The motion a storm settles toward.</summary>
    private static (double East, double North) Steer(double lat, in StormFlow w, double wind, double size, double east, double north)
    {
        double away = Abs(lat), side = Sign(lat), f = Abs(Sin(lat * PI / 180)), g = .14 * Exp(-(lat / 10) * (lat / 10)), old = Sqrt(.06 * .06 + g * g);
        double strip = (1 - Clamp((away - 25) / 10, 0, 1)) * (Max(0, old - .025) / Sqrt(f * f + old * old)) * Max(0, -w.East);
        double c = Cos(PI * Min(away, 16) / 32), lowEast = w.East - .35 * Min(w.East, 0) * c * c;
        double lowNorth = w.North + side * Min(strip, Max(0, -side * w.North));
        // Strong storms stand taller and feel more of the upper wind.
        double highEast = .20 + .12 * Clamp((wind - 15) / 40, 0, 1);
        double highNorth = Max(.375 + .125 * Cos(PI * Clamp((away - 10) / 10, 0, 1)), highEast);
        double drift = 2 * Clamp(1 + .08 * (size - 4.5), .85, 1.35);
        return (lowEast + highEast * (w.HighEast - lowEast) + east - .6 * drift * Tanh(away / 5),
            lowNorth + highNorth * (w.HighNorth - lowNorth) + north + .8 * drift * Tanh(lat / 5) + side * Min(3, Pole * Max(0, away - 17)));
    }

    private struct State
    {
        internal double Wind, Size, Northern, Dry, NorthernHours;
        internal int Age;
    }

    private static double Moist(double damp) => Clamp((damp - .28) / .30, 0, 1);

    /// <summary>Six hours of growth or decay.</summary>
    private static void Advance(ref State s, in StormAir air, double front, double lat, double vigour, double life, double strength)
    {
        const double dt = 6;
        double land = air.Land, sst = air.SeaC, q = air.Damp, shear = air.ShearMs, v = s.Wind, away = Abs(lat), phase = s.Northern, next = v;
        bool water = !double.IsNaN(sst), wet = land < 1 && water;
        double dry = Clamp((.70 - q) / .45, 0, 1);
        double relief = Min(front > .25 && away > 24 && wet && sst < 26 ? .6 : 1, 1 - .65 * phase * Moist(q));
        if (wet)
        {
            double support = sst >= 26 ? Warm + (Top - Warm) * Clamp((sst - 26) / 6, 0, 1) : Warm * Clamp((sst - Cool) / (26 - Cool), 0, 1);
            double hard = Max(0, shear - 6) * (.7 + .6 * dry) / ShearWidth;
            double target = (1 + (vigour - 1) * Spread) * support * (.45 + .55 * Pow(Clamp((q - .15) / .70, 0, 1), .7)) / (1 + hard * hard);
            if (target > PeakMs - 30)
                target = PeakMs - 30 * Exp(-(target - PeakMs + 30) / 30);
            target *= Pow(Min(1, away / SpinDeg), Curl) * strength;
            target = Max(target, NorthernMs * phase * Exp(-s.NorthernHours / (Spent * Pow(life / Span, Carry / Vary))));
            double fresh = 1 / (1 + Pow(s.Age / life, 4));
            target *= fresh;
            if (target > v)
                next = v + (target - v) * (1 - Exp(-dt / Grow)) * (1 - land);
            else
            {
                double loss = Settle + Cold * Max(0, 26 - sst) * relief + Tear * Max(0, (shear - 14) / 10) * (.5 + dry) * relief * (1 - phase) +
                    .010 * Max(0, .55 - q) + Wane * (1 - fresh);
                next = target + (v - target) * Exp(-loss * dt * (1 - land));
            }
        }
        if (land > 0)
        {
            double floor = 13 * Moist(q) * Exp(-s.Dry / 48);
            next = next > floor ? floor + (next - floor) * Exp(-.095 * land * dt) : next * Exp(-.02 * land * dt);
        }
        s.Wind = Max(0, v + Clamp(next - v, -2 * dt, 1.5 * dt));
        s.Dry = Max(0, s.Dry + dt * land - .5 * dt * (1 - land));
        s.NorthernHours += dt * phase;
        s.Age += (int)dt;

        double cool = water ? Max(0, (24 - sst) / 6) : 0;
        double northern = Clamp(phase + dt / 24 * (.8 * front * (away > 22 ? 1 : .2) + .4 * cool - .15 * (1 - front)), 0, 1);
        double goal = Clamp(4 + (1.2 * Clamp(air.Spin / 1.5, -1, 1.5) + .8 * Clamp(air.Gather / 1.5, -.8, 1.2)) + Clamp(air.Ring / 2.5, -1, 1.5) +
            2.4 * Clamp((away - 12) / 30, 0, 1) + 1.4 * Clamp(s.Age / 240.0, 0, 1) + 2.8 * front * Clamp((away - 15) / 20, .2, 1), 2.2, 11.2);
        if (land > .6 && front < .2)
            goal = .6 * goal + .4 * 2.4;
        s.Size = Clamp(s.Size + Clamp((goal - s.Size) * (1 - Exp(-dt / 60)), -.30, .40), 2, 11.5);

        double push = !water || sst < 26 ? .5 * Clamp((shear - 12) / 15, 0, 1) * Clamp((away - 18) / 10, 0, 1) * Moist(q) : 0;
        if (wet && sst < 26)
            push += Turn * Clamp((26 - sst) / 6, 0, 1) * Clamp((away - 25) / 10, 0, 1);
        s.Northern = Clamp(northern + dt / 24 * push, 0, 1);
    }

    private static double Part(byte[] hash, int n) => BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(4 * n)) / 4294967296.0;

    private StormFix[] Travel(string name, double lon, double lat, long start)
    {
        // What makes this storm different from others: vigour, natural age, passing gusts and its own wandering.
        double vigour = .82 + .36 * AtmosphereRandom.Share($"{seed}:{name}:vigour");
        byte[] span = AtmosphereRandom.Hash($"{seed}|{name}|span", 8), spell = AtmosphereRandom.Hash($"{seed}|{name}|spell", 12);
        TyphoonDial dial = History.At(start);
        double strength = dial.Strength;
        bool limited = guard && dial.Strong != TyphoonStrength.Unlimited;
        double life = Span * Exp(Vary * Sqrt(6) * (Part(span, 0) + Part(span, 1) - 1));
        double GustAt(int h) => Gust * Min(1, h / 48d) * Sqrt(2d / 3) * (Sin(2 * PI * (h / 120d + Part(spell, 0))) +
            Sin(2 * PI * (h / 192d + Part(spell, 1))) + Sin(2 * PI * (h / 312d + Part(spell, 2))));
        var wander = Wander(name);

        var path = new List<StormFix>(57);
        State s = default;
        double oldEast = 0, oldNorth = 0;
        for (int h = 0; h <= Longest; h += 6)
        {
            long tick = start + h * (long)Hour;
            Direction at = Direction.At(lon, lat);
            var spot = new AtmosphereStormSea.Spot(lon, lat);
            StormFlow flow = sea.Flow(spot, tick);
            var (front, radius) = Low(at, tick);
            if (h == 0)
            {
                // Real storms start between about 10 and 21 m/s.
                s.Wind = Clamp(13 + 2.2 * AtmosphereRandom.Bell($"{name}|start"), 10.5, 21);
                s.Size = radius > 0 ? Clamp(.55 * radius, 2.8, 6) : 2.8 + 2.8 * AtmosphereRandom.Share($"{seed}:{name}:r_outer0");
            }
            StormAir air = sea.Air(lon, lat, tick, spot, flow);
            var (cooled, dried) = Trailed(at, tick);
            double water = air.SeaC, damp = air.Damp;
            if (cooled > 0 && !double.IsNaN(water))
            {
                damp *= Clamp((water - cooled - 12) / 14, .25, 1) / Clamp((water - 12) / 14, .25, 1);
                water -= cooled;
            }
            if (dried > 0)
                damp = Clamp(damp * (1 - dried), .05, 1);
            air = air with { SeaC = water, Damp = damp, ShearMs = Max(0, air.ShearMs + GustAt(h)) };

            double wind = Peak(limited, s.Wind * Clamp((Longest - h) / 24d, 0, 1)), away = Clamp((Abs(lat) - 4) / 8, 0, 1), gain = away * away * (3 - 2 * away);
            var (east, north) = Regional(lon, lat, tick);
            (east, north) = Steer(lat, flow, wind, s.Size, east + gain * wander[h / 6].East, north + gain * wander[h / 6].North);
            if (h > 0)
                (east, north) = (Memory * oldEast + (1 - Memory) * east, Memory * oldNorth + (1 - Memory) * north);
            double limit = 30 / Max(30, Sqrt(east * east + north * north));
            (east, north) = (east * limit, north * limit);
            path.Add(new(tick, lon, lat, east, north, wind, s.Size, s.Northern, air.Land, air.Damp));
            if (h == Longest || wind < 10 && h <= Longest - 24)
                break;
            Advance(ref s, air, front, lat, vigour, life, strength);
            (lon, lat, oldEast, oldNorth) = AtmosphereStorm.Move(lon, lat, east, north, 6 * AtmosphereStorm.Pace);
            if (guard && lat * path[0].Latitude < 0)
            {
                // It fades over its last day and is gone before the equator.
                for (int n = 1; n <= Min(4, path.Count); n++)
                    path[^n] = path[^n] with { WindMs = path[^n].WindMs * (n - 1) / 4 };
                Guards = Guards with { Turned = Guards.Turned + 1 };
                break;
            }
        }
        if (limited && path.Exists(f => f.WindMs > HighPeakMs))
            Guards = Guards with { Eased = Guards.Eased + 1 };
        return [.. path];
    }

    private static double Peak(bool limited, double wind) => limited ? PlanetCheck.Above(wind, HighPeakMs, PeakRoomMs) : wind;

    /// <summary>Slow and quick random pushes, each fading into the next.</summary>
    private (double East, double North)[] Wander(string name)
    {
        byte[] hash = AtmosphereRandom.Hash($"{seed}|{name}|drift", 16);
        Array.Reverse(hash);
        var random = new AtmosphereRandom(hash);
        var sum = new (double East, double North)[57];
        foreach (var (hours, size) in ((double, double)[])[(36, 1.2), (9, 2.4)])
        {
            double keep = Exp(-6 / hours), fresh = Sqrt(1 - keep * keep), east = 0, north = 0;
            for (int i = 0; i < sum.Length; i++)
            {
                double a = random.Normal(), b = random.Normal();
                (east, north) = i == 0 ? (a, b) : (fresh * a + keep * east, fresh * b + keep * north);
                sum[i] = (sum[i].East + size * east, sum[i].North + size * north);
            }
        }
        return sum;
    }
}
