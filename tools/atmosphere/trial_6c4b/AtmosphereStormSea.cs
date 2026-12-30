// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static PlanetsmithLocalWeather.AtmosphereGrid;

namespace PlanetsmithLocalWeather;

/// <summary>What a storm meets at one place and moment, before the trails of other storms.</summary>
/// <param name="SeaC">Water temperature, or not a number over land.</param>
/// <param name="Damp">Moisture of the air, 0 to 1.</param>
/// <param name="ShearMs">Difference between the lower and upper wind, which tears storms apart.</param>
/// <param name="Spin">Turning, gathering and pressure ring of the lower air. They set how wide a storm grows.</param>
internal readonly record struct StormAir(
    double SeaC, double Land, double Damp, double ShearMs, double Spin, double Gather, double Ring);

/// <summary>Wind in metres per second towards the east and north, low and high.</summary>
internal readonly record struct StormFlow(double East, double North, double HighEast, double HighNorth)
{
    internal double Shear => Math.Sqrt((HighEast - East) * (HighEast - East) + (HighNorth - North) * (HighNorth - North));
}

/// <summary>
/// Sea and wind as typhoons feel them. Three corrections, fitted on Earth, apply to typhoons only and leave everyday
/// weather alone. Repeats tools/atmosphere/climate_3e.py and structure_3b.py.
/// </summary>
internal sealed class AtmosphereStormSea
{
    private readonly AtmosphereGrid grid;
    private readonly double[] nearLand;
    private readonly double[][] sea, usual, pressure, spin, gather, ring, east, north, highEast, highNorth;

    internal double[][] SeaC => sea;
    internal IEnumerable<double[]> Fields => [.. east.Zip(north, highEast).Zip(highNorth, (a, b) => new[] { a.First, a.Second, a.Third, b }).SelectMany(f => f)];
    internal double[][] Spin => spin;
    internal double[][] Gather => gather;
    internal double[][] Ring => ring;
    internal double[] NearLand => nearLand;

    internal AtmosphereStormSea(AtmosphereWinds winds)
    {
        grid = winds.Grid;
        nearLand = Smooth(grid.Land, 5);
        double[] wet = Smooth(grid.Ocean, 4);
        double[][] Four() => new double[4][];
        (sea, usual, pressure, spin, gather, ring) = (Four(), Four(), Four(), Four(), Four(), Four());
        (east, north, highEast, highNorth) = (Four(), Four(), Four(), Four());
        Parallel.For(0, 4, n =>
        {
            WindDate date = winds.Dates[n];
            usual[n] = date.TemperatureC;
            pressure[n] = date.Surface;
            sea[n] = Level(winds.SeaC[n], winds.SeaChangeC[n]);

            double[] low = Field((_, k) => date.LowerWind.East[k] * AtmosphereWinds.LowerMs);
            double[] lowNorth = Field((_, k) => date.LowerWind.North[k] * AtmosphereWinds.LowerMs);
            var (uEast, uNorth) = Slope(Smooth(low, 6));
            var (vEast, vNorth) = Slope(Smooth(lowNorth, 6));
            // The accepted rules were fitted with the slope for each degree times ten degrees in radians.
            spin[n] = Field((i, k) => Math.Sign(Latitude[i]) * (vEast[k] - uNorth[k]) * (10 * Math.PI / 180));
            gather[n] = Field((_, k) => -(uEast[k] + vNorth[k]) * (10 * Math.PI / 180));
            double[] wide = Smooth(date.Surface, 12), near = Smooth(date.Surface, 4);
            ring[n] = Field((_, k) => wide[k] - near[k]);

            // Over the warmest sea the upper wind turns west and eases.
            double[] warm = Smooth(Field((_, k) => Math.Clamp((sea[n][k] - 25) / 5, 0, 1) * grid.Ocean[k]), 4);
            warm = Field((_, k) => Math.Clamp(warm[k] / Math.Max(wet[k], .1), 0, 1));
            highEast[n] = Field((_, k) => low[k] + (date.UpperWind.East[k] * AtmosphereWinds.UpperMs - low[k]) * (1 - .30 * warm[k]) - 5 * warm[k]);
            highNorth[n] = Field((_, k) => lowNorth[k] + (date.UpperWind.North[k] * AtmosphereWinds.UpperMs - lowNorth[k]) * (1 - .30 * warm[k]));
            east[n] = low;
            // The model's lower wind blows across the equator too strongly.
            north[n] = Field((i, k) => lowNorth[k] * (.1 + .9 * Math.Clamp(Math.Abs(Latitude[i]) / 12, 0, 1)));
        });
    }

