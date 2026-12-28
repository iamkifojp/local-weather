// SPDX-License-Identifier: GPL-3.0-or-later

using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The trial's weather panel: a small picture of the sky, a headline and the wind. Hovering says what to watch and
/// what may still change. It shows only what a colonist could see. Drag it to move it. English only for the trial.
/// </summary>
internal static class AtmosphereTrialHud
{
    private const float Width = 372f, Height = 84f, Pad = 6f, SkyWidth = 128f;
    private static readonly Color DaySky = new(.44f, .67f, .89f), NightSky = new(.07f, .09f, .18f), DawnSky = new(.84f, .66f, .58f);
    private static readonly Color DayGrey = new(.69f, .72f, .75f), NightGrey = new(.12f, .13f, .18f);

    private static Texture2D? disc;
    private static Vector2? place;
    private static Vector2? grabbed;
    private static float drift;
    private static int driftTick;

    internal static void Draw(Map map, TrialReplay replay)
    {
        WeatherMoment now = replay.At(GenTicks.TicksAbs);
        TrialText text = Words(map, replay.TextOf(now));
        // The colonist bar owns the top edge, so the panel starts below it.
        Vector2 at = place ?? new Vector2((Verse.UI.screenWidth - Width) / 2f, 112f);
        at.x = Mathf.Clamp(at.x, 0f, Mathf.Max(0f, Verse.UI.screenWidth - Width));
        at.y = Mathf.Clamp(at.y, 0f, Mathf.Max(0f, Verse.UI.screenHeight - Height));
        Rect panel = new(at.x, at.y, Width, Height);
        Drag(panel);

        GameFont font = Text.Font;
        TextAnchor anchor = Text.Anchor;
        Color colour = GUI.color;
        bool wrap = Text.WordWrap;
        try
        {
            Widgets.DrawWindowBackground(panel);
            Rect sky = new(panel.x + Pad, panel.y + Pad, SkyWidth, Height - 2f * Pad);
            if (Event.current.type == EventType.Repaint)
                DrawSky(sky, now, AtmosphereAuthority.Read(map).Mode == AuthorityMode.Controlled);

            Rect words = new(sky.xMax + 10f, panel.y + Pad, panel.xMax - sky.xMax - 10f - Pad, Height - 2f * Pad);
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = true;
            Text.Font = GameFont.Small;
            float title = Mathf.Min(44f, Text.CalcHeight(text.Title, words.width));
            Widgets.Label(new Rect(words.x, words.y, words.width, title), text.Title);
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(.78f, .80f, .83f);
            float subY = words.y + title + 1f;
            Rect sub = new(words.x, subY, words.width, panel.yMax - 4f - subY);
            string subText = text.Above.Length > 0 && Text.CalcHeight(text.Wind + "\n" + text.Above, sub.width) <= sub.height
                ? text.Wind + "\n" + text.Above
                : text.Wind;
            Widgets.Label(sub, subText);
        }
        finally
        {
            Text.Font = font;
            Text.Anchor = anchor;
            Text.WordWrap = wrap;
            GUI.color = colour;
        }

        if (grabbed == null && Mouse.IsOver(panel))
        {
            string above = text.Above.Length == 0 ? "" : "\n" + text.Above + ".";
            TooltipHandler.TipRegion(panel, new TipSignal(
                $"{text.Title.Colorize(ColoredText.TipSectionTitleColor)}\n{text.Wind}.{above}\n\n{text.Watch}\n\n{text.Change}", 0x4C570202));
        }
    }

    internal static void ResetDrag() => grabbed = null;

