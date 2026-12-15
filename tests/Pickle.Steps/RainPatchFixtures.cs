using System.Collections.Generic;
using RimWorld;
using Verse;

// Match the metadata read by the optional integrations without referencing
// their assemblies. Only register the fixtures in the isolated odds check.
namespace VEE
{
    internal static class VEE_WeatherDecider_CurrentWeatherCommonality_Patch
    {
        public static void Postfix(ref float __result, WeatherDef weather, Map ___map) { }
    }
}

namespace ReGrowthCore
{
    internal sealed class WeatherStates
    {
        public Dictionary<string, bool>? weatherDefStates = new();
    }

    internal static class WeatherDecider_CurrentWeatherCommonality_Patch
    {
        public static WeatherStates Handle { get; } = new();

        public static void Postfix(ref float __result, WeatherDef weather)
        {
            if (Handle.weatherDefStates?.TryGetValue(weather.defName, out bool enabled) == true && !enabled)
                __result = 0;
        }
    }
}
