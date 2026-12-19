using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather.Tests;

public static partial class StormScheduleSteps
{
    [Then("the Weather tab follows the local clock, interruptions and pinned temperature units", TimeoutSeconds = 180)]
    public static async Task CheckWeatherOutlook(PickleContext ctx)
    {
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        NoIncidents();
        var map = MapAt(Coast);
        var tile = map.Tile;
        var preview = new StormPreview(tile);
        string blocked = "LocalWeather_StormBlocked".Translate().Resolve();
        string outer = "LocalWeather_PassageOuter".Translate().Resolve();
        var pass = TileTyphoons.Between(tile, First, Last).First();
        SetAbs(pass.Arrival - 3);
        Ordinary(map, "Clear", 5000);
        FireDanger(map.fireWatcher) = 0;
        RainLock(map.weatherDecider) = GenTicks.TicksGame + 40;
        Run(5);
        string interrupted = preview.Read();
        ctx.Assert(interrupted.Contains(blocked) && !interrupted.Contains(outer), $"Rain lock: {interrupted}");
        Run(50);
        string resumed = preview.Read();
        ctx.Assert(resumed.Contains(outer) && !resumed.Contains(blocked), $"After clearance: {resumed}");
        SetAbs(pass.Departure);
        ctx.Assert(!preview.Read().Contains(outer), "Expired passage");
        Choices.Typhoons = false;
        ctx.Assert(!preview.Matches && !new StormPreview(tile).ClimateText.Contains("LocalWeather_WarmSeas".Translate().Resolve()),
            "Switched-off typhoon guidance");
        Choices.Typhoons = true;

        // Use a real winning thunderstorm. Move the clock across local midnight without advancing play.
        var colony = Find.Maps.Single(m => m.Tile.tileId == StormFixtureBaseline.DevSites[0].TileId);
        var site = colony.Tile;
        var forecast = new StormPreview(site);
        ScheduledWeather.TryPlan(site, First, First + TyphoonSchedule.Year, out var plan);
        var e = plan.First(p => p.Type == StormType.Thunder && At(plan, p.Start)?.Episode == p.Id);
        long offset = GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(site).x);
        long midnight = FloorDiv(e.Start + offset, Day) * Day - offset;
        string part = new[] { "BeforeDawn", "Morning", "Afternoon", "Evening" }[(e.Start - midnight) / (6 * Hour)];
        int letters = Find.Archive.ArchivablesListForReading.OfType<Letter>().Count();
        SetAbs(midnight - 1);
        string tomorrow = forecast.Read();
        SetAbs(midnight);
        string today = forecast.Read();
        ctx.Assert(tomorrow.Contains(("LocalWeather_Tomorrow" + part).Translate().Resolve()) &&
            today.Contains(("LocalWeather_Today" + part).Translate().Resolve()), $"Midnight: {tomorrow} / {today}");
        var forced = new GameCondition_ForceWeather { def = new GameConditionDef { defName = "WeatherTabTest", label = "test", displayOnUI = false }, weather = Def("Fog"), Permanent = true };
        colony.gameConditionManager.RegisterCondition(forced);
        try { ctx.Assert(forecast.Read().Contains(blocked), "Forced weather"); }
        finally { colony.gameConditionManager.ActiveConditions.Remove(forced); }
        ctx.Assert(forecast.Read() == today, "Forecast did not return");
        SetAbs(e.Start);
        ctx.Assert(forecast.Read() != today, "Stale thunderstorm");
        ctx.Assert(letters == Find.Archive.ArchivablesListForReading.OfType<Letter>().Count(), "Routine letter");
        Log.Message($"[Weather review] {tomorrow} / {today} / {forecast.Read()}");
        SetAbs(pass.Warning + 1);
        var capture = new Harmony(HarmonyId + ".weatherreview");
        capture.Patch(AccessTools.Method(typeof(TickManager), nameof(TickManager.DoSingleTick)),
            prefix: new HarmonyMethod(typeof(StormScheduleSteps), nameof(FreezeSunset)));
        try { await LandingAndWeatherSteps.ReviewPinned(ctx, tile); }
        finally { capture.UnpatchAll(capture.Id); }
    }
}

