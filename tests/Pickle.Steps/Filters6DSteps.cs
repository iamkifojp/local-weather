// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class LandingAndWeatherSteps
{
    [Then("both site filters find the live weather choices", TimeoutSeconds = 400)]
    public static async Task LiveFilters(PickleContext ctx)
    {
        ctx.Require(RimEmbarkFilter.Installed && LandingTileFilter.Installed && TileTraits.Rules.Now.Live, "Missing live adapters");
        Type session = LuciusType("TileFilterSession"), filter = EmbarkType("EmbarkFilter"), search = EmbarkType("EmbarkSearch");
        object settings = GetStatic(LuciusType("TileFilterMod"), "Settings")!;
        AccessTools.Field(settings.GetType(), "ExactMatchesOnly").SetValue(settings, true);
        await ctx.WaitUntil(() => EmbarkReady, 120f);
        // The panel registers the actual criteria on first draw. Before then Of() returns an unattached empty choice.
        var panel = (Window)Activator.CreateInstance(LuciusType("TileFilterPanelWindow"))!;
        Find.WindowStack.Add(panel);
        await ctx.WaitFrames(10);
        int[] Landing(string? key)
        {
            Run(LuciusType("TileFilterCriteria"), "Clear", TileCriteria);
            if (key != null)
            {
                var choice = Run(typeof(LandingTileFilter), "Of", null, TileCriteria)!;
                Run(typeof(LandingTileFilter), "OpenMenu", null, choice, Get(choice, "Include"));
                var menu = Find.WindowStack.WindowOfType<FloatMenu>();
                var label = TileTraits.Options.Single(o => o.Key == key).Label.Translate();
                ((List<FloatMenuOption>)Get(menu, "options")!).Single(o => o.Label == label).action();
                menu.Close(false);
                ctx.Require(((List<string>)Get(Run(typeof(LandingTileFilter), "Of", null, TileCriteria)!, "Include")!).Contains(key), $"Missing choice {key}");
            }
            Run(session, "BeginSearch");
            do
            {
                while ((bool)GetStatic(session, "IsSearching")!) Run(session, "AdvanceSearch", null, 1000.0);
            } while ((bool)Run(session, "ContinueSearch")!);
            return ((IEnumerable)GetStatic(session, "Results")!).Cast<object>().Select(r => ((PlanetTile)Get(r, "Tile")!).tileId).ToArray();
        }
        var watch = Stopwatch.StartNew();
        int[] all = Landing(null);
        Log.Message($"[6D] surface {Find.WorldGrid.Surface.TilesCount} landing {all.Length} plain {watch.ElapsedMilliseconds} ms");
        async Task Check(WeatherTraits trait)
        {
            Run(filter, "Reset", EmbarkFilterNow);
            var clock = Stopwatch.StartNew();
            AccessTools.Method(filter, "SetState", [typeof(string), EmbarkType("FilterState")])
                .Invoke(EmbarkFilterNow, [$"{FilterKey}/{trait}", Enum.Parse(EmbarkType("FilterState"), "Include")]);
            await ctx.WaitFrames(2);
            await ctx.WaitUntil(() => EmbarkReady && (int)GetStatic(search, "computedFilterVersion")! == (int)Get(EmbarkFilterNow, "Version")!, 60f);
            var matches = ((List<int>)GetStatic(search, "Matches")!).ToArray();
            long embarkMs = clock.ElapsedMilliseconds;
            int[] tiles = (int[])Get(EmbarkCache!, "tileIds")!;
            clock.Restart();
            var found = Landing(trait.ToString());
            Log.Message($"[6D] {trait} embark {matches.Length}/{tiles.Length} {embarkMs} ms landing {found.Length}/{all.Length} {clock.ElapsedMilliseconds} ms");
            bool Has(int id) => (TileTraits.Read(new PlanetTile(id)) & trait) != 0;
            ctx.Assert(matches.Length > 0 && matches.SequenceEqual(tiles.Where(Has)), $"Rim Embark {trait}");
            ctx.Assert(found.Length > 0 && found.Order().SequenceEqual(all.Where(Has).Order()), $"Landing {trait}");
        }
        foreach (var trait in new[] { WeatherTraits.SnowShowers, WeatherTraits.WindyBelt, WeatherTraits.CalmBelt, WeatherTraits.Typhoons })
            await Check(trait);
        var previous = EmbarkCache;
        LocalWeatherMod.Settings.NewTyphoons = new(TyphoonNumber.Half, TyphoonStrength.Weak);
        SaveWeatherSettings();
        await ctx.WaitUntil(() => TileTraits.Rules.Now.Live && EmbarkReady && !ReferenceEquals(previous, EmbarkCache), 120f);
        ctx.Assert(!(bool)GetStatic(session, "HasSearched")!, "Landing kept stale results");
        await Check(WeatherTraits.Typhoons);
        LocalWeatherMod.Settings.NewTyphoons = TyphoonDial.Normal;
        SaveWeatherSettings();
    }
}
