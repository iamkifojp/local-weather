// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>A part of Local Weather's forecast that another mod can show, lock or hide. Values never change within v1.</summary>
public enum WeatherSection
{
    /// <summary>The short local weather line and the day–night difference, on the Terrain and Weather tabs, and the live weather tooltip.</summary>
    Summary = 0,
    Wind = 1,
    /// <summary>The temperature and rain chart.</summary>
    Climograph = 2,
    WetAndDrySeasons = 3,
    YearlyRain = 4,
    /// <summary>The four quarters' temperatures and rain.</summary>
    Quarters = 5,
    /// <summary>Seasonal storm guidance, the local outlook and typhoon passages.</summary>
    Storms = 6,
    /// <summary>Heat waves, cold snaps, volcanic winters and the yearly range.</summary>
    TemperatureExtremes = 7,
}

public enum WeatherAccessKind { Shown = 0, Locked = 1, Hidden = 2 }

/// <summary>What another mod needs to decide whether the player may see a section.</summary>
/// <param name="ChoosingSite">True while the player is still choosing where to land.</param>
/// <param name="PlayerTechLevel">The player faction's technology level, or Undefined before there is one.</param>
public readonly record struct WeatherAccessRequest(
    PlanetTile Tile, WeatherSection Section, bool ChoosingSite, TechLevel PlayerTechLevel);

/// <summary>The answer. A locked section shows its reason in place of the forecast. The default value is shown.</summary>
public readonly record struct WeatherAccess(WeatherAccessKind Kind, string? Reason = null)
{
    public static WeatherAccess Shown => default;
    public static WeatherAccess Hidden => new(WeatherAccessKind.Hidden);
    /// <summary>The reason should already be in the player's language, such as “Needs a weather station”.</summary>
    public static WeatherAccess Locked(string reason) => new(WeatherAccessKind.Locked, reason);
}

/// <summary>The one place that asks. Anything that goes wrong shows the section.</summary>
internal static class WeatherInformation
{
    internal static Func<WeatherAccessRequest, WeatherAccess>? Rule { get; set; }

    internal static WeatherAccess Ask(PlanetTile tile, WeatherSection section)
    {
        if (Rule is not { } rule)
            return WeatherAccess.Shown;
        try
        {
            WeatherAccess answer = rule(new(tile, section, ChoosingSite, PlayerTechLevel));
            return Enum.IsDefined(answer.Kind) ? answer : WeatherAccess.Shown;
        }
        catch (Exception exception)
        {
            // Drawn every frame, so a broken rule must not fail again and again.
            Rule = null;
            Log.Warning($"[Local Weather] Another mod's weather information rule failed, so everything is shown for this session. {exception}");
            return WeatherAccess.Shown;
        }
    }

    internal static bool IsShown(PlanetTile tile, WeatherSection section) => Ask(tile, section).Kind == WeatherAccessKind.Shown;

    /// <summary>The text to draw: the forecast, the reason it is locked, or null when there is nothing to draw.</summary>
    internal static string? Show(PlanetTile tile, WeatherSection section, string? text)
    {
        WeatherAccess access = Ask(tile, section);
        return access.Kind switch
        {
            WeatherAccessKind.Hidden => null,
            WeatherAccessKind.Locked => Reason(access),
            _ => text,
        };
    }

    internal static string Reason(in WeatherAccess access) =>
        string.IsNullOrEmpty(access.Reason) ? "LocalWeather_Locked".Translate().ToString() : access.Reason;

    /// <summary>False when every section the Weather tab draws is hidden.</summary>
    internal static bool AnyShown(PlanetTile tile)
    {
        if (Rule == null)
            return true;
        for (WeatherSection section = WeatherSection.Summary; section <= WeatherSection.TemperatureExtremes; section++)
            if (Ask(tile, section).Kind != WeatherAccessKind.Hidden)
                return true;
        return false;
    }

    internal static bool ChoosingSite => Current.ProgramState != ProgramState.Playing && Find.GameInitData != null;

    internal static TechLevel PlayerTechLevel =>
        Find.World?.factionManager == null ? TechLevel.Undefined : Faction.OfPlayerSilentFail?.def?.techLevel ?? TechLevel.Undefined;
}
