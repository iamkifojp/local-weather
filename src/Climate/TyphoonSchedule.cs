// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather;

internal enum TyphoonStage { None, Warning, Outer, Core, Eye, Rear, Recovery }

internal readonly record struct TyphoonPass(ulong Id, int Source, long Arrival, float Strength, bool Eye, long Formed = long.MinValue)
{
    internal const float CoreThreshold = .4f;

    /// <summary>Twelve hours ahead, but never before the storm exists.</summary>
    internal long Warning => Math.Max(Arrival - 12 * Hour, Formed);
    internal long Departure => Arrival + 18 * Hour;

    /// <summary>
    /// The stages over land. A weak storm has no core. The eye lasts two hours, because the game takes 1.6 hours to
    /// clear the sky, and a storm with an eye spends two hours longer in its core.
    /// </summary>
    internal (TyphoonStage Stage, int Hours)[] Stages => Strength < CoreThreshold ? Weak : Eye ? WithEye : Strong;

    /// <summary>When its rain bands end, and when its core starts and ends. Without a core the last two are equal.</summary>
    internal (long End, long CoreStart, long CoreEnd) Rain =>
        (Arrival + 15 * Hour, Arrival + 5 * Hour, Arrival + (Strength < CoreThreshold ? 5 : Eye ? 12 : 10) * Hour);

    private static readonly (TyphoonStage, int)[] Weak =
        [(TyphoonStage.Outer, 5), (TyphoonStage.Rear, 10), (TyphoonStage.Recovery, 3)];
    private static readonly (TyphoonStage, int)[] Strong =
        [(TyphoonStage.Outer, 5), (TyphoonStage.Core, 5), (TyphoonStage.Rear, 5), (TyphoonStage.Recovery, 3)];
    private static readonly (TyphoonStage, int)[] WithEye =
        [(TyphoonStage.Outer, 5), (TyphoonStage.Core, 2), (TyphoonStage.Eye, 2), (TyphoonStage.Core, 3),
            (TyphoonStage.Rear, 3), (TyphoonStage.Recovery, 3)];

    internal TyphoonStage At(long tick) =>
        tick >= Warning && tick < Arrival ? TyphoonStage.Warning : IndexAt(tick) is >= 0 and var i ? Stages[i].Stage : TyphoonStage.None;

    internal int IndexAt(long tick)
    {
        if (tick < Arrival || tick >= Departure) return -1;
        long end = Arrival;
        var stages = Stages;
        for (int i = 0; i < stages.Length; i++)
            if (tick < (end += stages[i].Hours * Hour)) return i;
        return -1;
    }
}

/// <summary>The passage over a tile now, and the next one it has been warned about. Either may be missing.</summary>
internal readonly record struct TyphoonOutlook(TyphoonPass? Current, TyphoonPass? Next);

/// <summary>
/// Land share and sea temperature on a coarse grid that follows the bent belts. One scan of the world fills it.
/// </summary>
internal sealed class TyphoonSurface(double tileDegrees)
{
    private const int Rows = 64;

    /// <summary>How strongly a dip in the belts draws the turn. 0 ignores dips.</summary>
    private const double DipPull = 5;

    private readonly int[] land = new int[2 * Rows * 360], sea = new int[2 * Rows * 360];
    private readonly double[] winter = new double[2 * Rows * 360], summer = new double[2 * Rows * 360];

    /// <summary>Degrees across a typical tile, so a loss per tile means the same on every planet.</summary>
    internal double TileDegrees { get; } = tileDegrees;

    private readonly double[] climb = new double[2 * 360];

    /// <summary>
    /// Records how fast a hemisphere's belts climb toward the pole going east, from their displacement at each
    /// degree of longitude from 180 west. They climb on the east side of a dip.
    /// </summary>
    internal void SetBelts(bool south, float[] displacement)
    {
        if (displacement.Length != 360) return;
        // The belts feel sin(2 × latitude) of the displacement. Storms turn near 30°.
        double reach = Math.Sin(Math.PI / 3);
        for (int i = 0; i < 360; i++)
            climb[(south ? 360 : 0) + i] = (displacement[(i + 3) % 360] - displacement[(i + 357) % 360]) * reach / 6;
    }

