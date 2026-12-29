// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Puts the regional storm calendar on a loaded map. It steps in only when a stage begins, when a new map opens
/// during one, or when everything that held it back or took it away has ended. At any other time the game's weather
/// stands, including when the game cuts a stage short in a fire. The regional clock never waits, so a missed stage is never replayed.
/// Nothing is saved, and no random numbers are drawn.
/// </summary>
internal static class ScheduledWeather
{
    private sealed class MapState
    {
        internal World? World;
        internal object? Climate, Track;
        internal PlanetTile Tile = PlanetTile.Invalid;
        internal bool Extended, Typhoons, Torrential;
        internal bool Seen, Available, Vetoed, Running;
        /// <summary>The current stage has yet to have its turn here, or a protection took it away.</summary>
        internal bool Owed;
        internal int LastTick = int.MinValue;
        internal int LastDustTick = int.MinValue;
        internal StormWeather LocalStage;
        internal int WorldSeed, SettleTick;
        internal StormRegionInputs Inputs;
        internal StormSite Site;
        internal int[] Regions = [];
        internal List<StormEpisode> Episodes = [];
        internal List<TyphoonPass> Passes = [];
        internal long PlanFrom = long.MaxValue, PlanUntil = long.MinValue;
        internal StormSegment? Segment;
        internal long NextCheck;
    }

    private static readonly ConditionalWeakTable<Map, MapState> States = new();

    private static bool trialEnabled, extendedTrial, typhoonTrial;

    /// <summary>The player's regional storms setting. Setting it has an effect only while tests decide.</summary>
    internal static bool TrialEnabled { get => StormSwitches.Storms(trialEnabled); set => trialEnabled = value; }
    /// <summary>The full calendar, with every storm family. The shorter 11c one remains only for its tests.</summary>
    internal static bool ExtendedTrial { get => StormSwitches.Storms(extendedTrial); set => extendedTrial = value; }
    /// <summary>Typhoons outrank every ordinary storm on the maps they cross.</summary>
    internal static bool LiveStorms => StormSwitches.LiveStorms(trialEnabled);
    internal static bool LiveTyphoons => StormSwitches.LiveTyphoons(typhoonTrial);
    internal static bool TyphoonTrial { get => StormSwitches.Typhoons(typhoonTrial); set => typhoonTrial = value; }

    /// <summary>Replaces the calendar in tests that need a stage the climate of the test map cannot supply.</summary>
    internal static Func<PlanetTile, long, StormSegment?>? PlanOverride;

    internal static bool IsActive => TrialEnabled && StormStagePatch.IsActive &&
        LocalWeatherMod.Settings is { IsApiOnly: false };

    /// <summary>Called before the game decides each tick. Sets the duration only when it takes over a stage.</summary>
    internal static void Tick(Map map, int rainAllowedAgain, ref int duration)
    {
        MapState state = States.GetValue(map, static _ => new MapState());
        int now = GenTicks.TicksAbs;
        // A gap means the trial was off, the save was loaded or the clock was moved. Look again without stepping in,
        // unless a stage starts on this very tick.
        bool continuous = state.Seen && state.LastTick == now - 1;
        bool landing = !state.Seen && map.generationTick >= GenTicks.TicksGame - 1;
        state.Seen = true;
        state.LastTick = now;
        if (!IsCurrent(state, map.Tile))
        {
            Refresh(state, map);
            continuous = false;
        }
        if (!state.Available)
            return;
        StormSegment? previous = state.Segment;
        if (!continuous || now >= state.NextCheck)
            FindSegment(state, now);
        if (state.Segment is not { } segment)
            return;

        state.LocalStage = ResolveTorrential(LocalWeather(segment, segment.Coastal ? map.mapTemperature.OutdoorTemp : 0f),
            state.Torrential);
        WeatherDef? planned = KnownWeather.ForStage(state.LocalStage);
        if (planned == null)
            return;
        WeatherManager manager = map.weatherManager;
        bool typhoon = segment.Type == StormType.Typhoon;
        bool vetoed = IsVetoed(map, planned, rainAllowedAgain, typhoon);
        // Gate A: in a large fire only bring rain, and leave rain that is already falling alone.
        bool fire = map.fireWatcher.LargeFireDangerPresent;
        bool fireHolds = fire && (!KnownWeather.IsRain(planned) || manager.curWeather.rainRate > 0.1f);
        // Only a stage we started lasts to exactly this tick. The game saves both numbers, so this survives a load.
        bool running = manager.curWeather == planned && duration == manager.curWeatherAge + (int)(segment.End - now) - 1;
        if (segment.Start == now || landing)
            state.Owed = true;
        else if (!continuous)
            state.Owed = !running && (vetoed || IsOwedAfterGap(map, planned, segment, now, fire, fireHolds));
        else if (previous is not { } last || last.Episode != segment.Episode || last.Stage != segment.Stage)
            state.Owed = false;
        else if (running)
            state.Owed = false;
        else if (state.Running && (state.Vetoed || vetoed ||
            segment.Coastal && !manager.curWeather.temperatureRange.Includes(map.mapTemperature.OutdoorTemp)))
            // A protection took the stage away, so the rest is still owed. Anything else that ends it uses up its turn.
            state.Owed = true;
        state.Vetoed = vetoed;
        state.Running = running;
        if (running && segment.Type == StormType.Dust && !vetoed)
            state.LastDustTick = now;
        if (!state.Owed || vetoed || fireHolds || !HasLiveWeight(map, planned, typhoon))
            return;

        state.Owed = false;
        if (StormStagePatch.HasOtherOwner())
            return;
        if (manager.curWeather != planned)
        {
            if (state.LocalStage == StormWeather.TorrentialRain)
                TorrentialLetterPatch.Transition(map, planned, segment);
            else manager.TransitionTo(planned);
        }
        // The game changes weather once age exceeds duration, so this ends exactly at the stage's end. Continuing
        // the same weather keeps its age, because a second transition would end its worker without restarting it.
        duration = manager.curWeatherAge + (int)(segment.End - now) - 1;
        state.Running = true;
        if (segment.Type == StormType.Dust)
            state.LastDustTick = now;
    }

