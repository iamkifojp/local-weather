// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PlanetsmithLocalWeather;

/// <summary>Wide cloud over a place, seen from space. All run from 0 to 1.</summary>
internal readonly record struct WideCloud(float Low, float Middle, float High, float Dark)
{
    internal static WideCloud Mix(in WideCloud a, in WideCloud b, float t) =>
        new(a.Low + t * (b.Low - a.Low), a.Middle + t * (b.Middle - a.Middle), a.High + t * (b.High - a.High), a.Dark + t * (b.Dark - a.Dark));
}

/// <summary>
/// What the cloud needs to know about the ground, averaged onto a net of cells about <see cref="CellDeg"/> apart everywhere, so
/// rows near the poles have fewer. Fill it on one thread, then <see cref="Finish"/> it and share it freely.
/// </summary>
internal sealed class PlanetCells
{
    internal const double CellDeg = 1.25;
    private const int Rows = (int)(180 / CellDeg), Values = 7;

    private readonly int[] first = new int[Rows + 1];
    private readonly double[] sums;
    private readonly int[] counts;
    internal AtmospherePlace[] Places { get; private set; } = [];

    internal PlanetCells()
    {
        for (int i = 0; i < Rows; i++)
            first[i + 1] = first[i] + Math.Max(4, (int)Math.Round(360 / CellDeg * Math.Cos(Latitude(i) * Math.PI / 180)));
        (sums, counts) = (new double[first[Rows] * Values], new int[first[Rows]]);
    }

    private static double Latitude(int row) => -90 + CellDeg * (row + .5);

    internal void Add(double lon, double lat, double elevationM, double winterC, double summerC, double dampness, double inland, double monsoon)
    {
        int row = Math.Clamp((int)((lat + 90) / CellDeg), 0, Rows - 1), across = first[row + 1] - first[row];
        int k = first[row] + Math.Min((int)(Around(lon) * across), across - 1);
        counts[k]++;
        ReadOnlySpan<double> values = [elevationM, winterC, summerC, dampness, inland, monsoon];
        for (int v = 0; v < values.Length; v++)
            sums[k * Values + v] += values[v];
    }

    internal PlanetCells Finish()
    {
        var places = new AtmospherePlace[counts.Length];
        for (int row = 0; row < Rows; row++)
        {
            int across = first[row + 1] - first[row];
            for (int j = 0; j < across; j++)
            {
                // A cell without a tile of its own copies the nearest one along its row, or is open sea.
                int from = -1;
                for (int step = 0; step <= across / 2 && from < 0; step++)
                    from = counts[first[row] + (j + step) % across] > 0 ? first[row] + (j + step) % across :
                        counts[first[row] + (j - step + across) % across] > 0 ? first[row] + (j - step + across) % across : -1;
                double Of(int v) => from < 0 ? v == 3 ? 1.2 : 0 : sums[from * Values + v] / counts[from];
                places[first[row] + j] = new(-180 + 360 * (j + .5) / across, Latitude(row), Of(0), Of(1), Of(2), 0, Of(3), Of(4), Of(5));
            }
        }
        Places = places;
        return this;
    }

    private static double Around(double lon)
    {
        double turn = (lon + 180) / 360;
        return turn - Math.Floor(turn);
    }

    /// <summary>The same field with each sheet thinning out over a few degrees at its edge, for looks.</summary>
    internal WideCloud[] Softened(WideCloud[] field)
    {
        var soft = new WideCloud[field.Length];
        for (int k = 0; k < soft.Length; k++)
        {
            Direction middle = Direction.At(Places[k].LongitudeDeg, Places[k].LatitudeDeg);
            var (east, north) = middle.Basis();
            float low = 2 * field[k].Low, mid = 2 * field[k].Middle, high = 2 * field[k].High, dark = 2 * field[k].Dark, sum = 2;
            for (int ring = 1; ring <= 2; ring++)
                for (int a = 0; a < 8; a++)
                {
                    double turn = (a + .5 * ring) * Math.PI / 4, far = 1.1 * ring * Math.PI / 180;
                    Direction at = (middle + far * Math.Cos(turn) * east + far * Math.Sin(turn) * north).Unit;
                    WideCloud near = Read(field, at.Longitude, at.Latitude);
                    float weight = ring == 1 ? .7f : .35f;
                    (low, mid, high, dark, sum) = (low + weight * near.Low, mid + weight * near.Middle, high + weight * near.High, dark + weight * near.Dark, sum + weight);
                }
            soft[k] = new(low / sum, mid / sum, high / sum, dark / sum);
        }
        return soft;
    }

