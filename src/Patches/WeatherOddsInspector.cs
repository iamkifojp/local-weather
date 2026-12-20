// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>Developer readout of the weights used when the game draws a map's weather.</summary>
internal static class WeatherOddsInspector
{
    internal readonly record struct Row(WeatherDef Weather, float Odds, WeatherModifiers Modifiers);

    private static readonly Func<WeatherDecider, WeatherDef, float>? readOdds = CreateReader();

    /// <summary>One row per candidate weather, with its final weight and Local Weather's intended factor.</summary>
    internal static List<Row> Read(Map map)
    {
        List<Row> rows = [];
        if (readOdds == null)
            return rows;

        foreach (WeatherDef weather in DefDatabase<WeatherDef>.AllDefsListForReading)
        {
            if (WeatherOdds.TryGetModifiers(map, weather, out WeatherModifiers modifiers))
                rows.Add(new Row(weather, readOdds(map.weatherDecider, weather), modifiers));
        }

        return rows;
    }

    [DebugAction("Local Weather", "Log weather odds", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static DebugActionNode WeatherOddsAction() => new("Log weather odds", action: LogOdds)
    {
        visibilityGetter = () => LocalWeatherMod.Settings.Diagnostics,
    };

    private static void LogOdds()
    {
        if (!LocalWeatherMod.Settings.Diagnostics)
            return;

        Map map = Find.CurrentMap;
        StringBuilder text = new("[Local Weather] ");
        text.Append("Candidate weather weights on tile ").Append(map.Tile);
        if (MapConditions.TryGet(map, out MapConditions now))
        {
            text.Append($". Now {now.Weather.defName}, {now.OutdoorCelsius:0.0} °C, rain rate {now.RainRate:0.00}, ")
                .Append($"snow rate {now.SnowRate:0.00}, wind speed {now.WindSpeed:0.00}");
        }

        text.AppendLine();
        if (WeatherOdds.TryGetSummerPhase(map.Tile, GenTicks.TicksAbs, out float phase))
            text.AppendLine($"Summer phase {phase:+0.00;-0.00;0.00} (+1 midsummer, -1 midwinter)");
        text.Append($"Storms {(ScheduledWeather.IsActive ? "on" : "off")}, typhoons {(ScheduledWeather.TyphoonTrial ? "on" : "off")}, ")
            .AppendLine($"tornadoes {(TyphoonTornado.TrialEnabled ? "on" : "off")}, temperature variation {TemperatureExtremes.VariationFor(map.Tile):0.00}");
        if (ScheduledWeather.Current(map) is { } storm)
            text.AppendLine($"Scheduled {storm.Type}, stage {storm.Stage + 1} of {storm.StageCount} ({storm.Weather}), strength {storm.Strength:0.00}, " +
                $"ends in {(storm.EpisodeEnd - GenTicks.TicksAbs) / (float)GenDate.TicksPerHour:0.0} h, {(ScheduledWeather.TryGetActiveEffect(map, out _) ? "running" : "not running")}");
        foreach (Row row in Read(map).Where(row => row.Odds > 0f).OrderByDescending(row => row.Odds))
            text.AppendLine($"{row.Weather.defName}: {row.Odds:0.000} (factor {row.Modifiers.WeatherFactor:0.000}, {row.Modifiers.Reason})");
        Log.Message(text.ToString().TrimEnd());
    }

    private static Func<WeatherDecider, WeatherDef, float>? CreateReader()
    {
        var method = AccessTools.DeclaredMethod(typeof(WeatherDecider), "CurrentWeatherCommonality", [typeof(WeatherDef)]);
        return method is { IsStatic: false } && method.ReturnType == typeof(float)
            ? AccessTools.MethodDelegate<Func<WeatherDecider, WeatherDef, float>>(method)
            : null;
    }
}
