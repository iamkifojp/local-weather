// SPDX-License-Identifier: GPL-3.0-or-later

using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Owner decision, 19 December 2026: one letter for each storm, when its first tornado forms on a colony's map.
/// Later tornadoes of that storm stay silent. The game's own letter history says whether one was sent, so a reload
/// never repeats it and this mod saves nothing.
/// </summary>
internal static class TornadoLetter
{
    private static bool trial;

    /// <summary>On whenever tornadoes are. Setting it has an effect only while tests decide.</summary>
    internal static bool Enabled { get => StormSwitches.Tornadoes(trial); set => trial = value; }

    internal static void Formed(Map map, Thing tornado, StormType type)
    {
        if (!Enabled || ScheduledWeather.Current(map) is not { } storm)
            return;
        string label = "LocalWeather_TornadoLetter".Translate().CapitalizeFirst();
        if (Sent(label, map, storm))
            return;
        Send(map, tornado, type, label);
    }

    internal static void FormedLive(Map map, Thing tornado, StormType type)
    {
        if (StormSwitches.LiveTornadoes(trial))
            Send(map, tornado, type, "LocalWeather_TornadoLetter".Translate().CapitalizeFirst());
    }

    internal static bool FormedAt(Map map, long tick)
    {
        string label = "LocalWeather_TornadoLetter".Translate().CapitalizeFirst();
        long arrival = tick - (GenTicks.TicksAbs - GenTicks.TicksGame);
        foreach (var entry in Find.Archive.ArchivablesListForReading)
            if (entry is Letter letter && letter.arrivalTick == arrival && letter.Label.RawText == label &&
                letter.lookTargets?.targets is { } targets)
                foreach (GlobalTargetInfo target in targets)
                    if (target.WorldObject == map.Parent) return true;
        return false;
    }

    private static void Send(Map map, Thing tornado, StormType type, string label)
    {
        string text = (type == StormType.Typhoon ? "LocalWeather_TornadoTyphoon" : "LocalWeather_TornadoSquall").Translate(map.Parent.LabelCap);
        // The second target names the colony after the tornado is gone.
        Find.LetterStack.ReceiveLetter(label, text, LetterDefOf.ThreatBig,
            new LookTargets(new GlobalTargetInfo(tornado), new GlobalTargetInfo(map.Parent)));
    }

    private static bool Sent(string label, Map map, in StormSegment storm)
    {
        long start = GenTicks.TicksAbs - GenTicks.TicksGame;
        var history = Find.Archive.ArchivablesListForReading;
        for (int i = history.Count - 1; i >= 0; i--)
        {
            if (history[i] is not Letter letter || letter.Label.RawText != label || letter.lookTargets?.targets is not { } targets)
                continue;
            long at = start + letter.arrivalTick;
            // Storms can overlap, even over one colony, and one storm can cross two colonies at different times. So ask
            // which storm that colony was following when its letter came.
            foreach (GlobalTargetInfo target in targets)
                if (target.WorldObject is { } colony && ScheduledWeather.ColonySegmentAt(colony.Tile, at)?.Episode == storm.Episode)
                    return true;
        }
        return false;
    }
}
