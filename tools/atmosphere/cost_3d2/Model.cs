// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.Runtime.InteropServices;
using static System.Math;

/// <summary>
/// Offline port of the frozen 3C-6 storms and the 3D-1 extrapolate_systems forecast, for cost only. Fields, lows, birth
/// draws and each storm's random traits come from files, because numpy's and BLAKE2b's random draws are not reproduced here.
/// </summary>
sealed class Model
{
    internal const int Hour = 2500, Day = 24 * Hour, Year = 60 * Day, Step = 6 * Hour, Trait = 8 + 2 * 114;
    private const double Physical = .0324, Radian = PI / 180;
    private const int Rows = 72, Cols = 144;

    private readonly double[] flow, seas, tsl, psfc, vort, conv, pring, land5, landf, oceanf, lows, phases;
    private readonly double[] reps, members, z, size, openness, season, drawU, traits;
    private readonly long[] lowOff, cellOff, memOff, drawTick, drawReg, drawTrait;
    private readonly ulong[] drawId;
    private readonly double per, warm, cool, width, grow, cold, tear, settle, top, spread, turn, north, spent, gust, span, vary, wane, spin, curl, peak, carry, pole;
    private readonly int lowFirst, knotFirst, knots, late;
    private readonly double[] plainMass;

    internal static bool Profile;
    internal static long MoveTicks, StateTicks;

    internal Model(string folder)
    {
        double[] D(string n) => MemoryMarshal.Cast<byte, double>(File.ReadAllBytes(Path.Combine(folder, n + ".bin"))).ToArray();
        long[] L(string n) => MemoryMarshal.Cast<byte, long>(File.ReadAllBytes(Path.Combine(folder, n + ".bin"))).ToArray();
        (flow, seas, tsl, psfc, vort, conv) = (D("flow"), D("seas"), D("tsl"), D("psfc"), D("vort"), D("conv"));
        (pring, land5, landf, oceanf, lows, phases) = (D("pring"), D("land5"), D("landf"), D("oceanf"), D("lows"), D("phases"));
        (reps, members, z, size, openness, season, drawU, traits) =
            (D("reps"), D("members"), D("z"), D("size"), D("openness"), D("season"), D("drawu"), D("traits"));
        (lowOff, cellOff, memOff, drawTick, drawReg, drawTrait) =
            (L("lowoff"), L("celloff"), L("memoff"), L("drawtick"), L("drawreg"), L("drawtrait"));
        drawId = MemoryMarshal.Cast<byte, ulong>(File.ReadAllBytes(Path.Combine(folder, "drawid.bin"))).ToArray();
        var q = D("scalars");
        per = q[0];
        if (q[1] != 2.5 || flow.Length != 16 * Rows * Cols || q.Length != 6 + 21) throw new InvalidDataException("Grid or rules");
        (lowFirst, knotFirst, knots, late) = ((int)q[2], (int)q[3], (int)q[4], (int)q[5]);
        (warm, cool, width, grow, cold, tear, settle) = (q[6], q[7], q[8], q[9], q[10], q[11], q[12]);
        (top, spread, turn, north, spent, gust, span) = (q[13], q[14], q[15], q[16], q[17], q[18], q[19]);
        (vary, wane, spin, curl, peak, carry, pole) = (q[20], q[21], q[22], q[23], q[24], q[25], q[26]);
        plainMass = new double[(cellOff.Length - 1) * 60];
        for (int r = 0; r < cellOff.Length - 1; r++)
            for (int d = 0; d < 60; d++)
                for (long c = cellOff[r]; c < cellOff[r + 1]; c++) plainMass[r * 60 + d] += Mass(c, d, 0, 0);
    }

    internal readonly record struct Fix(long Tick, double Lon, double Lat, double U, double V, double Wind, double Size, double Front,
        double Raw, double DryH, double Late, double OldU, double OldV, bool HasOld, double Land, bool Ended);
    internal readonly record struct Seg(int Storm, long Tick, double Lon, double Lat, double Dt, double Dq, double Sea, double Moist);
    internal sealed class Storm
    {
        internal ulong Id;
        internal string Name = "";
        internal int Trait, Index = -1;
        internal Fix[] Path = [];
        /// <summary>When a meeting ended it. Warm-up ticks are negative, so no ordinary number can mean "not yet".</summary>
        internal long Death = long.MinValue;
        internal bool Met => Death != long.MinValue;
        internal Seg[] Trail = [];
        internal long Start => Path[0].Tick;
        internal long End => Path[^1].Tick;
        /// <summary>Fixes shown, up to the meeting that ended it.</summary>
        internal int Shown => !Met ? Path.Length : (int)Min(Path.Length, (Death - Start) / Step + 1);
    }
    private readonly record struct State(double V, double Size, double Front, double Age);
    private readonly record struct Env(double Sst, double Land, double Land5, double Q, double Shear, double Vort, double Conv, double Ring, double Front, double Birth);