    /// <summary>Currents move heat along a latitude. This takes out the part that cools or warms the whole belt.</summary>
    private double[] Level(double[] temperature, double[] change)
    {
        double[] belt = Row(i =>
        {
            double sum = 0, water = 0;
            for (int k = i * Columns; k < (i + 1) * Columns; k++)
                (sum, water) = (sum + change[k] * grid.Ocean[k], water + grid.Ocean[k]);
            return sum / Math.Max(water, 1e-9);
        });
        double[] smooth = Row(i =>
        {
            double sum = 0;
            for (int n = -2; n <= 2; n++)
                sum += belt[Math.Clamp(i + n, 0, Rows - 1)] / 5;
            return sum;
        });
        return Field((i, k) => temperature[k] - smooth[i]);
    }

    internal static int CellAt(double lon, double lat)
    {
        double across = (lon + 180) % 360;
        return Math.Clamp((int)((lat + 90) / CellDeg), 0, Rows - 1) * Columns +
            (int)((across < 0 ? across + 360 : across) / CellDeg) % Columns;
    }

    /// <summary>The four cell centres around a place.</summary>
    internal readonly struct Spot
    {
        private readonly int a, b, c, d;
        private readonly double x, y;

        internal Spot(double lon, double lat)
        {
            double column = (lon + 180 - CellDeg / 2) / CellDeg, row = Math.Clamp((lat + 90 - CellDeg / 2) / CellDeg, 0, Rows - 1);
            int j = (int)Math.Floor(column), i = Math.Min((int)Math.Floor(row), Rows - 2);
            (x, y) = (column - j, row - i);
            int left = (j % Columns + Columns) % Columns, right = (left + 1) % Columns;
            (a, b, c, d) = (i * Columns + left, i * Columns + right, (i + 1) * Columns + left, (i + 1) * Columns + right);
        }

        internal double Of(double[] f) => (1 - y) * ((1 - x) * f[a] + x * f[b]) + y * ((1 - x) * f[c] + x * f[d]);
    }

    private const double DayTicks = 60000;

    /// <summary>Storms ride on wind that changes evenly between the four dates.</summary>
    internal StormFlow Flow(in Spot spot, long tick)
    {
        double at = (Mod(tick, 60 * (long)DayTicks) / DayTicks - 5) / 15;
        int i = (int)Math.Floor(at), one = (i + 4) % 4, two = (i + 5) % 4;
        double w = at - i;
        double Mix(double[][] f, in Spot s) => (1 - w) * s.Of(f[one]) + w * s.Of(f[two]);
        return new(Mix(east, spot), Mix(north, spot), Mix(highEast, spot), Mix(highNorth, spot));
    }

    internal static long Mod(long a, long b) => (a % b + b) % b;

    internal StormAir Air(double lon, double lat, long tick, in Spot spot, in StormFlow flow)
    {
        int k = CellAt(lon, lat);
        var (lo, hi, w) = AtmosphereSystems.Season(Mod(tick, 60 * (long)DayTicks) / (DayTicks / 24));
        double Mix(double[][] f, in Spot s) => (1 - w) * s.Of(f[lo]) + w * s.Of(f[hi]);
        double water = grid.Ocean[k] <= 0 ? double.NaN : (1 - w) * sea[lo][k] + w * sea[hi][k];
        double heat = Math.Clamp(((double.IsNaN(water) ? Mix(usual, spot) : water) - 12) / 14, .25, 1);
        double damp = Math.Clamp((1 - .7 * nearLand[k]) * (.85 - .025 * Mix(pressure, spot)) * heat, .05, 1);
        return new(water, grid.Land[k], damp, flow.Shear, Mix(spin, spot), Mix(gather, spot), Mix(ring, spot));
    }
}

