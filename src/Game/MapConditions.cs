using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// What a map's weather is doing now, in the game's own units. Rain and snow rates are separate because both
/// can be positive. They have no conversion to millimetres per hour.
/// </summary>
internal readonly record struct MapConditions(
    float OutdoorCelsius,
    WeatherDef Weather,
    float RainRate,
    float SnowRate,
    float WindSpeed,
    int SampleAbsTick)
{
    /// <summary>Returns false off the main thread, without a live map, or before its first weather is chosen.</summary>
    internal static bool TryGet(Map? map, out MapConditions conditions)
    {
        conditions = default;
        if (!UnityData.IsInMainThread || map is not { Disposed: false } ||
            map.weatherManager is not { curWeather: not null, lastWeather: not null } weather)
            return false;

        conditions = new MapConditions(map.mapTemperature.OutdoorTemp, weather.curWeather, weather.RainRate,
            weather.SnowRate, map.windManager.WindSpeed, GenTicks.TicksAbs);
        return true;
    }
}
