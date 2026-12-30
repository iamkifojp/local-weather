// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The new weather's panel: wind, sky, and whatever matters most now. No words on its face, they are in the tooltips.
/// It starts in the top-right corner, where the Learning Helper moves down to make room. Drag to move, right-click to reset.
/// </summary>
internal static class LiveSkyHud
{
    private const float Margin = 8f, SmallScreen = 800f, SmallSize = .7f;

    /// <summary>
    /// The player's size, or a smaller one by default when the screen is no taller than a Steam Deck's. The height is the one
    /// before the player's own interface scale, or enlarging the interface would shrink the panel. 1 allows for rounding.
    /// </summary>
    internal static float Size => LocalWeatherMod.Settings is { SkyHudSize: var size } && float.IsFinite(size) ? size
        : Verse.UI.screenHeight * Prefs.UIScalePreference <= SmallScreen + 1f ? SmallSize : 1f;

    // Whole pixels, so icons and borders stay sharp.
    private static float Icon => Mathf.Round(56f * Size);
    private static float Gap => Mathf.Round(8f * Size);
    private static float Width => 3f * Icon + 4f * Gap;
    private static float Height => Icon + 2f * Gap;
    private const int TipId = 0x4C575A10;

    // Seconds of real time, so changes also show while the game is paused.
    private const float FadeSeconds = .8f, PulseSeconds = 1.8f, GlowSeconds = 2f, WarningGlowSeconds = 4f;
    private static readonly Color newGlow = new(1f, .97f, .85f), warningGlow = new(1f, .13f, .08f);

    /// <summary>Lets a test film the panel frame by frame.</summary>
    internal static float? FilmClock;
    private static float Now => FilmClock ?? Time.realtimeSinceStartup;

    /// <summary>The textures of one box, from back to front.</summary>
    private readonly record struct Face(string? Back, string? Middle = null, string? Front = null);

    /// <summary>One box. A new face fades in over the old one with a soft glow. A new warning swells twice and glows red for longer.</summary>
    private sealed class Box
    {
        private Face shown, before;
        private float changed = float.NegativeInfinity, warned = float.NegativeInfinity, lit = float.NegativeInfinity;

        internal void Show(Face face, bool warning, bool fresh)
        {
            if (fresh)
            {
                (changed, warned, lit) = (float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
                shown = face;
                return;
            }
            if (face == shown)
                return;
            float now = Now;
            (before, changed) = (shown, now);
            // An arrow or padlock alone only fades. The sky keeps its frame, so there a new cloud or rain is the new icon.
            if (face.Back != shown.Back || face.Back == "sky")
                (lit, warned) = (now, warning ? now : float.NegativeInfinity);
            shown = face;
        }

        /// <summary>Drawn for all boxes before any icon, so a glow never covers its neighbour.</summary>
        internal void DrawGlow(Rect rect)
        {
            float age = Now - lit;
            bool warning = warned == lit;
            float part = age / (warning ? WarningGlowSeconds : GlowSeconds);
            if (shown.Back == null || part is not (>= 0f and < 1f))
                return;
            float alpha = Mathf.Clamp01(age / .25f) * Mathf.Clamp01(2f - 2f * part);
            // The red beats with the swelling icon, then twice more.
            alpha *= warning ? .7f - .3f * Mathf.Cos(4f * Mathf.PI * age / PulseSeconds) : .6f;
            GUI.color = (warning ? warningGlow : newGlow) with { a = alpha };
            // The glow pictures reach a quarter of an icon past each edge.
            GUI.DrawTexture(Swell(rect).ExpandedBy(rect.width / 4f + (warning ? rect.width / 20f : 0f)), WeatherIcons.Get(SkyIcons.Glow(shown.Back)));
            GUI.color = Color.white;
        }

        internal void Draw(Rect rect)
        {
            float fade = (Now - changed) / FadeSeconds;
            rect = Swell(rect);
            if (fade >= 1f)
            {
                Paint(rect, shown, 1f);
                return;
            }
            // The new face is solid before the old one goes, so the box never looks washed out.
            Paint(rect, before, Mathf.Clamp01(2f - 2f * fade));
            Paint(rect, shown, Mathf.Clamp01(2f * fade));
        }

        private Rect Swell(Rect rect) => (Now - warned) / PulseSeconds is >= 0f and < 1f and var pulse
            ? rect.ExpandedBy(rect.width / 11f * Mathf.Abs(Mathf.Sin(2f * Mathf.PI * pulse))) : rect;

        private static void Paint(Rect rect, in Face face, float alpha)
        {
            GUI.color = new Color(1f, 1f, 1f, alpha);
            if (face.Back != null)
                GUI.DrawTexture(rect, WeatherIcons.Get(face.Back));
            if (face.Middle != null)
                GUI.DrawTexture(rect, WeatherIcons.Get(face.Middle));
            if (face.Front != null)
                GUI.DrawTexture(rect, WeatherIcons.Get(face.Front));
            GUI.color = Color.white;
        }
    }

