// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;

namespace PlanetsmithLocalWeather;

/// <summary>
/// One planet's new weather: its winds, moving highs and lows, and typhoons. Uses no game objects. Safe on any thread.
/// The same planet, place and year always give the same weather, whatever was asked first.
/// </summary>
internal sealed class AtmosphereWorld
{
    private static readonly string[] Signs =
        ["rain", "dark_bank", "towers", "veil", "streaks", "clearing", "wind_turn", "puffs", "mist", "grey", "clear"];

    private readonly AtmosphereSystems systems;
    private readonly AtmosphereStorms storms;
    private OrbitalFilter? orbital;

    internal int Seed { get; }

    /// <summary>What the check of this planet found, or null for an offline comparison without one.</summary>
    internal PlanetReport? Report { get; }
    internal (int Turned, int Eased, int Refused) Guards => storms.Guards;

    // Share the immutable wind fields without retaining the colony's moving systems.
    internal AtmosphereSystems PreviewSystems() => new(systems.Winds, Seed, systems.Rules, systems.MilderC);

    /// <summary>The planet as the game uses it, checked first.</summary>
    internal static AtmosphereWorld Checked(AtmosphereTiles tiles, int seed) => new(PlanetCheck.Run(tiles, seed), seed);

    private AtmosphereWorld(PlanetCheck check, int seed)
    {
        (Seed, Report, storms) = (seed, check.Report, check.Storms);
        systems = new(check.Winds, seed, milderC: check.Report.MilderC);
        storms.Rest();
    }

    /// <summary>The bare rules on exactly these values, for offline comparisons. The game uses <see cref="Checked"/>.</summary>
    internal AtmosphereWorld(AtmosphereTiles tiles, int seed, WindRules? rules = null)
    {
        Seed = seed;
        var winds = new AtmosphereWinds(AtmosphereGrid.Build(tiles), (rules ?? WindRules.Current).LevelSea);
        systems = new(winds, seed, rules);
        storms = new(winds, tiles, seed, rules);
        storms.Through(AtmosphereStormSite.ExpectedYears - 1);
        storms.Rest();
    }

    private AtmosphereWorld(AtmosphereWorld planet) =>
        (Seed, Report, systems, storms) = (planet.Seed, planet.Report, planet.PreviewSystems(), planet.storms);

    /// <summary>The same planet with its own working memory, so that reading other places never disturbs a colony.</summary>
    internal AtmosphereWorld Preview() => new(this);

    /// <summary>Typhoons a year that bring gales to a place, over as many years as its usual typhoon rain.</summary>
    internal double Gales(in AtmospherePlace place)
    {
        int found = 0;
        foreach (AtmosphereStorm storm in storms.Through(AtmosphereStormSite.ExpectedYears - 1))
            foreach (var hour in AtmosphereStormSite.Pass(storm, place.LongitudeDeg, place.LatitudeDeg))
                if (hour.WindMs >= TyphoonApproach.GaleMs)
                {
                    found++;
                    break;
                }
        return found / (double)AtmosphereStormSite.ExpectedYears;
    }

    /// <summary>Typhoon rain in an average year. Ask once for each place and pass it to <see cref="Year"/>.</summary>
    internal double Expected(in AtmospherePlace place) =>
        AtmosphereStormSite.Expected(storms.Through(AtmosphereStormSite.ExpectedYears - 1), place.LongitudeDeg, place.LatitudeDeg);

