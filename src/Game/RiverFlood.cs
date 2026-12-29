// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Starts Odyssey's own river flood from a scheduled storm or live typhoon, and gives
/// the storyteller's random river floods the region's season. Nothing is saved. The game owns the flood once it
/// begins.
/// </summary>
internal static class RiverFlood
{
    /// <summary>The coldest outdoor temperature at which the game starts or keeps a river flood.</summary>
    private const float Freezing = -7f;

    private static bool episodeTrial, seasonTrial;

    /// <summary>Storms may start floods. Setting it has an effect only while tests decide.</summary>
    internal static bool EpisodeTrialEnabled { get => StormSwitches.StormFloods(episodeTrial); set => episodeTrial = value; }
    /// <summary>Random river floods follow the region's season on the map they would hit.</summary>
    internal static bool SeasonTrialEnabled { get => StormSwitches.FloodSeasons(seasonTrial); set => seasonTrial = value; }

    /// <summary>
    /// Called after the storm calendar each tick. An episode has one flood tick, in the middle of its heaviest band.
    /// If the storm is not running here then, the flood never comes. That keeps it to once without saved state.
    /// </summary>
    internal static void Tick(Map map)
    {
        if (ScheduledWeather.Current(map) is not { } segment || segment.Peak != GenTicks.TicksAbs ||
            segment.Stage != StormFlood.PeakStage ||
            !StormFlood.Floods(segment.Episode, ChanceAt(map.Tile, segment.Type, segment.Strength, GenTicks.TicksAbs)) ||
            !ScheduledWeather.TryGetActiveEffect(map, out ScheduledWeather.ActiveStormEffect effect) ||
            effect.Weather is not (StormWeather.Rain or StormWeather.FoggyRain or StormWeather.RainyThunderstorm or StormWeather.TorrentialRain))
            return;
        if (CanStart(map))
            Start(map, segment.Episode);
    }

    private static readonly ConditionalWeakTable<Map, List<(ulong Id, long End, TyphoonRain Rain)>> windows = new();

    /// <summary>Sample the completed hour after the live weather decision, including holds and overrides.</summary>
    internal static void LiveHour(Map map, WeatherSource source)
    {
        int tick = GenTicks.TicksAbs;
        WeatherMoment m = source.HourAt(tick);
        if (m.Passage is not { } passage || passage.FloodStrength < TyphoonSchedule.Weakest || !HasRiver(map))
            return;

        long hour = tick / WeatherSource.TicksPerHour;
        var active = windows.GetOrCreateValue(map);
        TyphoonRain? rain = null;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (active[i].End <= tick)
                active.RemoveAt(i);
            else if (active[i].Id == passage.Id)
                rain = active[i].Rain;
        }
        if (rain == null)
        {
            rain = new TyphoonRain();
            rain.Restore(source, passage, hour);
            active.Add((passage.Id, passage.EndTick, rain));
        }

