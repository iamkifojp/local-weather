using System.Linq;
using System.Threading.Tasks;
using RimWorks.Pickle;
using RimWorks.Pickle.Vanilla;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class IncompatibleModsSteps
{
    [Then("the incompatibility notice matches the loaded mods", TimeoutSeconds = 60)]
    public static async Task CheckNotice(PickleContext ctx)
    {
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);
        string? name = IncompatibleMods.ActiveAtmosphereOverhaul();
        bool aoActive = ModsConfig.IsActive("acutus.AtmosphereOverhaul.release");
        ctx.Assert((name != null) == aoActive, $"Detection {name ?? "none"} disagrees with ModsConfig {aoActive}.");

        var notice = IncompatibleMods.Notice;
        string title = "LocalWeather_IncompatibleTitle".Translate();
        bool open = notice != null && Find.WindowStack.IsOpen(notice);
        Log.Message($"[Incompatible mods] active={name ?? "none"} shown={notice != null} stillOpen={open} text={notice?.text}");
        if (name == null)
        {
            ctx.Assert(notice == null, "Notice shown without Atmosphere Overhaul.");
            return;
        }
        string expected = "LocalWeather_IncompatibleAtmosphereOverhaul".Translate(name);
        ctx.Assert(notice != null && notice.title == title && notice.text == expected && !expected.Contains("LocalWeather_"),
            $"Unexpected notice: {notice?.title} {notice?.text}");
        // The test runner may have closed it on reaching the main menu. Reopen to check it draws.
        if (!open) Find.WindowStack.Add(notice!);
        await ctx.WaitFrames(5);
        await new UiSteps().TakeScreenshot(ctx, "incompatible-notice");
        notice!.Close(doCloseSound: false);
    }
}