    /// <summary>
    /// How far west of its source a storm turns, 2–20°. The winds east of a dip draw storms poleward, so turning
    /// there is likelier. Straight belts leave every distance equally likely.
    /// </summary>
    internal double TurnWest(double longitude, double belt, double draw)
    {
        Span<double> weights = stackalloc double[18];
        double sum = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            int column = ((int)Math.Floor(longitude - i - 2.5 + 540) % 360 + 360) % 360;
            sum += weights[i] = Math.Exp(DipPull * climb[(belt < 0 ? 360 : 0) + column]);
        }
        double left = draw * sum;
        for (int i = 0; i < weights.Length; i++)
        {
            if (left < weights[i]) return 2 + i + left / weights[i];
            left -= weights[i];
        }
        return 20;
    }

    internal void AddLand(double longitude, double belt)
    {
        if (Cell(longitude, belt) is >= 0 and var i) land[i]++;
    }

    internal void AddOcean(double longitude, double belt, float coldest, float warmest)
    {
        if (Cell(longitude, belt) is not (>= 0 and var i) || !(coldest > -999 && warmest < 999)) return;
        sea[i]++;
        winter[i] += coldest;
        summer[i] += warmest;
    }

    /// <summary>The land share, and the sea's temperature or NaN without ocean. Unmapped cells have neither.</summary>
    internal (double Land, double Sea) At(double longitude, double belt, float phase)
    {
        int i = Cell(longitude, belt);
        if (i < 0 || land[i] + sea[i] == 0) return (0, double.NaN);
        return ((double)land[i] / (land[i] + sea[i]), sea[i] == 0 ? double.NaN :
            TyphoonSchedule.SeaAt(winter[i] / sea[i], summer[i] / sea[i], phase));
    }

    /// <summary>
    /// How open the sea is around a birthplace, 0 to 1. Counts the mapped tiles within about four degrees, so a lagoon
    /// or an inland sea gives 0 and a coast facing the ocean still gives most of its chance.
    /// </summary>
    internal double Openness(double longitude, double belt)
    {
        int water = 0, all = 0;
        for (int dx = -4; dx <= 4; dx++)
            for (int dy = -4; dy <= 4; dy++)
            {
                // Stay in the storm's own hemisphere.
                if ((belt + dy) * belt <= 0 || Cell(longitude + dx, belt + dy) is not (>= 0 and var i)) continue;
                water += sea[i];
                all += sea[i] + land[i];
            }
        return all == 0 ? 0 : Math.Clamp(((double)water / all - .4) / .4, 0, 1);
    }

    /// <summary>How far open sea must stretch on every side of a birthplace, in degrees: 300 km.</summary>
    private const double SeaRoom = 2.7;

    // Every land tile near the tropics by degree of true latitude, because the bent belts distort distances.
    private readonly List<(double Longitude, double Latitude)>?[] shores = new List<(double, double)>?[2 * Rows * 360];

    internal void AddShore(double longitude, double latitude)
    {
        if (Cell(longitude, latitude) is >= 0 and var i) (shores[i] ??= []).Add((longitude, latitude));
    }

    /// <summary>Frees the land tiles once every birthplace is chosen. OpenSea means nothing after this.</summary>
    internal void ForgetShores() => Array.Clear(shores);

    /// <summary>
    /// Whether the sea is open for SeaRoom on every side. Counts the land tiles there and allows a few for small islands,
    /// 2% of the area, but not a coast. So no storm forms in a strait, a bay or a narrow sea (owner decision). Beyond the edge of a partial planet
    /// nothing is known, and it counts as sea.
    /// </summary>
    internal bool OpenSea(double longitude, double latitude)
    {
        double y = Math.Abs(latitude), allowed = .02 * Math.PI * SeaRoom * SeaRoom / (.866 * TileDegrees * TileDegrees);
        int side = (int)(SeaRoom / Math.Cos((y + SeaRoom) * Math.PI / 180)) + 1, found = 0;
        for (int dy = -3; dy <= 3; dy++)
            for (int dx = -side; dx <= side; dx++)
            {
                if (Cell(longitude + dx, latitude + dy) is not (>= 0 and var i) || shores[i] is not { } tiles) continue;
                foreach (var (x, at) in tiles)
                    if (TyphoonSchedule.Degrees(x, at, longitude, latitude) < SeaRoom && ++found > allowed) return false;
            }
        return true;
    }

    private static int Cell(double longitude, double belt)
    {
        // Checked before the cast, which turns NaN into different numbers on different processors.
        if (!(Math.Abs(belt) < Rows) || !double.IsFinite(longitude)) return -1;
        int row = (int)Math.Abs(belt);
        int column = (int)Math.Floor(longitude + 540) % 360;
        return ((belt < 0 ? Rows : 0) + row) * 360 + (column + 360) % 360;
    }
}

