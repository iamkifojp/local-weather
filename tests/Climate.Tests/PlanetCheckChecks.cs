// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Linq;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>The planet check on made-up planets. Saved worlds are covered by tools/atmosphere/check_6c5.</summary>
internal static class PlanetCheckChecks
{
    private static void Require(bool ok, string what)
    {
        if (!ok)
            throw new Exception(what);
    }

    internal static void Check()
    {
        AtmosphereTiles own = PlanetCloudChecks.Tiles();
        PlanetCheck plain = PlanetCheck.Run(own, 77);
        Require(ReferenceEquals(plain.StormTiles, own) && !plain.Report.SeaChanged && plain.Report.MilderC == 0, "An ordinary planet was changed");

        AtmosphereWorld hot = AtmosphereWorld.Checked(PlanetCheck.Warmer(own, 12), 77);
        Require(hot.Report is { SeaChanged: true, Used: { MeanC: > 30 and < 32 }, StormsUsed: <= 110 }, $"Hot: {hot.Report}");
        Require(hot.Report!.Used!.Value.RangeC == hot.Report.Own!.Value.RangeC, "Seasons reported as changed");
        Require(ReferenceEquals(hot.Preview().Report, hot.Report), "A preview lost its report");

        // Deserts to the tropics, a planet of land, and tropics that were never generated.
        foreach (AtmosphereTiles dry in new[] {
            own with { IsOcean = [.. own.IsOcean.Select((v, i) => v && Math.Abs(own.LatitudeDeg[i]) > 30)], IsLand = [.. own.IsLand.Select((v, i) => v || Math.Abs(own.LatitudeDeg[i]) <= 30)] },
            own with { IsOcean = new bool[own.IsOcean.Length], IsLand = [.. own.IsLand.Select(_ => true)] },
            Only(own, i => own.LatitudeDeg[i] > 40) })
        {
            AtmosphereWorld world = AtmosphereWorld.Checked(dry, 77);
            Require(world.Report is { Own: null, Used: null, SeaChanged: false, MilderC: 0 }, $"Dry: {world.Report}");
            var home = new AtmospherePlace(-60, 50, 200, -8, 18, 900, .8, 0, 0);
            Require(world.Year(home, world.Expected(home), 0).All(m => float.IsFinite(m.Mm + m.WindMs + m.AnomalyC)), "Dry planet has a missing hour");
        }

        // Half a planet is described by its own land alone.
        PlanetWinds whole = plain.Report.Winds!.Value, half = PlanetCheck.Run(Only(own, i => own.LatitudeDeg[i] < 0), 77).Report.Winds!.Value;
        Require(whole.CalmMs <= whole.MeanMs && whole.MeanMs <= whole.WindyMs && whole.Lows > 0 && half.Places < .7 * whole.Places, $"Winds: {whole}, {half}");

        // A frozen planet: the cold and the snow are its own, and the colony, a preview and the clouds share one timing.
        AtmosphereTiles frozen = PlanetCheck.Warmer(own, -30);
        AtmosphereWorld cold = AtmosphereWorld.Checked(frozen, 77), bare = new(frozen, 77);
        Require(cold.Report is { MilderC: > 10 }, $"Cold: {cold.Report}");
        var place = new AtmospherePlace(-60, 35, 200, -25, -2, 900, .8, .3, 0);
        double usual = cold.Expected(place);
        WeatherMoment[] a = cold.Year(place, usual, 0), b = cold.Preview().Year(place, usual, 0), without = bare.Year(place, usual, 0);
        Require(a.SequenceEqual(b) && cold.PreviewSystems().MilderC == cold.Report!.MilderC, "A preview has other weather");
        int wet = a.Count(m => m.Mm > 0), before = without.Count(m => m.Mm > 0);
        Require(wet > before && a.Max(m => m.Mm) < without.Max(m => m.Mm), $"{before} to {wet} wet hours");
        Require(a.Zip(without).All(p => p.First.WindMs == p.Second.WindMs), "The wind changed");
        Require(!a.Any(m => m.Falling == FallingKind.Rain && m.AnomalyC < 1), "Rain in deep frost");
        Console.WriteLine($"Planet check passed. Hot {hot.Report!.StormsFound} to {hot.Report.StormsUsed} storms, cold {before} to {wet} wet hours.");
    }

    private static AtmosphereTiles Only(AtmosphereTiles t, Func<int, bool> keep)
    {
        int[] k = [.. Enumerable.Range(0, t.LatitudeDeg.Length).Where(keep)];
        T[] Pick<T>(T[] all) => [.. k.Select(i => all[i])];
        return new(Pick(t.LongitudeDeg), Pick(t.LatitudeDeg), Pick(t.IsLand), Pick(t.IsOcean), Pick(t.ElevationM), Pick(t.WinterC), Pick(t.SummerC), t.TrackNorth, t.TrackSouth);
    }
}
