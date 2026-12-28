// SPDX-License-Identifier: GPL-3.0-or-later

using System.Globalization;
using System.Text;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Builds the live weather tooltip appended when hovering over the HUD weather label.
/// Player-facing lines describe only active, non-bypassed effects; reasons for neutral
/// factors and raw rates appear only in developer mode.
/// </summary>
internal static class LiveWeatherReadout
{
    internal static string? BuildTooltip(Map? map)
    {
        if (!UnityData.IsInMainThread || LocalWeatherMod.Settings is not { } settings ||
            map is not { Disposed: false, IsPocketMap: false } ||
            !TileClimateReader.TryGetRootSurface(map.Tile, out _, out _) || AtmosphereColonies.Controls(map, out _))
            return null;

        bool dev = Prefs.DevMode && settings.Diagnostics;
        if (!settings.ShowWeatherPreview && !dev)
            return null;

        // The game still owns its weather description. Only gate our appended information.
        var access = WeatherInformation.Ask(map.Tile, WeatherSection.Summary);
        if (access.Kind == WeatherAccessKind.Hidden) return null;
        if (access.Kind == WeatherAccessKind.Locked) return WeatherInformation.Reason(access);

        TileWeatherReadout.TryEvaluate(map.Tile, map.TileInfo, out TileWeatherPreview preview);
        bool hasConditions = MapConditions.TryGet(map, out MapConditions conditions);
        bool hasRainMod = WeatherOdds.TryGetModifiers(map, KnownWeather.RepresentativeRain, out WeatherModifiers rainMod);
        bool hasFogMod = WeatherOdds.TryGetModifiers(map, KnownWeather.FogDef, out WeatherModifiers fogMod);

        string? rainLine = null;
        string? fogLine = null;
        if (settings.ShowWeatherPreview)
        {
            if (hasRainMod && hasConditions)
            {
                LiveRainState liveRain = WeatherPreview.EvaluateLiveRain(
                    preview.Rain,
                    rainMod.WeatherFactor,
                    rainMod.Reason == FactorReason.Applied,
                    conditions.OutdoorCelsius);
                rainLine = liveRain switch
                {
                    LiveRainState.WetterNow => "LocalWeather_LiveRainWetter".Translate(),
                    LiveRainState.DrierNow => "LocalWeather_LiveRainDrier".Translate(),
                    LiveRainState.NearAverage => "LocalWeather_LiveRainAverage".Translate(),
                    _ => null,
                };
            }

            if (hasFogMod && fogMod.Reason == FactorReason.Applied && preview.Fog == FogPreviewKind.MoreFrequent)
                fogLine = "LocalWeather_LiveFog".Translate();
        }

        bool hasPlayerLines = rainLine != null || fogLine != null;
        if (!dev && !hasPlayerLines)
            return null;

        StringBuilder sb = new();
        sb.AppendLine("LocalWeather_HudTitle".Translate().Colorize(ColoredText.TipSectionTitleColor));
        if (rainLine != null)
            sb.AppendLine(rainLine);
        if (fogLine != null)
            sb.AppendLine(fogLine);

        if (dev)
        {
            if (hasPlayerLines)
                sb.AppendLine();

            string phaseText = WeatherOdds.TryGetSummerPhase(map.Tile, GenTicks.TicksAbs, out float phase)
                ? phase.ToString("+0.00;-0.00;0.00", CultureInfo.CurrentCulture)
                : "Unavailable";
            sb.AppendLine($"Summer phase: {phaseText}");

            if (hasRainMod)
                sb.AppendLine($"Rain odds: ×{rainMod.WeatherFactor.ToString("0.00", CultureInfo.CurrentCulture)} ({rainMod.Reason})");
            if (hasFogMod)
                sb.AppendLine($"Fog odds: ×{fogMod.WeatherFactor.ToString("0.00", CultureInfo.CurrentCulture)} ({fogMod.Reason})");
            if (TemperatureSwing.TryGetModifier(map, out SwingModifier swing))
                sb.AppendLine($"Day–night swing: ×{swing.Factor.ToString("0.00", CultureInfo.CurrentCulture)} ({swing.Reason})");
            if (hasConditions)
            {
                sb.AppendLine($"Rain rate {conditions.RainRate.ToString("0.00", CultureInfo.CurrentCulture)}, " +
                              $"snow rate {conditions.SnowRate.ToString("0.00", CultureInfo.CurrentCulture)}");
            }
        }

        return sb.ToString().TrimEnd();
    }
}
