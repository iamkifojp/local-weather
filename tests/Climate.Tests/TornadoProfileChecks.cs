using System;

namespace PlanetsmithLocalWeather.Tests;

internal static class TornadoProfileChecks
{
    internal static void Check()
    {
        // Round-trip encode/decode for all 8 (Kind, Tier) pairs.
        foreach (TornadoKind kind in new[] { TornadoKind.Typhoon, TornadoKind.Supercell })
        {
            for (int tier = 0; tier <= 3; tier++)
            {
                foreach (float angle in new[] { 0f, 12.5f, 180f, 359.9f, -45f })
                {
                    float encoded = TornadoProfile.EncodeHeading(kind, tier, angle);
                    Require(TornadoProfile.TryDecode(encoded, out TornadoKind decoded, out int decodedTier),
                        $"failed decode {kind} tier {tier} angle {angle}");
                    Require(decoded == kind && decodedTier == tier,
                        $"wrong decode {kind}/{tier} -> {decoded}/{decodedTier}");
                }
                TornadoProfile p = TornadoProfile.For(kind, tier);
                Require(p.CloseRadius > 0f && p.FarRadius > p.CloseRadius && p.MinTicks <= p.MaxTicks,
                    $"bad profile bounds {kind}/{tier}");
                if (tier > 0)
                {
                    TornadoProfile prev = TornadoProfile.For(kind, tier - 1);
                    Require(p.CloseRadius >= prev.CloseRadius && p.DamageScale >= prev.DamageScale &&
                        p.MaxTicks >= prev.MaxTicks && p.VisualScale >= prev.VisualScale,
                        $"non-monotonic tier {kind}/{tier}");
                }
            }
        }

        // Vanilla headings must never decode as ours.
        foreach (float vanilla in new[] { float.NaN, -500f, 0f, 359f, 8300f, 35999f })
            Require(!TornadoProfile.TryDecode(vanilla, out _, out _), $"vanilla {vanilla} decoded as ours");

        // Typhoon spin-ups are strictly narrower, shorter, and visually smaller than supercells.
        TornadoProfile tyPeak = TornadoProfile.For(TornadoKind.Typhoon, 3);
        TornadoProfile scMin = TornadoProfile.For(TornadoKind.Supercell, 0);
        Require(tyPeak.CloseRadius < scMin.CloseRadius && tyPeak.MaxTicks < scMin.MinTicks &&
            tyPeak.VisualScale < scMin.VisualScale, "typhoon peak should be smaller/shorter than supercell min");

        // Every core brings one to ten, more with strength, and none forms in the eye or outside the core.
        Require(TornadoProfile.TyphoonCount(.39f) == 0 && TornadoProfile.TyphoonCount(.4f) == 1 &&
            TornadoProfile.TyphoonCount(.7f) < 10 && TornadoProfile.TyphoonCount(.76f) == 10 && TornadoProfile.TyphoonCount(1f) == 10, "typhoon count ends");
        for (float s = .4f; s < 1f; s += .01f)
            Require(TornadoProfile.TyphoonCount(s) <= TornadoProfile.TyphoonCount(s + .01f), "stronger typhoons bring more");
        Require(TornadoProfile.TyphoonCount(1f, 75 * 75) == 1 && TornadoProfile.TyphoonCount(1f, 200 * 200) == 6 &&
            TornadoProfile.TyphoonCount(1f, 325 * 325) == 17 && TornadoProfile.TyphoonCount(.4f, 75 * 75) == 1 &&
            TornadoProfile.TyphoonCount(.39f, 325 * 325) == 0, "typhoon count follows map area");
        foreach (bool eye in new[] { false, true })
            for (int count = 1; count <= 26; count++)
                for (int i = 0; i < count; i++)
                    foreach (double jitter in new[] { 0, .5, .999 })
                    {
                        double hour = TornadoProfile.TyphoonHour(i, count, jitter, eye);
                        Require(eye ? hour is >= 5.25 and < 6.25 or >= 9.25 and < 11.25 : hour is >= 5.25 and < 9.25,
                            $"typhoon tornado {i}/{count} at hour {hour}");
                    }

        // SupercellPotential climate guards.
        var plains = new StormRegionInputs(40f, 0.90f, -10f, 32f, 1.40f, 0.1f, 0.2f, false, false, false, float.NaN, StormPotential.All);
        float pPlains = TornadoProfile.SupercellPotential(plains, 1f);
        Require(pPlains > 0.6f, $"expected high plains potential, got {pPlains}");
        Require(TornadoProfile.SupercellPotential(plains, 0f) == 0f, "mountains must block supercell");
        Require(TornadoProfile.SupercellPotential(plains with { Belt = 12f }, 1f) == 0f, "tropics must be zero");
        Require(TornadoProfile.SupercellPotential(plains with { Belt = 62f }, 1f) == 0f, "polar must be zero");
        Require(TornadoProfile.SupercellPotential(plains with { Inland = 0.2f }, 1f) == 0f, "coast must be zero");
        Require(TornadoProfile.SupercellPotential(plains with { Moisture = 0.3f }, 1f) == 0f, "desert must be zero");
        Require(TornadoProfile.SupercellPotential(plains with { Summer = 10f }, 1f) == 0f, "low swing must be zero");
        Require(TornadoProfile.SupercellPotential(plains with { Inland = float.NaN }, 1f) == 0f, "NaN must be zero");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"TornadoProfileChecks: {message}");
    }
}
