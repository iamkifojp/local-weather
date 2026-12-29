// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Local Weather's tornadoes. Supports two distinct types encoded
/// statelessly in RimWorld's saved Tornado.direction field (zero new save state, safe mod removal):
/// - Typhoon spin-ups: short, narrow, up to two per live passage (1.1 uses area and strength), straight-line wind-aligned path.
/// - Mid-latitude supercells: single, wide, long-tracked wandering tornado on severe flat continental Squalls, or any rainy
///   thunderstorm there in the live weather.
/// </summary>
internal static class TyphoonTornado
{
    private static bool trial;

    /// <summary>The player's tornado setting, for both types. Setting it has an effect only while tests decide.</summary>
    internal static bool TrialEnabled { get => StormSwitches.Tornadoes(trial); set => trial = value; }

    /// <summary>Base chance for a peak mid-latitude supercell squall to spawn a tornado in 1.1 weather.</summary>
    internal const float SupercellChance = 0.22f;

    /// <summary>Cells looked ahead for mountain avoidance.</summary>
    private const int Ahead = 4;

    private static ThingDef? cachedDef;
    private static bool defLookedUp;
    private static readonly AccessTools.FieldRef<Tornado, Vector2> Where = AccessTools.FieldRefAccess<Tornado, Vector2>("realPosition");
    private static readonly AccessTools.FieldRef<Tornado, float> Heading = AccessTools.FieldRefAccess<Tornado, float>("direction");
    private static readonly AccessTools.FieldRef<Tornado, int> Fading = AccessTools.FieldRefAccess<Tornado, int>("leftFadeOutTicks");
    private static readonly AccessTools.FieldRef<Tornado, int> TicksLeft = AccessTools.FieldRefAccess<Tornado, int>("ticksLeftToDisappear");

    internal static ThingDef? Def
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

    /// <summary>The fixed tick when one of a typhoon's tornadoes forms. The same storm always gives the same ticks.</summary>
    internal static long TyphoonSlot(Map map, in ScheduledWeather.ActiveStormEffect effect, int index, int count) =>
        effect.EpisodeStart + (long)(StormSchedule.Hour * TornadoProfile.TyphoonHour(index, count,
            Draw(effect.EpisodeStart, map, StormType.Typhoon, 10 + index), effect.StageCount == 6));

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
                int count = TornadoProfile.TyphoonCount(effect.Strength, map.Area);
                long now = GenTicks.TicksAbs;
                for (int i = 0; i < count; i++)
                    if (now == TyphoonSlot(map, effect, i, count) &&
                        TrySpawn(map, Gen.HashCombineInt((int)effect.EpisodeStart + i * 97, map.Tile.tileId),
                            TornadoKind.Typhoon, TornadoProfile.TyphoonTier(effect.Strength), TyphoonWindHeading(map, effect)) is { } formed)
                        TornadoLetter.Formed(map, formed, effect.Type);
            }
            else if (squallActive && effect.Stage == 0 && GenTicks.TicksAbs == effect.EpisodeStart + StormSchedule.Hour)
                Supercell(map, effect.EpisodeStart, effect.Strength, live: false);
        }

        SteerAll(map, tyCore, squallActive, tyCore ? TyphoonWindHeading(map, effect) : null);
    }

    private static void Supercell(Map map, long start, float strength, bool live)
    {
        float potential = SupercellPotential(map);
        float chance = live ? TornadoThresholds.LiveSupercellChance : SupercellChance;
        if (potential > 0.1f && Draw(start, map, StormType.Squall, 1) < chance * potential * strength)
        {
            int tier = TornadoProfile.SupercellTier(0.55f * potential + 0.45f * strength);
            if (TrySpawn(map, Gen.HashCombineInt((int)start, map.Tile.tileId), TornadoKind.Supercell, tier) is { } formed)
            {
                if (live) TornadoLetter.FormedLive(map, formed, StormType.Squall);
                else TornadoLetter.Formed(map, formed, StormType.Squall);
            }
        }
    }

    private static readonly ConditionalWeakTable<Map, List<(ulong Id, long End, TornadoThresholds Rolls)>> opportunities = new();

    internal static void TickLive(Map map, WeatherSource source, bool allowSpawn)
    {
        long now = GenTicks.TicksAbs;
        bool sample = now % TornadoThresholds.Interval == 0;
        bool steer = HasAny(map);
        if (!steer && (!sample || !map.IsPlayerHome)) return;

        bool controlled = AtmosphereAuthority.Read(map).Mode == AuthorityMode.Controlled;
        bool canSpawn = sample && allowSpawn && controlled && map.IsPlayerHome && StormSwitches.LiveTornadoes(trial);
        WeatherMoment wind = source.At(now);
        bool core = controlled && wind.Passage != null && wind.EyeClear == 0 && ScheduledWeather.LiveTyphoons;
        float? heading = float.IsFinite(wind.LocalFrom) ? GenMath.PositiveMod(wind.LocalFrom + 180f, 360f) : null;
        if (sample && map.IsPlayerHome && wind.Passage is { } track)
        {
            var active = opportunities.GetOrCreateValue(map);
            TornadoThresholds? rolls = null;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i].End <= now)
                    active.RemoveAt(i);
                else if (active[i].Id == track.Id)
                    rolls = active[i].Rolls;
            }
            long id = unchecked((long)track.Id);
            if (rolls == null)
            {
                rolls = new(Draw(id, map, StormType.Typhoon, 41), Draw(id, map, StormType.Typhoon, 42));
                rolls.Restore(source, track, now);
                if (rolls.FirstTick >= 0)
                    rolls.FirstFormed = TornadoLetter.FormedAt(map, rolls.FirstTick);
                active.Add((track.Id, track.SampleEndTick, rolls));
            }
            if (wind.LocalMs >= 33)
            {
                // A disabled, overridden or obstructed opportunity expires at the same tick as a successful one.
                int slot = rolls.Advance(now, wind);
                if (slot != 0 && canSpawn && core)
                {
                    int seed = Gen.HashCombineInt(unchecked((int)id + slot * 97), map.Tile.tileId);
                    int tier = TornadoProfile.TyphoonTier(wind.LocalMs / 80f);
                    if (TrySpawn(map, seed, TornadoKind.Typhoon, tier, heading) is { } formed && slot == 1)
                    {
                        rolls.FirstFormed = true;
                        TornadoLetter.FormedLive(map, formed, StormType.Typhoon);
                    }
                }
            }
        }

        bool thunderstorm = false;
        if (!wind.InTyphoon && ScheduledWeather.LiveStorms && (steer || (canSpawn && now % WeatherSource.TicksPerHour == 0)) &&
            AtmosphereAuthority.Read(map) is { Mode: AuthorityMode.Controlled, Applied.rainRate: > .1f } &&
            LiveStorms.At(map, source, now) is var look && TornadoThresholds.CanSupercell(look))
        {
            thunderstorm = true;
            if (canSpawn && TornadoThresholds.SupercellTime(source, now))
                Supercell(map, now - WeatherSource.TicksPerHour, look.Strength, live: true);
        }
        if (steer || canSpawn) SteerAll(map, core, thunderstorm, core ? heading : null);
    }

    private static void SteerAll(Map map, bool tyCore, bool squallActive, float? tyHeading)
    {
        if (Def is not { } def) return;
        List<Thing> tornadoes = map.listerThings.ThingsOfDef(def);
        if (tornadoes.Count == 0) return;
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