    /// <summary>The export's words, unless the game is keeping different weather on the map.</summary>
    internal static TrialText Words(Map map, TrialText text)
    {
        AuthorityMode mode = AtmosphereAuthority.Read(map).Mode;
        if (mode == AuthorityMode.Yielding)
            return text with
            {
                Title = map.weatherManager.CurWeatherPerceived.LabelCap, Watch = "Something other than the passing weather is deciding this sky.",
                Change = "The usual signs count again once it ends.",
            };
        return mode == AuthorityMode.Held
            ? text with
            {
                Title = "Rain is being held back", Watch = "Cloud and wind still pass over as usual.",
                Change = "Once this ends, only weather that is still on its way can arrive.",
            }
            : text;
    }

    private static void Drag(Rect panel)
    {
        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && panel.Contains(e.mousePosition) &&
            Find.WindowStack.GetWindowAt(e.mousePosition) == null)
        {
            grabbed = e.mousePosition - panel.position;
            e.Use();
        }
        else if (grabbed is { } offset && e.type == EventType.MouseDrag)
        {
            place = e.mousePosition - offset;
            e.Use();
        }
        else if (grabbed != null && e.rawType == EventType.MouseUp)
            grabbed = null;
    }

    private static void DrawSky(Rect rect, in WeatherMoment now, bool falling)
    {
        float day = Mathf.Clamp01((now.Sun + .08f) / .30f);
        Color open = Color.Lerp(NightSky, DaySky, day);
        if (now.Sun is > -.1f and < .18f)
            open = Color.Lerp(open, DawnSky, .55f * (1f - Mathf.Abs(now.Sun - .04f) / .14f));
        Color back = Color.Lerp(open, Color.Lerp(NightGrey, DayGrey, day), .75f * Mathf.Clamp01((now.Cover - .3f) / .7f));

        GUI.BeginGroup(rect);
        try
        {
            float w = rect.width, h = rect.height, ticks = GenTicks.TicksGame % 100000;
            Widgets.DrawBoxSolid(new Rect(0f, 0f, w, h), back);
            if (now.Sun <= .02f)
                for (int i = 0; i < 16; i++)
                    Fill(Scatter(i, 1) * w, Scatter(i, 2) * h * .75f, 1.5f, 1.5f, new Color(1f, 1f, 1f, .85f * Mathf.Clamp01((.02f - now.Sun) / .15f) * Mathf.Clamp01(1f - 2f * now.Cover)));

            // Clouds drift with the ground wind's east–west side. The picture faces north.
            // Add up small steps, so a change of wind bends the drift instead of moving every cloud at once.
            int step = Mathf.Clamp(GenTicks.TicksGame - driftTick, 0, 250);
            driftTick = GenTicks.TicksGame;
            if (now.WindFrom >= 0f)
                drift = Wrap(drift - Mathf.Sin(now.WindFrom * Mathf.Deg2Rad) * now.WindMs * step * .002f, 100000f);
            if (now.High > .08f)
            {
                // A veil thins out towards the horizon.
                float veil = .5f * now.High * Mathf.Clamp01((now.High - .2f) / .2f);
                for (int i = 0; i < 12; i++)
                    Fill(0f, h * .07f * i, w, h * .07f, new Color(.93f, .94f, .97f, veil * (1f - i / 12f)));
                for (int i = 0; i < 7; i++)
                    Fill(Wrap(Scatter(i, 3) * w * 1.8f + drift * .6f, w * 1.8f) - w * .8f, h * (.06f + .36f * Scatter(i, 4)), w * .8f, 1.5f,
                        new Color(1f, 1f, 1f, Mathf.Clamp01(now.High * 7f - i) * (.3f + .5f * now.High)));
            }
            if (now.Mid > .05f)
            {
                Color mid = Color.Lerp(NightGrey, Color.Lerp(new Color(.82f, .84f, .87f), new Color(.59f, .62f, .67f), now.Mid), day);
                for (int i = 0; i < 5; i++)
                    Puff(Wrap(Scatter(i, 5) * w * 1.6f + drift * .8f, w * 1.6f) - w * .3f, h * .40f, w * .34f, h * .12f, mid, Mathf.Clamp01(1.2f * now.Mid));
            }
            if (now.Low > .05f)
            {
                Color light = Color.Lerp(new Color(.20f, .23f, .28f), new Color(.97f, .98f, .99f), day);
                Color dark = Color.Lerp(new Color(.09f, .10f, .14f), new Color(.36f, .39f, .45f), day);
                Color low = Color.Lerp(light, dark, now.Dark);
                float tall = h * Mathf.Lerp(.11f + .07f * now.Low, .13f + .20f * now.Depth, now.Heaped);
                const int most = 12;
                for (int i = 0; i < most; i++)
                {
                    // Each cloud fades in as cover grows, so none pops into view on the hour.
                    float show = Mathf.Clamp01(now.Low * (most + 1) - i);
                    if (show <= 0f)
                        continue;
                    // Back row first and paler, front row lower and darker, so a full sky still reads as clouds.
                    int row = i * 3 / most;
                    float x = Wrap((i * .382f % 1f) * w * 1.4f + drift * (.8f + .1f * row), w * 1.4f) - w * .2f;
                    float y = h * (.24f + .11f * row + .05f * Scatter(i, 9));
                    float half = w * (.10f + .07f * now.Low) * (.8f + .4f * Scatter(i, 6));
                    Color tone = Color.Lerp(Color.Lerp(low, light, .30f), Color.Lerp(low, dark, .25f), row / 2f);
                    Puff(x, y, half, tall, tone, show);
                    Puff(x + half * .75f, y + tall * .25f, half * .75f, tall * .7f, tone, show);
                    Puff(x - half * .75f, y + tall * .3f, half * .7f, tall * .65f, tone, show);
                }
            }
            if (falling && now.Falling != FallingKind.None)
            {
                bool snow = now.Falling == FallingKind.Snow;
                int drops = now.Mm < 1f ? 10 : now.Mm < 6f ? 22 : 40;
                for (int i = 0; i < drops; i++)
                {
                    float fall = Wrap(Scatter(i, 7) * h * .38f + ticks * (snow ? .05f : .3f), h * .38f);
                    Fill(Scatter(i, 8) * w, h * .58f + fall, snow ? 2f : 1f, snow ? 2f : 5f,
                        snow ? new Color(1f, 1f, 1f, .95f) : new Color(.55f, .72f, .98f, .9f));
                }
            }
            Fill(0f, h - 4f, w, 4f, Color.Lerp(new Color(.10f, .10f, .10f), new Color(.32f, .29f, .24f), day));
        }
        finally
        {
            GUI.EndGroup();
        }
        Widgets.DrawBox(rect);

        static void Fill(float x, float y, float width, float height, Color colour)
        {
            if (colour.a > 0f)
                Widgets.DrawBoxSolid(new Rect(x, y, width, height), colour);
        }

        static void Puff(float x, float y, float halfWidth, float halfHeight, Color colour, float alpha)
        {
            GUI.color = new Color(colour.r, colour.g, colour.b, alpha);
            GUI.DrawTexture(new Rect(x - halfWidth, y - halfHeight, 2f * halfWidth, 2f * halfHeight), Disc());
            GUI.color = Color.white;
        }
    }

    // Fixed positions, so the picture never draws from the game's random numbers.
    private static float Scatter(int i, int salt) => Wrap(Mathf.Sin(i * 12.9898f + salt * 78.233f) * 43758.547f, 1f);

    private static float Wrap(float value, float length) => value - Mathf.Floor(value / length) * length;

    private static Texture2D Disc()
    {
        if (disc != null)
            return disc;
        const int size = 64;
        disc = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "LocalWeather_TrialDisc", wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float x = (i % size + .5f) / size * 2f - 1f, y = (i / size + .5f) / size * 2f - 1f;
            pixels[i] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - Mathf.Sqrt(x * x + y * y)) * 6f));
        }
        disc.SetPixels(pixels);
        disc.Apply();
        return disc;
    }
}
