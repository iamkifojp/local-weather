// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using static PlanetsmithLocalWeather.AtmosphereGrid;
using static PlanetsmithLocalWeather.AtmosphereWeather;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Cloud and light at a place, hour by hour, from 0 to 1. It follows from the same air that makes the rain, so there is no
/// separate roll. Repeats the accepted offline rules (tools/atmosphere/sky_2c.py), apart from the build-up before showers.
/// </summary>
internal sealed class SiteSky
{
    internal required double[] Low { get; init; }
    internal required double[] Middle { get; init; }
    internal required double[] High { get; init; }
    /// <summary>What can be seen of the higher layers from the ground.</summary>
    internal required double[] SeenMiddle { get; init; }
    internal required double[] SeenHigh { get; init; }
    internal required double[] Cover { get; init; }
    internal required double[] Dark { get; init; }
    /// <summary>1 for separate heaps grown by daytime heat, 0 for an even layer.</summary>
    internal required double[] Heaped { get; init; }
    internal required double[] Depth { get; init; }
    internal required double[] Mist { get; init; }
    /// <summary>Height of the sun. Negative at night.</summary>
    internal required double[] Sun { get; init; }
    /// <summary>The share of daylight that cloud takes away, by day or night.</summary>
    internal required double[] Shade { get; init; }
    internal required SkySign[] Sign { get; init; }

    /// <summary>How grown the cloud is one, two and three hours before a daytime shower. 1 would rain.</summary>
    private static readonly double[] Growing = [.95, .80, .62];

    internal SiteSky Kept(int from, int count)
    {
        T[] Part<T>(T[] all) => all.AsSpan(from, count).ToArray();
        return new()
        {
            Low = Part(Low), Middle = Part(Middle), High = Part(High), SeenMiddle = Part(SeenMiddle), SeenHigh = Part(SeenHigh),
            Cover = Part(Cover), Dark = Part(Dark), Heaped = Part(Heaped), Depth = Part(Depth), Mist = Part(Mist), Sun = Part(Sun),
            Shade = Part(Shade), Sign = Part(Sign),
        };
    }

