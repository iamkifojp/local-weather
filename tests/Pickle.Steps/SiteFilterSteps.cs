using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using RimWorks.Pickle.Vanilla;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>
/// Rim Embark and Landing Tile Filter in the running game. Everything goes through reflection, so the steps still load
/// without either mod. The profile starts with one saved Landing Tile Filter preset that asks for typhoons.
/// </summary>
public static partial class LandingAndWeatherSteps
{
    private const string FilterKey = "LocalWeather";
    private const string FilterPreset = "weather check";

    private static Type EmbarkType(string name) => AccessTools.TypeByName("RimEmbark." + name) ?? throw new TypeLoadException(name);
    private static Type LuciusType(string name) => AccessTools.TypeByName("Lucius.TileFilter." + name) ?? throw new TypeLoadException(name);
    private static object? GetStatic(Type type, string name) =>
        AccessTools.Field(type, name) is { } field ? field.GetValue(null) : AccessTools.PropertyGetter(type, name).Invoke(null, null);
    private static object? Get(object target, string name) =>
        AccessTools.Field(target.GetType(), name) is { } field ? field.GetValue(target)
            : AccessTools.PropertyGetter(target.GetType(), name).Invoke(target, null);
    private static object? Run(Type type, string name, object? target = null, params object?[] arguments) =>
        AccessTools.GetDeclaredMethods(type).First(m => m.Name == name && m.GetParameters().Length == arguments.Length)
            .Invoke(target, arguments);

    private static object? EmbarkCache => GetStatic(EmbarkType("EmbarkSearch"), "Cache");
    private static object EmbarkFilterNow => GetStatic(EmbarkType("EmbarkSearch"), "Filter")!;
    private static bool EmbarkReady => EmbarkCache is { } cache && (bool)Get(cache, "Done")! &&
        (bool)GetStatic(EmbarkType("EmbarkSearch"), "HasResults")!;
    private static Window? EmbarkWindow => Find.WindowStack.Windows.FirstOrDefault(w => w.GetType() == EmbarkType("Window_EmbarkFilters"));
    private static object TileCriteria => GetStatic(LuciusType("TileFilterSession"), "Criteria")!;

    private static float sectionEnd;
    private static void SeeSectionEnd(float y) => sectionEnd = y;

    private static void ForgetTraits() => AccessTools.Field(typeof(TileTraits), "table").SetValue(null, null);

    private static void SaveWeatherSettings() => LoadedModManager.GetMod<LocalWeatherMod>().WriteSettings();

    /// <summary>The site's choices as the Weather tab and Terrain line words them, read without the filter code.</summary>
    private static WeatherTraits FromPlayerText(PlanetTile tile)
    {
        var traits = WeatherTraits.None;
        string storms = new StormPreview(tile).ClimateText;
        void Says(WeatherTraits trait, params string[] keys)
        {
            if (keys.Any(k => storms.Contains(k.Translate().ToString()))) traits |= trait;
        }
        Says(WeatherTraits.Thunder, "LocalWeather_ThunderYear", "LocalWeather_ThunderWarm");
        Says(WeatherTraits.Squall, "LocalWeather_SummerSqualls");
        Says(WeatherTraits.Monsoon, "LocalWeather_MonsoonSeason");
        Says(WeatherTraits.LongRain, "LocalWeather_MarineFronts", "LocalWeather_LandFronts");
        Says(WeatherTraits.SnowShowers, "LocalWeather_SnowCoast");
        Says(WeatherTraits.HeavySnow, "LocalWeather_InlandSnow", "LocalWeather_InlandBlizzard");
        Says(WeatherTraits.Blizzard, "LocalWeather_InlandBlizzard");
        Says(WeatherTraits.Dust, "LocalWeather_DesertWind");
        Says(WeatherTraits.DryLightning, "LocalWeather_LightningFires");
        Says(WeatherTraits.ClearSpells, "LocalWeather_ClearSpells");
        Says(WeatherTraits.Typhoons, "LocalWeather_WarmSeas");
        Says(WeatherTraits.RareTyphoons, "LocalWeather_RareTyphoons");
        return traits;
    }

