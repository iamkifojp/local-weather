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
    private static string WindOff => "LocalWeather_WindOff".Translate().Resolve();

    // The regional part is drawn: either the sea or the land reason appears.
    private static bool HasRegional(string text) => text.Contains("LocalWeather_WindSea".Translate().Resolve()) ||
        text.Contains("LocalWeather_WindInland".Translate().Resolve());

    /// <summary>Gate D wording rules: the belt's neutral band, one figure for a weak season, and plain changes.</summary>
    private static void CheckWindWording(PickleContext ctx)
    {
        string Text(float belt, float monsoonSummer, bool seasonal, float? today = null) =>
            new WindTab(2, new RegionalWindScores(belt, 0f, 0f, monsoonSummer), 0.10f, seasonal, today, null).Describe();
        string strong = "LocalWeather_WindStrong".Translate().Resolve(), weak = "LocalWeather_WindWeak".Translate().Resolve();
        string neutral = "LocalWeather_WindNeutral".Translate().Resolve();
        ctx.Assert(Text(0.09f, 0f, false).Contains(neutral) && Text(-0.09f, 0f, false).Contains(neutral) &&
            Text(0.10f, 0f, false).Contains(strong) && Text(-0.10f, 0f, false).Contains(weak),
            "Belt scores under 0.1 either way should read as between belts.");

        // Monsoon summer 0.12 at weight 0.6 and k 0.10 gives a 0.72-point split: one figure, the 0.36% average.
        // 0.20 gives a 1.2-point split: both seasons. Neither value rounds on a tie.
        string weakMonsoon = Text(0f, 0.12f, true, 1.005f), strongMonsoon = Text(0f, 0.20f, true, 1.005f);
        ctx.Assert(weakMonsoon.Contains("LocalWeather_WindBase".Translate(WindTab.Change(1.0036f)).Resolve()) &&
            !weakMonsoon.Contains("LocalWeather_WindToday".Translate("").Resolve().Trim()),
            $"The single figure should be the year's average, without a today line: {weakMonsoon}");
        ctx.Assert(strongMonsoon.Contains("LocalWeather_WindSeason".Translate(WindTab.Change(1f), WindTab.Change(1.012f)).Resolve()) &&
            strongMonsoon.Contains("LocalWeather_WindToday".Translate(WindTab.Change(1.005f)).Resolve()),
            $"A split of one point or more should show both seasons and today: {strongMonsoon}");
        ctx.Assert(WindTab.Change(1f) == "LocalWeather_WindNormal".Translate().Resolve() &&
            WindTab.Change(1.0004f) == WindTab.Change(1f) && WindTab.Change(0.9996f) == WindTab.Change(1f) &&
            WindTab.Change(1.051f) == "LocalWeather_WindStronger".Translate("5.1").Resolve() &&
            WindTab.Change(0.96f) == "LocalWeather_WindWeaker".Translate("4").Resolve(),
            "Changes that round to zero should read as normal, others as stronger or weaker.");
        ctx.Assert(new WindTab(null, null, 0.10f, false, null, null).Describe().Contains("LocalWeather_WindUnknown".Translate().Resolve()) &&
            new WindTab(2, null, 0f, false, null, null).Describe().Contains(WindOff),
            "Unknown direction and the off message.");
    }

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
            ulong beforeRange = SettlementTimingProbe.getRandState();
            var climate = TileRain.ForTile(siteControl)!;
            ctx.Require(climate.Range.HasValue, "The warm control needs a yearly rain range.");
            var range = climate.Range.GetValueOrDefault();
            string label = "LocalWeather_AnnualRainRange".Translate(RainText.Percent(range.Low), RainText.Percent(range.High)).Resolve();
            ctx.Assert(WeatherTab.RainSummary(climate).Contains(label) &&
                !WeatherTab.RainSummary(climate with { Range = null }).Contains(label) &&
                SettlementTimingProbe.getRandState() == beforeRange, "Annual range or random state changed");
            var thaw = climate with { Local = climate.Local.Select((q, i) => i == 0 ? q with { Reliable = false } : q).ToArray() };
            ctx.Assert(RainText.Annual(thaw) == null && WeatherTab.RainSummary(thaw).Contains(label),
                "A missing seasonal average should not erase the whole-year simulation");
            Log.Message($"[Weather range] {stage} {siteControl} {label}");
            var warm = new Climograph(siteControl, climate);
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
                ctx.Assert(warm.Range(q) is { } band && band.Low < band.High && rain * 100 <= 4 * shared.RainStep &&
                    warm.SolidRain(q) == rain && cold.SolidRain(q) == null &&
                    cold.Range(q) == null, $"Rain range missing or clipped at {q}");
                ctx.Assert(rain == TileRain.ForTile(siteControl)?.Local[q].TypicalRain && cold.Values(q).Rain == null,
                    "Keep missing rain separate from zero");
            }
            CheckWindWording(ctx);
            // 10f-1 integration: with no test override the tab follows the saved choice, as this profile has it.
            TileWindFactor.ClearOverride();
            float saved = Settings.EffectiveWindStrength;
            var asFound = WindTab.Read(siteControl);
            Log.Message($"[Local Weather test] Weather tab with saved settings: regional wind {Settings.RegionalWind}, " +
                $"preset {Settings.Preset}, strength {asFound.Strength}.");
            ctx.Assert(asFound.Strength == saved && asFound.Describe().Contains(WindOff) == (saved == 0f),
                $"The tab should follow the saved setting: {asFound.Strength} vs {saved}.");
            Settings.RegionalWind = false;
            Settings.ApplyPreset(WeatherPreset.Extreme);
            ctx.Assert(WindTab.Read(siteControl) is { Strength: 0f } off && off.Describe().Contains(WindOff),
                "Opted out, even Extreme should show regional wind off.");
            Settings.RegionalWind = true;
            Settings.ApplyPreset(WeatherPreset.Balanced);
            ctx.Assert(WindTab.Read(siteControl) is { Strength: 0.10f } on && HasRegional(on.Describe()),
                "Opted in at Balanced, the tab should use 10%.");
            Settings.ApplyPreset(WeatherPreset.ApiOnly);
            ctx.Assert(WindTab.Read(siteControl).Strength == 0f, "API only should show regional wind off.");
            foreach (var (field, value) in settingsBefore)
                field.SetValue(Settings, value);

            TileWindFactor.Strength = 0f;
            ctx.Assert(WindTab.Read(siteControl).Describe().Contains(WindOff), "Wind disabled");
            TileWindFactor.Strength = 0.10f;
            var coast = Find.WorldGrid.Surface.Tiles.First(t => !t.WaterCovered &&
                TileWindFactor.TryGetScores(t.tile, out var scores) && scores.Exposure > 0f);
            ctx.Assert(WindTab.Read(coast.tile).Describe().Contains("LocalWeather_WindSea".Translate().Resolve()), "Coastal wind boost");
            var colony = WindTab.Read(siteControl);
            var other = WindTab.Read(siteMonsoon);
            ctx.Assert(other.Live == null && other.Strength == 0.10f && other.Scores != null &&
                other.From is int octant && other.Describe().Contains("LocalWeather_WindFrom".Translate(("LocalWeather_WindDirection" + octant).Translate()).Resolve()) &&
                HasRegional(other.Describe()),
                $"Expected regional preview without a map: {other.Describe()}");
            if (Current.ProgramState == ProgramState.Playing)
            {
                var map = Find.Maps.Single(m => m.Tile == siteControl);
                ctx.Assert(colony.Live == System.MathF.Round(map.windManager.WindSpeed, 2) &&
                    colony.Describe().Contains("LocalWeather_WindLive".Translate(colony.Live!.Value.ToString("F2")).Resolve()) &&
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