    /// <summary>What the panel knows on one tick.</summary>
    private sealed class State
    {
        internal Map? Map;
        internal int Tick = -1;
        internal SkyReadout Sky;
        internal CloudType Cloud;
        internal SkyPrecipVisual Falls;
        internal bool Aurora, Locked;
        internal string SkyTitle = "", ThirdTitle = "";
        internal readonly List<string> Others = [];
    }

    private static readonly State state = new();
    private static readonly Box windBox = new(), skyBox = new(), thirdBox = new();
    private static readonly List<GameCondition> conditions = [];
    private static readonly Func<string> windTip = WindTip, skyTip = SkyTip, thirdTip = ThirdTip;
    private static readonly StringBuilder words = new();
    private static Vector2? grabbed;
    private static bool moved, failed;

    /// <summary>The cloud the panel shows now.</summary>
    internal static CloudType Cloud => state.Cloud;

    /// <summary>The rain or snow the panel shows now.</summary>
    internal static SkyPrecipVisual Falls => state.Falls;

    /// <summary>True while the panel sits in its corner, so the Learning Helper must start below it.</summary>
    private static bool Docked => LocalWeatherMod.Settings is { HasCustomSkyHudPosition: false } && Shown(Find.CurrentMap, out _);

    /// <summary>Called from the Learning Helper in place of its own top edge.</summary>
    internal static float LearningTop(float top) => Docked ? Margin + Height + 6f : top;

    internal static void Reset()
    {
        ResetDrag();
        failed = false;
        (state.Map, state.Tick) = (null, -1);
        state.Others.Clear();
    }

    internal static void ResetDrag()
    {
        if (grabbed != null && moved)
            LocalWeatherMod.Settings.Write();
        (grabbed, moved) = (null, false);
    }

    private static bool Shown(Map? map, out WeatherAccess access)
    {
        access = default;
        if (failed || map == null || !LiveAtmosphere.Active || !WorldRendererUtility.DrawingMap || Find.UIRoot.screenshotMode.FiltersCurrentEvent ||
            LocalWeatherMod.Settings is not { ShowWeatherPreview: true, IsApiOnly: false } || !AtmosphereColonies.Controls(map, out _))
            return false;
        access = WeatherInformation.Ask(map.Tile, WeatherSection.Summary);
        return access.Kind != WeatherAccessKind.Hidden;
    }

    internal static void OnGUI(Map? map)
    {
        try
        {
            if (Shown(map, out WeatherAccess access))
                Draw(map!, access);
            else
                ResetDrag();
        }
        catch (Exception exception)
        {
            // The panel only shows the weather, so the weather itself carries on.
            failed = true;
            Log.Warning($"[Local Weather] The sky panel stopped for this session. The weather is not affected. {exception}");
        }
    }