/// <summary>A patch of sea of about 2° where storms can form.</summary>
/// <param name="Centre">The tile nearest its middle, which stands for the patch.</param>
/// <param name="Tiles">Every tile in it that is deep, open and warm at some time of the year.</param>
internal sealed record StormPatch(int Region, int Centre, int[] Tiles, double Openness);

/// <summary>
/// Where and when typhoons form. Warm, damp, turning air with little shear over open sea starts more of them.
/// Repeats tools/atmosphere/births_3e.py and formation_3c1b.py.
/// </summary>
internal sealed class AtmosphereStormBirths
{
    /// <summary>Tries in a year for each unit of chance, from Earth's yearly number of storms.</summary>
    internal const double Rate = .08286479405803851;
    private const double SeaRoomDeg = 2.7;
    private const int Farthest = 25, Late = 2;

    // Only the tiles of patches, in order. The whole world would take tens of megabytes.
    private readonly int[] known;
    private readonly double[] longitude, latitude;
    private readonly double[] size;
    /// <summary>Water, shear, spin and moisture of each patch on each day. Not a number where the sea is too cool.</summary>
    private readonly double[] days;
    private readonly double[] season;
    private readonly int late;

    internal StormPatch[] Patches { get; }
    /// <summary>The region number and its patches, first and one past the last.</summary>
    internal (int Region, int First, int End)[] Regions { get; }
    /// <summary>Chance of each region on each day before trails, 60 for each region.</summary>
    internal double[] Plain { get; }

    internal double Longitude(int tile) => longitude[Array.BinarySearch(known, tile)];
    internal double Latitude(int tile) => latitude[Array.BinarySearch(known, tile)];

    internal AtmosphereStormBirths(AtmosphereTiles tiles, AtmosphereGrid grid, AtmosphereStormSea sea, int late = Late, double rise = .7)
    {
        this.late = late;
        Patches = Find(tiles, grid, sea);
        known = [.. Patches.SelectMany(p => p.Tiles.Append(p.Centre)).Distinct().Order()];
        longitude = Array.ConvertAll(known, t => tiles.LongitudeDeg[t]);
        latitude = Array.ConvertAll(known, t => tiles.LatitudeDeg[t]);
        var regions = new List<(int, int, int)>();
        for (int first = 0, end; first < Patches.Length; first = end)
        {
            for (end = first; end < Patches.Length && Patches[end].Region == Patches[first].Region; end++) { }
            regions.Add((Patches[first].Region, first, end));
        }
        Regions = [.. regions];

        int count = Patches.Length;
        size = new double[count];
        days = new double[count * 240];
        season = new double[count * 60];
        foreach (var (region, first, end) in Regions)
        {
            double open = Patches[first..end].Sum(p => (double)p.Tiles.Length);
            double south = 8 + 12 * (region / 144) + 6 * (region % 72 / 36);
            double full = tiles.LatitudeDeg.Length / 72.0 * (Math.Sin((south + 6) * Math.PI / 180) - Math.Sin(south * Math.PI / 180));
            for (int p = first; p < end; p++)
            {
                double turning = Math.Pow(Math.Clamp((Math.Abs(Latitude(Patches[p].Centre)) - 8) / 9, .02, 1), rise);
                size[p] = Patches[p].Tiles.Length / open * Math.Pow(open / full, .41) * turning;
            }
        }
        Parallel.For(0, count, p =>
        {
            double lon = Longitude(Patches[p].Centre), lat = Latitude(Patches[p].Centre);
            var spot = new AtmosphereStormSea.Spot(lon, lat);
            for (int day = 0; day < 60; day++)
            {
                long tick = day * 60000L + 30000;
                StormAir air = sea.Air(lon, lat, tick, spot, sea.Flow(spot, tick));
                Span<double> at = days.AsSpan((p * 60 + day) * 4, 4);
                at.Fill(double.NaN);
                if (air.SeaC >= 26)
                    (at[0], at[1], at[2], at[3]) = (air.SeaC, air.ShearMs, air.Spin + air.Gather, air.Damp);
            }
            // Chances fade faster away from each patch's own best days.
            double best = 0;
            for (int day = 0; day < 60; day++)
                best = Math.Max(best, season[p * 60 + day] = Favour(p, day, 0, 0));
            for (int day = 0; day < 60; day++)
                season[p * 60 + day] = best > 0 ? season[p * 60 + day] / best : 0;
        });
        Plain = new double[Regions.Length * 60];
        for (int r = 0; r < Regions.Length; r++)
            for (int day = 0; day < 60; day++)
                for (int p = Regions[r].First; p < Regions[r].End; p++)
                    Plain[r * 60 + day] += Chance(p, day, 0, 0);
    }

