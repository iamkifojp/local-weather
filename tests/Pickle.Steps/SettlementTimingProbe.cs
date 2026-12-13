using System;
using System.Reflection;
using HarmonyLib;
using Planetsmith.Generation;
using Planetsmith.Generation.Passes;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

internal sealed class SettlementTimingProbe : IDisposable
{
    private const string ProbeHarmonyId = "iamkifojp.planetsmithlocalweather.devprobe.task03";
    private const ClimateFields AllClimateFields = ClimateFields.All;

    internal static readonly Func<ulong> getRandState =
        AccessTools.MethodDelegate<Func<ulong>>(
            AccessTools.PropertyGetter(typeof(Rand), "StateCompressed")
            ?? throw new MissingMemberException(typeof(Rand).FullName, "StateCompressed"));

    private static SettlementTimingProbe? active;
    private readonly Harmony harmony = new(ProbeHarmonyId);

    internal bool BiomePassPrefixHit { get; private set; }
    internal bool EarlyCacheIsValid { get; private set; }
    internal bool EarlySeasonsIsActive { get; private set; }
    internal bool EarlySeasonAvailable { get; private set; }
    internal SeasonSample EarlySeason { get; private set; }
    internal bool FirstNpcSeasonAvailable { get; private set; }
    internal SeasonSample FirstNpcSeason { get; private set; }
    internal bool EarlyTryResult { get; private set; }
    internal bool EarlyClimateIsDefault { get; private set; }
    internal bool EarlyRngUnchanged { get; private set; }

    internal int NpcPlacementCount { get; private set; }
    internal bool FirstNpcPrefixHit { get; private set; }
    internal bool FirstNpcPrefixCacheIsValid { get; private set; }
    internal bool FirstNpcPrefixSeasonsIsActive { get; private set; }
    internal bool FirstNpcPrefixIsCreatingWorld { get; private set; }
    internal bool FirstNpcPrefixAvailable { get; private set; }
    internal ClimateFields FirstNpcPrefixFlags { get; private set; }
    internal int FirstNpcSampleTileId { get; private set; }

    internal string FirstNpcFactionDef { get; private set; } = string.Empty;
    internal int FirstNpcTileId { get; private set; } = -1;
    internal ClimateFields FirstNpcChosenFlags { get; private set; }

    internal bool NpcAllReadable { get; private set; } = true;
    internal bool NpcAllHaveAllFields { get; private set; } = true;
    internal bool AnyRngDrift { get; private set; }

    private SettlementTimingProbe()
    {
        MethodInfo biomePassRun = AccessTools.DeclaredMethod(typeof(BiomePass), nameof(BiomePass.Run), [typeof(GenerationContext)])
            ?? throw new MissingMethodException(typeof(BiomePass).FullName, nameof(BiomePass.Run));
        MethodInfo randomSettlementTile = AccessTools.DeclaredMethod(
            typeof(TileFinder),
            nameof(TileFinder.RandomSettlementTileFor),
            [typeof(PlanetLayer), typeof(Faction), typeof(bool), typeof(Predicate<PlanetTile>)])
            ?? throw new MissingMethodException(typeof(TileFinder).FullName, nameof(TileFinder.RandomSettlementTileFor));

        harmony.Patch(biomePassRun, prefix: new HarmonyMethod(typeof(SettlementTimingProbe), nameof(OnBiomePassPrefix)));
        harmony.Patch(
            randomSettlementTile,
            prefix: new HarmonyMethod(typeof(SettlementTimingProbe), nameof(OnRandomSettlementPrefix)),
            postfix: new HarmonyMethod(typeof(SettlementTimingProbe), nameof(OnRandomSettlementPostfix)));
    }

    internal static SettlementTimingProbe InstallScoped()
    {
        if (active != null)
            throw new InvalidOperationException("A SettlementTimingProbe instance is already active.");
        active = new SettlementTimingProbe();
        return active;
    }