/// <summary>
/// A storm's path and its strength along it. Coordinates follow the bent belts, so the trades carry it west and the
/// westerlies bring it back east. It drifts through the warm trades and speeds up as it leaves them.
/// It starts barely stronger than ordinary rain and needs about two days before it can have a core. It stops early where the
/// strength runs out.
/// </summary>
internal sealed class TyphoonTrack
{
    private const int LegSteps = 48;
    /// <summary>Degrees from the centre, and the strength, at which the eye crosses a tile: about one core in seven.</summary>
    private const double EyeWithin = 2, EyeFrom = .55;
    private readonly (double X, double Y)[] points;
    // Time per equal-distance step falls as the storm gathers speed in the trades,
    // rises through the poleward turn, then falls again in the westerlies.
    private static readonly (double Days, double Acceleration)[] Legs =
    [
        (3.5, .55), (1.5, -.35), (1, .62), (.5, 0), (1, 0),
        (1, 0), (1, 0), (1, 0), (1, 0), (1, 0), (1, 0), (.5, 0)
    ];
    internal const int Days = 14;
    private static readonly int Steps = Legs.Length * LegSteps;
    private static readonly int[] Elapsed = BuildClock();

    private double[] strength = new double[4 * LegSteps + 1];
    private int last;
    private long ends = long.MaxValue;

    internal readonly ulong Id;
    internal readonly int Source;
    internal readonly long Start;
    internal readonly double Longitude, Belt, Width;

    /// <summary>Share of the path covered before the storm dies.</summary>
    internal double Reached => (double)last / Steps;
    internal long EndTick => Math.Min(ends, Start + Elapsed[last]);

    internal TyphoonTrack(ulong id, int source, long start, double longitude, double belt, double reach, double width,
        double vigour, float phase, double maturity, TyphoonSurface surface)
    {
        (Id, Source, Start, Longitude, Belt, Width) = (id, source, start, longitude, belt, width);
        // Curve into the westerlies, then follow the ocean east. The farthest point
        // plus the widest rain band stays within 180 degrees of the source.
        points = new (double, double)[Legs.Length + 1];
        points[0] = (0, Math.Abs(belt));
        points[1] = (-reach * .75, 21);
        points[2] = (-reach, 29);
        points[3] = (-reach * .85, 36);
        points[4] = (-reach * .3, 44);
        points[5] = (points[4].X + 14, 52);
        for (int i = 6; i < points.Length; i++) points[i] = (points[i - 1].X + 16 * Legs[i - 1].Days, 56);
        double s = TyphoonSchedule.Newborn;
        for (int i = 0; ; i++)
        {
            if (s < TyphoonSchedule.Spent) break;
            if (i == strength.Length) Array.Resize(ref strength, Steps + 1);
            strength[i] = s;
            last = i;
            if (i == Steps) break;
            var (x, y, length) = Step(i);
            var (land, water) = surface.At(longitude + x, belt < 0 ? -y : y, phase);
            // Partial planets have no climate beyond their edge. Do not carry
            // a storm through unmapped space at unchanged strength for days.
            if (land == 0 && !double.IsFinite(water)) break;
            double duration = (Elapsed[i + 1] - Elapsed[i]) / (double)Day;
            s = Math.Min(TyphoonSchedule.Advance(s, vigour, land, water, length, surface.TileDegrees, duration),
                TyphoonSchedule.Grown(Elapsed[i + 1] / (double)Day, maturity));
        }
    }

    /// <summary>The middle of a step, relative to the source, and its length in degrees.</summary>
    private (double X, double Y, double Length) Step(int i)
    {
        var a = points[i / LegSteps];
        var b = points[i / LegSteps + 1];
        double t = (i % LegSteps + .5) / LegSteps, dx = (b.X - a.X) * Scale(a, b), dy = b.Y - a.Y;
        return (a.X + (b.X - a.X) * t, a.Y + dy * t, Math.Sqrt(dx * dx + dy * dy) / LegSteps);
    }

