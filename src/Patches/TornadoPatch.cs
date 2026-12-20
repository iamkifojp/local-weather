// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Scales area of effect, roof tearing, damage, and rendered funnel size for marked Local Weather tornadoes only.
/// Vanilla tornadoes return true immediately and remain 100% untouched.
/// </summary>
internal static class TornadoPatch
{
    private static bool failed;
    private static AccessTools.FieldRef<Tornado, Vector2>? realPosRef;
    private static AccessTools.FieldRef<Tornado, List<IntVec3>>? removedRoofsRef;
    private static Func<Tornado, float>? fadeGetter;
    private static Func<Tornado, IntVec3, bool>? cellImmuneFn;
    private static Action<Tornado, IntVec3, float>? doDamageFn;
    private static Func<Tornado, float, float>? adjustedDistFn;
    private static Material? tornadoMat;
    private static MaterialPropertyBlock? propBlock;
    private static FloatRange partsDist = new(1f, 10f);
    private static float zOffsetBias = -4f;

    internal static bool IsActive { get; private set; }

    internal static void Install(Harmony harmony)
    {
        try
        {
            Type t = typeof(Tornado);
            realPosRef = AccessTools.FieldRefAccess<Tornado, Vector2>("realPosition");
            removedRoofsRef = AccessTools.FieldRefAccess<Tornado, List<IntVec3>>("removedRoofsTmp");
            fadeGetter = AccessTools.MethodDelegate<Func<Tornado, float>>(
                AccessTools.DeclaredPropertyGetter(t, "FadeInOutFactor") ?? throw new MissingMemberException(t.FullName, "FadeInOutFactor"));
            cellImmuneFn = AccessTools.MethodDelegate<Func<Tornado, IntVec3, bool>>(
                AccessTools.DeclaredMethod(t, "CellImmuneToDamage", [typeof(IntVec3)]) ?? throw new MissingMethodException(t.FullName, "CellImmuneToDamage"));
            doDamageFn = AccessTools.MethodDelegate<Action<Tornado, IntVec3, float>>(
                AccessTools.DeclaredMethod(t, "DoDamage", [typeof(IntVec3), typeof(float)]) ?? throw new MissingMethodException(t.FullName, "DoDamage"));
            adjustedDistFn = AccessTools.MethodDelegate<Func<Tornado, float, float>>(
                AccessTools.DeclaredMethod(t, "AdjustedDistanceFromCenter", [typeof(float)]) ?? throw new MissingMethodException(t.FullName, "AdjustedDistanceFromCenter"));

            FieldInfo? matField = AccessTools.DeclaredField(t, "TornadoMaterial");
            FieldInfo? blockField = AccessTools.DeclaredField(t, "matPropertyBlock");
            FieldInfo? distField = AccessTools.DeclaredField(t, "PartsDistanceFromCenter");
            FieldInfo? biasField = AccessTools.DeclaredField(t, "ZOffsetBias");
            if (matField != null) tornadoMat = matField.GetValue(null) as Material;
            if (blockField != null) propBlock = blockField.GetValue(null) as MaterialPropertyBlock;
            if (distField?.GetValue(null) is FloatRange fr) partsDist = fr;
            if (biasField?.GetValue(null) is float zb) zOffsetBias = zb;

            harmony.Patch(AccessTools.DeclaredMethod(t, "DamageCloseThings"),
                prefix: new HarmonyMethod(typeof(TornadoPatch), nameof(DamageClosePrefix)));
            harmony.Patch(AccessTools.DeclaredMethod(t, "DamageFarThings"),
                prefix: new HarmonyMethod(typeof(TornadoPatch), nameof(DamageFarPrefix)));
            harmony.Patch(AccessTools.DeclaredMethod(t, "DestroyRoofs"),
                prefix: new HarmonyMethod(typeof(TornadoPatch), nameof(DestroyRoofsPrefix)));
            harmony.Patch(AccessTools.DeclaredMethod(t, "DrawAt", [typeof(Vector3), typeof(bool)]),
                prefix: new HarmonyMethod(typeof(TornadoPatch), nameof(DrawAtPrefix)));
            IsActive = true;
        }
        catch (Exception ex)
        {
            Disable(ex);
        }
    }

    private static bool DamageClosePrefix(Tornado __instance)
    {
        if (failed || !IsActive || !TyphoonTornado.TryGetProfile(__instance, out TornadoProfile profile))
            return true;
        try
        {
            Map map = __instance.Map;
            IntVec3 pos = __instance.Position;
            int num = GenRadial.NumCellsInRadius(profile.CloseRadius);
            for (int i = 0; i < num; i++)
            {
                IntVec3 cell = pos + GenRadial.RadialPattern[i];
                if (!cell.InBounds(map) || cellImmuneFn!(__instance, cell)) continue;
                Pawn firstPawn = cell.GetFirstPawn(map);
                if (firstPawn != null && firstPawn.Downed && Rand.Bool) continue;
                float damageFactor = GenMath.LerpDouble(0f, profile.CloseRadius, 1f, 0.2f, cell.DistanceTo(pos)) * profile.DamageScale;
                doDamageFn!(__instance, cell, damageFactor);
            }
            return false;
        }
        catch (Exception ex)
        {
            Disable(ex);
            return true;
        }
    }