    private static void Draw(Map map, in WeatherAccess access)
    {
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        Vector2 at = settings.HasCustomSkyHudPosition ? new(settings.SkyHudX, settings.SkyHudY) : new(Verse.UI.screenWidth - Margin - Width, Margin);
        at.x = Mathf.Clamp(at.x, 0f, Mathf.Max(0f, Verse.UI.screenWidth - Width));
        at.y = Mathf.Clamp(at.y, 0f, Mathf.Max(0f, Verse.UI.screenHeight - Height));
        Rect panel = new(at.x, at.y, Width, Height);
        Move(panel, settings);
        if (Event.current.type != EventType.Repaint)
            return;

        Color colour = GUI.color;
        try
        {
            GUI.color = Color.white;
            Widgets.DrawMenuSection(panel);
            GUI.color = Color.white;
            if (access.Kind == WeatherAccessKind.Locked)
            {
                GUI.DrawTexture(new Rect(panel.center.x - 22f * Size, panel.center.y - 24f * Size, 44f * Size, 48f * Size), WeatherIcons.Get("padlock"));
                if (Hovered(panel))
                    TooltipHandler.TipRegion(panel, new TipSignal(WeatherInformation.Reason(access), TipId));
                return;
            }
            if (!ReferenceEquals(state.Map, map) || state.Tick != GenTicks.TicksGame)
                Read(map);
            Rect wind = new(panel.x + Gap, panel.y + Gap, Icon, Icon), sky = wind, third = wind;
            sky.x += Icon + Gap;
            third.x += 2f * (Icon + Gap);
            windBox.DrawGlow(wind);
            skyBox.DrawGlow(sky);
            thirdBox.DrawGlow(third);
            windBox.Draw(wind);
            skyBox.Draw(sky);
            thirdBox.Draw(third);
            if (!Hovered(panel))
                return;
            TooltipHandler.TipRegion(wind, new TipSignal(windTip, TipId + 1));
            TooltipHandler.TipRegion(sky, new TipSignal(skyTip, TipId + 2));
            TooltipHandler.TipRegion(third, new TipSignal(thirdTip, TipId + 3));
        }
        finally
        {
            GUI.color = colour;
        }
    }

    private static bool Hovered(Rect panel) => grabbed == null && Mouse.IsOver(panel) && Find.WindowStack.GetWindowAt(Event.current.mousePosition) == null;

    private static Face SkyFace()
    {
        string? cloud = SkyIcons.Cloud(state.Cloud, state.Sky.IsNight, state.Falls != SkyPrecipVisual.None && !state.Sky.Sunshower), falls = SkyIcons.Fall(state.Falls);
        if (state.Aurora && falls == null)
            return new("aurora");
        return cloud == null && falls == null ? new(state.Sky.IsNight ? "clear_night" : "clear") : new("sky", falls, cloud ?? "cloud-nimbostratus");
    }

    private static void Move(Rect panel, LocalWeatherSettings settings)
    {
        Event e = Event.current;
        if (e.type == EventType.MouseDown && panel.Contains(e.mousePosition) && Find.WindowStack.GetWindowAt(e.mousePosition) == null)
        {
            if (e.button == 0)
                (grabbed, moved) = (e.mousePosition - panel.position, false);
            else if (e.button == 1 && settings.HasCustomSkyHudPosition)
            {
                (grabbed, moved) = (null, false);
                settings.ResetSkyHudPosition();
                settings.Write();
            }
            // Clicks on the panel never reach the map behind it.
            e.Use();
        }
        else if (grabbed is { } offset && e.type == EventType.MouseDrag && e.button == 0)
        {
            Vector2 to = e.mousePosition - offset;
            settings.SkyHudX = Mathf.Clamp(to.x, 0f, Mathf.Max(0f, Verse.UI.screenWidth - Width));
            settings.SkyHudY = Mathf.Clamp(to.y, 0f, Mathf.Max(0f, Verse.UI.screenHeight - Height));
            moved = true;
            e.Use();
        }
        else if (grabbed != null && e.rawType == EventType.MouseUp)
            ResetDrag();
    }

