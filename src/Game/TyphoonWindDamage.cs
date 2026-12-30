// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>One staggered visit per map cell per hour. Only the colony's current layout provides shelter.</summary>
internal static class TyphoonWindDamage
{
    private static bool failed;

    internal static void Tick(Map map, WeatherSource source)
    {
        if (failed || !map.IsPlayerHome ||
            LocalWeatherMod.Settings is not { IsApiOnly: false, TyphoonDamage: var mode } ||
            mode == WindDamageMode.None)
            return;
        try
        {
            int tick = GenTicks.TicksAbs;
            WeatherMoment now = source.At(tick);
            // The number keeps the pattern of damage the same for the whole storm. Winter gales rarely reach even the lowest limit.
            ulong? storm = now.Passage != null && ScheduledWeather.LiveTyphoons ? now.Passage.Id
                : now.Winter != null && ScheduledWeather.LiveStorms ? now.Winter.Id : null;
            if (storm is not { } id || !float.IsFinite(now.LocalFrom) || !float.IsFinite(now.LocalMs)
                || now.LocalMs < WindDamage.Minimum(mode, WindTarget.Plant))
                return;

            var gust = new Gust(map, now.LocalFrom, now.LocalMs, mode, id);
            int width = map.Size.x, height = map.Size.z;
            for (int i = tick % WeatherSource.TicksPerHour; i < width * height; i += WeatherSource.TicksPerHour)
            {
                var (x, z) = WindDamage.Cell(i, width, height);
                gust.Visit(new IntVec3(x, 0, z));
            }
        }
        catch (Exception error)
        {
            failed = true;
            Log.Error($"[Local Weather] Storm wind damage disabled until restart. {error}");
        }
    }

    private readonly struct Gust
    {
        private readonly Map map;
        private readonly float speed, dx, dz;
        private readonly WindDamageMode mode;
        private readonly ulong storm;
        private readonly IntVec3 upwind;

        internal Gust(Map map, float from, float speed, WindDamageMode mode, ulong storm)
        {
            (this.map, this.speed, this.mode, this.storm) = (map, speed, mode, storm);
            (dx, dz) = WindDamage.Upwind(from);
            upwind = Step(1);
        }

        private IntVec3 Step(int n) => new((int)MathF.Round(dx * n), 0, (int)MathF.Round(dz * n));

        internal void Visit(IntVec3 cell)
        {
            float score = WindDamage.Pattern(storm, map.Tile.tileId, cell.x, cell.z);
            bool selected = score < WindDamage.Share(speed);
            bool structural = speed >= WindDamage.Minimum(mode, WindTarget.Wall);
            if (!selected && !structural)
                return;

            Building? building = cell.GetEdifice(map);
            bool wall = building != null && building.Faction == Faction.OfPlayer && !building.def.IsSmoothed &&
                building.def.IsBuildingArtificial && (building.def.IsWall || building.def.IsDoor);
            bool roof = structural && mode == WindDamageMode.Realistic && map.roofGrid.RoofAt(cell) == RoofDefOf.RoofConstructed;
            if (!selected && !wall && !roof)
                return;

            IntVec3 front = cell + upwind;
            if (roof)
            {
                bool edge = !front.InBounds(map) || !map.roofGrid.Roofed(front);
                if ((edge || selected) && WindDamage.Lift(mode, edge, score, speed, Exposure(cell, null, roof: true)))
                {
                    map.roofGrid.SetRoof(cell, null);
                    WindStreaks.Add(map, cell, dx, dz, hit: true);
                }
            }

            if (wall)
            {
                if (structural && building!.Position == cell)
                {
                    var kind = WindDamage.Wall(Connected(cell + IntVec3.North), Connected(cell + IntVec3.East),
                        Connected(cell + IntVec3.South), Connected(cell + IntVec3.West));
                    if (selected || kind != WindTarget.Wall)
                        Strike(building, kind, score, cell);
                }
                return;
            }
            if (!selected)
                return;

            // The same cells all storm long, so the streaks show where the wind can do harm even when nothing stands there.
            if (WindStreaks.InView(map, cell) && !cell.Roofed(map) && Exposure(cell, null) > 0f)
                WindStreaks.Add(map, cell, dx, dz, hit: false);

            // Anchor multi-cell equipment at its origin so it cannot take several hits in one pass.
            var things = cell.GetThingList(map);
            for (int i = things.Count - 1; i >= 0; i--)
            {
                Thing thing = things[i];
                if (thing.Position != cell)
                    continue;
                if (thing is Plant plant && (plant.sown || plant.def.plant.IsTree))
                {
                    Strike(plant, WindTarget.Plant, score, cell);
                    return;
                }
                if (thing is Building equipment && equipment.Faction == Faction.OfPlayer && !equipment.def.IsFence &&
                    !equipment.def.IsWall && !equipment.def.IsDoor && equipment.def.IsBuildingArtificial && !equipment.def.IsSmoothed &&
                    equipment.def.altitudeLayer != AltitudeLayer.Conduits &&
                    (equipment.def.fillPercent > 0f || equipment.def.passability != Traversability.Standable))
                {
                    Strike(equipment, WindTarget.Equipment, score, cell);
                    return;
                }
            }
        }

        private static bool IsSolidBarrier(Building b) =>
            !b.def.IsFence && (b.def.IsWall || b.def.building?.isNaturalRock == true || b.def.IsSmoothed ||
                (b.def.passability == Traversability.Impassable && b.def.fillPercent >= 0.99f));

        private bool Connected(IntVec3 cell) =>
            cell.InBounds(map) && cell.GetEdifice(map) is { } b && (b.def.IsDoor || IsSolidBarrier(b));

        private void Strike(Thing target, WindTarget kind, float score, IntVec3 cell)
        {
            if (!target.def.destroyable || !target.def.useHitPoints || speed < WindDamage.Minimum(mode, kind))
                return;
            int loss = WindDamage.Loss(mode, kind, score, speed, Exposure(cell, target));
            if (loss <= 0)
                return;
            WindStreaks.Add(map, cell, dx, dz, hit: true);
            target.TakeDamage(new DamageInfo(DamageDefOf.Crush, loss));
        }

        private float Exposure(IntVec3 cell, Thing? target, bool roof = false)
        {
            float exposure = 1;
            for (int n = 1; n <= 8; n++)
            {
                IntVec3 c = cell + Step(n);
                if (!c.InBounds(map))
                    break;
                if (roof)
                {
                    if (c.GetRoof(map) is { isThickRoof: true } ||
                        (c.GetEdifice(map) is { } rock && (rock.def.building?.isNaturalRock == true || rock.def.IsSmoothed)))
                        return 0;
                }
                else if (c.GetEdifice(map) is { } obstacle && obstacle != target &&
                    (obstacle is Building_Door door ? !door.Open : IsSolidBarrier(obstacle)))
                    return 0;
                if (c.GetPlant(map) is { LifeStage: PlantLifeStage.Mature } tree && tree.def.plant.IsTree)
                    exposure *= .6f;
            }
            // A short ray in a large intact room can stop before reaching its outer wall.
            IntVec3 front = cell + upwind;
            if (!roof && front.InBounds(map) && front.Roofed(map) && front.GetRoom(map) is { UsesOutdoorTemperature: false })
                return 0;
            return exposure;
        }
    }
}
