using System;
using System.Collections.Generic;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather;

internal enum TyphoonStage { None, Warning, Outer, Core, Eye, Rear, Recovery }

internal readonly record struct TyphoonPass(ulong Id, int Source, long Arrival, float Strength, bool Eye)
{
    internal long Warning => Arrival - 12 * Hour;
    internal long Departure => Arrival + 18 * Hour;

    internal TyphoonStage At(long tick)
    {
        if (tick < Warning || tick >= Departure) return TyphoonStage.None;
        if (tick < Arrival) return TyphoonStage.Warning;
        long age = tick - Arrival;
        if (age < 5 * Hour) return TyphoonStage.Outer;
        if (Eye && age >= 7 * Hour && age < 8 * Hour) return TyphoonStage.Eye;
        if (age < 10 * Hour && Strength >= .4f) return TyphoonStage.Core;
        if (age < 15 * Hour) return TyphoonStage.Rear;
        return TyphoonStage.Recovery;
    }
}

/// <summary>The passage over a tile now, and the next one it has been warned about. Either may be missing.</summary>
internal readonly record struct TyphoonOutlook(TyphoonPass? Current, TyphoonPass? Next);

/// <summary>
/// Land share and sea temperature on a coarse grid that follows the bent belts. One scan of the world fills it.
/// </summary>
internal sealed class TyphoonSurface(double tileDegrees)
{
    private const int Rows = 46;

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

    private static int Cell(double longitude, double belt)
    {
        int row = (int)Math.Abs(belt);
        if (!(row < Rows) || !double.IsFinite(longitude)) return -1;
        int column = (int)Math.Floor(longitude + 540) % 360;
        return ((belt < 0 ? Rows : 0) + row) * 360 + (column + 360) % 360;
    }
}

/// <summary>
/// A storm's path and its strength along it. Coordinates follow the bent belts, so the trades carry it west and the
/// westerlies bring it back east. The full path takes a day. It stops early where the strength runs out.
/// </summary>
internal sealed class TyphoonTrack
{
    internal const int LegSteps = 24, Steps = 4 * LegSteps;
    private readonly (double X, double Y)[] points;
    private readonly double[] strength = new double[Steps + 1];
    private readonly int last;

    internal readonly ulong Id;
    internal readonly int Source;
    internal readonly long Start;
    internal readonly double Longitude, Belt, Width;

    /// <summary>Share of the path covered before the storm dies.</summary>
    internal double Reached => (double)last / Steps;

    internal TyphoonTrack(ulong id, int source, long start, double longitude, double belt, double reach, double width,
        double vigour, float phase, double sea, TyphoonSurface surface)
    {
        (Id, Source, Start, Longitude, Belt, Width) = (id, source, start, longitude, belt, width);
        points = [(0, Math.Abs(belt)), (-reach * .75, 21), (-reach, 29), (-reach * .85, 36), (-reach * .3, 44)];
        double s = .75 * vigour * TyphoonSchedule.Potential(sea);
        for (int i = 0; ; i++)
        {
            if (s < TyphoonSchedule.Weakest) break;
            strength[i] = s;
            last = i;
            if (i == Steps) break;
            var (x, y, length) = Step(i);
            var (land, water) = surface.At(longitude + x, belt < 0 ? -y : y, phase);
            s = TyphoonSchedule.Advance(s, vigour, land, water, length, surface.TileDegrees);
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

    private static double Scale((double X, double Y) a, (double X, double Y) b) => Math.Cos((a.Y + b.Y) * Math.PI / 360);

    internal TyphoonPass? Project(double longitude, double belt, double inland)
    {
        if (last == 0 || !(inland is >= 0 and <= 1) || !(belt * Belt > 0)) return null;
        double x = Math.IEEERemainder(longitude - Longitude, 360), y = Math.Abs(belt);
        double best = Width * Width, at = -1;
        for (int i = 0; i * LegSteps < last; i++)
        {
            var a = points[i];
            var b = points[i + 1];
            double scale = Scale(a, b), dx = (b.X - a.X) * scale, dy = b.Y - a.Y, u = (x - a.X) * scale, v = y - a.Y;
            double end = Math.Min(1, (double)(last - i * LegSteps) / LegSteps);
            double t = Math.Clamp((u * dx + v * dy) / (dx * dx + dy * dy), 0, end);
            double ex = u - dx * t, ey = v - dy * t, distance = ex * ex + ey * ey;
            if (distance >= best) continue;
            best = distance;
            at = (i + t) * LegSteps;
        }
        if (at < 0) return null;
        int low = Math.Min((int)at, last - 1);
        double centre = strength[low] + (strength[low + 1] - strength[low]) * (at - low);
        // The centre has already paid for the land it crossed. This covers land between the centre and the tile.
        double local = centre * (1 - best / (Width * Width)) * (1 - .35 * inland);
        if (!(local >= TyphoonSchedule.Weakest)) return null;
        return new(Id, Source, Start + (long)Math.Round(at / Steps * Day), (float)local, best < 1 && local >= .7);
    }
}

internal static class TyphoonSchedule
{
    internal const int Year = 60 * Day;

    /// <summary>The sea follows the air about a week late, so it is warmest in late summer and early autumn.</summary>
    internal const int SeaLagDays = 7;

    /// <summary>Storms form and grow above this sea temperature and fade below it, whatever the season.</summary>
    internal const double WarmSea = 26;

    /// <summary>Strength lost crossing one tile of land.</summary>
    internal const double LandLoss = .07;

    /// <summary>A storm below this has died out.</summary>
    internal const double Weakest = .15;

    internal static double SeaAt(double winter, double summer, float phase) =>
        winter + (summer - winter) * (phase + 1) / 2;

    private static double Warmth(double sea) => Math.Clamp((sea - WarmSea) / 6, 0, 1);

    /// <summary>The strength a sea this warm can sustain.</summary>
    internal static double Potential(double sea) => .4 + .6 * Warmth(sea);

    internal static double Advance(double strength, double vigour, double land, double sea, double degrees, double tile)
    {
        if (land < 1 && double.IsFinite(sea))
        {
            double water = degrees * (1 - land);
            double limit = vigour * Potential(sea);
            if (sea < WarmSea) strength *= Math.Exp(-.006 * (WarmSea - sea) * water);
            else if (strength < limit) strength = limit - (limit - strength) * Math.Exp(-.25 * water);
        }
        return strength * Math.Pow(1 - LandLoss, degrees * land / tile);
    }

    // Only the sea's temperature decides when. A warm spring can start the season early.
    internal static TyphoonTrack? Roll(int seed, int region, int source, double longitude, double belt,
        long day, float phase, double sea, TyphoonSurface surface)
    {
        if (!(Math.Abs(belt) is >= 8 and < 20 && sea is >= WarmSea and < 999)) return null;
        // Separate hash domain from ordinary families without adding a family to their scheduler.
        var draw = new Draws(seed, region, day, (StormType)0x80, 0);
        if (draw.Next() >= .006 + .018 * Warmth(sea)) return null;
        return new(draw.Id, source, day * Day + draw.Ticks(0, Day - 1), longitude, belt,
            surface.TurnWest(longitude, belt, draw.Next()), 5 + 3 * draw.Next(), .65 + .35 * draw.Next(), phase, sea, surface);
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
