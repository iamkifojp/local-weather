// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The mod settings, in six groups. The two buttons at the top choose whose options to look at. In a game that changes
/// nothing until the player confirms it for the colony. Looking at 1.1 also shows, grayed out, what 1.2 would add.
/// </summary>
internal sealed class WeatherSettingsWindow
{
    private enum Group { Weather, Storms, Climate, Display, Planet, Advanced }

    private static readonly string[] Brings = ["Systems", "Typhoons", "Clouds", "Panel"];
    // Gray is kept for what cannot be used here, so headings have a color of their own.
    private static readonly Color Faded = new(.55f, .55f, .55f), Title = new(.93f, .78f, .47f);

    private Group group;
    private Vector2 scroll;
    private float contentHeight = 300f;
    // Null follows the weather in use. It is forgotten when the window has been closed.
    private bool? looking;
    private int lastFrame = -10;

    internal void Draw(Rect area, LocalWeatherSettings settings)
    {
        if (Time.frameCount - lastFrame > 2)
            looking = null;
        lastFrame = Time.frameCount;

        bool playing = Current.ProgramState == ProgramState.Playing;
        bool chosen = playing ? ColonyWeather.Chosen : settings.NewWeather;
        bool modern = looking ?? chosen, apiOnly = settings.IsApiOnly;

        float y = area.y;
        Rect top = new(area.x, y, area.width, 34f);
        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(top.LeftPartPixels(area.width - 230f), Status());
        Text.Anchor = TextAnchor.UpperLeft;
        VersionButton(new(area.xMax - 220f, y, 106f, 34f), false);
        VersionButton(new(area.xMax - 106f, y, 106f, 34f), true);
        y += 40f;

        Rect second = new(area.x, y, area.width, 30f);
        if (playing && modern != chosen)
        {
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(second.LeftPartPixels(area.width - 230f), "LocalWeather_Looking".Translate(Name(modern)));
            Text.Anchor = TextAnchor.UpperLeft;
            if (Widgets.ButtonText(second.RightPartPixels(220f), "LocalWeather_UseHere".Translate(Name(modern))))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    (modern ? "LocalWeather_ConfirmNew" : "LocalWeather_ConfirmOld").Translate(), () =>
                    {
                        ColonyWeather.Switch(modern);
                        looking = null;
                    }));
        }
        else
        {
            GUI.color = Color.gray;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(second, "LocalWeather_SettingsScope".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            if (!modern)
                TooltipHandler.TipRegion(second, "LocalWeather_SettingsNote".Translate());
        }
        y += 34f;
        Widgets.DrawLineHorizontal(area.x, y, area.width);
        y += 8f;

        float bottom = area.yMax;
        if (!modern)
        {
            string text = "LocalWeather_NewAvailable".Translate();
            float height = Text.CalcHeight(text, area.width - 20f) + 12f;
            Rect note = new(area.x, bottom - height, area.width, height);
            Widgets.DrawLightHighlight(note);
            Widgets.Label(note.ContractedBy(10f, 6f), text);
            bottom = note.y - 8f;
        }

        Rect side = new(area.x, y, 170f, bottom - y);
        foreach (Group each in Enum.GetValues<Group>())
        {
            Rect row = new(side.x, side.y + (int)each * 38f, side.width, 34f);
            Widgets.DrawOptionBackground(row, each == group);
            if (Widgets.ButtonText(row.ContractedBy(10f, 0f), ("LocalWeather_Group" + each).Translate(), drawBackground: false))
                (group, scroll) = (each, Vector2.zero);
        }

        Rect viewport = new(side.xMax + 18f, y, area.xMax - side.xMax - 18f, bottom - y);
        // Reserve the scrollbar width so the controls do not shift between groups.
        Listing_Standard listing = new() { maxOneColumn = true };
        Widgets.BeginScrollView(viewport, ref scroll, new(0f, 0f, viewport.width - 20f, contentHeight));
        listing.Begin(new(0f, 0f, viewport.width - 20f, Mathf.Max(contentHeight, viewport.height)));
        switch (group)
        {
            case Group.Weather: DrawWeather(); break;
            case Group.Storms: DrawStorms(); break;
            case Group.Climate: DrawClimate(); break;
            case Group.Display: DrawDisplay(); break;
            case Group.Planet: PlanetPage.Draw(listing, Heading); break;
            default: DrawAdvanced(); break;
        }
        contentHeight = listing.CurHeight;
        listing.End();
        Widgets.EndScrollView();

        void DrawWeather()
        {
            if (playing)
                Check("LocalWeather_NewWeather", ref settings.NewWeather, always: true);
            if (!modern)
            {
                Heading("LocalWeather_OldOptions", first: !playing);
                Rect row = listing.GetRect(30f);
                if (apiOnly)
                    Gray(row, "LocalWeather_Preset".Translate(PresetLabel(settings.Preset)));
                else if (Widgets.ButtonText(row.LeftPart(.6f), "LocalWeather_Preset".Translate(PresetLabel(settings.Preset))))
                {
                    List<FloatMenuOption> options = [];
                    foreach (WeatherPreset selection in new[] { WeatherPreset.Gentle, WeatherPreset.Balanced, WeatherPreset.Realistic, WeatherPreset.Extreme })
                        options.Add(new FloatMenuOption(PresetLabel(selection), () => settings.ApplyPreset(selection))
                        {
                            tooltip = new TipSignal(("LocalWeather_Preset" + selection + "Tip").Translate()),
                        });
                    Find.WindowStack.Add(new FloatMenu(options));
                }
                listing.Gap(6f);
                Preset("LocalWeather_SeasonalRain", ref settings.SeasonalRain);
                Preset("LocalWeather_CoastalFog", ref settings.CoastalFog);
            }
            Heading("LocalWeather_Brings", first: modern && !playing);
            foreach (string part in Brings)
            {
                string text = "• " + ("LocalWeather_Brings" + part).Translate();
                Rect row = listing.GetRect(Text.CalcHeight(text, listing.ColumnWidth));
                if (modern) Widgets.Label(row, text);
                else Gray(row, text);
            }
            listing.Gap(18f);
            if (ResetButton("LocalWeather_ResetAll", always: true))
                ResetWith(settings.ResetAll);
        }

        void DrawStorms()
        {
            // 1.2 storms are part of the moving weather, so its switch covers only what they do to a colony.
            Check(modern ? "LocalWeather_StormEvents" : "LocalWeather_RegionalStorms", ref settings.RegionalStorms);
            Check("LocalWeather_Typhoons", ref settings.Typhoons, storm: true);
            DrawTyphoons();
            Choice("LocalWeather_WindDamage", settings.TyphoonDamage, mode => settings.TyphoonDamage = mode,
                settings.RegionalStorms && (modern || settings.Typhoons), 24f);
            Check("LocalWeather_Tornadoes", ref settings.Tornadoes, storm: true);
            Check("LocalWeather_StormFloods", ref settings.StormFloods, storm: true);
            if (!modern)
                Check("LocalWeather_StormWind", ref settings.StormWind, storm: true);
            Heading("LocalWeather_StormLooks");
            Check("LocalWeather_StormColours", ref settings.StormColours, looks: true);
            Check("LocalWeather_StormDimming", ref settings.StormDimming, looks: true);
            Check("LocalWeather_HeavyThunderRain", ref settings.HeavyThunderRain, looks: true);
            Heading("LocalWeather_Rivers");
            Check("LocalWeather_FloodSeasons", ref settings.FloodSeasons);
            listing.Gap(18f);
            if (ResetButton("LocalWeather_ResetStorms"))
                ResetWith(settings.ResetStorms);
        }

        // These change the weather itself, so they work even while the warnings and damage above are off.
        void DrawTyphoons()
        {
            TyphoonDial dial = ColonyWeather.Picked;
            TyphoonDial picked = new(Level("LocalWeather_TyphoonMany", dial.Many), Level("LocalWeather_TyphoonStrong", dial.Strong));
            if (picked != dial)
                ColonyWeather.Picked = dial = picked;
            if (!modern || apiOnly || TyphoonCount.Line(PlanetPage.World, dial) is not { } line)
                return;
            Rect row = listing.GetRect(Text.LineHeight);
            listing.Gap(listing.verticalSpacing);
            row.xMin += 24f;
            Widgets.Label(row, line);
        }

        // A slider through named steps, with what the chosen one means below it.
        T Level<T>(string key, T level) where T : struct, Enum
        {
            T[] steps = Enum.GetValues<T>();
            level = steps[Mathf.RoundToInt(NewSlider(key + "Tip", key.Translate((key + level).Translate()), Array.IndexOf(steps, level),
                0f, steps.Length - 1, true, 1f, 24f))];
            if (modern && !apiOnly)
            {
                string text = (key + level + "Means").Translate();
                Text.Font = GameFont.Tiny;
                Rect row = listing.GetRect(Text.CalcHeight(text, listing.ColumnWidth - 24f));
                row.xMin += 24f;
                Widgets.Label(row, text);
                Text.Font = GameFont.Small;
                listing.Gap(6f);
            }
            return level;
        }

        void ResetWith(Action reset)
        {
            reset();
            ColonyWeather.Picked = TyphoonDial.Normal;
        }

        void DrawClimate()
        {
            Heading("LocalWeather_Wind", first: true);
            // The wind opt-in is separate from presets, so changing it keeps the current preset.
            if (!modern)
                Check("LocalWeather_RegionalWind", ref settings.RegionalWind);
            Choice("LocalWeather_TurbineSpeed", settings.TurbineSpeed, mode => settings.TurbineSpeed = mode);
            Choice("LocalWeather_TurbineDirection", settings.TurbineDirection, mode => settings.TurbineDirection = mode);
            Heading("LocalWeather_Temperature");
            if (!modern)
            {
                Preset("LocalWeather_DailyTemperature", ref settings.DailyTemperature);
                Check("LocalWeather_TemperatureVariation", ref settings.TemperatureVariation);
            }
            Check("LocalWeather_IncidentStrength", ref settings.IncidentStrength);
            Check("LocalWeather_WildlifeTemperature", ref settings.WildlifeTemperature);
        }

        void DrawDisplay()
        {
            Preset("LocalWeather_ShowWeatherPreview", ref settings.ShowWeatherPreview);
            Check("LocalWeather_SeasonNotices", ref settings.SeasonNotices);
            Heading("LocalWeather_WorldMap");
            float seen = settings.CloudOpacity;
            string clouds = "LocalWeather_CloudOpacity".Translate(seen <= 0f ? "LocalWeather_CloudsHidden".Translate() : seen.ToString("P0"));
            settings.CloudOpacity = NewSlider("LocalWeather_CloudOpacityTip", clouds, seen, 0f, 1f, true);
            Heading("LocalWeather_ColonyMap");
            float size = LiveSkyHud.Size;
            float picked = NewSlider("LocalWeather_SkyHudSizeTip", "LocalWeather_SkyHudSize".Translate(size.ToString("P0")), size,
                LocalWeatherSettings.SkyHudSmallest, LocalWeatherSettings.SkyHudLargest, settings.ShowWeatherPreview);
            // Left alone, the size stays automatic.
            if (Math.Abs(picked - size) > .01f)
                settings.SkyHudSize = picked;
            if (modern)
                Check("LocalWeather_CloudShadows", ref settings.ShowCloudShadows);
            else
                New("LocalWeather_CloudShadows".Translate(), "LocalWeather_CloudShadowsTip");
            listing.Gap(18f);
            if (ResetButton("LocalWeather_ResetDisplay"))
                settings.ResetDisplay();
        }

        void DrawAdvanced()
        {
            if (!modern && !apiOnly)
                DrawStrengths();
            Heading("LocalWeather_Protections", first: modern || apiOnly);
            Preset("LocalWeather_ProtectLargeFires", ref settings.ProtectLargeFires);
            Preset("LocalWeather_ProtectDroughts", ref settings.ProtectDroughts);
            Heading("LocalWeather_ForMods");
            bool only = apiOnly;
            Check("LocalWeather_ApiOnly", ref only, always: true);
            if (only != apiOnly)
                settings.ApplyPreset(only ? WeatherPreset.ApiOnly : WeatherPreset.Balanced);
            Check("LocalWeather_Diagnostics", ref settings.Diagnostics, always: true);
        }

        void DrawStrengths()
        {
            WeatherTuning current = settings.Tuning, defaults = WeatherTuning.Balanced;

            bool resetRain = Section("LocalWeather_SeasonalRain", "LocalWeather_ResetRain", first: true);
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

            if (resetRain || resetFog || resetSwing)
            {
                settings.SeasonalRain |= resetRain;
                settings.CoastalFog |= resetFog;
                settings.DailyTemperature |= resetSwing;
                settings.MarkCustom();
            }
            listing.Gap();
        }

        string Status() => !playing ? "LocalWeather_NewGamesModel".Translate(Name(chosen)) :
            apiOnly ? "LocalWeather_ApiModel".Translate(Name(chosen)) :
            chosen && !LiveAtmosphere.Active ? "LocalWeather_PausedModel".Translate(Name(chosen)) :
            "LocalWeather_CurrentModel".Translate(Name(chosen));

        void VersionButton(Rect rect, bool version)
        {
            if (Widgets.ButtonText(rect, "LocalWeather_Version".Translate(Name(version))))
            {
                (looking, scroll) = (version, Vector2.zero);
                // Before a game there is no colony to protect, so the button is the choice itself.
                if (!playing)
                    settings.NewWeather = version;
            }
            if (modern == version)
                Widgets.DrawBox(rect, 2);
            TooltipHandler.TipRegion(rect, (playing ? "LocalWeather_VersionTip" : "LocalWeather_VersionMenuTip").Translate());
        }

        void Heading(string key, bool first = false)
        {
            if (!first)
                listing.Gap(10f);
            Rect row = listing.GetRect(Text.LineHeight + 2f);
            GUI.color = Title;
            Widgets.Label(row, key.Translate());
            GUI.color = Title with { a = .35f };
            Widgets.DrawLineHorizontal(row.x, row.yMax, row.width);
            GUI.color = Color.white;
            listing.Gap(6f);
        }

        // Named presets hold these, so changing one makes the preset Custom.
        void Preset(string key, ref bool value)
        {
            bool previous = value;
            Check(key, ref value);
            if (previous != value)
                settings.MarkCustom();
        }

        void Check(string key, ref bool value, bool storm = false, bool looks = false, bool always = false)
        {
            Rect row = listing.GetRect(Text.LineHeight);
            listing.Gap(listing.verticalSpacing);
            if (storm) row.xMin += 24f;
            Widgets.DrawHighlightIfMouseover(row);
            TooltipHandler.TipRegion(row, (key + "Tip").Translate());
            // API only pauses the rest. Changing a preset's option there would quietly end it.
            bool disabled = !always && apiOnly || !settings.RegionalStorms && (storm || looks && !modern);
            Widgets.CheckboxLabeled(row, key.Translate(), ref value, disabled: disabled);
        }

        void Gray(Rect row, string text)
        {
            GUI.color = Faded;
            Widgets.Label(row, text);
            GUI.color = Color.white;
        }

        // An option that only 1.2 has, shown to someone looking at 1.1.
        void New(string label, string tip, float indent = 0f)
        {
            Rect row = listing.GetRect(Text.LineHeight);
            listing.Gap(listing.verticalSpacing);
            row.xMin += indent;
            Gray(row, label);
            GUI.color = Faded;
            Text.Anchor = TextAnchor.UpperRight;
            Widgets.Label(row, "LocalWeather_NewOnly".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            TooltipHandler.TipRegion(row, tip.Translate() + "\n\n" + "LocalWeather_NeedsNew".Translate());
        }

        void Choice<T>(string key, T value, Action<T> set, bool usable = true, float indent = 0f) where T : struct, Enum
        {
            string stem = typeof(T) == typeof(TurbineMode) ? "LocalWeather_Turbine" : key;
            string Label(T mode) => (stem + mode).Translate();
            string label = key.Translate(Label(value));
            if (!modern)
            {
                New(label, key + "Tip", indent);
                return;
            }
            Rect row = listing.GetRect(30f);
            listing.Gap(listing.verticalSpacing);
            row.xMin += indent;
            TooltipHandler.TipRegion(row, (key + "Tip").Translate());
            if (!usable || apiOnly)
            {
                Gray(row, label);
                return;
            }
            if (Widgets.ButtonText(row, label))
            {
                List<FloatMenuOption> modes = [];
                foreach (T mode in Enum.GetValues<T>())
                    modes.Add(new FloatMenuOption(Label(mode), () => set(mode)));
                Find.WindowStack.Add(new FloatMenu(modes));
            }
        }

        float NewSlider(string tip, string label, float value, float min, float max, bool usable, float step = .05f, float indent = 0f)
        {
            if (!modern)
            {
                New(label, tip, indent);
                return value;
            }
            Rect row = listing.GetRect(30f);
            row.xMin += indent;
            TooltipHandler.TipRegion(row, tip.Translate());
            if (!usable || apiOnly)
            {
                Gray(row, label);
                return value;
            }
            Widgets.Label(row.LeftPart(.5f), label);
            return Widgets.HorizontalSlider(row.RightPart(.46f), value, min, max, middleAlignment: true, roundTo: step);
        }

        bool ResetButton(string key, bool always = false)
        {
            Rect row = listing.GetRect(30f).LeftPart(.6f);
            if (!always && apiOnly)
            {
                Gray(row, key.Translate());
                return false;
            }
            return Widgets.ButtonText(row, key.Translate());
        }

        bool Section(string key, string resetKey, bool first = false)
        {
            if (!first)
                listing.GapLine();
            Rect row = listing.GetRect(26f);
            GUI.color = Title;
            Widgets.Label(row.LeftPart(0.58f), key.Translate());
            GUI.color = Color.white;
            return Widgets.ButtonText(row.RightPart(0.40f), resetKey.Translate());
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

    private static string Name(bool modern) => modern ? "1.2" : "1.1";

    private static string PresetLabel(WeatherPreset preset) => ("LocalWeather_Preset" + preset).Translate();
}