    // Use one clock in both directions so the centre, passage dates and collisions agree.
    private static int[] BuildClock()
    {
        int[] ticks = new int[Steps + 1];
        for (int leg = 0; leg < Legs.Length; leg++)
        {
            var (days, acceleration) = Legs[leg];
            int start = leg * LegSteps;
            for (int i = 1; i <= LegSteps; i++)
            {
                double f = i / (double)LegSteps;
                ticks[start + i] = ticks[start] + (int)Math.Round(days * Day * f * (1 + acceleration * (1 - f)));
            }
        }
        if (ticks[^1] != Days * Day) throw new InvalidOperationException("Typhoon calendar and path disagree");
        return ticks;
    }

    private double StepAt(long tick)
    {
        int age = (int)Math.Clamp(tick - Start, 0, Elapsed[last]);
        int index = Array.BinarySearch(Elapsed, 0, last + 1, age);
        if (index >= 0) return index;
        int hi = ~index;
        return hi - 1 + (age - Elapsed[hi - 1]) / (double)(Elapsed[hi] - Elapsed[hi - 1]);
    }

    /// <summary>The same storm, dying out at a tick instead of running its course.</summary>
    internal TyphoonTrack EndedAt(long tick)
    {
        var ended = (TyphoonTrack)MemberwiseClone();
        // Rain reaches tiles up to the next step, at most 3 hours on.
        ended.last = (int)Math.Ceiling(StepAt(tick));
        ended.ends = tick;
        return ended;
    }

    /// <summary>The storm's centre at a tick, with its strength there. Null before it forms and after it dies.</summary>
    internal (double Longitude, double Belt, double Strength)? CentreAt(long tick)
    {
        if (tick < Start || tick >= EndTick) return null;
        double step = StepAt(tick);
        int leg = (int)step / LegSteps;
        double t = step / LegSteps - leg;
        if (step >= last) return null;
        var (a, b, low) = (points[leg], points[leg + 1], (int)step);
        double y = a.Y + (b.Y - a.Y) * t;
        return (Math.IEEERemainder(Longitude + a.X + (b.X - a.X) * t, 360), Belt < 0 ? -y : y,
            strength[low] + (strength[low + 1] - strength[low]) * (step - low));
    }

    /// <summary>How far the storm reaches each side at this strength: half its full width when newborn.</summary>
    private double Reach(double power) => Width * (.5 + .5 * power);

    // Invert Project's strength falloff before the additional inland attenuation.
    private double RadiusAt(double power, double threshold) =>
        power <= threshold ? 0 : Reach(power) * Math.Sqrt(1 - threshold / power);

    internal double RainRadius(double power) => RadiusAt(power, TyphoonSchedule.Weakest);
    internal double CoreRadius(double power) => RadiusAt(power, TyphoonPass.CoreThreshold);

    private static double Scale((double X, double Y) a, (double X, double Y) b) => Math.Cos((a.Y + b.Y) * Math.PI / 360);

    /// <summary>
    /// False when no place within margin degrees of this longitude can feel the storm. Project compares distances
    /// along each leg scaled by its middle latitude. Use the last reached leg as a conservative bound.
    /// </summary>
    internal bool MayReach(double longitude, double margin)
    {
        int end = (last + LegSteps - 1) / LegSteps;
        if (end == 0) return false;
        double x = Math.IEEERemainder(longitude - Longitude, 360);
        double side = Width / Scale(points[end - 1], points[end]) + margin;
        return x >= points[2].X - side && x <= Math.Max(0, points[end].X) + side;
    }

