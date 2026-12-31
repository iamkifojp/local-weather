// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using Planetsmith;
using Planetsmith.Generation;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

[Flags]
internal enum WeatherTraits
{
    None = 0,
    WetSummer = 1 << 0, DryWinter = 1 << 1, CoastalFog = 1 << 2, WideSwing = 1 << 3, MildSwing = 1 << 4,
    SeaWind = 1 << 5, WindyBelt = 1 << 6, CalmBelt = 1 << 7,
    Thunder = 1 << 8, Squall = 1 << 9, Monsoon = 1 << 10, LongRain = 1 << 11, SnowShowers = 1 << 12,
    HeavySnow = 1 << 13, Blizzard = 1 << 14, Dust = 1 << 15, DryLightning = 1 << 16, ClearSpells = 1 << 17,
    Typhoons = 1 << 18, RareTyphoons = 1 << 19,
}

/// <summary>
/// Yes-or-no weather for site filters, from the same rules as the Terrain line and the Weather tab. Leaves out the
/// rain percentages, which simulate 20 years for each tile and are far too slow for a whole planet.
/// </summary>
internal static class TileTraits
{
    /// <summary>One filter choice. Filter mods save the trait's enum name, so never rename one.</summary>
    internal readonly record struct Option(WeatherTraits Trait, WeatherSection Section, string Label, string Tip)
    {
        internal string Key => Trait.ToString();
    }

    internal static readonly Option[] Options =
    [
        new(WeatherTraits.WetSummer, WeatherSection.Summary, "LocalWeather_PanelWetSummer", "LocalWeather_FilterWetSummerTip"),
        new(WeatherTraits.DryWinter, WeatherSection.Summary, "LocalWeather_PanelDryWinter", "LocalWeather_FilterDryWinterTip"),
        new(WeatherTraits.CoastalFog, WeatherSection.Summary, "LocalWeather_TraitCoastalFog", "LocalWeather_TraitCoastalFogTip"),
        new(WeatherTraits.WideSwing, WeatherSection.Summary, "LocalWeather_TraitLargerSwing", "LocalWeather_SwingLargerTip"),
        new(WeatherTraits.MildSwing, WeatherSection.Summary, "LocalWeather_TraitSmallerSwing", "LocalWeather_SwingSmallerTip"),
        new(WeatherTraits.SeaWind, WeatherSection.Wind, "LocalWeather_FilterSeaWind", "LocalWeather_FilterSeaWindTip"),
        new(WeatherTraits.WindyBelt, WeatherSection.Wind, "LocalWeather_FilterWindyBelt", "LocalWeather_FilterWindyBeltTip"),
        new(WeatherTraits.CalmBelt, WeatherSection.Wind, "LocalWeather_FilterCalmBelt", "LocalWeather_FilterCalmBeltTip"),
        new(WeatherTraits.Thunder, WeatherSection.Storms, "LocalWeather_PanelThunder", "LocalWeather_ThunderWarm"),
        new(WeatherTraits.Squall, WeatherSection.Storms, "LocalWeather_FilterSqualls", "LocalWeather_SummerSqualls"),
        new(WeatherTraits.Monsoon, WeatherSection.Storms, "LocalWeather_PanelMonsoon", "LocalWeather_MonsoonSeason"),
        new(WeatherTraits.LongRain, WeatherSection.Storms, "LocalWeather_PanelLongRain", "LocalWeather_LandFronts"),
        new(WeatherTraits.SnowShowers, WeatherSection.Storms, "LocalWeather_PanelSnow", "LocalWeather_SnowCoast"),
        new(WeatherTraits.HeavySnow, WeatherSection.Storms, "LocalWeather_PanelHeavySnow", "LocalWeather_InlandSnow"),
        new(WeatherTraits.Blizzard, WeatherSection.Storms, "LocalWeather_PanelBlizzards", "LocalWeather_InlandBlizzard"),
        new(WeatherTraits.Dust, WeatherSection.Storms, "LocalWeather_PanelDust", "LocalWeather_DesertWind"),
        new(WeatherTraits.DryLightning, WeatherSection.Storms, "LocalWeather_PanelLightning", "LocalWeather_LightningFires"),
        new(WeatherTraits.ClearSpells, WeatherSection.Storms, "LocalWeather_PanelClear", "LocalWeather_ClearSpells"),
        new(WeatherTraits.Typhoons, WeatherSection.Storms, "LocalWeather_PanelTyphoons", "LocalWeather_WarmSeas"),
        new(WeatherTraits.RareTyphoons, WeatherSection.Storms, "LocalWeather_FilterRareTyphoons", "LocalWeather_RareTyphoons"),
    ];

