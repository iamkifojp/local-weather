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

    // The game advances the clock before this callback. Longitude offsets are whole
    // hours, so only an hour boundary can be midnight. Loading never invokes a tick.
    internal static void AfterTick()
    {
        if (disabled || LocalWeatherMod.Settings is not { SeasonNotices: true, RainActive: true })
            return;
        try
        {
            int tick = GenTicks.TicksAbs;
            if (tick % GenDate.TicksPerHour != 0) return;
            var maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                var map = maps[i];
                if (!map.IsPlayerHome || !TileClimateReader.TryGetRootSurface(map.Tile, out _, out _))
                    continue;
                long local = tick + GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(map.Tile).x);
                if (local % (GenDate.TicksPerYear / 2) != 0) continue;
                if (ForMap(map, local % GenDate.TicksPerYear == 0) is string text)
                    Messages.Message(text, MessageTypeDefOf.NeutralEvent, historical: false);
            }
        }
        catch (Exception error) { Disable(error); }
    }

    internal static string? ForMap(Map map, bool firstHalf)
    {
        var tile = map.Tile;
        if (!TileWeatherReadout.TryEvaluate(tile, tile.Tile, out var preview) ||
            preview.Rain == RainPreviewKind.None || TileRain.ForTile(tile) is not { } year)
            return null;
        return RainText.Notice(year, firstHalf, GenTemperature.SeasonalShiftAmplitudeAt(tile) > 0,
            map.Parent.LabelCap);
    }

    private static void Disable(Exception error)
    {
        disabled = true;
        Log.Warning($"[Planetsmith Local Weather] Season notices disabled for this session. {error}");
    }
}
