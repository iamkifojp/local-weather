using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Task 11g-2/11g-3 dormant tornado trial (off in every shipped build). Supports two distinct types encoded
/// statelessly in RimWorld's saved Tornado.direction field (zero new save state, safe mod removal):
/// - Typhoon spin-ups: short, narrow, multiple spaced bursts per core, straight-line wind-aligned path.
/// - Mid-latitude supercells: single, wide, long-tracked wandering tornado on severe flat continental Squalls.
/// </summary>
internal static class TyphoonTornado
{
    internal static bool TrialEnabled;

    /// <summary>Base chance for a peak mid-latitude supercell squall to spawn a tornado.</summary>
    internal const float SupercellChance = 0.22f;

    /// <summary>Cells looked ahead for mountain avoidance.</summary>
    private const int Ahead = 4;

    private static ThingDef? cachedDef;
    private static bool defLookedUp;
    private static readonly AccessTools.FieldRef<Tornado, Vector2> Where = AccessTools.FieldRefAccess<Tornado, Vector2>("realPosition");
    private static readonly AccessTools.FieldRef<Tornado, float> Heading = AccessTools.FieldRefAccess<Tornado, float>("direction");
    private static readonly AccessTools.FieldRef<Tornado, int> Fading = AccessTools.FieldRefAccess<Tornado, int>("leftFadeOutTicks");
    private static readonly AccessTools.FieldRef<Tornado, int> TicksLeft = AccessTools.FieldRefAccess<Tornado, int>("ticksLeftToDisappear");

    private static ThingDef? Def
    {
        get
        {
            if (!defLookedUp)
            {
                defLookedUp = true;
                cachedDef = DefDatabase<ThingDef>.GetNamedSilentFail("Tornado");
            }
            return cachedDef;
        }
    }

    internal static bool TryGetProfile(Thing thing, out TornadoProfile profile)
    {
        if (thing is Tornado tornado && TornadoProfile.TryDecode(Heading(tornado), out TornadoKind kind, out int tier))
        {
            profile = TornadoProfile.For(kind, tier);
            return true;
        }
        profile = default;
        return false;
    }

    internal static bool IsOurs(Thing thing) => TryGetProfile(thing, out _);

    internal static bool HasAny(Map map) => Def is { } def && map.listerThings.ThingsOfDef(def).Count > 0;

    /// <summary>
    /// Returns the spaced burst spawn windows for a typhoon core.
    /// Without an eye (4 stages), core runs 5–10 h. With an eye (6 stages), core-1 is 5–7 h and core-2 is 9–12 h.
    /// </summary>
    internal static (int Stage, long Tick)[] TyphoonSlots(in ScheduledWeather.ActiveStormEffect effect)
    {
        long e = effect.EpisodeStart;
        const int h = StormSchedule.Hour;
        return effect.StageCount == 6
            ? [
                (1, e + 5 * h + 3 * h / 4),   // 5.75 h (1.25 h before eye)
                (3, e + 9 * h + h / 2),       // 9.50 h (0.50 h after eye)
                (3, e + 10 * h + h / 2),      // 10.50 h
                (3, e + 11 * h + h / 4),      // 11.25 h
            ]
            : [
                (1, e + 5 * h + 3 * h / 4),   // 5.75 h
                (1, e + 6 * h + 3 * h / 4),   // 6.75 h
                (1, e + 7 * h + 3 * h / 4),   // 7.75 h
                (1, e + 8 * h + 3 * h / 4),   // 8.75 h
            ];
    }

    /// <summary>Prevailing wind-aligned heading for typhoon spin-ups, reversed across an eye.</summary>
    internal static float TyphoonWindHeading(Map map, in ScheduledWeather.ActiveStormEffect effect)
    {
        float toward = 90f;
        if (TileWindReader.TryGetFromHeading(map.Tile, out float from))
            toward = from + 180f;
        float lat = Find.WorldGrid.LongLatOf(map.Tile).y;
        // Cyclonic rotation around the storm center: CCW in northern hemisphere, CW in southern.
        float angle = toward + (lat >= 0f ? 60f : -60f);
        if (effect.StageCount == 6 && effect.Stage == 3)
            angle += 180f;
        return GenMath.PositiveMod(angle, 360f);
    }