    internal TyphoonPass? Project(double longitude, double belt, double inland)
    {
        if (last == 0 || !(inland is >= 0 and <= 1) || !(belt * Belt > 0)) return null;
        double x = Math.IEEERemainder(longitude - Longitude, 360), y = Math.Abs(belt);
        // The storm arrives when its centre is closest, not later when it is stronger but farther off, so the weather
        // matches the centre shown on the world map. Points where it is too weak to feel don't count.
        double best = 0, near = Width * Width, at = -1;
        for (int i = 0; i * LegSteps < last; i++)
        {
            var a = points[i];
            var b = points[i + 1];
            if (y < a.Y - Width) break;
            if (y > b.Y + Width) continue;
            double scale = Scale(a, b), dx = (b.X - a.X) * scale, dy = b.Y - a.Y, u = (x - a.X) * scale, v = y - a.Y;
            double end = Math.Min(1, (double)(last - i * LegSteps) / LegSteps);
            double t = Math.Clamp((u * dx + v * dy) / (dx * dx + dy * dy), 0, end);
            double ex = u - dx * t, ey = v - dy * t, distance = ex * ex + ey * ey;
            if (distance >= near) continue;
            double step = (i + t) * LegSteps;
            int low = Math.Min((int)step, last - 1);
            double centre = strength[low] + (strength[low + 1] - strength[low]) * (step - low), reach = Reach(centre);
            double felt = centre * (1 - distance / (reach * reach));
            if (felt < TyphoonSchedule.Weakest) continue;
            (best, near, at) = (felt, distance, step);
        }
        if (at < 0) return null;
        // The centre has already paid for the land it crossed. This covers land between the centre and the tile.
        double local = best * (1 - .35 * inland);
        if (!(local >= TyphoonSchedule.Weakest)) return null;
        // The centre is closest in the middle of the core.
        int before = Math.Min((int)at, last - 1);
        long closest = Start + Elapsed[before] + (long)Math.Round((at - before) * (Elapsed[before + 1] - Elapsed[before]));
        long arrival = Math.Max(Start, closest - 15 * Hour / 2);
        return new(Id, Source, arrival, (float)local, near < EyeWithin * EyeWithin && local >= EyeFrom, Start);
    }
}

internal static class TyphoonSchedule
{
    internal const int Year = 60 * Day;

    /// <summary>The sea follows the air about a week late, so it is warmest in late summer and early autumn.</summary>
    internal const int SeaLagDays = 7;

    /// <summary>Storms form and grow above this sea temperature and fade below it, whatever the season.</summary>
    internal const double WarmSea = 26;

    /// <summary>The least depth in metres. Real storms need about 50 m of warm water, or they stir up the cold below.</summary>
    internal const int DeepSea = 50;

    /// <summary>Strength lost crossing one tile of land.</summary>
    internal const double LandLoss = .07;

    /// <summary>The weakest a place can feel. Anything less is ordinary weather.</summary>
    internal const double Weakest = .15;

    /// <summary>The storm itself has died out below this.</summary>
    internal const double Spent = .1;

    /// <summary>A storm's strength as it forms, barely more than ordinary rain.</summary>
    internal const double Newborn = .18;

    /// <summary>
    /// The most a storm can have grown to at an age in days. Maturity is the age at which it can first have a core,
    /// which needs strength 0.4. Each storm draws its own, 1.5 to 2.5 days, so players can watch it build.
    /// </summary>
    internal static double Grown(double days, double maturity) =>
        days < maturity ? Newborn + (.4 - Newborn) * days / maturity : .4 + .5 * (days - maturity);

    internal static double SeaAt(double winter, double summer, float phase) =>
        winter + (summer - winter) * (phase + 1) / 2;

    private static double Warmth(double sea) => Math.Clamp((sea - WarmSea) / 6, 0, 1);

    /// <summary>The strength a sea this warm can sustain.</summary>
    internal static double Potential(double sea) => .4 + .6 * Warmth(sea);

    /// <summary>How fast a storm closes on what the sea below can sustain. It gathers power with time over warm water.</summary>
    private const double GrowthPerDay = 2;

    internal static double Advance(double strength, double vigour, double land, double sea, double degrees, double tile, double days)
    {
        if (land < 1 && double.IsFinite(sea))
        {
            double water = degrees * (1 - land);
            double limit = vigour * Potential(sea);
            if (sea < WarmSea) strength *= Math.Exp(-.006 * (WarmSea - sea) * water);
            else if (strength < limit) strength = limit - (limit - strength) * Math.Exp(-GrowthPerDay * days * (1 - land));
        }
        return strength * Math.Pow(1 - LandLoss, degrees * land / tile);
    }

    // About 63 candidates per full planet give 45 formations after the existing
    // separation rule. Never boost a world with too little warm open sea.
    internal static double FormationScale(double expected, double coverage) =>
        expected <= 0 ? 1 : Math.Min(1, 63 * coverage / expected);

    internal static double FormationChance(double sea, double openness) =>
        sea is >= WarmSea and < 999 ? (.0164 + .0491 * Warmth(sea)) * openness : 0;

