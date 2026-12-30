// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorld.SketchGen;
using RimWorks.Pickle;
using Verse;
using static PlanetsmithLocalWeather.Tests.Forecast5D5Steps;

namespace PlanetsmithLocalWeather.Tests;

public static partial class Release6DSteps
{
    [Then("the same pilot flies to orbit and back to local weather", TimeoutSeconds = 360)]
    public static async Task Flight(PickleContext ctx)
    {
        await Load(ctx, "start");
        Map home = Find.CurrentMap;
        var orbit = Find.WorldGrid.PlanetLayers.Values.First(l => l.Def.isSpace);
        List<PlanetTile> nearby = [];
        orbit.GetTileNeighbors(orbit.GetClosestTile_NewTemp(home.Tile), nearby);
        PlanetTile target = nearby.First(t => !Find.WorldObjects.AnyMapParentAt(t));
        var asteroid = DefDatabase<WorldObjectDef>.GetNamed("AsteroidBasic");
        Map space = GetOrGenerateMapUtility.GetOrGenerateMap(target, asteroid.overrideMapSize ?? new IntVec3(250, 1, 250), asteroid);
        space.fogGrid.ClearAllFog();
        Current.Game.CurrentMap = home;
        home.fogGrid.ClearAllFog();

        // Only the initial ship is staged. Keep the colony when its engine leaves.
        Sketch ship = new();
        new SketchResolver_Gravship().Resolve(new SketchResolveParams { sketch = ship });
        IntVec3 origin = GenRadial.RadialCellsAround(home.Center, 65f, true).First(c => ship.Terrain.All(t =>
            (c + t.pos).GetEdifice(home) == null && !(c + t.pos).Roofed(home) &&
            GenConstruct.CanBuildOnTerrain(TerrainDefOf.Substructure, c + t.pos, home, Rot4.North)));
        foreach (var floor in ship.Terrain)
            home.terrainGrid.SetFoundation(origin + floor.pos, floor.def);
        foreach (var part in ship.Things.OrderBy(t => t.SpawnOrder))
        {
            Thing thing = part.Instantiate();
            if (thing.def.CanHaveFaction) thing.SetFactionDirect(Faction.OfPlayer);
            GenSpawn.Spawn(thing, origin + part.pos, home, part.rot, WipeMode.VanishOrMoveAside);
        }
        var anchor = ThingMaker.MakeThing(ThingDefOf.GravAnchor);
        anchor.SetFactionDirect(Faction.OfPlayer);
        GenSpawn.Spawn(anchor, origin + new IntVec3(18, 0, 4), home, Rot4.North, WipeMode.VanishOrMoveAside);
        Tick(2);
        var engine = home.listerThings.AllThings.OfType<Building_GravEngine>().Single(e => e.Faction == Faction.OfPlayer);
        Pawn pilot = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
        GenSpawn.Spawn(pilot, engine.ValidSubstructure.First(c => c.Standable(home)), home);
        pilot.drafter.Drafted = true;
        Find.CameraDriver.SetRootPosAndSize(engine.Position.ToVector3Shifted(), 20f);
        await ctx.WaitFrames(40);
        ctx.Require(AtmosphereColonies.Controls(home, out _), "No weather at launch");

        async Task Fly(Map destination)
        {
            var controller = Find.GravshipController;
            ctx.Require(engine.Spawned && engine.Map == pilot.Map && engine.ValidSubstructure.Contains(pilot.Position), "Pilot off deck");
            engine.launchInfo = new LaunchInfo { pilot = pilot, quality = 1f };
            Note($"launch {engine.Map.Tile} -> {destination.Tile} {pilot.ThingID} at {GenTicks.TicksAbs}");
            controller.InitiateTakeoff(engine, destination.Tile);
            await ctx.WaitUntil(() => Find.CurrentGravship is { } shipInFlight && shipInFlight.ContainsPawn(pilot), 60f);
            await ctx.WaitUntil(() => controller.LandingAreaConfirmationInProgress && Find.CurrentMap == destination &&
                WorldRendererUtility.DrawingMap, 100f);
            Pause();
            var move = controller.MoveDesignator();
            var marker = move.marker;
            ctx.Require(marker.gravship.Engine == engine && marker.gravship.ContainsPawn(pilot), "Ship changed in transit");
            var cell = destination.AllCells.OrderBy(c => c.DistanceToSquared(destination.Center)).First(c => move.CanDesignateCell(c).Accepted);
            move.DesignateSingleCell(cell);
            Find.DesignatorManager.Deselect();
            marker.BeginLanding(controller);
            AccessTools.Field(typeof(WorldComponent_GravshipController), "landingMarker").SetValue(controller, null);
            await ctx.WaitUntil(() => !WorldComponent_GravshipController.CutsceneInProgress && engine.Spawned && pilot.Spawned &&
                Current.Game.Gravship == null && !LongEventHandler.AnyEventNowOrWaiting, 75f);
            Pause();
            Tick(3);
            bool live = AtmosphereColonies.Controls(pilot.Map, out _);
            Note($"landed {pilot.Map.Tile} {pilot.ThingID} at {GenTicks.TicksAbs} live={live} authority={AtmosphereAuthority.Read(pilot.Map)}");
            ctx.Assert(pilot.Map == destination && engine.Map == destination && !pilot.Dead && live == (destination == home) &&
                LiveAtmosphere.Active && !AtmosphereColonies.Controls(space, out _), "Incorrect destination or weather");
        }
        await Fly(space);
        await Fly(home);
        ctx.Assert(AtmosphereAuthority.Read(home).Mode == AuthorityMode.Controlled, "Weather did not resume at home");
    }
}