    private static void Read(Map map)
    {
        if (!AtmosphereColonies.Controls(map, out WeatherSource? source))
            return;
        long tick = GenTicks.TicksAbs;
        WeatherMoment now = source.HourAt(tick);
        StormLook look = LiveStorms.Resolve(map, source, now);
        AuthoritySnapshot authority = AtmosphereAuthority.Read(map);
        WeatherManager weather = map.weatherManager;
        WeatherDef current = weather.CurWeatherPerceived;      // what the game itself names on screen
        bool yielding = authority.Mode == AuthorityMode.Yielding, held = authority.Mode == AuthorityMode.Held;
        // Keep the hourly sky and resolved precipitation. The compass follows the same live wind as falling rain.
        WeatherMoment live = source.At(tick);
        WeatherMoment display = now with { LocalMs = live.LocalMs, LocalFrom = live.LocalFrom };
        // A winter storm's signs show here and not on the map, so the panel shows the high cloud that makes them, not a scrap of lower cloud.
        WinterSigns signs = WinterSky.Signs(map);
        if (signs.Ring >= WinterSigns.Seen)
            display = display with { Low = 0f, Mid = 0f, Heaped = 0f, High = Mathf.Max(display.High, CloudTypes.Sheet) };
        else if (signs.Streaks >= WinterSigns.Seen)
            display = display with { Low = 0f, Mid = 0f, Heaped = 0f, High = CloudTypes.Streaks + .03f };
        SkyReadout sky = SkyReadout.Evaluate(display, look, Control(authority.Mode), Reason(authority.Reason), Style, weather.RainRate, weather.SnowRate);

        // Opening another map, or this one for the first time, is not a change of weather.
        bool fresh = !ReferenceEquals(state.Map, map);
        (state.Map, state.Tick, state.Sky) = (map, GenTicks.TicksGame, sky);
        SkyIcon wind = SkyIcons.Wind(sky);
        windBox.Show(new(wind.Name, WeatherIcons.MarkName(wind.Mark)), false, fresh);
        bool fog;
        if (yielding)
            (state.Cloud, state.Falls, fog) = SkyIcons.Given(current.defName, current.rainRate, current.snowRate);
        else
            (state.Cloud, state.Falls, fog) = (sky.LeadingCloud, sky.Precip, now.Sign == "mist");
        bool coming = !yielding && SkyIcons.StillComing(state.Falls, current.rainRate, current.snowRate);
        if (coming)
            state.Falls = SkyPrecipVisual.None;
        state.SkyTitle = yielding || coming && sky.CloudNameKey.Length == 0 ? current.LabelCap
            : (coming ? sky.CloudNameKey : sky.HeadlineKey).Translate();
        state.Locked = yielding || held;

        // The worst warning gets the box. Its tooltip names the others.
        string? worst = null;
        string title = "";
        state.Others.Clear();
        state.Aurora = false;
        void Warn(string? icon, string name)
        {
            if (icon == null || name == title || state.Others.Contains(name))
                return;
            if (SkyIcons.Rank(icon) > SkyIcons.Rank(worst))
            {
                if (worst != null)
                    state.Others.Add(title);
                (worst, title) = (icon, name);
            }
            else
                state.Others.Add(name);
        }

        if (yielding)
            Warn(SkyIcons.Weather(current.defName) ?? (IsUnknownDanger(current) ? "alert" : null), current.LabelCap);
        else if (!held)
            Warn(SkyIcons.Storm(look), sky.HeadlineKey.Translate());
        if (now.InWinter && ScheduledWeather.LiveStorms)
            Warn("deep_low", "LocalWeather_WinterStorm".Translate());
        if (TyphoonTornado.Def is { } tornado && map.listerThings.ThingsOfDef(tornado).Count > 0)
            Warn("tornado", tornado.LabelCap);
        if (ThingDefOf.SeasonalFlood != null && RiverFlood.IsActive(map))
            Warn("flood", ThingDefOf.SeasonalFlood.LabelCap);
        string? adjusted = null;
        conditions.Clear();
        try
        {
            map.gameConditionManager.GetAllGameConditionsAffectingMap(map, conditions);
            foreach (GameCondition condition in conditions)
            {
                if (condition.HiddenByOtherCondition(map))
                    continue;
                string name = condition.def.defName;
                state.Aurora |= name == "Aurora";
                if (name == "ClimateAdjustment")
                    adjusted = condition.LabelCap;
                Warn(SkyIcons.Condition(name), condition.LabelCap);
            }
        }
        finally
        {
            conditions.Clear();
        }

        skyBox.Show(SkyFace(), false, fresh);
        if (worst != null)
        {
            state.ThirdTitle = title;
            thirdBox.Show(new(worst, null, state.Locked ? "mark-locked" : null), true, fresh);
            return;
        }
        SkyIcon third = SkyIcons.Everyday(state.Falls, held, fog, map.mapTemperature.OutdoorTemp);
        bool tempAdjusted = adjusted != null && third.Name is "temperature" or "freezing";
        state.Locked |= tempAdjusted;
        state.ThirdTitle = yielding ? current.LabelCap
            : held || state.Falls != SkyPrecipVisual.None || fog ? sky.HeadlineKey.Translate()
            : tempAdjusted ? adjusted! : "";
        if (tempAdjusted && state.ThirdTitle != adjusted && !state.Others.Contains(adjusted!))
            state.Others.Add(adjusted!);
        thirdBox.Show(new(third.Name, WeatherIcons.MarkName(third.Mark), state.Locked ? "mark-locked" : null), false, fresh);
    }