    /// <summary>The value of a finished field at any point, smooth between cells.</summary>
    internal WideCloud Read(WideCloud[] field, double lon, double lat)
    {
        double at = Math.Clamp((lat + 90) / CellDeg - .5, 0, Rows - 1);
        int low = Math.Min((int)at, Rows - 2);
        double around = Around(lon);
        return WideCloud.Mix(Along(low), Along(low + 1), (float)(at - low));

        WideCloud Along(int row)
        {
            int across = first[row + 1] - first[row];
            double x = around * across - .5;
            int j = (int)Math.Floor(x);
            return WideCloud.Mix(field[first[row] + (j + across) % across], field[first[row] + (j + 1) % across], (float)(x - j));
        }
    }
}

/// <summary>
/// The planet's wide cloud in one hour. It asks the same rules as a colony's own sky, so a front, low or typhoon on the map has its
/// cloud over the colony at that hour. Uses no game objects and none of the game's random numbers. Safe on any thread.
/// </summary>
internal sealed class PlanetClouds(AtmosphereSystems world, List<MovingSystem> systems, AtmosphereStorm[] storms, long hour)
{
    internal const int Before = 14, After = 10;
    internal const double KmPerDeg = 111.2;
    /// <summary>How many cores the work may take, so that the game keeps the rest.</summary>
    private static readonly ParallelOptions Share = new() { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 3, 1, 4) };

    /// <summary>A square or 2:1 picture of cloud. Four bytes a point: red, green, blue and how solid it is.</summary>
    internal sealed record Picture(int Width, int Height, byte[] Rgba);

    /// <summary>Cloud from fronts, lows, monsoons and damp rising air. Typhoons come on top, in <see cref="At"/>.</summary>
    internal WideCloud Ordinary(in AtmospherePlace place)
    {
        var (low, middle, high, dark) = SiteSky.Wide(world, systems, place, hour);
        return new((float)low, (float)middle, (float)high, (float)dark);
    }

    /// <summary>All the wide cloud over one place, before it is broken up for looks.</summary>
    internal WideCloud At(in AtmospherePlace place) => WithStorms(Ordinary(place), Direction.At(place.LongitudeDeg, place.LatitudeDeg), 0, 0, out _);

    internal WideCloud[] Field(PlanetCells cells)
    {
        var field = new WideCloud[cells.Places.Length];
        Parallel.For(0, field.Length, Share, k => field[k] = Ordinary(cells.Places[k]));
        return field;
    }

    /// <summary>The whole planet, west to east from 180° and south to north.</summary>
    internal Picture Whole(PlanetCells cells, int height = 512)
    {
        WideCloud[] field = cells.Softened(Field(cells));
        var picture = new Picture(2 * height, height, new byte[8 * height * height]);
        Parallel.For(0, height, Share, y =>
        {
            double lat = -90 + 180 * (y + .5) / height;
            for (int x = 0; x < picture.Width; x++)
            {
                double lon = -180 + 360 * (x + .5) / picture.Width;
                Direction at = Direction.At(lon, lat);
                Direction from = Bent(at);
                Paint(picture, x, y, cells.Read(field, from.Longitude, from.Latitude), at, 1, fine: false);
            }
        });
        Blur(picture);
        return picture;
    }

    /// <summary>Lets every edge of a whole-planet picture fade over about a degree, keeping a little of the fine detail.</summary>
    private static void Blur(Picture picture)
    {
        const double sigma = 1.7, keep = .2;
        var (width, height, rgba) = picture;
        var across = new float[width * height];
        Parallel.For(0, height, Share, y =>
        {
            // Points crowd together towards the poles, so more of them make up the same distance.
            double wide = Math.Min(sigma / Math.Max(Math.Cos((-90 + 180 * (y + .5) / height) * Math.PI / 180), .05), 12);
            float[] weights = Bell(wide);
            for (int x = 0; x < width; x++)
            {
                float sum = weights[0] * rgba[4 * (y * width + x) + 3];
                for (int i = 1; i < weights.Length; i++)
                    sum += weights[i] * (rgba[4 * (y * width + (x + i) % width) + 3] + rgba[4 * (y * width + (x - i + width) % width) + 3]);
                across[y * width + x] = sum;
            }
        });
        float[] up = Bell(sigma);
        Parallel.For(0, height, Share, y =>
        {
            for (int x = 0; x < width; x++)
            {
                float sum = up[0] * across[y * width + x];
                for (int i = 1; i < up.Length; i++)
                    sum += up[i] * (across[Math.Min(y + i, height - 1) * width + x] + across[Math.Max(y - i, 0) * width + x]);
                ref byte solid = ref rgba[4 * (y * width + x) + 3];
                solid = (byte)Math.Round(keep * solid + (1 - keep) * sum);
            }
        });

        static float[] Bell(double wide)
        {
            var weights = new float[(int)Math.Ceiling(2.5 * wide) + 1];
            double sum = 0;
            for (int i = 0; i < weights.Length; i++)
                sum += (i == 0 ? 1 : 2) * (weights[i] = (float)Math.Exp(-i * i / (2 * wide * wide)));
            for (int i = 0; i < weights.Length; i++)
                weights[i] /= (float)sum;
            return weights;
        }
    }

    /// <summary>Up to a degree aside. The winds are known on a coarse grid, whose straight edges would show from space.</summary>
    internal static Direction Bent(Direction at)
    {
        double Aside(int salt) => .035 * (Pattern(at, 9, 3, salt) - .5);
        return new Direction(at.X + Aside(21), at.Y + Aside(31), at.Z + Aside(41)).Unit;
    }

    /// <summary>
    /// The cloud a colony can see, fading out towards the edge of its sight. East is right and north is up, and distance from the
    /// middle is true. The ground is taken to be like the colony's own, so the middle always matches its sky.
    /// </summary>
    internal Picture Around(AtmospherePlace home, double radiusDeg, int size = 192)
    {
        int steps = Math.Clamp((int)Math.Ceiling(radiusDeg / .35), 3, 16), nodes = 2 * steps + 1;
        Direction middle = Direction.At(home.LongitudeDeg, home.LatitudeDeg);
        var (east, north) = middle.Basis();
        var field = new WideCloud[nodes * nodes];
        Direction Point(double right, double up)
        {
            double far = Math.Sqrt(right * right + up * up), angle = far * radiusDeg * Math.PI / 180;
            return far < 1e-9 ? middle : Math.Cos(angle) * middle + Math.Sin(angle) / far * (right * east + up * north);
        }
        Parallel.For(0, field.Length, Share, k =>
        {
            Direction at = Point(k % nodes / (double)steps - 1, k / nodes / (double)steps - 1);
            field[k] = Ordinary(k == field.Length / 2 ? home : home with { LongitudeDeg = at.Longitude, LatitudeDeg = at.Latitude });
        });
        var picture = new Picture(size, size, new byte[4 * size * size]);
        Parallel.For(0, size, Share, y =>
        {
            for (int x = 0; x < size; x++)
            {
                double right = 2 * (x + .5) / size - 1, up = 2 * (y + .5) / size - 1, far = Math.Sqrt(right * right + up * up);
                if (far >= 1)
                {
                    picture.Rgba.AsSpan(4 * (y * size + x), 3).Fill(250);
                    continue;
                }
                Direction at = Point(right, up);
                // Sight ends in haze, not in a drawn circle.
                double seen = 1 - AtmosphereGrid.Ramp(far * (1 + .3 * (Pattern(at, 40, 3, 51) - .5) * (1 - far)), .1, 1);
                double u = (right + 1) * steps, v = (up + 1) * steps;
                int i = Math.Min((int)u, nodes - 2), j = Math.Min((int)v, nodes - 2);
                WideCloud Row(int row) => WideCloud.Mix(field[row * nodes + i], field[row * nodes + i + 1], (float)(u - i));
                Paint(picture, x, y, WideCloud.Mix(Row(j), Row(j + 1), (float)(v - j)), at, seen, fine: true);
            }
        });
        return picture;
    }

    private WideCloud WithStorms(WideCloud cloud, Direction at, double ragged, double leastEye, out double arms)
    {
        double eye = 0;
        arms = 1;
        foreach (AtmosphereStorm storm in storms)
        {
            var (beyond, far, high, open, spiral) = AtmosphereStormSite.CloudAt(storm, hour * AtmosphereStorm.Hour, at, leastEye);
            double rain = Math.Clamp(.5 - .6 * beyond + ragged * far, 0, 1);
            // Solid in the middle, with arms that show more and more towards the edge.
            if (rain > 0)
                arms = Math.Min(arms, 1 - rain * (1 - spiral) * AtmosphereGrid.Ramp(far, .15, .9));
            cloud = new(Math.Max(cloud.Low, (float)(.95 * rain)), cloud.Middle, Math.Max(cloud.High, (float)high), Math.Max(cloud.Dark, (float)(.7 * rain)));
            eye = Math.Max(eye, open);
        }
        return eye > 0 ? new((float)(cloud.Low * (1 - eye)), (float)(cloud.Middle * (1 - eye)), (float)(cloud.High * (1 - eye)), cloud.Dark) : cloud;
    }

    // Each sheet is broken into banks and gaps by a fixed pattern, so that its cover is about right and the map does not look airbrushed.
    private void Paint(Picture picture, int x, int y, in WideCloud ordinary, Direction at, double seen, bool fine)
    {
        // Clear sky is white too. Black there would draw a dark rim around every cloud.
        int k = 4 * (y * picture.Width + x);
        picture.Rgba.AsSpan(k, 3).Fill(250);
        Direction wound = Wound(at);
        double banks = Pattern(wound, 14, fine ? 6 : 4, 1);
        WideCloud cloud = WithStorms(ordinary, at, 1.6 * (banks - .5), fine ? .06 : .75, out double arms);
        if (cloud.Low + cloud.Middle + cloud.High < .02f)
            return;
        double rows = Pattern(new(wound.X, wound.Y, 2.5 * wound.Z), 18, fine ? 5 : 3, 7);
        double low = .92 * CloudPattern.Shadow((float)banks, cloud.Low, .85f) * (1 - .55 * (1 - arms));
        double middle = .60 * CloudPattern.Shadow((float)(.6 * banks + .4 * rows), cloud.Middle, 1f);
        double high = .5 * CloudPattern.Shadow((float)rows, cloud.High, 1.1f);
        double solid = (1 - (1 - low) * (1 - middle) * (1 - high)) * seen;
        double bright = 1 - low * (.12 * cloud.Dark + .12 * (1 - banks) + .26 * (1 - arms));
        picture.Rgba[k] = (byte)(250 * bright);
        picture.Rgba[k + 1] = (byte)(251 * bright);
        picture.Rgba[k + 2] = (byte)(255 * bright);
        picture.Rgba[k + 3] = (byte)Math.Round(255 * solid);
    }

    /// <summary>Winds the pattern up around each typhoon, more tightly towards its middle, the way the storm draws cloud in.</summary>
    private Direction Wound(Direction at)
    {
        foreach (AtmosphereStorm storm in storms)
        {
            const double reach = 11, turns = 2.4;
            Direction centre = storm.CentreAt(hour * AtmosphereStorm.Hour);
            double d = AtmosphereStorm.Distance(centre, at);
            if (d >= reach)
                continue;
            // A young or dying storm is loose cloud. Only a strong one is wound tight.
            double grown = .3 + .7 * AtmosphereGrid.Ramp(storm.WindAt(hour * AtmosphereStorm.Hour), 15, 38);
            double angle = grown * turns * Math.Log(reach / Math.Max(d, .25)) * (centre.Z >= 0 ? -1 : 1);
            // Turned around the centre as an axis.
            at = (Math.Cos(angle) * at + Math.Sin(angle) * centre.Cross(at) + (1 - Math.Cos(angle)) * centre.Dot(at) * centre).Unit;
        }
        return at;
    }

    /// <summary>A smooth random field on the sphere in which every value from 0 to 1 is about equally common.</summary>
    private static double Pattern(Direction at, double scale, int octaves, int salt)
    {
        double sum = 0, weight = .5, power = 0;
        for (int o = 0; o < octaves; o++, scale *= 2.03, weight *= .55)
        {
            sum += weight * (Lattice(at.X * scale + 31.7 * o, at.Y * scale + 11.3 * o, at.Z * scale + 5.9 * o, salt + o) - .5);
            power += weight * weight;
        }
        // One layer spreads by about .18. The curve below turns a bell into an even spread.
        return 1 / (1 + Math.Exp(-1.7 * sum / (.18 * Math.Sqrt(power))));
    }

    private static double Lattice(double x, double y, double z, int salt)
    {
        int i = (int)Math.Floor(x), j = (int)Math.Floor(y), k = (int)Math.Floor(z);
        static double Ease(double t) => t * t * (3 - 2 * t);
        double a = Ease(x - i), b = Ease(y - j), c = Ease(z - k);
        double Corner(int dx, int dy, int dz)
        {
            uint h = (uint)((i + dx) * 73856093 ^ (j + dy) * 19349663 ^ (k + dz) * 83492791 ^ salt * 1540483477);
            h = (h ^ h >> 15) * 2246822519;
            h = (h ^ h >> 13) * 3266489917;
            return (h ^ h >> 16) / 4294967296.0;
        }
        double Edge(int dy, int dz) => Corner(0, dy, dz) + a * (Corner(1, dy, dz) - Corner(0, dy, dz));
        double Face(int dz) => Edge(0, dz) + b * (Edge(1, dz) - Edge(0, dz));
        return Face(0) + c * (Face(1) - Face(0));
    }
}
