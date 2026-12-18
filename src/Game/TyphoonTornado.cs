using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Task 11g-2 trial, off in every shipped build and separate from typhoons themselves. A strong core may bring one of
/// the game's own tornadoes. It is steered round mountains and ends with the core. The game saves the tornado, and
/// its heading marks it as ours, so nothing else is saved and other tornadoes are never touched.
/// </summary>
internal static class TyphoonTornado
{
    internal static bool TrialEnabled;

    /// <summary>The chance that a core of strength 1 brings a tornado to a map.</summary>
    internal const float Chance = .35f;

    /// <summary>
    /// Ours head the same way as any other tornado plus 200 full turns. The game saves the heading and only uses its
    /// direction, so the mark survives a reload and means nothing once the mod is gone. The game's own start within one
    /// turn and cannot drift past 22 in their whole life. A quest tag would send a signal for everything they hit.
    /// </summary>
    private const float Mark = 200 * 360f;

    /// <summary>The cells looked at ahead, and the space kept clear around a new tornado.</summary>
    private const int Ahead = 4, Clearance = 5;

    private static ThingDef Def => field ??= DefDatabase<ThingDef>.GetNamed("Tornado");
    private static readonly AccessTools.FieldRef<Tornado, Vector2> Where = AccessTools.FieldRefAccess<Tornado, Vector2>("realPosition");
    private static readonly AccessTools.FieldRef<Tornado, float> Heading = AccessTools.FieldRefAccess<Tornado, float>("direction");
    private static readonly AccessTools.FieldRef<Tornado, int> Fading = AccessTools.FieldRefAccess<Tornado, int>("leftFadeOutTicks");

    internal static bool IsOurs(Thing thing) => thing is Tornado tornado && Heading(tornado) > Mark / 2;

    /// <summary>
    /// Runs after the storm calendar each tick. A tornado covers 0.03 cells a tick and turns less than a degree, so
    /// looking a few cells ahead every tick keeps every step off the mountain.
    /// </summary>
    internal static void Tick(Map map)
    {
        bool core = ScheduledWeather.TryGetActiveEffect(map, out var effect) && IsCore(effect);
        // Two hours in, so the river flood and the first torrential water are already under way.
        if (TrialEnabled && core && effect.Stage == 1 && GenTicks.TicksAbs == effect.EpisodeStart + 6 * StormSchedule.Hour + StormSchedule.Hour / 2 &&
            Draw(effect.EpisodeStart, map) < Chance * effect.Strength)
            TrySpawn(map, Gen.HashCombineInt((int)effect.EpisodeStart, map.Tile.tileId));
        List<Thing> tornadoes = map.listerThings.ThingsOfDef(Def);
        for (int i = 0; i < tornadoes.Count; i++)
            if (IsOurs(tornadoes[i])) Steer((Tornado)tornadoes[i], core);
    }

    private static bool IsCore(in ScheduledWeather.ActiveStormEffect effect) => effect.Type == StormType.Typhoon &&
        effect.Weather is StormWeather.TorrentialRain or StormWeather.RainyThunderstorm;

    internal static double Draw(long arrival, Map map) =>
        new StormSchedule.Draws(Find.World.info.Seed, map.Tile.tileId, arrival, StormType.Typhoon, 1).Next();

    /// <summary>Mountain rock, worked or not, or overhead mountain. Off the map is not blocked: it may leave.</summary>
    internal static bool IsMountain(Map map, IntVec3 cell) => cell.InBounds(map) &&
        (cell.GetRoof(map) is { isThickRoof: true } ||
            cell.GetEdifice(map)?.def is { } def && (def.building?.isNaturalRock == true || def.IsSmoothed));

    internal static Tornado? TrySpawn(Map map, int seed)
    {
        // Seeded, so the game's own random numbers carry on as if nothing happened.
        Rand.PushState(seed);
        try
        {
            for (int i = 0; i < 200; i++)
            {
                IntVec3 cell = CellFinder.RandomNotEdgeCell(15, map);
                if (cell.Roofed(map) || !IsClear(map, cell)) continue;
                var tornado = (Tornado)ThingMaker.MakeThing(Def);
                GenSpawn.Spawn(tornado, cell, map);
                Heading(tornado) += Mark;
                return tornado;
            }
            return null;
        }
        finally { Rand.PopState(); }
    }

    private static bool IsClear(Map map, IntVec3 cell)
    {
        foreach (IntVec3 near in GenRadial.RadialCellsAround(cell, Clearance, useCenter: true))
            if (IsMountain(map, near)) return false;
        return true;
    }

    private static void Steer(Tornado tornado, bool core)
    {
        if (Fading(tornado) > 0) return;
        // Fading stops all movement and damage at once. The game removes it two seconds later.
        if (!core) { Fading(tornado) = 120; return; }
        Map map = tornado.Map;
        Vector2 at = Where(tornado);
        float heading = Heading(tornado);
        if (Open(map, at, heading)) return;
        for (int turn = 10; turn <= 180; turn += 10)
            foreach (int side in (ReadOnlySpan<int>)[turn, -turn])
                if (Open(map, at, heading + side)) { Heading(tornado) = heading + side; return; }
        Fading(tornado) = 120;
    }

    // Looks along the heading and half a cell to each side, every quarter cell.
    private static bool Open(Map map, Vector2 at, float heading)
    {
        for (int side = -1; side <= 1; side++)
        {
            Vector2 from = side == 0 ? at : at.Moved(heading + 90 * side, .5f);
            for (int i = 1; i <= Ahead * 4; i++)
            {
                Vector2 p = from.Moved(heading, i / 4f);
                if (IsMountain(map, new Vector3(p.x, 0f, p.y).ToIntVec3())) return false;
            }
        }
        return true;
    }
}