        bool wet = m.StormRain && m.Falling == FallingKind.Rain && m.EyeClear == 0 &&
            AtmosphereAuthority.Read(map) is { Mode: AuthorityMode.Controlled, Applied.rainRate: > .1f };
        if (!rain.Record(hour, wet ? m.Mm : 0) || !StormSwitches.LiveTyphoonFloods(episodeTrial))
            return;
        if (StormFlood.Floods(passage.Id, ChanceAt(map.Tile, StormType.Typhoon, passage.FloodStrength, tick)) && CanStart(map))
            Start(map, passage.Id);
    }

    /// <summary>
    /// The checks a directly started flood would skip. The game sends its letter even when no bank is open, so an
    /// open bank is required first.
    /// </summary>
    internal static bool CanStart(Map map) =>
        ModsConfig.OdysseyActive && map.IsPlayerHome && !map.IsPocketMap && HasRiver(map) && !IsActive(map) &&
        map.mapTemperature.OutdoorTemp >= Freezing && !IncidentsBlocked(map) && HasOpenBank(map);

    internal static bool IsActive(Map map) => map.listerThings.ThingsOfDef(ThingDefOf.SeasonalFlood).Count > 0;

    private static bool HasRiver(Map map) => map.TileInfo is SurfaceTile surface && !surface.Rivers.NullOrEmpty();

    private static bool IncidentsBlocked(Map map)
    {
        if (ModsConfig.AnomalyActive && Find.Anomaly.VoidAwakeningActive())
            return true;
        List<GameCondition> conditions = map.gameConditionManager.ActiveConditions;
        for (int i = 0; i < conditions.Count; i++)
            if (conditions[i].def.preventIncidents)
                return true;
        // A scenario without river floods stays without them.
        foreach (ScenPart part in Find.Scenario.AllParts)
            if (part is ScenPart_DisableIncident { Incident.defName: "SeasonalFlooding" })
                return true;
        return false;
    }

    private static bool HasOpenBank(Map map)
    {
        foreach (IntVec3 cell in map.AllCells)
        {
            if (!cell.GetTerrain(map).IsRiver) continue;
            foreach (IntVec3 side in GenAdj.CardinalDirections)
            {
                IntVec3 bank = cell + side;
                if (bank.InBounds(map) && !bank.GetTerrain(map).IsWater &&
                    map.terrainGrid.FoundationAt(bank) == null && bank.GetEdifice(map) == null)
                    return true;
            }
        }
        return false;
    }

    private static void Start(Map map, ulong episode)
    {
        // The flood picks its cells and length at random. Seed them, so the weather the game draws next is unchanged.
        Rand.PushState(Gen.HashCombineInt((int)(episode ^ (episode >> 32)), map.Tile.tileId));
        try { GenSpawn.Spawn(ThingDefOf.SeasonalFlood, map.Center, map); }
        finally { Rand.PopState(); }
    }

    /// <summary>The chance that a storm at this tick floods a river on this tile. Zero when the climate cannot be read.</summary>
    internal static float ChanceAt(PlanetTile tile, StormType type, float strength, int ticksAbs)
    {
        if (!(StormFlood.Weight(type) > 0f) || !TileStormReader.TryRead(tile, out StormRegionInputs inputs, out _))
            return 0f;
        float phase = PhaseAt(tile, ticksAbs, out bool hasSeason, out bool cooling);
        return StormFlood.Chance(type, inputs, phase, hasSeason, cooling, strength);
    }

    // Compare local days to tell the cooling half of the year, as the storm calendar does.
    private static float PhaseAt(PlanetTile tile, int ticksAbs, out bool hasSeason, out bool cooling)
    {
        float phase = TileWindFactor.SummerPhaseAt(tile, ticksAbs, out hasSeason);
        cooling = hasSeason && TileWindFactor.SummerPhaseAt(tile, ticksAbs - GenDate.TicksPerDay, out _) > phase;
        return phase;
    }

    /// <summary>The flood season on a tile now. Unexplained when the climate cannot be read.</summary>
    internal static FloodSeason SeasonAt(PlanetTile tile, int ticksAbs)
    {
        if (!TileStormReader.TryRead(tile, out StormRegionInputs inputs, out _))
            return FloodSeason.Unexplained;
        float phase = PhaseAt(tile, ticksAbs, out bool hasSeason, out bool cooling);
        return StormFlood.SeasonAt(inputs, phase, hasSeason, cooling);
    }

    /// <summary>
    /// The game's own test with one change: the season is the region's, read on the map the flood would hit. The game
    /// reads spring on whichever world tile is selected, and counts from the start of the game, not the calendar.
    /// </summary>
    internal static bool CanStorytellerStart(Map map)
    {
        if (!HasRiver(map) || map.mapTemperature.OutdoorTemp < Freezing || IsActive(map))
            return false;
        FloodSeason season = SeasonAt(map.Tile, GenTicks.TicksAbs);
        return season == FloodSeason.Unexplained ? IsVanillaSeason(map.Tile, GenTicks.TicksAbs) : season != FloodSeason.Closed;
    }

    internal static bool IsVanillaSeason(PlanetTile tile, int ticksAbs) =>
        GenDate.Season(ticksAbs, Find.WorldGrid.LongLatOf(tile)) is Season.Spring or Season.PermanentSummer;
}
