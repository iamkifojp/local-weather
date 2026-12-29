// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

internal static class SeasonNotice
{
    private static bool disabled;

    internal static void Install(Harmony harmony)
    {
        try
        {
            var tick = AccessTools.DeclaredMethod(typeof(TickManager), nameof(TickManager.DoSingleTick), Type.EmptyTypes);
            if (tick is not { IsStatic: false } || tick.ReturnType != typeof(void))
                throw new MissingMethodException(nameof(TickManager.DoSingleTick));
            harmony.Patch(tick, postfix: new HarmonyMethod(typeof(SeasonNotice), nameof(AfterTick)));
        }
        catch (Exception error) { Disable(error); }
    }

    // Compare adjacent ticks of the same clock as the HUD. A reload has no
    // previous session state to restore and cannot replay an earlier crossing.
    internal static void AfterTick()
    {
        if (disabled || LocalWeatherMod.Settings is not { SeasonNotices: true } settings)
            return;
        try
        {
            int tick = GenTicks.TicksAbs;
            if (tick <= 0) return;
            if (LiveAtmosphere.Active)
            {
                if (tick % GenDate.TicksPerHour == 0) AfterLiveHour(tick);
                return;
            }
            if (!settings.RainActive) return;
            var maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                var map = maps[i];
                if (!map.IsPlayerHome ||
                    !WeatherOdds.TryGetSummerPhase(map.Tile, tick - 1, out float before) ||
                    !WeatherOdds.TryGetSummerPhase(map.Tile, tick, out float now) ||
                    (before >= 0) == (now >= 0))
                    continue;

                // The game's float cosine can cross a few ticks either side of the boundary.
                const int twelfth = GenDate.TicksPerYear / 12;
                int start = (tick % GenDate.TicksPerYear + twelfth / 2) / twelfth % 12;
                if (ForMap(map, start, now >= 0) is string text)
                    Send(map, text, now >= 0);
            }
        }
        catch (Exception error) { Disable(error); }
    }

    private static readonly System.Collections.Generic.Dictionary<int, long> waiting = [];

    // The new weather's wet half can start in any twelfth. The site may still be being worked out when one begins, so ask
    // again each hour for a day. Only a start seen in this session counts, so a reload never repeats a letter.
    private static void AfterLiveHour(int tick)
    {
        const int twelfth = GenDate.TicksPerYear / 12;
        var maps = Find.Maps;
        for (int i = 0; i < maps.Count; i++)
        {
            var map = maps[i];
            if (tick % twelfth == 0) waiting[map.uniqueID] = tick;
            if (!waiting.TryGetValue(map.uniqueID, out long began)) continue;
            if (!map.IsPlayerHome || tick < began || tick - began > GenDate.TicksPerDay)
            {
                waiting.Remove(map.uniqueID);
                continue;
            }
            var year = TileRain.ForTile(map.Tile, out _, out string? reason);
            if (year == null && reason == SiteForecast.Waiting) continue;
            waiting.Remove(map.uniqueID);
            if (year?.Live?.WetStart is not { } wet) continue;
            int now = (int)(began / twelfth % 12);
            if ((now == wet || now == (wet + 6) % 12) && RainText.Notice(year, now, now == wet, map.Parent.LabelCap) is { } text)
                Send(map, text, now == wet);
        }
    }

    internal static string? ForMap(Map map, int start, bool wet)
    {
        var tile = map.Tile;
        if (!TileWeatherReadout.TryEvaluate(tile, tile.Tile, out var preview) ||
            preview.Rain == RainPreviewKind.None || TileRain.ForTile(tile) is not { } year)
            return null;
        return RainText.Notice(year, start, wet, map.Parent.LabelCap);
    }

    // A letter stays in the stack until the player dismisses it. It uses only the
    // game's own letter type, so a save that holds one loads without this mod.
    private static void Send(Map map, string text, bool wet)
    {
        string label = (wet ? "LocalWeather_WetLetter" : "LocalWeather_DryLetter").Translate();
        string more = (wet ? "LocalWeather_WetLetterMore" : "LocalWeather_DryLetterMore").Translate();
        Find.LetterStack.ReceiveLetter(label, text + "\n\n" + more, LetterDefOf.NeutralEvent,
            new LookTargets(map.Parent));
    }

    private static void Disable(Exception error)
    {
        disabled = true;
        Log.Warning($"[Local Weather] Season notices disabled for this session. {error}");
    }
}
