// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

internal sealed class WeatherSettingsWindow
{
    private bool expanded;
    private Vector2 scroll;
    private float contentHeight = 300f;

    internal void Draw(Rect area, LocalWeatherSettings settings)
    {
        Listing_Standard header = new() { maxOneColumn = true };
        header.Begin(area);
        bool playing = Current.ProgramState == ProgramState.Playing;
        if (playing)
        {
            bool chosen = ColonyWeather.Chosen;
            Rect row = header.GetRect(32f);
            string label = settings.IsApiOnly ? "LocalWeather_ApiModel" :
                chosen && !LiveAtmosphere.Active ? "LocalWeather_PausedModel" : "LocalWeather_CurrentModel";
            Widgets.Label(row.LeftPart(.62f), label.Translate(chosen ? "1.2" : "1.1"));
            string next = chosen ? "1.1" : "1.2";
            if (Widgets.ButtonText(row.RightPart(.37f), "LocalWeather_Switch".Translate(next)))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    (chosen ? "LocalWeather_ConfirmOld" : "LocalWeather_ConfirmNew").Translate(),
                    () => ColonyWeather.Switch(!chosen)));
        }
        header.Label("LocalWeather_SettingsNote".Translate());
        Rect buttons = header.GetRect(30f);
        Rect preset = buttons.LeftPart(0.57f);
        Rect reset = buttons.RightPart(0.40f);
        if (Widgets.ButtonText(preset, "LocalWeather_Preset".Translate(PresetLabel(settings.Preset))))
        {
            List<FloatMenuOption> options = [];
            foreach (WeatherPreset selection in new[] { WeatherPreset.ApiOnly, WeatherPreset.Gentle, WeatherPreset.Balanced, WeatherPreset.Realistic, WeatherPreset.Extreme })
                options.Add(new FloatMenuOption(PresetLabel(selection), () => settings.ApplyPreset(selection))
                {
                    tooltip = new TipSignal(("LocalWeather_Preset" + selection + "Tip").Translate()),
                });
            Find.WindowStack.Add(new FloatMenu(options));
        }
        if (Widgets.ButtonText(reset, "LocalWeather_ResetAll".Translate()))
            settings.ResetAll();
        header.GapLine();
        header.End();

        Rect viewport = new(area.x, area.y + header.CurHeight, area.width, area.height - header.CurHeight);
        // Reserve the scrollbar width so the controls do not shift when opening Advanced.
        Listing_Standard listing = new() { maxOneColumn = true };
        Rect content = new(0f, 0f, viewport.width - 20f, contentHeight);
        Widgets.BeginScrollView(viewport, ref scroll, content);
        listing.Begin(content);

        // Kept apart from presets and resets.
        Option("LocalWeather_NewWeather", ref settings.NewWeather);
        if (ColonyWeather.Chosen && !settings.IsApiOnly)
        {
            settings.TurbineSpeed = TurbineSlider("LocalWeather_TurbineSpeed", settings.TurbineSpeed);
            settings.TurbineDirection = TurbineSlider("LocalWeather_TurbineDirection", settings.TurbineDirection);
            if (settings.ShowWeatherPreview)
            {
                float size = LiveSkyHud.Size;
                listing.Label("LocalWeather_SkyHudSize".Translate(size.ToString("P0")));
                Rect row = listing.GetRect(30f);
                float chosen = Widgets.HorizontalSlider(row, size, LocalWeatherSettings.SkyHudSmallest, LocalWeatherSettings.SkyHudLargest, middleAlignment: true,
                    leftAlignedLabel: LocalWeatherSettings.SkyHudSmallest.ToString("P0"), rightAlignedLabel: LocalWeatherSettings.SkyHudLargest.ToString("P0"), roundTo: .05f);
                TooltipHandler.TipRegion(row, "LocalWeather_SkyHudSizeTip".Translate());
                // Left alone, the size stays automatic.
                if (Math.Abs(chosen - size) > .01f)
                    settings.SkyHudSize = chosen;
            }
            Option("LocalWeather_CloudShadows", ref settings.ShowCloudShadows);
        }
        listing.GapLine();
        Toggle("LocalWeather_SeasonalRain", ref settings.SeasonalRain);
        Toggle("LocalWeather_CoastalFog", ref settings.CoastalFog);
        Toggle("LocalWeather_DailyTemperature", ref settings.DailyTemperature);
        listing.CheckboxLabeled("LocalWeather_WildlifeTemperature".Translate(), ref settings.WildlifeTemperature,
            "LocalWeather_WildlifeTemperatureTip".Translate());
        // The wind opt-in is separate from presets, so changing it keeps the current preset.
        listing.CheckboxLabeled("LocalWeather_RegionalWind".Translate(), ref settings.RegionalWind,
            "LocalWeather_RegionalWindTip".Translate());
        listing.GapLine();
        // Both weather models share the storm appearance controls.
        Option("LocalWeather_RegionalStorms", ref settings.RegionalStorms);
        Option("LocalWeather_Typhoons", ref settings.Typhoons, storm: true);
        if (ColonyWeather.Chosen && !settings.IsApiOnly && settings.RegionalStorms && settings.Typhoons)
        {
            string DamageLabel(WindDamageMode mode) => ("LocalWeather_WindDamage" + mode).Translate();
            Rect row = listing.GetRect(30f);
            row.xMin += 48f;
            if (Widgets.ButtonText(row, "LocalWeather_WindDamage".Translate(DamageLabel(settings.TyphoonDamage))))
            {
                List<FloatMenuOption> modes = [];
                foreach (WindDamageMode mode in Enum.GetValues<WindDamageMode>())
                    modes.Add(new FloatMenuOption(DamageLabel(mode), () => settings.TyphoonDamage = mode));
                Find.WindowStack.Add(new FloatMenu(modes));
            }
            TooltipHandler.TipRegion(row, "LocalWeather_WindDamageTip".Translate());
            listing.Gap(listing.verticalSpacing);
        }
        Option("LocalWeather_Tornadoes", ref settings.Tornadoes, storm: true);
        Option("LocalWeather_StormFloods", ref settings.StormFloods, storm: true);
        Option("LocalWeather_StormWind", ref settings.StormWind, storm: true);
        Option("LocalWeather_StormColours", ref settings.StormColours, sharedStorm: true);
        Option("LocalWeather_StormDimming", ref settings.StormDimming, sharedStorm: true);
        Option("LocalWeather_HeavyThunderRain", ref settings.HeavyThunderRain, sharedStorm: true);
        Option("LocalWeather_FloodSeasons", ref settings.FloodSeasons);
        Option("LocalWeather_TemperatureVariation", ref settings.TemperatureVariation);
        Option("LocalWeather_IncidentStrength", ref settings.IncidentStrength);
        listing.GapLine();
        Toggle("LocalWeather_ProtectLargeFires", ref settings.ProtectLargeFires);
        Toggle("LocalWeather_ProtectDroughts", ref settings.ProtectDroughts);
        listing.GapLine();
        Toggle("LocalWeather_ShowWeatherPreview", ref settings.ShowWeatherPreview);
        listing.CheckboxLabeled("LocalWeather_Diagnostics".Translate(), ref settings.Diagnostics,
            "LocalWeather_DiagnosticsTip".Translate());
        listing.CheckboxLabeled("LocalWeather_SeasonNotices".Translate(), ref settings.SeasonNotices,
            "LocalWeather_SeasonNoticesTip".Translate());
        listing.Gap();
        if (listing.ButtonText((expanded ? "LocalWeather_HideAdvanced" : "LocalWeather_ShowAdvanced").Translate()))
            expanded = !expanded;

        if (expanded)
        {
            WeatherTuning current = settings.Tuning;
            WeatherTuning defaults = WeatherTuning.Balanced;

            bool resetRain = Section("LocalWeather_SeasonalRain", "LocalWeather_ResetRain");
            float contrast = Slider("LocalWeather_RainContrast", current.RainContrast, 0f, WeatherTuning.RainContrastLimit, "0.00");
            float rainMin = Slider("LocalWeather_RainMin", current.MinimumRainFactor, WeatherTuning.RainFactorFloor, 1f, "0.00'×'");
            float rainMax = Slider("LocalWeather_RainMax", current.MaximumRainFactor, 1f, WeatherTuning.RainFactorCeiling, "0.00'×'");

            bool resetFog = Section("LocalWeather_CoastalFog", "LocalWeather_ResetFog");
            float fog = Slider("LocalWeather_FogBoost", current.MaximumFogBoost, 0f, WeatherTuning.FogBoostLimit, "P0");

            bool resetSwing = Section("LocalWeather_DailyTemperature", "LocalWeather_ResetTemperature");
            float swing = Slider("LocalWeather_SwingIntensity", current.SwingIntensity, 0f, WeatherTuning.SwingIntensityLimit, "P0");
            float swingMin = Slider("LocalWeather_SwingMin", current.MinimumSwingFactor, WeatherTuning.SwingFactorFloor, 1f, "0.00'×'");
            float swingMax = Slider("LocalWeather_SwingMax", current.MaximumSwingFactor, 1f, WeatherTuning.SwingFactorCeiling, "0.00'×'");

            settings.SetTuning(new WeatherTuning(
                resetRain ? defaults.RainContrast : contrast,
                resetRain ? defaults.MinimumRainFactor : rainMin,
                resetRain ? defaults.MaximumRainFactor : rainMax,
                resetFog ? defaults.MaximumFogBoost : fog,
                resetSwing ? defaults.SwingIntensity : swing,
                resetSwing ? defaults.MinimumSwingFactor : swingMin,
                resetSwing ? defaults.MaximumSwingFactor : swingMax));

            // Resetting the strength leaves the opt-in alone, like every other reset.
            bool resetWind = Section("LocalWeather_RegionalWind", "LocalWeather_ResetWind");
            float wind = Slider("LocalWeather_WindStrength", settings.WindStrength, 0f, RegionalWind.MaximumStrength, "P0");
            settings.SetWindStrength(resetWind ? LocalWeatherSettings.PresetWindStrength(WeatherPreset.Balanced) : wind);

            if (Section("LocalWeather_StormsSection", "LocalWeather_ResetStorms"))
                settings.ResetStorms();
            if (Section("LocalWeather_Protections", "LocalWeather_ResetProtections"))
            {
                settings.ProtectLargeFires = settings.ProtectDroughts = true;
                settings.MarkCustom();
            }
            if (Section("LocalWeather_Display", "LocalWeather_ResetDisplay"))
                settings.ResetDisplay();

            if (resetRain || resetFog || resetSwing)
            {
                settings.SeasonalRain |= resetRain;
                settings.CoastalFog |= resetFog;
                settings.DailyTemperature |= resetSwing;
                settings.MarkCustom();
            }
        }

        contentHeight = listing.CurHeight;
        listing.End();
        Widgets.EndScrollView();

        void Toggle(string key, ref bool value)
        {
            bool previous = value;
            listing.CheckboxLabeled(key.Translate(), ref value, (key + "Tip").Translate());
            if (previous != value)
                settings.MarkCustom();
        }

        void Option(string key, ref bool value, bool storm = false, bool sharedStorm = false)
        {
            Rect row = listing.GetRect(Text.LineHeight);
            listing.Gap(listing.verticalSpacing);
            if (storm || sharedStorm) row.xMin += 24f;
            Widgets.DrawHighlightIfMouseover(row);
            TooltipHandler.TipRegion(row, (key + "Tip").Translate());
            bool disabled = !settings.RegionalStorms && (storm || (sharedStorm && !ColonyWeather.Chosen));
            Widgets.CheckboxLabeled(row, key.Translate(), ref value, disabled: disabled);
        }

        bool Section(string key, string resetKey)
        {
            listing.GapLine();
            Rect row = listing.GetRect(26f);
            Widgets.Label(row.LeftPart(0.68f), key.Translate());
            return Widgets.ButtonText(row.RightPart(0.30f), resetKey.Translate());
        }

        TurbineMode TurbineSlider(string key, TurbineMode value)
        {
            string Label(TurbineMode mode) => ("LocalWeather_Turbine" + mode).Translate();
            listing.Label(key.Translate(Label(value)));
            var row = listing.GetRect(30f);
            float position = Widgets.HorizontalSlider(row, (float)value, 0f, 2f, middleAlignment: true,
                leftAlignedLabel: Label(TurbineMode.Vanilla), rightAlignedLabel: Label(TurbineMode.Realistic), roundTo: 1f);
            TooltipHandler.TipRegion(row, (key + "Tip").Translate());
            return (TurbineMode)Math.Round(position);
        }

        float Slider(string key, float value, float min, float max, string format)
        {
            Rect row = listing.GetRect(26f);
            Widgets.Label(row.LeftPart(0.57f), "LocalWeather_Value".Translate(key.Translate(), value.ToString(format)));
            TooltipHandler.TipRegion(row, (key + "Tip").Translate());
            float adjusted = Widgets.HorizontalSlider(row.RightPart(0.39f), value, min, max, middleAlignment: true);
            return adjusted == value ? value : MathF.Round(adjusted * 100f) / 100f;
        }
    }

    private static string PresetLabel(WeatherPreset preset) => ("LocalWeather_Preset" + preset).Translate();
}