    /// <summary>
    /// Everything in the settings that can change an answer. In 1.2, reads the fast orbital scan
    /// (<see cref="OrbitalFilter"/>) once the planet is ready; in 1.1, uses the existing static rules unchanged.
    /// </summary>
    internal readonly record struct Rules(bool On, WeatherTuning Tuning, bool Rain, bool Fog, bool Swing, bool Wind,
        bool Storms, bool Typhoons, bool Live = false, bool Sand = false)
    {
        internal static Rules Now
        {
            get
            {
                if (LocalWeatherMod.Settings is not { ShowWeatherPreview: true, IsApiOnly: false } s)
                    return default;
                if (SiteForecast.Applies)
                {
                    bool ready = (LiveAtmosphere.Planet ?? LandingPlanet.Ready()) != null;
                    return ready
                        ? new(true, s.Tuning, false, false, false, false, s.RegionalStorms,
                            s.RegionalStorms && s.Typhoons, Live: true, Sand: KnownWeather.ForStage(StormWeather.Sandstorm) != null)
                        : default;
                }
                return new(true, s.Tuning, s.RainActive && WeatherOddsPatch.IsActive, s.FogActive && WeatherOddsPatch.IsActive,
                    s.SwingActive && TemperatureSwingPatch.IsActive, WindSpeedPatch.IsActive && TileWindFactor.ActiveStrength > 0f,
                    ScheduledWeather.IsActive, ScheduledWeather.IsActive && ScheduledWeather.TyphoonTrial);
            }
        }
    }

    internal static bool Available => Rules.Now is { On: true } r && (r.Live || PlanetsmithClimateCache.IsValid);

    private sealed record Table(System.WeakReference<World> World, System.WeakReference<object> Climate,
        System.WeakReference<AtmosphereWorld>? Planet, Rules Rules, int[] Tiles);

    /// <summary>What 1.2 can answer from orbit. The rest would need every hour of every tile.</summary>
    private const WeatherTraits Live = WeatherTraits.WetSummer | WeatherTraits.DryWinter | WeatherTraits.SeaWind | WeatherTraits.WindyBelt |
        WeatherTraits.CalmBelt | WeatherTraits.Monsoon | WeatherTraits.SnowShowers | WeatherTraits.Dust | WeatherTraits.Typhoons | WeatherTraits.RareTyphoons;

    /// <summary>Whether a choice can be answered now. One saved under 1.1 may not be in 1.2, and must not empty a search.</summary>
    internal static bool Answers(WeatherTraits trait) => !Rules.Now.Live || (Live & trait) != 0;

    private const int Known = 1 << 30;
    private static Table? table;

    /// <summary>
    /// Every trait found somewhere on the planet, so a filter never offers one that no tile has: switched off, missing
    /// its DLC, or hidden by another mod. The first call reads the whole planet, and searches then reuse the answers.
    /// </summary>
    internal static WeatherTraits OnPlanet()
    {
        var found = WeatherTraits.None;
        int count = Find.WorldGrid.Surface.TilesCount;
        // In 1.2 the ground around a tile takes the longest to read, and both answers it gives turn up early.
        if (Rules.Now.Live && (LiveAtmosphere.Planet ?? LandingPlanet.Ready()) != null)
        {
            Rules rules = Rules.Now;
            const WeatherTraits ground = WeatherTraits.WindyBelt | WeatherTraits.CalmBelt | WeatherTraits.SeaWind;
            for (int i = 0; i < count && found != Live; i++)
            {
                PlanetTile tile = new(i);
                if ((found & ground) != ground)
                    found |= Read(tile);
                else
                    found |= Shown(tile, WorkLive(tile, Find.WorldGrid.Surface.Tiles[i], (LiveAtmosphere.Planet ?? LandingPlanet.Ready())!, rules, ground: false));
            }
            return found;
        }
        for (int i = 0; i < count; i++) found |= Read(new PlanetTile(i));
        return found;
    }

