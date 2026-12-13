using HarmonyLib;
using Verse;

namespace PlanetsmithLocalWeather;

internal sealed class LocalWeatherMod : Mod
{
    public LocalWeatherMod(ModContentPack content) : base(content)
    {
        TileClimateInspector.Install(new Harmony("iamkifojp.planetsmithlocalweather"));
        Log.Message("[Planetsmith Local Weather] Initialized.");
    }
}
