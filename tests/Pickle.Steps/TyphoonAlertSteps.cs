using System.Linq;
using System.Threading.Tasks;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorks.Pickle;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather.Tests;

public static partial class StormScheduleSteps
{
    [Given("a coastal colony faces an isolated typhoon", TimeoutSeconds = 300)]
    public static async Task PrepareTyphoonAlerts(PickleContext ctx)
    {
        StormSwitches.TestsDecide = false;
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        LocalWeatherMod.Settings.ResetStorms();
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed,
            StormFixtureBaseline.DevWorldCoverage, Coast);
    }

    [Then("local signs and the typhoon countdown follow the passage")]
    public static void CheckTyphoonAlerts(PickleContext ctx)
    {
        var map = MapAt(Coast);
        var dates = TileTyphoons.Between(map.Tile, First, Last);
        var p = dates.First(x => x.Formed <= x.Arrival - 36 * Hour &&
            dates.All(y => y.Id == x.Id || y.Departure < x.Arrival - 37 * Hour || y.Arrival > x.Arrival + 36 * Hour));
        var quiet = new Alert_TyphoonSigns();
        var critical = new Alert_TyphoonWarning();
        ctx.Assert(AlertsReadout.allAlertTypesCached.Contains(quiet.GetType()) &&
            AlertsReadout.allAlertTypesCached.Contains(critical.GetType()), "RimWorld did not discover the alerts");
        ctx.Assert(quiet.Priority == AlertPriority.Medium && critical.Priority == AlertPriority.Critical, "Alert priorities");
        Ordinary(map, "Clear", 5000);
        SetAbs(p.Arrival - 36 * Hour - 1);
        ctx.Assert(!quiet.GetReport().active && !critical.GetReport().active, "Signs started early");
        SetAbs(p.Arrival - 36 * Hour);
        ctx.Assert(quiet.GetReport().active && quiet.GetLabel().Contains("Unusual swells"), "Missing coastal swells");
        var seen = TyphoonSigns.None;
        for (int i = 0; i < 96; i++)
            seen |= TyphoonNotice.VisibleSigns(map, false, GenTicks.TicksAbs + i * Hour / 4);
        ctx.Assert(seen == (TyphoonSigns.Cirrus | TyphoonSigns.Sunset), $"Inland signs {seen}");
        foreach (var obscured in new[] { "Fog", "Rain", "SnowGentle" })
        {
            Ordinary(map, obscured, 5000);
            ctx.Assert(TyphoonNotice.VisibleSigns(map, true, GenTicks.TicksAbs) == TyphoonSigns.Swells,
                $"Sky signs visible in {obscured}");
        }
        Ordinary(map, "Clear", 5000);
        SetAbs(p.Warning - 1);
        ctx.Assert(quiet.GetReport().active && !critical.GetReport().active, "Warning began too soon");
        SetAbs(p.Warning);
        ctx.Assert(!quiet.GetReport().active && critical.GetReport().AllCulprits.Single().Map == map &&
            critical.GetLabel().Contains("12 h") && critical.GetLabel().Contains(map.Parent.LabelCap.ToString()),
            $"Warning handoff {critical.GetLabel()}");
        SetAbs(p.Arrival - 1);
        ctx.Assert(critical.GetReport().active && critical.GetLabel().Contains("Under 1 h"), "Final countdown");
        LocalWeatherMod.Settings.Typhoons = false;
        ctx.Assert(!critical.GetReport().active && !quiet.GetReport().active, "Alerts while disabled");
        LocalWeatherMod.Settings.Typhoons = true;
        SetAbs(p.Arrival);
        ctx.Assert(!critical.GetReport().active && !quiet.GetReport().active, "Warning remained at arrival");
        SetAbs(p.Warning);
        Find.TickManager.ResetSettlementTicks();
        ctx.Assert(!critical.GetReport().active && !quiet.GetReport().active, "Warning during settlement grace");
    }
}
