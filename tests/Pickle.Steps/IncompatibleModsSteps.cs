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
        string? name = IncompatibleMods.ActiveAtmosphereOverhaul();
        bool aoActive = ModsConfig.IsActive("acutus.AtmosphereOverhaul.release");
        ctx.Assert((name != null) == aoActive, $"Detection {name ?? "none"} disagrees with ModsConfig {aoActive}.");

        string title = "LocalWeather_IncompatibleTitle".Translate();
        var notices = Find.WindowStack.Windows.OfType<Dialog_MessageBox>().Where(d => d.title == title).ToArray();
        Log.Message($"[Incompatible mods] active={name ?? "none"} open={notices.Length}");
        ctx.Assert(notices.Length == (aoActive ? 1 : 0), $"Found {notices.Length} notices with AO active={aoActive}.");
        if (!aoActive) return;

        var notice = notices.Single();
        string expected = "LocalWeather_IncompatibleAtmosphereOverhaul".Translate(name!);
        ctx.Assert(notice.text == expected && !expected.Contains("LocalWeather_") && !title.Contains("LocalWeather_"),
            $"Unexpected notice: {notice.title} {notice.text}");
        await new UiSteps().TakeScreenshot(ctx, "incompatible-notice");
        notice.Close(doCloseSound: false);
    }
}
