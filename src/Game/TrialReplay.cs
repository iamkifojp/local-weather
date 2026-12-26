// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Globalization;
using System.IO;

namespace PlanetsmithLocalWeather;

internal enum TrialPhase : byte { None, Rain, Snow }

/// <summary>What the exported weather says at one moment. Clouds and shade run from 0 to 1.</summary>
internal readonly record struct TrialMoment(
    TrialPhase Phase, string Sign, int Text, float AnomalyC, float Mm, float WindMs, float WindFrom,
    float Low, float Mid, float High, float Cover, float Dark, float Heaped, float Depth, float Sun, float Shade);

/// <summary>Plain words for one hour, written by the offline export. They name only what can be seen.</summary>
internal readonly record struct TrialText(string Title, string Wind, string Above, string Watch, string Change);

/// <summary>
/// The exported weather of the Beijing twin, three game years by the hour, repeated after that. The files come from
/// tools/atmosphere/trial_t2.py and sit in a folder that never ships.
/// </summary>
internal sealed class TrialReplay
{
    internal const int Hours = 3 * 60 * 24;
    private const int TicksPerHour = 2500;

    private readonly TrialMoment[] hours;
    private readonly TrialText[] texts;

    private TrialReplay(TrialMoment[] hours, TrialText[] texts) => (this.hours, this.texts) = (hours, texts);

    internal static TrialReplay Load(string folder)
    {
        string[] words = File.ReadAllLines(Path.Combine(folder, "texts.tsv"));
        var texts = new TrialText[words.Length - 1];
        for (int i = 0; i < texts.Length; i++)
        {
            string[] f = words[i + 1].Split('\t');
            texts[i] = new(f[0], f[1], f[2], f[3], f[4]);
        }

        string[] lines = File.ReadAllLines(Path.Combine(folder, "hours.tsv"));
        if (lines.Length != Hours + 1)
            throw new InvalidDataException($"Expected {Hours} trial hours, found {lines.Length - 1}.");
        var hours = new TrialMoment[Hours];
        for (int i = 0; i < Hours; i++)
        {
            string[] f = lines[i + 1].Split('\t');
            int text = int.Parse(f[3], CultureInfo.InvariantCulture);
            if (int.Parse(f[0], CultureInfo.InvariantCulture) != i || (uint)text >= (uint)texts.Length)
                throw new InvalidDataException($"Trial hour {i} is out of order or has no text.");
            float N(int column) => float.Parse(f[column], CultureInfo.InvariantCulture);
            hours[i] = new(f[1] switch { "rain" => TrialPhase.Rain, "snow" => TrialPhase.Snow, _ => TrialPhase.None },
                f[2], text, N(4), N(5), N(6), N(7), N(8), N(9), N(10), N(11), N(12), N(13), N(14), N(15), N(16));
        }
        return new(hours, texts);
    }

    internal TrialText TextOf(in TrialMoment moment) => texts[moment.Text];

    /// <summary>The whole hour in effect. Rain, snow and words change on the hour.</summary>
    internal TrialMoment HourAt(long absoluteTick) => hours[Index(absoluteTick)];

    /// <summary>As <see cref="HourAt"/>, with temperature, wind speed and cloud moving smoothly to the next hour.</summary>
    internal TrialMoment At(long absoluteTick)
    {
        int index = Index(absoluteTick);
        TrialMoment a = hours[index], b = hours[(index + 1) % Hours];
        long part = absoluteTick % TicksPerHour;
        float t = (part < 0 ? part + TicksPerHour : part) / (float)TicksPerHour;
        float Mix(float x, float y) => x + (y - x) * t;
        return a with
        {
            AnomalyC = Mix(a.AnomalyC, b.AnomalyC), WindMs = Mix(a.WindMs, b.WindMs),
            Low = Mix(a.Low, b.Low), Mid = Mix(a.Mid, b.Mid), High = Mix(a.High, b.High), Cover = Mix(a.Cover, b.Cover),
            Dark = Mix(a.Dark, b.Dark), Heaped = Mix(a.Heaped, b.Heaped), Depth = Mix(a.Depth, b.Depth),
            Sun = Mix(a.Sun, b.Sun), Shade = Mix(a.Shade, b.Shade),
        };
    }

    private static int Index(long absoluteTick)
    {
        long hour = (long)Math.Floor(absoluteTick / (double)TicksPerHour) % Hours;
        return (int)(hour < 0 ? hour + Hours : hour);
    }
}
