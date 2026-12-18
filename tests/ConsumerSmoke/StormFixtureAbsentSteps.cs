using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;
using Verse.Profile;

namespace LocalWeatherConsumer;

/// <summary>Task 11a-3: Absent control baseline on the locked nine development fixtures.</summary>
[PickleSteps]
public static class StormFixtureAbsentSteps
{
    private const string NamingHarmonyId = "iamkifojp.localweather.consumer.naming11a3";
    private static Harmony? namingHarmony;

    private static bool LocalWeatherLoaded =>
        ModLister.GetActiveModWithIdentifier("iamkifojp.planetsmithlocalweather") != null;

    private static Type? FindType(string fullName)
    {
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type? t = asm.GetType(fullName, throwOnError: false);
            if (t != null) return t;
        }
        return null;
    }

    private static bool SuppressNamingDialog(Window window) =>
        window is not Dialog_NamePlayerFactionAndSettlement &&
        window is not Dialog_NamePlayerSettlement &&
        window is not Dialog_NamePlayerFaction;

    [BeforeScenario("@storm-fixtures-absent")]
    public static void InstallNamingSuppression()
    {
        namingHarmony = new Harmony(NamingHarmonyId);
        var addMethod = AccessTools.Method(typeof(WindowStack), nameof(WindowStack.Add), [typeof(Window)]);
        if (addMethod != null)
            namingHarmony.Patch(addMethod, prefix: new HarmonyMethod(typeof(StormFixtureAbsentSteps), nameof(SuppressNamingDialog)));
    }

    [AfterScenario("@storm-fixtures-absent")]
    public static void RemoveNamingSuppression()
    {
        namingHarmony?.UnpatchAll(NamingHarmonyId);
        namingHarmony = null;
    }

    [Given("the 11a-3 absent control world is prepared and measured", TimeoutSeconds = 600)]
    public static async Task RunAbsentBaseline(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(!LocalWeatherLoaded, "Local Weather must be absent in the absent control profile.");
        ctx.Require(ModsConfig.IsActive("aspctt.planetsmithaddonsettlements"),
            "Planetsmith - Settlements Addon must be active in Task 11 profiles.");
        ctx.Require(StormFixtureBaseline.DevSites.All(s => s.TileId >= 0),
            "DevSites must be locked before running absent baselines.");

        foreach (Dialog_MessageBox dialog in Find.WindowStack.Windows.OfType<Dialog_MessageBox>().ToList())
            dialog.Close(doCloseSound: false);
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);

        Game? previous = Current.Game;
        Type? psParams = FindType("Planetsmith.PlanetsmithWorldParameters");
        Type? psSettings = FindType("Planetsmith.PlanetsmithWorldSettings");
        PropertyInfo? pendingProp = psParams?.GetProperty("Pending", BindingFlags.Public | BindingFlags.Static);
        object? prevPending = pendingProp?.GetValue(null);

        LongEventHandler.QueueLongEvent(() =>
        {
            MemoryUtility.ClearAllMapsAndWorld();
            Rand.PushState(StormFixtureBaseline.WorldgenSeed);
            try
            {
                Current.ProgramState = ProgramState.Entry;
                Current.Game = new Game
                {
                    InitData = new GameInitData(),
                    Scenario = ScenarioDefOf.Crashlanded.scenario,
                };
                Find.Scenario.PreConfigure();
                Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
                if (pendingProp != null && psSettings != null)
                    pendingProp.SetValue(null, Activator.CreateInstance(psSettings));
                Current.Game.World = WorldGenerator.GenerateWorld(
                    StormFixtureBaseline.DevWorldCoverage,
                    StormFixtureBaseline.DevWorldSeed,
                    OverallRainfall.Normal,
                    OverallTemperature.Normal,
                    OverallPopulation.Normal,
                    LandmarkDensity.Normal);
                Find.GameInitData.startingTile = new PlanetTile(StormFixtureBaseline.DevSites[0].TileId);
                Find.GameInitData.mapSize = StormFixtureBaseline.MapSize;
                Find.Scenario.PostIdeoChosen();
                PageUtility.InitGameStart();
            }
            finally
            {
                Rand.PopState();
                pendingProp?.SetValue(null, prevPending);
            }
        }, "GeneratingMap", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);

        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, previous) &&
            Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
            Find.CurrentMap != null, 180f);
        await ctx.WaitTicks(2);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);

        Dictionary<string, Map> maps = StormFixtureBaseline.OpenMaps(ctx, StormFixtureBaseline.DevSites);

        // Save reusable 9-colony absent save for 11c-11g
        string saveName = $"lw-11a-dev-{profile}";
        GameDataSaveLoader.SaveGame(saveName);
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 60f);
        string srcSave = GenFilePaths.FilePathForSavedGame(saveName);
        string dstSave = Path.Combine(StormFixtureBaseline.SavesDir(), $"{saveName}.rws");
        File.Copy(srcSave, dstSave, overwrite: true);

        // Reload before measuring so Absent uses the same post-reload serialized values as API-only and 10g Balanced.
        LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame(saveName), "LoadingLongEvent", false, null);
        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Playing &&
            !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null, 120f);
        await ctx.WaitTicks(2);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        maps = StormFixtureBaseline.OpenMaps(ctx, StormFixtureBaseline.DevSites);

        List<StormFixtureBaseline.SiteBaseline> rows = [];
        foreach (var site in StormFixtureBaseline.DevSites)
            rows.Add(StormFixtureBaseline.MeasureSite(ctx, "absent", profile,
                StormFixtureBaseline.DevWorldSeed, StormFixtureBaseline.DevWorldCoverage, site, maps[site.Code]));

        StormFixtureBaseline.WriteJson($"absent-{profile}.json", rows);
        Log.Message($"[Storm fixtures absent] {profile} done. saved={dstSave}");
    }
}
