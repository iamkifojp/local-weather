// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>6B-2: the typhoon settings from the landing screen through a change in play to a reload.</summary>
[PickleSteps]
public static class TyphoonSettings6B2Steps
{
    private const string Folder = ".local/atmosphere/6b2/look-named";
    private static readonly TyphoonDial First = new(TyphoonNumber.ThreeQuarters, TyphoonStrength.Balanced), Most = new(TyphoonNumber.Unlimited, TyphoonStrength.Unlimited);

    [Then("the typhoon settings reach the ship, the colony, the next hours and the save", TimeoutSeconds = 290)]
    public static async Task Run(PickleContext ctx)
    {
        Directory.CreateDirectory(Folder);
        var settings = LocalWeatherMod.Settings;
        static void Say(string text) => Log.Message("[6B-2] " + text);
        static AtmosphereWorld Planet() => LiveAtmosphere.Planet!;
        try
        {
            await ctx.WaitUntil(() => LandingPlanet.Ready() != null, 60f);
            AtmosphereWorld normal = LandingPlanet.Ready()!;
            ctx.Require(normal.Typhoons.Same(TyphoonHistory.Normal), "The ship does not start with normal typhoons");
            settings.NewTyphoons = First;
            await ctx.WaitUntil(() => LandingPlanet.Ready() is { } p && p.Typhoons.Now == First, 60f);
            ctx.Assert(!LandingPlanet.Ready()!.Storms(0).Select(s => s.Id).SequenceEqual(normal.Storms(0).Select(s => s.Id)), "The ship's typhoons did not change");
            PlanetTile home = Enumerable.Range(0, Find.WorldGrid.TilesCount).Select(i => new PlanetTile(i)).Where(t => TileFinder.IsValidTileForNewSettlement(t))
                .OrderBy(t => Math.Abs(Math.Abs(Find.WorldGrid.LongLatOf(t).y) - 25)).First();
            await Forecast5D5Steps.Settle(ctx, home);
            settings.NewTyphoons = TyphoonDial.Normal;
            ctx.Assert(ColonyWeather.Typhoons.Save() == First.ToString() && Planet().Typhoons.Now == First, $"The colony has {ColonyWeather.Typhoons.Save()}");

            Map map = Find.CurrentMap;
            ctx.Require(AtmosphereColonies.Controls(map, out var before), "The new weather does not run the colony");
            long now = GenTicks.TicksAbs, hour = now / 2500, year = now / GenDate.TicksPerYear * AtmosphereSystems.YearHours;
            string Hours(WeatherSource source, long from, long to)
            {
                var text = new System.Text.StringBuilder();
                for (long h = from; h < to; h++)
                    text.Append(source.BaseHour(h * 2500) with { Passage = null, RainPassage = null, Winter = null });
                return text.ToString();
            }
            string past = Hours(before!, year, hour + 1), coming = Hours(before!, hour + 1, year + 1440);

            await Open(ctx);
            await ctx.WaitUntil(() => TyphoonCount.Line(Planet(), First) != "LocalWeather_TyphoonsCounting".Translate(), 30f);
            await Shot(ctx, "1-colony");
            await ctx.Click("btn:" + "LocalWeather_ResetStorms".Translate().Resolve());
            ctx.Assert(ColonyWeather.Picked == TyphoonDial.Normal, "Reset storms left the typhoon settings");
            await Shot(ctx, "2-realistic");
            ColonyWeather.Picked = Most;
            await Shot(ctx, "3-counting");
            await ctx.WaitUntil(() => TyphoonCount.Line(Planet(), Most) != "LocalWeather_TyphoonsCounting".Translate(), 30f);
            await Shot(ctx, "4-unlimited");
            Say($"{TyphoonCount.Line(Planet(), First)} / {TyphoonCount.Line(Planet(), Most)}");
            await ctx.Click("btn:" + "LocalWeather_Version".Translate("1.1").Resolve());
            await Shot(ctx, "5-looking-at-1.1");
            ctx.Assert(ColonyWeather.Typhoons.Count == 1, "A change was applied before the window closed");
            long start = Stopwatch.GetTimestamp();
            Find.WindowStack.TryRemove(typeof(Dialog_ModSettings));
            await ctx.WaitUntil(() => LiveAtmosphere.Active && !LiveAtmosphere.Working && Planet().Typhoons.Now == Most && !LongEventHandler.AnyEventNowOrWaiting, 60f);
            string saved = ColonyWeather.Typhoons.Save()!;
            Say($"changed in {Stopwatch.GetElapsedTime(start).TotalSeconds:F1} s, work {LiveAtmosphere.Took.WorkMs:F0} ms, saved as {saved}");
            ctx.Assert(settings.NewTyphoons == TyphoonDial.Normal && saved == $"{First};{(hour + 1) * 2500}:{Most}", "The change reached new games or began at the wrong hour");
            ctx.Require(AtmosphereColonies.Controls(map, out var after), "The new weather stopped after the change");
            string next = Hours(after!, hour + 1, year + 1440);
            ctx.Assert(Hours(after!, year, hour + 1) == past, "The past changed");
            ctx.Assert(next != coming, "The coming hours did not change");

            Game previous = Current.Game;
            GameDataSaveLoader.SaveGame("LW-6B2");
            LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame("LW-6B2"), "LoadingGame", false, null);
            await ctx.WaitUntil(() => Current.Game != null && previous != Current.Game && Current.ProgramState == ProgramState.Playing &&
                !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null && LiveAtmosphere.Active, 120f);
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            ctx.Require(AtmosphereColonies.Controls(Find.CurrentMap, out var loaded), "The new weather does not run the loaded colony");
            ctx.Assert(ColonyWeather.Typhoons.Save() == saved, $"Loaded {ColonyWeather.Typhoons.Save()}");
            ctx.Assert(Hours(loaded!, year, hour + 1) == past && Hours(loaded!, hour + 1, year + 1440) == next, "Loading changed the weather");
            Say("the loaded colony has the same weather");
        }
        finally
        {
            Find.WindowStack.TryRemove(typeof(Dialog_ModSettings));
            settings.NewTyphoons = TyphoonDial.Normal;
        }
    }

    private static async Task Open(PickleContext ctx)
    {
        Find.WindowStack.Add(new Dialog_ModSettings(LoadedModManager.GetMod<LocalWeatherMod>()));
        await ctx.WaitFrames(5);
        await ctx.Click("btn:" + "LocalWeather_GroupStorms".Translate().Resolve());
    }

    private static async Task Shot(PickleContext ctx, string name)
    {
        await ctx.WaitFrames(5);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(Folder, name + ".png")));
        await ctx.WaitFrames(5);
    }
}
