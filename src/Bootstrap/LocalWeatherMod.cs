using Verse;

namespace PlanetsmithLocalWeather;

internal sealed class LocalWeatherMod : Mod
{
    public LocalWeatherMod(ModContentPack content) : base(content)
    {
        Log.Message("[Planetsmith Local Weather] Initialized.");
    }
}