    private static bool DamageFarPrefix(Tornado __instance)
    {
        if (failed || !IsActive || !TyphoonTornado.TryGetProfile(__instance, out TornadoProfile profile))
            return true;
        try
        {
            Map map = __instance.Map;
            IntVec3 pos = __instance.Position;
            int num = GenRadial.NumCellsInRadius(profile.FarRadius);
            IntVec3 chosen = pos;
            int seen = 0;
            for (int i = 0; i < num; i++)
            {
                IntVec3 c = pos + GenRadial.RadialPattern[i];
                if (!c.InBounds(map)) continue;
                seen++;
                if (Rand.Range(0, seen) == 0) chosen = c;
            }
            if (seen > 0 && !cellImmuneFn!(__instance, chosen))
                doDamageFn!(__instance, chosen, 0.5f * profile.DamageScale);
            return false;
        }
        catch (Exception ex)
        {
            Disable(ex);
            return true;
        }
    }

    private static bool DestroyRoofsPrefix(Tornado __instance)
    {
        if (failed || !IsActive || !TyphoonTornado.TryGetProfile(__instance, out TornadoProfile profile))
            return true;
        try
        {
            Map map = __instance.Map;
            IntVec3 pos = __instance.Position;
            List<IntVec3> removed = removedRoofsRef!(__instance);
            removed.Clear();
            int num = GenRadial.NumCellsInRadius(profile.CloseRadius);
            for (int i = 0; i < num; i++)
            {
                IntVec3 cell = pos + GenRadial.RadialPattern[i];
                if (!cell.InBounds(map) || cellImmuneFn!(__instance, cell) || !cell.Roofed(map)) continue;
                RoofDef roof = cell.GetRoof(map);
                if (!roof.isThickRoof && !roof.isNatural)
                {
                    RoofCollapserImmediate.DropRoofInCells(cell, map);
                    removed.Add(cell);
                }
            }
            if (removed.Count > 0)
                RoofCollapseCellsFinder.CheckCollapseFlyingRoofs(removed, map, removalMode: true);
            return false;
        }
        catch (Exception ex)
        {
            Disable(ex);
            return true;
        }
    }

    private static bool DrawAtPrefix(Tornado __instance)
    {
        if (failed || !IsActive || tornadoMat == null || propBlock == null ||
            !TyphoonTornado.TryGetProfile(__instance, out TornadoProfile profile))
            return true;
        try
        {
            float scale = profile.VisualScale;
            Vector2 realPos = realPosRef!(__instance);
            float fade = fadeGetter!(__instance);
            int ticksGame = Find.TickManager.TicksGame;
            int id = __instance.thingIDNumber;
            int parts = Mathf.Clamp(Mathf.RoundToInt(180f * scale), 110, 260);
            float altBase = AltitudeLayer.Weather.AltitudeFor();

            Rand.PushState();
            try
            {
                Rand.Seed = id;
                for (int i = 0; i < parts; i++)
                {
                    float dist = partsDist.RandomInRange;
                    float initialAngle = Rand.Range(0f, 360f);
                    float speedMult = Rand.Range(0.9f, 1.1f);
                    float colorMult = Rand.Range(0.52f, 0.88f);
                    float altRand = Rand.Range(0f, 1f);

                    float speed = 25f * speedMult * (1f / dist);
                    float angle = (initialAngle + ticksGame * speed) % 360f;
                    Vector2 pos2 = realPos.Moved(angle, adjustedDistFn!(__instance, dist) * scale);
                    pos2.y += (dist * 4f + zOffsetBias) * scale;
                    Vector3 worldPos = new(pos2.x, altBase + 0.03658537f * altRand, pos2.y);

                    float quad = dist * 3f * scale;
                    float arc = angle > 270f ? GenMath.LerpDouble(270f, 360f, 0f, 1f, angle)
                        : angle > 180f ? GenMath.LerpDouble(180f, 270f, 1f, 0f, angle)
                        : 1f;
                    float heightNorm = Mathf.Min(dist / (partsDist.max + 2f), 1f);
                    float swayWeight = Mathf.InverseLerp(0.18f, 0.4f, heightNorm);
                    Vector3 sway = new(Mathf.Sin(ticksGame / 1000f + id * 10) * 2f * scale, 0f, 0f);
                    worldPos += sway * swayWeight;

                    float alpha = Mathf.Max(1f - heightNorm, 0f) * arc * fade;
                    propBlock.SetColor(ShaderPropertyIDs.Color, new Color(colorMult, colorMult, colorMult, alpha));
                    Matrix4x4 matrix = Matrix4x4.TRS(worldPos, Quaternion.Euler(0f, angle, 0f), new Vector3(quad, 1f, quad));
                    Graphics.DrawMesh(MeshPool.plane10, matrix, tornadoMat, 0, null, 0, propBlock);
                }
            }
            finally { Rand.PopState(); }
            return false;
        }
        catch (Exception ex)
        {
            Disable(ex);
            return true;
        }
    }

    private static void Disable(Exception ex)
    {
        failed = true;
        IsActive = false;
        Log.Warning($"[Local Weather] Custom tornado scaling is off for this session. {ex}");
    }
}
