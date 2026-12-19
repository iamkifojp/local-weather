using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;
using Verse.Profile;

namespace LocalWeatherConsumer;

/// <summary>Task 11h: Absent control baseline on the locked nine confirmation tiles.</summary>
[PickleSteps]
public static class HoldoutConfirmAbsentSteps
{
    private const string NamingHarmonyId = "iamkifojp.localweather.consumer.naming11h";
    private static Harmony? namingHarmony;

    private sealed record LockedSite(string Code, string Name, int TileId);
    private sealed record LockedSiteBundle(string WorldSeed, float Coverage, LockedSite[] Sites);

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

    [BeforeScenario("@holdout-confirm-absent")]
    public static void InstallNamingSuppression()
    {
        namingHarmony = new Harmony(NamingHarmonyId);
        var addMethod = AccessTools.Method(typeof(WindowStack), nameof(WindowStack.Add), [typeof(Window)]);
        if (addMethod != null)
            namingHarmony.Patch(addMethod, prefix: new HarmonyMethod(typeof(HoldoutConfirmAbsentSteps), nameof(SuppressNamingDialog)));
    }

    [AfterScenario("@holdout-confirm-absent")]
    public static void RemoveNamingSuppression()
    {
        namingHarmony?.UnpatchAll(NamingHarmonyId);
        namingHarmony = null;
    }

    private static string HoldoutDir()
    {
        string dir = Path.GetFullPath(Path.Combine(GenFilePaths.SaveDataFolderPath, "..", "..", "..", "11h"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static StormFixtureBaseline.SiteSpec[]? absentSettleable;

    [Given("the 11h absent confirmation control world is prepared", TimeoutSeconds = 600)]
    public static async Task PrepareAbsentConfirm(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(!LocalWeatherLoaded, "Local Weather must be absent in the absent control profile.");
        ctx.Require(ModsConfig.IsActive("aspctt.planetsmithaddonsettlements"),
            "Planetsmith - Settlements Addon must be active.");

        string bundlePath = Path.Combine(HoldoutDir(), "confirm-sites.json");
        var bundle = JsonSerializer.Deserialize<LockedSiteBundle>(File.ReadAllText(bundlePath))
            ?? throw new InvalidDataException($"Could not read {bundlePath}");
        var valid = bundle.Sites.Where(s => s.TileId >= 0)
            .Select(s => new StormFixtureBaseline.SiteSpec(s.Code, s.Name, s.TileId)).ToArray();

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
                    StormFixtureBaseline.ConfirmWorldCoverage,
                    StormFixtureBaseline.ConfirmWorldSeed,
                    OverallRainfall.Normal,
                    OverallTemperature.Normal,
                    OverallPopulation.Normal,
                    LandmarkDensity.Normal);
                Find.GameInitData.startingTile = new PlanetTile(valid[0].TileId);
                Find.GameInitData.mapSize = StormFixtureBaseline.MapSize;
                Find.Scenario.PostIdeoChosen();
                PageUtility.InitGameStart();
            }
            finally
            {
                Rand.PopState();
                pendingProp?.SetValue(null, prevPending);
            }
        }, null, false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);

        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, previous) &&
            Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
            Find.CurrentMap != null, 180f);
        await ctx.WaitTicks(2);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);

        var settleable = valid.Where(s =>
            Current.Game.FindMap(new PlanetTile(s.TileId)) != null ||
            TileFinder.IsValidTileForNewSettlement(new PlanetTile(s.TileId))).ToArray();
        StormFixtureBaseline.OpenMaps(ctx, settleable);
        absentSettleable = settleable;

        string saveName = $"lw-11h-confirm-{profile}";
        GameDataSaveLoader.SaveGame(saveName);
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 60f);
        string srcSave = GenFilePaths.FilePathForSavedGame(saveName);
        string savesDir = Path.Combine(HoldoutDir(), "saves");
        Directory.CreateDirectory(savesDir);
        string dstSave = Path.Combine(savesDir, $"{saveName}.rws");
        File.Copy(srcSave, dstSave, overwrite: true);
        Log.Message($"[Holdout absent] saved reusable {dstSave}");
    }

    [Then("I measure the 11h absent confirmation baselines", TimeoutSeconds = 600)]
    public static void MeasureAbsentConfirm(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(absentSettleable != null, "Absent confirmation colonies were not prepared.");
        var settleable = absentSettleable!;
        var maps = StormFixtureBaseline.OpenMaps(ctx, settleable);
        var rows = settleable.Select(s => StormFixtureBaseline.MeasureSite(ctx, "absent", profile,
            StormFixtureBaseline.ConfirmWorldSeed, StormFixtureBaseline.ConfirmWorldCoverage, s, maps[s.Code])).ToList();
        var visited = StormFixtureBaseline.CheckVisitedNpcSettlement(ctx);

        string outPath = Path.Combine(HoldoutDir(), $"absent-{profile}.json");
        File.WriteAllText(outPath, JsonSerializer.Serialize(new
        {
            Profile = profile,
            WorldSeed = StormFixtureBaseline.ConfirmWorldSeed,
            Coverage = StormFixtureBaseline.ConfirmWorldCoverage,
            VisitedNpcSettlement = visited,
            Sites = rows,
        }, new JsonSerializerOptions { WriteIndented = true }));
        Log.Message($"[Holdout absent] {profile} done. sites={settleable.Length}/9");
    }
}
