// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Diagnostics.CodeAnalysis;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>Which places have the new weather, whether live or from the developer trial. The two never run together.</summary>
internal static class AtmosphereColonies
{
    internal static bool Active => LiveAtmosphere.Active || AtmosphereTrial.IsEnabled;

    internal static bool Controls(PlanetTile tile, long tick, [NotNullWhen(true)] out WeatherSource? source)
    {
        if (LiveAtmosphere.Controls(tile, tick, out source))
            return true;
        source = AtmosphereTrial.Controls(tile, out var replay) ? replay : null;
        return source != null;
    }

    internal static bool Controls(Map? map, [NotNullWhen(true)] out WeatherSource? source)
    {
        source = null;
        return map is { Disposed: false, IsPocketMap: false } && Controls(map.Tile, GenTicks.TicksAbs, out source);
    }

    internal static void Fail(Exception exception)
    {
        if (LiveAtmosphere.Active)
            LiveAtmosphere.Fail(exception);
        else
            AtmosphereTrial.Fail(exception);
    }
}
