using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Summit;
using Progress = Summit.Progress;

/// <summary>
/// (ridetune) Each ride's own sliders (Tuning.RideKnobs, the TUNE tab's THIS RIDE). For every ride and the snow tube:
///  - at 100% it rides on the very numbers it ships with, and a slider moved changes that ride's number and no other's;
///  - saved, it comes back at the next start, for that ride only; RESET THIS RIDE clears that ride and leaves the rest,
///    RESET SHARED SLIDERS leaves every ride's own;
///  - ridden: the same ten seconds of finger down the same hill end in the same place with every OTHER ride tuned right
///    up, and somewhere else with this ride's own moved (each of the ones felt on the snow, one at a time);
///  - the sheet names the ride being ridden and its sliders move that ride's.
/// Lines start RIDETUNE; the last is "RIDETUNE done: N checks, M failure(s)". Exits 1 on any failure.
///   -batchmode -nographics -quit -projectPath . -executeMethod RideTuneTest.Run
/// </summary>
public static class RideTuneTest
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 120f;
    static int fails, checks;
    static SummitGame game; static Rider r; static RiderBody body;
    static readonly string[] OnSnow = { "turn", "edge", "grip", "skidat", "skidbrake", "coast", "top", "weight", "dig" };

    static void Check(string what, bool ok, string got = "")
    {
        checks++; if (!ok) fails++;
        Debug.Log($"RIDETUNE {(ok ? "PASS" : "FAIL")} {what} {got}");
    }

    static float[] Numbers(int slot)
    {
        var a = new float[Tuning.RideKnobs.Count];
        for (int i = 0; i < a.Length; i++) a[i] = Tuning.RideKnobs[i].get(Rides.OfSlot(slot));
        return a;
    }
    static bool Same(float[] a, float[] b) { for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }

    static void Pick(int slot)
    {
        if (slot >= Rides.Count) Progress.PickTube(); else Progress.PickRide((RideKind)slot);
    }

    /// <summary>Ten seconds down the hill on a ride, the same finger every time: where it ends up.</summary>
    static Vector3 Ridden(int slot)
    {
        Random.InitState(4242);
        Pick(slot);
        typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
        SnowballTest.terrain.Prewarm(); SnowballTest.props.Prewarm();
        typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
        r.input = null;
        Random.InitState(777);
        for (int i = 0; i < 1200; i++)
        {
            float t = i * Dt;
            // (gather way, a carve, the other way on the whole throw: a skid, let go, a light carve)
            r.Steer = t < 4f ? 0f : t < 5f ? 0.6f : t < 6.2f ? -1f : t < 8.5f ? 0f : 0.35f;
            SnowballTest.Step(i);
        }
        return r.Body.position;
    }

    public static void Run()
    {
        try
        {
            SnowballTest.Boot();
            game = SnowballTest.game; r = SnowballTest.r; body = SnowballTest.body;
            MountainRiders.TestWant = 0;
            Tuning.Reset();
            int slots = TopScores.Count;
            var ship = new float[slots][];
            for (int s = 0; s < slots; s++) ship[s] = Numbers(s);
            Table(slots, ship);
            Kept(slots, ship);
            SnowballTest.Mountain(1000);
            Felt(slots);
            Sheet(slots);
        }
        catch (System.Exception e) { Debug.LogError("RIDETUNE exception " + e); fails++; }
        Debug.Log($"RIDETUNE done: {checks} checks, {fails} failure(s)");
        Tuning.Reset();
        RiderInput.TestDrive = false; Progress.PickRide(RideKind.Snowboard);
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    static void Table(int slots, float[][] ship)
    {
        foreach (var k in Tuning.RideKnobs)
        {
            float t = Mathf.InverseLerp(k.min, k.max, 100f);
            Check($"{k.label}: 100% sits with room either way", t > 0.08f && t < 0.92f, $"{t:0.00} along ({k.min} to {k.max})");
        }
        for (int s = 0; s < slots; s++)
        {
            string bad = "";
            for (int i = 0; i < Tuning.RideKnobs.Count; i++)
            {
                var k = Tuning.RideKnobs[i];
                if (!k.Has(s)) continue;
                k.SetT(s, 1f); float hi = k.get(Rides.OfSlot(s)); k.SetT(s, 0f); float lo = k.get(Rides.OfSlot(s));
                if (!(hi > ship[s][i] && lo < ship[s][i])) bad += $" {k.label} {lo}..{hi} about {ship[s][i]}";
                for (int o = 0; o < slots; o++) if (o != s && !Same(Numbers(o), ship[o])) bad += $" {k.label} moved {TopScores.Name(o)}'s";
                k.Set(s, 100f);
                if (k.get(Rides.OfSlot(s)) != ship[s][i]) bad += $" {k.label} not put back";
            }
            Check($"{TopScores.Name(s)}: every slider moves its own number up and down, no other ride's, and 100% is as it ships", bad == "", bad);
        }
    }

    static void Kept(int slots, float[][] ship)
    {
        // every ride at a value of its own, saved; all put back in memory; loaded, each has its own again
        for (int s = 0; s < slots; s++) foreach (var k in Tuning.RideKnobs) { k.Set(s, 60f + 4f * s); Tuning.Save(k, s); }
        var set = new float[slots][]; for (int s = 0; s < slots; s++) set[s] = Numbers(s);
        for (int s = 0; s < slots; s++) foreach (var k in Tuning.RideKnobs) k.Set(s, 100f);
        Tuning.Load();
        bool back = true; for (int s = 0; s < slots; s++) back &= Same(Numbers(s), set[s]) && Tuning.RideChanged(s);
        Check("saved, every ride's own come back at the next start", back);
        var g = Tuning.Knobs[0]; float was = g.get(); g.T = 0.2f; Tuning.Save(g);
        Tuning.ResetShared();
        bool left = true; for (int s = 0; s < slots; s++) left &= Same(Numbers(s), set[s]);
        Check("RESET SHARED SLIDERS puts the shared ones back and leaves the rides' own", left && Mathf.Abs(g.get() - was) < 1e-4f);
        int one = (int)RideKind.Toboggan;
        Tuning.ResetRide(one);
        bool rest = true, gone = true;
        for (int s = 0; s < slots; s++) if (s != one) rest &= Same(Numbers(s), set[s]);
        foreach (var k in Tuning.RideKnobs) gone &= !PlayerPrefs.HasKey(k.Pref(one));
        Check("RESET THIS RIDE puts one ride back, its saved ones gone, and leaves the others", rest && gone && Same(Numbers(one), ship[one]));
        Tuning.Reset();
        bool all = !Tuning.Changed; for (int s = 0; s < slots; s++) all &= Same(Numbers(s), ship[s]);
        Check("everything reset: every ride as it ships", all);
    }

    static void Felt(int slots)
    {
        for (int s = 0; s < slots; s++)
        {
            string n = TopScores.Name(s);
            Ridden(s);   // (the first one on a ride: the hill round it is built)
            Vector3 a = Ridden(s), b = Ridden(s);
            float noise = Vector3.Distance(a, b);
            for (int o = 0; o < slots; o++) if (o != s) foreach (var k in Tuning.RideKnobs) k.SetT(o, 1f);
            float others = Vector3.Distance(a, Ridden(s));
            Tuning.Reset();
            Check($"{n} ridden: with every other ride tuned right up it rides the same", others <= noise + 0.01f, $"{others:0.000} m apart ({noise:0.000} m between two the same)");
            string parts = ""; bool each = true;
            foreach (var k in Tuning.RideKnobs)
            {
                if (System.Array.IndexOf(OnSnow, k.key) < 0 || !k.Has(s)) continue;
                k.SetT(s, k.key == "skidat" ? 0f : 1f);
                float d = Vector3.Distance(a, Ridden(s));
                k.Set(s, 100f);
                parts += $" {k.label} {d:0.0} m";
                if (d < noise + 0.3f) { each = false; parts += " (NOT FELT)"; }
            }
            Check($"{n} ridden: each of its own is felt on the snow", each, parts);
            Check($"{n} ridden: put back, it rides as before", Vector3.Distance(a, Ridden(s)) <= noise + 0.01f);
        }
    }

    static void Sheet(int slots)
    {
        var hud = (Hud)typeof(SummitGame).GetField("hud", NP).GetValue(game);
        var sheet = hud.PauseSettings;
        for (int s = 0; s < slots; s++)
        {
            Pick(s);
            typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
            int head = sheet.RowIndex("TUNE", "THIS RIDE"), turn = sheet.RowIndex("TUNE", "TURN SHARPNESS"), help = sheet.RowIndex("TUNE", "JUMP HELP");
            Tuning.RideKnobs[0].Set(s, 150f);
            string t0 = sheet.RowText(head), t1 = sheet.RowText(turn), t2 = sheet.RowText(help);
            Tuning.RideKnobs[0].Set(s, 100f);
            Check($"{TopScores.Name(s)}: the sheet names it and shows its own", t0.EndsWith("= " + TopScores.Name(s)) && t1.Contains("150%") && (s == (int)RideKind.Snowball) == t2.Contains("NONE (greyed)") && (s >= Rides.Count) == sheet.RowText(sheet.RowIndex("TUNE", "SKID POINT")).Contains("NONE (greyed)"), $"[{t0}] [{t1}] [{t2}]");
        }
    }
}
