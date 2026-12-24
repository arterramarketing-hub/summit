using UnityEditor;
using UnityEngine;
using Summit;

/// <summary>
/// The steering, measured the way a rider feels it (steerfeel: the finger is an edge; a held drag is a steady arc, a
/// lifted finger a straight line; the arc is as tight as the snow holds at that speed, and a harder drag than that is
/// a skid that takes speed off). On a clean stretch of the run, at a few held speeds:
///  - response: from riding straight to a whole carve, how soon the board is going sideways and on its arc;
///  - arcs: a steady drag holds a steady radius (trim, half a carve, the whole carve), the radius is what the model
///    says, and it widens with speed;
///  - trim: what the first third of the thumb's travel asks for (fine, never nothing);
///  - release: lifted, the board runs straight; left alone across the hill it comes round to the fall line, slowly;
///  - skid: the whole throw swings the nose in and scrubs speed, a carve costs next to none;
///  - PRECISION: a simulated player (a thumb that reacts late, jitters and moves in steps) rides at a 2 m wide target
///    60 m ahead and up to 10 m to the side, at several speeds: how often it goes through, and by how much it misses;
///  - the air: on every ride (and the snow tube), the finger held in a jump's air moves the landing by something, and
///    by no more than the air steer's budget;
///  - the rides: each one's own arc, drift and quickness against the snowboard's;
///  - the snow: the same carve on each kind;
///  - the TUNE sliders: every knob sets and is kept, and numbers saved for the old steering do not ride over the new
///    defaults (Tuning.Version);
///  - slaloms between pairs of "trees" (gates 3 m wide), the speed held: what a carve alone makes.
/// Run: Unity -batchmode -nographics -projectPath . -executeMethod SteerTest.Run -logFile steer.log
/// </summary>
public static class SteerTest
{
    const float Dt = 1f / 120f;
    const float GateW = 3f;   // the gap between the two trees of a gate

    struct Course { public string name; public float spacing, swing; public int gates; }
    static readonly Course[] Courses =
    {
        new Course { name = "glade", spacing = 14f, swing = 3f, gates = 16 },     // 6 m side to side every 14 m
        new Course { name = "trees", spacing = 9f, swing = 2.5f, gates = 20 },    // the forest's own 6.5 m grid, weaving
        new Course { name = "tight", spacing = 7f, swing = 2.5f, gates = 24 },    // tight trees: 5 m side to side every 7 m
    };

    static float x0, z0;   // where the test stretch starts
    static float Scale { get => Rider.TurnScale; set => Rider.TurnScale = value; }
    static readonly bool quick = System.Environment.GetEnvironmentVariable("STEER_QUICK") == "1";   // no slaloms
    static int fails;
    static void Fail(string s) { fails++; Debug.Log("STEER-FAIL " + s); }

