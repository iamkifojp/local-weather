// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using static PlanetsmithLocalWeather.Tests.Forecast5D5Steps;

namespace PlanetsmithLocalWeather.Tests;

public static partial class Release6DSteps
{
    [Then("I compare live precipitation with the sky panel", TimeoutSeconds = 180)]
    public static async Task Rain(PickleContext ctx)
    {
        var visual = LoadedModManager.RunningMods.Single(m => new[] { "holocenehorror.realisticrain", "evileyeguy.weatherreimagined", "jongsh.weathering" }.Contains(m.PackageId.ToLowerInvariant()));
        Note($"visual {visual.Name}");
        async Task Look(string label, bool wet)
        {
            Map map = Find.CurrentMap;
            Find.CameraDriver.SetRootPosAndSize(map.Center.ToVector3Shifted(), 24f);
            await ctx.WaitFrames(100);
            var hour = Source.HourAt(GenTicks.TicksAbs);
            var manager = map.weatherManager;
            string sky = (string)AccessTools.Method(typeof(LiveSkyHud), "SkyTip").Invoke(null, null)!;
            Note($"{label} {GenTicks.TicksAbs} {manager.curWeather.defName} rate={manager.RainRate} {hour.Mm} mm/h storm={hour.InTyphoon} HUD={LiveSkyHud.Falls} {sky}");
            ctx.Assert((manager.RainRate > 0) == wet && (LiveSkyHud.Falls != SkyPrecipVisual.None) == wet &&
                hour.InTyphoon == (label == "storm"), $"Mismatch at {label}");
            string path = Path.Combine(Root, label + ".png");
            ScreenCapture.CaptureScreenshot(path);
            await ctx.WaitFrames(10);
            await ctx.WaitUntil(() => File.Exists(path), 10f);
        }
        await Load(ctx, "start");
        int from = GenTicks.TicksAbs / 2500;
        int rain = Enumerable.Range(from + 6, 1200).First(h => Source.Covers(h * 2500L) &&
            Source.HourAt(h * 2500L) is { Falling: FallingKind.Rain, InTyphoon: false, Mm: > .5f } &&
            Enumerable.Range(h - 3, 3).All(i => Source.HourAt(i * 2500L) is { Falling: FallingKind.None, InTyphoon: false }));
        Jump((rain - 2) * 2500L);
        Tick(4600);
        await Look("dry", false);
        Tick(2100);
        await Look("rain", true);
        await Load(ctx, "storm");
        Tick(900);
        await Look("storm", true);
    }

    [Then("Predictable Weather keeps control through a reload", TimeoutSeconds = 180)]
    public static async Task Owner(PickleContext ctx)
    {
        ctx.Require(ModsConfig.IsActive("mlie.predictableweather"), "Missing Predictable Weather");
        await Load(ctx, "storm");
        long arrival = GenTicks.TicksAbs / 2500 * 2500L;
        while (Source.Covers(arrival - 2500) && Source.HourAt(arrival - 2500).InTyphoon) arrival -= 2500;
        Jump(Math.Max(arrival - 6 * 2500, Source.HourAt(arrival).Passage!.Formed));
        void Check()
        {
            Tick(120);
            var map = Find.CurrentMap;
            var authority = AtmosphereAuthority.Read(map);
            var warning = TyphoonNotice.Read(map).Warning;
            Note($"owner {authority} tick={GenTicks.TicksAbs} arrival={arrival} warning={warning?.Id} actual={map.weatherManager.curWeather.defName}");
            ctx.Require(ScheduledWeather.LiveTyphoons && TyphoonApproach.Next(Source, GenTicks.TicksAbs) != null, "No approaching storm");
            ctx.Assert(StormStagePatch.HasOtherOwner() && authority.Reason == AuthorityReason.ExternalWeatherMod && warning == null, "Weather ownership or warning");
        }
        Check();
        GameDataSaveLoader.SaveGame("owner12");
        await Load(ctx, "owner");
        Check();
    }
}