    internal static SiteSky Read(AtmosphereSystems world, List<MovingSystem> systems, in AtmospherePlace place, SiteAir air,
        long first, double threshold, double[] moisture, double[] lift, double[] heat, double[] other, double[] mm, bool buildup)
    {
        int count = mm.Length;
        double sinLat = Math.Sin(place.LatitudeDeg * Math.PI / 180), cosLat = Math.Cos(place.LatitudeDeg * Math.PI / 180);
        double[] highEast = new double[count], highNorth = new double[count];
        var (carriedLow, carriedMiddle, carriedHigh) = Carried(systems, place, air, first, highEast, highNorth);

        double[] low = new double[count], middle = new double[count], high = new double[count], dark = new double[count];
        double[] heaped = new double[count], depth = new double[count], mist = new double[count], sun = new double[count];
        double[] shade = new double[count], seenMiddle = new double[count], seenHigh = new double[count], cover = new double[count];
        var sign = new SkySign[count];
        Func<long, bool> doubtful = Doubtful(world.Winds, place);
        double Ascent(int i) => lift[i] * Math.Sqrt(moisture[i]) / threshold;
        double Heaps(int i) => heat[i] / (heat[i] + other[i] + .05);
        double anvil = 0;
        int sinceWet = int.MaxValue / 2;
        for (int i = 0; i < count; i++)
        {
            long hour = first + i;
            // 1 is exactly the rain threshold, so rain and its cloud come from one decision.
            double ascent = Ascent(i), h = Heaps(i), layer = (1 - h) * (.95 * Ramp(ascent, .35, 1));
            if (buildup && !(mm[i] > 0))
                for (int k = 1; k <= Growing.Length && i + k < count; k++)
                    if (mm[i + k] > 0)
                    {
                        // Heaps grow towards the shower that is coming, but stay short of rain.
                        if (Heaps(i + k) >= .5)
                            (ascent, h) = (Math.Max(ascent, Growing[k - 1]), Math.Max(h, Heaps(i + k)));
                        break;
                    }
            heaped[i] = h;
            double gate = Gate(moisture[i]), sinking = Sinking(air.Passing[i], ascent);
            double heaps = .50 * Ramp(ascent, .25, 1) + .40 * Ramp(ascent, 1, 2.2);
            low[i] = Math.Max(Math.Max(layer, (1 - h) * (.95 * Ramp(ascent, .35, 1)) + h * heaps), .6 * (gate * Arrived(carriedLow[i]))) * (1 - .5 * sinking);
            depth[i] = Unit((ascent - .35) / 1.5) * (.55 + .45 * h);
            dark[i] = Ramp(ascent, .6, 1.3);
            middle[i] = MiddleOf(gate, carriedMiddle[i], h, ascent);
            // Tall shower tops spread at height and blow away with the upper wind.
            double aloft = Math.Sqrt(highEast[i] * highEast[i] + highNorth[i] * highNorth[i]);
            double top = .6 * h * Ramp(depth[i], .55, .95);
            anvil = i == 0 ? top : Math.Max(top, anvil * Math.Exp(-(aloft / 3 + .15)));
            high[i] = Math.Max(.9 * (gate * Arrived(carriedHigh[i])), anvil);

            double local = SolarHour(hour, place.LongitudeDeg);
            double tilt = 23.44 * Math.PI / 180 * Math.Cos(2 * Math.PI * (hour / 24.0 - 20) / 60);
            sun[i] = sinLat * Math.Sin(tilt) + cosLat * Math.Cos(tilt) * Math.Cos((local - 12) * 15 * Math.PI / 180);
            mist[i] = Ramp(moisture[i], .50, .80) * (1 - Ramp(air.WindMs[i], 1, 4)) * (1 - Ramp(sun[i], .05, .45)) *
                Ramp(-Math.Cos((local - 5) * 15 * Math.PI / 180), .3, -.7) * (1 - Ramp(low[i], .5, .9));
            shade[i] = 1 - (1 - .75 * low[i] * (.4 + .6 * dark[i])) * (1 - .45 * middle[i]) * (1 - .2 * high[i]) * (1 - .3 * mist[i]);

            // What someone standing outside can notice, from this hour and earlier ones only.
            bool day = sun[i] > .02;
            double open = 1 - low[i];
            seenHigh[i] = day && !(doubtful(hour) || TooSlow(air.HighMs[i])) ? high[i] * Ramp(open, .15, .45) : 0;
            seenMiddle[i] = day ? middle[i] * Ramp(open, .1, .4) : 0;
            cover[i] = 1 - (1 - low[i]) * (1 - .7 * middle[i]);
            sinceWet = mm[i] > 0 ? 0 : sinceWet + 1;
            int five = Math.Max(0, i - 5);
            double turned = Math.Abs(Math.IEEERemainder(air.WindFrom[i] - air.WindFrom[five], 360));
            sign[i] = mm[i] > 0 ? SkySign.Rain :
                day && low[i] >= .60 && dark[i] >= .25 && h < .6 ? SkySign.DarkBank :
                day && h >= .6 && depth[i] >= .28 && depth[i] > depth[Math.Max(0, i - 2)] ? SkySign.Towers :
                seenHigh[i] >= .35 || seenMiddle[i] >= .25 ? SkySign.Veil :
                seenHigh[i] >= .12 ? SkySign.Streaks :
                sinceWet <= 6 && cover[i] < .45 && cover[i] <= cover[Math.Max(0, i - 3)] ? SkySign.Clearing :
                turned >= 60 && air.WindMs[i] >= 2 && air.WindMs[five] >= 1 ? SkySign.WindTurn :
                day && low[i] >= .06 && low[i] < .60 && h >= .5 ? SkySign.Puffs :
                mist[i] >= .3 ? SkySign.Mist :
                cover[i] >= .5 ? SkySign.Grey : SkySign.Clear;
        }
        return new()
        {
            Low = low, Middle = middle, High = high, SeenMiddle = seenMiddle, SeenHigh = seenHigh, Cover = cover, Dark = dark,
            Heaped = heaped, Depth = depth, Mist = mist, Sun = sun, Shade = shade, Sign = sign,
        };
    }

    // Damp air keeps the cloud that is carried into it, and air sinking under a high clears it.
    private static double Gate(double moisture) => .35 + .65 * Ramp(moisture, .1, .6);
    private static double Sinking(double passingHpa, double ascent) => Unit(passingHpa / 6) * Unit(2 * (1 - ascent));
    private static double Arrived(double carried) => Ramp(carried, .03, .40);
    private static double MiddleOf(double gate, double carried, double heaps, double ascent) =>
        Math.Max(.85 * (gate * Arrived(carried)), .5 * (1 - heaps) * Ramp(ascent, .7, 1.3));
    /// <summary>Upper wind too weak to trust where it carries high cloud.</summary>
    private static bool TooSlow(double highMs) => highMs / 1.36 < 8;