    /// <summary>All that is needed to go on from a date without the storms before it.</summary>
    internal sealed record Checkpoint(int Draw, Storm[] Living, (long, Storm, Storm)[] Contacts, Seg[] Ledger, int NextIndex);

    private sealed class Order : IComparer<(long When, Storm One, Storm Two)>
    {
        public int Compare((long When, Storm One, Storm Two) a, (long When, Storm One, Storm Two) b) =>
            a.When != b.When ? a.When.CompareTo(b.When) : string.CompareOrdinal(a.One.Name, b.One.Name) is not 0 and var c ? c : string.CompareOrdinal(a.Two.Name, b.Two.Name);
    }

    internal List<Storm> Run(int endDay, int saveDay, out Checkpoint? saved, Checkpoint? from = null)
    {
        saved = null;
        List<Storm> born = [], living = [];
        List<Seg> ledger = [];
        var contacts = new PriorityQueue<(long, Storm, Storm), (long, Storm, Storm)>(new Order());
        int next = 0, start = 0;
        if (from != null)
        {
            // Copies, so a rebuild never changes the storms it started from.
            var copy = from.Living.Concat(from.Contacts.SelectMany(c => new[] { c.Item2, c.Item3 })).Distinct()
                .ToDictionary(s => s, s => new Storm { Id = s.Id, Name = s.Name, Trait = s.Trait, Index = s.Index, Path = s.Path, Death = s.Death, Trail = s.Trail });
            living.AddRange(from.Living.Select(s => copy[s]));
            foreach (var (w, a, b) in from.Contacts) contacts.Enqueue((w, copy[a], copy[b]), (w, copy[a], copy[b]));
            ledger.AddRange(from.Ledger);
            (next, start) = (from.NextIndex, from.Draw);
        }
        Span<double> cooled = stackalloc double[64];
        for (int i = start; i < drawTick.Length; i++)
        {
            long tick = drawTick[i];
            int day = (int)Floor(tick / (double)Day);
            if (day >= endDay) break;
            if (day == saveDay && saved == null)
                // Deaths change later, so freeze them as they stand.
                saved = new(i, Freeze(living, contacts, out var frozen), frozen, [.. ledger], next);
            int region = (int)drawReg[i], date = ((day % 60) + 60) % 60;
            double u = drawU[i];
            if (u >= Min(.95, per * plainMass[region * 60 + date])) continue;
            while (contacts.TryPeek(out var c, out _) && c.Item1 <= tick)
            {
                contacts.Dequeue();
                var (when, one, two) = c;
                if (one.Met || two.Met) continue;
                double p = PowerAt(one, when), q = PowerAt(two, when);
                var loser = p < q || p == q && one.Id > two.Id ? one : two;
                loser.Death = when;
                int gone = loser.Index;
                if (gone >= 0) ledger.RemoveAll(s => s.Storm == gone && s.Tick > when);
            }
            living.RemoveAll(s => s.Met || s.End <= tick);
            long oldest = tick - 576 * Hour;
            ledger.RemoveAll(s => s.Tick < oldest);
            int first = (int)cellOff[region], n = (int)cellOff[region + 1] - first;
            double sum = 0;
            var live = CollectionsMarshal.AsSpan(ledger);
            for (int k = 0; k < n; k++)
            {
                var (dt, dq) = Wake(live, reps[2 * (first + k)], reps[2 * (first + k) + 1], tick);
                sum += cooled[k] = Mass(first + k, date, dt, dq);
            }
            if (u >= Min(.95, per * sum)) continue;
            int trait = (int)drawTrait[i];
            if (trait < 0) throw new InvalidDataException("Candidate without traits");
            double target = traits[trait * Trait] * sum, acc = 0;
            int pick = 0;
            for (; pick < n - 1; pick++) if ((acc += cooled[pick]) > target) break;
            long m0 = memOff[first + pick], m1 = memOff[first + pick + 1];
            long tile = m0 + (long)(traits[trait * Trait + 1] * (m1 - m0));
            double lon = members[2 * tile], lat = members[2 * tile + 1];
            bool blocked = false;
            foreach (var s in living)
            {
                var (x, y) = CentreAt(s, tick);
                if (Abs(y - lat) < 13.5 && Distance(x, y, lon, lat) < 13.5) { blocked = true; break; }
            }
            if (blocked) continue;
            var storm = new Storm { Id = drawId[i], Name = drawId[i].ToString(), Trait = trait };
            storm.Path = Integrate(trait, lon, lat, tick, live);
            storm.Trail = Trail(storm.Path, next);
            if (storm.Trail.Length > 0) { storm.Index = next++; ledger.AddRange(storm.Trail); }
            foreach (var s in living)
            {
                long stop = Min(storm.End, s.End);
                for (long when = ((long)Floor(tick / (double)Hour) + 1) * Hour; when < stop; when += Hour)
                {
                    var (ax, ay) = CentreAt(storm, when);
                    var (bx, by) = CentreAt(s, when);
                    if (Abs(ay - by) < 9 && Distance(ax, ay, bx, by) < 9) { contacts.Enqueue((when, s, storm), (when, s, storm)); break; }
                }
            }
            living.Add(storm);
            born.Add(storm);
        }
        return born;
    }

