// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using RimWorld.Planet;
using Verse;
using static PlanetsmithLocalWeather.SiteFilters;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Adds a "Local weather" category to Rim Embark's public list of filters. Rim Embark then searches, saves and draws
/// it like its own. It reads every tile once, a few milliseconds per frame, when its window first opens.
/// </summary>
internal static class RimEmbarkFilter
{
    private const string Name = "Rim Embark";
    private static AccessTools.FieldRef<object, PlanetTile> tileOf = null!;
    private static FastInvokeHandler addOption = null!;
    private static Action clearKept = null!;
    private static MethodInfo setContext = null!;
    private static object noContext = null!;

    // Rim Embark copies the labels of the first tile that has each one. Build them once per language, not per tile.
    private static object[][] options = [];
    private static LoadedLanguage? language;
    private static TileTraits.Rules scanned;
    private static bool failed;

    internal static bool Installed { get; private set; }

    internal static void Install()
    {
        Type Find(string name) => Need(AccessTools.TypeByName("RimEmbark." + name), name);
        Type criterion = Find("OptionCriterion"), search = Find("EmbarkSearch"), context = Find("EmbarkContext");
        FieldInfo Field(string name) => Need(AccessTools.Field(criterion, name), name);

        tileOf = AccessTools.FieldRefAccess<PlanetTile>(Find("TileInfo"), "id");
        addOption = HarmonyLib.MethodInvoker.GetHandler(Need(AccessTools.Method(Find("IOptionCollector"), "Add",
            [typeof(string), typeof(string), typeof(string)]), "IOptionCollector.Add"));
        clearKept = Need(AccessTools.Method(search, "ClearKept", []), "ClearKept").CreateDelegate<Action>();
        setContext = Need(AccessTools.Method(search, "SetContext", [context]), "SetContext");
        noContext = Enum.Parse(context, "None");

        object weather = Activator.CreateInstance(criterion)!;
        Field("key").SetValue(weather, "LocalWeather");
        Field("labelKey").SetValue(weather, "LocalWeather_FilterTitle");
        Field("defaultMatchAll").SetValue(weather, true);
        Field("available").SetValue(weather, (Func<bool>)BeginScan);
        // A method taking plain objects can stand in for one taking Rim Embark's own types.
        FieldInfo collect = Field("collect");
        collect.SetValue(weather, Delegate.CreateDelegate(collect.FieldType,
            AccessTools.Method(typeof(RimEmbarkFilter), nameof(Collect))));
        ((IList)Need(AccessTools.Field(Find("Criteria"), "Options")?.GetValue(null), "Criteria.Options")).Add(weather);
        Installed = true;
    }

    /// <summary>Asked whenever Rim Embark starts to read a planet.</summary>
    private static bool BeginScan()
    {
        scanned = TileTraits.Rules.Now;
        return !failed && TileTraits.Available;
    }

    private static void Collect(object info, object collector)
    {
        if (failed) return;
        try
        {
            if (language != LanguageDatabase.activeLanguage)
            {
                options = Array.ConvertAll(TileTraits.Options, static o =>
                    new object[] { o.Key, o.Label.Translate().ToString(), o.Tip.Translate().ToString() });
                language = LanguageDatabase.activeLanguage;
            }
            WeatherTraits traits = TileTraits.Read(tileOf(info));
            for (int i = 0; i < options.Length; i++)
                if ((traits & TileTraits.Options[i].Trait) != 0) addOption(collector, options[i]);
        }
        catch (Exception exception)
        {
            // An error here would stop Rim Embark's whole search.
            failed = true;
            Report(Name, exception);
        }
    }

    /// <summary>
    /// Closing the window is Rim Embark's own way to drop a planet's data. It opens again and starts over on the next
    /// frame. Clearing the data directly would leave the open window waiting forever.
    /// </summary>
    internal static void Refresh()
    {
        if (scanned == TileTraits.Rules.Now) return;
        setContext.Invoke(null, [noContext]);
        clearKept();
    }
}
