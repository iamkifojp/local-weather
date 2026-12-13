using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LocalWeatherConsumer;

internal static class SurvivalCropProbe
{
    private static readonly Dictionary<Plant, Crop> crops = [];
    private static readonly Dictionary<(RoofGrid, IntVec3), Crop> cropCells = [];
    private static readonly MethodInfo thresholdGetter = AccessTools.PropertyGetter(typeof(Plant), "LeaflessTemperatureThresh");

    internal static void Install(Harmony patches)
    {
        patches.Patch(AccessTools.Method(typeof(Plant), nameof(Plant.TickLong)),
            prefix: new HarmonyMethod(typeof(SurvivalCropProbe), nameof(RecordLongTick)));
        patches.Patch(thresholdGetter,
            postfix: new HarmonyMethod(typeof(SurvivalCropProbe), nameof(PairThreshold)));
        patches.Patch(AccessTools.Method(typeof(Plant), nameof(Plant.MakeLeafless)),
            prefix: new HarmonyMethod(typeof(SurvivalCropProbe), nameof(RecordLeaflessCause)),
            postfix: new HarmonyMethod(typeof(SurvivalCropProbe), nameof(ClearLeaflessCause)));
        patches.Patch(AccessTools.Method(typeof(Plant), nameof(Plant.Kill)),
            prefix: new HarmonyMethod(typeof(SurvivalCropProbe), nameof(RecordDamageCause)));
        patches.Patch(AccessTools.Method(typeof(Thing), nameof(Thing.Destroy)),
            prefix: new HarmonyMethod(typeof(SurvivalCropProbe), nameof(RecordLoss)));
        patches.Patch(AccessTools.Method(typeof(RoofGrid), nameof(RoofGrid.SetRoof)),
            postfix: new HarmonyMethod(typeof(SurvivalCropProbe), nameof(RecordRoofChange)));
    }

    internal static void Clear()
    {
        crops.Clear();
        cropCells.Clear();
    }

    internal static void Track(Plant plant, string site, Map map, IntVec3 cell, int slot, float? threshold = null)
    {
        var crop = new Crop(site, map.Tile.tileId, slot, plant.def.defName, cell.ToString(),
            Sample(map, cell, plant.Growth), [], [], threshold);
        crops.Add(plant, crop);
        cropCells.Add((map.roofGrid, cell), crop);
    }

    internal static void RecordSpawn(Plant plant) =>
        crops[plant].ColdThresholdC = (float)thresholdGetter.Invoke(plant, null)!;

    private static void PairThreshold(Plant __instance, ref float __result)
    {
        if (crops.TryGetValue(__instance, out Crop? crop) && crop.AssignedThresholdC is float threshold)
            __result = threshold;
    }

    private static void RecordLeaflessCause(Plant __instance, Plant.LeaflessCause cause)
    {
        if (crops.TryGetValue(__instance, out Crop? crop))
            crop.LeaflessCause = cause.ToString();
    }

    private static void ClearLeaflessCause(Plant __instance)
    {
        if (crops.TryGetValue(__instance, out Crop? crop))
            crop.LeaflessCause = null;
    }

    private static void RecordDamageCause(Plant __instance, DamageInfo? dinfo)
    {
        if (crops.TryGetValue(__instance, out Crop? crop) && dinfo is DamageInfo damage)
        {
            crop.Damage = damage.Def.defName;
            crop.Instigator = damage.Instigator?.ThingID;
        }
    }

    private static void RecordLoss(Thing __instance, DestroyMode mode)
    {
        if (__instance is not Plant { Spawned: true } plant || !crops.TryGetValue(plant, out Crop? crop))
            return;
        crop.Loss = new Loss(crop.LeaflessCause ?? crop.Damage ?? "Unclassified",
            crop.Damage, crop.Instigator, mode.ToString(), Sample(plant.Map, plant.Position, plant.Growth));
    }

    private static void RecordRoofChange(RoofGrid __instance, IntVec3 c, RoofDef? def)
    {
        if (!cropCells.TryGetValue((__instance, c), out Crop? crop))
            return;
        string[] callers = Array.ConvertAll(new StackTrace(1).GetFrames(), frame =>
        {
            MethodBase? method = frame.GetMethod();
            return $"{method?.DeclaringType?.FullName}.{method?.Name}";
        });
        crop.RoofChanges.Add(new RoofChange(GenTicks.TicksGame, def?.defName, callers));
    }

    private static void RecordLongTick(Plant __instance)
    {
        if (__instance.Spawned && crops.TryGetValue(__instance, out Crop? crop))
            crop.LongTicks.Add(Sample(__instance.Map, __instance.Position, __instance.Growth));
    }

    private static Reading Sample(Map map, IntVec3 cell, float growth)
    {
        Room? room = cell.GetRoom(map);
        return new Reading(GenTicks.TicksGame, GenTicks.TicksAbs, GenTemperature.GetTemperatureForCell(cell, map),
            map.mapTemperature.OutdoorTemp, map.glowGrid.GroundGlowAt(cell), map.skyManager.CurSkyGlow,
            room?.ID, room?.UsesOutdoorTemperature, room?.OpenRoofCount, room?.CellCount,
            cell.Roofed(map), map == Find.CurrentMap, growth);
    }

    internal static bool IsOutdoor(Reading reading) => reading is { Roofed: false, UsesOutdoorTemperature: true };

    internal static IReadOnlyCollection<Crop> Write(string window)
    {
        foreach (var (plant, crop) in crops)
        {
            crop.Plant = plant.ThingID;
            if (plant.Spawned)
                crop.Final = Sample(plant.Map, plant.Position, plant.Growth);
        }
        string path = Path.Combine(GenFilePaths.SaveDataFolderPath, $"survival-crops-{window}.json");
        File.WriteAllText(path, JsonSerializer.Serialize(crops.Values));
        return crops.Values;
    }

    internal sealed record Reading(int GameTick, int AbsTick, float TemperatureC, float OutdoorC,
        float GroundGlow, float SkyGlow, int? RoomId, bool? UsesOutdoorTemperature, int? OpenRoofCells,
        int? RoomCells, bool Roofed, bool ViewedMap, float Growth);

    internal sealed record Loss(string Cause, string? Damage, string? Instigator, string DestroyMode, Reading AtLoss);
    internal sealed record RoofChange(int GameTick, string? Roof, string[] Callers);

    internal sealed record Crop(string Site, int Tile, int Slot, string Def, string Cell, Reading Initial,
        List<Reading> LongTicks, List<RoofChange> RoofChanges, float? AssignedThresholdC)
    {
        internal string? LeaflessCause, Damage, Instigator;
        public string? Plant { get; set; }
        public float ColdThresholdC { get; set; }
        public int LongTickCount => LongTicks.Count;
        public Reading? Final { get; set; }
        public Loss? Loss { get; set; }
    }
}