    public void Dispose()
    {
        harmony.UnpatchAll(ProbeHarmonyId);
        if (ReferenceEquals(active, this))
            active = null;
    }

    private static void OnBiomePassPrefix(GenerationContext context)
    {
        if (active is not { } probe || probe.BiomePassPrefixHit || context.Layer is not { IsRootSurface: true })
            return;

        probe.BiomePassPrefixHit = true;
        ulong rngBefore = getRandState();
        probe.EarlyCacheIsValid = PlanetsmithClimateCache.IsValid;
        probe.EarlySeasonsIsActive = PlanetsmithSeasons.IsActive;
        probe.EarlyTryResult = TileClimateReader.TryGetTileClimate(new PlanetTile(0, context.Layer), out TileClimate earlyClimate);
        probe.EarlyClimateIsDefault = earlyClimate == default;
        probe.EarlySeasonAvailable = LocalWeatherAPI.TryGetSeason(new PlanetTile(0, context.Layer), 600000, out SeasonSample season);
        probe.EarlySeason = season;
        bool rngMatches = getRandState() == rngBefore;
        probe.EarlyRngUnchanged = rngMatches;
        if (!rngMatches)
            probe.AnyRngDrift = true;
    }

    private static void OnRandomSettlementPrefix(PlanetLayer layer, Faction? faction)
    {
        if (active is not { } probe || probe.FirstNpcPrefixHit || !IsRootNpcPlacement(layer, faction))
            return;

        int sampleTileId = FindFirstLandTile(layer);
        if (sampleTileId < 0)
            return;

        probe.FirstNpcPrefixHit = true;
        probe.FirstNpcSampleTileId = sampleTileId;

        ulong rngBefore = getRandState();
        probe.FirstNpcPrefixCacheIsValid = PlanetsmithClimateCache.IsValid;
        probe.FirstNpcPrefixSeasonsIsActive = PlanetsmithSeasons.IsActive;
        probe.FirstNpcPrefixIsCreatingWorld = Current.CreatingWorld != null && ReferenceEquals(Find.World, Current.CreatingWorld);
        probe.FirstNpcPrefixAvailable = TileClimateReader.TryGetTileClimate(new PlanetTile(sampleTileId, layer), out TileClimate sampleClimate);
        probe.FirstNpcPrefixFlags = sampleClimate.Available;
        probe.FirstNpcSeasonAvailable = LocalWeatherAPI.TryGetSeason(new PlanetTile(sampleTileId, layer),
            600000, out SeasonSample season);
        probe.FirstNpcSeason = season;
        if (getRandState() != rngBefore)
            probe.AnyRngDrift = true;
    }

    private static void OnRandomSettlementPostfix(PlanetLayer layer, Faction? faction, PlanetTile __result)
    {
        if (active is not { } probe || !IsRootNpcPlacement(layer, faction))
            return;

        ulong rngBefore = getRandState();
        bool available = TileClimateReader.TryGetTileClimate(__result, out TileClimate chosenClimate);
        if (getRandState() != rngBefore)
            probe.AnyRngDrift = true;

        probe.NpcPlacementCount++;
        if (probe.NpcPlacementCount == 1)
        {
            probe.FirstNpcFactionDef = faction!.def?.defName ?? "<null>";
            probe.FirstNpcTileId = __result.tileId;
            probe.FirstNpcChosenFlags = chosenClimate.Available;
        }

        if (!available)
            probe.NpcAllReadable = false;
        if (!available || chosenClimate.Available != AllClimateFields)
            probe.NpcAllHaveAllFields = false;
    }

    private static bool IsRootNpcPlacement(PlanetLayer? layer, Faction? faction) =>
        layer is { IsRootSurface: true } && faction is { IsPlayer: false, Hidden: false };

    private static int FindFirstLandTile(PlanetLayer layer)
    {
        int count = layer.TilesCount;
        for (int i = 0; i < count; i++)
        {
            if (layer.Tiles[i].elevation > 0f)
                return i;
        }
        return -1;
    }
}
