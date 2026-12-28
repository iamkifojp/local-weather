// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Globalization;
using System.IO;

namespace PlanetsmithLocalWeather;

/// <summary>Plain words for one hour, written by the offline export. They name only what can be seen.</summary>
internal readonly record struct TrialText(string Title, string Wind, string Above, string Watch, string Change);

/// <summary>
/// The exported weather of the Beijing twin, three game years by the hour, repeated after that. The files come from
/// tools/atmosphere/trial_t2.py and sit in a folder that never ships.
/// </summary>
internal sealed class TrialReplay : WeatherSource
{
    internal const int Hours = 3 * 60 * 24;

    private readonly WeatherMoment[] hours;
    private readonly TrialText[] texts;

    private TrialReplay(WeatherMoment[] hours, TrialText[] texts) => (this.hours, this.texts) = (hours, texts);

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
        var hours = new WeatherMoment[Hours];
        for (int i = 0; i < Hours; i++)
        {
            string[] f = lines[i + 1].Split('\t');
            int text = int.Parse(f[3], CultureInfo.InvariantCulture);
            if (int.Parse(f[0], CultureInfo.InvariantCulture) != i || (uint)text >= (uint)texts.Length)
                throw new InvalidDataException($"Trial hour {i} is out of order or has no text.");
            float N(int column) => float.Parse(f[column], CultureInfo.InvariantCulture);
            hours[i] = new(f[1] switch { "rain" => FallingKind.Rain, "snow" => FallingKind.Snow, _ => FallingKind.None },
                f[2], text, N(4), N(5), N(6), N(7), N(8), N(9), N(10), N(11), N(12), N(13), N(14), N(15), N(16), N(6), N(7));
        }
        return new(hours, texts);
    }

    internal TrialText TextOf(in WeatherMoment moment) => texts[moment.Text];

    protected override bool Has(long hour) => true;

    protected override WeatherMoment Get(long hour) => hours[(int)((hour % Hours + Hours) % Hours)];
}
