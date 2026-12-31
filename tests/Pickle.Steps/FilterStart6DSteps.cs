// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld.Planet;
using RimWorks.Pickle;
using RimWorks.Pickle.Vanilla;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class LandingAndWeatherSteps
{
    /// <summary>What 6C-6 left for the game: searches begun before the planet is ready, choices saved under 1.1, and the scan time.</summary>
    [Then("site searches begun too early start over and old choices are skipped", TimeoutSeconds = 400)]
    public static async Task EarlySearches(PickleContext ctx)
    {
        ctx.Require(RimEmbarkFilter.Installed && LandingTileFilter.Installed && TileTraits.Rules.Now.Live, "Missing live adapters");
        Type session = LuciusType("TileFilterSession"), values = LuciusType("TileFilterCriteria");
        object settings = GetStatic(LuciusType("TileFilterMod"), "Settings")!;
        AccessTools.Field(settings.GetType(), "ExactMatchesOnly").SetValue(settings, true);
        bool Is(string name) => (bool)GetStatic(session, name)!;
        int[] Results() => ((IEnumerable)GetStatic(session, "Results")!).Cast<object>().Select(r => ((PlanetTile)Get(r, "Tile")!).tileId).ToArray();
        int[] Search()
        {
            Run(session, "BeginSearch");
            do
            {
                while (Is("IsSearching")) Run(session, "AdvanceSearch", null, 1000.0);
            } while ((bool)Run(session, "ContinueSearch")!);
            return Results();
        }
        void Preset(string name) => Run(values, "CopyFrom", TileCriteria,
            Get(Run(settings.GetType(), "PresetNamed", settings, name) ?? throw new InvalidOperationException($"No preset {name}"), "Criteria"));
        int EmbarkChoices() => EmbarkReady ? ((IEnumerable)Get(EmbarkCache!, "options")!).Cast<object>()
            .Where(o => (string)Get(Get(o, "criterion")!, "key")! == FilterKey).Sum(o => ((List<string>)Get(o, "keys")!).Count) : -1;
        void Say(string text) => Log.Message("[6D] " + text);

        await ctx.WaitUntil(() => EmbarkReady, 120f);
        var panel = (Window)Activator.CreateInstance(LuciusType("TileFilterPanelWindow"))!;
        Find.WindowStack.Add(panel);
        await ctx.WaitFrames(10);
        int Shown() => ((ICollection)Get(panel, "displayResults")!).Count;
        Run(values, "Clear", TileCriteria);
        int[] all = Search();

        // Both searches finish or begin while the planet is unknown, as on a landing screen that has just opened.
        LandingPlanet.Clear();
        ctx.Require(!TileTraits.Rules.Now.On, "The planet should be unknown");
        RimEmbarkFilter.Refresh();
        Preset("mixed");
        int early = Search().Length;
        Run(panel.GetType(), "RefreshCurrentResults", panel);
        ctx.Require(early == all.Length && Shown() > 0, $"The early search should leave the weather out: {early} of {all.Length}");
        bool embarkEarly = false;
        var clock = Stopwatch.StartNew();
        while (!TileTraits.Rules.Now.Live && clock.Elapsed.TotalSeconds < 60)
        {
            embarkEarly |= EmbarkCache != null && (TileTraits.Rules)AccessTools.Field(typeof(RimEmbarkFilter), "scanned").GetValue(null)! == default;
            await ctx.WaitFrames(1);
        }
        long readyMs = clock.ElapsedMilliseconds;
        clock.Restart();
        await ctx.WaitFrames(3);
        Say($"finished early: planet ready after {readyMs} ms, Rim Embark began without it {embarkEarly}; Landing Tile Filter searched={Is("HasSearched")} results={Results().Length} shown={Shown()}");
        ctx.Assert(embarkEarly && !Is("HasSearched") && Results().Length == 0 && Shown() == 0, "Results without the weather stayed");
        await ctx.WaitUntil(() => EmbarkChoices() > 0, 60f);
        Say($"Rim Embark started over with {EmbarkChoices()} weather choices, {clock.ElapsedMilliseconds} ms after the planet was ready");

        // One still running. No site has all five stones, so it has to look at every tile.
        Run(values, "Clear", TileCriteria);
        Preset("mixed");
        ((List<string>)Get(TileCriteria, "IncludeStoneDefNames")!).AddRange(["Granite", "Marble", "Slate", "Limestone", "Sandstone"]);
        LandingPlanet.Clear();
        await ctx.WaitFrames(2);
        Run(session, "BeginSearch");
        bool running = false;
        clock.Restart();
        while (!TileTraits.Rules.Now.Live && clock.Elapsed.TotalSeconds < 60)
        {
            running = Is("IsSearching");
            await ctx.WaitFrames(1);
        }
        clock.Restart();
        LandingPlanet.Ready()!.Orbital();
        double orbital = clock.Elapsed.TotalMilliseconds;
        await ctx.WaitFrames(3);
        Say($"still running {running}; afterwards searching={Is("IsSearching")} searched={Is("HasSearched")}");
        ctx.Assert(running && !Is("IsSearching") && !Is("HasSearched"), "A search without the weather went on");

        // Choices from 1.1 presets, read from the settings file at startup.
        Run(values, "Clear", TileCriteria);
        Preset("mixed");
        object choice = Run(typeof(LandingTileFilter), "Of", null, TileCriteria)!;
        ctx.Assert(((List<string>)Get(choice, "Include")!).SequenceEqual(["SnowShowers", "HeavySnow"]) &&
            ((List<string>)Get(choice, "Exclude")!).SequenceEqual(["Blizzard"]), "The preset lost a choice");
        ForgetTraits();
        clock.Restart();
        int[] mixed = Search();
        long coldSearch = clock.ElapsedMilliseconds;
        int snow = all.Count(i => (TileTraits.Read(new PlanetTile(i)) & WeatherTraits.SnowShowers) != 0);
        string label = (string)Run(typeof(LandingTileFilter), "Label", null, "HeavySnow")!, kept = (string)Run(typeof(LandingTileFilter), "Label", null, "SnowShowers")!;
        Say($"mixed preset {mixed.Length} of {all.Length}, snow {snow}; labels '{kept}' and '{label}'");
        ctx.Assert(mixed.Length == snow && snow > 0 && snow < all.Length && mixed.All(i => (TileTraits.Read(new PlanetTile(i)) & WeatherTraits.SnowShowers) != 0),
            "The choice 1.2 can answer should decide alone");
        ctx.Assert(label.Contains("1.1 only") && !kept.Contains("1.1 only"), "Wrong label");
        Run(panel.GetType(), "RefreshCurrentResults", panel);
        AccessTools.Field(panel.GetType(), "filterScroll").SetValue(panel, new Vector2(0f, 99999f));
        await ctx.WaitFrames(5);
        await new UiSteps().TakeScreenshot(ctx, "old-choices");
        Run(values, "Clear", TileCriteria);
        Preset("old");
        int old = Search().Length;
        Say($"preset with only a 1.1 choice {old} of {all.Length}");
        ctx.Assert(old == all.Length, "A choice 1.2 cannot answer emptied or narrowed the search");

        // Main-thread cost with no answers kept.
        int count = Find.WorldGrid.Surface.TilesCount;
        ForgetTraits();
        clock.Restart();
        TileTraits.OnPlanet();
        double menu = clock.Elapsed.TotalMilliseconds;
        ForgetTraits();
        clock.Restart();
        for (int i = 0; i < count; i++) TileTraits.Read(new PlanetTile(i));
        double scan = clock.Elapsed.TotalMilliseconds;
        clock.Restart();
        for (int i = 0; i < count; i++) TileTraits.Read(new PlanetTile(i));
        Say($"cost: orbital {orbital:F1} ms, first menu {menu:F0} ms, every tile {scan:F0} ms, again {clock.Elapsed.TotalMilliseconds:F0} ms, first weather search {coldSearch} ms, {count} tiles");
        panel.Close(false);
    }
}