    /// <summary>
    /// The wide cloud over a place in one hour, for the planet view: what fronts, lows, monsoons and damp air lifted together
    /// make, by the same rules as above. Leaves out the separate heaps and shower tops of a warm day, too small to see from space.
    /// </summary>
    /// <param name="systems">Every system alive from 14 hours before to 9 hours after.</param>
    internal static (double Low, double Middle, double High, double Dark) Wide(
        AtmosphereSystems world, List<MovingSystem> systems, in AtmospherePlace place, long hour)
    {
        // A front's lift reaches several hours to either side.
        const int around = 9;
        SiteAir near = SiteAir.Read(world, systems, place, hour - around, 2 * around + 1, background: false);
        SiteAir air = SiteAir.Read(world, systems, place, hour, 1);
        var rules = new PlaceRules(world, place, timing: true);
        RisingAir up = rules.At(hour, air.RainEast[0], air.RainNorth[0], FrontalLift(near.Lift, near.WarmBreak, near.DrySlot)[around], air.Squall[0]);
        double ascent = up.Lift * Math.Sqrt(up.Moisture) / rules.Threshold, h = up.Heat / (up.Heat + up.Other + .05);
        var (carriedLow, carriedMiddle, carriedHigh) = Carried(systems, place, air, hour, new double[1], new double[1]);
        double gate = Gate(up.Moisture);
        double low = Math.Max((1 - h) * (.95 * Ramp(ascent, .35, 1)), .6 * (gate * Arrived(carriedLow[0]))) * (1 - .5 * Sinking(air.Passing[0], ascent));
        double high = Doubtful(world.Winds, place)(hour) || TooSlow(air.HighMs[0]) ? 0 : .9 * (gate * Arrived(carriedHigh[0]));
        return (low, MiddleOf(gate, carriedMiddle[0], h, ascent), high, (1 - h) * Ramp(ascent, .6, 1.3));
    }

    /// <summary>
    /// Where the model's upper wind is not to be trusted, so high cloud should give no hint: near the equator, and on the
    /// warm western side of a tropical ocean.
    /// </summary>
    private static Func<long, bool> Doubtful(AtmosphereWinds winds, in AtmospherePlace place)
    {
        double size = Math.Abs(place.LatitudeDeg);
        if (size < 10)
            return _ => true;
        if (size > 30)
            return _ => false;
        int row = Math.Min((int)((place.LatitudeDeg + 90) / CellDeg), Rows - 1);
        double around = (place.LongitudeDeg + 180) % 360;
        int column = (int)((around < 0 ? around + 360 : around) / CellDeg);
        const int across = 10;
        double wet = 0;
        var warm = new double[4];
        for (int j = 0; j < across; j++)
        {
            int k = row * Columns + (column + j) % Columns;
            wet += winds.Grid.Ocean[k];
            for (int n = 0; n < 4; n++)
                warm[n] += winds.SeaC[n][k] * winds.Grid.Ocean[k];
        }
        if (wet / across < .6)
            return _ => false;
        return hour =>
        {
            var (a, b, share) = AtmosphereSystems.Season(hour);
            return (warm[a] * (1 - share) + warm[b] * share) / wet >= 26;
        };
    }

    /// <summary>Low, middle and high cloud made upwind and carried here. Fills in the upper wind that carries the high cloud.</summary>
    private static (double[] Low, double[] Middle, double[] High) Carried(List<MovingSystem> systems, in AtmospherePlace place, SiteAir air,
        long first, double[] highEast, double[] highNorth)
    {
        // Cloud moves with the wind at its own height, in degrees per hour on the same quick clock as the systems.
        const double lowScale = AtmosphereWinds.LowerMs * 1.55 * .11, highScale = AtmosphereWinds.UpperMs / 1.36 * .11;
        int count = highEast.Length;
        double[] lowEast = new double[count], lowNorth = new double[count], middleEast = new double[count], middleNorth = new double[count];
        for (int i = 0; i < count; i++)
        {
            (lowEast[i], lowNorth[i]) = (air.LowEast[i] * lowScale, air.LowNorth[i] * lowScale);
            double east = air.HighEast[i] * highScale, north = air.HighNorth[i] * highScale;
            double slower = Math.Min(1, 3 / Math.Max(Math.Sqrt(east * east + north * north), 1e-9));
            (highEast[i], highNorth[i]) = (east * slower, north * slower);
            (middleEast[i], middleNorth[i]) = ((lowEast[i] + highEast[i]) / 2, (lowNorth[i] + highNorth[i]) / 2);
        }
        return (Carried(systems, place, first, lowEast, lowNorth, 3, 2, true), Carried(systems, place, first, middleEast, middleNorth, 8, 5, false),
            Carried(systems, place, first, highEast, highNorth, 14, 9, false));
    }

