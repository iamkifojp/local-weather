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
            foreach (GlobalTargetInfo target in targets)
            {
                if (target.WorldObject is not { } colony)
                    continue;
                // The same storm can cross two colonies at different times.
                if (colony.Tile == map.Tile ? at >= storm.EpisodeStart && at <= storm.EpisodeEnd
                    : ScheduledWeather.SegmentAt(colony.Tile, at)?.Episode == storm.Episode)
                    return true;
            }
        }
        return false;
    }
}