    private static Storm[] Freeze(List<Storm> living, PriorityQueue<(long, Storm, Storm), (long, Storm, Storm)> contacts, out (long, Storm, Storm)[] frozen)
    {
        var all = contacts.UnorderedItems.Select(c => c.Element).ToArray();
        var copy = living.Concat(all.SelectMany(c => new[] { c.Item2, c.Item3 })).Distinct()
            .ToDictionary(s => s, s => new Storm { Id = s.Id, Name = s.Name, Trait = s.Trait, Index = s.Index, Path = s.Path, Death = s.Death, Trail = s.Trail });
        frozen = [.. all.Select(c => (c.Item1, copy[c.Item2], copy[c.Item3]))];
        return [.. living.Select(s => copy[s])];
    }

    private double Mass(long cell, int day, double dt, double dq)
    {
        long at = (cell * 60 + ((day - late) % 60 + 60) % 60) * 4;
        double sst = z[at], shear = z[at + 1], swirl = z[at + 2], q = z[at + 3];
        if (double.IsNaN(sst)) return 0;
        static double Heat(double x) => Clamp((x - 12) / 14, .25, 1);
        double damp = Clamp(q * Heat(sst - dt) / Heat(sst) * (1 - dq), .05, 1), water = sst - dt;
        double favour = water >= 26 ? 3 * .57 * Clamp((water - 26) / 6, 0, 1) : -.55 * (26 - water);
        return size[cell] * openness[cell] * Exp(favour - .92 * shear / 10 + .58 * Clamp(swirl / .06, -3, 4) + 3 * .97 * (damp - .7)) * season[cell * 60 + day];
    }

    internal static double Distance(double x, double y, double xx, double yy)
    {
        double dx = ((xx - x + 180) % 360 + 360) % 360 - 180;
        dx *= Radian; double a = y * Radian, b = yy * Radian;
        double u = Cos(b) * Sin(dx), v = Cos(a) * Sin(b) - Sin(a) * Cos(b) * Cos(dx);
        return Atan2(Sqrt(u * u + v * v), Sin(a) * Sin(b) + Cos(a) * Cos(b) * Cos(dx)) / Radian;
    }

    private static (double X, double Y, double U, double V) Move(double x, double y, double u, double v, double factor)
    {
        double speed = Sqrt(u * u + v * v);
        if (speed == 0) return (x, y, u, v);
        double arc = speed * factor * Radian, lat = y * Radian, s = Sin(arc), c = Cos(arc), e = u / speed, n = v / speed;
        double sl = Sin(lat), cl = Cos(lat), up = sl * c + cl * s * n, dx = Atan2(e * s, cl * c - sl * s * n), heading = Atan2(e * cl, n * cl * c - sl * s);
        double lon = ((x + dx / Radian + 180) % 360 + 360) % 360 - 180;
        return (lon, Asin(Clamp(up, -1, 1)) / Radian, speed * Sin(heading), speed * Cos(heading));
    }

    internal static (double X, double Y) CentreAt(Storm s, long tick)
    {
        long age = tick - s.Start;
        ref readonly var r = ref s.Path[age / Step];
        long left = age % Step;
        if (left == 0) return (r.Lon, r.Lat);
        var (x, y, _, _) = Move(r.Lon, r.Lat, r.U, r.V, 6 * (left / (double)Step) * Physical);
        return (x, y);
    }

