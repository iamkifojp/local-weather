// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Linq;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Focused unit checks for the fast 1.2 orbital site-filter lookup.</summary>
internal static class OrbitalFilterChecks
{
    private static void Require(bool ok, string message)
    {
        if (!ok)
            throw new Exception("OrbitalFilter check failed: " + message);
    }

    internal static void Check()
    {
        AtmosphereTiles tiles = PlanetCloudChecks.Tiles();
        AtmosphereWorld world = AtmosphereWorld.Checked(tiles, 77);
        OrbitalFilter filter = world.Orbital();
        Require(ReferenceEquals(filter, world.Orbital()), "Orbital() should be cached per AtmosphereWorld");

        OrbitalTraits At(double lon, double lat, double winter, double summer, double mm, double damp, double inland, double monsoon,
            double kept = 1, bool sea = false, bool sand = true, bool typhoons = true, bool storms = true) =>
            filter.Evaluate(new AtmospherePlace(lon, lat, 100, winter, summer, mm, damp, inland, monsoon), kept, sea, sand, typhoons, storms);

        const OrbitalTraits wet = OrbitalTraits.Monsoon | OrbitalTraits.WetSummer | OrbitalTraits.DryWinter;
        OrbitalTraits monsoon = At(120, 18, 22, 30, 2200, 1.8, .05, .85);
        Require((monsoon & wet) == wet && (monsoon & OrbitalTraits.Snow) == 0, $"Monsoon coast: {monsoon}");
        Require((At(120, 18, 22, 30, 2200, 1.8, .05, .85, storms: false) & (OrbitalTraits.Monsoon | OrbitalTraits.Snow | OrbitalTraits.Dust |
            OrbitalTraits.Typhoons | OrbitalTraits.RareTyphoons)) == 0, "Storms switched off still showed");
        Require((At(120, 18, 22, 30, 2200, 1.8, .05, .85, typhoons: false) & (OrbitalTraits.Typhoons | OrbitalTraits.RareTyphoons)) == 0, "Typhoons switched off still showed");
        Require((At(40, 55, -18, 12, 1100, 1.4, .5, 0) & OrbitalTraits.Snow) != 0, "A cold wet winter should have snow");
        Require((At(15, 25, 15, 38, 120, .15, .9, 0, sand: false) & OrbitalTraits.Dust) == 0, "Dust without sandstorms");
        Require(At(double.NaN, 0, 0, 0, 0, 0, 0, 0) == OrbitalTraits.None, "A missing value should give nothing");

        // Flat ground shut in by mountains is calm, and the sea counts only when the wind comes from it.
        var here = new AtmospherePlace(40, 55, 100, -18, 12, 1100, 1.4, .1, 0);
        NearbyTile[] Ring(int hills, Func<int, bool> water) => [.. Enumerable.Range(0, 6).Select(i => new NearbyTile(
            40 + Math.Sin(i * Math.PI / 3), 55 + .57 * Math.Cos(i * Math.PI / 3), 100, hills, water(i), -18, 12, 1))];
        double open = new AtmosphereLocalWind(here, 1, Ring(1, _ => false)).Kept, shut = new AtmosphereLocalWind(here, 1, Ring(4, _ => false)).Kept;
        Require(open > .95 && shut < .6, $"Kept wind: open {open:F2}, among mountains {shut:F2}");
        Require((At(40, 55, -18, 12, 1100, 1.4, .5, 0, kept: .2) & (OrbitalTraits.Windy | OrbitalTraits.Calm)) == OrbitalTraits.Calm, "A sheltered place should be calm");
        int from = Enumerable.Range(0, 6).Count(i => filter.OffSea(40, 55, Ring(1, k => k == i)));
        Require(from == 1, $"The usual wind should come over one neighbour, not {from}");
        Require(!filter.OffSea(40, 55, Ring(1, _ => false)) && filter.OffSea(40, 55, Ring(1, _ => true)), "Sea all around or nowhere");

        Console.WriteLine("Orbital filter checks passed.");
    }
}
