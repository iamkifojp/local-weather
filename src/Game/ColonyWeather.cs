// SPDX-License-Identifier: GPL-3.0-or-later

using System.Runtime.CompilerServices;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>Plain values so removing the mod leaves no types for the loader to resolve.</summary>
internal sealed class ColonyWeather
{
    private static readonly ConditionalWeakTable<Game, ColonyWeather> games = new();
    private bool warned;
    private bool modern = LocalWeatherMod.Settings.NewWeather;
    private TyphoonHistory typhoons = new(LocalWeatherMod.Settings.NewTyphoons);
    // Chosen in the settings but not in force until the window closes.
    private TyphoonDial? picked;

    internal static bool Chosen => Current.Game is { } game && games.TryGetValue(game, out var choice)
        ? choice.modern : LocalWeatherMod.Settings.NewWeather;

    /// <summary>The typhoon settings this save has had, or those a new game would start with.</summary>
    internal static TyphoonHistory Typhoons => Current.Game is { } game && games.TryGetValue(game, out var choice)
        ? choice.typhoons : new(LocalWeatherMod.Settings.NewTyphoons);

    /// <summary>What the settings show: this save's typhoons in a game, those of new games before one.</summary>
    internal static TyphoonDial Picked
    {
        get => Current.Game is { } game && games.TryGetValue(game, out var choice)
            ? choice.picked ?? choice.typhoons.Now : LocalWeatherMod.Settings.NewTyphoons;
        set
        {
            if (Current.Game is { } game && games.TryGetValue(game, out var choice))
                choice.picked = value;
            else
                LocalWeatherMod.Settings.NewTyphoons = value;
        }
    }

    /// <summary>Puts what was picked in force from the next hour. False when nothing changed.</summary>
    internal static bool ApplyTyphoons()
    {
        if (Current.Game is not { } game || !games.TryGetValue(game, out var choice) || choice.picked is not { } dial)
            return false;
        choice.picked = null;
        if (dial == choice.typhoons.Now)
            return false;
        choice.typhoons = choice.typhoons.Change(GenTicks.TicksAbs, dial);
        return true;
    }

    internal static void Begin(Game game) => games.GetOrCreateValue(game);

    internal static void Switch(bool modern)
    {
        var choice = games.GetOrCreateValue(Current.Game);
        choice.modern = modern;
        choice.warned = false;
        LiveAtmosphere.SettingsChanged();
    }

    internal static void Fallback()
    {
        if (Current.Game is not { } game) return;
        var choice = games.GetOrCreateValue(game);
        if (choice.warned) return;
        choice.warned = true;
        LongEventHandler.ExecuteWhenFinished(() =>
        {
            if (Current.Game == game && choice.warned && !LiveAtmosphere.Active)
                Messages.Message("LocalWeather_Fallback".Translate(), MessageTypeDefOf.CautionInput, false);
        });
    }

    /// <summary>One letter for players who had the mod before 1.2, in the first 1.1 game they open. It changes nothing.</summary>
    internal static void TellOnce()
    {
        var settings = LocalWeatherMod.Settings;
        if (settings.ToldOfNewWeather || settings.IsApiOnly || Chosen) return;
        Game game = Current.Game;
        LongEventHandler.ExecuteWhenFinished(() =>
        {
            if (Current.Game != game || Current.ProgramState != ProgramState.Playing || settings.ToldOfNewWeather) return;
            settings.ToldOfNewWeather = true;
            settings.Write();
            Find.LetterStack.ReceiveLetter("LocalWeather_NewLetter".Translate(), "LocalWeather_NewLetterText".Translate(), LetterDefOf.NeutralEvent);
        });
    }

    // Game.LoadGame reads this directly, bypassing Game.ExposeData.
    internal static void Expose(Game __instance)
    {
        if (Scribe.mode is not (LoadSaveMode.Saving or LoadSaveMode.LoadingVars)) return;
        var choice = games.GetOrCreateValue(__instance);
        int version = choice.modern ? 12 : 11;
        Scribe_Values.Look(ref version, "localWeatherModel", 11, forceSave: true);
        // Nothing is written while typhoons are normal, so a save without it has normal ones, whatever new games start with.
        string? typhoons = choice.typhoons.Save();
        Scribe_Values.Look(ref typhoons, "localWeatherTyphoons");
        if (Scribe.mode == LoadSaveMode.LoadingVars)
            (choice.modern, choice.typhoons, choice.picked) = (version == 12, TyphoonHistory.Load(typhoons), null);
    }
}