    internal static float SupercellPotential(Map map)
    {
        if (!TileStormReader.TryRead(map.Tile, out StormRegionInputs inputs, out _))
            return 0f;
        float terrain = map.TileInfo.hilliness switch
        {
            Hilliness.Flat => 1.0f,
            Hilliness.SmallHills => 0.75f,
            _ => 0f,
        };
        return TornadoProfile.SupercellPotential(inputs, terrain);
    }

    internal static void Tick(Map map, bool allowSpawn = true)
    {
        ScheduledWeather.ActiveStormEffect effect = default;
        bool hasEffect = allowSpawn && ScheduledWeather.TryGetActiveEffect(map, out effect);
        bool tyCore = hasEffect && ScheduledWeather.TyphoonTrial && IsTyphoonCore(effect);
        bool squallActive = hasEffect && ScheduledWeather.ExtendedTrial && IsSquallStorm(effect);

        if (allowSpawn && TrialEnabled && map.IsPlayerHome && hasEffect)
        {
            if (tyCore)
            {
                var (slotCount, slotChance) = TornadoProfile.TyphoonBursts(effect.Strength);
                var slots = TyphoonSlots(effect);
                long now = GenTicks.TicksAbs;
                for (int i = 0; i < slotCount && i < slots.Length; i++)
                {
                    if (effect.Stage == slots[i].Stage && now == slots[i].Tick &&
                        Draw(effect.EpisodeStart, map, StormType.Typhoon, 10 + i) < slotChance)
                    {
                        int tier = TornadoProfile.TyphoonTier(effect.Strength);
                        float windHeading = TyphoonWindHeading(map, effect);
                        TrySpawn(map, Gen.HashCombineInt((int)effect.EpisodeStart + i * 97, map.Tile.tileId),
                            TornadoKind.Typhoon, tier, windHeading);
                        break;
                    }
                }
            }
            else if (squallActive && effect.Stage == 0 && GenTicks.TicksAbs == effect.EpisodeStart + StormSchedule.Hour)
            {
                float potential = SupercellPotential(map);
                if (potential > 0.1f &&
                    Draw(effect.EpisodeStart, map, StormType.Squall, 1) < SupercellChance * potential * effect.Strength)
                {
                    int tier = TornadoProfile.SupercellTier(0.55f * potential + 0.45f * effect.Strength);
                    TrySpawn(map, Gen.HashCombineInt((int)effect.EpisodeStart, map.Tile.tileId),
                        TornadoKind.Supercell, tier);
                }
            }
        }

        if (Def is not { } def) return;
        List<Thing> tornadoes = map.listerThings.ThingsOfDef(def);
        if (tornadoes.Count == 0) return;
        float? tyHeading = tyCore ? TyphoonWindHeading(map, effect) : null;
        for (int i = 0; i < tornadoes.Count; i++)
        {
            if (tornadoes[i] is not Tornado t || !TornadoProfile.TryDecode(Heading(t), out TornadoKind kind, out int tier))
                continue;
            bool allowStay = kind == TornadoKind.Typhoon ? tyCore : squallActive;
            Steer(t, TornadoProfile.For(kind, tier), allowStay, tyHeading);
        }
    }

    private static bool IsTyphoonCore(in ScheduledWeather.ActiveStormEffect effect) =>
        effect.Type == StormType.Typhoon &&
        effect.Weather is StormWeather.TorrentialRain or StormWeather.RainyThunderstorm;

    private static bool IsSquallStorm(in ScheduledWeather.ActiveStormEffect effect) =>
        effect.Type == StormType.Squall &&
        effect.Weather is StormWeather.RainyThunderstorm or StormWeather.Rain;

    internal static double Draw(long arrival, Map map, StormType type = StormType.Typhoon, int salt = 1) =>
        new StormSchedule.Draws(Find.World.info.Seed, map.Tile.tileId, arrival, type, salt).Next();

    /// <summary>Mountain rock, worked or not, or overhead mountain. Off the map is not blocked: it may leave.</summary>
    internal static bool IsMountain(Map map, IntVec3 cell) => cell.InBounds(map) &&
        (cell.GetRoof(map) is { isThickRoof: true } ||
            cell.GetEdifice(map)?.def is { } def && (def.building?.isNaturalRock == true || def.IsSmoothed));

