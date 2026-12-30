// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>5D-4: the cloud on the world map and the sky over a colony are one sky.</summary>
internal static class PlanetCloudChecks
{
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    // Two continents from north to south with a sea on either side, warm at the equator, one tile for each degree.
    internal static AtmosphereTiles Tiles()
    {
        const int across = 360, up = 180, count = across * up;
        var tiles = new AtmosphereTiles(new double[count], new double[count], new bool[count], new bool[count], new double[count],
            new double[count], new double[count], new double[360], new double[360]);
        Array.Fill(tiles.TrackNorth, 45);
        Array.Fill(tiles.TrackSouth, -45);
        for (int i = 0; i < count; i++)
        {
            double lon = -179.5 + i % across, lat = -89.5 + i / across, warm = 28 - .009 * lat * lat;
            bool land = Math.Abs(lat) > 75 || Math.Abs(lon + 60) < 20 || Math.Abs(lon - 100) < 25;
            double swing = (land ? 14 : 4) * Math.Min(1, Math.Abs(lat) / 40);
            (tiles.LongitudeDeg[i], tiles.LatitudeDeg[i], tiles.IsLand[i], tiles.IsOcean[i], tiles.ElevationM[i]) = (lon, lat, land, !land, land ? 200 : -2000);
            (tiles.WinterC[i], tiles.SummerC[i]) = (warm - swing, warm + swing);
        }
        return tiles;
    }

    internal static void Check()
    {
        AtmosphereTiles tiles = Tiles();
        var world = new AtmosphereWorld(tiles, 77);
        var cells = new PlanetCells();
        for (int i = 0; i < tiles.IsLand.Length; i++)
            cells.Add(tiles.LongitudeDeg[i], tiles.LatitudeDeg[i], Math.Max(0, tiles.ElevationM[i]), tiles.WinterC[i], tiles.SummerC[i], tiles.IsLand[i] ? .8 : 1.2, 0, 0);
        cells.Finish();

        // A wide sheet over a colony is on the map, and a colony under open sky has none.
        AtmospherePlace[] homes = [new(-60, 50, 200, -8, 18, 900, .8, 0, 0), new(-60, 38, 200, 0, 28, 900, .8, 0, 0), new(100, -35, 200, 6, 28, 900, .8, 0, 0),
            new(78, 52, 200, -2, 14, 1400, 1.2, 0, 0), new(-78, -50, 200, 0, 15, 1400, 1.2, 0, 0)];
        var years = Array.ConvertAll(homes, h => world.Year(h, world.Expected(h), 0));
        int sheets = 0, own = 0, ship = 0, open = 0, clear = 0;
        for (long hour = 5; hour < AtmosphereSystems.YearHours; hour += 5)
        {
            PlanetClouds clouds = world.Clouds(hour);
            WideCloud[]? field = hour % 35 == 0 ? clouds.Field(cells) : null;
            for (int h = 0; h < homes.Length; h++)
            {
                WeatherMoment m = years[h][hour];
                WideCloud over = clouds.At(homes[h]);
                if (!m.InTyphoon && (m.Low >= .5f && m.Heaped < .5f || m.Mid >= .5f))
                {
                    sheets++;
                    own += over.Low >= .35f || over.Middle >= .35f ? 1 : 0;
                    if (field != null && cells.Read(field, homes[h].LongitudeDeg, homes[h].LatitudeDeg) is var seen && seen.Low < .25f && seen.Middle < .25f)
                        ship++;
                }
                else if (!m.InTyphoon && m.Low < .2f && m.Mid < .2f && m.Sun > .02f)
                {
                    open++;
                    clear += over.Low < .5f && over.Middle < .5f ? 1 : 0;
                }
            }
        }
        Require(sheets > 20 && open > 20, $"Too little to compare: {sheets} sheets, {open} open");
        Require(own >= .98 * sheets && ship <= .05 * sheets && clear >= .98 * open, $"Two skies: {own} of {sheets} sheets, {ship} missing from the ship, {clear} of {open} open");

        // A typhoon: thick with a clear eye, high cloud outside it, and curling the other way in the south.
        var systems = new AtmosphereSystems(new AtmosphereWinds(AtmosphereGrid.Build(tiles)), 77);
        PlanetClouds Storm(double lat)
        {
            var storm = new AtmosphereStorm { Id = 3, Name = "5D cloud", Path = new StormFix[8] };
            for (int i = 0; i < storm.Path.Length; i++)
                storm.Path[i] = new(i * (long)AtmosphereStorm.Step, 179.9, lat, 0, 0, 50, 5, 0, 0, .9);
            storm.MarkHours();
            return new(systems, new List<MovingSystem>(), [storm], 6);
        }
        AtmospherePlace At(double lon, double lat) => new(lon, lat, 0, 27, 27, 0, 0, 0, 0);
        PlanetClouds north = Storm(20), south = Storm(-20);
        Require(north.At(At(179.9, 20)) is { Low: < .05f, High: < .05f }, "No eye");
        Require(north.At(At(179.9, 21)).Low > .9f && north.At(At(-179.1, 20)).Low > .9f, "Thin rain cloud, or a break at the date line");
        Require(north.At(At(179.9, 60)).High < .05f, "Cirrus without a storm");
        double turned = 0;
        for (int a = 0; a < 360; a += 15)
        {
            double x = 7 * Math.Cos(a * Math.PI / 180), y = 7 * Math.Sin(a * Math.PI / 180);
            float n = north.At(At(179.9 + x, 20 + y)).High, s = south.At(At(179.9 + x, -20 - y)).High;
            turned = Math.Max(turned, Math.Abs(n - s));
        }
        Require(turned < .02, "The south is not a mirror of the north");

        // The colony's circle is soft at its edge, solid only where there is cloud, and the same every time.
        var picture = north.Around(At(179.9, 21.5), 2.07, 64);
        Require(picture.Rgba[4 * (32 * 64 + 32) + 3] > 150 && picture.Rgba[3] == 0 && picture.Rgba[4 * (32 * 64) + 3] < 40, "Wrong edge");
        Require(picture.Rgba.AsSpan().SequenceEqual(Storm(20).Around(At(179.9, 21.5), 2.07, 64).Rgba), "Not repeatable");
        Console.WriteLine($"Planet cloud checks passed: {own} of {sheets} sheets and {clear} of {open} open skies agree.");
    }
}