    private const WeatherTraits StormTraits = WeatherTraits.Thunder | WeatherTraits.Squall | WeatherTraits.Monsoon |
        WeatherTraits.LongRain | WeatherTraits.SnowShowers | WeatherTraits.HeavySnow | WeatherTraits.Blizzard | WeatherTraits.Dust |
        WeatherTraits.DryLightning | WeatherTraits.ClearSpells | WeatherTraits.Typhoons | WeatherTraits.RareTyphoons;

    [Then("Rim Embark offers the local weather choices and finds the right sites", TimeoutSeconds = 240)]
    public static async Task CheckRimEmbark(PickleContext ctx)
    {
        var ui = new UiSteps();
        ctx.Require(RimEmbarkFilter.Installed && LandingTileFilter.Installed, "Both adapters should be installed");
        // Players get storms from the settings. The scan that began under the test switches starts again.
        StormSwitches.TestsDecide = false;
        SaveWeatherSettings();
        Log.Message($"[Site filters] rules {TileTraits.Rules.Now}");
        ctx.Require(TileTraits.Rules.Now is { On: true, Storms: true, Typhoons: true }, "The default settings should show storms");
        await ctx.WaitUntil(() => EmbarkReady, 90f);

        // Scan cost, with the game's own loop. Both runs come after the first scan, so each starts warm except for our answers.
        Type cacheType = EmbarkType("TileCache");
        var options = (IList)GetStatic(EmbarkType("Criteria"), "Options")!;
        object ours = options.Cast<object>().Single(o => (string)Get(o, "key")! == FilterKey);
        object Scan(out double milliseconds)
        {
            object cache = Activator.CreateInstance(cacheType, Find.World, Find.WorldGrid.Surface, false)!;
            var step = AccessTools.Method(cacheType, "Step").CreateDelegate<Action>(cache);
            var done = AccessTools.PropertyGetter(cacheType, "Done").CreateDelegate<Func<bool>>(cache);
            GC.Collect();
            var watch = Stopwatch.StartNew();
            while (!done()) step();
            milliseconds = watch.Elapsed.TotalMilliseconds;
            return cache;
        }
        int at = options.IndexOf(ours);
        options.RemoveAt(at);
        double without, with, again;
        try { Scan(out without); }
        finally { options.Insert(at, ours); }
        ForgetTraits();
        var calendars = AccessTools.Field(typeof(TileTyphoons), "Calendars").GetValue(null)!;
        calendars.GetType().GetMethod("Remove", [typeof(World)])!.Invoke(calendars, [Find.World]);
        object scanned = Scan(out with);
        Scan(out again);
        var tiles = (int[])Get(scanned, "tileIds")!;
        Log.Message($"[Site filters] Rim Embark scan: {Find.WorldGrid.Surface.TilesCount} tiles, {tiles.Length} sites. " +
            $"Without weather {without:F0} ms, with {with:F0} ms, again {again:F0} ms.");

        // Counts per choice, and the same answers as the player's own text at a spread of sites.
        var traits = tiles.ToDictionary(id => id, id => TileTraits.Read(new PlanetTile(id)));
        foreach (var option in TileTraits.Options)
            Log.Message($"[Site filters] {option.Key} “{option.Label.Translate()}” {traits.Values.Count(t => (t & option.Trait) != 0)}");
        int compared = 0;
        foreach (int id in tiles.Where((_, i) => i % Math.Max(1, tiles.Length / 400) == 0))
        {
            PlanetTile tile = new(id);
            ctx.Assert((traits[id] & StormTraits) == FromPlayerText(tile),
                $"Tile {id}: filter {traits[id] & StormTraits}, Weather tab {FromPlayerText(tile)}");
            bool line = TileWeatherReadout.TryFormat(tile, tile.Tile, out string text, out _);
            ctx.Assert(((traits[id] & WeatherTraits.CoastalFog) != 0) == (line && text.Contains("LocalWeather_TraitCoastalFog".Translate())),
                $"Tile {id}: fog filter {traits[id]}, Terrain line {text}");
            compared++;
        }
        Log.Message($"[Site filters] compared {compared} sites with the Weather tab text");

        Type filterType = EmbarkType("EmbarkFilter");
        void Set(string option, string state) => AccessTools.Method(filterType, "SetState", [typeof(string), EmbarkType("FilterState")])
            .Invoke(EmbarkFilterNow, [$"{FilterKey}/{option}", Enum.Parse(EmbarkType("FilterState"), state)]);
        async Task<List<int>> Found()
        {
            await ctx.WaitFrames(2);
            await ctx.WaitUntil(() => EmbarkReady && (int)GetStatic(EmbarkType("EmbarkSearch"), "computedFilterVersion")! ==
                (int)Get(EmbarkFilterNow, "Version")!, 20f);
            return ((List<int>)GetStatic(EmbarkType("EmbarkSearch"), "Matches")!).ToList();
        }
        void Expect(List<int> found, Func<WeatherTraits, bool> wanted, string what)
        {
            var right = tiles.Where(id => wanted(traits[id])).ToList();
            Log.Message($"[Site filters] Rim Embark {what}: {found.Count} sites");
            ctx.Assert(found.SequenceEqual(right), $"Rim Embark {what}: {found.Count} found, {right.Count} expected");
        }

        Run(filterType, "Reset", EmbarkFilterNow);
        var expanded = (HashSet<string>)GetStatic(EmbarkType("Window_EmbarkFilters"), "Expanded")!;
        expanded.Clear();
        expanded.Add(FilterKey);
        Set("Typhoons", "Include");
        var typhoon = await Found();
        ctx.Require(typhoon.Count > 0, "This world should have typhoon sites");
        Expect(typhoon, t => (t & WeatherTraits.Typhoons) != 0, "typhoons");
        PlanetTile site = new(typhoon[typhoon.Count / 2]);
        await OpenWorldTerrainTab(ctx, site, 1f);
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WeatherTab);
        Scroll();
        await ctx.WaitFrames(10);
        await ui.TakeScreenshot(ctx, "rim-embark-typhoons");
        Set("Monsoon", "Exclude");
        Expect(await Found(), t => (t & WeatherTraits.Typhoons) != 0 && (t & WeatherTraits.Monsoon) == 0, "typhoons without monsoon");
        Scroll();
        await ctx.WaitFrames(4);
        await ui.TakeScreenshot(ctx, "rim-embark-exclude");
        Run(filterType, "Reset", EmbarkFilterNow);

