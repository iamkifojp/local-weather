using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>The longitude shortcut the site filters use may keep a storm that misses a place, but never drop one that hits it.</summary>
internal static class TyphoonReachChecks
{
    internal static void Check()
    {
        // All warm sea, so storms live long and reach as far as they can.
        var sea = new TyphoonSurface(1);
        for (int lon = -180; lon < 180; lon++)
            for (int lat = -45; lat <= 45; lat++) sea.AddOcean(lon + .5, lat + .5, 30, 30);
        List<TyphoonTrack> storms = [];
        for (int region = 0; region < 72; region++)
            for (int day = 0; day < 60; day++)
                if (TyphoonSchedule.Roll(7, region, region, region % 36 * 10 - 175, region < 36 ? 12 : -15, day, 0, 30, sea) is { } storm)
                    storms.Add(storm);
        int hits = 0, kept = 0, pairs = 0;
        long began = Stopwatch.GetTimestamp();
        foreach (var storm in storms)
            for (double lon = -180; lon < 180; lon += .5)
            {
                // The middle of the 5° strip holding this longitude, as TileTyphoons sorts them.
                double middle = Math.Floor((lon + 180) / 5) * 5 - 177.5;
                bool may = storm.MayReach(middle, 2.51);
                for (double lat = 1; lat < 60; lat += 2)
                {
                    pairs++;
                    if (may) kept++;
                    if (storm.Project(lon, storm.Belt < 0 ? -lat : lat, 0) == null) continue;
                    hits++;
                    if (!may) throw new InvalidDataException($"Typhoon reach: dropped a storm at {lon}, {lat}");
                }
            }
        double cost = Stopwatch.GetElapsedTime(began).TotalNanoseconds / pairs;
        if (storms.Count < 50 || hits == 0) throw new InvalidDataException("Typhoon reach: too few storms to check");
        Console.WriteLine($"typhoon reach: {storms.Count} storms, {hits} hits, none dropped, {kept / (double)pairs:P0} kept, {cost:F0} ns per projection");
    }
}
