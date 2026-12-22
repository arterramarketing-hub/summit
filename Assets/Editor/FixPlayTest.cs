using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Summit;
using Progress = Summit.Progress;

/// <summary>
/// (fixplay) The riding input, scoring and mission fixes from the audit (physics.md P1-P4, progression.md PR-1, PR-3,
/// PR-4), each held to:
///  1. GETUP a jump asked for before a fall, or tapped while down, is never taken on getting up (no pop, no hop off a
///     low rock's left-over lift);
///  2. CLOSE a close call is once per obstacle per pass: two posts in reach for a second pay two, not ten; passed
///     again later they pay again; a low rock ridden over pays none;
///  3. BUFFER a jump tapped early in a hop is dropped; one tapped just before touchdown fires on landing; a tap on the
///     way down onto a rail never pops the board straight off it;
///  5. GRAB one grab landed with a Big Air counts once toward its grab mission;
///  6. TRICKS the end card's tricks and "Land N tricks" count spins, flips, grabs, rails and boxes, and spins on the
///     snow, never airs, close calls, smashes, chair hops, bonuses; a spin on the snow is not an air's "360";
///  7. RIDES the day's missions as the snow tube and the snowball see them (a year of days): nothing they cannot do,
///     worded for them; changing rides keeps each mission's own progress; a save from before still loads.
/// Lines start FIXPLAY; the last is "FIXPLAY done: N checks, M failure(s)". Exits 1 on any failure.
/// Batch: -batchmode -nographics -quit -projectPath . -executeMethod FixPlayTest.Run -logFile fixplay.log
/// </summary>
public static class FixPlayTest
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 120f;
    static SummitGame game; static Rider r; static RiderBody body; static SlopeStreamer terrain; static Forest props;
    static RiderInput input;
    static int checks, fails, jumps;
    static readonly List<TrickLink> links = new List<TrickLink>();
    static readonly List<GameObject> made = new List<GameObject>();

    static void Check(string what, bool ok, string got = "")
    {
        checks++; if (!ok) fails++;
        Debug.Log($"FIXPLAY {(ok ? "PASS" : "FAIL")} {what} {got}");
    }

    public static void Run()
    {
        try
        {
            game = TestHarness.Boot();
            Physics.simulationMode = SimulationMode.Script;
            r = game.rider; body = game.body; terrain = game.terrain; props = game.props;
            input = r.input != null ? r.input : Object.FindFirstObjectByType<RiderInput>();
            r.Jumped += () => jumps++;
            r.Link += l => links.Add(l);
            GetUp();
            CloseCalls();
            Buffer();
            RailLanding();
            GrabAndTricks();
            RideMissions();
        }
        catch (System.Exception e) { Debug.LogError("FIXPLAY exception " + e); fails++; }
        foreach (var g in made) if (g != null) Object.DestroyImmediate(g);
        Debug.Log($"FIXPLAY done: {checks} checks, {fails} failure(s)");
        Progress.PickRide(RideKind.Snowboard);
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>A fresh run, the rider put down at (x, z) going v0 down the fall line (the game's own run start: missions on).</summary>
    static void Start(float x, float z, float v0)
    {
        typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
        typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
        r.input = null;
        r.ResetAt(x, z); body.ResetVisual(); r.Begin();
        r.Body.linearVelocity = Vector3.ProjectOnPlane(Vector3.forward, Slope.Normal(x, z)).normalized * v0;
        terrain.Prewarm(); props.Prewarm();
        jumps = 0; links.Clear();
    }

    static void Step(int n)
    {
        TestHarness.Step(r, body, Dt);
        game.TestPoints(Dt);
        if (n % 24 == 0) { terrain.Prewarm(); props.Prewarm(); }
        if (n % 2 == 0 || r.Crashed) body.Apply(r.Crashed ? Dt : 2f * Dt);
    }

    static float SteerTo(float x) => Mathf.Clamp((x - r.transform.position.x) * 0.06f - r.Heading * 0.8f, -1f, 1f);

    static bool PopPending => (bool)typeof(Rider).GetField("popPending", NP).GetValue(r);
    static T Get<T>(string field) => (T)typeof(Rider).GetField(field, NP).GetValue(r);
    static void Set(string field, object v) => typeof(Rider).GetField(field, NP).SetValue(r, v);

    /// <summary>A tap the player's input calls a jump, read by the rider's own Update (as a frame on the phone).</summary>
    static void TapJump()
    {
        var was = r.input;
        r.input = input;
        if (Time.timeScale <= 0f) Time.timeScale = 1f;   // (the rider's Update reads nothing while paused)
        typeof(RiderInput).GetProperty("Jump").SetValue(input, true);
        typeof(Rider).GetMethod("Update", NP).Invoke(r, null);
        typeof(RiderInput).GetProperty("Jump").SetValue(input, false);
        r.input = was;
    }

    static GameObject Post(Vector3 at, Vector3 size, string label)
    {
        var g = new GameObject("FixPlay " + label);
        g.transform.position = at;
        g.AddComponent<BoxCollider>().size = size;
        g.AddComponent<Obstacle>().label = label;
        made.Add(g);
        return g;
    }

    /// <summary>A spot on the piste with no obstacle within `clear` m.</summary>
    static Vector3 EmptySpot(float z0, float clear)
    {
        var buf = new Collider[256];
        for (float z = z0; z < z0 + 2000f; z += 23f)
        {
            float x = Slope.Centre(z);
            var p = new Vector3(x, Slope.DrawnHeight(x, z) + Rider.R, z);
            int k = Physics.OverlapSphereNonAlloc(p, clear, buf, ~0, QueryTriggerInteraction.Ignore);
            bool any = false;
            for (int i = 0; i < k && !any; i++) any = buf[i].attachedRigidbody != r.Body && buf[i].GetComponentInParent<Obstacle>() != null;
            if (!any) return p;
        }
        return new Vector3(Slope.Centre(z0), Slope.DrawnHeight(Slope.Centre(z0), z0) + Rider.R, z0);
    }

    static int CloseCount() { int n = 0; foreach (var l in links) if (l.kind == LinkKind.CloseCall) n++; return n; }

    // ---------------------------------------------------------------- 1 (and 4): getting up

    static void GetUp()
    {
        float z = Course.First + 110f, x = Slope.Centre(z);
        Start(x, z, 12f);
        int n = 0;
        for (; n < 60; n++) { r.Steer = SteerTo(x); Step(n); }
        // a jump asked for the very step the fall comes (a tap the same frame as the tree)
        r.QueuePop(Rider.TapPop);
        r.DoCrash("Tree!");
        bool atCrash = !PopPending;
        // taps while down (the double taps of an impatient player while the fall plays out)
        for (int i = 0; i < 20; i++) { TapJump(); Step(n++); }
        bool whileDown = !PopPending;
        Check("1 GETUP a jump asked for as the fall comes is dropped, and taps while down queue none", atCrash && whileDown, $"cleared at the crash={atCrash}, none queued while down={whileDown}");

        // however one got there (any path that left the latch set) and a low rock's lift left from the fall: up
        r.QueuePop(Rider.TapPop);
        Set("overLift", 0.4f);
        Set("crashTimer", 0f);
        r.RequestUp = true;
        jumps = 0;
        for (int i = 0; i < 240 && r.Crashed; i++) Step(n++);
        bool up = !r.Crashed;
        bool clean = !PopPending && Get<float>("overLift") < 1e-4f;
        float rise = 0f, snow0 = r.transform.position.y;
        for (int i = 0; i < 120; i++)
        {
            Step(n++);
            var p = r.transform.position;
            rise = Mathf.Max(rise, p.y - (Slope.DrawnHeight(p.x, p.z) + Rider.R));
        }
        Check("1 GETUP up again: no jump on the first steps, no hop", up && clean && jumps == 0 && !r.Airborne && rise < 0.15f,
            $"up={up} latch and lift cleared={clean} jumps={jumps} highest over the snow {rise:0.00} m");
    }

    // ---------------------------------------------------------------- 2: close calls

    static void CloseCalls()
    {
        var spot = EmptySpot(Course.First + 300f, 9f);
        Start(spot.x, spot.z, 0f);
        r.Stop();
        var p = r.Body.position;
        float y = Slope.DrawnHeight(p.x, p.z);
        Post(new Vector3(p.x - 1.3f, y + 2f, p.z), new Vector3(0.4f, 4f, 0.4f), "Tree");
        Post(new Vector3(p.x + 1.3f, y + 2f, p.z + 0.3f), new Vector3(0.4f, 4f, 0.4f), "Tree");
        Physics.SyncTransforms();
        var calls = typeof(Rider).GetMethod("CloseCalls", NP);
        System.Action<Vector3, float> ride = (at, secs) =>
        {
            for (float t = 0f; t < secs; t += Dt) { r.Speed = 20f; r.Airborne = false; calls.Invoke(r, new object[] { Dt, at }); }
        };
        links.Clear();
        ride(p, 1f);
        int first = CloseCount();
        Check("2 CLOSE two trees in reach for a whole second: one close call each, not one every look", first == 2, $"{first} close call(s)");
        ride(p + Vector3.up * 40f, 1.5f);   // (away, out of reach of both, and of anything else)
        ride(p, 0.5f);
        int again = CloseCount() - first;
        Check("2 CLOSE passed again after a while out of reach: each pays again, once", again == 2, $"{again} more");
        foreach (var g in made) if (g != null) Object.DestroyImmediate(g);
        made.Clear();

        // a low rock beside and under the board: ridden over (the board's ground), never missed
        float yb = Slope.DrawnHeight(p.x + 0.6f, p.z + 0.8f);
        var rock = Post(new Vector3(p.x + 0.6f, yb + 0.1f, p.z + 0.8f), new Vector3(0.6f, 0.3f, 0.6f), "Rock");
        Physics.SyncTransforms();
        typeof(Rider).GetMethod("OverStep", NP).Invoke(r, new object[] { p, Vector3.forward * 20f });
        bool over = r.RidesOver(rock.GetComponent<Collider>());
        links.Clear();
        ride(p + Vector3.up * 40f, 1.5f);
        ride(p, 1f);
        Check("2 CLOSE a low rock ridden over: no close call", over && CloseCount() == 0, $"ridden over={over}, {CloseCount()} close call(s)");
        foreach (var g in made) if (g != null) Object.DestroyImmediate(g);
        made.Clear();
        Physics.SyncTransforms();
        typeof(Rider).GetMethod("OverStep", NP).Invoke(r, new object[] { p, Vector3.zero });
    }

    // ---------------------------------------------------------------- 3: the jump buffer

    /// <summary>A hop on the piste; a jump queued at tick `tapAt` of the air (-1: none). The ticks the air lasted, and the jumps.</summary>
    static int Hop(int tapAt, out int jumped, out bool trickAir)
    {
        float z = Course.First + 110f, x = Slope.Centre(z);
        Start(x, z, 10f);
        int n = 0, air = -1, landed = -1, after = 0; trickAir = false;
        for (; n < 1200; n++)
        {
            r.Steer = r.Airborne ? 0f : SteerTo(x);
            if (n == 90) r.QueuePop(0f);   // (the smallest pop)
            if (air >= 0 && landed < 0)
            {
                int k = n - air;
                if (k == tapAt) r.QueuePop(Rider.TapPop);
                trickAir |= Get<bool>("trickAir");
            }
            Step(n);
            if (air < 0 && r.Airborne) air = n;
            else if (air >= 0 && landed < 0 && !r.Airborne) landed = n;
            if (landed >= 0 && ++after > 90) break;
        }
        jumped = jumps;
        return landed - air;
    }

    static void Buffer()
    {
        int ticks = Hop(-1, out int j0, out bool trick0);
        float t = ticks * Dt;
        Check("3 BUFFER (a hop to tap in: long enough for an early tap to go stale)", t > Rider.JumpBuffer + 0.12f && j0 == 1, $"air {t:0.00} s (a trick air: {trick0}), jumps {j0}");
        Hop(5, out int early, out _);
        Check("3 BUFFER a jump tapped early in the hop is dropped: no jump on landing", early == 1, $"tapped {5 * Dt:0.00} s after takeoff of {t:0.00} s: jumps {early} (1 is the hop itself)");
        int late = Mathf.Max(1, ticks - 12);
        Hop(late, out int buffered, out _);
        Check("3 BUFFER a jump tapped just before touchdown fires on landing", buffered == 2, $"tapped {(ticks - late) * Dt:0.00} s before touchdown: jumps {buffered}");
    }

    /// <summary>Into the air at s metres along the rail (h over its line), flying along it; a jump asked for `tapAgo` s before.
    /// Whether the board took the rail, and how long it stayed on it with no jump.</summary>
    static bool Drop(Course.Feature f, float s, float h, bool tapNow, out float on, out int jumped)
    {
        Vector3 dir = (f.b - f.a).normalized;
        Vector3 at = f.a + dir * s + Vector3.up * (h + Rider.R);
        Start(at.x, at.z, 0f);
        r.Body.position = at; r.transform.position = at;
        r.Airborne = true;
        r.Body.linearVelocity = dir * 12f;
        if (tapNow) r.QueuePop(Rider.TapPop);
        jumps = 0;
        bool took = false; on = 0f;
        for (int n = 0; n < 360; n++)
        {
            r.Steer = 0f;
            Step(n);
            if (r.Grinding) { took = true; on += Dt; }
            else if (took) break;
            if (!took && !r.Airborne) break;
        }
        jumped = jumps;
        return took;
    }

    static void RailLanding()
    {
        Course.Feature? rail = null;
        for (int c = 0; c < 3 && rail == null; c++)
            foreach (var f in Course.FeaturesOf(c)) if (f.kind == Course.Kind.Rail && f.Length > 12f) { rail = f; break; }
        if (rail == null) { Check("3 BUFFER no rail found to land on", false); return; }
        var fr = rail.Value;
        // a tap at the start of a 0.4 s drop onto it (gone stale on the way down), and one the step before it lands
        float tFall = 0.4f, h = 0.3f + 0.5f * 22f * tFall * tFall, s0 = 1f - 12f * tFall;
        bool took1 = Drop(fr, s0, h, true, out float on1, out int j1);
        bool took2 = Drop(fr, 1f, 0.35f, true, out float on2, out int j2);
        Check("3 BUFFER onto a rail from the air with a stale tap: it grinds on, no pop off", took1 && j1 == 0 && on1 > 0.3f, $"took it={took1}, on it {on1:0.00} s, jumps {j1}");
        Check("3 BUFFER onto a rail with a tap on the way down: it grinds on, no pop off", took2 && j2 == 0 && on2 > 0.3f, $"took it={took2}, on it {on2:0.00} s, jumps {j2}");
    }

    // ---------------------------------------------------------------- 5 and 6: the grab mission, the tricks count

    static void GrabAndTricks()
    {
        float z = Course.First + 110f, x = Slope.Centre(z);
        Start(x, z, 18f);
        var kept = new List<Missions.Mission>(Missions.Today);
        Missions.Today.Clear();
        var grabs = new List<Missions.Mission>();
        foreach (var g in new[] { "Indy", "Melon", "Method", "Mute", "Stalefish", "Tail Grab", "Nose Grab", "Japan", "Roast Beef", "Crail", "Truck Driver" })
        {
            var m = new Missions.Mission { kind = Missions.Kind.Trick, match = g, target = 99, title = g };
            grabs.Add(m); Missions.Today.Add(m);
        }
        var tricks = new Missions.Mission { kind = Missions.Kind.Tricks, target = 999, title = "tricks" };
        var spins = new Missions.Mission { kind = Missions.Kind.Trick, match = "360", target = 99, title = "360s" };
        var close = new Missions.Mission { kind = Missions.Kind.CloseCalls, target = 999, title = "close" };
        Missions.Today.Add(tricks); Missions.Today.Add(spins); Missions.Today.Add(close);
        int t0 = Missions.RunTricks;

        // a Super Jump with one grab tapped: a big air and the grab
        bool popped = false, flew = false, tapped = false; int n = 0; float airAt = 0f;
        for (float t = 0f; t < 12f; t += Dt, n++)
        {
            if (!popped && !r.Airborne && t > 1f) { r.AddSuperJump(30f); r.QueuePop(0.8f); popped = true; }
            if (popped && r.Airborne) { if (!flew) { flew = true; airAt = t; } }
            if (flew && r.Airborne && !tapped && t - airAt > 0.2f) { r.TrickTap(); tapped = true; }
            r.Steer = r.Airborne ? 0f : SteerTo(x);
            Step(n);
            if (flew && !r.Airborne) break;
        }
        string got = ""; bool bigAir = false, grabbed = false;
        foreach (var l in links) { got += $" [{l.name} {l.kind}]"; bigAir |= l.kind == LinkKind.Air && l.name != "Air"; grabbed |= l.kind == LinkKind.Trick; }
        float most = 0f; string which = "";
        foreach (var m in grabs) if (m.progress > most) { most = m.progress; which = m.match; }
        Check("5 GRAB a grab landed with a Big Air counts once toward its grab mission", bigAir && grabbed && most == 1f, $"landed:{got} | most on one grab mission: {most} ({which})");
        int landedTricks = Missions.RunTricks - t0;
        Check("6 TRICKS that jump is one trick, not two (the air is no trick)", landedTricks == 1 && tricks.progress == 1f, $"run tricks +{landedTricks}, Land N tricks {tricks.progress}");

        // everything else that scores, through the same feed
        int before = Missions.RunTricks; float tp = tricks.progress, cp = close.progress;
        foreach (var k in new[] { LinkKind.Air, LinkKind.Chair, LinkKind.Smash, LinkKind.Brush, LinkKind.Bonus }) r.Score("Not a trick " + k, 100, k);
        r.Score("Close call", 50, LinkKind.CloseCall);
        int none = Missions.RunTricks - before;
        Check("6 TRICKS an air, a chair hop, a smash, a branch, a bonus and a close call are no tricks", none == 0 && tricks.progress == tp && close.progress == cp + 1f, $"run tricks +{none}, close calls +{close.progress - cp}");
        before = Missions.RunTricks;
        r.Score("Backflip", 700, LinkKind.Trick); r.Score("Boardslide", 150, LinkKind.Grind); r.Score("Rail Bonk", 60, LinkKind.Bonk);
        int three = Missions.RunTricks - before;
        Check("6 TRICKS a flip, a stance on a rail and a toboggan's bonk are tricks", three == 3, $"run tricks +{three}");
        // a spin on the snow: a trick, but not an air's 360
        before = Missions.RunTricks; float sp = spins.progress;
        Set("gsHalves", 2);
        typeof(Rider).GetMethod("GroundSpinDone", NP).Invoke(r, null);
        int spun = Missions.RunTricks - before;
        Check("6 TRICKS a spin on the snow is a trick, and not one for \"Land N 360s\"", spun == 1 && spins.progress == sp, $"run tricks +{spun}, 360s {sp} -> {spins.progress}");
        Missions.Today.Clear(); Missions.Today.AddRange(kept);
    }

    // ---------------------------------------------------------------- 7: missions on every ride

    static bool Impossible(Missions.Mission m, RideKind ride, bool tube)
    {
        bool trick = m.kind == Missions.Kind.Trick || m.kind == Missions.Kind.Tricks;
        if (tube) return m.kind == Missions.Kind.Rails || m.kind == Missions.Kind.Boxes || (m.kind == Missions.Kind.Trick && m.match != "360");   // (backflips, frontflips, grabs)
        if (ride == RideKind.Snowball) return trick;
        return false;
    }

    static void RideMissions()
    {
        // a year of days, every ride: what is shown can be done, nothing repeats, the board's three are as they were
        var start = new System.DateTime(2027, 1, 1);
        int bad = 0, swapped = 0, oddWords = 0; string firstBad = "";
        for (int dd = 0; dd < 365; dd++)
        {
            var date = start.AddDays(dd);
            int day = date.Year * 10000 + date.Month * 100 + date.Day;
            var own = Missions.Roll(day);
            var alt = Missions.StandIns(day, own);
            for (int ride = 0; ride <= (int)RideKind.Snowball + 1; ride++)
            {
                bool tube = ride > (int)RideKind.Snowball;
                var kind = tube ? RideKind.Snowboard : (RideKind)ride;
                var kinds = new HashSet<Missions.Kind>();
                for (int i = 0; i < own.Count; i++)
                {
                    var m = Missions.CanDo(own[i], kind, tube) ? own[i] : (i < alt.Count ? alt[i] : null);
                    if (m != own[i]) swapped++;
                    bool ok = m != null && !Impossible(m, kind, tube) && kinds.Add(m.kind);
                    string title = m == null ? "" : Missions.TitleFor(m, kind, tube);
                    if (tube || kind == RideKind.Snowball)
                        if (title.Contains("grab") || title.Contains("Grind") || title.Contains("Slide") || title.Contains("flip")) { ok = false; oddWords++; }
                    if (!ok) { bad++; if (firstBad == "") firstBad = $"{day} {(tube ? "tube" : kind.ToString())} slot {i}: {title}"; }
                }
            }
        }
        Check("7 RIDES a year of days on every ride (and the tube): every mission shown can be done there, worded for it, none twice",
            bad == 0, $"{swapped} stand-ins shown, {bad} bad ({oddWords} worded for the board) {firstBad}");

        // through the game's own Refresh: a day whose three hold a trick the tube and the ball cannot do
        Missions.RunEnd();
        var when = System.DateTime.Today;
        for (int i = 0; i < 400; i++)
        {
            var d = when.AddDays(i);
            var own = Missions.Roll(d.Year * 10000 + d.Month * 100 + d.Day);
            bool hasTrick = false;
            foreach (var m in own) hasTrick |= m.kind == Missions.Kind.Trick && m.match != "360";
            if (hasTrick) { when = d; break; }
        }
        int dayKey = when.Year * 10000 + when.Month * 100 + when.Day;
        PlayerPrefs.DeleteKey("summit_missions");
        Missions.Refresh(when.AddDays(-1));
        Progress.PickRide(RideKind.Snowboard);
        Missions.Refresh(when);
        var board = new List<Missions.Mission>(Missions.Today);
        var dayOwn = Missions.Roll(dayKey);
        bool same = board.Count == 3;
        for (int i = 0; i < board.Count && i < dayOwn.Count; i++) same &= board[i].title == dayOwn[i].title;
        // progress on the board's first two, saved
        board[0].progress = 1f;
        board[1].progress = 2f;
        Missions.Flush();
        Progress.PickTube();
        Missions.Refresh(when);
        var tubeList = new List<Missions.Mission>(Missions.Today);
        bool tubeOk = true; string tubeTitles = "";
        foreach (var m in tubeList) { tubeOk &= !Impossible(m, RideKind.Snowboard, true); tubeTitles += " | " + Missions.TitleFor(m); }
        // progress on a stand-in made on the tube: its own, not the board's mission's
        Missions.Mission tubeAlt = null; int altSlot = -1;
        for (int i = 0; i < tubeList.Count; i++) if (tubeList[i] != board[i]) { tubeAlt = tubeList[i]; altSlot = i; break; }
        if (tubeAlt != null) tubeAlt.progress = 0.5f;
        Missions.Flush();
        Progress.PickRide(RideKind.Snowball);
        Missions.Refresh(when);
        bool ballOk = true; string ballTitles = "";
        foreach (var m in Missions.Today) { ballOk &= !Impossible(m, RideKind.Snowball, false); ballTitles += " | " + Missions.TitleFor(m); }
        Progress.PickRide(RideKind.Snowboard);
        Missions.Refresh(when.AddDays(1)); Missions.Refresh(when);   // (loaded again from the save)
        var back = Missions.Today;
        bool kept = back.Count == 3 && back[0].title == dayOwn[0].title && Mathf.Approximately(back[0].progress, 1f) && Mathf.Approximately(back[1].progress, 2f);
        Check("7 RIDES the board sees the day's own three, as they always were", same, string.Join(" | ", board.ConvertAll(m => m.title)));
        Check("7 RIDES the tube sees only what it can do", tubeOk && tubeAlt != null, tubeTitles);
        Check("7 RIDES the snowball sees only what it can do", ballOk, ballTitles);
        Progress.PickTube(); Missions.Refresh(when.AddDays(1)); Missions.Refresh(when);
        bool altKept = tubeAlt != null && altSlot >= 0 && Mathf.Approximately(Missions.Today[altSlot].progress, 0.5f) && Missions.Today[altSlot].title == tubeAlt.title;
        Progress.PickRide(RideKind.Snowboard); Missions.Refresh(when);
        Check("7 RIDES each mission keeps its own progress across ride changes and a reload (board 1, 2; the tube's stand-in 0.5)", kept && altKept,
            $"board {(back.Count > 1 ? back[0].progress + ", " + back[1].progress : "-")}; tube stand-in kept={altKept}");
        // a save from before the stand-ins (the three only) still loads
        PlayerPrefs.SetString("summit_missions", dayKey + "|3,0|4,0|5,1");
        Missions.Refresh(when.AddDays(1)); Missions.Refresh(when);
        bool old = Missions.Today.Count == 3 && Mathf.Approximately(Missions.Today[0].progress, 3f) && Mathf.Approximately(Missions.Today[1].progress, 4f) && Missions.Today[2].done;
        Check("7 RIDES a save from before (the day's three only) still loads into the same missions", old, Missions.Today.Count == 3 ? $"{Missions.Today[0].progress}, {Missions.Today[1].progress}, done={Missions.Today[2].done}" : "-");
        PlayerPrefs.DeleteKey("summit_missions");
        Missions.Refresh(System.DateTime.Now.AddDays(-1)); Missions.Refresh(System.DateTime.Now);
    }
}
