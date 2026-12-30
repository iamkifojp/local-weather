// SPDX-License-Identifier: GPL-3.0-or-later

namespace PlanetsmithLocalWeather;

/// <summary>
/// The one place that turns the player's storm and temperature settings into on or off. API only turns everything
/// off. Both weather models use the same storm colours, dimming and heavy rain options. Nothing here is saved.
/// </summary>
internal static class StormSwitches
{
    /// <summary>
    /// While true, each feature's own trial switch decides instead of the settings, as it did before Task 11i-1.
    /// Only tests set it, so a scenario that measures one feature never picks up the others.
    /// </summary>
    internal static bool TestsDecide;

    private static LocalWeatherSettings? Player =>
        LocalWeatherMod.Settings is { IsApiOnly: false } settings ? settings : null;

    // The new weather brings its own typhoons, rain and wind, so 1.1 storms wait while it runs.
    private static LocalWeatherSettings? Stormy =>
        Player is { RegionalStorms: true } settings && !AtmosphereColonies.Active ? settings : null;

    // Storm looks also dress the new weather, which brings its own storms.
    private static LocalWeatherSettings? Looks => AtmosphereColonies.Active ? Player : Stormy;

    internal static bool Storms(bool trial) => TestsDecide ? trial : Stormy != null;
    internal static bool Typhoons(bool trial) => TestsDecide ? trial : Stormy is { Typhoons: true };
    internal static bool Tornadoes(bool trial) => TestsDecide ? trial : Stormy is { Tornadoes: true };
    internal static bool Wind(bool trial) => TestsDecide ? trial : Stormy is { StormWind: true };
    internal static bool Colours(bool trial) => TestsDecide ? trial : Looks is { StormColours: true };
    internal static bool Dimming(bool trial) => TestsDecide ? trial : Looks is { StormDimming: true };
    internal static bool HeavyRain(bool trial) => TestsDecide ? trial : Looks is { HeavyThunderRain: true };
    internal static bool StormFloods(bool trial) => TestsDecide ? trial : Stormy is { StormFloods: true };

    internal static bool LiveStorms(bool trial) => TestsDecide ? trial :
        ColonyWeather.Chosen && Player is { RegionalStorms: true };

    internal static bool LiveTornadoes(bool trial) => TestsDecide ? trial :
        ColonyWeather.Chosen && Player is { RegionalStorms: true, Tornadoes: true };

    internal static bool LiveTyphoons(bool trial) => TestsDecide ? trial :
        ColonyWeather.Chosen && Player is { RegionalStorms: true, Typhoons: true };

    internal static bool LiveTyphoonFloods(bool trial) => TestsDecide ? trial :
        ColonyWeather.Chosen && Player is { RegionalStorms: true, Typhoons: true, StormFloods: true };

    // These three work without storms.
    internal static bool FloodSeasons(bool trial) => TestsDecide ? trial : Player is { FloodSeasons: true };
    internal static bool Variation(bool trial) => TestsDecide ? trial : Player is { TemperatureVariation: true };
    internal static bool Incidents(bool trial) => TestsDecide ? trial : Player is { IncidentStrength: true };
}
