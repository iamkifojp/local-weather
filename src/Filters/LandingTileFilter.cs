// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using static PlanetsmithLocalWeather.SiteFilters;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Adds a "Local weather" section to Landing Tile Filter. It has no list of filters to extend, so the choices travel
/// with its criteria objects, which it copies for every search and preset. Weather is a strict yes or no, also when
/// it looks for the closest matches.
/// </summary>
internal static class LandingTileFilter
{
    private const string Name = "Landing Tile Filter", HarmonyId = "iamkifojp.localweather.landingtilefilter";

    private sealed class Choice
    {
        internal readonly List<string> Include = [], Exclude = [];
        internal bool Any => Include.Count > 0 || Exclude.Count > 0;
        internal bool Same(Choice other) => Include.ToHashSet().SetEquals(other.Include) && Exclude.ToHashSet().SetEquals(other.Exclude);
    }

    private sealed record Wanted(WeatherTraits Include, WeatherTraits Exclude);

    private static readonly ConditionalWeakTable<object, Choice> Choices = new();
    private static readonly ConditionalWeakTable<object, Wanted> Searches = new();
    private static FieldInfo criteria = null!, searched = null!;
    private static FastInvokeHandler drawGroup = null!;
    private static Func<bool> canEdit = null!;
    private static Action clearResults = null!, refreshPanel = null!;
    private static bool failed;
    private static TileTraits.Rules used;

    internal static bool Installed { get; private set; }

    internal static void Install()
    {
        Type Find(string name) => Need(AccessTools.TypeByName("Lucius.TileFilter." + name), name);
        Type values = Find("TileFilterCriteria"), session = Find("TileFilterSession"), panel = Find("TileFilterPanelWindow");
        Type operation = Find("TileFilterSearchService+TileFilterSearchOperation");
        static MethodInfo Method(Type type, string name, params Type[] parameters) =>
            Need(AccessTools.Method(type, name, parameters), name);

        // Find everything first, so a changed version gets no half-working filter.
        criteria = Need(AccessTools.Field(session, "Criteria"), "Criteria");
        searched = Need(AccessTools.Field(session, "searchedCriteria"), "searchedCriteria");
        clearResults = Method(session, "ClearResults").CreateDelegate<Action>();
        canEdit = Need(AccessTools.PropertyGetter(panel, "CanEditFilters"), "CanEditFilters").CreateDelegate<Func<bool>>();
        // The open panel keeps its own copy of the results and can still highlight them on the map.
        var openPanel = Need(AccessTools.PropertyGetter(panel, "Instance"), "Instance").CreateDelegate<Func<object?>>();
        var redraw = HarmonyLib.MethodInvoker.GetHandler(Method(panel, "RefreshCurrentResults"));
        refreshPanel = () =>
        {
            if (openPanel() is { } open) redraw(open);
        };
        drawGroup = HarmonyLib.MethodInvoker.GetHandler(Method(panel, "DrawDefGroup", typeof(Rect), typeof(float).MakeByRefType(),
            typeof(string), typeof(List<string>), typeof(List<string>), typeof(Action<List<string>, string>), typeof(Func<string, string>)));
        (MethodBase Target, string Patch, bool Before)[] patches =
        [
            (Method(values, "CopyFrom", values), nameof(Copied), false),
            (Method(values, "Clear"), nameof(Cleared), false),
            (Method(values, "ExposeData"), nameof(Exposed), false),
            (Method(session, "MatchesCurrentCriteria"), nameof(StillCurrent), false),
            (Need(AccessTools.Constructor(operation, [values, typeof(bool)]), "TileFilterSearchOperation"), nameof(SearchStarted), false),
            (Method(operation, "ProcessTile", typeof(int)), nameof(Allows), true),
            (Method(panel, "DrawFeatureGroups", typeof(Rect), typeof(float).MakeByRefType()), nameof(Draw), false),
        ];

        var harmony = new Harmony(HarmonyId);
        try
        {
            foreach (var (target, name, before) in patches)
            {
                var patch = new HarmonyMethod(typeof(LandingTileFilter), name);
                harmony.Patch(target, prefix: before ? patch : null, postfix: before ? null : patch);
            }
            ReadPresets(Find("TileFilterMod"), Find("TileFilterSettings"));
        }
        catch
        {
            harmony.UnpatchAll(HarmonyId);
            throw;
        }
        Installed = true;
    }

    /// <summary>
    /// The presets were loaded before the patches, so their weather choices were skipped, and the next save would
    /// lose them. Read the file again. Nothing has changed the presets since.
    /// </summary>
    private static void ReadPresets(Type modType, Type settingsType)
    {
        var mod = (Mod)Need(AccessTools.Field(modType, "Instance")?.GetValue(null), "Instance");
        object settings = Need(AccessTools.Field(modType, "Settings")?.GetValue(null), "Settings");
        FieldInfo presets = Need(AccessTools.Field(settingsType, "Presets"), "Presets");
        var loaded = (IList)presets.GetValue(settings)!;
        if (loaded.Count == 0) return;
        object again = Need(AccessTools.Method(typeof(LoadedModManager), nameof(LoadedModManager.ReadModSettings)), "ReadModSettings")
            .MakeGenericMethod(settingsType).Invoke(null, [mod.Content.FolderName, modType.Name])!;
        if (presets.GetValue(again) is IList list && list.Count == loaded.Count)
            presets.SetValue(settings, list);
    }