    /// <summary>Every hour of one year at a place, typhoons included.</summary>
    /// <param name="local">The colony's surroundings. Without them the local wind is the region's.</param>
    internal WeatherMoment[] Year(in AtmospherePlace place, double expected, int year, AtmosphereLocalWind? local = null)
    {
        SiteWeather site = AtmosphereWeather.Year(systems, place, year);
        var stormFrom = new double[AtmosphereSystems.YearHours];
        var stormHigh = new double[AtmosphereSystems.YearHours];
        var passages = new TyphoonPassage?[AtmosphereSystems.YearHours];
        var rainPassages = new TyphoonPassage?[AtmosphereSystems.YearHours];
        var (stormMm, stormMs) = AtmosphereStormSite.Year(storms.Through(year), place.LongitudeDeg, place.LatitudeDeg, year, stormFrom, passages, rainPassages, stormHigh);
        bool[] transitioning = TransitioningNear(storms.Through(year), place.LongitudeDeg, place.LatitudeDeg, year);
        WinterPassage?[] winter = WinterPassage.Year(systems.Between(site.FirstHour, site.FirstHour + site.Count), place.LongitudeDeg, place.LatitudeDeg, site.FirstHour, site.Count);
        double[] mm = AtmosphereStormSite.Combine(site.RainMm, stormMm, place.AnnualRainMm,
            place.AnnualRainMm * AtmosphereWeather.YearFactor(Seed, place, year), expected);
        double ordinaryShare = 1 - AtmosphereStormSite.Share(expected, place.AnnualRainMm).SetAside;
        SiteSky sky = site.Sky;
        var hours = new WeatherMoment[site.Count];
        for (int i = 0; i < hours.Length; i++)
        {
            FallingKind falling = site.Falling[i];
            double low = sky.Low[i], cover = sky.Cover[i], dark = sky.Dark[i], shade = sky.Shade[i];
            // Seen from the ground like any other high cloud: by day, through gaps in the low cloud.
            double high = Math.Max(sky.SeenHigh[i], sky.Sun[i] > .02 ? stormHigh[i] * Math.Clamp((1 - low - .15) / .3, 0, 1) : 0);
            string sign = Signs[Math.Min((int)sky.Sign[i], (int)(high >= .35 ? SkySign.Veil : high >= .12 ? SkySign.Streaks : SkySign.Clear))];
            if (mm[i] >= AtmosphereStormSite.LeastMm && stormMm[i] > 0)
            {
                if (falling == FallingKind.None)
                    falling = site.UsualC[i] + site.ChangeC[i] <= 1 ? FallingKind.Snow : FallingKind.Rain;
                // The thick low cloud of a typhoon's rain, darker the harder it rains.
                double heavy = Math.Min(1, mm[i] / 10);
                (low, cover, dark, shade) = (Math.Max(low, .9), 1, Math.Max(dark, .5 + .5 * heavy), Math.Max(shade, .55 + .2 * heavy));
                sign = Signs[0];
            }
            // Typhoon wind is not sheltered. It is worked out for the place itself.
            bool inTyphoon = stormMs[i] > 0 || (mm[i] >= AtmosphereStormSite.LeastMm && stormMm[i] > 0);
            var (ms, from) = local?.At(site.FirstHour + i, site.WindMs[i], site.WindFrom[i], cover, site.UsualC[i]) ??
                (site.WindMs[i], site.WindFrom[i]);
            hours[i] = new(falling, sign, -1, (float)site.ChangeC[i], (float)mm[i], (float)Math.Max(site.WindMs[i], stormMs[i]),
                (float)AtmosphereStormSite.Together(site.WindMs[i], site.WindFrom[i], stormMs[i], stormFrom[i]), (float)low, (float)sky.SeenMiddle[i], (float)high, (float)cover, (float)dark,
                (float)sky.Heaped[i], (float)sky.Depth[i], (float)sky.Sun[i], (float)shade,
                (float)Math.Max(ms, stormMs[i]), (float)AtmosphereStormSite.Together(ms, from, stormMs[i], stormFrom[i]), inTyphoon, (float)site.HighMs[i], inTyphoon ? passages[i] : null,
                RainPassage: mm[i] > site.RainMm[i] * ordinaryShare ? rainPassages[i] : null,
                Winter: inTyphoon || transitioning[i] ? null : winter[i], HighFrom: (float)site.HighFrom[i]);
        }
        return hours;
    }

    private static bool[] TransitioningNear(AtmosphereStorm[] yearStorms, double lon, double lat, int year)
    {
        var near = new bool[AtmosphereSystems.YearHours];
        long first = (long)year * AtmosphereSystems.YearHours;
        double cos15 = Math.Cos(15 * Math.PI / 180);
        Direction at = Direction.At(lon, lat);
        foreach (AtmosphereStorm storm in yearStorms)
        {
            if (storm.FirstHour >= first + near.Length || storm.FirstHour + storm.Hours.Length <= first)
                continue;
            int shown = storm.Shown;
            for (int n = 0; n < storm.Hours.Length; n++)
            {
                long hour = storm.FirstHour + n;
                if (hour < first || hour >= first + near.Length || storm.Hours[n].Dot(at) < cos15)
                    continue;
                long since = hour * AtmosphereStorm.Hour - storm.Start;
                if (since < 0)
                    continue;
                int idx = (int)(since / AtmosphereStorm.Step);
                if (idx >= shown)
                    continue;
                ref readonly StormFix a = ref storm.Path[idx];
                ref readonly StormFix b = ref storm.Path[Math.Min(idx + 1, shown - 1)];
                double f = since % AtmosphereStorm.Step / (double)AtmosphereStorm.Step;
                if (a.Northern + f * (b.Northern - a.Northern) >= .25)
                    near[hour - first] = true;
            }
        }
        return near;
    }

    /// <summary>The planet's wide cloud in one whole hour, ready to be read anywhere.</summary>
    internal PlanetClouds Clouds(long hour)
    {
        long tick = hour * AtmosphereStorm.Hour;
        var near = systems.Between(hour - PlanetClouds.Before, hour + PlanetClouds.After)
            .FindAll(s => s.FirstHour < hour + PlanetClouds.After && s.FirstHour + s.Hours.Length > hour - PlanetClouds.Before);
        return new(systems, near, Array.FindAll(storms.Through((int)(hour / AtmosphereSystems.YearHours)), s => s.Start <= tick && tick < s.ShownEnd), hour);
    }

    internal AtmosphereStorm[] Storms(int year) => storms.Through(year);

    /// <summary>Every winter storm on the planet at one moment.</summary>
    internal List<WinterTrack> WinterStorms(long tick)
    {
        long hour = tick / AtmosphereStorm.Hour;
        var found = new List<WinterTrack>();
        foreach (MovingSystem system in systems.Between(hour, hour))
            if (system.Winter != null && new WinterTrack(system) is var track && track.Formed <= tick && tick < track.End && track.SizeAt(tick).RadiusDeg > 0)
                found.Add(track);
        return found;
    }

    /// <summary>Fast orbital-scan filter lookup built once per planet from the wind grid and 20-year typhoon tracks.</summary>
    internal OrbitalFilter Orbital() => orbital ??= new(systems.Winds, storms.Through(AtmosphereStormSite.ExpectedYears - 1));

    /// <summary>Drops what is only needed while years are being made. Anything asked for again is worked out to the same answer.</summary>
    internal void Rest()
    {
        storms.Rest();
        systems.ForgetAll();
    }
}