    internal static Tornado? TrySpawn(Map map, int seed, TornadoKind kind = TornadoKind.Typhoon, int tier = 2, float? fixedHeading = null)
    {
        if (Def is not { } def) return null;
        TornadoProfile profile = TornadoProfile.For(kind, tier);
        int clearance = (int)Math.Ceiling(profile.CloseRadius) + 2;
        int minDim = Math.Min(map.Size.x, map.Size.z);
        if (minDim < 2 * clearance + 4) return null;
        int edge = Math.Min(15, Math.Max(clearance, (minDim - 2) / 4));

        // Seeded, so the game's own random numbers carry on as if nothing happened.
        Rand.PushState(seed);
        try
        {
            for (int i = 0; i < 200; i++)
            {
                IntVec3 cell = CellFinder.RandomNotEdgeCell(edge, map);
                if (cell.Roofed(map) || !IsClear(map, cell, clearance)) continue;
                var tornado = (Tornado)ThingMaker.MakeThing(def);
                GenSpawn.Spawn(tornado, cell, map);
                TicksLeft(tornado) = Rand.RangeInclusive(profile.MinTicks, profile.MaxTicks);
                float angle = fixedHeading ?? Heading(tornado);
                Heading(tornado) = TornadoProfile.EncodeHeading(kind, tier, angle);
                return tornado;
            }
            return null;
        }
        finally { Rand.PopState(); }
    }

    internal static Tornado? TrySpawnAt(Map map, IntVec3 cell, TornadoKind kind, int tier, float headingDegrees, int durationTicks)
    {
        if (Def is not { } def || !cell.InBounds(map)) return null;
        var tornado = (Tornado)ThingMaker.MakeThing(def);
        GenSpawn.Spawn(tornado, cell, map);
        TicksLeft(tornado) = durationTicks;
        Heading(tornado) = TornadoProfile.EncodeHeading(kind, tier, headingDegrees);
        return tornado;
    }

    private static bool IsClear(Map map, IntVec3 cell, int clearance)
    {
        foreach (IntVec3 near in GenRadial.RadialCellsAround(cell, clearance, useCenter: true))
            if (IsMountain(map, near)) return false;
        return true;
    }

    private static void Steer(Tornado tornado, TornadoProfile profile, bool allowStay, float? windHeading)
    {
        if (Fading(tornado) > 0) return;
        // Fading stops all movement and damage at once. The game removes it two seconds later.
        if (!allowStay) { Fading(tornado) = 120; return; }
        Map map = tornado.Map;
        Vector2 at = Where(tornado);
        float baseMark = TornadoProfile.BaseMark(profile.Kind, profile.Tier);
        int closeCells = GenRadial.NumCellsInRadius(profile.CloseRadius);

        float heading = Heading(tornado);
        if (profile.Kind == TornadoKind.Typhoon && windHeading.HasValue)
        {
            // Straight line respecting typhoon wind direction, with slight natural sway.
            float desired = windHeading.Value + 4f * Mathf.Sin(GenTicks.TicksAbs * 0.008f + tornado.thingIDNumber);
            if (Open(map, at, desired, closeCells))
            {
                Heading(tornado) = TornadoProfile.EncodeHeading(profile.Kind, profile.Tier, desired);
                return;
            }
            heading = desired;
        }
        else if (Open(map, at, heading, closeCells))
        {
            if (heading < baseMark - 360f || heading > baseMark + 720f)
                Heading(tornado) = TornadoProfile.EncodeHeading(profile.Kind, profile.Tier, heading);
            return;
        }

        for (int turn = 10; turn <= 180; turn += 10)
            foreach (int side in (ReadOnlySpan<int>)[turn, -turn])
                if (Open(map, at, heading + side, closeCells))
                {
                    Heading(tornado) = TornadoProfile.EncodeHeading(profile.Kind, profile.Tier, heading + side);
                    return;
                }
        Fading(tornado) = 120;
    }

    // Looks along the centerline every quarter cell, then checks the close-damage disk at each whole cell ahead.
    private static bool Open(Map map, Vector2 at, float heading, int closeCells)
    {
        for (int i = 1; i <= Ahead * 4; i++)
        {
            Vector2 p = at.Moved(heading, i / 4f);
            if (IsMountain(map, new Vector3(p.x, 0f, p.y).ToIntVec3())) return false;
        }
        for (int step = 1; step <= Ahead; step++)
        {
            Vector2 p = at.Moved(heading, step);
            IntVec3 center = new Vector3(p.x, 0f, p.y).ToIntVec3();
            for (int k = 0; k < closeCells; k++)
                if (IsMountain(map, center + GenRadial.RadialPattern[k])) return false;
        }
        return true;
    }
}