        static void Scroll() => AccessTools.Field(EmbarkWindow!.GetType(), "scrollPosition").SetValue(EmbarkWindow, new Vector2(0f, 99999f));
    }

    [Then("Landing Tile Filter offers the local weather choices and finds the right sites", TimeoutSeconds = 240)]
    public static async Task CheckLandingTileFilter(PickleContext ctx)
    {
        var ui = new UiSteps();
        Type session = LuciusType("TileFilterSession"), values = LuciusType("TileFilterCriteria");
        object settings = GetStatic(LuciusType("TileFilterMod"), "Settings")!;
        FieldInfo exact = AccessTools.Field(settings.GetType(), "ExactMatchesOnly");
        bool exactBefore = (bool)exact.GetValue(settings)!;
        List<string> Chosen(object criteria, string side) =>
            (List<string>)Get(Run(typeof(LandingTileFilter), "Of", null, criteria)!, side)!;
        void Clear() => Run(values, "Clear", TileCriteria);
        List<PlanetTile> Results() => ((IEnumerable)GetStatic(session, "Results")!).Cast<object>()
            .Select(r => (PlanetTile)Get(r, "Tile")!).ToList();
        List<PlanetTile> SearchAll(out double first, out double all)
        {
            first = 0;
            var watch = Stopwatch.StartNew();
            Run(session, "BeginSearch");
            do
            {
                while ((bool)GetStatic(session, "IsSearching")!) Run(session, "AdvanceSearch", null, 1000.0);
                if (first == 0) first = watch.Elapsed.TotalMilliseconds;
            }
            while ((bool)Run(session, "ContinueSearch")!);
            all = watch.Elapsed.TotalMilliseconds;
            return Results();
        }

        EmbarkWindow?.Close(false);
        var probe = new Harmony("localweather.tests.site-filters");
        probe.Patch(AccessTools.Method(typeof(LandingTileFilter), "Draw"), postfix: new HarmonyMethod(typeof(LandingAndWeatherSteps), nameof(SeeSectionEnd)));
        var panel = (Window)Activator.CreateInstance(LuciusType("TileFilterPanelWindow"))!;
        Find.WindowStack.Add(panel);
        try
        {
            // The preset was in the settings file before the game started.
            object preset = Run(settings.GetType(), "PresetNamed", settings, FilterPreset)!;
            ctx.Require(preset != null, "The profile should start with a saved preset");
            ctx.Assert(Chosen(Get(preset!, "Criteria")!, "Include").SequenceEqual(["Typhoons"]), "A preset saved earlier should keep its weather");

            // The section and its menu, used the way a player would.
            // The panel's page is far longer than its content, so stop where our section ends.
            void Scroll() => AccessTools.Field(panel.GetType(), "filterScroll").SetValue(panel, new Vector2(0f, Mathf.Max(0f, sectionEnd - 500f)));
            await ctx.WaitFrames(5);
            Scroll();
            await ctx.WaitFrames(5);
            await ui.TakeScreenshot(ctx, "tile-filter-bottom");
            object choice = Run(typeof(LandingTileFilter), "Of", null, TileCriteria)!;
            void Pick(string side, string label)
            {
                Run(typeof(LandingTileFilter), "OpenMenu", null, choice, Get(choice, side));
                var menu = Find.WindowStack.WindowOfType<FloatMenu>();
                var option = ((List<FloatMenuOption>)Get(menu, "options")!).Single(o => o.Label == label.Translate());
                option.action();
                menu.Close(false);
            }
            Run(typeof(LandingTileFilter), "OpenMenu", null, choice, Get(choice, "Include"));
            await ctx.WaitFrames(5);
            await ui.TakeScreenshot(ctx, "tile-filter-menu");
            Find.WindowStack.WindowOfType<FloatMenu>()?.Close(false);

            // No weather first, then each search against the unfiltered list.
            exact.SetValue(settings, true);
            var everything = SearchAll(out double firstPlain, out double allPlain);
            // A menu left open while the choices are cleared must still work.
            Run(typeof(LandingTileFilter), "OpenMenu", null, choice, Get(choice, "Include"));
            var early = Find.WindowStack.WindowOfType<FloatMenu>();
            Clear();
            ((List<FloatMenuOption>)Get(early, "options")!).Single(o => o.Label == "LocalWeather_PanelTyphoons".Translate()).action();
            early.Close(false);
            Pick("Exclude", "LocalWeather_PanelMonsoon");
            ctx.Assert(Chosen(TileCriteria, "Include").SequenceEqual(["Typhoons"]) && Chosen(TileCriteria, "Exclude").SequenceEqual(["Monsoon"]),
                "The menu should set both lists");
            ForgetTraits();
            var found = SearchAll(out double firstWeather, out double allWeather);
            static bool Right(PlanetTile t) => (TileTraits.Read(t) & (WeatherTraits.Typhoons | WeatherTraits.Monsoon)) == WeatherTraits.Typhoons;
            Log.Message($"[Site filters] Landing Tile Filter: {everything.Count} sites in {allPlain:F0} ms, first page {firstPlain:F0} ms. " +
                $"Typhoons without monsoon: {found.Count} in {allWeather:F0} ms, first page {firstWeather:F0} ms.");
            ctx.Assert(found.Count > 0 && found.SequenceEqual(everything.Where(Right)), $"Exact search: {found.Count} found, {everything.Count(Right)} expected");

            // Changing the weather must stop “find more” from adding to the old results.
            Run(session, "BeginSearch");
            ctx.Assert((bool)Run(session, "MatchesCurrentCriteria")!, "The same choices should still be current");
            Pick("Include", "LocalWeather_PanelThunder");
            ctx.Assert(!Chosen(TileCriteria, "Include").Contains("Thunder"), "Choices should be locked during a search");
            while ((bool)GetStatic(session, "IsSearching")!) Run(session, "AdvanceSearch", null, 1000.0);
            Pick("Include", "LocalWeather_PanelThunder");
            ctx.Assert(!(bool)Run(session, "MatchesCurrentCriteria")!, "New weather should need a new search");
            Chosen(TileCriteria, "Include").Remove("Thunder");

            // The real window's own search, for the picture.
            Run(session, "BeginSearch");
            var watch = Stopwatch.StartNew();
            await ctx.WaitUntil(() => !(bool)GetStatic(session, "IsSearching")!, 60f);
            Log.Message($"[Site filters] Landing Tile Filter window search took {watch.ElapsedMilliseconds} ms");
            Scroll();
            await ctx.WaitFrames(10);
            await ui.TakeScreenshot(ctx, "tile-filter-results");

            // Closest matches: an impossible mix of ordinary filters still never relaxes the weather.
            exact.SetValue(settings, false);
            ((List<string>)Get(TileCriteria, "IncludeHillinessNames")!).Add("Flat");
            ((List<string>)Get(TileCriteria, "IncludeStoneDefNames")!).AddRange(["Granite", "Marble", "Slate", "Limestone", "Sandstone"]);
            Run(session, "BeginSearch");
            while ((bool)GetStatic(session, "IsSearching")!) Run(session, "AdvanceSearch", null, 1000.0);
            var close = Results();
            ctx.Assert((bool)GetStatic(session, "ShowingClosestMatches")! && close.Count > 0 && close.All(Right),
                $"Closest matches must keep the weather: {close.Count(Right)} of {close.Count}");
            Log.Message($"[Site filters] closest matches: {close.Count}, all with the chosen weather");

            // Save a preset, clear, and load it.
            Run(settings.GetType(), "SaveOrUpdatePreset", settings, "second", TileCriteria);
            Clear();
            ctx.Assert(Chosen(TileCriteria, "Include").Count == 0, "Clear should remove the weather");
            Run(values, "CopyFrom", TileCriteria, Get(Run(settings.GetType(), "PresetNamed", settings, "second")!, "Criteria"));
            ctx.Assert(Chosen(TileCriteria, "Include").SequenceEqual(["Typhoons"]) && Chosen(TileCriteria, "Exclude").SequenceEqual(["Monsoon"]),
                "Loading a preset should bring the weather back");
            Run(settings.GetType(), "DeletePreset", settings, "second");
        }
        finally
        {
            probe.UnpatchAll(probe.Id);
            exact.SetValue(settings, exactBefore);
            Run(session, "ClearResults");
        }
    }

    [Then("changing the weather settings refreshes both open filters", TimeoutSeconds = 200)]
    public static async Task CheckFilterRefresh(PickleContext ctx)
    {
        Type session = LuciusType("TileFilterSession");
        bool typhoons = Settings.Typhoons, preview = Settings.ShowWeatherPreview;
        List<string> Offered() => ((IEnumerable)Get(EmbarkCache!, "options")!).Cast<object>()
            .Where(o => (string)Get(Get(o, "criterion")!, "key")! == FilterKey).SelectMany(o => (List<string>)Get(o, "keys")!).ToList();
        bool Searched() => (bool)GetStatic(session, "HasSearched")!;
        void Search()
        {
            Run(session, "BeginSearch");
            while ((bool)GetStatic(session, "IsSearching")!) Run(session, "AdvanceSearch", null, 1000.0);
        }
        Window panel = Find.WindowStack.Windows.Single(w => w.GetType() == LuciusType("TileFilterPanelWindow"));
        int Shown() => ((ICollection)Get(panel, "displayResults")!).Count;
        object choice = Run(typeof(LandingTileFilter), "Of", null, TileCriteria)!;
        List<string> Menu()
        {
            Run(typeof(LandingTileFilter), "OpenMenu", null, choice, Get(choice, "Include"));
            var menu = Find.WindowStack.WindowOfType<FloatMenu>();
            var labels = ((List<FloatMenuOption>)Get(menu, "options")!).Select(o => o.Label).ToList();
            menu.Close(false);
            return labels;
        }
        string typhoonLabel = "LocalWeather_FilterRareTyphoons".Translate(), rainLabel = "LocalWeather_PanelLongRain".Translate();
        async Task Rescan(object before)
        {
            await ctx.WaitUntil(() => EmbarkCache is { } now && !ReferenceEquals(now, before) && (bool)Get(now, "Done")!, 90f);
            ctx.Assert(EmbarkWindow != null, "Rim Embark's window should open again");
        }
        try
        {
            await ctx.WaitUntil(() => EmbarkReady, 60f);
            ctx.Require(Offered().Contains("Typhoons"), "Typhoons should be offered first");
            Run(LuciusType("TileFilterCriteria"), "Clear", TileCriteria);
            ((List<string>)Get(choice, "Include")!).Add("Typhoons");
            ForgetTraits();
            var timer = Stopwatch.StartNew();
            var labels = Menu();
            Log.Message($"[Site filters] first weather menu took {timer.ElapsedMilliseconds} ms");
            ctx.Require(labels.Contains(typhoonLabel) && labels.Contains(rainLabel), "Both choices should be in the menu first");
            Search();
            Run(panel.GetType(), "RefreshCurrentResults", panel);
            ctx.Require(Searched() && Shown() > 0, "Landing Tile Filter needs old results");

            object same = EmbarkCache!;
            SaveWeatherSettings();
            await ctx.WaitFrames(5);
            ctx.Assert(ReferenceEquals(EmbarkCache, same) && Searched(), "Saving without a change should keep both results");

            Settings.Typhoons = false;
            SaveWeatherSettings();
            ctx.Assert(!Searched() && Shown() == 0, "Landing Tile Filter's old results should go, from the open panel too");
            labels = Menu();
            ctx.Assert(!labels.Contains(typhoonLabel) && labels.Contains(rainLabel), "Switched-off weather should leave the menu");
            var watch = Stopwatch.StartNew();
            await Rescan(same);
            Log.Message($"[Site filters] Rim Embark's window scanned again in {watch.ElapsedMilliseconds} ms");
            ctx.Assert(!Offered().Contains("Typhoons") && Offered().Contains("Monsoon"), "Only typhoons should go: " + string.Join(", ", Offered()));

            object withStorms = EmbarkCache!;
            Settings.ShowWeatherPreview = false;
            SaveWeatherSettings();
            await Rescan(withStorms);
            ctx.Assert(Offered().Count == 0, "A hidden preview should hide the choices");
            await ctx.WaitFrames(5);
            await new UiSteps().TakeScreenshot(ctx, "preview-off");
            Search();
            ctx.Require(Searched(), "A search should work with the weather hidden");
        }
        finally
        {
            object last = EmbarkCache!;
            Settings.Typhoons = typhoons;
            Settings.ShowWeatherPreview = preview;
            SaveWeatherSettings();
            await Rescan(last);
        }
        ctx.Assert(Offered().Contains("Typhoons"), "The choices should come back");
        ctx.Assert(!Searched(), "Results that ignored the weather choices should go when it comes back");
        Run(LuciusType("TileFilterCriteria"), "Clear", TileCriteria);
    }
}
