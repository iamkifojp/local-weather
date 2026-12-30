// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The everyday weather of a planet in a few numbers: four years at 100 to 200 places spread evenly over its land, without
/// typhoons or the shelter of hills. Only described, never adjusted. Uses no game objects. Safe on any thread.
/// </summary>
/// <param name="MeanMs">Average wind over land.</param>
/// <param name="CalmMs">Average wind at a calm place, calmer than nine in ten.</param>
/// <param name="WindyMs">Average wind at a windy place, windier than nine in ten.</param>
/// <param name="Lows">Lows that pass a place in a year, on average.</param>
internal readonly record struct PlanetWinds(double MeanMs, double CalmMs, double WindyMs, double Lows, int Places)
{
    private const int Points = 300, Years = 4;

    /// <summary>Null when the planet has next to no land.</summary>
    internal static PlanetWinds? Of(AtmosphereSystems world, AtmosphereTiles tiles)
    {
        // The grid fills parts that were never generated with their nearest neighbor. Those are not the player's land.
        var made = new bool[AtmosphereGrid.Cells];
        for (int i = 0; i < tiles.LatitudeDeg.Length; i++)
            made[AtmosphereStormSea.CellAt(tiles.LongitudeDeg[i], tiles.LatitudeDeg[i])] = true;
        const int hours = Years * AtmosphereSystems.YearHours;
        var places = new List<AtmospherePlace>();
        for (int n = 0; n < Points; n++)
        {
            // A spiral from pole to pole with equal room around every point.
            double lat = Math.Asin(2 * (n + .5) / Points - 1) * 180 / Math.PI, lon = n * 137.50776405 % 360 - 180;
            int cell = AtmosphereStormSea.CellAt(lon, lat);
            if (made[cell] && world.Winds.Grid.Land[cell] >= .5)
                places.Add(new(lon, lat, 0, 0, 0, 0, 0, 0, 0));
        }
        if (places.Count < 10)
            return null;
        List<MovingSystem> systems = world.Between(0, hours);
        double[] wind = new double[places.Count], lows = new double[places.Count];
        Parallel.For(0, places.Count, i =>
        {
            wind[i] = SiteAir.Read(world, systems, places[i], 0, hours).WindMs.Average();
            lows[i] = AtmosphereWeather.Passings(systems, places[i], 0, hours).Count(p => p.System.IsLow) / (double)Years;
        });
        double[] sorted = [.. wind.Order()];
        return new(wind.Average(), sorted[sorted.Length / 10], sorted[^(sorted.Length / 10 + 1)], lows.Average(), places.Count);
    }
}
