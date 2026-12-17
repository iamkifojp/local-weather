using System.Linq;
using System.Threading.Tasks;
using RimWorld;
using RimWorks.Pickle;
using RimWorks.Pickle.Vanilla;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class IncompatibleModsSteps
{
    // Run this feature alone. Pickle's standard main-menu step dismisses startup dialogs.
    [Given("the initial menu has loaded with startup dialogs intact", TimeoutSeconds = 60)]
    public static async Task WaitForLaunch(PickleContext ctx)
    {
        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Entry &&
            Find.UIRoot is UIRoot_Entry && !LongEventHandler.AnyEventNowOrWaiting, 30f);
        await ctx.WaitFrames(5);
    }

    [Then("the incompatibility notice matches the loaded mods", TimeoutSeconds = 60)]
    public static async Task CheckNotice(PickleContext ctx)
    {
        string[] declared = ["acutus.AtmosphereOverhaul.release", "Mlie.SeasonalWeather", "Hali.NPSWeatherEffects",
            "astryl.DynamicAtmosphere", "Mlie.PredictableWeather"];
        int expectedCount = declared.Count(ModsConfig.IsActive);
        var active = IncompatibleMods.Active();
        ctx.Assert(active.Count == expectedCount,
            $"Detected {string.Join(", ", active.Select(m => m.Name))} but ModsConfig has {expectedCount} declared mods active.");

        string title = "LocalWeather_IncompatibleTitle".Translate();
        var notices = Find.WindowStack.Windows.OfType<Dialog_MessageBox>().Where(d => d.title == title).ToArray();
        Log.Message($"[Incompatible mods] active={string.Join(", ", active.Select(m => m.Name))} open={notices.Length}");
        ctx.Assert(notices.Length == (expectedCount > 0 ? 1 : 0), $"Found {notices.Length} notices with {expectedCount} declared mods active.");
        if (expectedCount == 0) return;

        var notice = notices.Single();
        string expected = IncompatibleMods.NoticeText(active);
        ctx.Assert(notice.text == expected && !expected.Contains("LocalWeather_") && !title.Contains("LocalWeather_") &&
            active.All(m => expected.Contains(m.Name)), $"Unexpected notice: {notice.title} {notice.text}");
        await new UiSteps().TakeScreenshot(ctx, "incompatible-notice");
        notice.Close(doCloseSound: false);
    }
}