    private static double PowerAt(Storm s, long tick)
    {
        long age = tick - s.Start, left = age % Step;
        double p = s.Path[age / Step].Wind / 50;
        return left == 0 ? p : p + left / (double)Step * (s.Path[age / Step + 1].Wind / 50 - p);
    }

    private static (double Dt, double Dq) Wake(ReadOnlySpan<Seg> rows, double x, double y, long tick)
    {
        double dt = 0, dq = 0, bestT = 0, bestQ = 0;
        int storm = -1;
        foreach (ref readonly var r in rows)
        {
            if (r.Storm != storm)
            {
                (dt, dq) = (dt + bestT, dq + bestQ);
                (bestT, bestQ, storm) = (0, 0, r.Storm);
            }
            if (Abs(y - r.Lat) > 2.5 * r.Moist) continue;
            double age = (tick - r.Tick) / (double)Hour;
            if (!(age > 0 && age <= 576)) continue;
            double d = Distance(x, y, r.Lon, r.Lat);
            if (d <= 2.5 * r.Sea) bestT = Max(bestT, r.Dt * Exp(-.5 * (d / r.Sea) * (d / r.Sea)) * Exp(-age / 192));
            if (d <= 2.5 * r.Moist) bestQ = Max(bestQ, r.Dq * Exp(-.5 * (d / r.Moist) * (d / r.Moist)) * Exp(-age / 60));
        }
        return (Min(dt + bestT, 6), Min(dq + bestQ, .4));
    }

    private static Seg[] Trail(Fix[] path, int index)
    {
        List<Seg> rows = [];
        foreach (var r in path)
        {
            if (r.Land >= .8 || r.Wind <= 10) continue;
            double slow = Clamp(5 / Max(Sqrt(r.U * r.U + r.V * r.V), 2), .55, 2.2), rel = Max(0, r.Wind - 10) / 35;
            rows.Add(new(index, r.Tick, r.Lon, r.Lat, Clamp(2.8 * Pow(rel, 1.8) * slow * (1 - r.Land), 0, 5.5),
                Clamp(.24 * Pow(rel, 1.2) * (1 - .5 * r.Land), 0, .32), Clamp(.55 * r.Size, 1.5, 4.5), Clamp(.7 * r.Size, 2, 5.5)));
        }
        return [.. rows];
    }

    private static (int, int, double) Bracket(long tick)
    {
        double d = Mod(tick, Year) / (double)Day;
        var (a, b, f) = d < 5 ? (3, 0, (d + 10) / 15) : d < 20 ? (0, 1, (d - 5) / 15) : d < 35 ? (1, 2, (d - 20) / 15) : d < 50 ? (2, 3, (d - 35) / 15) : (3, 0, (d - 50) / 15);
        return (a, b, .5 - .5 * Cos(PI * f));
    }

    private static long Mod(long a, long b) => (a % b + b) % b;

    private readonly record struct Cell(int A, int B, int C, int D, double Fx, double Fy)
    {
        internal double In(double[] f, int from) =>
            (1 - Fy) * ((1 - Fx) * f[from + A] + Fx * f[from + B]) + Fy * ((1 - Fx) * f[from + C] + Fx * f[from + D]);
    }

    private static Cell At(double lon, double lat)
    {
        double col = (lon + 178.75) / 2.5, row = Clamp((lat + 88.75) / 2.5, 0, Rows - 1);
        int j = (int)Floor(col), k = Min((int)Floor(row), Rows - 2), l = (j % Cols + Cols) % Cols, r = (l + 1) % Cols;
        return new(k * Cols + l, k * Cols + r, (k + 1) * Cols + l, (k + 1) * Cols + r, col - j, row - k);
    }

    private (double U, double V, double HighU, double HighV) Winds(in Cell c, long tick)
    {
        double at = (Mod(tick, Year) / (double)Day - 5) / 15;
        int i = (int)Floor(at), a = (i % 4 + 4) % 4 * 4, b = ((i + 1) % 4 + 4) % 4 * 4;
        double w = at - i;
        const int n = Rows * Cols;
        return ((1 - w) * c.In(flow, a * n) + w * c.In(flow, b * n), (1 - w) * c.In(flow, (a + 1) * n) + w * c.In(flow, (b + 1) * n),
            (1 - w) * c.In(flow, (a + 2) * n) + w * c.In(flow, (b + 2) * n), (1 - w) * c.In(flow, (a + 3) * n) + w * c.In(flow, (b + 3) * n));
    }

