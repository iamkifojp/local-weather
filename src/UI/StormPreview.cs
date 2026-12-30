// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather;

/// <summary>One selected or pinned site. Keep its climate separate from the dated local outlook.</summary>
internal sealed class StormPreview(PlanetTile tile)
{
    private readonly bool typhoons = ScheduledWeather.TyphoonTrial;
    private readonly bool enabled = ScheduledWeather.IsActive;
    // The landing screen speaks for whichever weather the game will have.
    private readonly (bool Applies, bool Storms, bool Typhoons) live = (SiteForecast.Applies, ScheduledWeather.LiveStorms, ScheduledWeather.LiveTyphoons);
    private readonly bool seaWind = WindTab.Read(tile).Scores is { Exposure: > 0 };
    private readonly long offset = GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(tile).x);
    internal readonly string ClimateText = Climate(tile);
    private long midnight = long.MinValue;
    private long grace;
    private List<StormEpisode> episodes = [];
    private List<TyphoonPass> passes = [];
    private bool available;
    private Outlook? last;
    private string text = "";

    internal bool Matches => enabled == ScheduledWeather.IsActive && typhoons == ScheduledWeather.TyphoonTrial &&
        live == (SiteForecast.Applies, ScheduledWeather.LiveStorms, ScheduledWeather.LiveTyphoons);

    private static string Climate(PlanetTile tile)
    {
        if (SiteForecast.Applies || !ScheduledWeather.IsActive) return "";
        if (!TileStormClimate.TryGet(tile, out var c)) return "LocalWeather_StormUnknown".Translate();
        var all = c.Spring.Active | c.Summer.Active | c.Autumn.Active | c.Winter.Active;
        var lines = new List<string>();
        void Add(StormFamilies family, string key)
        {
            if ((all & family) != 0) lines.Add(key.Translate());
        }
        Add(StormFamilies.Thunder, (c.Spring.Active & c.Summer.Active & c.Autumn.Active & c.Winter.Active &
            StormFamilies.Thunder) != 0 ? "LocalWeather_ThunderYear" : "LocalWeather_ThunderWarm");
        Add(StormFamilies.Monsoon, "LocalWeather_MonsoonSeason");
        Add(StormFamilies.MarineRain, WindTab.Read(tile).Scores is { Exposure: > 0 }
            ? "LocalWeather_MarineFronts" : "LocalWeather_LandFronts");
        Add(StormFamilies.CoastalSnow, "LocalWeather_SnowCoast");
        Add(StormFamilies.InlandSnow, (all & StormFamilies.Blizzard) != 0
            ? "LocalWeather_InlandBlizzard" : "LocalWeather_InlandSnow");
        Add(StormFamilies.Squall, "LocalWeather_SummerSqualls");
        Add(StormFamilies.DryLightning, "LocalWeather_LightningFires");
        Add(StormFamilies.Dust, "LocalWeather_DesertWind");
        Add(StormFamilies.Settled, "LocalWeather_ClearSpells");
        var risk = ScheduledWeather.TyphoonTrial ? TileTyphoons.RiskAt(tile) : TyphoonRisk.None;
        if (risk != TyphoonRisk.None)
            lines.Add((risk == TyphoonRisk.Rare ? "LocalWeather_RareTyphoons" : "LocalWeather_WarmSeas").Translate());
        if (lines.Count == 0) return "";
        return "LocalWeather_StormClimate".Translate() + "\n" + string.Join(" ", lines);
    }

    // Refresh the calendars once per local day. Check map conditions and exact stage boundaries every draw.
    internal string Read()
    {
        if (TileTyphoons.BeforeLanding && LandingPlanet.Applies) return LiveLanding();
        if (LiveAtmosphere.Active) return LiveOutlook();
        if (!enabled) return "";
        if (TileTyphoons.BeforeLanding) return Landing();
        if (Current.ProgramState != ProgramState.Playing) return "";
        long now = GenTicks.TicksAbs;
        long today = FloorDiv(now + offset, Day) * Day - offset;
        long spared = typhoons ? TileTyphoons.GraceKey : 0;
        if (today != midnight || grace != spared)
        {
            midnight = today;
            grace = spared;
            last = null;
            available = !StormStagePatch.HasOtherOwner() &&
                ScheduledWeather.TryPlan(tile, today, today + 2 * Day, out episodes);
            passes = available && typhoons ? TileTyphoons.Reaching(tile, today, today + 2 * Day) : [];
        }
        if (!available) return "";
        Map? map = Current.Game.FindMap(tile);
        var tropical = TyphoonSchedule.Outlook(passes, now);
        var current = tropical.Current?.At(now) ?? TyphoonStage.None;
        var next = tropical.Next;
        // A track crossing the tile does not guarantee that the map accepted the weather.
        // Recheck the live stage on every draw, even when the calendar has not changed.
        bool running = ScheduledWeather.TryGetActiveEffect(map, out var storm) &&
            storm.StageStart <= now && now < storm.StageEnd;
        bool blocked = map != null && (Blocked(map) ||
            (current != TyphoonStage.None && (!running || storm.Type != StormType.Typhoon)) ||
            (!running && ScheduledWeather.Current(map) is { } stage && stage.Start <= now && now < stage.End));
        var ordinary = blocked ? null : NextOrdinary(now);
        var active = !blocked && running && storm.Type != StormType.Typhoon ? storm.Weather : (StormWeather?)null;
        var state = new Outlook(blocked, active, ordinary, current, next);
        if (last != state)
        {
            last = state;
            text = Describe(state);
        }
        return text;
    }

    private long landing = long.MinValue;

    /// <summary>
    /// What the ship sees for a landing here. The starting screen's date belongs to the selected tile, so a pinned one
    /// says nothing.
    /// </summary>
    private string Landing()
    {
        if (!typhoons || tile != Current.Game.InitData.startingTile) return "";
        long now = GenTicks.TicksAbs;
        if (landing == now) return text;
        landing = now;
        text = "";
        if (StormStagePatch.HasOtherOwner()) return text;
        var lines = new List<string>();
        if (!TileStormReader.TryRead(tile, out var inputs, out _)) return text;
        bool rain = inputs.Supported.HasFlag(StormPotential.Monsoon);
        long horizon = now + TyphoonWorldLayer.MostAhead * Hour;
        foreach (var pass in TileTyphoons.Between(tile, now, horizon))
        {
            // The preview ends with its rain. Only clearing weather follows.
            if (pass.Formed > now || pass.Arrival > horizon || pass.Rain.End <= now) continue;
            // The path crosses a biome without rain, but its weather cannot show the storm. Promise neither.
            if (!rain) return text;
            lines.Add(LandingLine(pass.Rain.CoreStart < pass.Rain.CoreEnd, pass.Arrival - now));
        }
        // Say nothing about a storm that isn't coming (owner decision). Most sites never see one.
        if (lines.Count == 0) return text;
        lines.Add("LocalWeather_LandingNote".Translate());
        return text = string.Join("\n", lines);
    }

    private static string LandingLine(bool strong, long wait) => wait < Hour / 2
        ? (strong ? "LocalWeather_LandingStrongNow" : "LocalWeather_LandingWeakNow").Translate()
        : (strong ? "LocalWeather_LandingStrong" : "LocalWeather_LandingWeak").Translate(((int)wait).ToStringTicksToPeriod(allowSeconds: false));

    // The same storms and hours the colony will get, once the planet is ready.
    private string LiveLanding()
    {
        if (!(ScheduledWeather.LiveStorms || ScheduledWeather.LiveTyphoons) || tile != Current.Game.InitData.startingTile) return "";
        long now = GenTicks.TicksAbs;
        if (landing == now) return text;
        if (LandingPlanet.Ready() == null)
            return LandingPlanet.Applies ? "LocalWeather_LandingWaitStorms".Translate() : "";
        landing = now;
        text = "";
        if (StormStagePatch.HasOtherOwner() || LandingPlanet.Hours(tile, now) is not { } hours) return text;
        var lines = new List<string>();
        if (ScheduledWeather.LiveTyphoons)
            foreach (var storm in TyphoonApproach.Within(hours, now, TyphoonWorldLayer.MostAhead))
                lines.Add(LandingLine(storm.Strong, storm.Arrival - now));
        int typhoons = lines.Count;
        if (ScheduledWeather.LiveStorms)
            foreach (var storm in WinterApproach.Within(hours, now, TyphoonWorldLayer.MostAhead))
                lines.Add(storm.Arrival - now < Hour / 2 ? "LocalWeather_LandingWinterNow".Translate()
                    : "LocalWeather_LandingWinter".Translate(((int)(storm.Arrival - now)).ToStringTicksToPeriod(allowSeconds: false)));
        if (lines.Count == 0) return text;
        bool winter = lines.Count > typhoons;
        if (typhoons > 0)
            lines.Add("LocalWeather_LandingNote".Translate());
        if (winter)
            lines.Add("LocalWeather_LandingNoteWinter".Translate());
        return text = string.Join("\n", lines);
    }

    private readonly TyphoonApproach.Cache approach = new(Hour);
    private readonly WinterApproach.Cache winter = new(Hour);
    private bool? toldBlocked;

    // From the hours the colony will live through, in words that leave room for surprises. A typhoon is only named once warned of.
    private string LiveOutlook()
    {
        if (Current.Game.FindMap(tile) is not { } map || !AtmosphereColonies.Controls(map, out var source)) return "";
        var authority = AtmosphereAuthority.Read(map);
        if (authority.Reason == AuthorityReason.ExternalWeatherMod) return "";
        long now = GenTicks.TicksAbs;
        bool blocked = authority.Mode != AuthorityMode.Controlled;
        if (!(approach.Refresh(source, now) | winter.Refresh(source, now)) && toldBlocked == blocked) return text;
        toldBlocked = blocked;
        midnight = FloorDiv(now + offset, Day) * Day - offset;
        if (blocked)
            return text = "LocalWeather_LocalOutlook".Translate() + "\n" + "LocalWeather_StormBlocked".Translate();

        // A new colony's weather is softened for eight days. Later hours are not, even when read before then.
        long softened = now - Find.TickManager.TicksSinceSettle + 8L * Day;
        bool sand = KnownWeather.ForStage(StormWeather.Sandstorm) != null;
        float? same = tile.Tile.PrimaryBiome.constantOutdoorTemperature;
        HourKind Kind(long tick)
        {
            WeatherMoment m = source.HourAt(tick);
            float celsius = tick <= now ? map.mapTemperature.OutdoorTemp :
                same ?? GenTemperature.GetTemperatureFromSeasonAtTile((int)tick, tile) + m.AnomalyC;
            return SiteClimate.Kind(m, source.Place, celsius, early: System.Math.Max(tick, now) < softened, sand);
        }
        var outlook = SiteOutlook.Read(source, now, midnight + 2 * Day, Kind);
        var lines = new List<string>();
        WeatherMoment moment = source.HourAt(now);
        TyphoonApproach? coming = ScheduledWeather.LiveTyphoons && approach.Value is { } near &&
            near.Arrival - 12 * Hour <= now ? near : null;
        if (ScheduledWeather.LiveTyphoons && moment.InTyphoon)
            lines.Add((moment.EyeClear > 0 ? "LocalWeather_PassageEye" : moment.LocalMs >= TyphoonApproach.GaleMs ? "LocalWeather_PassageCore" :
                "LocalWeather_PassageOuter").Translate());
        else if (ScheduledWeather.LiveStorms && moment.InWinter)
            lines.Add("LocalWeather_PassageWinter".Translate());
        if (!moment.InTyphoon && outlook.Now != HourKind.Dry)
            lines.Add(outlook.Ends is { } ends
                ? "LocalWeather_OutlookEases".Translate(("LocalWeather_Outlook" + outlook.Now).Translate(), Window(ends))
                : "LocalWeather_OutlookLasts".Translate(("LocalWeather_Outlook" + outlook.Now).Translate()));
        if (coming is { } typhoon)
            lines.Add((typhoon.HasEye(source) ? "LocalWeather_TyphoonEyeDue" : typhoon.Strong ? "LocalWeather_TyphoonCoreDue" : "LocalWeather_TyphoonDue")
                .Translate(Window(typhoon.Arrival)));
        if (ScheduledWeather.LiveStorms && winter.Value is { } low && low.Warning <= now)
            lines.Add("LocalWeather_WinterDue".Translate(Window(low.Arrival)));
        // The typhoon's own line already covers its rain.
        if (outlook.Next != HourKind.Dry && (coming == null || outlook.Starts < coming.Value.Arrival))
            lines.Add("LocalWeather_OutlookLikely".Translate(("LocalWeather_Outlook" + outlook.Next).Translate(), Window(outlook.Starts)));
        else if (lines.Count == 0 && outlook.Known)
            lines.Add("LocalWeather_OutlookDry".Translate());
        return text = lines.Count == 0 ? "" : "LocalWeather_LocalOutlook".Translate() + "\n" + string.Join("\n", lines);
    }

    private static bool Blocked(Map map)
    {
        if (map.weatherDecider.ForcedWeather != null || TutorSystem.TutorialMode ||
            (ModsConfig.AnomalyActive && map.gameConditionManager.BrightnessChanging)) return true;
        foreach (var condition in map.gameConditionManager.ActiveConditions)
            if (condition.def.preventRain) return true;
        return false;
    }

    private StormEpisode? NextOrdinary(long now)
    {
        foreach (var episode in episodes)
        {
            if (episode.Start <= now || StormSchedule.At(episodes, episode.Start)?.Episode != episode.Id) continue;
            // Only an already warned typhoon may change what the player sees here.
            bool covered = false;
            foreach (var pass in passes)
                if (pass.Warning <= now && pass.Arrival <= episode.Start && episode.Start < pass.Departure)
                {
                    covered = true;
                    break;
                }
            if (covered) continue;
            var first = KnownWeather.ForStage(episode.Stages[0].Weather);
            if (first == null) continue;
            if ((int)first.favorability < 2 && episode.Start < (long)Find.TickManager.gameStartAbsTick +
                Find.TickManager.SettleTick + 8 * Day) continue;
            return episode;
        }
        return null;
    }

    private readonly record struct Outlook(bool Blocked, StormWeather? Active, StormEpisode? Ordinary,
        TyphoonStage Current, TyphoonPass? Next);

    private string Describe(Outlook state)
    {
        var lines = new List<string>();
        if (state.Blocked)
            lines.Add("LocalWeather_StormBlocked".Translate());
        else
        {
            if (state.Current != TyphoonStage.None)
                lines.Add(("LocalWeather_Passage" + state.Current).Translate());
            else if (state.Active is { } weather && KnownWeather.ForStage(weather) is { } def)
                lines.Add("LocalWeather_StormNow".Translate(def.LabelCap));
            if (state.Next is { } next)
            {
                string key = next.Eye ? "LocalWeather_TyphoonEyeDue" :
                    next.Rain.CoreStart == next.Rain.CoreEnd ? "LocalWeather_TyphoonDue" : "LocalWeather_TyphoonCoreDue";
                lines.Add(key.Translate(Window(next.Arrival)));
            }
            if (state.Ordinary is { } e)
            {
                string upcoming = e.Type == StormType.Marine && !seaWind
                    ? "LocalWeather_UpcomingLandFront"
                    : "LocalWeather_Upcoming" + e.Type;
                lines.Add("LocalWeather_StormDue".Translate(upcoming.Translate(), Window(e.Start)));
            }
            else if (ClimateText.Length > 0 && lines.Count == 0)
                lines.Add("LocalWeather_NoEpisodes".Translate());
        }
        if (lines.Count == 0) return "";
        return "LocalWeather_LocalOutlook".Translate() + "\n" + string.Join("\n", lines);
    }

    private string Window(long start)
    {
        long local = start - midnight;
        string part = (local % Day / (6 * Hour)) switch
        {
            0 => "BeforeDawn", 1 => "Morning", 2 => "Afternoon", _ => "Evening"
        };
        return ("LocalWeather_" + (local < Day ? "Today" : "Tomorrow") + part).Translate();
    }
}