    public static void Run()
    {
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        Physics.simulationMode = SimulationMode.Script;
        TestPrefs.Pin();
        Slope.Init(1234);
        var r = new GameObject("Rider").AddComponent<Rider>();   // (no forest: the trees here are the gates)
        float scale0 = Scale, paceWas = Rider.Pace;
        Scale = 1f;

        FindStretch(r);
        Debug.Log($"STEER stretch x={x0:0} z={z0:0} (x-centre {x0 - Slope.Centre(z0):0}), pitch {Mathf.Asin(Mathf.Sqrt(1f - Mathf.Pow(Slope.Normal(x0, z0 + 40f).y, 2f))) * Mathf.Rad2Deg:0} deg");
        Debug.Log($"STEER model: dead zone {Rider.DeadZone:0.00}, curve {Rider.InputExpo:0.00}, the whole carve at {Rider.SkidAt:0.00} of the throw, a whole throw asks {Rider.ShapeMost:0.00} of it; the edge holds {Rider.CarveG:0} m/s^2 ({Rider.CarveG / Rider.G:0.0} g of the game's), sidecut {Rider.CarveRadius:0.0} m, edge in {Rider.EdgeTime:0.00} s, drift {Rider.GripLag:0.00} s, skid to {Rider.SkidSlip * Mathf.Rad2Deg:0} deg and {Rider.SkidBrake:0} m/s^2; let go: straight {Rider.CoastTime:0.00} s, then {Rider.FallPull:0.00} of gravity across the path; air {Rider.AirDrift:0} m/s^2 up to {Rider.AirSideMost:0.0} m/s, nose {Rider.AirTurnMost * Mathf.Rad2Deg:0} deg; pace {Rider.Pace:0.00}");
        Debug.Log($"STEER curve: the thumb at 10 / 20 / 30 / 50 / 65 / 80 / 100% of its throw asks {Pc(0.1f)} / {Pc(0.2f)} / {Pc(0.3f)} / {Pc(0.5f)} / {Pc(0.65f)} / {Pc(0.8f)} / {Pc(1f)}% of the whole carve");

        float[] speeds = { 15f, 22f, 30f };

        // ---- response and arcs
        float[] wholeR = new float[speeds.Length];
        for (int k = 0; k < speeds.Length; k++)
        {
            float v = speeds[k];
            Response(r, v, Rider.Unshape(1f), out float t1, out float t90, out float at05);
            Reverse(r, v, Rider.Unshape(1f), out float tZero, out float tBack);
            string line = $"STEER response v={v:0} m/s ({v * 3.6f:0} km/h), riding straight to the whole carve: 1 m/s sideways in {T(t1)} ({at05:0.0} m/s after 0.05 s), nine tenths of its turn in {T(t90)} | flipped from one whole carve to the other: turning the other way in {T(tZero)}, nine tenths of it in {T(tBack)}";
            Debug.Log(line);
            if (t1 < 0f || t1 > 0.12f) Fail($"{v * 3.6f:0} km/h: the first sideways motion (1 m/s) takes {T(t1)} from the finger (0.12 s at most asked)");
            if (t90 < 0f || t90 > 0.3f) Fail($"{v * 3.6f:0} km/h: the whole carve's turn is there (90%) only after {T(t90)} (0.3 s at most asked)");
            if (tBack < 0f || tBack > 0.45f) Fail($"{v * 3.6f:0} km/h: flipped, the other carve is there (90%) only after {T(tBack)} (0.45 s at most asked)");

            string arcs = $"STEER arcs v={v:0} m/s ({v * 3.6f:0} km/h), a steady drag held:";
            foreach (float u in new[] { 0.08f, 0.25f, 0.5f, 1f })
            {
                Arc(r, v, Rider.Unshape(u), out float radius, out float spread, out float slip, out float lat, out int n);
                float want = v / (u * r.TurnFull(v));
                arcs += $" | {u * 100f:0}% of the carve (thumb {Rider.Unshape(u) * 100f:0}%): radius {radius:0.0} m (model {want:0.0}), steady within {spread * 100f:0}%, pull {lat:0} m/s^2, nose {slip * Mathf.Rad2Deg:0.0} deg in";
                if (n < 8) { Fail($"{v * 3.6f:0} km/h, {u * 100f:0}% of the carve: the arc could not be measured ({n} steps)"); continue; }
                if (spread > 0.12f) Fail($"{v * 3.6f:0} km/h: a steady drag ({u * 100f:0}% of the carve) does not hold a steady radius: it wanders {spread * 100f:0}% (12% at most asked)");
                if (Mathf.Abs(radius - want) > 0.12f * want) Fail($"{v * 3.6f:0} km/h: {u * 100f:0}% of the carve rides a {radius:0.0} m arc, the model says {want:0.0} m");
                if (u == 1f)
                {
                    wholeR[k] = radius;
                    if (slip > 0.25f * Rider.SkidSlip) Fail($"{v * 3.6f:0} km/h: the whole carve on corduroy already has the nose {slip * Mathf.Rad2Deg:0} deg in: a skid, not a carve");
                }
            }
            Debug.Log(arcs);
        }
        Debug.Log($"STEER the whole carve's radius by speed: {wholeR[0]:0.0} m at {speeds[0] * 3.6f:0} km/h, {wholeR[1]:0.0} m at {speeds[1] * 3.6f:0}, {wholeR[2]:0.0} m at {speeds[2] * 3.6f:0}");
        if (!(wholeR[2] > 1.3f * wholeR[1] && wholeR[1] > wholeR[0])) Fail($"the carve's radius does not widen with speed ({wholeR[0]:0.0}, {wholeR[1]:0.0}, {wholeR[2]:0.0} m)");

        // ---- trim: the first third of the thumb's travel
        foreach (float v in speeds)
        {
            string line = $"STEER trim v={v:0} m/s ({v * 3.6f:0} km/h):";
            float whole = r.TurnFull(v) * Mathf.Rad2Deg;
            foreach (float th in new[] { 0.06f, 0.1f, 0.2f, 0.3f })
            {
                Arc(r, v, th, out float radius, out _, out _, out float lat, out int n);
                float rate = n > 0 ? v / radius * Mathf.Rad2Deg : 0f;
                line += $" | thumb {th * 100f:0}%: {rate:0.0} deg/s ({lat:0.0} m/s^2, {0.5f * lat * 0.25f:0.00} m sideways in half a second)";
                if (th == 0.1f && rate < 0.004f * whole) Fail($"{v * 3.6f:0} km/h: a tenth of the throw turns the board {rate:0.00} deg/s: nothing");
                if (th == 0.2f && rate > 0.2f * whole) Fail($"{v * 3.6f:0} km/h: a fifth of the throw already turns the board {rate:0} deg/s of the whole carve's {whole:0}: no fine trim");
            }
            Debug.Log(line);
        }

        // ---- release: lifted, it runs straight; left across the hill, it comes round
        foreach (float v in speeds)
        {
            Release(r, v, out float turnedOn, out float bend, out float noseIn);
            Debug.Log($"STEER release v={v:0} m/s ({v * 3.6f:0} km/h), the finger lifted off half a carve: the board turns {turnedOn * Mathf.Rad2Deg:0.0} deg more as the edge comes off, then holds its line within {bend * Mathf.Rad2Deg:0.0} deg over the next {Rider.CoastTime:0.00} s; the nose is back on the way it goes in {T(noseIn)}");
            if (Mathf.Abs(turnedOn) > 8f * Mathf.Deg2Rad) Fail($"{v * 3.6f:0} km/h: let go, the board turns on another {turnedOn * Mathf.Rad2Deg:0.0} deg (8 at most asked)");
            if (bend > 1.5f * Mathf.Deg2Rad) Fail($"{v * 3.6f:0} km/h: let go, the board does not run straight: it bends {bend * Mathf.Rad2Deg:0.0} deg in the coast (1.5 at most asked)");
        }
        Across(r);

        // ---- skid: the whole throw against the whole carve (on skis: the board does not skid there, next)
        r.SetRide(RideKind.Skis);
        Skid(r);
        r.SetRide(RideKind.Snowboard);

        // ---- the snowboard's own (boardfeel)
        Board(r, speeds);

        // ---- precision: a simulated player at a 2 m target 60 m ahead
        Precision(r);

        // ---- the air, every ride
        Air(r);

        // ---- the rides' own character on the snow
        RideKinds(r);

        // ---- the snow underfoot: the same whole carve on each kind
        foreach (Snow kind in System.Enum.GetValues(typeof(Snow)))
        {
            Surfaces.Force = SnowMix.Only(kind);
            Arc(r, 22f, Rider.Unshape(1f), out float radius, out _, out float slip, out float lat, out _);
            Arc(r, 22f, Rider.Unshape(0.5f), out float radiusH, out _, out float slipH, out _, out _);
            Debug.Log($"STEER snow {kind.ToString().ToLower(),-8} at 79 km/h: the whole carve rides a {radius:0.0} m arc with {lat:0} m/s^2 and the nose {slip * Mathf.Rad2Deg:0} deg in{(slip > 0.5f * Rider.SkidSlip ? " (a skid: it does not hold here)" : "")}; half a carve {radiusH:0.0} m, nose {slipH * Mathf.Rad2Deg:0} deg in");
            if (kind == Snow.Corduroy && slip > 0.25f * Rider.SkidSlip) Fail("corduroy does not hold the whole carve");
            if (slipH > 0.5f * Rider.SkidSlip) Fail($"snow {kind}: half a carve is already a skid ({slipH * Mathf.Rad2Deg:0} deg)");
        }
        Surfaces.Force = null;

        // ---- on ice, a line can still be ridden: a wide weave down the stretch (IceTest's own ride), carving
        IceWeave(r);

        // ---- the TUNE sliders and the saved numbers
        Tune();

        // ---- cruise (the pace is not this branch's to change: reported)
        {
            Surfaces.Force = SnowMix.Only(Snow.Powder);
            float cruiseP = Straight(r, 22f, 400f, out _);
            Surfaces.Force = SnowMix.Only(Snow.Corduroy);
            float cruiseC = Straight(r, 22f, 400f, out _);
            Surfaces.Force = SnowMix.Only(Snow.Ice);
            float cruiseI = Straight(r, 22f, 400f, out _);
            Surfaces.Force = null;
            Debug.Log($"STEER cruise down 400 m of the stretch from 79 km/h, pace {Rider.Pace:0.00}: groomed {cruiseC * 3.6f:0} km/h, ice {cruiseI * 3.6f:0} km/h, deep powder {cruiseP * 3.6f:0} km/h");
        }

        // ---- slaloms, the speed held: what a carve alone makes at each speed (no skid: CarveBot carves). Faster than a
        //      course can be carved at, a rider scrubs speed first (the skid, above); the arc widens with speed on purpose
        if (!quick)
        {
            foreach (float v in speeds)
            {
                string line = $"STEER slalom v={v:0} m/s ({v * 3.6f:0} km/h), speed held";
                foreach (var c in Courses)
                {
                    Result held = BestRacer(r, c, v, true);
                    line += $" | {c.name}: {held.made}/{held.tried}{(held.tried < c.gates ? $" (then off a roller; {c.gates} gates set)" : "")}";
                    bool must = (v == 15f && c.name != "tight") || (v == 22f && c.name == "glade");
                    if (must && (!held.Clean || held.tried < c.gates / 3)) Fail($"slalom {c.name} at {v * 3.6f:0} km/h, speed held: {held.made}/{held.tried} gates");
                }
                Debug.Log(line);
            }
        }

        Debug.Log($"STEERTEST {(fails == 0 ? "PASS" : "FAIL")} ({fails} failures)");
        Scale = scale0; Rider.Pace = paceWas;
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    static string Pc(float th) => (100f * Rider.Shape(th)).ToString("0.#");

    // ================================================================= precision

    /// <summary>
    /// A simulated player rides at a target 2 m wide, 60 m down the hill and `off` m to the side. What it has to go on is
    /// what a player has: where the target sits on the screen against the way the board is going (the bearing), seen
    /// ReactTime late; a thumb that is only looked at ThumbHz times a second, lands within ThumbJitter of where it was
    /// meant (as a share of the whole throw: about a fifth of a millimetre on a phone) in steps of ThumbStep, and moves
    /// no faster than ThumbSlew throws a second; lifted when the target is dead ahead. It asks for the turn that would
    /// close the bearing in CloseIn seconds.
    /// </summary>
    const float ReactTime = 0.18f, ThumbJitter = 0.015f, ThumbStep = 0.01f, ThumbSlew = 8f, CloseIn = 0.45f, DeadAhead = 0.35f;
    const int ThumbEvery = 6;   // steps: the thumb is moved 20 times a second
    const float TargetAhead = 60f, TargetWide = 2f;

    static void Precision(Rider r)
    {
        float[] offs = { -10f, -6f, -3f, 3f, 6f, 10f };
        int all = 0, hit = 0, hit1 = 0, hitHalf = 0; float worst = 0f; double sum = 0;
        foreach (bool held in new[] { true, false })
            foreach (float v in new[] { 15f, 22f, 30f })
            {
                int n = 0, h = 0; float w = 0f; double s = 0; int left = 0;
                foreach (float off in offs)
                    for (int seed = 1; seed <= 4; seed++)
                    {
                        if (!Target(r, v, off, seed, held, false, out float miss, out _)) { left++; continue; }
                        n++; s += miss; w = Mathf.Max(w, miss);
                        if (miss <= TargetWide * 0.5f) h++;
                        if (miss <= 0.5f) hit1++;
                        if (miss <= 0.25f) hitHalf++;
                    }
                Debug.Log($"STEER precision from {v * 3.6f:0} km/h, speed {(held ? "held" : "its own")}: a 2 m target 60 m ahead, 3 to 10 m to the side: {h}/{n} through it, off its middle by {s / Mathf.Max(1, n):0.00} m on average and {w:0.00} m at most{(left > 0 ? $" ({left} rides left the snow on the way: not counted)" : "")}");
                if (n < 12) Fail($"precision from {v * 3.6f:0} km/h ({(held ? "held" : "its own")}): only {n} rides stayed on the snow");
                if (h < n) Fail($"precision from {v * 3.6f:0} km/h ({(held ? "held" : "its own")}): {n - h} of {n} rides missed the 2 m target (worst {w:0.00} m off its middle)");
                all += n; hit += h; sum += s; worst = Mathf.Max(worst, w);
            }
        Debug.Log($"STEER precision, all {all} rides: {hit} through the 2 m target ({100f * hit / Mathf.Max(1, all):0}%), {hit1} within a 1 m one ({100f * hit1 / Mathf.Max(1, all):0}%), {hitHalf} within half a metre ({100f * hitHalf / Mathf.Max(1, all):0}%); {sum / Mathf.Max(1, all):0.00} m off the middle on average, {worst:0.00} m at most");

        // a clumsier player (Target)
        {
            int n = 0, h = 0; float w = 0f; double s = 0;
            foreach (float v in new[] { 15f, 22f, 30f })
                foreach (float off in offs)
                    for (int seed = 1; seed <= 4; seed++)
                    {
                        if (!Target(r, v, off, seed, true, true, out float miss, out _)) continue;
                        n++; s += miss; w = Mathf.Max(w, miss); if (miss <= TargetWide * 0.5f) h++;
                    }
            Debug.Log($"STEER precision, a clumsier thumb (0.26 s late, moved 10 times a second, twice the jitter, asking half as much again or a third less than it should): {h}/{n} through the 2 m target, {s / Mathf.Max(1, n):0.00} m off on average, {w:0.00} m at most");
            if (h < 0.8f * n) Fail($"precision, a clumsier thumb: {h}/{n} through the 2 m target (four in five asked)");
        }

        // what the thumb's own jitter does: the same rides with a perfect thumb, for the difference
        {
            int n = 0; double s = 0;
            foreach (float v in new[] { 15f, 22f, 30f })
                foreach (float off in offs)
                {
                    if (!Target(r, v, off, 0, true, false, out float miss, out _)) continue;
                    n++; s += miss;
                }
            Debug.Log($"STEER precision, a thumb with no jitter and no steps (still {ReactTime:0.00} s late): {s / Mathf.Max(1, n):0.00} m off the middle on average");
        }
    }

    /// <summary>One ride at the target. seed 0: a perfect thumb. False if the board left the snow on the way.</summary>
    static bool Target(Rider r, float v, float off, int seed, bool held, bool clumsy, out float miss, out float thumbMost)
    {
        Settle(r, v);
        var rng = new System.Random(seed * 7919 + (int)(v * 10f) + (int)(off * 100f));
        float zT = r.Z + TargetAhead, xT = PathX(zT, 0f, 1f) + off;
        // (a clumsier player: later, the thumb looked at half as often, and no feel for the curve: it asks for half as much
        // again as it should, or two thirds, by the ride)
        float gain = !clumsy ? 1f : seed % 2 == 0 ? 1.5f : 0.67f;
        int late = Mathf.RoundToInt((clumsy ? 0.26f : ReactTime) / Dt), every = clumsy ? ThumbEvery * 2 : ThumbEvery;
        var seen = new float[late + 1]; int at = 0;
        float thumb = 0f, want = 0f, steer = 0f, prevZ = r.Z, prevX = r.Body.position.x;
        miss = 99f; thumbMost = 0f;
        for (int i = 0; i < 120 * 12; i++)
        {
            Vector3 p = r.Body.position;
            float bearing = Mathf.Atan2(xT - p.x, Mathf.Max(0.5f, zT - p.z));
            float err = Mathf.DeltaAngle(r.TravelHeading * Mathf.Rad2Deg, bearing * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            seen[at] = err; at = (at + 1) % seen.Length;
            float was = seen[at];   // (the oldest: what the eye saw ReactTime ago)
            if (i >= late && i % every == 0)
            {
                if (zT - p.z < 5f || Mathf.Abs(was) < DeadAhead * Mathf.Deg2Rad) want = 0f;   // (dead ahead, or on top of it: the finger is lifted)
                else
                {
                    want = Mathf.Clamp(r.ThrowFor(was / CloseIn * gain), -0.78f, 0.78f);
                    if (seed != 0)
                    {
                        // (two uniform draws: a bell near enough)
                        float jitter = ((float)rng.NextDouble() + (float)rng.NextDouble() - 1f) * ThumbJitter * 1.7f * (clumsy ? 2f : 1f);
                        want = Mathf.Round((want + jitter) / ThumbStep) * ThumbStep;
                    }
                }
            }
            thumb = Mathf.MoveTowards(thumb, want, ThumbSlew * Dt);
            thumbMost = Mathf.Max(thumbMost, Mathf.Abs(thumb));
            steer = SteerTo(steer, thumb); r.Steer = Mathf.Abs(steer) < 0.004f ? 0f : steer;
            StepHeld(r, held ? v : 0f);
            if (r.Airborne || r.Crashed || r.Grinding) return false;
            float z = r.Z, x = r.Body.position.x;
            if (prevZ < zT && z >= zT)
            {
                float xc = Mathf.Lerp(prevX, x, (zT - prevZ) / Mathf.Max(1e-4f, z - prevZ));
                miss = Mathf.Abs(xc - xT);
                return true;
            }
            prevZ = z; prevX = x;
        }
        return false;
    }

    // ================================================================= the air

    /// <summary>
    /// On every ride, and on the snow tube: a jump off the stretch at 79 km/h (a popped tuck), ridden three times: the
    /// finger off, held half way to the right through the air, and to the left. The landing moves the finger's way, by
    /// something a player can see (0.3 m at least) and by no more than the air steer's budget for that ride allows.
    /// </summary>
    static void Air(Rider r)
    {
        var kinds = new System.Collections.Generic.List<(string, RideKind, bool)>();
        foreach (RideKind k in System.Enum.GetValues(typeof(RideKind))) kinds.Add((Summit.Rides.Of(k).Name, k, false));
        kinds.Add(("SNOW TUBE", RideKind.Snowboard, true));
        foreach (var (name, kind, tube) in kinds)
        {
            r.SetRide(kind); r.Tube = tube;
            bool ok0 = Jump(r, 22f, 0f, out float x0L, out float airT, out _, out _);
            // (in an air long enough to trick, the whole air steer is at just under the flick's throw, and more is a spin;
            // in a hop too short to trick, the whole throw is the whole steer)
            float th = airT >= 0.6f ? 0.5f : 1f;
            bool okR = Jump(r, 22f, th, out float xR, out float airR, out float sideR, out float noseR);
            bool okL = Jump(r, 22f, -th, out float xL, out float airL, out float sideL, out float noseL);
            float control = tube ? Rider.TubeAir : Summit.Rides.Of(kind).AirControl;
            float budget = Rider.AirSideMost * control;
            float bound = budget * Mathf.Max(airR, airL) + 0.3f;
            Debug.Log($"STEER air {name,-13}: {airT:0.00} s in the air; the finger held right moves the landing {xR - x0L:+0.00;-0.00} m, left {xL - x0L:+0.00;-0.00} m (the budget allows {bound:0.0} m); sideways speed given {sideR:+0.0;-0.0} / {sideL:+0.0;-0.0} m/s of {budget:0.0}; it lands with its nose {noseR * Mathf.Rad2Deg:+0;-0} / {noseL * Mathf.Rad2Deg:+0;-0} deg off the flight");
            if (!ok0 || !okR || !okL) { Fail($"air {name}: the jump did not fly and land ({ok0}, {okR}, {okL})"); continue; }
            if (airT < 0.35f) Fail($"air {name}: only {airT:0.00} s in the air: not a jump to steer in");
            if (xR - x0L < 0.3f || x0L - xL < 0.3f) Fail($"air {name}: the finger moves the landing only {xR - x0L:0.00} m right and {x0L - xL:0.00} m left (0.3 m at least asked)");
            if (xR - x0L > bound || x0L - xL > bound) Fail($"air {name}: the finger moves the landing {xR - x0L:0.00} / {x0L - xL:0.00} m, past the budget's {bound:0.0} m");
            if (Mathf.Abs(sideR) > budget + 0.2f || Mathf.Abs(sideL) > budget + 0.2f) Fail($"air {name}: the finger gave {sideR:0.0} / {sideL:0.0} m/s sideways, past the budget's {budget:0.0}");
        }
        r.SetRide(RideKind.Snowboard); r.Tube = false;
    }

    /// <summary>The jump: settled on the stretch at v, popped, the finger at `steer` from the moment it leaves the snow.
    /// Where it lands (x against the line), how long it flew, the sideways speed the flight gained against the line, and
    /// the nose's angle off the flight at the landing.</summary>
    static bool Jump(Rider r, float v, float steer, out float xLand, out float airT, out float side, out float nose)
    {
        Settle(r, v);
        xLand = 0f; airT = 0f; side = 0f; nose = 0f;
        r.QueuePop(0.8f);
        bool flew = false; float vx0 = 0f, s = 0f;
        for (int i = 0; i < 120 * 6; i++)
        {
            if (r.Airborne) { s = SteerTo(s, steer); r.Steer = s; } else r.Steer = 0f;
            float noseNow = r.Heading - r.TravelHeading;
            StepHeld(r, flew ? 0f : v);
            if (r.Crashed) return false;
            if (r.Airborne && !flew) { flew = true; vx0 = r.Velocity.x; }
            // (a ride that comes down flat and skips, the toboggan, the kayak: the first air is the one measured, up to the
            // step before it touched)
            if (flew && r.Airborne && r.AirTime < Dt * 1.5f && airT > Dt * 3f) { xLand = r.Body.position.x - PathX(r.Z, 0f, 1f); return true; }
            if (flew && r.Airborne) { airT += Dt; side = r.Velocity.x - vx0; nose = r.Heading - r.TravelHeading; }
            if (flew && !r.Airborne) { xLand = r.Body.position.x - PathX(r.Z, 0f, 1f); return true; }
        }
        return false;
    }

    // ================================================================= the rides

    /// <summary>
    /// (boardfeel) What the owner asked of the snowboard, on corduroy: the carve has weight (its last tenth comes later than
    /// with none) and starts no later for it; the whole throw goes on carving, tighter than the whole carve by most of
    /// RideFeel.Dig, no skid and next to no speed lost; and every other ride and the tube still ride without any of it.
    /// </summary>
    static void Board(Rider r, float[] speeds)
    {
        Surfaces.Force = SnowMix.Only(Snow.Corduroy);
        var f = Summit.Rides.Of(RideKind.Snowboard); float weight = f.Weight, resp = f.TurnResponse;
        foreach (float v in speeds)
        {
            Response(r, v, Rider.Unshape(1f), out float t1, out float t90, out float at05);
            Reverse(r, v, Rider.Unshape(1f), out float tZero, out float tBack);
            f.Weight = 0f; f.TurnResponse = 1f;   // (the board as it was)
            Response(r, v, Rider.Unshape(1f), out float t1W, out float t90W, out float at05W);
            Reverse(r, v, Rider.Unshape(1f), out float tZeroW, out float tBackW);
            f.Weight = weight; f.TurnResponse = resp;
            Debug.Log($"STEER board weight at {v * 3.6f:0} km/h: {at05:0.00} m/s sideways after 0.05 s (as it was {at05W:0.00}), 1 m/s in {T(t1)} ({T(t1W)}), nine tenths of the carve in {T(t90)} ({T(t90W)}); flipped, turning the other way in {T(tZero)} ({T(tZeroW)}), nine tenths in {T(tBack)} ({T(tBackW)})");
            if (at05 < 0.97f * at05W || t1 > t1W + 0.001f) Fail($"board at {v * 3.6f:0} km/h: the weight makes it answer later ({at05:0.00} m/s after 0.05 s against {at05W:0.00}, 1 m/s in {T(t1)} against {T(t1W)})");
            if (tZero > tZeroW + 0.02f) Fail($"board at {v * 3.6f:0} km/h: flipped, it starts to turn the other way in {T(tZero)} against {T(tZeroW)}");
            if (t90 < t90W + 0.02f) Fail($"board at {v * 3.6f:0} km/h: no weight in the carve (nine tenths of it in {T(t90)}, {T(t90W)} without)");
            Arc(r, v, Rider.Unshape(1f), out float rC, out _, out _, out _, out int nC);
            Arc(r, v, 1f, out float rF, out float spread, out float slip, out float lat, out int nF);
            Debug.Log($"STEER board whole throw at {v * 3.6f:0} km/h: a {rF:0.0} m arc against the whole carve's {rC:0.0} m, steady within {spread * 100f:0}%, pull {lat:0} m/s^2, nose {slip * Mathf.Rad2Deg:0} deg in");
            if (nC < 8 || nF < 8) { Fail($"board at {v * 3.6f:0} km/h: the whole throw's arc could not be measured ({nC}, {nF} steps)"); continue; }
            if (rF > rC / (1f + 0.75f * f.Dig)) Fail($"board at {v * 3.6f:0} km/h: the whole throw is not much tighter than the whole carve ({rF:0.0} m, {rC:0.0} m)");
            if (slip > 0.4f * Rider.SkidSlip) Fail($"board at {v * 3.6f:0} km/h: the whole throw has the nose {slip * Mathf.Rad2Deg:0} deg in: a skid");
        }
        Free(r, 30f, 250f, 0f, out _, out float endS, out _);
        Free(r, 30f, 250f, 1f, out float meanK, out float endK, out float slipK);
        Debug.Log($"STEER board weaving on the whole throw, 250 m from 108 km/h: {meanK * 3.6f:0} km/h on average, {endK * 3.6f:0} at the end against {endS * 3.6f:0} straight ({100f * (1f - endK / endS):0}% slower), nose {slipK * Mathf.Rad2Deg:0} deg in at most");
        if (endK < 0.8f * endS) Fail($"board: the whole throw costs {100f * (1f - endK / endS):0}% of the speed (a fifth at most asked: it carves)");
        // (across the hill, held there: how a board that does not skid is slowed)
        foreach (float side in new[] { 1.3f, -1.3f })
        {
            Settle(r, 30f);
            float v0 = r.Speed, t = 0f, air = 0f;
            for (; t < 6f && r.Speed > 8f && !r.Crashed; t += Dt) { r.Steer = CarveBot.ForWay(r, r.FallLine + side); StepHeld(r, 0f); if (r.Airborne) air += Dt; }
            Debug.Log($"STEER board turned {(side > 0f ? "right" : "left")} across the hill from 108 km/h: {v0 * 3.6f:0} to {r.Speed * 3.6f:0} km/h in {t:0.0} s ({air:0.0} s of it in the air)");
        }
        Surfaces.Force = null;
        for (int s = 0; s < TopScores.Count; s++)
        {
            var o = Summit.Rides.Shipped(s);
            if (s != (int)RideKind.Snowboard && (o.Weight != 0f || o.Dig != 0f || o.RailReach != 1f || o.RailAngle != Rider.LockAngle)) Fail($"{TopScores.Name(s)} has some of the snowboard's own feel");
        }
        if (Summit.Rides.Shipped(Summit.Rides.Count).AirControl != 1f || Summit.Rides.Tube.TurnResponse != 1f) Fail("the snow tube has the snowboard's air or edge");
    }

    static void RideKinds(Rider r)
    {
        float boardR = 0f, boardSlip = 0f, boardT = 0f;
        foreach (RideKind k in System.Enum.GetValues(typeof(RideKind)))
        {
            r.SetRide(k);
            Arc(r, 22f, Rider.Unshape(1f), out float radius, out float spread, out float slip, out float lat, out int n);
            Response(r, 22f, Rider.Unshape(1f), out float t1, out float t90, out _);
            Arc(r, 22f, 1f, out float radiusS, out _, out float slipS, out _, out _);
            Debug.Log($"STEER ride {Summit.Rides.Of(k).Name,-13} at 79 km/h: the whole carve rides a {radius:0.0} m arc (steady within {spread * 100f:0}%), pull {lat:0} m/s^2, nose {slip * Mathf.Rad2Deg:0} deg in, on its arc in {T(t90)}; the whole throw: {radiusS:0.0} m, nose {slipS * Mathf.Rad2Deg:0} deg in");
            if (n < 8) { Fail($"ride {k}: the arc could not be measured"); continue; }
            if (k == RideKind.Snowboard) { boardR = radius; boardSlip = slip; boardT = t90; continue; }
            if (k == RideKind.Skis && !(radius < boardR && t90 <= boardT + 0.005f)) Fail($"skis do not carve tighter and quicker than the board ({radius:0.0} m in {T(t90)} against {boardR:0.0} m in {T(boardT)})");
            if ((k == RideKind.Toboggan || k == RideKind.Kayak || k == RideKind.Car) && !(radius > 1.15f * boardR && slip > boardSlip + 0.02f)) Fail($"{k} does not ride wider and drift more than the board ({radius:0.0} m, nose {slip * Mathf.Rad2Deg:0} deg in, against {boardR:0.0} m and {boardSlip * Mathf.Rad2Deg:0})");
        }
        r.SetRide(RideKind.Snowboard);
    }

    /// <summary>
    /// IceTest's carving ride, on ice laid everywhere: a weave 8 m either side of the line every 100 m, from 54 km/h and
    /// held under 68, ridden by the test tools' own bot (CarveBot.Onto). It stays near its line and gets down the hill
    /// (its speed down the map at least two thirds of its speed over the snow).
    /// </summary>
    static void IceWeave(Rider r)
    {
        bool trace = System.Environment.GetEnvironmentVariable("STEER_TRACE") == "1";
        foreach (Snow kind in new[] { Snow.Corduroy, Snow.Ice })
        {
            Surfaces.Force = SnowMix.Only(kind);
            Place(r, 15f);
            float zA = r.Z, t = 0f, offMost = 0f, slipMost = 0f; double path = 0; bool left = false;
            System.Func<float, float> line = zz => PathX(zz, 0f, 1f) + 8f * Mathf.Sin((zz - zA) / 16f);
            for (int i = 0; i < 120 * 10 && r.Z < zA + 160f; i++, t += Dt)
            {
                r.Steer = CarveBot.Onto(r, line, 1.5f, 10f, 6f);
                if (r.Speed > 18.75f) r.Body.linearVelocity *= 0.995f;
                StepHeld(r, 0f);
                if (r.Airborne || r.Crashed) { left = true; break; }
                path += r.Speed * Dt;
                offMost = Mathf.Max(offMost, Mathf.Abs(r.Body.position.x - line(r.Z))); slipMost = Mathf.Max(slipMost, Mathf.Abs(r.Slip));
                if (trace && i % 15 == 0) Debug.Log($"STEER-TRACE {kind} t={t:0.00} z={r.Z - zA:0.0} off={r.Body.position.x - line(r.Z):+0.0;-0.0} v={r.Speed:0.0} head={r.TravelHeading * Mathf.Rad2Deg:+0;-0} slip={r.Slip * Mathf.Rad2Deg:+0;-0} steer={r.Steer:+0.00;-0.00} edge={r.EdgeNow:+0.00;-0.00} hold={r.TurnHold(r.Speed):0.00} full={r.TurnFull(r.Speed):0.00}");
            }
            float down = (r.Z - zA) / Mathf.Max(1f, (float)path);
            Debug.Log($"STEER weave on {kind.ToString().ToLower()}: 8 m either side every 100 m at 54 to 68 km/h: {r.Z - zA:0} m down the hill in {t:0.0} s ({down * 100f:0}% of the way it went was down the hill), {offMost:0.0} m off its line at most, nose {slipMost * Mathf.Rad2Deg:0} deg in at most{(left ? " (left the snow)" : "")}");
            if (!left && (down < 0.67f || offMost > 6f)) Fail($"weave on {kind}: the bot does not hold its line ({offMost:0.0} m off, {down * 100f:0}% of its way down the hill)");
        }
        Surfaces.Force = null;
    }

    // ================================================================= the TUNE sliders

    static void Tune()
    {
        // every knob: at its default, inside its range, and it sets the number the game reads
        int knobs = 0;
        foreach (var k in Tuning.Knobs)
        {
            knobs++;
            float def = k.get();
            if (Mathf.Abs(def - k.def) > 1e-4f) Fail($"TUNE {k.label}: reads {def} at the start, its default is {k.def}");
            if (def < k.min - 1e-4f || def > k.max + 1e-4f) Fail($"TUNE {k.label}: its default {def} is outside its slider ({k.min} to {k.max})");
            float t = Mathf.InverseLerp(k.min, k.max, def);
            if (t < 0.08f || t > 0.92f) Fail($"TUNE {k.label}: its default {k.Format(def)} sits at the end of its slider ({k.min} to {k.max}): no room either way");
            k.T = 1f; float hi = k.get(); k.T = 0f; float lo = k.get();
            if (!(hi > lo + k.step * 0.5f)) Fail($"TUNE {k.label}: the slider does not move it ({lo} to {hi})");
            k.Set(def);
            if (Mathf.Abs(k.get() - def) > k.step * 0.51f + 1e-4f) Fail($"TUNE {k.label}: put back, it reads {k.get()} not {def}");
            k.set(k.def);
        }
        // numbers saved for the old steering (an older version, or none noted) do not ride over the new defaults
        PlayerPrefs.DeleteKey(Tuning.VersionKey);
        PlayerPrefs.SetFloat(Tuning.Prefix + "side", 1.1f); PlayerPrefs.SetFloat(Tuning.Prefix + "expo", 2.5f); PlayerPrefs.SetFloat(Tuning.Prefix + "coast", 1.5f);
        PlayerPrefs.SetFloat(Tuning.Prefix + "airdrift", 25f); PlayerPrefs.SetFloat(Tuning.Prefix + "pace", 0.7f);
        PlayerPrefs.SetFloat(SteerPrefs.TurnKey, 2.2f); SteerPrefs.Apply();
        var first = Tuning.Knobs[0];
        PlayerPrefs.SetFloat(Tuning.Prefix + first.key, first.max);   // (and one of the new keys, saved before the version was noted)
        Tuning.Load();
        bool stood = !Tuning.Changed && Mathf.Approximately(Rider.TurnScale, 1f) && !PlayerPrefs.HasKey(Tuning.Prefix + "side") && !PlayerPrefs.HasKey(Tuning.Prefix + "expo")
                     && !PlayerPrefs.HasKey(SteerPrefs.TurnKey) && PlayerPrefs.GetInt(Tuning.VersionKey, 0) == Tuning.Version;
        if (!stood) Fail($"TUNE: numbers saved for the old steering rode over the new defaults (changed {Tuning.Changed}, TURN {Rider.TurnScale:0.0}, version {PlayerPrefs.GetInt(Tuning.VersionKey, 0)})");
        // and what is saved from here on is kept: a knob moved and saved comes back at the next start, and RESET clears it
        first.T = 0.25f; float moved = first.get(); Tuning.Save(first);
        first.set(first.def);
        Tuning.Load();
        bool kept = Mathf.Abs(first.get() - moved) < 1e-4f;
        if (!kept) Fail($"TUNE {first.label}: saved at {moved}, it came back as {first.get()}");
        Tuning.Reset();
        bool reset = !Tuning.Changed && !PlayerPrefs.HasKey(Tuning.Prefix + first.key);
        if (!reset) Fail("TUNE: a reset did not put every knob back");
        Debug.Log($"STEER tune: {knobs} sliders, each at its default inside its range and moving its number; numbers saved for the old steering dropped at the start: {stood} (version {Tuning.Version}); a knob saved now comes back: {kept}; RESET clears it: {reset}");
        Debug.Log("STEER tune rows: " + string.Join(" | ", System.Linq.Enumerable.Select(Tuning.Knobs, k => $"{k.label} {k.Text} ({k.Format(k.min)} to {k.Format(k.max)})")));
    }

    // ================================================================= the measurements

    /// <summary>The finger thrown to `s` from riding straight: how soon the board is going 1 m/s sideways (and how much
    /// 0.05 s on), and how soon it is turning at nine tenths of what it settles at.</summary>
    static void Response(Rider r, float v, float s, out float t1, out float t90, out float at05)
    {
        Settle(r, v);
        float steer = 0f; t1 = -1f; t90 = -1f; at05 = 0f; sideAir = 0;
        float h0 = r.TravelHeading, prev = h0; int n = 60;
        var rate = new float[n];
        for (int i = 0; i < n; i++)
        {
            steer = SteerTo(steer, s); r.Steer = steer; StepHeld(r, v);
            if (r.Airborne || r.Grinding) sideAir++;
            float h = r.TravelHeading, l = v * Mathf.Sin(h - h0) * Mathf.Sign(s);
            rate[i] = (h - prev) / Dt * Mathf.Sign(s); prev = h;
            if (t1 < 0f && l >= 1f) t1 = (i + 1) * Dt;
            if (i == 5) at05 = l;
        }
        float settled = r.TurnHold(v) * Mathf.Min(1f, Mathf.Abs(Rider.Shape(s)) * r.TurnFull(v) / r.TurnHold(v));
        for (int i = 0; i < n; i++) if (rate[i] >= 0.9f * settled) { t90 = (i + 1) * Dt; break; }
    }
    static int sideAir;

    /// <summary>One whole carve held, then flipped to the other: how soon the board is turning the other way, and at nine tenths of it.</summary>
    static void Reverse(Rider r, float v, float s, out float tZero, out float t90)
    {
        Settle(r, v);
        float steer = 0f; tZero = -1f; t90 = -1f;
        for (int i = 0; i < 36; i++) { steer = SteerTo(steer, -s); r.Steer = steer; StepHeld(r, v); }
        float prev = r.TravelHeading, settled = r.TurnHold(v) * Mathf.Min(1f, Mathf.Abs(Rider.Shape(s)) * r.TurnFull(v) / r.TurnHold(v));
        for (int j = 0; j < 90; j++)
        {
            steer = SteerTo(steer, s); r.Steer = steer; StepHeld(r, v);
            float h = r.TravelHeading, rate = (h - prev) / Dt * Mathf.Sign(s); prev = h;
            if (tZero < 0f && rate >= 0f) tZero = (j + 1) * Dt;
            if (rate >= 0.9f * settled) { t90 = (j + 1) * Dt; break; }
        }
    }

    /// <summary>
    /// A steady drag `s` held from riding straight: the arc it rides once the edge is on (from 0.3 s, until the board is
    /// 60 degrees round or 1.3 s): its mean radius, how far the radius wanders about that (the spread of its turn rate,
    /// as a share), the nose's angle in past the way it goes, and the pull across the path. n: the steps measured.
    /// </summary>
    static void Arc(Rider r, float v, float s, out float radius, out float spread, out float slip, out float lat, out int n)
    {
        Settle(r, v);
        float steer = 0f, h0 = r.TravelHeading, prev = h0; n = 0; slip = 0f;
        double sum = 0, lo = 1e9, hi = -1e9, slipSum = 0;
        // (the turn rate over a tenth of a second at a time: one step's is the physics engine's rounding)
        const int W = 12; var hist = new float[W]; int hi_ = 0;
        for (int i = 0; i < 156; i++)
        {
            steer = SteerTo(steer, s); r.Steer = steer; StepHeld(r, v);
            if (r.Airborne || r.Grinding || r.Crashed) break;
            float h = r.TravelHeading;
            float old = hist[hi_ % W]; hist[hi_ % W] = h; hi_++;
            if (Mathf.Abs(h - h0) > 60f * Mathf.Deg2Rad) break;
            if (i < 36 || hi_ <= W) continue;
            double rate = Mathf.Abs(h - old) / ((W) * Dt);
            sum += rate; n++; lo = System.Math.Min(lo, rate); hi = System.Math.Max(hi, rate);
            slipSum += Mathf.Abs(r.Slip);
        }
        if (n == 0) { radius = 0f; spread = 1f; lat = 0f; return; }
        float mean = (float)(sum / n);
        radius = v / Mathf.Max(1e-4f, mean);
        spread = (float)((hi - lo) / System.Math.Max(1e-6, 2.0 * mean));
        slip = (float)(slipSum / n);
        lat = v * mean;
    }

    /// <summary>
    /// Half a carve held 0.6 s, then the finger lifted: how far the board turns on as the edge comes off (the first
    /// 0.25 s), how far its line bends over the coast after that (CoastTime), and how soon the nose is back within a
    /// degree of the way it goes.
    /// </summary>
    static void Release(Rider r, float v, out float turnedOn, out float bend, out float noseIn)
    {
        Settle(r, v);
        float steer = 0f, s = Rider.Unshape(0.5f); noseIn = -1f;
        for (int i = 0; i < 72; i++) { steer = SteerTo(steer, s); r.Steer = steer; StepHeld(r, v); }
        float hLift = r.TravelHeading, hOff = hLift; bend = 0f; turnedOn = 0f;
        int coast = Mathf.RoundToInt(Rider.CoastTime / Dt);
        for (int j = 0; j < 30 + coast; j++)
        {
            steer = SteerTo(steer, 0f); r.Steer = steer < 0.004f ? 0f : steer; StepHeld(r, v);
            if (j == 29) { hOff = r.TravelHeading; turnedOn = hOff - hLift; }
            if (j > 29) bend = Mathf.Max(bend, Mathf.Abs(r.TravelHeading - hOff));
            if (noseIn < 0f && Mathf.Abs(r.Slip) < Mathf.Deg2Rad) noseIn = (j + 1) * Dt;
        }
    }

    /// <summary>
    /// The board set going 20 degrees across the fall line on the stretch and left to itself: how the way it goes
    /// comes round to the fall line (half way, within 5 degrees) and the fastest it turns. Then the same start with the
    /// finger held up the hill's side: the least drag that holds the traverse for 3 s. STEER-FAIL if hands off it does
    /// not come round in 10 s, or comes half way round in under 0.3 s (a snap).
    /// </summary>
    static void Across(Rider r)
    {
        foreach (float v in new[] { 15f, 22f, 30f })
            foreach (float side in new[] { 1f, -1f })
            {
                float a0 = 20f * Mathf.Deg2Rad * side;
                float from = Launch(r, v, a0);
                float tHalf = -1f, t5 = -1f, mostRate = 0f, prev = r.TravelHeading, gMost = 0f; bool off = false;
                for (int i = 0; i < 120 * 10; i++)
                {
                    r.Steer = 0f; StepHeld(r, v);
                    if (r.Airborne || r.Crashed || r.Grinding) { off = true; break; }
                    float h = r.TravelHeading - r.FallLine, rate = Mathf.Abs(r.TravelHeading - prev) / Dt; prev = r.TravelHeading;
                    if (i > 5) mostRate = Mathf.Max(mostRate, rate);
                    gMost = Mathf.Max(gMost, Mathf.Abs(r.SideSlope));
                    if (tHalf < 0f && Mathf.Abs(h) < Mathf.Abs(a0) * 0.5f) tHalf = (i + 1) * Dt;
                    if (t5 < 0f && Mathf.Abs(h) < 5f * Mathf.Deg2Rad) { t5 = (i + 1) * Dt; break; }
                }
                float least = -1f;
                for (float s = 0.04f; s <= 1f && least < 0f; s += 0.02f)
                {
                    from = Launch(r, v, a0);
                    bool held = true;
                    for (int i = 0; i < 120 * 3 && held; i++)
                    {
                        r.Steer = s * side; StepHeld(r, v);
                        if (r.Airborne || r.Crashed) break;
                        if ((r.TravelHeading - from) * side < -5f * Mathf.Deg2Rad) held = false;
                    }
                    if (held) least = s;
                }
                Debug.Log($"STEER across {20f * side:+0;-0} deg at {v * 3.6f:0} km/h, hands off: half way to the fall line in {T(tHalf)}, within 5 deg of it in {T(t5)}{(off ? " (left the snow first)" : "")}; it turned {mostRate * Mathf.Rad2Deg:0} deg/s at most, pulled {gMost:0.0} m/s^2 by gravity across the path | the finger held up the hill: {(least < 0f ? "not held by the whole drag" : $"{least * 100f:0}% of the throw holds the traverse")}");
                if (!off && t5 < 0f) Fail($"across {20f * side:+0;-0} at {v * 3.6f:0} km/h: hands off, the board did not come round to the fall line in 10 s");
                if (tHalf >= 0f && tHalf < 0.3f) Fail($"across {20f * side:+0;-0} at {v * 3.6f:0} km/h: hands off it came half way round in {tHalf:0.00} s: a snap");
                if (least < 0f || least > 0.12f) Fail($"across {20f * side:+0;-0} at {v * 3.6f:0} km/h: holding the traverse takes {(least < 0f ? "more than the whole throw" : $"{least * 100f:0}% of the throw")} (the edge holds it with the finger barely on)");
            }
    }

    /// <summary>
    /// 250 m of the stretch from 108 km/h with the speed its own, three ways: straight; weaving on the whole carve (the
    /// thumb at SkidAt, one way and the other across a 10 m lane); and weaving on the whole throw (a skid). And one
    /// whole throw held from 108 km/h: how far the nose swings in, how much speed is gone 1 s on, and how the arc
    /// tightens as it slows.
    /// </summary>
    static void Skid(Rider r)
    {
        Surfaces.Force = SnowMix.Only(Snow.Corduroy);
        Free(r, 30f, 250f, 0f, out float meanS, out float endS, out _); string noteS = freeNote;
        Free(r, 30f, 250f, Rider.Unshape(1f), out float meanC, out float endC, out float slipC); string noteC = freeNote;
        Free(r, 30f, 250f, 1f, out float meanK, out float endK, out float slipK);
        Debug.Log($"STEER skid rides: straight {noteS} | whole carve {noteC} | whole throw {freeNote}");
        Debug.Log($"STEER what a turn costs (250 m of the stretch on corduroy from 108 km/h, the speed its own): straight {meanS * 3.6f:0} km/h on average, {endS * 3.6f:0} at the end; weaving on the whole carve {meanC * 3.6f:0} and {endC * 3.6f:0} ({100f * (1f - endC / endS):0}% slower, nose {slipC * Mathf.Rad2Deg:0} deg in at most); weaving on the whole throw {meanK * 3.6f:0} and {endK * 3.6f:0} ({100f * (1f - endK / endS):0}% slower, nose {slipK * Mathf.Rad2Deg:0} deg in at most)");
        if (endC < 0.85f * endS) Fail($"a whole carve held costs {100f * (1f - endC / endS):0}% of the speed (15% at most asked: a carve is nearly free)");
        if (endK > 0.8f * endS) Fail($"the whole throw costs only {100f * (1f - endK / endS):0}% of the speed (a fifth at least asked: a skid scrubs)");
        if (slipK < 0.6f * Rider.SkidSlip) Fail($"the whole throw swings the nose in only {slipK * Mathf.Rad2Deg:0} deg (a skid is {Rider.SkidSlip * Mathf.Rad2Deg:0})");

        // one whole throw held from 108 km/h, the speed its own
        Settle(r, 30f);
        float steer = 0f, v0 = r.Speed, v1 = -1f, r0 = -1f, r1 = -1f, slipMost = 0f, prev = r.TravelHeading, tEnd = 0f; bool off = false;
        for (int i = 0; i < 180; i++)
        {
            steer = SteerTo(steer, 1f); r.Steer = steer; StepHeld(r, 0f);
            if (r.Airborne || r.Crashed) { off = true; break; }
            float rate = Mathf.Abs(r.TravelHeading - prev) / Dt; prev = r.TravelHeading;
            slipMost = Mathf.Max(slipMost, Mathf.Abs(r.Slip));
            if (i == 36) r0 = r.Speed / Mathf.Max(1e-3f, rate);
            v1 = r.Speed; r1 = r.Speed / Mathf.Max(1e-3f, rate); tEnd = (i + 1) * Dt;
            if (Mathf.Abs(r.TravelHeading - r.FallLine) > 1.2f) break;
        }
        Debug.Log($"STEER skid, the whole throw held from 108 km/h until the board is 70 deg round: nose {slipMost * Mathf.Rad2Deg:0} deg in; {v0 * 3.6f:0} km/h down to {v1 * 3.6f:0} in {tEnd:0.00} s{(off ? " (left the snow)" : "")}; the arc {r0:0.0} m at 0.3 s, {r1:0.0} m at the end");
        Surfaces.Force = null;
    }

    /// <summary>On the stretch at v, the board and its travel both `angle` off the fall line (rad), hands off.</summary>
    static float Launch(Rider r, float v, float angle)
    {
        Place(r, v);
        for (int i = 0; i < 30; i++) { r.Steer = 0f; StepHeld(r, v); }
        float a = r.FallLine + angle;
        var vel = r.Body.linearVelocity; float h = new Vector2(vel.x, vel.z).magnitude;
        r.Body.linearVelocity = new Vector3(Mathf.Sin(a) * h, vel.y, Mathf.Cos(a) * h);
        r.Heading = a;
        return a;
    }

    // ---- a 400 m stretch where a straight run stays on the snow (no kickers, no drops)
    static void FindStretch(Rider r)
    {
        foreach (float z in new[] { 400f, 600f, 800f, 1000f, 1200f, 300f, 1500f, 1700f, 1900f, 2100f })
            foreach (float off in new[] { 12f, -12f, 0f, 16f, -16f })
            {
                x0 = Slope.Centre(z) + off; z0 = z;
                bool air = false;
                // (not where the run itself swings across the hill: a cliff band's traverse is BandTest's)
                for (float d = -30f; d <= 420f && !air; d += 10f) if (Mathf.Abs(Slope.RunHeading(z + d)) > 0.02f) air = true;
                if (air) continue;
                // (and corduroy, as the mountain lays it, where the response times are taken: the board's own numbers)
                for (float d = -25f; d <= 80f && !air; d += 5f)
                    for (float a = -8f; a <= 8f; a += 4f)
                        if (Surfaces.Surface(Slope.Centre(z + d) + off + a, z + d).Corduroy < 0.98f) { air = true; break; }
                if (air) { Debug.Log($"STEER stretch z={z:0} off={off:0}: not corduroy"); continue; }
                // (at every speed the test rides it at: a box boarded only at 108 km/h read as a slow response there)
                foreach (float v in new[] { 22f, 15f, 30f })
                {
                    Place(r, v);
                    // (the whole stretch at the slalom's 79 km/h; at the others, the 100 m the measurements are taken on)
                    float far = v == 22f ? 400f : 100f;
                    for (int i = 0; i < 120 * 18 && r.Z < z0 + far && !air; i++)
                    {
                        r.Steer = Hold(r, PathX(r.Z + 10f, 0f, 1f));
                        StepHeld(r, v);
                        if (r.Airborne || r.Crashed || r.Grinding) air = true;   // (nor onto a box, a rail or a lift's ramp)
                    }
                    if (air) { Debug.Log($"STEER stretch z={z:0} off={off:0}: off the snow hands-off at {v:0} m/s, z={r.Z:0}"); break; }
                }
                // (and the measured rides themselves, as they are ridden: on the snow all the way, at each speed, either side)
                foreach (float v in new[] { 15f, 22f, 30f })
                    foreach (float s in new[] { 1f, -1f })
                    {
                        if (air) break;
                        Response(r, v, s * Rider.Unshape(1f), out _, out _, out _);
                        if (sideAir > 0) air = true;
                        if (!air && !Target(r, v, 10f * s, 0, true, false, out _, out _)) air = true;
                        if (air) Debug.Log($"STEER stretch z={z:0} off={off:0}: off the snow in the measured rides at {v:0} m/s, side {s:0}");
                    }
                if (!air) return;
            }
        Debug.LogWarning("STEER no clean stretch found; using the last one tried");
    }

    // piste-following line, offset by `swing` cosine-weaving through gates `spacing` apart
    static float PathX(float z, float swing, float spacing)
    {
        float baseX = x0 + Slope.Centre(z) - Slope.Centre(z0);
        if (swing <= 0f) return baseX;
        float g0 = z0 + 30f;
        if (z < g0 - spacing) return baseX - swing;
        return baseX + swing * -Mathf.Cos(Mathf.PI * (z - g0) / spacing);
    }
    static float GateX(int k, Course c) => PathX(z0 + 30f + k * c.spacing, c.swing, c.spacing);

    /// <summary>The finger that keeps the board on the line x = tx, going down the map: a gentle carve back to it.</summary>
    static float Hold(Rider r, float tx)
    {
        float way = Mathf.Clamp((tx - r.Body.position.x) * 0.04f, -0.35f, 0.35f);
        return CarveBot.ForWay(r, way, 0.3f);
    }

    static void Place(Rider r, float v)
    {
        r.ResetAt(x0, z0 - 25f);
        r.Begin();
        r.Body.linearVelocity = new Vector3(0f, 0f, v);
        // settle onto the line, at speed, before the stretch starts
        for (int i = 0; i < 120 * 3 && r.Z < z0; i++) { r.Steer = Hold(r, PathX(r.Z + 8f, 0f, 1f)); StepHeld(r, v); }
    }

    static void StepHeld(Rider r, float v)
    {
        r.Tick(Dt);
        if (v > 0f && !r.Airborne && !r.Crashed)
        {
            // (the speed along the snow, which is what Speed reads and what the turn's physics run on)
            var vel = r.Body.linearVelocity; float h = vel.magnitude;
            if (h > 0.5f) r.Body.linearVelocity = vel * (v / h);
        }
        Physics.Simulate(Dt);
    }

    static string T(float t) => t < 0f ? "never" : $"{t:0.00} s";

    static float SteerTo(float steer, float target) => Mathf.Lerp(steer, target, 1f - Mathf.Exp(-Dt * 60f));   // (RiderInput's own low-pass)

    /// <summary>On the stretch at v, hands off long enough for the edge to be flat and the nose on the way it goes.</summary>
    static void Settle(Rider r, float v)
    {
        Place(r, v);
        for (int i = 0; i < 40; i++) { r.Steer = 0f; StepHeld(r, v); }
    }

    /// <summary>`len` m down the stretch from v0 with the speed its own: straight (weave 0), or the thumb at `weave` one
    /// way and the other across a 10 m lane. The mean speed along the snow, the speed at the end, the most the nose was in.</summary>
    static string freeNote;
    static void Free(Rider r, float v0, float len, float weave, out float mean, out float end, out float slipMost)
    {
        Place(r, v0);
        double sum = 0; int n = 0; float steer = 0f, way = 1f, air = 0f, offMost = 0f; slipMost = 0f;
        for (int i = 0; i < 120 * 30 && r.Z < z0 + len && !r.Crashed; i++)
        {
            // (toward the line whenever it will be 5 m off it half a second on, so the ride stays on the piste)
            float offLine = r.Body.position.x - PathX(r.Z, 0f, 1f), offSoon = offLine + (r.Velocity.x - (PathX(r.Z + 1f, 0f, 1f) - PathX(r.Z, 0f, 1f)) * r.Velocity.z) * 0.5f;
            if (weave > 0f && Mathf.Abs(offSoon) > 5f) way = -Mathf.Sign(offSoon);
            float want = weave > 0f ? way * weave : Hold(r, PathX(r.Z + 10f, 0f, 1f));
            steer = SteerTo(steer, want); r.Steer = steer;
            StepHeld(r, 0f);
            sum += r.Speed; n++;
            if (r.Airborne) air += Dt; else slipMost = Mathf.Max(slipMost, Mathf.Abs(r.Slip));
            offMost = Mathf.Max(offMost, Mathf.Abs(offLine));
        }
        mean = (float)(sum / Mathf.Max(1, n)); end = r.Speed;
        freeNote = $"{n * Dt:0.0} s, {air:0.0} s of it in the air, {offMost:0.0} m off the line at most{(r.Crashed ? ", CRASHED" : "")}";
    }

    static void Gates(Rider r, Course c, ref int next, ref int made, ref float prevZ, ref float prevX)
    {
        float z = r.Z, x = r.Body.position.x, gz = z0 + 30f + next * c.spacing;
        while (next < c.gates && prevZ < gz && z >= gz)
        {
            float xc = Mathf.Lerp(prevX, x, (gz - prevZ) / Mathf.Max(1e-4f, z - prevZ));
            if (Mathf.Abs(xc - GateX(next, c)) <= GateW * 0.5f) made++;
            next++; gz = z0 + 30f + next * c.spacing;
        }
        prevZ = z; prevX = x;
    }

    // ---- the racer: rides a cosine through the gates (inside their middles by a margin): the way that line goes a
    //      moment ahead (the board's own lag), and its error steered out, asked of the finger (CarveBot.ForSide). With the
    //      speed its own it may use the whole throw (a skid) to get round: that is how a rider slows for the trees
    struct Result { public int made, tried; public float air, slowest; public bool Clean => made == tried; }

    static Result Racer(Rider r, Course c, float v, bool held, float amp, float lead, float kp)
    {
        Place(r, v);
        var res = new Result { slowest = v };
        int next = 0;
        float zEnd = z0 + 30f + (c.gates - 1) * c.spacing + 1f, g0 = z0 + 30f;
        float prevZ = r.Z, prevX = r.Body.position.x, steer = 0f;
        for (int i = 0; i < 120 * 40 && next < c.gates && !r.Crashed; i++)
        {
            float sp = Mathf.Max(5f, r.Speed), om = Mathf.PI * sp / c.spacing;
            Vector3 p = r.Body.position, vel = r.Body.linearVelocity;
            float baseX = PathX(p.z, 0f, 1f), baseV = (PathX(p.z + 1f, 0f, 1f) - baseX) * vel.z;
            float zl = p.z + sp * lead;
            float xd = p.z < g0 - c.spacing ? -amp : -amp * Mathf.Cos(Mathf.PI * (p.z - g0) / c.spacing);
            float vd = zl < g0 - c.spacing ? 0f : amp * om * Mathf.Sin(Mathf.PI * (zl - g0) / c.spacing);
            float side = baseV + vd + kp * (xd - (p.x - baseX));
            float want;
            if (held) want = CarveBot.ForSide(r, side);
            else
            {
                // (its own speed: the turn the line needs, whatever it takes: past what the edge holds it is a skid, and it slows)
                float way = Mathf.Atan2(side, Mathf.Max(vel.z, 1f));
                float err = Mathf.DeltaAngle(r.TravelHeading * Mathf.Rad2Deg, way * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                want = r.ThrowFor((err - 0.6f * r.Slip) / CarveBot.Tau);
            }
            steer = SteerTo(steer, want); r.Steer = steer;
            StepHeld(r, held ? v : 0f);
            if (r.Airborne) res.air += Dt;
            if (res.air > 0.1f) break;   // (off a roller: what comes after is the air's, not the steering's)
            res.slowest = Mathf.Min(res.slowest, r.Speed);
            Gates(r, c, ref next, ref res.made, ref prevZ, ref prevX);
            res.tried = next;
            if (r.Z > zEnd) break;
        }
        return res;
    }

    static Result BestRacer(Rider r, Course c, float v, bool held)
    {
        var best = new Result { made = -1 };
        foreach (float amp in new[] { c.swing - 1.1f, c.swing - 0.6f, c.swing - 1.4f })
            foreach (float lead in new[] { 0.08f, 0.15f, 0.25f })
                foreach (float kp in new[] { 3f, 6f })
                {
                    var m = Racer(r, c, v, held, amp, lead, kp);
                    if (best.made < 0 || m.tried - m.made < best.tried - best.made || (m.tried - m.made == best.tried - best.made && m.made > best.made)) best = m;
                    if (best.Clean && best.tried == c.gates) return best;
                }
        return best;
    }

    static float Straight(Rider r, float v, float len, out float most)
    {
        Place(r, v);
        most = 0f;
        for (int i = 0; i < 120 * 40 && r.Z < z0 + 30f + len; i++) { r.Steer = Hold(r, PathX(r.Z + 10f, 0f, 1f)); StepHeld(r, 0f); most = Mathf.Max(most, r.Speed); }
        return r.Speed;
    }
}