    private Env Sample(double lon, double lat, long tick, in Cell c, in (double U, double V, double HighU, double HighV) w, double front, double birth)
    {
        const int n = Rows * Cols;
        int i = Clamp((int)((lat + 90) / 2.5), 0, Rows - 1), j = (int)(((lon + 180) % 360 + 360) % 360 / 2.5) % Cols, at = i * Cols + j;
        var (lo, hi, f) = Bracket(tick);
        double sst = oceanf[at] <= 0 ? double.NaN : (1 - f) * seas[lo * n + at] + f * seas[hi * n + at];
        double Read(double[] a, in Cell c) => (1 - f) * c.In(a, lo * n) + f * c.In(a, hi * n);
        double p = Read(psfc, c), water = double.IsNaN(sst) ? Read(tsl, c) : sst;
        double q = Clamp((1 - .7 * land5[at]) * (.85 - .025 * p) * Clamp((water - 12) / 14, .25, 1), .05, 1);
        double du = w.HighU - w.U, dv = w.HighV - w.V;
        return new(sst, landf[at], land5[at], q, Sqrt(du * du + dv * dv), Read(vort, c), Read(conv, c), Read(pring, c), front, birth);
    }

    /// <summary>How strongly a passing low's front touches the storm, and the size of the nearest low. Lead moves each low onward.</summary>
    private (double Front, double Birth) Lows(double lon, double lat, double hour, double lead)
    {
        int h = (int)hour - lowFirst;
        if (h < 0 || h >= lowOff.Length - 1) return (0, double.NaN);
        double front = 0, near = 999, birth = double.NaN, fade = lead > 0 ? Exp(-lead / 72) : 1;
        for (long i = lowOff[h] * 8; i < lowOff[h + 1] * 8; i += 8)
        {
            double x = lows[i], y = lows[i + 1];
            if (lead > 0) (x, y) = (((x + lows[i + 2] * lead + 180) % 360 + 360) % 360 - 180, Clamp(y + lows[i + 3] * lead, -89.5, 89.5));
            if (Abs(y - lat) >= 15) continue;
            double d = Distance(lon, lat, x, y);
            if (d < 15) front = Max(front, Clamp(lows[i + 6] * fade * Max(.3, lows[i + 7]) * (1 - d / 15), 0, 1));
            if (d < 12 && d < near) (near, birth) = (d, lows[i + 4]);
        }
        return (front, birth);
    }

    private static Env Trailed(in Env e, double dt, double dq)
    {
        double sst = e.Sst, q = e.Q;
        if (dt > 0 && !double.IsNaN(sst))
        {
            q *= Clamp((sst - dt - 12) / 14, .25, 1) / Clamp((sst - 12) / 14, .25, 1);
            sst -= dt;
        }
        if (dq > 0) q = Clamp(q * (1 - dq), .05, 1);
        return e with { Sst = sst, Q = q };
    }

    private (double U, double V) Regional(double x, double y, long tick)
    {
        double taper = Max(0, Min(1, Min(Abs(y) / 8, (45 - Abs(y)) / 15))), gain = taper * taper * (3 - 2 * taper);
        if (gain == 0) return (0, 0);
        int side = y >= 0 ? 1 : 0;
        Span<double> sum = stackalloc double[2];
        for (int axis = 0; axis < 2; axis++)
            for (int w = 0; w < 2; w++)
            {
                double time = tick / ((w == 0 ? 10d : 6d) * Day);
                int i = (int)Floor(time), at = ((side * 2 + axis) * 2 + w) * knots + i - knotFirst;
                double f = .5 - .5 * Cos(PI * (time - i)), angle = (w == 0 ? 4 : 7) * x * Radian;
                sum[axis] += (1 - f) * Sin(angle + phases[at]) + f * Sin(angle + phases[at + 1]);
            }
        return (gain * 1.15 * sum[0], gain * .80 * sum[1]);
    }

    private static double Gain(double lat)
    {
        double x = Clamp((Abs(lat) - 4) / 8, 0, 1);
        return x * x * (3 - 2 * x);
    }

