using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using RimWorks.Pickle.Vanilla;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class LandingAndWeatherSteps
{
    private static PlanetTile smallerSwingTile;
    private static PlanetTile neutralTile;
    private static Listing_Standard? observedListing;
    private static readonly List<(string Text, Rect Area)> observedLabels = [];
    private static readonly List<string> observedRowLabels = [];
    private static bool observedFrame;
    private static bool hover;
    private static bool embark;
    private static Rect? biomeTarget;

    private static void CaptureBiomeTarget(Rect __0, TipSignal __1)
    {
        if (observedListing != null && observedLabels.Count == 0 &&
            __1.text?.Contains("Left click: include") == true)
            biomeTarget = __0;
    }

    private static void HoverLine(ref bool __result)
    {
        if (hover && observedListing != null && observedLabels.Count == (embark ? 1 : 0))
            __result = true;
    }
    private static Rect tooltipRect;
    private static string? tooltipText;

    private static void CaptureTip(ActiveTip __instance, Vector2 __0)
    {
        if (__instance.signal.text?.Contains("Typical time raining") != true) return;
        tooltipRect = __instance.TipRect;
        tooltipRect.position = __0;
        tooltipText = __instance.signal.text;
    }

    [Given("the starting-site page is open on the terrain weather fixtures", TimeoutSeconds = 170)]
    public static Task StartTerrainWeatherFixtures(PickleContext ctx)
    {
        Settings.ResetAll();
        return StartFixtureWorld(ctx, beforeLanding: true);
    }

    [When("I land at the terrain weather fixture colony", TimeoutSeconds = 150)]
    public static Task LandAtWeatherFixture(PickleContext ctx)
    {
        Find.WindowStack.WindowOfType<Page_SelectStartingSite>().Close(doCloseSound: false);
        StartFixtureColony();
        return WaitForFixtureColony(ctx);
    }

    [Then("the Terrain weather line fits at every UI scale before landing", TimeoutSeconds = 150)]
    public static Task CheckStartingSiteWeatherLine(PickleContext ctx) => CheckWeatherLineAtScales(ctx, "landing");

    [Then("the Terrain weather line fits at every UI scale during play", TimeoutSeconds = 150)]
    public static Task CheckColonyWeatherLine(PickleContext ctx) => CheckWeatherLineAtScales(ctx, "colony");

    private static async Task CheckWeatherLineAtScales(PickleContext ctx, string stage)
    {
        Harmony probe = new("localweather.tests.terrain-order");
        embark = ModsConfig.IsActive("kechna.rimembark");
        var region = AccessTools.Method(typeof(TooltipHandler), nameof(TooltipHandler.TipRegion), [typeof(Rect), typeof(TipSignal)]);
        var mouse = AccessTools.Method(typeof(Mouse), nameof(Mouse.IsOver), [typeof(Rect)]);
        var tip = AccessTools.Method(typeof(ActiveTip), nameof(ActiveTip.DrawTooltip));
        var draw = AccessTools.DeclaredMethod(typeof(WITab_Terrain), "DrawScrollContents");
        var label = AccessTools.DeclaredMethod(typeof(Listing_Standard), "Label", [typeof(string), typeof(float), typeof(TipSignal?)]);
        var doubleLabel = AccessTools.DeclaredMethod(typeof(Listing_Standard), "LabelDouble", [typeof(string), typeof(string), typeof(string)]);
        var begin = new HarmonyMethod(typeof(LandingAndWeatherSteps), nameof(BeginWeatherLineCapture)) { priority = Priority.First };
        float originalScale = Prefs.UIScale;
        bool originalDevMode = Prefs.DevMode;
        UiSteps ui = new();
        try
        {
            if (embark) probe.Patch(region, prefix: new HarmonyMethod(typeof(LandingAndWeatherSteps), nameof(CaptureBiomeTarget)));
            probe.Patch(tip, prefix: new HarmonyMethod(typeof(LandingAndWeatherSteps), nameof(CaptureTip)));
            probe.Patch(draw, prefix: begin, postfix: new HarmonyMethod(typeof(LandingAndWeatherSteps), nameof(EndWeatherLineCapture)));
            probe.Patch(mouse, postfix: new HarmonyMethod(typeof(LandingAndWeatherSteps), nameof(HoverLine)));
            probe.Patch(label, postfix: new HarmonyMethod(typeof(LandingAndWeatherSteps), nameof(RecordTerrainLabel)));
            probe.Patch(doubleLabel, postfix: new HarmonyMethod(typeof(LandingAndWeatherSteps), nameof(RecordTerrainRowLabel)));
            Prefs.DevMode = false;
            PlanetTile water = Find.WorldGrid.Surface.Tiles.First(t => t.WaterCovered).tile;
            foreach (int scale in new[] { 100, 125, 150 })
            {
                await ui.InterfaceScaleIs(ctx, scale);
                await CheckTile(siteMonsoon, "LocalWeather_TraitStrongSeasonal".Translate(), "seasonal");
                await CheckTile(coastalFogTile, "LocalWeather_TraitCoastalFog".Translate(), "foggy", contains: true);
                await CheckTile(siteControl, "LocalWeather_TraitLargerSwing".Translate(), "larger");
                Settings.DailyTemperature = false;
                await WaitForDraw();
                CheckLabels(ctx, siteControl, "LocalWeather_TraitNeutral".Translate(), false, $"{stage}, swing off, {scale}%");
                Settings.DailyTemperature = true;
                await CheckTile(smallerSwingTile, "LocalWeather_TraitSmallerSwing".Translate(), "smaller");
                await CheckTile(neutralTile, "LocalWeather_TraitNeutral".Translate(), "neutral");
                await CheckTile(water, null, "water");

                async Task CheckTile(PlanetTile tile, string? expected, string site, bool contains = false)
                {
                    await OpenWorldTerrainTab(ctx, tile, scale / 100f);
                    WITab_Terrain tab = Find.WorldInterface.inspectPane.CurTabs.OfType<WITab_Terrain>().Single();
                    AccessTools.DeclaredField(typeof(WITab_Terrain), "scrollPosition").SetValue(tab, Vector2.zero);
                    await WaitForDraw();
                    CheckLabels(ctx, tile, expected, contains, $"{stage}, {site}, {scale}%");
                    if (scale == 150 || site == "seasonal")
                        await ui.TakeScreenshot(ctx, $"line-{stage}-{site}-{scale}");
                    if (site != "seasonal") return;
                    tooltipText = null;
                    hover = true;
                    await ctx.WaitUntil(() => tooltipText != null, 5f);
                    ctx.Assert(tooltipRect.xMin >= 0 && tooltipRect.yMin >= 0 &&
                        tooltipRect.xMax <= UI.screenWidth && tooltipRect.yMax <= UI.screenHeight &&
                        tooltipText!.Contains("Decembary") && tooltipText.Contains("first eight days"),
                        $"Tooltip {tooltipRect} at {scale}% on {UI.screenWidth}x{UI.screenHeight}: {tooltipText}");
                    if (ModsConfig.IsActive("vanillaexpanded.vee"))
                        ctx.Assert(tooltipText!.Contains("Events can temporarily override"), "Missing VEE note");
                    await ui.TakeScreenshot(ctx, $"tooltip-{stage}-{site}-{scale}");
                    hover = false;
                }
            }

            await OpenWorldTerrainTab(ctx, siteMonsoon, Prefs.UIScale);
            Settings.ShowWeatherPreview = false;
            await WaitForDraw();
            CheckLabels(ctx, siteMonsoon, null, false, $"{stage}, preview off");
            Settings.ApplyPreset(WeatherPreset.ApiOnly);
            await WaitForDraw();
            CheckLabels(ctx, siteMonsoon, null, false, $"{stage}, API only");

            async Task WaitForDraw()
            {
                observedFrame = false;
                await ctx.WaitUntil(() => observedFrame && observedLabels.Count > 0, 10f);
            }
        }
        finally
        {
            hover = false;
            if (embark) probe.Unpatch(region, HarmonyPatchType.All, probe.Id);
            probe.Unpatch(mouse, HarmonyPatchType.All, probe.Id);
            probe.Unpatch(tip, HarmonyPatchType.All, probe.Id);
            probe.Unpatch(draw, HarmonyPatchType.All, probe.Id);
            probe.Unpatch(label, HarmonyPatchType.All, probe.Id);
            probe.Unpatch(doubleLabel, HarmonyPatchType.All, probe.Id);
            observedListing = null;
            Settings.ResetAll();
            Prefs.DevMode = originalDevMode;
            await ui.InterfaceScaleIs(ctx, Mathf.RoundToInt(originalScale * 100f));
        }
    }

    private static PlanetTile FindSwingFixture(bool smaller)
    {
        foreach (Tile data in Find.WorldGrid.Surface.Tiles)
        {
            if (data.WaterCovered || data.PrimaryBiome?.constantOutdoorTemperature != null ||
                !TileWeatherReadout.TryEvaluate(data.tile, data, out var preview) || preview.HasAny)
                continue;

            SwingModifier swing = TemperatureSwing.ForTile(data.tile);
            if (swing.Reason is not (FactorReason.Applied or FactorReason.NoLocalEffect))
                continue;
            bool noticeable = TemperatureTendency.IsNoticeable(swing.Factor);
            if (smaller ? noticeable && swing.Factor < 1f : !noticeable)
                return data.tile;
        }
        throw new System.InvalidOperationException($"Missing swing fixture (smaller={smaller}).");
    }

    private static void CheckLabels(PickleContext ctx, PlanetTile tile, string? expected, bool contains, string stage)
    {
        string description = tile.Tile.PrimaryBiome.description;
        int descriptionIndex = expected == null || embark ? 0 : 1;
        ctx.Assert(observedLabels.Count > descriptionIndex && observedLabels[descriptionIndex].Text == description,
            $"Expected the biome description at index {descriptionIndex} ({stage}). First label: '{observedLabels[0].Text}'.");
        if (expected != null)
        {
            var (text, area) = observedLabels[embark ? 1 : 0];
            ctx.Assert(text.StartsWith("Local weather: "), $"Missing weather prefix on '{text}'.");
            if (!contains)
                expected = "LocalWeather_TerrainLine".Translate(expected);
            var year = TileRain.ForTile(tile);
            bool numbers = year != null && year.Local.All(q => q.TypicalRain.HasValue);
            ctx.Assert(text.Contains(" · rain ") == numbers && (!stage.Contains("seasonal") || numbers),
                $"Wrong range visibility on '{text}' ({stage}).");
            if (numbers && !contains) expected = RainText.WithRange(expected, year!);
            ctx.Assert(contains ? text.Contains(expected) : text == expected, $"Expected '{expected}', got '{text}' ({stage}).");
            ctx.Assert(area.height <= 50f && (embark ? area.yMin >= observedLabels[0].Area.yMax : area.yMin == 0f),
                $"Unexpected weather position ({stage}). Local rect {area}.");
            if (embark && stage.StartsWith("landing"))
                ctx.Assert(biomeTarget is Rect target && target.width > 0 && target.height > 0 && !area.Overlaps(target),
                    $"Rim Embark biome target {biomeTarget} must be present and clear of {area} ({stage}).");
            ctx.Assert(observedLabels.Count(row => row.Text == text) == 1, $"The weather line was drawn more than once ({stage}).");
        }

        ctx.Assert(!observedRowLabels.Contains("LocalWeather_TileLabel".Translate()), $"The old weather row was drawn ({stage}).");
        bool showSwing = Settings.ShowWeatherPreview && TileWeatherReadout.TryFormatSwing(tile, tile.Tile, out _, out _);
        bool hasSwingRow = observedRowLabels.Contains("LocalWeather_SwingLabel".Translate());
        ctx.Assert(!hasSwingRow || !observedLabels.Any(row => row.Text.Contains("LocalWeather_TraitNeutral".Translate())),
            $"Neutral weather contradicts the day–night row ({stage}).");
        ctx.Assert(hasSwingRow == showSwing,
            $"Expected Day–night difference row visibility {showSwing} ({stage}).");
        Log.Message($"[Local Weather test] {stage}, tile {tile.tileId}, weather line '{expected ?? "hidden"}'.");
    }

    private static void BeginWeatherLineCapture(Listing_Standard __0)
    {
        biomeTarget = null;
        observedListing = __0;
        observedLabels.Clear();
        observedRowLabels.Clear();
    }

    private static void RecordTerrainLabel(Listing_Standard __instance, string __0, Rect __result)
    {
        if (ReferenceEquals(__instance, observedListing))
            observedLabels.Add((__0, __result));
    }

    private static void RecordTerrainRowLabel(Listing_Standard __instance, string __0)
    {
        if (ReferenceEquals(__instance, observedListing))
            observedRowLabels.Add(__0);
    }

    private static void EndWeatherLineCapture()
    {
        observedFrame = true;
        observedListing = null;
    }
}
