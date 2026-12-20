// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

// Inspect the registered methods, including patch kind. A new hook under
// a familiar owner still needs review before it can supply typical odds.
internal sealed class RainCompatibility
{
    private static bool warned;
    private object? handle;
    private FieldInfo? states;
    private Dictionary<string, bool>? snapshot;
    internal string? Blockers { get; private set; }
    internal bool Events { get; private set; }
    internal bool Disabled(string name) => snapshot?.TryGetValue(name, out bool enabled) == true && !enabled;

    internal bool Changed()
    {
        if (snapshot == null) return false;
        if (states!.GetValue(handle) is not Dictionary<string, bool> live || live.Count != snapshot.Count)
            return true;
        foreach (var pair in live)
            if (!snapshot.TryGetValue(pair.Key, out bool value) || value != pair.Value)
                return true;
        return false;
    }

    internal static RainCompatibility Inspect()
    {
        var result = new RainCompatibility();
        var method = AccessTools.DeclaredMethod(typeof(WeatherDecider), "CurrentWeatherCommonality", [typeof(WeatherDef)]);
        var info = method == null ? null : Harmony.GetPatchInfo(method);
        if (info == null) return new() { Blockers = string.Empty };

        var blocked = new Dictionary<string, string>();
        foreach (var patch in info.Prefixes.Concat(info.Transpilers).Concat(info.Finalizers).Concat(info.Postfixes))
        {
            if (patch.owner == "iamkifojp.localweather") continue;
            var hook = patch.PatchMethod;
            var type = hook.DeclaringType;
            if (info.Postfixes.Contains(patch) && hook is { IsStatic: true, Name: "Postfix" } &&
                hook.ReturnType == typeof(void))
            {
                var args = hook.GetParameters().Select(p => p.ParameterType).ToArray();
                if (patch.owner == "Kikohi.VanillaEventExpanded" &&
                    type?.FullName == "VEE.VEE_WeatherDecider_CurrentWeatherCommonality_Patch" &&
                    args.SequenceEqual([typeof(float).MakeByRefType(), typeof(WeatherDef), typeof(Map)]))
                {
                    // Whiteout can replace weights in either direction. Events
                    // are excluded from the typical year, including preventRain.
                    result.Events = true;
                    continue;
                }
                if (patch.owner == "Helixien.ReGrowthCore" &&
                    type?.FullName == "ReGrowthCore.WeatherDecider_CurrentWeatherCommonality_Patch" &&
                    args.SequenceEqual([typeof(float).MakeByRefType(), typeof(WeatherDef)]) && result.ReadStates(type))
                    continue;
            }
            blocked[patch.owner] = LoadedModManager.RunningModsListForReading.FirstOrDefault(
                m => m.assemblies.loadedAssemblies.Contains(hook.Module.Assembly))?.Name ?? patch.owner;
        }
        if (blocked.Count > 0)
        {
            result.Blockers = string.Join(", ", blocked.Values.Distinct());
            if (!warned)
            {
                warned = true;
                Log.Warning($"[Local Weather] Rain numbers off. Unsupported weather odds owners: {string.Join(", ", blocked.Keys)}");
            }
        }
        return result;
    }

    private bool ReadStates(Type type)
    {
        try
        {
            handle = type.GetProperty("Handle", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            states = handle?.GetType().GetField("weatherDefStates", BindingFlags.Public | BindingFlags.Instance);
            if (states?.GetValue(handle) is not Dictionary<string, bool> live) return false;
            snapshot = new(live, live.Comparer);
            return true;
        }
        catch (Exception) { return false; } // Optional mod's getter failed.
    }
}