    /// <summary>The motion the storm settles toward, before memory.</summary>
    private (double U, double V) Steer(double y, in (double U, double V, double HighU, double HighV) w, double wind, double size, double pu, double pv)
    {
        double ab = Abs(y), sgn = Sign(y), f = Abs(Sin(y * Radian)), g = .14 * Exp(-(y / 10) * (y / 10)), old = Sqrt(.06 * .06 + g * g);
        double fade = 1 - Clamp((ab - 25) / 10, 0, 1);
        double strip = fade * (Max(0, old - .025) / Sqrt(f * f + old * old)) * Max(0, -w.U);
        double lv = w.V + sgn * Min(strip, Max(0, -sgn * w.V)), c = Cos(PI * Min(ab, 16) / 32), lu = w.U - .35 * Min(w.U, 0) * c * c;
        double we = .20 + .12 * Clamp((wind - 15) / 40, 0, 1), wn = Max(.375 + .125 * Cos(PI * Clamp((ab - 10) / 10, 0, 1)), we);
        double beta = 2 * Clamp(1 + .08 * (size - 4.5), .85, 1.35);
        return (lu + we * (w.HighU - lu) + pu - .6 * beta * Tanh(ab / 5),
            lv + wn * (w.HighV - lv) + pv + .8 * beta * Tanh(y / 5) + sgn * Min(3, pole * Max(0, ab - 17)));
    }

    private static readonly double Memory = Exp(-6d / 12);

    private static (double U, double V) Relax(bool has, double ou, double ov, double u, double v)
    {
        if (has) (u, v) = (Memory * ou + (1 - Memory) * u, Memory * ov + (1 - Memory) * v);
        double scale = 30 / Max(30, Sqrt(u * u + v * v));
        return (u * scale, v * scale);
    }

    private static double Moisture(double q) => Clamp((q - .28) / .30, 0, 1);

    private State Advance(in State st, ref double dryH, in Env e, double lat, double vigour, double lateH, double life)
    {
        const double dt = 6;
        double land = e.Land, sst = e.Sst, q = e.Q, shear = e.Shear, v = st.V, ab = Abs(lat), phase = st.Front, nxt = v;
        bool sea = !double.IsNaN(sst), wet = land < 1 && sea;
        double dry = Clamp((.70 - q) / .45, 0, 1);
        double relief = Min(e.Front > .25 && ab > 24 && wet && sst < 26 ? .6 : 1, 1 - .65 * phase * Moisture(q));
        if (wet)
        {
            double potential = sst >= 26 ? warm + (top - warm) * Clamp((sst - 26) / 6, 0, 1) : warm * Clamp((sst - cool) / (26 - cool), 0, 1);
            double hard = Max(0, shear - 6) * (.7 + .6 * dry) / width;
            double target = (1 + (vigour - 1) * spread) * potential * (.45 + .55 * Pow(Clamp((q - .15) / .70, 0, 1), .7)) / (1 + hard * hard);
            if (target > peak - 30) target = peak - 30 * Exp(-(target - peak + 30) / 30);
            target *= Pow(Min(1, ab / spin), curl);
            double hold = spent * Pow(life / span, carry / vary);
            target = Max(target, north * phase * Exp(-lateH / hold));
            double fresh = 1 / (1 + Pow(st.Age / life, 4));
            target *= fresh;
            if (target > v) nxt = v + (target - v) * (1 - Exp(-dt / grow)) * (1 - land);
            else
            {
                double loss = settle + cold * Max(0, 26 - sst) * relief + tear * Max(0, (shear - 14) / 10) * (.5 + dry) * relief * (1 - phase)
                    + .010 * Max(0, .55 - q) + wane * (1 - fresh);
                nxt = target + (v - target) * Exp(-loss * dt * (1 - land));
            }
        }
        if (land > 0)
        {
            double floor = 13 * Moisture(q) * Exp(-dryH / 48);
            nxt = nxt > floor ? floor + (nxt - floor) * Exp(-.095 * land * dt) : nxt * Exp(-.02 * land * dt);
        }
        nxt = Max(0, v + Clamp(nxt - v, -2 * dt, 1.5 * dt));
        dryH = Max(0, dryH + dt * land - .5 * dt * (1 - land));

        double age = st.Age + dt, fi = e.Front, coldF = sea ? Max(0, (24 - sst) / 6) : 0;
        double front = Clamp(phase + dt / 24 * (.8 * fi * (ab > 22 ? 1 : .2) + .4 * coldF - .15 * (1 - fi)), 0, 1);
        double goal = Clamp(4 + (1.2 * Clamp(e.Vort / 1.5, -1, 1.5) + .8 * Clamp(e.Conv / 1.5, -.8, 1.2)) + Clamp(e.Ring / 2.5, -1, 1.5)
            + 2.4 * Clamp((ab - 12) / 30, 0, 1) + 1.4 * Clamp(age / 240, 0, 1) + 2.8 * fi * Clamp((ab - 15) / 20, .2, 1), 2.2, 11.2);
        if (land > .6 && fi < .2) goal = .6 * goal + .4 * 2.4;
        double size = Clamp(st.Size + Clamp((goal - st.Size) * (1 - Exp(-dt / 60)), -.30, .40), 2, 11.5);

        double push = !sea || sst < 26 ? .5 * Clamp((shear - 12) / 15, 0, 1) * Clamp((ab - 18) / 10, 0, 1) * Moisture(q) : 0;
        if (wet && sst < 26) push += turn * Clamp((26 - sst) / 6, 0, 1) * Clamp((ab - 25) / 10, 0, 1);
        return new(nxt, size, Clamp(front + dt / 24 * push, 0, 1), age);
    }