    private static void Copied(object __instance, object other)
    {
        if (ReferenceEquals(__instance, other)) return;
        Cleared(__instance);
        if (!Choices.TryGetValue(other, out var from) || !from.Any) return;
        var to = Choices.GetOrCreateValue(__instance);
        to.Include.AddRange(from.Include);
        to.Exclude.AddRange(from.Exclude);
    }

    // Empty the lists rather than replace them: an open menu still adds to them.
    private static void Cleared(object __instance)
    {
        if (!Choices.TryGetValue(__instance, out var choice)) return;
        choice.Include.Clear();
        choice.Exclude.Clear();
    }

    // Landing Tile Filter ignores these two values if Local Weather is removed.
    private static void Exposed(object __instance)
    {
        if (Scribe.mode is not (LoadSaveMode.Saving or LoadSaveMode.LoadingVars)) return;
        Choices.TryGetValue(__instance, out var choice);
        string? include = Join(choice?.Include), exclude = Join(choice?.Exclude);
        Scribe_Values.Look(ref include, "localWeatherInclude");
        Scribe_Values.Look(ref exclude, "localWeatherExclude");
        if (Scribe.mode == LoadSaveMode.Saving) return;
        Choices.Remove(__instance);
        if (include == null && exclude == null) return;
        choice = Choices.GetOrCreateValue(__instance);
        choice.Include.AddRange(Split(include));
        choice.Exclude.AddRange(Split(exclude));

        static string? Join(List<string>? keys) => keys is { Count: > 0 } ? string.Join(",", keys) : null;
        static IEnumerable<string> Split(string? keys) => (keys ?? "").Split(',').Where(k => Array.Exists(TileTraits.Options, o => o.Key == k)).Distinct();
    }

    /// <summary>Finding more results needs the same choices as the search that found the first ones.</summary>
    private static void StillCurrent(ref bool __result)
    {
        if (__result) __result = Of(searched.GetValue(null)).Same(Of(criteria.GetValue(null)));
    }

    private static Choice Of(object? values) =>
        values != null && Choices.TryGetValue(values, out var choice) ? choice : new Choice();

    private static void SearchStarted(object __instance, object criteria)
    {
        if (failed || !Choices.TryGetValue(criteria, out var choice) || !choice.Any) return;
        // Also when the weather is hidden. These results ignore the choices, so they must go when it comes back.
        used = TileTraits.Rules.Now;
        if (!TileTraits.Available) return;
        Searches.Add(__instance, new(Flags(choice.Include), Flags(choice.Exclude)));

        static WeatherTraits Flags(List<string> keys) => TileTraits.Options.Where(o => keys.Contains(o.Key) && TileTraits.Answers(o.Trait))
            .Aggregate(WeatherTraits.None, static (all, o) => all | o.Trait);
    }

    /// <summary>Both kinds of search handle each tile here, so one rule covers them. Skips a tile with the wrong weather.</summary>
    private static bool Allows(object __instance, int id)
    {
        if (failed || !Searches.TryGetValue(__instance, out var wanted)) return true;
        try
        {
            var traits = TileTraits.Read(new PlanetTile(id));
            return (traits & wanted.Include) == wanted.Include && (traits & wanted.Exclude) == 0;
        }
        catch (Exception exception)
        {
            failed = true;
            Report(Name, exception);
            return true;
        }
    }

    /// <summary>Adds our section below its last one, drawn by its own method so it looks and locks like the rest.</summary>
    private static void Draw(object __instance, Rect view, ref float y)
    {
        if (failed || !TileTraits.Available || criteria.GetValue(null) is not { } current) return;
        var choice = Choices.GetOrCreateValue(current);
        object[] arguments = [view, y, "LocalWeather_FilterTitle".Translate().ToString(), choice.Include, choice.Exclude,
            (Action<List<string>, string>)((target, _) => OpenMenu(choice, target)), (Func<string, string>)Label];
        drawGroup(__instance, arguments);
        y = (float)arguments[1];
    }

    private static string Label(string key) =>
        Array.Find(TileTraits.Options, o => o.Key == key) is not { Label: { } label } option ? key :
            TileTraits.Answers(option.Trait) ? label.Translate().ToString() : "LocalWeather_FilterNotUsed".Translate(label.Translate()).ToString();

    private static void OpenMenu(Choice choice, List<string> target)
    {
        List<FloatMenuOption> menu = [];
        var found = TileTraits.OnPlanet();
        foreach (var option in TileTraits.Options)
        {
            if ((found & option.Trait) == 0 || choice.Include.Contains(option.Key) || choice.Exclude.Contains(option.Key)) continue;
            menu.Add(new FloatMenuOption(option.Label.Translate(), () =>
            {
                // A search can start while the menu is open.
                if (canEdit() && !choice.Include.Contains(option.Key) && !choice.Exclude.Contains(option.Key)) target.Add(option.Key);
            }) { tooltip = new TipSignal(option.Tip.Translate()) });
        }
        if (menu.Count == 0) menu.Add(new FloatMenuOption("NoneBrackets".Translate(), null));
        Find.WindowStack.Add(new FloatMenu(menu) { vanishIfMouseDistant = false });
    }

    /// <summary>Old results no longer fit. Leaves searches without weather alone.</summary>
    internal static void Refresh()
    {
        if (used != TileTraits.Rules.Now && Of(searched.GetValue(null)).Any)
        {
            clearResults();
            refreshPanel();
        }
    }
}
