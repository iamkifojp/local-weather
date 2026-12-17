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
        float? previousWind = TileWindFactor.Override;
        // Every settings field, so the regional wind checks below leave the profile as it was.
        var settingsFields = typeof(LocalWeatherSettings).GetFields(System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly);
        var settingsBefore = settingsFields.Select(f => (f, f.GetValue(Settings))).ToArray();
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
            // 10f-1 integration: with no test override the tab follows the saved choice, as this profile has it.
            TileWindFactor.ClearOverride();
            float saved = Settings.EffectiveWindStrength;
            var asFound = WindTab.Read(siteControl);
            Log.Message($"[Local Weather test] Weather tab with saved settings: regional wind {Settings.RegionalWind}, " +
                $"preset {Settings.Preset}, strength {asFound.Strength}.");
            ctx.Assert(asFound.Strength == saved && asFound.Describe().Contains("adjustment off") == (saved == 0f),
                $"The tab should follow the saved setting: {asFound.Strength} vs {saved}.");
            Settings.RegionalWind = false;
            Settings.ApplyPreset(WeatherPreset.Extreme);
            ctx.Assert(WindTab.Read(siteControl) is { Strength: 0f } off && off.Describe().Contains("adjustment off"),
                "Opted out, even Extreme should show regional wind off.");
            Settings.RegionalWind = true;
            Settings.ApplyPreset(WeatherPreset.Balanced);
            ctx.Assert(WindTab.Read(siteControl) is { Strength: 0.10f } on && on.Describe().Contains("Base speed"),
                "Opted in at Balanced, the tab should use 10%.");
            Settings.ApplyPreset(WeatherPreset.ApiOnly);
            ctx.Assert(WindTab.Read(siteControl).Strength == 0f, "API only should show regional wind off.");
            foreach (var (field, value) in settingsBefore)
                field.SetValue(Settings, value);

            TileWindFactor.Strength = 0f;
            ctx.Assert(WindTab.Read(siteControl).Describe().Contains("adjustment off"), "Wind disabled");
            TileWindFactor.Strength = 0.10f;
            var coast = Find.WorldGrid.Surface.Tiles.First(t => !t.WaterCovered &&
                TileWindFactor.TryGetScores(t.tile, out var scores) && scores.Exposure > 0f);
            ctx.Assert(WindTab.Read(coast.tile).Describe().Contains("Open water upwind"), "Coastal wind boost");
            var colony = WindTab.Read(siteControl);
            var other = WindTab.Read(siteMonsoon);
            ctx.Assert(other.Live == null && other.Strength == 0.10f && other.Scores != null &&
                other.Describe().Contains("Prevailing wind from") && other.Describe().Contains("Base speed"),
                $"Expected regional preview without a map: {other.Describe()}");
            if (Current.ProgramState == ProgramState.Playing)
            {
                var map = Find.Maps.Single(m => m.Tile == siteControl);
                ctx.Assert(colony.Live == System.MathF.Round(map.windManager.WindSpeed, 2) &&
                    colony.Describe().Contains("game units") &&
                    colony.Today == TileWindFactor.ForMap(map, GenTicks.TicksAbs, 0.10f),
                    $"Expected live speed and hook factor: {colony}");
            }
            else
                ctx.Assert(colony.Live == null && colony.Today == null, "Observed wind before landing");
            ctx.Assert(WindTab.Read(PlanetTile.Invalid).Scores == null, "Invalid tile has wind data");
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
            foreach (var (field, value) in settingsBefore)
                field.SetValue(Settings, value);
            TileWindFactor.Override = previousWind;
            Prefs.TemperatureMode = units;
            Settings.DailyTemperature = true;
            Prefs.UIScale = original;
        }
    }
}
