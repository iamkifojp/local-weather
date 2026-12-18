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
/// during one, or when the last protection that held it back ends. At any other time the game's weather stands,
/// including when the game cuts a stage short. The regional clock never waits, so a missed stage is never replayed.
/// Nothing is saved, and no random numbers are drawn.
/// </summary>
internal static class ScheduledWeather
{
    private sealed class MapState
    {
        internal World? World;
        internal object? Climate, Track;
        internal PlanetTile Tile = PlanetTile.Invalid;
        internal bool Seen, Available, Vetoed, Fire;
        /// <summary>The current stage has already been on this map, so a fire ending must not bring it back.</summary>
        internal bool Started;
        internal int LastTick = int.MinValue;
        internal int WorldSeed;
        internal StormRegionInputs Inputs;
        internal StormSite Site;
        internal int[] Regions = [];
        internal List<StormEpisode> Episodes = [];
        internal long PlanFrom = long.MaxValue, PlanUntil = long.MinValue;
        internal StormSegment? Segment;
        internal long NextCheck;
    }

    private static readonly ConditionalWeakTable<Map, MapState> States = new();

    /// <summary>
    /// Task 11c trial switch, off in every shipped build. Only tests turn it on. The player's setting arrives in
    /// 11i-1 after Gate C to F.
    /// </summary>
    internal static bool TrialEnabled;

    /// <summary>Replaces the calendar in tests that need a stage the climate of the test map cannot supply.</summary>
    internal static Func<PlanetTile, long, StormSegment?>? PlanOverride;

    internal static bool IsActive => TrialEnabled && StormStagePatch.IsActive &&
        LocalWeatherMod.Settings is { } settings && settings.Preset != WeatherPreset.ApiOnly;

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

        WeatherDef? planned = KnownWeather.ForStage(segment.Weather);
        if (planned == null)
            return;
        // After a load we cannot know whether a wet stage already had its turn, so assume it did.
        if (!continuous)
            state.Started = segment.Start != now && KnownWeather.FeatureFor(planned) == WeatherFeature.SeasonalRain;
        else if (previous is not { } last || last.Episode != segment.Episode || last.Stage != segment.Stage)
            state.Started = false;
        bool vetoed = IsVetoed(map, planned, rainAllowedAgain);
        bool fire = map.fireWatcher.LargeFireDangerPresent;
        bool cleared = continuous && ((state.Vetoed && !vetoed) || (state.Fire && !fire && !state.Started));
        state.Vetoed = vetoed;
        state.Fire = fire;
        if (vetoed || !(segment.Start == now || landing || cleared))
            return;

        WeatherManager manager = map.weatherManager;
        // Gate A: in a large fire only bring rain, and leave rain that is already falling alone.
        if (fire && (KnownWeather.FeatureFor(planned) != WeatherFeature.SeasonalRain || manager.curWeather.rainRate > 0.1f))
            return;
        if (StormStagePatch.HasOtherOwner())
            return;
        if (manager.curWeather != planned)
        {
            // Only the sign is used. Reading the live odds also respects a rule another mod added to them.
            float weight = StormStagePatch.LiveWeight(map.weatherDecider, planned);
            if (!(weight > 0f) || !float.IsFinite(weight))
                return;
            manager.TransitionTo(planned);
        }
        // The game changes weather once age exceeds duration, so this ends exactly at the stage's end. Continuing
        // the same weather keeps its age, because a second transition would end its worker without restarting it.
        duration = manager.curWeatherAge + (int)(segment.End - now) - 1;
        state.Started = true;
    }

    /// <summary>The stage in effect for a tile at an absolute tick. Needs no map, so a forecast can share it.</summary>
    internal static StormSegment? SegmentAt(PlanetTile tile, long tick) =>
        TryPlan(tile, tick - 1, tick + StormSchedule.MaximumSpan + 1, out List<StormEpisode> episodes)
            ? StormSchedule.At(episodes, tick) : null;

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

    /// <summary>The stage this map is following, for tests and diagnostics.</summary>
    internal static StormSegment? Current(Map map) => States.TryGetValue(map, out MapState? state) ? state.Segment : null;

    private static List<StormEpisode> Collect(int seed, PlanetTile tile, StormRegionInputs inputs, StormSite site,
        int[] regions, long from, long to) =>
        StormSchedule.Collect(seed, site, regions, from, to, (type, start) =>
        {
            float phase = TileWindFactor.SummerPhaseAt(tile, (int)start, out bool hasSeason);
            return StormClimate.Chance(type, inputs, phase, hasSeason);
        });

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
            state.PlanFrom = now;
            state.PlanUntil = now + days;
        }
        state.Segment = StormSchedule.At(state.Episodes, now);
        state.NextCheck = Math.Min(state.PlanUntil,
            state.Segment?.End ?? StormSchedule.NextStart(state.Episodes, now, state.PlanUntil));
    }

    /// <summary>Protections that hold back this weather now. Large fires are separate, because rain may help.</summary>
    private static bool IsVetoed(Map map, WeatherDef planned, int rainAllowedAgain)
    {
        if (TutorSystem.TutorialMode || map.weatherDecider.ForcedWeather != null ||
            (ModsConfig.AnomalyActive && map.gameConditionManager.BrightnessChanging) ||
            !planned.temperatureRange.Includes(map.mapTemperature.OutdoorTemp) ||
            ((int)planned.favorability < 2 && GenDate.DaysPassedSinceSettle < 8))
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
        state.Tile == tile && ReferenceEquals(state.World, Find.World) &&
        ReferenceEquals(state.Climate, PlanetsmithClimateCache.Continentality) &&
        ReferenceEquals(state.Track, PlanetsmithClimateCache.StormTrack);

    private static void Refresh(MapState state, Map map)
    {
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
        state.WorldSeed = Find.World.info.Seed;
        state.Regions = StormSchedule.RegionsNear(state.Site);
    }
}
