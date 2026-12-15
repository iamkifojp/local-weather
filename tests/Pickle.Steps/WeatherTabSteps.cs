using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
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
        var pane = Find.WorldInterface.inspectPane;
        string stage = Current.ProgramState.ToString();
        var height = AccessTools.Field(typeof(WeatherTab), "height");
        var comparing = AccessTools.Property(typeof(WeatherTab), "Comparing");
        try
        {
            await OpenWorldTerrainTab(ctx, siteMonsoon, 1f);
            var tab = pane.CurTabs.OfType<WeatherTab>().Single();
            ctx.Require(tab.IsVisible && pane.OpenTabType == typeof(WITab_Terrain), "Weather beside Terrain");
            tab.Open();
            await ctx.WaitUntil(() => (float)height.GetValue(tab)! > 0, 5f);
            await ui.TakeScreenshot(ctx, $"weather-{stage}");
            tab.TogglePin();
            foreach (int scale in new[] { 100, 125, 150 })
            {
                await ui.InterfaceScaleIs(ctx, scale);
                Find.WorldSelector.SelectedTile = siteControl;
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
            Prefs.UIScale = original;
        }
    }
}
