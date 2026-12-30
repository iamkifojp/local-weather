// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class Save6ASteps
{
    private sealed class Shower(long first, WeatherMoment moment) : WeatherSource
    {
        protected override bool Has(long hour) => hour >= first;
        protected override WeatherMoment Get(long hour) => moment;
    }

    [Then("the old and switched colonies keep separate weather and actual typhoon rain", TimeoutSeconds = 300)]
    public static async Task Upgrade(PickleContext ctx)
    {
        async Task Load(string name, bool modern)
        {
            LocalWeatherMod.Settings.NewWeather = !modern;
            Game previous = Current.Game;
            LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame(name), "LoadingGame", false, null);
            await ctx.WaitUntil(() => Current.Game != null && previous != Current.Game &&
                Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null, 90f);
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            ctx.Require(ColonyWeather.Chosen == modern && LiveAtmosphere.Active == modern, $"Wrong model for {name}");
        }

        await Load("legacy", false);
        GameDataSaveLoader.SaveGame("LW-6A-old");
        ColonyWeather.Switch(true);
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LongEventHandler.AnyEventNowOrWaiting, 60f);
        LocalWeatherMod.Settings.NewWeather = false;
        LiveAtmosphere.SettingsChanged();
        Map home = Find.CurrentMap;
        var flags = LocalWeatherAPI.Capabilities.Active;
        ctx.Assert(flags.HasFlag(WeatherCapabilities.NewWeather) &&
            (flags & (WeatherCapabilities.RegionalWind | WeatherCapabilities.DailyTemperature |
            WeatherCapabilities.TemperatureVariation | WeatherCapabilities.SeasonalRain | WeatherCapabilities.CoastalFog)) == 0 &&
            LocalWeatherAPI.TryGetWind(home, out var wind) && !wind.RegionalWindEnabled && wind.RegionalFactor == 1 &&
            LocalWeatherAPI.TryGetModifiers(home, DefDatabase<WeatherDef>.GetNamed("Rain"), out var mods) &&
            mods.WeatherFactor == 1 && mods.DailySwingFactor == 1 && !mods.WeatherEnabled && !mods.DailySwingEnabled &&
            !LocalWeatherAPI.TryGetStormClimate(home.Tile, out _), $"Incorrect live API, flags {flags}");

        // Use a warm river site for a controlled track. Hold its first downpour through the normal rain ban.
        PlanetTile tile = Enumerable.Range(0, Find.WorldGrid.TilesCount).Select(i => new PlanetTile(i))
            .First(t => t.Tile is SurfaceTile st && !st.Rivers.NullOrEmpty() && !st.WaterCovered &&
                st.hilliness == Hilliness.Flat && st.temperature > 23 && !Find.WorldObjects.AnySettlementAt(t));
        SettleUtility.AddNewHome(tile, Faction.OfPlayer);
        Map map = GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(150, 1, 150), null);
        ctx.Require(PlanetsmithWorldTiles.TrySite(tile, out var place, out _), "Missing river climate");
        double lon = place.LongitudeDeg, lat = place.LatitudeDeg;
        long hour = GenTicks.TicksAbs / 2500;
        var storm = new AtmosphereStorm { Id = 6201, Name = "6A", Path = new StormFix[3] };
        for (int i = 0; i < 3; i++)
            storm.Path[i] = new((hour + 6 * i) * 2500, lon + .5, lat, 0, 0, 50, 5, 0, 0, .9);
        storm.MarkHours();
        var passage = new TyphoonPassage(storm, lon, lat, AtmosphereStormSite.Pass(storm, lon, lat));
        var source = new Shower(hour, new(FallingKind.Rain, "rain", -1, 0, 24, 20, 270,
            1, 0, 0, 1, .7f, 0, 0, .8f, .6f, 20, 270, true, 10, passage, 0, passage));
        int duration = 0;
        AtmosphereAuthority.Tick(map, source, GenTicks.TicksGame + 100, ref duration);
        ctx.Require(AtmosphereAuthority.Read(map).Reason == AuthorityReason.RainBan, $"Rain was not held on {tile}");
        RiverFlood.LiveHour(map, source);
        string before = Window(map).Save(storm.Id, passage.SampleEndTick);
        ctx.Require(before.EndsWith(":0:000000"), $"Suppressed rain counted: {before}");
        Log.Message($"[6A] River {tile}, {before}");
        GameDataSaveLoader.SaveGame("local-weather-storm-removal");
        await Load("LW-6A-old", false);
        await Load("local-weather-storm-removal", true);
        var restored = Window(Find.Maps.Single(m => m.Tile == tile));
        ctx.Assert(restored.Save(storm.Id, passage.SampleEndTick) == before &&
            !restored.Record(hour + 1, 24) && restored.Record(hour + 2, 24), "Rain ban lost or flood opportunity changed");

        static TyphoonRain Window(Map target)
        {
            var windows = (ConditionalWeakTable<Map, List<(ulong Id, long End, TyphoonRain Rain)>>)
                AccessTools.Field(typeof(RiverFlood), "windows").GetValue(null)!;
            return windows.GetOrCreateValue(target).Single(w => w.Id == 6201).Rain;
        }
    }
}
