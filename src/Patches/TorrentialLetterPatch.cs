// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using HarmonyLib;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>Keep Odyssey's flood worker running on every restart, but announce each heavy band only once per colony.</summary>
internal static class TorrentialLetterPatch
{
    [ThreadStatic] private static (Map Map, WeatherDef Weather, StormSegment Segment)? starting;

    internal static void Install(Harmony harmony)
    {
        try
        {
            var receive = AccessTools.DeclaredMethod(typeof(LetterStack), nameof(LetterStack.ReceiveLetter),
                [typeof(Letter), typeof(string), typeof(int), typeof(bool)]);
            if (receive == null) throw new MissingMethodException("LetterStack.ReceiveLetter");
            harmony.Patch(receive, prefix: new HarmonyMethod(typeof(TorrentialLetterPatch), nameof(KeepFirst)));
        }
        catch (Exception e)
        {
            Log.Warning($"[Local Weather] Torrential rain warnings may repeat after interruptions. {e}");
        }
    }

    internal static void Transition(Map map, WeatherDef weather, StormSegment segment)
    {
        var previous = starting;
        starting = (map, weather, segment);
        try { map.weatherManager.TransitionTo(weather); }
        finally { starting = previous; }
    }

    private static bool KeepFirst(Letter __0)
    {
        if (starting is not { } entry || __0.def != entry.Weather.letterDef ||
            __0.Label.RawText != entry.Weather.letterLabel) return true;
        try
        {
            // The vanilla weather letter has no target. Give it the settlement so the archive
            // can distinguish two colonies after reload, even when one storm crosses both.
            var parent = entry.Map.Parent;
            long offset = GenTicks.TicksAbs - GenTicks.TicksGame;
            var history = Find.Archive.ArchivablesListForReading;
            for (int i = history.Count - 1; i >= 0; i--)
            {
                if (history[i] is not Letter prior || prior.def != __0.def ||
                    prior.Label.RawText != __0.Label.RawText || prior.lookTargets?.targets is not { } targets)
                    continue;
                long at = offset + prior.arrivalTick;
                if (at < entry.Segment.EpisodeStart || at > GenTicks.TicksAbs) continue;
                foreach (var target in targets)
                    if (target.WorldObject == parent &&
                        ScheduledWeather.ColonySegmentAt(entry.Map.Tile, at) is { } then &&
                        then.Episode == entry.Segment.Episode && then.Stage == entry.Segment.Stage)
                        return false;
            }
            __0.lookTargets = new LookTargets(new GlobalTargetInfo(parent));
        }
        catch (Exception e)
        {
            Log.Warning($"[Local Weather] Could not check the earlier rain warning. {e}");
        }
        return true;
    }
}
