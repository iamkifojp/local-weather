// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

// Before landing, the normal temperature cache constructor calls CheckCache,
// which reads an uninitialized game clock. Copy its initialization without that
// final refresh. The game's own noise seed and daily offset method stay intact.
internal static class LandingTemperature
{
    private static Type? dataType;
    private static System.Reflection.MethodInfo? offset;

    internal static void Install()
    {
        try
        {
            var type = AccessTools.Inner(typeof(TileTemperaturesComp), "CachedTileTemperatureData");
            var ctor = AccessTools.Constructor(type, [typeof(PlanetTile)]);
            offset = AccessTools.DeclaredMethod(type, "OffsetFromDailyRandomVariation", [typeof(int)]);
            if (ctor == null || offset is not { IsStatic: false } || offset.ReturnType != typeof(float))
                throw new MissingMethodException("Daily temperature variation");
            Harmony.ReversePatch(ctor, new HarmonyMethod(typeof(LandingTemperature), nameof(Initialize)),
                AccessTools.Method(typeof(LandingTemperature), nameof(OmitRefresh)));
            dataType = type;
        }
        catch (Exception error)
        {
            Log.Warning($"[Local Weather] Pre-landing rain estimates unavailable. {error}");
        }
    }

    private static IEnumerable<CodeInstruction> OmitRefresh(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var refresh = AccessTools.DeclaredMethod(AccessTools.Inner(typeof(TileTemperaturesComp),
            "CachedTileTemperatureData"), "CheckCache", Type.EmptyTypes);
        if (refresh == null || !code[^2].Calls(refresh) || code[^1].opcode != OpCodes.Ret)
            throw new InvalidOperationException("Temperature cache initialization changed");
        code[^2].opcode = OpCodes.Pop;
        code[^2].operand = null;
        return code;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Initialize(object instance, PlanetTile tile) => throw new NotSupportedException();

    internal static Func<int, float>? ForTile(PlanetTile tile)
    {
        if (dataType == null) return null;
        object data = RuntimeHelpers.GetUninitializedObject(dataType);
        Initialize(data, tile);
        return offset!.CreateDelegate<Func<int, float>>(data);
    }
}