public static partial class LandingAndWeatherSteps
{
    internal static async Task ReviewPinned(PickleContext ctx, PlanetTile coast)
    {
        var dir = Path.GetFullPath(".local/11i/weather");
        Directory.CreateDirectory(dir);
        var original = (Prefs.UIScale, Prefs.TemperatureMode);
        try
        {
            await OpenWorldTerrainTab(ctx, coast, 1f);
            var pane = Find.WorldInterface.inspectPane;
            var tab = pane.CurTabs.OfType<WeatherTab>().Single();
            tab.Open();
            await ctx.WaitFrames(8);
            tab.TogglePin();
            PlanetTile cold = new(StormFixtureBaseline.DevSites.Single(s => s.Code == "4b").TileId);
            Find.WorldSelector.SelectedTile = cold;
            var scroll = AccessTools.Field(typeof(WeatherTab), "scroll");
            foreach (var (scale, mode) in new[] { (1f, TemperatureDisplayMode.Celsius),
                (1.25f, TemperatureDisplayMode.Fahrenheit), (1.5f, TemperatureDisplayMode.Kelvin) })
            {
                Prefs.UIScale = scale;
                Prefs.TemperatureMode = mode;
                await ctx.WaitFrames(8);
                ctx.Require(pane.OpenTabType == typeof(WeatherTab) && (bool)AccessTools.Property(typeof(WeatherTab), "Comparing").GetValue(tab)!, $"Comparison at {scale}");
                var left = Chart("selected");
                var right = Chart("comparison");
                var axes = left.SharedScale(right);
                foreach (var chart in new[] { left, right })
                {
                    var type = typeof(Climograph);
                    var labels = (string[])AccessTools.Field(type, "temperatures").GetValue(chart)!;
                    var tips = (string[])AccessTools.Field(type, "details").GetValue(chart)!;
                    float Convert(float c) => mode == TemperatureDisplayMode.Fahrenheit ? c * 1.8f + 32f :
                        mode == TemperatureDisplayMode.Kelvin ? c + 273.15f : c;
                    string Unit(float c, string format) => Convert(c).ToString(format) + mode.ToString()[0];
                    for (int i = 0; i <= 4; i++)
                        ctx.Assert(labels[i] == Unit(axes.Low + i * axes.Step, "F0"), $"Axis {mode} {i}: {labels[i]}");
                    for (int q = 0; q < 4; q++)
                    {
                        var (day, night, _) = chart.Values(q);
                        ctx.Assert(!tips[q].Contains(Unit(day, "F1")) && !tips[q].Contains(Unit(night, "F1")), tips[q]);
                        ctx.Assert(chart.Preview.Ranges is { IsFixed: false } whiskers, "Expected non-fixed temperature ranges");
                        var r = chart.Preview.Ranges!.Value[q];
                        ctx.Assert(r.VolcanicLow is float volcanic && volcanic < r.OrdinaryLow, $"Missing volcanic winter low at {q}: {r}");
                        ctx.Assert(axes.Low <= (Climograph.ConditionalLow(r) ?? r.OrdinaryLow) &&
                            axes.Low + 4 * axes.Step >= (r.HeatHigh ?? r.OrdinaryHigh), $"Axis did not fit whiskers at {q}: {axes} / {r}");
                    }
                }
                ctx.Assert(left.Values(0).Day < right.Values(0).Day, "Selected and pinned sites reversed");
                Log.Message($"[Weather review] {scale} {mode} {axes}");
                foreach (int y in new[] { 0, 360, 570 })
                {
                    scroll.SetValue(tab, new Vector2(0, y));
                    await ctx.WaitFrames(4);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{mode}-{y}.png"));
                    await ctx.WaitFrames(5);
                }
            }
            tab.TogglePin();
            ctx.Assert(!(bool)AccessTools.Property(typeof(WeatherTab), "Comparing").GetValue(tab)!, "Clear pin");

            Climograph Chart(string field)
            {
                var site = AccessTools.Field(typeof(WeatherTab), field).GetValue(tab)!;
                return (Climograph)AccessTools.Field(site.GetType(), "Chart").GetValue(site)!;
            }
        }
        finally { (Prefs.UIScale, Prefs.TemperatureMode) = original; }
    }
}
