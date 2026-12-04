using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Summit;

/// <summary>
/// (mtbtricks) The mountain bike's pedalling, its fakie landings and its air tricks, as the game plays them.
/// - Pedalling: slower than its cruising speed it is pedalled (the cranks go round, the feet on the pedals, and it
///   gains speed for it, gently); faster it coasts, the pedals level and still. Up again after a fall, it pedals away.
/// - Fakie: a 180 lands backwards and rolls on backwards (no fall), the cranks turned back by the wheel; a second 180
///   brings it round ("Fakie 180"), and so does slowing right down; a 360 lands the way it left.
/// - Tricks: every one (BikeTricks) starts on a tap, is posed (every hand and foot within reach of where the trick
///   wants it, the ones at home on their grip or pedal), is let go and finishes before the snow, lands riding and is
///   paid by its name, the harder the more and the longer held the more. Held into the landing it is a bail.
/// - Which trick: every tap is another one; a small air gives only the easy ones, a big one the hard ones too; the
///   same jump gives the same tricks, the next air a different one.
/// Lines start BIKETRICK; exits 1 on any failure. With $BIKETRICK_SHOTS (a folder, and graphics) it writes a picture
/// of every trick from three sides, of the pedalling and of rolling fakie.
/// Run: Unity -batchmode -nographics -quit -projectPath . -executeMethod BikeTrickTest.Run -logFile biketrick.log
/// </summary>
public static class BikeTrickTest
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 120f;
    static SummitGame game; static Rider r; static RiderBody body; static SlopeStreamer terrain; static Forest props; static Camera cam;
    static int fails, checks, stepN, landings;
    static string crash, shots;
    static readonly List<TrickLink> got = new List<TrickLink>();
    static float X0, Z0, lastAir;

    static void Check(string what, bool ok, string gotS = "")
    {
        checks++; if (!ok) fails++;
        Debug.Log($"BIKETRICK {(ok ? "PASS" : "FAIL")} {what} {gotS}");
    }

    public static void Run()
    {
        game = TestHarness.Boot();
        Physics.simulationMode = SimulationMode.Script;
        r = game.rider; body = game.body; terrain = game.terrain; props = game.props; cam = Camera.main;
        r.Link += l => got.Add(l);
        r.Crash += why => crash = why;
        r.Landed += impact => landings++;
        shots = System.Environment.GetEnvironmentVariable("BIKETRICK_SHOTS");
        if (string.IsNullOrEmpty(shots)) shots = null; else Directory.CreateDirectory(shots);
        try
        {
            TestBoot.NewMountain(game, 1000, terrain, props);
            var dress = Object.FindFirstObjectByType<CourseDressing>();
            if (dress != null) { var tgt = dress.target; dress.target = null; dress.Rebuild(); dress.target = tgt; }
            body.SetRide(RideKind.Bike); r.SetRide(body.Ride);
            Z0 = Course.First + 110f; X0 = Slope.Centre(Z0);
            string only = System.Environment.GetEnvironmentVariable("BIKETRICK_ONLY");   // (shots: just the pictures)
            if (only != "shots")
            {
                Pedalling();
                Fakie();
                Tricks();
                Picking();
                Twice();
            }
            if (shots != null) Shots();
        }
        catch (System.Exception e) { Debug.Log("BIKETRICK FAIL exception " + e); fails++; }
        Debug.Log($"BIKETRICK {(fails == 0 ? "PASS" : "FAIL")}: {checks} checks, {fails} failed");
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    // ---------------------------------------------------------------- riding

    /// <summary>A fresh run, the rider put down at (x, z) going v0 down the fall line.</summary>
    static void Start(float x, float z, float v0)
    {
        typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
        typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
        r.input = null;
        r.ResetAt(x, z); body.ResetVisual(); r.Begin();
        r.Body.linearVelocity = Vector3.ProjectOnPlane(Vector3.forward, Slope.Normal(x, z)).normalized * v0;
        terrain.Prewarm(); props.Prewarm();
        got.Clear(); crash = null; landings = 0; lineDx = x - Slope.Centre(z);
        r.TrickX = r.TrickY = 0f; r.GrabHeld = false; r.Steer = 0f;
    }
    static float lineDx;

    /// <summary>One step, the bike kept on its line down the run (hands off in the air).</summary>
    static void Step()
    {
        r.Steer = r.Airborne ? 0f : Mathf.Clamp((Slope.Centre(r.Z + 12f) + lineDx - r.transform.position.x) * 0.06f - r.Heading * 0.8f, -1f, 1f);
        TestHarness.Step(r, body, Dt);
        if (stepN % 24 == 0) { terrain.Prewarm(); props.Prewarm(); }
        if (stepN % 2 == 0 || r.Crashed) body.Apply(r.Crashed ? Dt : 2f * Dt);
        stepN++;
    }
    static void RideFor(float s) { for (float t = 0f; t < s; t += Dt) Step(); }

    /// <summary>
    /// A jump off the piste (a Super Jump's with big: about two seconds of air), script called each step of it with the
    /// air time; ridden on for `after` seconds past the landing. From a fresh run at x unless `on` (then from where it is).
    /// </summary>
    static void Hop(bool big, System.Action<float> script, float after = 0.3f, bool on = false, float x = float.NaN)
    {
        if (!on) { Start(float.IsNaN(x) ? X0 : x, Z0, 18f); RideFor(1f); }
        got.Clear(); crash = null; landings = 0; lastAir = 0f;
        if (big) r.AddSuperJump(10f);
        r.QueuePop(big ? 0.8f : 0.5f);
        bool flew = false; float since = 0f;
        for (float t = 0f; t < 12f; t += Dt)
        {
            r.TrickX = r.TrickY = 0f; r.GrabHeld = false;
            if (r.Airborne) { flew = true; lastAir = r.AirTime; script?.Invoke(r.AirTime); }
            Step();
            if (r.Crashed) break;
            if (flew && !r.Airborne) { since += Dt; if (since > after) break; }
        }
    }

    static string Links() { string s = ""; foreach (var l in got) s += $" [{l.name} {l.points}{(l.sketchy ? " sketchy" : "")}]"; return s == "" ? " -" : s; }
    static bool Landed(string name, out TrickLink link)
    {
        foreach (var l in got) if (l.kind == LinkKind.Trick && l.name == name) { link = l; return true; }
        link = default; return false;
    }
    static Transform FindDeep(Transform t, string name)
    {
        if (t == null) return null;
        foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
        return null;
    }
    static Vector3 Mid(Transform t) { var rr = t.GetComponentInChildren<Renderer>(); return rr != null ? rr.bounds.center : t.position; }
    static float FeetOff()
    {
        var pl = FindDeep(body.BikeGear, "BikePedalL"); var pr = FindDeep(body.BikeGear, "BikePedalR");
        if (pl == null || pr == null || body.Hero == null) return 9f;
        return Mathf.Max(Vector3.Distance(Mid(pl), body.Hero.Foot[0].position), Vector3.Distance(Mid(pr), body.Hero.Foot[1].position));
    }
    static float HandsOff() => body.Hero == null ? 9f : Mathf.Max(Vector3.Distance(body.BikeGripAt(0), body.Hero.Hand[0].position), Vector3.Distance(body.BikeGripAt(1), body.Hero.Hand[1].position));
    /// <summary>How the bike's nose points along the way it is going (1 with it, -1 backwards).</summary>
    static float NoseAlong()
    {
        Vector3 v = r.Velocity; v.y = 0f;
        Vector3 f = body.BikeFrameNow.forward; f.y = 0f;
        return v.sqrMagnitude < 0.01f || f.sqrMagnitude < 0.01f ? 0f : Vector3.Dot(v.normalized, f.normalized);
    }

    // ---------------------------------------------------------------- pedalling

    /// <summary>Ridden for s seconds held at this speed (the hill here would have it past the cruising speed in half a second).</summary>
    static void HeldAt(float speed, float s, System.Action each)
    {
        for (float t = 0f; t < s && !r.Crashed; t += Dt)
        {
            Vector3 v = r.Body.linearVelocity;
            if (!r.Airborne && v.sqrMagnitude > 0.01f) r.Body.linearVelocity = v.normalized * speed;
            Step();
            if (!r.Airborne) each?.Invoke();
        }
    }

    static void Pedalling()
    {
        // slower than the cruising speed: pedalled, the cranks going round with the feet on them
        float slowTop = Rider.BikeCruise - Rider.BikePedalAgain - 0.05f;
        Start(X0, Z0, 5f);
        HeldAt(5f, 0.6f, null);   // (off the start: the standing pose blends out)
        int slowN = 0, slowOn = 0; float turned = 0f, last = body.BikeCrank, feet = 0f, slowMax = 0f;
        HeldAt(5f, 2.5f, () =>
        {
            slowN++; if (r.Pedalling) slowOn++;
            turned += Mathf.DeltaAngle(last, body.BikeCrank); last = body.BikeCrank;
            feet = Mathf.Max(feet, FeetOff()); slowMax = Mathf.Max(slowMax, r.Speed);
        });
        Check("pedalling: under the cruising speed it is pedalled, every step", slowN > 200 && slowOn == slowN && slowMax < slowTop, $"{slowOn} of {slowN} steps at up to {slowMax:0.0} m/s (cruising {Rider.BikeCruise:0.0})");
        Check("pedalling: the cranks go round, the feet on the pedals", turned > 540f && feet < 0.2f, $"cranks {turned:0} deg in 2.5 s, farthest ankle {feet:0.00} m from its pedal");
        // just under the line it is still pedalled; over it, it coasts: pedals level and still
        int nearN = 0, nearOn = 0;
        HeldAt(slowTop - 0.3f, 0.8f, () => { nearN++; if (r.Pedalling) nearOn++; });
        HeldAt(Rider.BikeCruise + 1.5f, 0.6f, null);
        int fastN = 0, fastOff = 0, level = 0; float coastTurned = 0f, fastMin = 99f; last = body.BikeCrank;
        HeldAt(Rider.BikeCruise + 1.5f, 1.5f, () =>
        {
            if (r.Tuck > 0.5f) return;
            fastN++; if (!r.Pedalling) fastOff++;
            coastTurned += Mathf.Abs(Mathf.DeltaAngle(last, body.BikeCrank)); last = body.BikeCrank;
            float a = Mathf.Abs(Mathf.DeltaAngle(0f, body.BikeCrank)); if (Mathf.Min(a, 180f - a) < 20f) level++;
            fastMin = Mathf.Min(fastMin, r.Speed);
        });
        Check("pedalling: just under the cruising speed it is still pedalled", nearN > 60 && nearOn == nearN, $"{nearOn} of {nearN} steps at {slowTop - 0.3f:0.0} m/s");
        Check("pedalling: over the cruising speed it coasts, every step", fastN > 100 && fastOff == fastN && fastMin > Rider.BikeCruise, $"{fastOff} of {fastN} steps at {fastMin:0.0} m/s or more");
        Check("pedalling: coasting, the pedals are level and still", fastN > 100 && level == fastN && coastTurned < 30f, $"level {level} of {fastN} steps, cranks turned {coastTurned:0} deg");
        // slowed again (the hill gives up): pedalled again
        int againN = 0, againOn = 0;
        HeldAt(4f, 0.3f, null);
        HeldAt(4f, 0.8f, () => { againN++; if (r.Pedalling) againOn++; });
        Check("pedalling: slowed again, it is pedalled again", againN > 60 && againOn == againN, $"{againOn} of {againN} steps at 4 m/s");

        // it gains speed for it, gently: the same third of a second with the legs and without
        float With(float pull)
        {
            float was = Rider.BikePedalPull; Rider.BikePedalPull = pull;
            Start(X0, Z0, 2f); RideFor(0.3f);
            Rider.BikePedalPull = was;
            return r.Speed;
        }
        float legs = With(Rider.BikePedalPull), none = With(0f);
        Check("pedalling: it gains speed for it, gently", legs > none + 0.3f && legs - none < Rider.BikePedalPull * 0.3f + 0.05f, $"{legs:0.00} m/s pedalled, {none:0.00} m/s not, 0.3 s from 2 m/s (the pull {Rider.BikePedalPull:0.0} m/s^2 at a standstill, none at {Rider.BikeCruise:0} m/s)");

        // after a fall: up again, and pedalled away
        Start(X0, Z0, 7f); RideFor(0.3f);
        r.DoCrash("Test spill!");
        for (float t = 0f; t < 12f && !r.CanGetUp; t += Dt) Step();
        r.RequestUp = true;
        for (float t = 0f; t < 3f && r.Crashed; t += Dt) Step();
        bool up = !r.Crashed; int ped = 0, n = 0; float v0 = r.Speed;
        for (float t = 0f; t < 1.2f; t += Dt) { Step(); if (!r.Airborne && r.Speed < slowTop) { n++; if (r.Pedalling) ped++; } }
        Check("pedalling: up after a fall, it is pedalled away", up && !r.Crashed && n > 10 && ped == n && r.Speed > v0, $"up {up}, pedalled {ped} of {n} slow steps, {v0:0.0} -> {r.Speed:0.0} m/s");
    }

    // ---------------------------------------------------------------- fakie

    static void Fakie()
    {
        // a 180: landed backwards, and it rolls on backwards
        bool set = false;
        Hop(true, a => { if (!set && a > 0.08f) { set = true; r.ForceTrick(1, 0); } }, 0.05f);
        Check("fakie: a 180 lands backwards and rides away", !r.Crashed && r.Switch && Landed("180", out _), $"crash '{crash}', fakie {r.Switch}, landed{Links()}");
        int n = 0, back = 0, pedalled = 0, sw = 0; float nose = -1f, turned = 0f, last = body.BikeCrank, slowest = 99f, dist = r.Z;
        for (float t = 0f; t < 2.5f && !r.Crashed; t += Dt)
        {
            Step();
            if (r.Airborne) continue;
            n++; if (r.BackPedalling) back++; if (r.Pedalling) pedalled++; if (r.Switch) sw++;
            if (t > 0.4f) nose = Mathf.Max(nose, NoseAlong());
            turned += Mathf.DeltaAngle(last, body.BikeCrank); last = body.BikeCrank;
            slowest = Mathf.Min(slowest, r.Speed);
        }
        Check("fakie: it rolls on backwards (2.5 s, no fall)", !r.Crashed && sw == n && n > 100 && nose < -0.7f && r.Z > dist + 10f, $"crash '{crash}', fakie {sw} of {n} steps, nose along the line {nose:0.00}, {r.Z - dist:0.0} m, slowest {slowest:0.0} m/s");
        Check("fakie: the cranks are turned back by the wheel, nothing pedalled", back == n && pedalled == 0 && turned < -90f, $"back-pedalling {back} of {n}, pedalled {pedalled}, cranks {turned:0} deg");
        // a second 180 brings it round
        set = false;
        Hop(true, a => { if (!set && a > 0.08f) { set = true; r.ForceTrick(1, 0); } }, 0.6f, true);
        Check("fakie: another 180 brings it round (a Fakie 180)", !r.Crashed && !r.Switch && Landed("Fakie 180", out _) && NoseAlong() > 0.7f, $"crash '{crash}', fakie {r.Switch}, nose {NoseAlong():0.00}, landed{Links()}");
        // slowed right down: swung round to face the way it goes
        set = false;
        Hop(true, a => { if (!set && a > 0.08f) { set = true; r.ForceTrick(-1, 0); } }, 0.3f);
        bool was = r.Switch;
        Vector3 v = r.Body.linearVelocity; r.Body.linearVelocity = v.normalized * (Rider.BikeFakieMin - 1f);
        RideFor(0.05f);
        bool round = !r.Switch;
        RideFor(1.0f);
        Check("fakie: slowed right down it is swung round, and pedalled on", was && round && !r.Crashed && NoseAlong() > 0.7f && !r.BackPedalling, $"fakie before {was}, after {!round}, nose {NoseAlong():0.00}, {r.Speed:0.0} m/s");
        // a 360 lands the way it left
        set = false;
        Hop(true, a => { if (!set && a > 0.08f) { set = true; r.ForceTrick(2, 0); } }, 0.5f);
        Check("fakie: a 360 lands forwards", !r.Crashed && !r.Switch && Landed("360", out _) && NoseAlong() > 0.7f, $"crash '{crash}', fakie {r.Switch}, landed{Links()}");
    }

    // ---------------------------------------------------------------- the tricks

    static readonly int[] paid = new int[BikeTricks.Count];

    static void Tricks()
    {
        for (int i = 0; i < BikeTricks.Count; i++) One(i);
        // the harder, the more: what is left of each trick's points without its bonus is the same held the same
        int lo = 99999, hi = 0;
        for (int i = 0; i < BikeTricks.Count; i++) { if (BikeTricks.WhirlRate(i) > 0f) continue; int rest = paid[i] - BikeTricks.Bonus[i]; lo = Mathf.Min(lo, rest); hi = Mathf.Max(hi, rest); }
        Check("tricks: paid by how hard each is (its bonus on the same points)", lo > 100 && hi - lo <= 20 && paid[BikeTricks.Decade] > paid[BikeTricks.Tailwhip] && paid[BikeTricks.Nothing] > paid[BikeTricks.NoFooter] && paid[BikeTricks.NoFooter] > paid[BikeTricks.OneFooter],
              $"without the bonus {lo}..{hi}; One-Footer {paid[BikeTricks.OneFooter]}, No-Footer {paid[BikeTricks.NoFooter]}, Nothing {paid[BikeTricks.Nothing]}, Tailwhip {paid[BikeTricks.Tailwhip]}, Decade {paid[BikeTricks.Decade]}");

        // held longer, paid more
        int Held(float s) { float t0 = -1f; Hop(true, a => { if (t0 < 0f && a > 0.15f) { r.ForceGrab(BikeTricks.Superman); t0 = a; } if (t0 >= 0f) r.GrabHeld = a < t0 + s; }); return Landed("Superman", out var l) ? l.points : -1; }
        int shortHold = Held(0.4f), longHold = Held(1.0f);
        Check("tricks: held longer, paid more", shortHold > 0 && longHold > shortHold + 40, $"Superman held 0.4 s {shortHold}, 1.0 s {longHold}");

        // still in it at the snow: a bail
        float g0 = -1f;
        Hop(true, a => { if (g0 < 0f && a > 0.15f) { r.ForceGrab(BikeTricks.NoFooter); g0 = a; } if (g0 >= 0f) r.GrabHeld = true; });
        Check("tricks: held into the landing is a bail", r.Crashed && crash == Rider.BikeBail, $"crash '{crash}', landed{Links()}");
        g0 = -1f; float whirlAtSnow = 0f;
        Hop(true, a => { if (g0 < 0f && a > 0.3f && a > r.TrickTime - 0.3f) { r.ForceGrab(BikeTricks.Tailwhip); g0 = a; } whirlAtSnow = r.BikeWhirl; });
        Check("tricks: a tailwhip not round at the landing is a bail", r.Crashed && crash == Rider.BikeBail && whirlAtSnow > 20f && whirlAtSnow < 340f, $"crash '{crash}', the frame {whirlAtSnow:0} deg round");
        g0 = -1f;
        Hop(true, a => { if (g0 < 0f && a > 0.15f) { r.TrickTap(); g0 = a; } });
        bool anySketchy = false, anyTrick = false; foreach (var l in got) { if (l.sketchy) anySketchy = true; if (l.kind == LinkKind.Trick) anyTrick = true; }
        Check("tricks: a tap let go in time rides away clean", !r.Crashed && anyTrick && !anySketchy, $"crash '{crash}', landed{Links()}");
        // up again after a bail, everything back in its place
        g0 = -1f;
        Hop(true, a => { if (g0 < 0f && a > 0.15f) { r.ForceGrab(BikeTricks.Nothing); g0 = a; } if (g0 >= 0f) r.GrabHeld = true; });
        for (float t = 0f; t < 12f && !r.CanGetUp; t += Dt) Step();
        r.RequestUp = true;
        for (float t = 0f; t < 3f && r.Crashed; t += Dt) Step();
        RideFor(0.6f);
        Check("tricks: up again after a bail, hands on the grips and feet on the pedals", !r.Crashed && HandsOff() < 0.08f && FeetOff() < 0.2f && body.BikeTrickPosed < 0.01f, $"hands {HandsOff():0.000} m, feet {FeetOff():0.00} m");
    }

    static void One(int i)
    {
        string name = BikeTricks.Names[i];
        bool whirls = BikeTricks.WhirlRate(i) > 0f;
        float holdFor = whirls ? 0.3f : 0.6f, t0 = -1f, maxPose = 0f, weight = 0f, missAll = 0f, missHome = 0f, whirl = 0f, poseEnd = 1f, posedEnd = 1f, whirlEnd = 1f;
        string live = null; int grab = 0, full = 0;
        Hop(true, a =>
        {
            if (t0 < 0f && a > 0.15f) { r.ForceGrab(i); t0 = a; }
            if (t0 < 0f) return;
            r.GrabHeld = a < t0 + holdFor;
            if (r.GrabPose > maxPose) { maxPose = r.GrabPose; grab = r.TrickGrab; }
            whirl = Mathf.Max(whirl, r.BikeWhirl);
            if (r.GrabPose > 0.99f && a > t0 + 0.25f && body.BikeTrickWeight(i) > 0.99f)
            {
                full++; live = r.LiveName; weight = body.BikeTrickPosed;
                if (i >= 5)
                    for (int l = 0; l < 4; l++)
                    {
                        missAll = Mathf.Max(missAll, body.BikeLimbMiss(l));
                        if (body.BikeLimbHome(l) > 0.99f) missHome = Mathf.Max(missHome, body.BikeLimbMiss(l));
                    }
            }
            poseEnd = r.GrabPose; posedEnd = body.BikeTrickPosed; whirlEnd = r.BikeWhirl;
        }, 0.4f);
        bool landed = Landed(name, out var link);
        paid[i] = landed ? link.points : 0;
        Check($"{name}: starts on a tap", grab == i + 1 && maxPose > 0.99f && full > 5 && live == name, $"grab {grab}, pose {maxPose:0.00}, called '{live}'");
        if (i >= 5) Check($"{name}: posed, every limb where the trick has it", weight > 0.99f && missAll < 0.10f && missHome < 0.04f, $"posed {weight:0.00}, farthest limb {missAll:0.000} m from its place, at home {missHome:0.000} m");
        if (whirls) Check($"{name}: goes right round and comes home", whirl > 300f && whirlEnd == 0f, $"{whirl:0} deg, {whirlEnd:0} at the landing");
        Check($"{name}: finishes before the snow and lands riding", !r.Crashed && poseEnd <= 0.01f && posedEnd <= 0.01f && HandsOff() < 0.08f && FeetOff() < 0.2f, $"crash '{crash}', pose {poseEnd:0.00}, posed {posedEnd:0.00}, hands {HandsOff():0.000} m, feet {FeetOff():0.00} m, air {lastAir:0.00} s");
        int least = 100 + BikeTricks.Bonus[i];
        Check($"{name}: paid by its name", landed && !link.sketchy && link.points > least && link.points <= least + 240, $"landed{Links()} (over {least})");
    }

    // ---------------------------------------------------------------- which trick a tap gives

    static int Allowed(float air) => air >= Rider.BikeTier3Air ? 3 : air >= Rider.BikeTier2Air ? 2 : 1;

    static void Picking()
    {
        // every tap another trick: three taps, three tricks, called as they go
        var seen = new List<int>(); var names = new List<string>(); float planned = 0f; int k = 0; float[] at = { 0.15f, 0.6f, 1.05f };
        System.Action<float> three = a =>
        {
            if (planned == 0f) planned = r.TrickTime;
            // (each tap's trick read a moment after it: the tap is taken on the next step)
            if (k > seen.Count && a > at[k - 1] + 0.05f && r.TrickGrab > 0) { seen.Add(r.TrickGrab - 1); names.Add(r.TrickName); }
            if (k < at.Length && a > at[k]) { r.TrickTap(); k++; }
        };
        Hop(true, three, 0.4f);
        var first = new List<int>(seen); string firstNames = string.Join(" | ", names), firstLinks = Links();
        bool distinct = seen.Count == 3 && seen[0] != seen[1] && seen[1] != seen[2] && seen[0] != seen[2];
        bool called = names.Count == 3 && names[0] == BikeTricks.Names[seen[0]] && names[1] == BikeTricks.Names[seen[0]] + " to " + BikeTricks.Names[seen[1]] && names[2] == BikeTricks.Names[seen[2]] + " Combo x3";
        Check("picking: three taps, three different tricks, called as they go", distinct && called && !r.Crashed, $"{firstNames}; landed{firstLinks}; crash '{crash}'");
        int combo = 0; foreach (var l in got) if (l.kind == LinkKind.Trick) combo = l.points;
        Check("picking: a combo pays more than its tricks alone", seen.Count == 3 && combo > paid[seen[0]] + 100 && combo > paid[seen[2]] + 100, $"{combo} against {(seen.Count == 3 ? paid[seen[0]] : 0)} and {(seen.Count == 3 ? paid[seen[2]] : 0)}");
        // the same jump again: the same tricks
        seen.Clear(); names.Clear(); planned = 0f; k = 0;
        Hop(true, three, 0.4f);
        Check("picking: the same jump gives the same tricks", seen.Count == 3 && first.Count == 3 && seen[0] == first[0] && seen[1] == first[1] && seen[2] == first[2] && Links() == firstLinks, $"{string.Join(" | ", names)}; landed{Links()}");
        // the next air of the same run: not the trick just done
        int lastDone = seen.Count > 0 ? seen[seen.Count - 1] : -1; int next = -1; bool tapped = false;
        Hop(true, a => { if (!tapped && a > 0.15f) { tapped = true; r.TrickTap(); } if (tapped && next < 0 && r.TrickGrab > 0) next = r.TrickGrab - 1; }, 0.3f, true);
        Check("picking: the next air starts with a different trick", next >= 0 && next != lastDone, $"{(next >= 0 ? BikeTricks.Names[next] : "-")} after {(lastDone >= 0 ? BikeTricks.Names[lastDone] : "-")}");

        // a small air: only the easy ones; big airs: the hard ones too, and a good spread
        var small = new List<string>(); bool smallOk = true; float smallAir = 0f;
        for (int j = 0; j < 6; j++)
        {
            int g = -1; float T = 0f; bool tap = false;
            Hop(false, a => { if (T == 0f) T = r.TrickTime; if (!tap && a > 0.08f) { tap = true; r.TrickTap(); } if (tap && g < 0 && r.TrickGrab > 0) g = r.TrickGrab - 1; }, 0.2f, false, X0 + (j - 3) * 4f);
            smallAir = Mathf.Max(smallAir, T);
            if (g >= 0) { small.Add(BikeTricks.Names[g]); if (BikeTricks.Tier[g] > Allowed(T)) smallOk = false; }
        }
        Check("picking: a small air gives only the tricks it is big enough for", small.Count >= 4 && smallOk && Allowed(smallAir) < 3, $"air up to {smallAir:0.00} s (tier {Allowed(smallAir)}): {string.Join(", ", small)}");
        var big = new List<string>(); var kinds = new HashSet<int>(); int hard = 0; bool bigOk = true; float bigAir = 99f;
        for (int j = 0; j < 12; j++)
        {
            int g = -1; float T = 0f; bool tap = false;
            Hop(true, a => { if (T == 0f) T = r.TrickTime; if (!tap && a > 0.15f) { tap = true; r.TrickTap(); } if (tap && g < 0 && r.TrickGrab > 0) g = r.TrickGrab - 1; }, 0.2f, false, X0 + (j - 6) * 2.5f);
            bigAir = Mathf.Min(bigAir, T);
            if (g >= 0) { big.Add(BikeTricks.Names[g]); kinds.Add(g); if (BikeTricks.Tier[g] == 3) hard++; if (BikeTricks.Tier[g] > Allowed(T)) bigOk = false; }
        }
        Check("picking: big airs give the hard tricks too, and a spread of them", big.Count == 12 && bigOk && hard >= 4 && kinds.Count >= 6, $"air from {bigAir:0.00} s: {kinds.Count} different, {hard} of the hardest: {string.Join(", ", big)}");
    }

    // ---------------------------------------------------------------- the same twice

    static void Twice()
    {
        string Line()
        {
            string s = "";
            float[] at = { 0.15f, 0.7f }; int k = 0;
            Hop(true, a => { r.TrickX = a > 0.08f && a < 0.9f ? 1f : 0f; if (k < at.Length && a > at[k]) { r.TrickTap(); k++; } }, 0.5f);
            s += Links() + $" crash '{crash}' z {r.Z:0.000} v {r.Speed:0.000}";
            k = 0;
            Hop(true, a => { r.TrickY = a > 0.05f && a < 0.2f ? -1f : 0f; if (k < 1 && a > 0.3f) { r.TrickTap(); k++; } }, 0.5f, true);
            s += Links() + $" crash '{crash}' z {r.Z:0.000} v {r.Speed:0.000} fakie {r.Switch}";
            return s;
        }
        string a1 = Line(), a2 = Line();
        Check("the same line twice comes out the same", a1 == a2, a1 == a2 ? a1 : $"\n  {a1}\n  {a2}");
    }

    // ---------------------------------------------------------------- pictures

    static void Shots()
    {
        // every trick, held whole, from the side, the front and behind (where the game's camera is)
        Start(X0, Z0, 18f); RideFor(1f);
        r.AddSuperJump(10f); r.QueuePop(0.8f);
        for (float t = 0f; t < 3f && !(r.Airborne && r.AirTime > 0.55f); t += Dt) Step();
        var h = body.Hero;
        body.Apply(0f);
        Debug.Log($"BIKETRICK rig: arm {Vector3.Distance(h.UpperArm[0].position, h.LowerArm[0].position) + Vector3.Distance(h.LowerArm[0].position, h.Hand[0].position):0.000} m, leg {Vector3.Distance(h.UpperLeg[0].position, h.LowerLeg[0].position) + Vector3.Distance(h.LowerLeg[0].position, h.Foot[0].position):0.000} m, " +
                  $"hips {body.RollFrame.InverseTransformPoint(h.Hips.position)}, shoulder L {body.RollFrame.InverseTransformPoint(h.UpperArm[0].position)}, hip joint L {body.RollFrame.InverseTransformPoint(h.UpperLeg[0].position)}, " +
                  $"grip L {body.RollFrame.InverseTransformPoint(body.BikeGripAt(0))}, saddle {body.RollFrame.InverseTransformPoint(body.BikeSaddleAt)}, foot L {body.RollFrame.InverseTransformPoint(h.Foot[0].position)}, head {body.RollFrame.InverseTransformPoint(h.Head.position)}");
        Views("00_Air", true);
        for (int i = 0; i < BikeTricks.Count; i++)
        {
            string file = $"{i + 1:00}_{BikeTricks.Names[i].Replace(" ", "").Replace("-", "")}";
            float rate = BikeTricks.WhirlRate(i);
            if (rate > 0f)
            {
                // (going round: a third, a half and three quarters of the way)
                var parts = new List<Texture2D>();
                foreach (float a in new[] { 100f, 180f, 260f }) { r.BikePoseForTest(i, 1f, a); body.Apply(0f); parts.Add(Render(ViewOf(0), 420, 460)); parts.Add(Render(ViewOf(2), 420, 460)); }
                Save(file, parts, 2);
            }
            else { r.BikePoseForTest(i, 1f, 0f); body.Apply(0f); Views(file, true); }
            string miss = ""; for (int l = 0; l < 4; l++) miss += $" {body.BikeLimbMiss(l):0.000}/{body.BikeLimbHome(l):0.0}";
            Debug.Log($"BIKETRICK picture {file}: limbs off their places (m / at home){miss}");
        }
        // half way into a trick (a tap fades each in and out): nothing should fly about on the way
        var half = new List<Texture2D>();
        foreach (int i in new[] { BikeTricks.CanCan, BikeTricks.Turndown, BikeTricks.CandyBar, BikeTricks.SupermanSeatGrab, BikeTricks.Cliffhanger, BikeTricks.NacNac })
        { r.BikePoseForTest(i, 0.5f, 0f); body.Apply(0f); half.Add(Render(ViewOf(0), 420, 460)); half.Add(Render(ViewOf(2), 420, 460)); }
        Save("33_HalfWayIn", half, 4);
        r.BikePoseForTest(0, 0f, 0f); body.Apply(0f);
        // pedalling: four moments of a turn of the cranks, slow on the piste; then coasting
        float zp = Course.First + 40f;
        Start(Slope.Centre(zp), zp, 5f); HeldAt(5f, 0.8f, null);
        var turn = new List<Texture2D>();
        for (int k = 0; k < 4; k++) { body.Apply(Dt); turn.Add(Render(ViewOf(0, 3.6f), 420, 460)); float p0 = r.PedalT; float went = 0f; for (float t = 0f; t < 1f && went < 0.25f; t += Dt) { float was = r.PedalT; HeldAt(5f, Dt * 0.5f, null); went += Mathf.Repeat(r.PedalT - was, 1f); } }
        Debug.Log($"BIKETRICK picture pedalling at {r.Speed:0.0} m/s, pedalling {r.Pedalling}");
        Save("30_Pedalling", turn, 4);
        HeldAt(12f, 1.2f, null); body.Apply(Dt);
        var coast = new List<Texture2D> { Render(ViewOf(0, 3.6f), 420, 460), Render(ViewOf(2, 4.2f), 420, 460) };
        Debug.Log($"BIKETRICK picture coasting at {r.Speed:0.0} m/s, pedalling {r.Pedalling}");
        Save("31_Coasting", coast, 2);
        // fakie: a 180 landed, rolling backwards
        bool set = false;
        Hop(true, a => { if (!set && a > 0.08f) { set = true; r.ForceTrick(1, 0); } }, 0.7f);
        body.Apply(Dt);
        var fk = new List<Texture2D> { Render(ViewOf(0, 3.8f), 420, 460), Render(ViewOf(1, 4.0f), 420, 460), Render(ViewOf(2, 4.4f), 420, 460) };
        Debug.Log($"BIKETRICK picture fakie: {r.Switch}, {r.Speed:0.0} m/s, back-pedalling {r.BackPedalling}");
        Save("32_Fakie", fk, 3);
    }

    struct View { public Vector3 at, look; }
    /// <summary>0 from the side, 1 from the front quarter, 2 from behind and above (the game camera's side).</summary>
    static View ViewOf(int which, float d = 4.8f)
    {
        var p = r.transform.position; var v = r.Velocity; v.y = 0f;
        var f = v.sqrMagnitude > 1f ? v.normalized : Vector3.forward;
        var right = Vector3.Cross(Vector3.up, f);
        Vector3 look = body.Hero.Hips.position - Vector3.up * 0.05f;
        if (which == 0) return new View { at = look + right * d + Vector3.up * 0.15f, look = look };
        if (which == 1) return new View { at = look + f * d * 0.8f - right * d * 0.55f + Vector3.up * 0.5f, look = look };
        return new View { at = look - f * d * 0.85f + right * d * 0.3f + Vector3.up * 1.1f, look = look };
    }

    static void Views(string file, bool three)
    {
        var parts = new List<Texture2D> { Render(ViewOf(0), 420, 460), Render(ViewOf(1), 420, 460) };
        if (three) parts.Add(Render(ViewOf(2), 420, 460));
        Save(file, parts, parts.Count);
    }

    static void Save(string file, List<Texture2D> parts, int cols)
    {
        int w = parts[0].width, hgt = parts[0].height, rows = (parts.Count + cols - 1) / cols;
        var sheet = new Texture2D(w * cols, hgt * rows, TextureFormat.RGB24, false);
        for (int i = 0; i < parts.Count; i++) sheet.SetPixels(i % cols * w, (rows - 1 - i / cols) * hgt, w, hgt, parts[i].GetPixels());
        sheet.Apply();
        File.WriteAllBytes(Path.Combine(shots, file + ".png"), sheet.EncodeToPNG());
        foreach (var t in parts) Object.DestroyImmediate(t);
        Object.DestroyImmediate(sheet);
    }

    static Texture2D Render(View view, int w, int hgt)
    {
        terrain.Prewarm(); props.Prewarm();
        cam.transform.SetPositionAndRotation(view.at, Quaternion.LookRotation(view.look - view.at, Vector3.up));
        var rt = new RenderTexture(w, hgt, 24);
        float fov = cam.fieldOfView;
        cam.targetTexture = rt; cam.aspect = w / (float)hgt; cam.fieldOfView = 42f;
        // skinned meshes don't skin in a batch render: a baked copy of each
        var skins = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None);
        var baked = new List<GameObject>(); var off = new List<SkinnedMeshRenderer>();
        foreach (var sk in skins)
        {
            if (!sk.enabled || !sk.gameObject.activeInHierarchy) continue;
            var m = new Mesh(); sk.BakeMesh(m);
            var g = new GameObject("b", typeof(MeshFilter), typeof(MeshRenderer)); g.layer = sk.gameObject.layer;
            g.GetComponent<MeshFilter>().sharedMesh = m;
            var mr2 = g.GetComponent<MeshRenderer>(); mr2.sharedMaterials = sk.sharedMaterials;
            var mpb = new MaterialPropertyBlock(); sk.GetPropertyBlock(mpb); mr2.SetPropertyBlock(mpb);
            g.transform.SetPositionAndRotation(sk.transform.position, sk.transform.rotation);
            if (sk.bones.Length == 0) g.transform.localScale = sk.transform.lossyScale;
            sk.enabled = false; off.Add(sk); baked.Add(g);
        }
        Canvas.ForceUpdateCanvases();
        cam.Render();
        foreach (var g in baked) { Object.DestroyImmediate(g.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(g); }
        foreach (var sk in off) sk.enabled = true;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, hgt, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, hgt), 0, 0); tex.Apply();
        cam.targetTexture = null; RenderTexture.active = null; cam.fieldOfView = fov;
        Object.DestroyImmediate(rt);
        return tex;
    }
}