    private double Spell(int trait, int h)
    {
        int at = trait * Trait + 5;
        return Min(1, h / 48d) * Sqrt(2d / 3) * (Sin(2 * PI * (h / 120d + traits[at])) + Sin(2 * PI * (h / 192d + traits[at + 1])) + Sin(2 * PI * (h / 312d + traits[at + 2])));
    }

    private Fix[] Integrate(int trait, double x, double y, long start, ReadOnlySpan<Seg> ledger)
    {
        Span<Fix> rows = new Fix[57];
        int own = trait * Trait, n = 0;
        double vigour = traits[own + 2], life = traits[own + 3], dryH = 0, lateH = 0, ou = 0, ov = 0;
        State st = default;
        for (int h = 0; h <= 336; h += 6)
        {
            long tick = start + h * (long)Hour, mark = Profile ? Stopwatch.GetTimestamp() : 0;
            var cell = At(x, y);
            var w = Winds(cell, tick);
            if (Profile) { long now = Stopwatch.GetTimestamp(); MoveTicks += now - mark; mark = now; }
            var (front, birth) = Lows(x, y, Round(tick / (double)Hour), 0);
            if (h == 0) st = new(14, birth > 0 ? Clamp(.55 * birth, 2.8, 6) : 2.8 + 2.8 * traits[own + 4], 0, 0);
            var (dt, dq) = Wake(ledger, x, y, tick);
            var e = Trailed(Sample(x, y, tick, cell, w, front, birth), dt, dq);
            e = e with { Shear = Max(0, e.Shear + gust * Spell(trait, h)) };
            if (Profile) { long now = Stopwatch.GetTimestamp(); StateTicks += now - mark; mark = now; }
            double wind = st.V * Clamp((336 - h) / 24d, 0, 1), gain = Gain(y);
            var (ru, rv) = Regional(x, y, tick);
            int o = own + 8 + h / 6 * 2;
            var goal = Steer(y, w, wind, st.Size, ru + gain * (traits[o] + traits[o + 114]), rv + gain * (traits[o + 1] + traits[o + 115]));
            var (u, v) = Relax(h > 0, ou, ov, goal.U, goal.V);
            bool ended = h == 336 || wind < 10 && h <= 312;
            rows[n++] = new(tick, x, y, u, v, wind, st.Size, st.Front, st.V, dryH, lateH, ou, ov, h > 0, e.Land, ended);
            if (ended) break;
            double nx, ny;
            (nx, ny, ou, ov) = Move(x, y, u, v, 6 * Physical);
            if (Profile) { long now = Stopwatch.GetTimestamp(); MoveTicks += now - mark; mark = now; }
            double before = st.Front;
            st = Advance(st, ref dryH, e, y, vigour, lateH, life);
            lateH += 6 * before;
            (x, y) = (nx, ny);
            if (Profile) StateTicks += Stopwatch.GetTimestamp() - mark;
        }
        return rows[..n].ToArray();
    }

    internal readonly record struct Point(double Lon, double Lat, double Wind, double Size, double Gale);

    /// <summary>Trails known at a tick, left by other storms. Later history is never read.</summary>
    internal List<Seg> Known(List<Storm> storms, Storm self, long tick)
    {
        List<Seg> rows = [];
        long oldest = tick - 576 * Hour;
        foreach (var s in storms)
        {
            if (s == self || s.Start > tick || s.End < oldest) continue;
            foreach (var r in s.Trail)
                if (r.Tick >= oldest && r.Tick <= tick && (!s.Met || r.Tick <= s.Death)) rows.Add(r);
        }
        return rows;
    }