    // The game's own weather all has an icon or is harmless. A mod's is a warning only when it says it is bad.
    private static bool IsUnknownDanger(WeatherDef weather) =>
        weather.modContentPack is { IsOfficialMod: false } && (int)weather.favorability < 2 && weather.rainRate <= 0f && weather.snowRate <= 0f;

    private static SkyCloudStyle Style =>
        WeatherInformation.PlayerTechLevel is TechLevel.Animal or TechLevel.Neolithic or TechLevel.Medieval ? SkyCloudStyle.Everyday : SkyCloudStyle.Official;

    private static SkyControl Control(AuthorityMode mode) => mode switch
    {
        AuthorityMode.Held => SkyControl.Held,
        AuthorityMode.Yielding => SkyControl.Yielding,
        _ => SkyControl.Controlled,
    };

    private static SkyControlReason Reason(AuthorityReason reason) => reason switch
    {
        AuthorityReason.ExternalWeatherMod => SkyControlReason.ExternalWeatherMod,
        AuthorityReason.MissingWeatherDef => SkyControlReason.MissingWeatherDef,
        AuthorityReason.Tutorial => SkyControlReason.Tutorial,
        AuthorityReason.ForcedWeather => SkyControlReason.ForcedWeather,
        AuthorityReason.AnomalyBrightness => SkyControlReason.AnomalyBrightness,
        AuthorityReason.LargeFire => SkyControlReason.LargeFire,
        AuthorityReason.RainBan => SkyControlReason.RainBan,
        AuthorityReason.Drought => SkyControlReason.Drought,
        AuthorityReason.ConditionVeto => SkyControlReason.ConditionVeto,
        _ => SkyControlReason.None,
    };

    // Tooltips

    private static string WindTip()
    {
        SkyReadout sky = state.Sky;
        string strength = sky.WindStrengthKey.Translate();
        Title(sky.WindOctant < 0 ? strength
            : "LocalWeather_SkyWindFrom".Translate(strength, ("LocalWeather_WindDirection" + sky.WindOctant).Translate()));
        if (sky.WindShifted)
            words.Append("LocalWeather_SkyWindShift".Translate()).AppendLine();
        return Finish();
    }

    private static string SkyTip()
    {
        SkyReadout sky = state.Sky;
        Title(state.SkyTitle);
        string cloud = sky.CloudNameKey.Length > 0 ? sky.CloudNameKey.Translate() : "";
        if (cloud.Length > 0 && cloud != state.SkyTitle)
            words.Append(cloud).AppendLine();
        if (sky.UpperCloudNameKey.Length > 0)
            words.Append("LocalWeather_SkyAbove".Translate(sky.UpperCloudNameKey.Translate())).AppendLine();
        words.AppendLine().Append(sky.WatchKey.Translate()).AppendLine().AppendLine().Append(sky.ChangeKey.Translate()).AppendLine();
        return Finish();
    }

    private static string ThirdTip()
    {
        string outdoors = "LocalWeather_SkyOutdoors".Translate(state.Map!.mapTemperature.OutdoorTemp.ToStringTemperature("F0"));
        Title(state.ThirdTitle.Length > 0 ? state.ThirdTitle : outdoors);
        if (state.ThirdTitle.Length > 0)
            words.Append(outdoors).AppendLine();
        if (state.Others.Count > 0)
            words.Append("LocalWeather_SkyAlso".Translate(state.Others.ToCommaList())).AppendLine();
        if (state.Sky.OverrideReasonKey.Length > 0)
            words.Append(state.Sky.OverrideReasonKey.Translate()).AppendLine();
        return Finish();
    }

    private static void Title(string text) => words.Clear().Append(text.Colorize(ColoredText.TipSectionTitleColor)).AppendLine();

    private static string Finish() =>
        words.AppendLine().Append("LocalWeather_SkyHudHint".Translate().ToString().Colorize(ColoredText.SubtleGrayColor)).ToString();
}