    // The decider can change weather either during the last scheduled tick or on the next tick.
    // Match that exact transition, so a later ordinary sandstorm keeps its own particles.
    internal static bool IsOutgoingDust(Map map)
    {
        WeatherManager manager = map.weatherManager;
        if (!IsActive || manager.lastWeather != KnownWeather.ForStage(StormWeather.Sandstorm) ||
            manager.curWeather == manager.lastWeather || manager.TransitionLerpFactor >= 1f ||
            !States.TryGetValue(map, out MapState? state))
            return false;
        long transition = (long)GenTicks.TicksAbs - manager.curWeatherAge;
        return transition - state.LastDustTick is 0 or 1;
    }

    /// <summary>
    /// Whether a stage found partway through, after a load or a switch, is still held back rather than used up. In a
    /// large fire the save cannot always tell. Weather older than the stage proves it never began. Otherwise it may
    /// have been cut short, so it counts as used: losing a remainder is safer than forcing one back.
    /// </summary>
    private static bool IsOwedAfterGap(Map map, WeatherDef planned, in StormSegment segment, int now, bool fire, bool fireHolds)
    {
        if (fire && now - map.weatherManager.curWeatherAge >= segment.Start)
            return false;
        return fireHolds || !HasLiveWeight(map, planned, segment.Type == StormType.Typhoon);
    }

    /// <summary>
    /// Whether the game and other mods allow this weather now. Only the sign is used. The game gives most weather no
    /// odds straight after itself, which applies to its own draws and not to a stage that continues it.
    /// In the first 8 days it gives bad weather none either. A typhoon there was shown before landing, so that one rule
    /// is lifted for it while asking. Every other rule still answers.
    /// </summary>
    private static bool HasLiveWeight(Map map, WeatherDef planned, bool typhoon)
    {
        planned = KnownWeather.AskFor(planned, map.Biome);
        if (typhoon && (int)planned.favorability < 2 && GenDate.DaysPassedSinceSettle < 8)
        {
            Favorability own = planned.favorability;
            planned.favorability = Favorability.Neutral;
            try { return HasLiveWeight(map, planned, false); }
            finally { planned.favorability = own; }
        }
        WeatherManager manager = map.weatherManager;
        WeatherDef current = manager.curWeather;
        float weight;
        if (current != planned || planned.repeatable)
            weight = StormStagePatch.LiveWeight(map.weatherDecider, planned);
        else
        {
            // Clear is repeatable, so it is never the planned weather here.
            manager.curWeather = WeatherDefOf.Clear;
            try { weight = StormStagePatch.LiveWeight(map.weatherDecider, planned); }
            finally { manager.curWeather = current; }
        }
        return weight > 0f && float.IsFinite(weight);
    }

    /// <summary>
    /// The stage the calendar holds for a tile at an absolute tick. Needs no map, so a forecast can share it. It ignores
    /// the typhoon-free days after settling, which belong to a colony and not to the place.
    /// </summary>
    internal static StormSegment? SegmentAt(PlanetTile tile, long tick)
    {
        if (!TryPlan(tile, tick - 1, tick + StormSchedule.MaximumSpan + 1, out List<StormEpisode> episodes))
            return null;
        StormSegment? ordinary = StormSchedule.At(episodes, tick);
        return TyphoonTrial ? TyphoonSchedule.Over(PassesFor(tile, tick, tick, TileTyphoons.Between), ordinary, tick, out _) : ordinary;
    }

