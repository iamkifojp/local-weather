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

    internal static bool Chosen => Current.Game is { } game && games.TryGetValue(game, out var choice)
        ? choice.modern : LocalWeatherMod.Settings.NewWeather;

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
        if (Scribe.mode == LoadSaveMode.LoadingVars)
            choice.modern = version == 12;
    }
}