    /// <summary>The 3D-1 extrapolate_systems issue from one fix, up to 120 hours ahead.</summary>
    internal Point[] Issue(Storm s, int fix, ReadOnlySpan<Seg> known)
    {
        ref readonly var r = ref s.Path[fix];
        long issued = r.Tick;
        int age = fix * 6, steps = Min(120, 336 - age), at = s.Trait * Trait + 8 + fix * 2, n = 0;
        double x = r.Lon, y = r.Lat, u = r.U, v = r.V, ou = 0, ov = 0, dryH = r.DryH, lateH = r.Late, spell = Spell(s.Trait, age);
        var st = new State(r.Raw, r.Size, r.Front, age);
        var rows = new Point[steps / 6 + 1];
        for (int lead = 0; lead <= steps; lead += 6)
        {
            long tick = issued + lead * (long)Hour;
            int total = age + lead;
            double wind = st.V * Clamp((336 - total) / 24d, 0, 1);
            var cell = At(x, y);
            var w = Winds(cell, tick);
            var (front, birth) = Lows(x, y, Floor(issued / (double)Hour), lead);
            var (dt, dq) = Wake(known, x, y, tick);
            var e = Trailed(Sample(x, y, tick, cell, w, front, birth), dt, dq);
            e = e with { Shear = Max(0, e.Shear + gust * spell * Exp(-lead / 24d)) };
            if (lead > 0)
            {
                var (ru, rv) = Regional(x, y, issued);
                double wave = Exp(-lead / 72d), slow = Exp(-lead / 36d), fast = Exp(-lead / 9d), gain = Gain(y);
                var goal = Steer(y, w, wind, st.Size, ru * wave + gain * (traits[at] * slow + traits[at + 114] * fast),
                    rv * wave + gain * (traits[at + 1] * slow + traits[at + 115] * fast));
                (u, v) = Relax(true, ou, ov, goal.U, goal.V);
            }
            rows[n++] = new(x, y, wind, st.Size, Gale(wind, st.Size, st.Front));
            if (total == 336 || wind < 10 && total <= 312) break;
            double before = st.Front, nx, ny;
            (nx, ny, ou, ov) = Move(x, y, u, v, 6 * Physical);
            st = Advance(st, ref dryH, e, y, 1, lateH, span);
            lateH += 6 * before;
            (x, y) = (nx, ny);
        }
        return rows[..n];
    }

    private static double Gale(double v, double size, double front)
    {
        const double gale = 17.5;
        if (v < gale) return 0;
        size = Clamp(size, 2, 11.5);
        double rmax = Clamp(.22 + .14 * size - .005 * Max(0, v - 20) + .55 * front, .22, .45 * size);
        double b = Clamp(1.15 + .75 * Clamp((v - 18) / 45, 0, 1) - .35 * Clamp((size - 4) / 6, 0, 1) - .40 * front, .9, 2.1);
        if (size <= rmax) return 0;
        if (v == gale) return rmax;
        double lo = rmax, hi = size;
        for (int i = 0; i < 32; i++)
        {
            double mid = .5 * (lo + hi), ratio = rmax / mid, power = Pow(ratio, b), wind = 0;
            if (mid < size)
                wind = v * Sqrt(power) * Exp(.5 * (1 - Min(power, 80))) * (mid <= .75 * size ? 1 : .5 * (1 + Cos(PI * (mid - .75 * size) / (.25 * size))));
            if (wind >= gale) lo = mid; else hi = mid;
        }
        return lo;
    }

    internal readonly record struct Pass(ulong Id, long First, long Last, double Near);

    /// <summary>Every storm whose winds reach a place, by six-hour fix.</summary>
    internal static List<Pass> Passes(List<Storm> storms, double lon, double lat)
    {
        List<Pass> result = [];
        foreach (var s in storms)
        {
            long first = -1, last = -1;
            double near = 999;
            for (int i = 0; i < s.Shown; i++)
            {
                ref readonly var r = ref s.Path[i];
                if (Abs(r.Lat - lat) > r.Size) continue;
                double d = Distance(r.Lon, r.Lat, lon, lat);
                if (d > r.Size) continue;
                if (near == 999) first = r.Tick;
                (last, near) = (r.Tick, Min(near, d));
            }
            if (near < 999) result.Add(new(s.Id, first, last, near));
        }
        return result;
    }
}

/// <summary>A bounded store of answers per place. A different world empties it.</summary>
sealed class PassCache(int limit)
{
    private readonly Dictionary<(double, double), List<Model.Pass>> kept = [];
    private List<Model.Storm>? world;
    internal int Count => kept.Count;

    internal List<Model.Pass> At(List<Model.Storm> storms, double lon, double lat)
    {
        if (!ReferenceEquals(world, storms)) { kept.Clear(); world = storms; }
        if (kept.TryGetValue((lon, lat), out var known)) return known;
        if (kept.Count >= limit) kept.Clear();
        return kept[(lon, lat)] = Model.Passes(storms, lon, lat);
    }
}
