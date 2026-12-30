// SPDX-License-Identifier: GPL-3.0-or-later

using System;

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

        // Coastal monsoon vs dry warm desert vs cold wet winter vs sheltered mountain
        OrbitalTraits monsoon = filter.Evaluate(120, 18, 22, 30, 2200, 1.8, 0.05, 0.85, 1, true, true, true);
        Require((monsoon & (OrbitalTraits.SeaWind | OrbitalTraits.Monsoon | OrbitalTraits.WetSummer | OrbitalTraits.DryWinter)) ==
            (OrbitalTraits.SeaWind | OrbitalTraits.Monsoon | OrbitalTraits.WetSummer | OrbitalTraits.DryWinter), $"Monsoon flags: {monsoon}");
        Require((monsoon & OrbitalTraits.Snow) == 0, $"Warm monsoon had snow: {monsoon}");

        OrbitalTraits noStorms = filter.Evaluate(120, 18, 22, 30, 2200, 1.8, 0.05, 0.85, 1, true, true, false);
        Require((noStorms & (OrbitalTraits.Monsoon | OrbitalTraits.Snow | OrbitalTraits.HeavySnow | OrbitalTraits.Blizzard | OrbitalTraits.Dust | OrbitalTraits.Typhoons | OrbitalTraits.RareTyphoons)) == 0,
            $"stormsEnabled=false leaked storm flags: {noStorms}");

        OrbitalTraits noTyphoons = filter.Evaluate(120, 18, 22, 30, 2200, 1.8, 0.05, 0.85, 1, true, false, true);
        Require((noTyphoons & (OrbitalTraits.Typhoons | OrbitalTraits.RareTyphoons)) == 0, $"typhoonsEnabled=false leaked typhoon flags: {noTyphoons}");

        OrbitalTraits snow = filter.Evaluate(40, 55, -18, 12, 1100, 1.4, 0.5, 0.0, 1, true, true, true);
        Require((snow & (OrbitalTraits.Snow | OrbitalTraits.HeavySnow)) == (OrbitalTraits.Snow | OrbitalTraits.HeavySnow), $"Snow flags: {snow}");

        OrbitalTraits dustOff = filter.Evaluate(15, 25, 15, 38, 120, 0.15, 0.9, 0.0, 1, false, true, true);
        Require((dustOff & OrbitalTraits.Dust) == 0, $"sandAllowed=false leaked Dust: {dustOff}");

        OrbitalTraits mtn = filter.Evaluate(40, 55, -18, 12, 1100, 1.4, 0.5, 0.0, 4, true, true, true);
        Require((mtn & OrbitalTraits.Windy) == 0, $"Mountain tile should not be Windy: {mtn}");

        // NaN inputs return None safely
        Require(filter.Evaluate(double.NaN, 0, 0, 0, 0, 0, 0, 0, 1, true, true, true) == OrbitalTraits.None, "NaN should return None");

        Console.WriteLine("Orbital filter checks passed.");
    }
}