    /// <summary>What the player may know about a surface tile. None for water, missing climate or calls off the main thread.</summary>
    internal static WeatherTraits Read(PlanetTile tile)
    {
        if (!TileClimateReader.TryGetRootSurface(tile, out var world, out var surface))
            return WeatherTraits.None;
        Rules rules = Rules.Now;
        if (!rules.On) return WeatherTraits.None;
        object? climate = rules.Live ? WorldClimate.Identity(world) : PlanetsmithClimateCache.Continentality;
        if (climate == null) return WeatherTraits.None;
        AtmosphereWorld? planet = rules.Live ? LiveAtmosphere.Planet ?? LandingPlanet.Ready() : null;
        if (rules.Live && planet == null) return WeatherTraits.None;
        if (table is not { } kept || kept.Rules != rules || kept.Tiles.Length != surface.TilesCount ||
            !kept.World.TryGetTarget(out var before) || !ReferenceEquals(before, world) ||
            !kept.Climate.TryGetTarget(out var old) || !ReferenceEquals(old, climate) ||
            (rules.Live && (kept.Planet == null || !kept.Planet.TryGetTarget(out var oldPlanet) || !ReferenceEquals(oldPlanet, planet))))
            table = kept = new(new(world), new(climate), planet != null ? new(planet) : null, rules, new int[surface.TilesCount]);

        int value = kept.Tiles[tile.tileId];
        if (value == 0)
        {
            if (!rules.Live && !TileClimateReader.TryGetTileClimate(tile, out _)) return WeatherTraits.None;
            value = kept.Tiles[tile.tileId] = (int)(rules.Live
                ? WorkLive(tile, surface.Tiles[tile.tileId], planet!, rules)
                : Work(tile, surface.Tiles[tile.tileId], rules)) | Known;
        }
        return Shown(tile, (WeatherTraits)(value & ~Known));
    }

    private static WeatherTraits Shown(PlanetTile tile, WeatherTraits traits)
    {
        // Another mod can keep parts of the forecast from the player. A filter must not give them away.
        if (traits != WeatherTraits.None && WeatherInformation.Rule != null)
        {
            Hide(WeatherSection.Summary);
            Hide(WeatherSection.Wind);
            Hide(WeatherSection.Storms);
        }
        return traits;

        void Hide(WeatherSection section)
        {
            if (WeatherInformation.IsShown(tile, section)) return;
            foreach (var option in Options)
                if (option.Section == section) traits &= ~option.Trait;
        }
    }

