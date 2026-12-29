// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;

namespace PlanetsmithLocalWeather.Tests;

internal static class SkyReadoutChecks
{
    internal static void Check()
    {
        static void Assert(bool ok, string msg)
        {
            if (!ok)
                throw new Exception($"SkyReadout: {msg}");
        }

        static WeatherMoment Moment(
            FallingKind falling = FallingKind.None, string sign = "clear", float mm = 0f,
            float windMs = 2f, float windFrom = 270f, float low = 0f, float mid = 0f, float high = 0f,
            float cover = 0f, float dark = 0f, float heaped = 0f, float depth = 0f, float sun = 0.6f,
            float localMs = 2f, float localFrom = 270f, bool inTyphoon = false, float highMs = 15f) =>
            new(falling, sign, -1, 0f, mm, windMs, windFrom, low, mid, high, cover, dark, heaped, depth, sun, 0f,
                localMs, localFrom, inTyphoon, highMs);

        // 1. All 10 official + everyday cloud keys exist and are distinct.
        var official = new HashSet<string>();
        var everyday = new HashSet<string>();
        for (int i = 1; i <= 10; i++)
        {
            var type = (CloudType)i;
            string ok = SkyReadout.CloudKey(type, SkyCloudStyle.Official);
            string ek = SkyReadout.CloudKey(type, SkyCloudStyle.Everyday);
            Assert(ok.StartsWith("LocalWeather_CloudOfficial_") && official.Add(ok), $"bad/dup official key for {type}");
            Assert(ek.StartsWith("LocalWeather_CloudEveryday_") && everyday.Add(ek), $"bad/dup everyday key for {type}");
        }
        Assert(SkyReadout.CloudKey(CloudType.Clear, SkyCloudStyle.Official) == "", "Clear official key should be empty");
        Assert(SkyReadout.CloudKey(CloudType.Clear, SkyCloudStyle.Everyday) == "", "Clear everyday key should be empty");

        // The three HUD boxes. Rain beats temperature, and lightning a new colony is spared is no warning.
        for (int i = 1; i <= 10; i++)
            Assert(SkyIcons.Cloud((CloudType)i, false) != null && SkyIcons.Cloud((CloudType)i, true) != null, $"no icon for {(CloudType)i}");
        Assert(SkyIcons.Everyday(SkyPrecipVisual.NormalRain, false, true, 35f) == new SkyIcon("rain"), "rain before fog and heat");
        Assert(SkyIcons.Everyday(SkyPrecipVisual.None, true, true, 35f) == new SkyIcon("no_rain"), "held before fog");
        Assert(SkyIcons.Everyday(SkyPrecipVisual.TaperingSnow, true, false, -5f) == new SkyIcon("snow", SkyMark.LessGood), "snow still fading while held");
        Assert(SkyIcons.Everyday(SkyPrecipVisual.None, false, false, 0f).Name == "freezing" && SkyIcons.Everyday(SkyPrecipVisual.None, false, false, 30f).Mark == SkyMark.MoreBad &&
            SkyIcons.Everyday(SkyPrecipVisual.None, false, false, 20f) == new SkyIcon("temperature"), "temperature steps");
        Assert(SkyIcons.Storm(new(StormType.Thunder, StormWeather.RainyThunderstorm, 1f, 1f)) == "thunder" &&
            SkyIcons.Storm(new(StormType.Thunder, StormWeather.Rain, 1f, 1f)) == null && SkyIcons.Storm(StormLook.None(StormWeather.Rain)) == null, "storm warnings");
        Assert(SkyIcons.Rank("typhoon") > SkyIcons.Rank("drought") && SkyIcons.Rank("drought") > SkyIcons.Rank(null), "warning order");
        Assert(SkyIcons.StillComing(SkyPrecipVisual.NormalRain, 0f, 0f) && !SkyIcons.StillComing(SkyPrecipVisual.NormalRain, 1f, 0f) &&
            !SkyIcons.StillComing(SkyPrecipVisual.TaperingRain, 0f, 0f) && !SkyIcons.StillComing(SkyPrecipVisual.None, 0f, 0f), "rain waits for the map");
        var windy = SkyReadout.Evaluate(Moment(localMs: 12f, localFrom: 350f), StormLook.None(StormWeather.Clear), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official);
        var still = SkyReadout.Evaluate(Moment(localMs: .2f), StormLook.None(StormWeather.Clear), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official);
        Assert(SkyIcons.Wind(windy) == new SkyIcon("N", SkyMark.ExtremeBad) && SkyIcons.Wind(still) == new SkyIcon("calm"), "wind icons");

        // 2. Day vs night: night suppresses UpperCloud, flips clear/grey/clearing, preserves WindShifted.
        WeatherMoment dayHigh = Moment(sign: "wind_turn", high: 0.45f, sun: 0.5f, localFrom: 270f);
        var rDay = SkyReadout.Evaluate(dayHigh, StormLook.None(StormWeather.Clear), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Everyday);
        Assert(rDay.UpperCloud == CloudType.Clear && rDay.LeadingCloud == CloudType.Cirrostratus, "day high leading");
        Assert(rDay.HeadlineKey == "LocalWeather_SkyHead_WindTurn" && rDay.WindShifted && !rDay.IsNight, "day wind turn");

        WeatherMoment dayWithBoth = Moment(sign: "puffs", low: 0.4f, heaped: 1f, high: 0.4f, sun: 0.5f, windFrom: 90f);
        var rBoth = SkyReadout.Evaluate(dayWithBoth, StormLook.None(StormWeather.Clear), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official);
        Assert(rBoth.LeadingCloud == CloudType.Cumulus && rBoth.UpperCloud == CloudType.Cirrostratus, "day upper cloud");

        var rNight = SkyReadout.Evaluate(dayWithBoth with { Sun = -0.1f, Sign = "wind_turn" }, StormLook.None(StormWeather.Clear), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official);
        Assert(rNight.UpperCloud == CloudType.Clear && rNight.IsNight, "night hides upper");
        Assert(rNight.HeadlineKey == "LocalWeather_SkyHead_WindTurnNight" && rNight.WindShifted, "night keeps wind turn");

        // The words match a cloud with gaps, a closed sheet and a small cloud beside the sun or stars.
        static string Head(in WeatherMoment m) =>
            SkyReadout.Evaluate(m, StormLook.None(StormWeather.Clear), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official).HeadlineKey;
        WeatherMoment heaps = Moment(sign: "grey", low: 0.65f, cover: 0.65f, heaped: 1f), rolls = heaps with { Heaped = 0f }, sheet = rolls with { Low = 0.8f, Cover = 0.8f };
        Assert(Head(heaps) == "LocalWeather_SkyHead_Mostly" && Head(rolls) == "LocalWeather_SkyHead_Mostly" &&
            Head(heaps with { Sun = -0.1f }) == "LocalWeather_SkyHead_MostlyNight" && Head(sheet) == "LocalWeather_SkyHead_Grey" &&
            Head(sheet with { Sun = -0.1f }) == "LocalWeather_SkyHead_GreyNight", "grey sky words");
        WeatherMoment scrap = Moment(low: 0.1f, cover: 0.1f);
        Assert(Head(scrap) == "LocalWeather_SkyHead_Few" && Head(scrap with { Sun = -0.1f }) == "LocalWeather_SkyHead_FewNight" &&
            Head(Moment()) == "LocalWeather_SkyHead_Clear", "small cloud words");
        // Rain keeps its own cloud and only loses the sun and moon.
        Assert(SkyIcons.Cloud(CloudType.Cumulus, false, true) == "cloud-cumulus-rain" && SkyIcons.Cloud(CloudType.Cumulus, true, true) == "cloud-cumulus-rain" &&
            SkyIcons.Cloud(CloudType.Cumulus, false) == "cloud-cumulus" && SkyIcons.Cloud(CloudType.Cumulonimbus, false, true) == "cloud-cumulonimbus", "raining clouds");

        // 3. Tapering sync (T3 rain-end lag fix).
        var clear = Moment(sign: "clearing", low: 0.1f);
        var taperRain = SkyReadout.Evaluate(clear, StormLook.None(StormWeather.Clear), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official, mapRainRate: 0.35f);
        Assert(taperRain.Precip == SkyPrecipVisual.TaperingRain && taperRain.HeadlineKey == "LocalWeather_SkyHead_TaperingRain", "tapering rain");
        var taperSnow = SkyReadout.Evaluate(clear, StormLook.None(StormWeather.Clear), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official, mapSnowRate: 0.25f);
        Assert(taperSnow.Precip == SkyPrecipVisual.TaperingSnow && taperSnow.HeadlineKey == "LocalWeather_SkyHead_TaperingSnow", "tapering snow");
        var noTaper = SkyReadout.Evaluate(clear, StormLook.None(StormWeather.Clear), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official, mapRainRate: 0.05f, mapSnowRate: 0.05f);
        Assert(noTaper.Precip == SkyPrecipVisual.None && noTaper.HeadlineKey == "LocalWeather_SkyHead_Clearing", "at threshold no taper");

        // 4. Precipitation & storm looks (including 3.0 mm/h heavy snow cutoff).
        Assert(SkyReadout.Evaluate(Moment(FallingKind.Rain, "rain", 1.5f, low: 0.8f, cover: 0.9f), StormLook.None(StormWeather.Rain), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official).Precip == SkyPrecipVisual.LightRain, "light rain");
        Assert(SkyReadout.Evaluate(Moment(FallingKind.Rain, "rain", 4f, low: 0.8f, cover: 0.9f), StormLook.None(StormWeather.Rain), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official).Precip == SkyPrecipVisual.NormalRain, "normal rain");
        Assert(SkyReadout.Evaluate(Moment(FallingKind.Rain, "rain", 9f, low: 0.9f, cover: 0.95f), StormLook.None(StormWeather.Rain), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official).Precip == SkyPrecipVisual.HeavyRain, "heavy rain");
        var sunshower = SkyReadout.Evaluate(Moment(FallingKind.Rain, "rain", 3f, low: 0.6f, cover: 0.6f, sun: 0.5f), StormLook.None(StormWeather.Rain), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official);
        Assert(sunshower.Sunshower && sunshower.HeadlineKey == "LocalWeather_SkyHead_Sunshower", "sunshower");

        Assert(SkyReadout.Evaluate(Moment(FallingKind.Snow, "rain", 2.9f, low: 0.8f), new(StormType.CoastalSnow, StormWeather.SnowGentle, 0.5f, 0.6f), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official).Precip == SkyPrecipVisual.LightSnow, "light snow below 3mm");
        Assert(SkyReadout.Evaluate(Moment(FallingKind.Snow, "rain", 3.0f, low: 0.8f), new(StormType.CoastalSnow, StormWeather.SnowHard, 0.5f, 1f), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official).Precip == SkyPrecipVisual.HeavySnow, "heavy snow at 3mm");
        Assert(SkyReadout.Evaluate(Moment(FallingKind.Snow, "rain", 4.0f, low: 0.9f, localMs: 8f), new(StormType.InlandSnow, StormWeather.SnowHard, 0.7f, 1f), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official).HeadlineKey == "LocalWeather_SkyHead_Whiteout", "whiteout");
        Assert(SkyReadout.Evaluate(Moment(FallingKind.Rain, "rain", 12f, low: 1f, inTyphoon: true), new(StormType.Typhoon, StormWeather.RainyThunderstorm, 1f, 1f), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official).HeadlineKey == "LocalWeather_SkyHead_Typhoon", "typhoon");
        Assert(SkyReadout.Evaluate(Moment(FallingKind.None, "clear", localMs: 9f), new(StormType.Dust, StormWeather.Sandstorm, 0.8f, 0.9f), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official).HeadlineKey == "LocalWeather_SkyHead_Dust", "dust");
        Assert(SkyReadout.Evaluate(Moment(FallingKind.None, "towers", low: 0.5f, heaped: 1f, depth: 0.5f), new(StormType.DryLightning, StormWeather.DryThunderstorm, 0.5f, 0.9f), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official).HeadlineKey == "LocalWeather_SkyHead_DryLightning", "dry lightning");

        // 5. Held and Yielding.
        var held = SkyReadout.Evaluate(Moment(FallingKind.Rain, "rain", 5f, low: 0.9f), StormLook.None(StormWeather.Rain), SkyControl.Held, SkyControlReason.Drought, SkyCloudStyle.Official);
        Assert(held.Badge == SkyBadge.Held && held.Precip == SkyPrecipVisual.None && held.OverrideReasonKey == "LocalWeather_SkyReason_Drought", "held drought");
        var yielding = SkyReadout.Evaluate(Moment(FallingKind.Snow, "rain", 5f, low: 0.9f), StormLook.None(StormWeather.SnowHard), SkyControl.Yielding, SkyControlReason.ForcedWeather, SkyCloudStyle.Official);
        Assert(yielding.Badge == SkyBadge.Yielding && yielding.LeadingCloud == CloudType.Clear && yielding.Precip == SkyPrecipVisual.None && yielding.OverrideReasonKey == "LocalWeather_SkyReason_ForcedWeather", "yielding forced");

        // What was falling when a ban began still shows until it has faded on the map.
        WeatherMoment shower = Moment(FallingKind.Rain, "rain", 5f, low: 0.9f);
        var banned = SkyReadout.Evaluate(shower, StormLook.None(StormWeather.Rain), SkyControl.Held, SkyControlReason.RainBan, SkyCloudStyle.Official, mapRainRate: 0.8f);
        Assert(banned.Badge == SkyBadge.Held && banned.Precip == SkyPrecipVisual.TaperingRain && banned.HeadlineKey == "LocalWeather_SkyHead_TaperingRain", "held while rain fades");
        Assert(held.HeadlineKey == "LocalWeather_SkyHead_Held", "held rain headline");

        // The colony's own temperature and age decide what falls, through the same steps the game uses.
        static SkyReadout Live(in WeatherMoment m, float celsius, bool early, SkyControl control = SkyControl.Controlled) =>
            SkyReadout.Evaluate(m, StormLooks.Of(m, WeatherTransitions.ResolveFalling(m.Falling, celsius), StormPlace.Usual, celsius, early, true),
                control, control == SkyControl.Held ? SkyControlReason.ConditionVeto : SkyControlReason.None, SkyCloudStyle.Official);
        WeatherMoment snowfall = Moment(FallingKind.Snow, "rain", 4f, low: 0.9f, cover: 0.95f);
        Assert(Live(shower, -3f, false).HeadlineKey == "LocalWeather_SkyHead_HeavySnow", "planned rain in a freezing colony");
        Assert(Live(snowfall, 4f, false) is { Precip: SkyPrecipVisual.NormalRain, HeadlineKey: "LocalWeather_SkyHead_SteadyRain" }, "planned snow in a mild colony");
        Assert(Live(snowfall, -5f, true).Precip == SkyPrecipVisual.LightSnow, "a new colony's heavy snow is gentle");
        Assert(Live(snowfall, -5f, false, SkyControl.Held).HeadlineKey == "LocalWeather_SkyHead_HeldSnow", "held snow headline");
        Assert(SkyReadout.Evaluate(Moment(localMs: 12f), new(StormType.Dust, StormWeather.Sandstorm, 0.8f, 0.9f), SkyControl.Held, SkyControlReason.ConditionVeto, SkyCloudStyle.Official).HeadlineKey == "LocalWeather_SkyHead_HeldDry", "held dry headline");

        // 6. Calm wind and octant wrap.
        var calm = SkyReadout.Evaluate(Moment(localMs: 0.3f, localFrom: float.NaN), StormLook.None(StormWeather.Clear), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official);
        Assert(calm.WindOctant == -1 && calm.WindStrengthKey == "LocalWeather_SkyWindCalm", "calm wind");
        var northWrap = SkyReadout.Evaluate(Moment(localMs: 4f, localFrom: 359f), StormLook.None(StormWeather.Clear), SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official);
        Assert(northWrap.WindOctant == 0 && northWrap.WindStrengthKey == "LocalWeather_SkyWindModerate", "north wrap");

        // 7. Zero allocations on the hot path.
        WeatherMoment hot = Moment(FallingKind.None, "puffs", low: 0.4f, heaped: 1f, high: 0.3f, localMs: 3.5f, localFrom: 180f);
        StormLook none = StormLook.None(StormWeather.Clear);
        _ = SkyReadout.Evaluate(hot, none, SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Everyday);
        long before = GC.GetAllocatedBytesForCurrentThread();
        int sink = 0;
        for (int i = 0; i < 10000; i++)
            sink += SkyReadout.Evaluate(hot, none, SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Everyday).WindOctant;
        Assert(GC.GetAllocatedBytesForCurrentThread() == before && sink > 0, "hot path allocated memory");
    }
}