    /// <summary>The chance of a patch on a day, after another storm has cooled its sea and dried its air.</summary>
    internal double Chance(int patch, int day, double cooled, double dried) => Favour(patch, day, cooled, dried) * season[patch * 60 + day];

    /// <summary>Births follow the sea and air of two days before.</summary>
    private double Favour(int patch, int day, double cooled, double dried)
    {
        ReadOnlySpan<double> at = days.AsSpan((patch * 60 + (day - late + 60) % 60) * 4, 4);
        if (double.IsNaN(at[0]))
            return 0;
        static double Heat(double c) => Math.Clamp((c - 12) / 14, .25, 1);
        double water = at[0] - cooled, damp = Math.Clamp(at[3] * Heat(water) / Heat(at[0]) * (1 - dried), .05, 1);
        double warm = water >= 26 ? 3 * .57 * Math.Clamp((water - 26) / 6, 0, 1) : -.55 * (26 - water);
        return size[patch] * Patches[patch].Openness *
            Math.Exp(warm - .92 * at[1] / 10 + .58 * Math.Clamp(at[2] / .06, -3, 4) + 3 * .97 * (damp - .7));
    }

    private static int Degree(double lon) => (int)Math.Floor(lon + 540) % 360;

    private static StormPatch[] Find(AtmosphereTiles tiles, AtmosphereGrid grid, AtmosphereStormSea sea)
    {
        int count = tiles.LatitudeDeg.Length;
        double[] belt = new double[count];
        Parallel.For(0, count, n => belt[n] = Belt(tiles.LongitudeDeg[n], tiles.LatitudeDeg[n], tiles.TrackNorth, tiles.TrackSouth));
        double[] warmest = Field((_, k) => grid.Ocean[k] > 0 ? Math.Max(Math.Max(sea.SeaC[0][k], sea.SeaC[1][k]), Math.Max(sea.SeaC[2][k], sea.SeaC[3][k])) : double.NaN);

        // Land near the tropics by degree of latitude and longitude, and land and sea by degree of belt.
        var shores = new List<Direction>?[2 * (Farthest + 5) * 360];
        int[] dry = new int[2 * 64 * 360], wet = new int[2 * 64 * 360];
        var warm = new List<int>();
        for (int n = 0; n < count; n++)
        {
            double lon = tiles.LongitudeDeg[n], lat = tiles.LatitudeDeg[n], from = Math.Abs(belt[n]);
            bool land = tiles.IsLand[n];
            if (!land && !tiles.IsOcean[n])
                continue;
            // Sea that is colder in summer, as off Somalia, counts as neither. Only the real Earth has any.
            if (from < 64 && (land || tiles.WinterC[n] <= tiles.SummerC[n]))
                (land ? dry : wet)[((belt[n] < 0 ? 64 : 0) + (int)from) * 360 + Degree(lon)]++;
            if (land)
            {
                if (Math.Abs(lat) < Farthest + 5)
                    (shores[((lat < 0 ? Farthest + 5 : 0) + (int)Math.Abs(lat)) * 360 + Degree(lon)] ??= []).Add(Direction.At(lon, lat));
            }
            else if (from >= 8 && from < Farthest && lat * belt[n] > 0 && Math.Round(tiles.ElevationM[n] + 8192) - 8192 <= -50 &&
                warmest[AtmosphereStormSea.CellAt(lon, lat)] >= 26)
                warm.Add(n);
        }
        double tileDeg = Math.Sqrt(4 * Math.PI / count / .866) * 180 / Math.PI;
        double allowed = .02 * Math.PI * SeaRoomDeg * SeaRoomDeg / (.866 * tileDeg * tileDeg);
        double nearby = Math.Cos(SeaRoomDeg * Math.PI / 180);

        bool Open(int tile)
        {
            double lon = tiles.LongitudeDeg[tile], lat = tiles.LatitudeDeg[tile];
            Direction at = Direction.At(lon, lat);
            int side = (int)(SeaRoomDeg / Math.Cos((Math.Abs(lat) + SeaRoomDeg) * Math.PI / 180)) + 1, found = 0;
            for (int dy = -3; dy <= 3; dy++)
            {
                double y = lat + dy;
                if (Math.Abs(y) >= Farthest + 5)
                    continue;
                int row = ((y < 0 ? Farthest + 5 : 0) + (int)Math.Abs(y)) * 360;
                for (int dx = -side; dx <= side; dx++)
                    if (shores[row + Degree(lon + dx)] is { } land)
                        foreach (Direction shore in land)
                            if (shore.Dot(at) > nearby && ++found > allowed)
                                return false;
            }
            return true;
        }

        // The share of water within about four degrees. Below two fifths no storm forms.
        double Openness(double lon, double from)
        {
            int water = 0, all = 0;
            for (int dy = -4; dy <= 4; dy++)
            {
                double y = from + dy;
                if (y * from <= 0 || Math.Abs(y) >= 64)
                    continue;
                int row = ((y < 0 ? 64 : 0) + (int)Math.Abs(y)) * 360;
                for (int dx = -4; dx <= 4; dx++)
                {
                    int k = row + Degree(lon + dx);
                    water += wet[k];
                    all += dry[k] + wet[k];
                }
            }
            return all == 0 ? 0 : Math.Clamp(((double)water / all - .4) / .4, 0, 1);
        }

        var good = new double[warm.Count];
        Parallel.For(0, warm.Count, n =>
        {
            double openness = Openness(tiles.LongitudeDeg[warm[n]], belt[warm[n]]);
            good[n] = openness > 0 && Open(warm[n]) ? openness : 0;
        });

        var patches = new SortedDictionary<(int Region, int Column, int Row), (double Gap, int Tile, double Openness, List<int> Tiles)>();
        for (int n = 0; n < warm.Count; n++)
        {
            if (good[n] <= 0)
                continue;
            int tile = warm[n];
            double from = Math.Abs(belt[tile]), x = (tiles.LongitudeDeg[tile] + 540) % 360;
            int column = (int)(x / 10), row = from < 14 ? 0 : from < 20 ? 1 : 2;
            int region = (row == 2 ? 144 : 0) + (belt[tile] < 0 ? 72 : 0) + (row == 1 ? 36 : 0) + column;
            double lx = x - column * 10, ly = from - (8 + row * 6);
            int sx = Math.Min(4, (int)(lx / 2)), sy = Math.Min(3, (int)(ly / 1.5));
            double dx = lx - (sx * 2 + 1), dy = ly - (sy * 1.5 + .75), gap = dx * dx + dy * dy;
            var key = (region, sx, sy);
            if (!patches.TryGetValue(key, out var patch))
                patch = (double.MaxValue, 0, 0, []);
            patch.Tiles.Add(tile);
            if (gap < patch.Gap)
                (patch.Gap, patch.Tile, patch.Openness) = (gap, tile, good[n]);
            patches[key] = patch;
        }
        return [.. patches.Select(p => new StormPatch(p.Key.Region, p.Value.Tile, [.. p.Value.Tiles], p.Value.Openness))];
    }
}