    /// <summary>
    /// The storm a colony's map follows, or followed, at an absolute tick. Unlike <see cref="SegmentAt"/> it leaves out
    /// the typhoons a new colony is spared, as the map itself does.
    /// </summary>
    internal static StormSegment? ColonySegmentAt(PlanetTile tile, long tick)
    {
        if (PlanOverride is { } plan)
            return plan(tile, tick);
        if (!TryPlan(tile, tick - 1, tick + StormSchedule.MaximumSpan + 1, out List<StormEpisode> episodes))
            return null;
        StormSegment? ordinary = StormSchedule.At(episodes, tick);
        return TyphoonTrial ? TyphoonSchedule.Over(PassesFor(tile, tick, tick, TileTyphoons.Reaching), ordinary, tick, out _) : ordinary;
    }

    // Reaches back one passage and forward past the longest ordinary storm, so every cut is known from the start.
    private static List<TyphoonPass> PassesFor(PlanetTile tile, long from, long until,
        Func<PlanetTile, long, long, List<TyphoonPass>> read) =>
        read(tile, from - GenDate.TicksPerDay - StormSchedule.MaximumSpan,
            until + StormSchedule.MaximumSpan + GenDate.TicksPerDay);

    /// <summary>Episodes that reach a tile in a period, in start order.</summary>
    internal static bool TryPlan(PlanetTile tile, long from, long to, out List<StormEpisode> episodes)
    {
        episodes = [];
        if (!TileStormReader.TryRead(tile, out StormRegionInputs inputs, out StormSite site))
            return false;
        episodes = Collect(Find.World.info.Seed, tile, inputs, site, StormSchedule.RegionsNear(site), from, to);
        episodes.Sort(static (a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.Id.CompareTo(b.Id));
        return true;
    }

    internal static StormWeather ResolveTorrential(StormWeather weather, bool supported) =>
        weather == StormWeather.TorrentialRain && !supported ? StormWeather.RainyThunderstorm : weather;

    // The two coastal calendars share the same gentle / heavy / gentle pattern.
    // In the gap between snow and rain both defs fail the normal temperature veto.
    internal static StormWeather LocalWeather(in StormSegment stage, float temperature)
    {
        if (!stage.Coastal) return stage.Weather;
        if (temperature <= -.5f) return stage.Stage == 1 ? StormWeather.SnowHard : StormWeather.SnowGentle;
        return stage.Stage == 1 ? StormWeather.Rain : StormWeather.FoggyRain;
    }

    /// <summary>The stage this map is following, for tests and diagnostics.</summary>
    internal static StormSegment? Current(Map map) => States.TryGetValue(map, out MapState? state) ? state.Segment : null;

    /// <summary>Snapshot of the active scheduled storm currently running on a map.</summary>
    internal readonly record struct ActiveStormEffect(
        StormType Type, StormWeather Weather, int Stage, int StageCount, float Strength,
        long EpisodeStart, long EpisodeEnd, long StageStart, long StageEnd, bool Coastal);

    /// <summary>
    /// True when a scheduled storm is actively running on this map and not suppressed by a forced condition,
    /// tutorial, pocket map or veto. Zero allocations on the hot path.
    /// </summary>
    internal static bool TryGetActiveEffect(Map? map, out ActiveStormEffect effect)
    {
        effect = default;
        if (!IsActive || map is not { Disposed: false } || map.IsPocketMap)
            return false;
        if (TutorSystem.TutorialMode || map.weatherDecider.ForcedWeather != null)
            return false;
        if (!States.TryGetValue(map, out MapState? state) || !state.Available || !state.Running || state.Vetoed ||
            state.Segment is not { } seg || map.weatherManager.curWeather != KnownWeather.ForStage(state.LocalStage))
            return false;
        effect = new ActiveStormEffect(
            seg.Type, state.LocalStage, seg.Stage, seg.StageCount, seg.Strength,
            seg.EpisodeStart, seg.EpisodeEnd, seg.Start, seg.End, seg.Coastal);
        return true;
    }

    private static List<StormEpisode> Collect(int seed, PlanetTile tile, StormRegionInputs inputs, StormSite site,
        int[] regions, long from, long to)
    {
        var episodes = StormSchedule.Collect(seed, site, regions, from, to, (type, start) =>
        {
            float phase = TileWindFactor.SummerPhaseAt(tile, (int)start, out bool hasSeason);
            // Compare local days, so the same rule works across New Year in either hemisphere.
            bool cooling = type == StormType.Marine && hasSeason &&
                TileWindFactor.SummerPhaseAt(tile, (int)start - GenDate.TicksPerDay, out _) > phase;
            return StormClimate.Chance(type, inputs, phase, hasSeason, cooling);
        }, trial: ExtendedTrial);
        if (ExtendedTrial)
        {
            foreach (var e in episodes)
            {
                // The season at the start decides, so the plan stays fixed for the whole storm.
                float phase = TileWindFactor.SummerPhaseAt(tile, (int)e.Start, out bool hasSeason);
                float temperature = StormClimate.SeasonalTemperature(inputs, hasSeason ? phase : 0f);
                for (int i = 0; i < e.Stages.Length; i++)
                    e.Stages[i] = e.Stages[i] with { Weather = StormSchedule.PlannedWeather(e, i, inputs, temperature) };
            }
        }
        return episodes;
    }

    private static void FindSegment(MapState state, int now)
    {
        if (PlanOverride is { } plan)
        {
            state.Segment = plan(state.Tile, now);
            state.NextCheck = now + 1;
            return;
        }
        if (now < state.PlanFrom || now >= state.PlanUntil)
        {
            // Keep the tick before, so an episode ending exactly now still marks where the next one takes over.
            const int days = 2 * GenDate.TicksPerDay;
            state.Episodes = Collect(state.WorldSeed, state.Tile, state.Inputs, state.Site, state.Regions,
                now - 1, now + days + StormSchedule.MaximumSpan);
            state.Passes = TyphoonTrial ? PassesFor(state.Tile, now, now + days, TileTyphoons.Reaching) : [];
            state.PlanFrom = now;
            state.PlanUntil = now + days;
        }
        state.Segment = StormSchedule.At(state.Episodes, now);
        state.NextCheck = Math.Min(state.PlanUntil,
            state.Segment?.End ?? StormSchedule.NextStart(state.Episodes, now, state.PlanUntil));
        if (state.Passes.Count == 0)
            return;
        state.Segment = TyphoonSchedule.Over(state.Passes, state.Segment, now, out long change);
        state.NextCheck = state.Segment is { Type: StormType.Typhoon } ? Math.Min(state.PlanUntil, change) : Math.Min(state.NextCheck, change);
    }

    /// <summary>Protections that hold back this weather now. Large fires are separate, because rain may help.</summary>
    private static bool IsVetoed(Map map, WeatherDef planned, int rainAllowedAgain, bool typhoon)
    {
        if (TutorSystem.TutorialMode || map.weatherDecider.ForcedWeather != null ||
            (ModsConfig.AnomalyActive && map.gameConditionManager.BrightnessChanging) ||
            !planned.temperatureRange.Includes(map.mapTemperature.OutdoorTemp) ||
            (!typhoon && (int)planned.favorability < 2 && GenDate.DaysPassedSinceSettle < 8))
            return true;
        if (!(planned.rainRate > 0.1f))
            return false;
        if (GenTicks.TicksGame < rainAllowedAgain)
            return true;
        List<GameCondition> conditions = map.gameConditionManager.ActiveConditions;
        for (int i = 0; i < conditions.Count; i++)
            if (conditions[i].def.preventRain)
                return true;
        return false;
    }

    private static bool IsCurrent(MapState state, PlanetTile tile) =>
        state.Extended == ExtendedTrial && state.Typhoons == TyphoonTrial && state.Tile == tile &&
        state.SettleTick == Find.TickManager.SettleTick && ReferenceEquals(state.World, Find.World) &&
        ReferenceEquals(state.Climate, PlanetsmithClimateCache.Continentality) &&
        ReferenceEquals(state.Track, PlanetsmithClimateCache.StormTrack);

    private static void Refresh(MapState state, Map map)
    {
        state.LastDustTick = int.MinValue;
        state.Extended = ExtendedTrial;
        state.Typhoons = TyphoonTrial;
        state.SettleTick = Find.TickManager.SettleTick;
        state.World = Find.World;
        state.Climate = PlanetsmithClimateCache.Continentality;
        state.Track = PlanetsmithClimateCache.StormTrack;
        state.Tile = map.Tile;
        state.PlanFrom = long.MaxValue;
        state.PlanUntil = long.MinValue;
        state.Segment = null;
        // Pocket maps can share a surface tile but have no sky. Orbit fails the surface check.
        state.Available = !map.IsPocketMap && TileStormReader.TryRead(map.Tile, out state.Inputs, out state.Site);
        if (!state.Available)
            return;
        state.Torrential = state.Inputs.Supported.HasFlag(StormPotential.Torrential);
        state.WorldSeed = Find.World.info.Seed;
        state.Regions = StormSchedule.RegionsNear(state.Site);
    }
}