    /// <param name="ground">Whether to read the tiles around it, which wind needs.</param>
    private static WeatherTraits WorkLive(PlanetTile tile, Tile data, AtmosphereWorld planet, in Rules rules, bool ground = true)
    {
        if (data.WaterCovered || !WorldClimate.TryPlace(tile, out var place))
            return WeatherTraits.None;
        double kept = 1;
        bool offSea = false;
        if (ground)
        {
            if (!WorldClimate.TryNearby(tile, out int hills, out var nearby))
                return WeatherTraits.None;
            kept = new AtmosphereLocalWind(place, hills, nearby).Kept;
            offSea = planet.Orbital().OffSea(place.LongitudeDeg, place.LatitudeDeg, nearby);
        }
        OrbitalTraits found = planet.Orbital().Evaluate(place, kept, offSea, rules.Sand, rules.Typhoons, rules.Storms);
        WeatherTraits traits = WeatherTraits.None;
        void Add(OrbitalTraits src, WeatherTraits dst)
        {
            if ((found & src) != 0) traits |= dst;
        }
        Add(OrbitalTraits.WetSummer, WeatherTraits.WetSummer);
        Add(OrbitalTraits.DryWinter, WeatherTraits.DryWinter);
        Add(OrbitalTraits.SeaWind, WeatherTraits.SeaWind);
        Add(OrbitalTraits.Windy, WeatherTraits.WindyBelt);
        Add(OrbitalTraits.Calm, WeatherTraits.CalmBelt);
        Add(OrbitalTraits.Monsoon, WeatherTraits.Monsoon);
        Add(OrbitalTraits.Snow, WeatherTraits.SnowShowers);
        Add(OrbitalTraits.Dust, WeatherTraits.Dust);
        Add(OrbitalTraits.Typhoons, WeatherTraits.Typhoons);
        Add(OrbitalTraits.RareTyphoons, WeatherTraits.RareTyphoons);
        return traits;
    }

    private static WeatherTraits Work(PlanetTile tile, Tile data, in Rules rules)
    {
        if (data.WaterCovered) return WeatherTraits.None;
        var traits = WeatherTraits.None;
        void Add(bool present, WeatherTraits trait)
        {
            if (present) traits |= trait;
        }

        if (TileWeatherReadout.TryEvaluate(tile, data, out var preview))
        {
            Add(preview.Rain != RainPreviewKind.None, WeatherTraits.WetSummer);
            Add(preview.Rain is RainPreviewKind.ModerateSeasonal or RainPreviewKind.StrongSeasonal, WeatherTraits.DryWinter);
            Add(preview.Fog == FogPreviewKind.MoreFrequent, WeatherTraits.CoastalFog);
        }
        if (data.PrimaryBiome?.constantOutdoorTemperature == null &&
            TemperatureSwing.ForTile(tile).Factor is var swing && TemperatureTendency.IsNoticeable(swing))
            traits |= swing > 1f ? WeatherTraits.WideSwing : WeatherTraits.MildSwing;

        if (TileWindFactor.TryGetScores(tile, out var wind))
        {
            Add(wind.Exposure > 0, WeatherTraits.SeaWind);
            Add(rules.Wind && wind.Belt >= WindTab.BeltNeutralBand, WeatherTraits.WindyBelt);
            Add(rules.Wind && wind.Belt <= -WindTab.BeltNeutralBand, WeatherTraits.CalmBelt);
        }

        if (!rules.Storms || !TileStormReader.TryRead(tile, out var inputs, out _)) return traits;
        if (TileStormClimate.TryGet(tile, inputs, out var climate))
        {
            var all = climate.Spring.Active | climate.Summer.Active | climate.Autumn.Active | climate.Winter.Active;
            void Storm(StormFamilies family, WeatherTraits trait) => Add((all & family) != 0, trait);
            Storm(StormFamilies.Thunder, WeatherTraits.Thunder);
            Storm(StormFamilies.Squall, WeatherTraits.Squall);
            Storm(StormFamilies.Monsoon, WeatherTraits.Monsoon);
            Storm(StormFamilies.MarineRain, WeatherTraits.LongRain);
            Storm(StormFamilies.CoastalSnow, WeatherTraits.SnowShowers);
            Storm(StormFamilies.InlandSnow, WeatherTraits.HeavySnow);
            Storm(StormFamilies.Blizzard, WeatherTraits.Blizzard);
            Storm(StormFamilies.Dust, WeatherTraits.Dust);
            Storm(StormFamilies.DryLightning, WeatherTraits.DryLightning);
            Storm(StormFamilies.Settled, WeatherTraits.ClearSpells);
        }
        if (rules.Typhoons)
            traits |= TileTyphoons.RiskAt(tile, inputs) switch
            {
                TyphoonRisk.None => WeatherTraits.None,
                TyphoonRisk.Rare => WeatherTraits.RareTyphoons,
                _ => WeatherTraits.Typhoons,
            };
        return traits;
    }
}
