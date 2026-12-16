using HarmonyLib;
using RimWorld;
using RimWorks.Pickle;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>
/// Keeps the game's "name your colony" prompt closed during test scenarios. The game opens it once a
/// colony is 4.3 days old and the faction or a home is still unnamed, and it then waits for someone to
/// press Enter. Test assembly only; nothing here ships to players.
/// </summary>
[PickleSteps]
public static class NamingPromptSteps
{
    private static bool patched;

    [BeforeScenario(null)]
    public static void SuppressNamingPrompt()
    {
        if (patched)
            return;
        var target = AccessTools.DeclaredMethod(typeof(NamePlayerFactionAndSettlementUtility), "CanNameAnythingNow");
        new Harmony("iamkifojp.planetsmithlocalweather.tests.naming")
            .Patch(target, prefix: new HarmonyMethod(typeof(NamingPromptSteps), nameof(NeverNow)));
        patched = true;
    }

    private static bool NeverNow(ref bool __result)
    {
        __result = false;
        return false;
    }
}
