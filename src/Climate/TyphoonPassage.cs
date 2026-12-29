// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using static System.Math;

namespace PlanetsmithLocalWeather;

/// <summary>One track at one colony. The eye and both eyewalls can cross between hourly samples.</summary>
internal sealed class TyphoonPassage
{
    private readonly AtmosphereStorm storm;
    private readonly Direction place, east, north;
    private readonly double latitude, ownSize;
    private readonly long end;

    internal ulong Id => storm.Id;
    internal AtmosphereStorm Storm => storm;
    internal long Formed => storm.Start;
    internal long FirstHour => storm.FirstHour;
    internal long EndTick => end;
    internal long SampleEndTick => AtmosphereStorm.HourAfter(end) * AtmosphereStorm.Hour;
    internal float FloodStrength { get; }
    internal long ClosestHour { get; }
    internal long WettestHour { get; }
    internal double PeakMs { get; }

    internal TyphoonPassage(AtmosphereStorm storm, double lon, double lat, AtmosphereStormSite.Hour[] hours)
    {
        this.storm = storm;
        latitude = lat;
        ownSize = AtmosphereStormWinds.OwnSize(storm);
        place = Direction.At(lon, lat);
        (east, north) = place.Basis();
        end = storm.Path[storm.Shown - 1].Tick;
        double nearest = double.PositiveInfinity, wettest = 0;
        foreach (var h in hours)
        {
            if (h.Distance < nearest)
                (nearest, ClosestHour) = (h.Distance, h.At);
            if (h.RainMm > wettest)
                (wettest, WettestHour) = (h.RainMm, h.At);
            PeakMs = Max(PeakMs, h.WindMs);
        }

        // 3D-2's closest-approach strength, with the current wind footprint as the reach.
        // The local wind in the calm eye would make a direct hit look like a miss.
        long tick = ClosestHour * AtmosphereStorm.Hour;
        long index = DivRem(tick - storm.Start, AtmosphereStorm.Step, out long left);
        double size = storm.Path[index].SizeDeg;
        size += (storm.Path[index + 1].SizeDeg - size) * left / AtmosphereStorm.Step;
        double wind = storm.WindAt(tick);
        double reach = AtmosphereStormWinds.Shape(wind, AtmosphereStormWinds.Width(ownSize, size, lat)).Edge;
        FloodStrength = (float)(Min(1, wind / 50) * Max(0, 1 - nearest * nearest / (reach * reach)));
    }

    // Resolve the inner circulation from the track. Linear interpolation between hourly winds can both
    // miss the lull and turn a reversal into a sustained gale rotating through 180 degrees.
    internal WeatherMoment Resolve(in WeatherMoment m, long tick)
    {
        if (tick < storm.Start || tick >= end)
            return m;
        long index = DivRem(tick - storm.Start, AtmosphereStorm.Step, out long left);
        ref readonly StormFix a = ref storm.Path[index];
        ref readonly StormFix b = ref storm.Path[index + 1];
        double t = left / (double)AtmosphereStorm.Step;
        double Mix(double x, double y) => x + t * (y - x);
        double wind = Mix(a.WindMs, b.WindMs);
        if (wind < 33)
            return m;

        double width = AtmosphereStormWinds.Width(ownSize, Mix(a.SizeDeg, b.SizeDeg), latitude);
        double peak = AtmosphereStormWinds.Shape(wind, width).Peak;
        Direction centre = storm.CentreAt(tick);
        double radius = AtmosphereStorm.Distance(centre, place) / peak;
        if (radius >= 2)
            return m;

        // Blend back to the ordinary hourly field outside the ring of maximum winds.
        float weight = (float)Min(1, 2 - radius);
        float from = (float)AtmosphereStormSite.FromCentre(centre.Dot(east), centre.Dot(north), latitude);
        float speed = (float)AtmosphereStormWinds.WindAt(radius * peak, wind, width);
        // 3D-2 uses 55% of the radius of maximum wind. Ease down through its inner edge.
        bool canClear = Mix(a.Northern, b.Northern) < .55 && Mix(a.Land, b.Land) < .5;
        float clear = canClear ? (float)Clamp((.55 - radius) / .2, 0, 1) : 0f;
        float Blend(float previous) => (previous + weight * (speed - previous)) * (1 - clear);
        var current = m with
        {
            WindMs = Blend(m.WindMs), LocalMs = Blend(m.LocalMs),
            WindFrom = WeatherSource.Turn(m.WindFrom, from, weight),
            LocalFrom = WeatherSource.Turn(m.LocalFrom, from, weight),
        };
        return clear <= 0 ? current : current with
        {
            EyeClear = clear, Falling = FallingKind.None, Mm = 0, Sign = "clear",
            Low = 0, Mid = 0, High = 0, Cover = 0, Heaped = 0, Depth = 0,
            Dark = m.Dark * (1 - clear), Shade = m.Shade * (1 - clear),
        };
    }
}
