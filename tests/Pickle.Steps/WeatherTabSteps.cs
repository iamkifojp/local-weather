using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using RimWorks.Pickle.Vanilla;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class LandingAndWeatherSteps
{
    [Then("I can compare the weather at two sites", TimeoutSeconds = 90)]
    public static async Task CompareWeather(PickleContext ctx)
    {
        var ui = new UiSteps();
        float original = Prefs.UIScale;
        var units = Prefs.TemperatureMode;
        var pane = Find.WorldInterface.inspectPane;
        string stage = Current.ProgramState.ToString();
        var height = AccessTools.Field(typeof(WeatherTab), "height");
        var comparing = AccessTools.Property(typeof(WeatherTab), "Comparing");
        try
        {
            await OpenWorldTerrainTab(ctx, siteMonsoon, 1f);
            var tab = pane.CurTabs.OfType<WeatherTab>().Single();
            ctx.Require(tab.IsVisible && pane.OpenTabType == typeof(WITab_Terrain), "Weather beside Terrain");
            Prefs.TemperatureMode = TemperatureDisplayMode.Celsius;
            var warm = new Climograph(siteControl, TileRain.ForTile(siteControl));
            var cold = new Climograph(freezingMonsoonTile, null);
            var shared = warm.SharedScale(cold);
            ctx.Assert(shared == cold.SharedScale(warm) && shared.Low < 0, "Common freezing scale");
            Settings.DailyTemperature = false;
            var baseline = new Climograph(siteControl, null);
            Settings.DailyTemperature = true;
            for (int q = 0; q < 4; q++)
            {
                var (day, night, rain) = warm.Values(q);
                var normal = baseline.Values(q);
                ctx.Assert(day > normal.Day && night < normal.Night && day < shared.Low + 4 * shared.Step &&
                    cold.Values(q).Night >= shared.Low, $"Day/night range {q}: {day}, {night}");
                ctx.Assert(rain == TileRain.ForTile(siteControl)?.Local[q].TypicalRain && cold.Values(q).Rain == null,
                    "Keep missing rain separate from zero");
            }
            tab.Open();
            await ctx.WaitUntil(() => (float)height.GetValue(tab)! > 0, 5f);
            await ui.TakeScreenshot(ctx, $"weather-{stage}");
            tab.TogglePin();
            foreach (int scale in new[] { 100, 125, 150 })
            {
                await ui.InterfaceScaleIs(ctx, scale);
                Prefs.TemperatureMode = scale == 125 ? TemperatureDisplayMode.Fahrenheit : TemperatureDisplayMode.Celsius;
                Find.WorldSelector.SelectedTile = scale == 100 ? siteControl : freezingMonsoonTile;
                await ctx.WaitFrames(6);
                ctx.Assert(pane.OpenTabType == typeof(WeatherTab) && (bool)comparing.GetValue(tab)!,
                    $"Lost comparison at {scale}%");
                await ui.TakeScreenshot(ctx, $"compare-{stage}-{scale}");
            }
            tab.TogglePin();
            ctx.Assert(!(bool)comparing.GetValue(tab)!, "Unpin failed");
            Settings.ShowWeatherPreview = false;
            ctx.Assert(!tab.IsVisible, "Preview disabled");
            Settings.ShowWeatherPreview = true;
            Find.WorldSelector.SelectedTile = Find.WorldGrid.Surface.Tiles.First(t => t.WaterCovered).tile;
            ctx.Assert(!tab.IsVisible, "Water");
        }
        finally
        {
            Settings.ShowWeatherPreview = true;
            Prefs.TemperatureMode = units;
            Settings.DailyTemperature = true;
            Prefs.UIScale = original;
        }
    }
}