    // Only the sea's temperature decides when. A warm spring can start the season early.
    internal static TyphoonTrack? Roll(int seed, int region, int source, double longitude, double belt,
        long day, float phase, double sea, TyphoonSurface surface, double scale = 1)
    {
        if (!(Math.Abs(belt) is >= 8 and < 20 && sea is >= WarmSea and < 999)) return null;
        // A type of its own keeps these draws apart from the ordinary families, which never schedule it.
        var draw = new Draws(seed, region, day, StormType.Typhoon, 0);
        if (draw.Next() >= scale * FormationChance(sea, surface.Openness(longitude, belt))) return null;
        return new(draw.Id, source, day * Day + draw.Ticks(0, Day - 1), longitude, belt,
            surface.TurnWest(longitude, belt, draw.Next()), 6 + 4 * draw.Next(), .65 + .35 * draw.Next(), phase, 1.5 + draw.Next(), surface);
    }

    /// <summary>No storm forms this close to the centre of a living one: 1,500 km at 111 km a degree (owner decision).</summary>
    internal const double Apart = 13.5;

    /// <summary>
    /// Drops storms that would form too close to a living one, oldest first. Earlier holds everything rolled just
    /// before these, kept or not, so a year never depends on the whole chain of years behind it.
    /// </summary>
    internal static List<TyphoonTrack> Spaced(List<TyphoonTrack> rolled, List<TyphoonTrack> earlier)
    {
        List<TyphoonTrack> kept = [], living = [.. earlier];
        rolled.Sort(static (a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.Id.CompareTo(b.Id));
        foreach (var storm in rolled)
        {
            living.RemoveAll(s => s.Start <= storm.Start && s.CentreAt(storm.Start) == null);
            if (living.Exists(s => s.CentreAt(storm.Start) is { } c && Degrees(c.Longitude, c.Belt, storm.Longitude, storm.Belt) < Apart)) continue;
            kept.Add(storm);
            living.Add(storm);
        }
        return kept;
    }

    /// <summary>Two storms meet when their centres are this close, 1,000 km.</summary>
    internal const double Meeting = 9;

    /// <summary>
    /// Where two storms meet, the weaker one dies out and the stronger goes on unchanged (owner decision). Equal storms
    /// leave it to their IDs, which are random but never change. Works through the meetings in order of time, so a
    /// storm that has died cannot end another. The result keeps the order given.
    /// </summary>
    internal static List<TyphoonTrack> Met(List<TyphoonTrack> storms)
    {
        var order = new List<TyphoonTrack>(storms);
        order.Sort(static (a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.Id.CompareTo(b.Id));
        List<(long Tick, int A, int B)> meetings = [];
        for (int i = 0; i < order.Count; i++)
            for (int j = i + 1; j < order.Count && order[j].Start < order[i].EndTick; j++)
                // Whole hours of the calendar, so every list that holds both storms finds the same moment.
                for (long t = (FloorDiv(order[j].Start, Hour) + 1) * Hour; order[i].CentreAt(t) is { } a && order[j].CentreAt(t) is { } b; t += Hour)
                    if (Degrees(a.Longitude, a.Belt, b.Longitude, b.Belt) < Meeting)
                    {
                        meetings.Add((t, i, j));
                        break;
                    }
        meetings.Sort();
        var ended = new Dictionary<ulong, TyphoonTrack>();
        foreach (var (tick, i, j) in meetings)
        {
            var (a, b) = (order[i], order[j]);
            if (ended.ContainsKey(a.Id) || ended.ContainsKey(b.Id)) continue;
            double power = a.CentreAt(tick)!.Value.Strength - b.CentreAt(tick)!.Value.Strength;
            var weaker = power < 0 || power == 0 && a.Id > b.Id ? a : b;
            ended.Add(weaker.Id, weaker.EndedAt(tick));
        }
        return storms.ConvertAll(s => ended.GetValueOrDefault(s.Id, s));
    }

    internal static double Degrees(double longitude, double belt, double otherLongitude, double otherBelt)
    {
        const double radian = Math.PI / 180;
        double cosine = Math.Sin(belt * radian) * Math.Sin(otherBelt * radian) +
            Math.Cos(belt * radian) * Math.Cos(otherBelt * radian) * Math.Cos((longitude - otherLongitude) * radian);
        return Math.Acos(Math.Clamp(cosine, -1, 1)) / radian;
    }

    /// <summary>What the tile has now and what it is warned about, kept apart so neither hides the other.</summary>
    internal static TyphoonOutlook Outlook(List<TyphoonPass> passes, long tick)
    {
        TyphoonPass? current = null, next = null;
        foreach (var p in passes)
        {
            if (tick < p.Warning || tick >= p.Departure) continue;
            if (tick < p.Arrival)
            {
                if (next is not { } n || p.Arrival < n.Arrival || p.Arrival == n.Arrival && Stronger(p, n)) next = p;
            }
            else if (current is not { } c || Rank(p, tick) > Rank(c, tick) ||
                Rank(p, tick) == Rank(c, tick) && Stronger(p, c)) current = p;
        }
        return new(current, next);
    }

    /// <summary>
    /// The typhoon stage over a tile as the map's scheduler reads it, or null. Change is the next tick at which the
    /// answer can differ. The same rule picks the storm here and in the outlook, so they always agree.
    /// </summary>
    internal static StormSegment? At(List<TyphoonPass> passes, long tick, out long change)
    {
        var edges = new SortedSet<long>();
        foreach (var p in passes)
        {
            long at = p.Arrival;
            edges.Add(at);
            foreach (var (_, hours) in p.Stages) edges.Add(at += hours * Hour);
        }
        var now = Winner(passes, tick);
        long start = long.MinValue, end = long.MaxValue;
        foreach (long edge in edges)
        {
            if (edge > tick) { if (Winner(passes, edge) != now) { end = edge; break; } }
            else if (Winner(passes, edge - 1) != Winner(passes, edge)) start = edge;
        }
        change = end;
        if (now is not { } w) return null;
        long begins = w.Pass.Arrival;
        for (int i = 0; i < w.Index; i++) begins += w.Pass.Stages[i].Hours * Hour;
        // The river rises an hour into the first core, before torrential rain can cover its banks. Without a core it
        // rises midway through the rain.
        long peak = begins + (w.Pass.Stages[w.Index].Stage == TyphoonStage.Core ? Hour : w.Pass.Stages[w.Index].Hours * Hour / 2);
        return new(w.Pass.Id, w.Index, WeatherFor(w.Pass.Stages[w.Index].Stage, w.Index), start, end, false, StormType.Typhoon,
            w.Pass.Strength, w.Pass.Arrival, w.Pass.Departure, w.Pass.Stages.Length, peak);
    }

    private static (TyphoonPass Pass, int Index)? Winner(List<TyphoonPass> passes, long tick) =>
        Outlook(passes, tick).Current is { } p ? (p, p.IndexAt(tick)) : null;

    // A forecast samples the winning stage only. It does not need to construct all the stage edges.
    internal static StormWeather? WeatherAt(List<TyphoonPass> passes, long tick) =>
        Winner(passes, tick) is { } w ? WeatherFor(w.Pass.Stages[w.Index].Stage, w.Index) : null;

    // Only the first wall uses torrential rain. A second one after the eye would repeat the game's letter and flood.
    private static StormWeather WeatherFor(TyphoonStage stage, int index) => stage switch
    {
        TyphoonStage.Core => index == 1 ? StormWeather.TorrentialRain : StormWeather.RainyThunderstorm,
        TyphoonStage.Eye => StormWeather.Clear,
        TyphoonStage.Recovery => StormWeather.FoggyRain,
        _ => StormWeather.Rain,
    };

    /// <summary>Puts typhoons above the ordinary calendar, cutting an ordinary stage where a typhoon begins or ends.</summary>
    internal static StormSegment? Over(List<TyphoonPass> passes, StormSegment? ordinary, long tick, out long change)
    {
        if (At(passes, tick, out change) is { } typhoon) return typhoon;
        if (ordinary is not { } stage) return null;
        long start = stage.Start;
        foreach (var p in passes)
            if (p.Departure <= tick) start = Math.Max(start, p.Departure);
        return stage with { Start = start, End = Math.Min(stage.End, change) };
    }

    // The heaviest stage wins, so a storm on its way out never hides another one's rain.
    private static int Rank(TyphoonPass p, long tick) => p.At(tick) switch
    {
        TyphoonStage.Core or TyphoonStage.Eye => 2,
        TyphoonStage.Outer or TyphoonStage.Rear => 1,
        _ => 0,
    };

    private static bool Stronger(TyphoonPass a, TyphoonPass b) =>
        a.Strength != b.Strength ? a.Strength > b.Strength : a.Id < b.Id;
}