    /// <summary>Cloud made by lift upwind, carried here and fading with age.</summary>
    private static double[] Carried(List<MovingSystem> systems, in AtmospherePlace place, long first,
        double[] east, double[] north, int longest, double fade, bool useStrength)
    {
        int count = east.Length;
        Direction site = Direction.At(place.LongitudeDeg, place.LatitudeDeg);
        var (e, n) = site.Basis();
        var speed = new double[count];
        var toward = new Direction[count];
        double fastest = 0;
        for (int i = 0; i < count; i++)
        {
            speed[i] = Math.Sqrt(east[i] * east[i] + north[i] * north[i]);
            fastest = Math.Max(fastest, speed[i]);
            toward[i] = 1 / Math.Max(speed[i], 1e-9) * (east[i] * e + north[i] * n);
        }
        double reach = Math.Min(179, longest * fastest + 1);
        var weight = new double[longest + 1];
        for (int age = 0; age <= longest; age++)
            weight[age] = Math.Exp(-age / fade);
        var best = new double[count];
        foreach (MovingSystem system in systems)
        {
            long last = system.FirstHour + system.Hours.Length - 1;
            if (!system.IsLow || system.FirstHour > first + count - 1 || last + longest < first ||
                Math.Acos(Math.Clamp(system.Middle.Dot(site), -1, 1)) * 180 / Math.PI > system.ReachDeg + reach)
                continue;
            double front = useStrength ? system.FrontStrength : 1;
            double edge = Math.Cos(((system.Winter is { } w ? Math.Max(system.ColdLength, w.RadiusDeg) : system.ColdLength) + 2 * MovingSystem.WarmHalfWidth) * Math.PI / 180);
            int from = (int)Math.Max(0, first - longest - system.FirstHour), to = (int)Math.Min(system.Hours.Length, first + count - system.FirstHour);
            for (int k = from; k < to; k++)
            {
                ref readonly SystemHour hour = ref system.Hours[k];
                if (!hour.HasFronts)
                    continue;
                double winterHpa = system.Winter is { } wh ? wh.Hpa[k] : 0;
                for (int age = 0; age <= longest; age++)
                {
                    long i = system.FirstHour + k + age - first;
                    if (i < 0 || i >= count)
                        continue;
                    double angle = age * speed[i] * Math.PI / 180;
                    Direction source = Math.Cos(angle) * site - Math.Sin(angle) * toward[i];
                    if (hour.Centre.Dot(source) >= edge)
                        best[i] = Math.Max(best[i], LiftAt(system, hour, source, front, winterHpa) * weight[age]);
                }
            }
        }
        return best;
    }

    private static double LiftAt(MovingSystem system, in SystemHour hour, Direction place, double front, double winterHpa)
    {
        MovingSystem.Position at = MovingSystem.Locate(hour, place);
        double up = Math.Max(system.InWarm(at) ? MovingSystem.WarmLift(hour, at, front) : 0,
            system.InCold(at) ? system.ColdLift(hour, at, front) : 0);
        if (system.Winter is { } winter && winterHpa < 0)
        {
            var ww = MovingSystem.WinterAt(hour, at, winter.RadiusDeg, winterHpa, place.Latitude);
            up = Math.Max(up, Math.Max(ww.WarmLift, Math.Max(ww.ColdLift, Math.Max(ww.WrapLift, ww.Squall))));
        }
        if (up > 0)
            return up;
        double core = system.Core(at.Distance).Share;
        return Math.Abs(system.PeakHpa * hour.Strength * core) >= 1 ? .20 * (hour.Strength * hour.Turning) * core : 0;
    }
}
