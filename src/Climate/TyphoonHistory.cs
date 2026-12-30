// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PlanetsmithLocalWeather;

internal enum TyphoonNumber : byte { Half, ThreeQuarters, Realistic, Unlimited }
internal enum TyphoonStrength : byte { Weak, Balanced, Realistic, Unlimited }

/// <summary>The player's two typhoon settings. Realistic changes nothing. The names are written to saves.</summary>
internal readonly record struct TyphoonDial(TyphoonNumber Many, TyphoonStrength Strong)
{
    internal static readonly TyphoonDial Normal = new(TyphoonNumber.Realistic, TyphoonStrength.Realistic);

    /// <summary>
    /// Each storm cools the sea for the next, so the count changes less than the chance. A third of it leaves half the storms,
    /// and twice as much gives about a third more. See docs/atmosphere/6b2-storm-settings.md.
    /// </summary>
    internal double Chance => Many switch { TyphoonNumber.Half => .33, TyphoonNumber.ThreeQuarters => .6, TyphoonNumber.Unlimited => 2, _ => 1 };
    internal double Strength => Strong switch { TyphoonStrength.Weak => .7, TyphoonStrength.Balanced => .85, TyphoonStrength.Unlimited => 1.3, _ => 1 };

    /// <summary>What was saved, or null when it cannot be read.</summary>
    internal static TyphoonDial? Read(string? text) =>
        text?.Split(',') is [var many, var strong] && Named(many, out TyphoonNumber m) && Named(strong, out TyphoonStrength s) ? new(m, s) : null;

    // Enum.TryParse alone would take a number too.
    private static bool Named<T>(string text, out T value) where T : struct, Enum =>
        Enum.TryParse(text, out value) && Enum.IsDefined(value) && value.ToString() == text;

    public override string ToString() => $"{Many},{Strong}";
}

/// <summary>
/// Every typhoon setting a save has had, and since when. Storms are worked out again on every load, so a storm has to
/// keep the settings it was born with. Never changes once made.
/// </summary>
internal sealed class TyphoonHistory
{
    private readonly (long From, TyphoonDial Dial)[] all;

    internal static readonly TyphoonHistory Normal = new(TyphoonDial.Normal);

    /// <summary>The same settings for all time.</summary>
    internal TyphoonHistory(TyphoonDial dial) : this([(long.MinValue, dial)]) { }

    private TyphoonHistory((long, TyphoonDial)[] all) => this.all = all;

    internal int Count => all.Length;
    internal TyphoonDial Now => all[^1].Dial;
    /// <summary>When the last change began, always on a whole hour.</summary>
    internal long Changed => all[^1].From;

    internal TyphoonDial At(long tick)
    {
        int i = all.Length - 1;
        while (tick < all[i].From)
            i--;
        return all[i].Dial;
    }

    /// <summary>As it was before the last change.</summary>
    internal TyphoonHistory Before => new(all[..^1]);

    /// <summary>With other settings from the next whole hour on.</summary>
    internal TyphoonHistory Change(long now, TyphoonDial dial)
    {
        long from = (Math.DivRem(now, AtmosphereStorm.Hour).Quotient + 1) * AtmosphereStorm.Hour;
        // A change that has not begun yet never happened.
        List<(long From, TyphoonDial Dial)> kept = [.. all.Where((e, i) => i == 0 || e.From < from)];
        if (kept[^1].Dial != dial)
            kept.Add((from, dial));
        return new([.. kept]);
    }

    internal bool Same(TyphoonHistory other) => all.AsSpan().SequenceEqual(other.all);

    /// <summary>For the save. Null when the settings were always normal.</summary>
    internal string? Save() => Same(Normal) ? null :
        string.Join(";", all.Select((e, i) => i == 0 ? e.Dial.ToString() : string.Create(CultureInfo.InvariantCulture, $"{e.From}:{e.Dial}")));

    /// <summary>What was saved. A save without it, or with something unreadable, had normal typhoons.</summary>
    internal static TyphoonHistory Load(string? text)
    {
        var found = new List<(long, TyphoonDial)>();
        long last = -1;
        foreach (string part in text?.Split(';') ?? [])
        {
            string[] halves = part.Split(':');
            long from = long.MinValue;
            if (halves.Length != (found.Count == 0 ? 1 : 2) || TyphoonDial.Read(halves[^1]) is not { } dial || found.Count > 0 &&
                (!long.TryParse(halves[0], NumberStyles.None, CultureInfo.InvariantCulture, out from) || from <= last || from % AtmosphereStorm.Hour != 0))
                return Normal;
            if (found.Count > 0)
                last = from;
            found.Add((from, dial));
        }
        return found.Count == 0 ? Normal : new([.. found]);
    }
}
