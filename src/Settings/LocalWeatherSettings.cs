using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>Player preferences, shared by every save. Nothing here rerolls the current weather.</summary>
internal sealed class LocalWeatherSettings : ModSettings
{
    // The Balanced preset from §7 of the plan. Task 08 adds the other presets and sliders.
    internal const float RainContrast = 1f;
    internal const float MinimumRainFactor = 0.25f;
    internal const float MaximumRainFactor = 1.75f;
    internal const float MaximumFogBoost = 0.25f;
    internal const float SwingIntensity = 1f;
    internal const float MinimumSwingFactor = 0.85f;
    internal const float MaximumSwingFactor = 1.15f;

    internal bool SeasonalRain = true;
    internal bool CoastalFog = true;
    internal bool DailyTemperature = true;
    internal bool ProtectLargeFires = true;
    internal bool ProtectDroughts = true;
    internal bool ShowWeatherPreview = true;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref SeasonalRain, "seasonalRain", true);
        Scribe_Values.Look(ref CoastalFog, "coastalFog", true);
        Scribe_Values.Look(ref DailyTemperature, "dailyTemperature", true);
        Scribe_Values.Look(ref ProtectLargeFires, "protectLargeFires", true);
        Scribe_Values.Look(ref ProtectDroughts, "protectDroughts", true);
        Scribe_Values.Look(ref ShowWeatherPreview, "showWeatherPreview", true);
    }

    internal void Draw(Rect area)
    {
        Listing_Standard listing = new();
        listing.Begin(area);
        listing.Label("LocalWeather_SettingsNote".Translate());
        listing.GapLine();
        Toggle("LocalWeather_SeasonalRain", ref SeasonalRain);
        Toggle("LocalWeather_CoastalFog", ref CoastalFog);
        Toggle("LocalWeather_DailyTemperature", ref DailyTemperature);
        listing.GapLine();
        Toggle("LocalWeather_ProtectLargeFires", ref ProtectLargeFires);
        Toggle("LocalWeather_ProtectDroughts", ref ProtectDroughts);
        listing.GapLine();
        Toggle("LocalWeather_ShowWeatherPreview", ref ShowWeatherPreview);
        listing.End();

        void Toggle(string key, ref bool value) =>
            listing.CheckboxLabeled(key.Translate(), ref value, (key + "Tip").Translate());
    }
}
