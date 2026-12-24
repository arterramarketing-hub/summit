using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Summit;

/// <summary>
/// The windfalls (Windfall: a fallen tree slid up to its top for a big air) and the lock-on onto every ride-on feature
/// from the snow (RiderLockOn), ridden.
///
/// LogGrindTest.Run, on many seeded mountains:
///   - how many mountains have a windfall, where and how high (LOG-PLAN): kept at the piste's edge by the tree line and
///     off the trick sections (never in the park; no box, rail or line's log within Windfall.TrickClear of it, its flight
///     or its landing), a mountain has room for one, or for none;
///   - each is ridden in on the snow, on its line and 1.6 m to either side of it, at the typical speed, and on its line
///     slow and fast (37, 48 m/s): taken onto it from the snow (not from the air), slid to its top, left from its top,
///     an air of 0.8 s or more, landed (not hard at the typical speed), ridden on; nothing met on the way (what the
///     board meets is asked for every step: Rider.TestContacts), and both a grind and an air scored;
///   - ridden in slowly (9 m/s, and 3 m/s: too slow to be taken on): down past it or over its low end, never stuck;
///   - ridden into its side, glancing and square on, at its waist-high part: a glance or a fall, never stuck, never
///     taken onto it; and riding past it 5 m to the side: left alone;
///   - its lane, flight and landing are kept (Course.Keep) and have no kicker on them (4 m to the side, no more than a
///     kicker's low shoulder).
/// And on three mountains, for each kind of ride-on feature there already was (the park's box and rail, a feature
/// line's log, box and rail): ridden in on the snow beside its line (as far past its edge as the ride reaches, RideFeel.RailReach: further than the old rule
/// reached): taken onto it and slid to its end; 4.5 m beside it: left alone; steering away from it: left alone; taken on
/// and steering hard back out before its entry: let go of; with Rider.LockOn off: not taken (the old rule, for the
/// comparison); and dropped onto it from the air 0.9 m off its line: caught. And
/// the rides: each that can slide a thing is taken onto the park's box and the windfall; one that cannot slide a rail is
/// still only knocked off it; the tube is never taken.
/// Run: Unity -batchmode -nographics -quit -projectPath . -executeMethod LogGrindTest.Run -logFile loggrind.log
///      (lines start LOG; failures LOG-FAIL)
/// </summary>
public static class LogGrindTest
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 120f;
    static Rider r; static RiderBody body; static SlopeStreamer terrain; static Forest props; static SummitGame game; static CourseDressing dress;
    static int fails, rides, stuck, fromSnow, fromAir, planted;
    static string lastCrash;
    static readonly string trace = System.Environment.GetEnvironmentVariable("LOG_TRACE") ?? "";

    static int[] Seeds()
    {
        var env = System.Environment.GetEnvironmentVariable("LOG_SEEDS");
        if (!string.IsNullOrEmpty(env)) return System.Array.ConvertAll(env.Split(','), int.Parse);
        var s = new List<int> { 1000, 1077, 1154, 1231, 1308, 2131, 1777 };
        for (int i = 0; i < 17; i++) s.Add(3001 + i * 613);
        return s.ToArray();
    }

    static void Boot()
    {
        game = TestHarness.Boot();
        Physics.simulationMode = SimulationMode.Script;
        r = game.rider; body = game.body; terrain = game.terrain; props = game.props;
        dress = Object.FindFirstObjectByType<CourseDressing>();
        r.input = null;
        r.Crash += why => lastCrash = why;
    }

    static void Done()
    {
        Rider.LockOn = true;
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    static void Mountain(int seed)
    {
        TestBoot.NewMountain(game, seed, terrain, props);
        _ = LiftLine.Lifts;   // (the lifts laid: a windfall one of them crosses is not built, Windfall.Live)
        if (dress != null) { dress.target = null; dress.Rebuild(); dress.target = r.transform; }
    }

    static void Fail(string what) { fails++; Debug.Log("LOG-FAIL " + what); }

    public static void Plan()
    {
        Boot();
        try
        {
            if (System.Environment.GetEnvironmentVariable("LOG_WHY") == "1") Windfall.Told = s => Debug.Log("LOG-TOLD " + s);
            int total = 0, none = 0; var seeds = Seeds();
            foreach (int seed in seeds) { Mountain(seed); int n = Describe(seed); total += n; if (n == 0) none++; }
            Debug.Log($"LOG-PLAN {total} windfalls on {seeds.Length} mountains ({total / (float)seeds.Length:0.0} a mountain), {none} mountain(s) with none");
        }
        catch (System.Exception e) { Debug.LogError("LOG exception " + e); fails++; }
        Done();
    }

    static int Describe(int seed)
    {
        var all = Windfall.Live;
        string spread = ""; int left = 0, right = 0;
        int stands = 0; foreach (var L in all) if (Windfall.StandOf(L).Count > 0) stands++;
        foreach (var L in all) { spread += $" {Slope.AltitudeFeet(L.a.z):0} ft {(L.side < 0f ? "left" : "right")} ({Course.At(L.a.z)}),"; if (L.side < 0f) left++; else right++; }
        Debug.Log($"LOG-PLAN seed{seed}: {all.Length} windfall(s) ({left} left, {right} right, {stands} with a planted stand; {Windfall.All.Length} laid on {Windfall.Sites.Length} site(s), {Windfall.All.Length - all.Length} under a lift and not built):{spread.TrimEnd(',')}; sited in {Windfall.SitedMs:0} ms, laid in {Windfall.LaidMs:0} ms");
        if (System.Environment.GetEnvironmentVariable("LOG_WHY") == "1")
        {
            foreach (var L in Windfall.All) Debug.Log($"LOG-WHY seed{seed} laid z{L.a.z:0} side {L.side:+0;-0}: {Windfall.TreesNear(L, 25f)}/{Windfall.TreesNear(L, 35f)} trees within 25/35 m, lift across {Windfall.Crossed(L)}");
            // (the mountain below the glacier, 10 m at a time: where a line could go, and why not)
            string runs = ""; string last = "x"; float from = 0f;
            for (float z = Course.GlacierBottom + 60f; z < Course.ClearFrom; z += 10f)
            {
                string w = Lines.Free(z, 1f) || Lines.Free(z, -1f) ? (Lines.ClaimedAt(z) ? "claimed" : Lines.LineNear(z, 40f, out _) ? "line" : "FREE") : (Lines.Why(z) ?? "side");
                if (w != last) { if (last != "x") runs += $" {last}:{from:0}-{z:0}"; last = w; from = z; }
            }
            Debug.Log($"LOG-WHY seed{seed}:{runs} {last}:{from:0}-end");
            for (int c = 0; c < 5; c++) foreach (var f in Course.FeaturesOf(c)) Debug.Log($"LOG-FEAT seed{seed} cycle {c}: {f.kind} id {f.id} z {f.a.z:0}-{f.b.z:0}, {f.a.x - Slope.Centre(f.a.z):0.0} to {f.b.x - Slope.Centre(f.b.z):0.0} from the middle");
        }
        foreach (var L in all)
            Debug.Log($"LOG-PLAN   {L.id - Windfall.IdBase}: z {L.a.z:0}-{L.b.z:0} ({Slope.AltitudeFeet(L.a.z):0} ft, {Course.At(L.a.z)}), {L.lane:+0;-0} m from the middle, {L.Length:0.0} m long, top {L.rise:0.0} m over the snow, " +
                      $"{Mathf.Asin(Mathf.Clamp(L.Dir.y, -1f, 1f)) * Mathf.Rad2Deg:0} deg; laid: leaves at {L.exit:0.0} m/s, {L.air:0.00} s up, lands {L.landZ - L.b.z:0} m on at {L.impact:0.0} m/s (slow {L.landLo - L.b.z:0} m/{L.impactLo:0.0}, fast {L.landHi - L.b.z:0} m/{L.impactHi:0.0}); kept z {L.keepFrom:0}-{L.keepTo:0}");
        return all.Length;
    }

    // ---------------------------------------------------------------- the rides

    public static void Run()
    {
        Boot();
        int logs = 0, none = 0, mountains = 0;
        var perMountain = new List<int>();
        try
        {
            var seeds = Seeds();
            foreach (int seed in seeds)
            {
                Mountain(seed); mountains++;
                int n = Describe(seed);
                perMountain.Add(n);
                if (n == 0) { none++; Fail($"seed{seed}: no windfall on this mountain"); }
                foreach (var L in Windfall.Live) { logs++; OneLog(seed, L); }
            }
            // the features there already were, from the snow; and the rides
            foreach (int seed in new[] { 1000, 1308, 2131 })
            {
                Mountain(seed);
                Existing(seed);
            }
            Mountain(1000);
            Rides(1000);
        }
        catch (System.Exception e) { Debug.LogError("LOG exception " + e); fails++; }
        perMountain.Sort();
        Debug.Log($"LOG windfalls: {logs} on {mountains} mountains ({logs / (float)Mathf.Max(1, mountains):0.0} a mountain, fewest {(perMountain.Count > 0 ? perMountain[0] : 0)}, most {(perMountain.Count > 0 ? perMountain[perMountain.Count - 1] : 0)}), {none} mountain(s) with none");
        Debug.Log($"LOG windfalls with a planted stand: {planted} of {logs}");
        Debug.Log($"LOG windfall run-ins: {fromSnow} taken on from the snow, {fromAir} from low over it (the last of an air off a roll above)");
        Debug.Log($"LOG done: {rides} rides, {stuck} stuck, {fails} failure(s)");
        Done();
    }

    static void Start(float x, float z, float v0)
    {
        typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
        typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
        r.input = null;
        r.ResetAt(x, z); body.ResetVisual(); r.Begin();
        r.Body.linearVelocity = Vector3.ProjectOnPlane(Vector3.forward, Slope.Normal(x, z)).normalized * v0;
        terrain.Prewarm(); props.Prewarm();
        if (dress != null) { dress.target = r.transform; dress.Prewarm(); }
        Physics.SyncTransforms();
        lastCrash = null;
    }

    static void Step(int n)
    {
        r.TestContacts(Dt);   // (what the board meets this step is met: trees, rocks, the windfall's own solids)
        TestHarness.Step(r, body, Dt);
        if (n % 24 == 0) { terrain.Prewarm(); props.Prewarm(); if (dress != null) dress.Prewarm(); }
        if (n % 4 == 0 || r.Crashed) body.Apply(r.Crashed ? Dt : 4 * Dt);
    }

    class Out
    {
        public bool locked, lockedAir, grind, top, landed, crashed, stuckNow, bonk;
        public float endS, air, impact, peak, enter, leave, rodeTo, slowest = 99f, lockOff;
        public int grindPts, met, glances; public string airName, crash, links = "";
    }

    /// <summary>
    /// A ride from (x0, z0) at v (held on the snow, if hold) steering onto line(z), until zEnd or secs: what became of
    /// it on feature f (taken on from the snow, slid how far, left, flown, landed) and whether it was ever stuck.
    /// </summary>
    /// <summary>(boardfeel) Above this z the board is kept exactly on the line it is given (the bot wanders up to a metre off it,
    /// more than the snowboard's whole reach): where it was when it was taken on, or left alone, is then what the ride says.</summary>
    static float pinTo = float.MinValue;
    static void Pin(System.Func<float, float> line)
    {
        if (line == null || r.Z >= pinTo || r.Grinding || r.Crashed) return;
        Vector3 p = r.Body.position, v = r.Body.linearVelocity;
        float dx = line(p.z + 0.5f) - line(p.z - 0.5f), flat = new Vector2(v.x, v.z).magnitude;
        r.Body.position = new Vector3(line(p.z), p.y, p.z);
        Vector2 d = new Vector2(dx, 1f).normalized;
        r.Body.linearVelocity = new Vector3(d.x * flat, v.y, d.y * flat);
        r.Heading = Mathf.Atan2(d.x, d.y); r.Steer = 0f; Physics.SyncTransforms();
    }

    static Out Ride(string name, Course.Feature f, float x0, float z0, float v, bool hold, System.Func<float, float> line, float secs, float zEnd, System.Action<float> each = null)
    {
        rides++;
        var o = new Out();
        Start(x0, z0, v);
        float len = f.Length; Vector3 dir = f.Dir;
        System.Action<Course.Feature> onLock = g => { if (g.id == f.id) { o.locked = true; o.lockedAir = r.LockedFromAir; o.lockOff = new Vector2(r.X - (f.a.x + dir.x * Vector3.Dot(r.transform.position - f.a, dir)), 0f).magnitude; } };
        System.Action<Course.Feature> onGrind = g => { if (g.id == f.id) { if (r.Grinding) { o.grind = true; o.enter = r.Speed; } else o.bonk = true; } };
        System.Action<TrickLink> onLink = l => { o.links += $" [{l.name} {l.points}]"; if (l.kind == LinkKind.Grind) o.grindPts += l.points; if (l.kind == LinkKind.Air) o.airName = l.name; };
        System.Action<float> onLand = imp => { if (o.top && !o.landed) { o.landed = true; o.impact = imp; o.air = r.AirTime; } };
        System.Action<Obstacle, Vector3, float> onHit = (ob, at, into) => o.met++;
        r.LockedOnto += onLock; r.GrindStart += onGrind; r.Link += onLink; r.Landed += onLand; r.HitObstacle += onHit;
        int n = 0; float still = 0f, after = 0f;
        try
        {
            for (float t = 0f; t < secs && r.Z < zEnd; t += Dt, n++)
            {
                r.Steer = line != null ? CarveBot.Onto(r, line, 2.4f, 12f, 1.5f) : 0f;
                if (hold && !r.Airborne && !r.Grinding && !o.grind) { var vel = r.Body.linearVelocity; if (vel.magnitude > 1f) r.Body.linearVelocity = vel.normalized * v; }
                Pin(line);
                each?.Invoke(t);
                bool was = r.Grinding && r.GrindFeature.id == f.id;
                Vector3 pWas = r.transform.position; float spWas = r.Speed;
                if (trace == name && (n % 6 == 0 || (r.Z > f.a.z - 16f && r.Z < f.a.z + 8f))) Debug.Log($"LOG-TRACE {name} t{t:0.00} z{r.Z:0.0} x-line {r.X - (line != null ? line(r.Z) : 0f):0.00} y-snow {r.transform.position.y - Rider.R - Slope.DrawnHeight(r.X, r.Z):0.00} v {r.Speed:0.0} air {r.Airborne} grind {r.Grinding} steer {r.Steer:0.00}");
                Step(n);
                if (was && !r.Grinding) { o.endS = Vector3.Dot(pWas - f.a, dir); o.top = o.endS > len - 1.5f; o.leave = spWas; }
                if (o.top && !o.landed) o.peak = Mathf.Max(o.peak, r.AboveGround);
                if (r.Crashed) { o.crashed = true; o.crash = lastCrash; break; }
                o.slowest = Mathf.Min(o.slowest, r.Velocity.magnitude);
                still = r.Velocity.magnitude < 0.6f ? still + Dt : 0f;
                if (still > 2.5f) { o.stuckNow = true; break; }
                if (o.landed) { after += Dt; if (after > 1.5f) break; }
            }
        }
        finally { r.LockedOnto -= onLock; r.GrindStart -= onGrind; r.Link -= onLink; r.Landed -= onLand; r.HitObstacle -= onHit; }
        o.rodeTo = r.Z; o.glances = r.TreeGlances;
        if (o.stuckNow) { stuck++; Fail($"{name}: stuck at z{r.Z:0.0} ({r.X - Slope.Centre(r.Z):0.0} from the middle), grinding={r.Grinding}"); }
        return o;
    }

    static string Tell(Out o) =>
        $"{(o.locked ? $"taken on from {(o.lockedAir ? "low over the snow" : "the snow")} ({o.lockOff:0.0} m off its line)" : o.grind ? "come onto it" : o.bonk ? "knocked off it" : "not taken")}" +
        (o.grind ? $", on at {o.enter:0.0} m/s, slid to {o.endS:0.0} m{(o.top ? $" (its top), left at {o.leave:0.0} m/s" : "")}" : "") +
        (o.landed ? $", {o.air:0.00} s up, {o.peak:0.0} m over the snow, landed at {o.impact:0.0} m/s" : "") +
        (o.crashed ? $", CRASHED '{o.crash}' at z{o.rodeTo:0}" : $", rode to z{o.rodeTo:0}") + (o.met > 0 ? $", met {o.met} thing(s)" : "") + o.links;

    // ---------------------------------------------------------------- a windfall

    static void OneLog(int seed, Windfall.Log L)
    {
        var f = L.Feature;
        string id = $"seed{seed} log{L.id - Windfall.IdBase}";
        float len = L.Length;
        // what is kept for it
        int unkept = 0, kick = 0;
        for (float z = L.keepFrom; z <= L.keepTo; z += 2f)
            for (int i = -1; i <= 1; i++)
            {
                float x = L.LineX(z) + i * 4f;
                // (kept: its line, 4 m toward the piste, and 2.5 m toward the forest, where only the standing tree's room is)
                if (!Course.Keep(i * L.side > 0f ? L.LineX(z) + L.side * 2.5f : x, z, 0.5f)) unkept++;
                // (above it: no kicker's ramp on its lane; from its low end on: no kicker on its line at all, and 4 m either
                // side of it no more than the low shoulder of one, a hand's height of snow)
                // (past its fast landing the kept stretch follows the piste again: the shoulder's rule there too)
                if (z < L.a.z - 6f ? i == 0 && Mathf.Abs(Slope.Kicker(x, z)) > 0.25f : Mathf.Abs(Slope.Kicker(x, z)) > (i == 0 && z <= L.landZ ? 0.02f : 0.25f)) kick++;
            }
        if (unkept > 0) Fail($"{id}: {unkept} spot(s) of its lane and landing not kept clear");
        if (kick > 0) Fail($"{id}: {kick} spot(s) of its lane and landing on a kicker");
        if (MountainRiders.Clear(L.LineX(L.landZ), L.landZ)) Fail($"{id}: the hill's riders may stand on its landing");
        // on its own, away from the trick sections: never in the park, no box, rail or line's log within Windfall.TrickClear up
        // or down the hill of it, its flight or its landing, and no feature line's stretch near
        int tricks = 0; float nearest = float.MaxValue;
        for (float z = L.a.z; z <= L.keepTo; z += 2f)
        {
            if (z <= L.b.z && Course.At(z) == Course.Section.Park) tricks++;
            // (a feature line may run down the other half of the piste: never this one's)
            nearest = Mathf.Min(nearest, Windfall.JibDistance(L.LineX(z), z));
            if (Windfall.JibBy(L.LineX(z), z, Windfall.TrickClear) || (Lines.LineNear(z, 30f, out var ln) && ln.side == L.side)) tricks++;
        }
        Debug.Log($"LOG {id}: {Course.At(L.a.z)}, {Mathf.Abs(L.lane):0} m from the middle (piste edge {Slope.Half(L.a.z):0}); the nearest box, rail or line's log is {(nearest > 9999f ? "over 1000" : nearest.ToString("0"))} m away");
        if (tricks > 0) Fail($"{id}: in or beside a trick section ({tricks} spot(s))");
        int trees = Windfall.TreesNear(L, Windfall.TreeLine), stand = Windfall.StandOf(L).Count;
        if (stand > 0) planted++;
        Debug.Log($"LOG {id}: {trees} of the forest's trees within {Windfall.TreeLine:0} m of its trunk{(stand > 0 ? $", and a stand of {stand} planted by it" : "")}");
        if (trees + stand < Windfall.TreesWanted) Fail($"{id}: only {trees + stand} tree(s) by it: alone on open snow");
        // (a planted stand: off the piste, and no nearer the trunk's upper half and the first of the flight than the kept lane)
        foreach (var t in Windfall.StandOf(L))
        {
            if (Mathf.Abs(Slope.Across(t.at.x, t.at.z)) < Slope.Half(t.at.z)) Fail($"{id}: a planted tree on the piste");
            float w = (t.at.x - L.LineX(t.at.z)) * L.side;
            if (t.at.z > (L.a.z + L.b.z) * 0.5f && t.at.z < L.b.z + 16f && w - t.rad < Windfall.KeepOutTop - 0.01f) Fail($"{id}: a planted tree's crown {w - t.rad:0.0} m from its line by the top or the launch");
        }
        if (Windfall.Crossed(L)) Fail($"{id}: a lift's line, hill or unload over its lane, flight or landing");
        if (nearest < Windfall.TrickClear) Fail($"{id}: a box, a rail or a line's log {nearest:0} m from it");

        // from the snow: on its line and beside it, slow, typical and fast
        // (beside it by as much as the ride is taken on from: RideFeel.RailReach)
        float by = f.halfWidth + Close();
        foreach (var (off, v) in new[] { (0f, Lines.Speed), (by, Lines.Speed), (-by, Lines.Speed), (0f, Lines.SpeedLo), (0f, Lines.SpeedHi) })
        {
            string name = $"{id} v{v:0} off{off:+0.0;-0.0;0}";
            float z0 = L.a.z - 40f;
            System.Func<float, float> line = z => L.LineX(z) + (z < L.a.z ? off : 0f);
            pinTo = off != 0f ? L.a.z : float.MinValue;
            var o = Ride(name, f, line(z0), z0, v, true, line, 14f, L.keepTo);
            pinTo = float.MinValue;   // (to the end of what is kept clear for it)
            Debug.Log($"LOG {name}: {Tell(o)}");
            if (o.crashed) { Fail($"{name}: crashed '{o.crash}' at z{o.rodeTo:0}"); continue; }
            if (!o.locked) Fail($"{name}: not taken onto it from the snow");
            if (o.locked) { if (o.lockedAir) fromAir++; else fromSnow++; }
            if (!o.top) Fail($"{name}: did not reach its top (slid to {o.endS:0.0} of {len:0.0} m)");
            if (!o.landed) Fail($"{name}: never landed");
            if (o.landed && o.air < 0.8f) Fail($"{name}: only {o.air:0.00} s of air");
            if (o.landed && o.impact > (v == Lines.Speed ? 18f : 21f)) Fail($"{name}: a hard landing, {o.impact:0.0} m/s");
            if (o.leave < o.enter - 1f) Fail($"{name}: lost speed on it ({o.enter:0.0} to {o.leave:0.0} m/s)");
            if (o.met > 0 || o.glances > 0) Fail($"{name}: met {o.met} thing(s), {o.glances} tree(s), on its lane or landing");
            if (o.grindPts <= 0 || o.airName == null) Fail($"{name}: not scored as a grind and an air (grind {o.grindPts}, air {o.airName ?? "none"})");
        }
        // further off than the ride is taken on from: left alone, and past it without harm
        foreach (float off in new[] { Far(f), -Far(f) })
        {
            string name = $"{id} too far beside it, off{off:+0.0;-0.0}";
            float z0 = L.a.z - 40f;
            pinTo = L.a.z + 7f;
            var o = Ride(name, f, L.LineX(z0) + off, z0, Lines.Speed, true, z => L.LineX(z) + off, 5f, L.b.z + 20f);
            pinTo = float.MinValue;
            Debug.Log($"LOG {name}: {Tell(o)}");
            if (o.locked) Fail($"{name}: taken onto it from there");
            if (o.crashed) Fail($"{name}: crashed '{o.crash}'");
        }
        // slowly: taken on at 9 m/s, slid, dropped off its top; at 3 m/s not taken on: over its low end or past it. Never stuck
        foreach (float v in new[] { 9f, 3f })
        {
            string name = $"{id} slow v{v:0}";
            float z0 = L.a.z - 14f;
            var o = Ride(name, f, L.LineX(z0), z0, v, v < 4f, z => L.LineX(z), 22f, L.b.z + 25f);   // (the slowest held to its speed: the hill would have it at 18 m/s by the trunk)
            Debug.Log($"LOG {name}: {Tell(o)}");
            if (o.crashed) Fail($"{name}: crashed '{o.crash}'");
            else if (!o.stuckNow && r.Z < L.b.z) Fail($"{name}: not past it after 22 s (z{r.Z:0.0}, its top end at z{L.b.z:0.0})");
        }
        // into its side where it is waist high: glancing (25 degrees) and square on (75), from both sides
        float sw = Mathf.Clamp((1.1f - Windfall.EntryUp) / Mathf.Max(0.5f, L.rise - Windfall.EntryUp), 0.15f, 0.6f) * len;
        Vector3 at = L.a + L.Dir * sw;
        foreach (float deg in new[] { 25f, -25f, 75f, -75f })
        {
            string name = $"{id} side {deg:+0;-0} deg";
            // (a straight line across the trunk at `deg` to it, met at `at`)
            float ang = Mathf.Atan2(L.dir.x, L.dir.y) + deg * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang));
            float back = 12f;
            float x0 = at.x - d.x * back, z0 = at.z - d.y * back;
            Start(x0, z0, 22f);
            r.Body.linearVelocity = Vector3.ProjectOnPlane(new Vector3(d.x, 0f, d.y), Slope.Normal(x0, z0)).normalized * 22f;
            rides++;
            bool locked = false, glanced = false, crashed = false; int met = 0; float still = 0f; bool wasStuck = false;
            // (how far off the trunk's line it was going when taken on, if it was: knocked round along it by a tree first, say)
            float lockAngle = 0f;
            System.Action<Course.Feature> onLock = g => { if (g.id == f.id) { locked = true; var vv = r.Velocity; lockAngle = Vector2.Angle(new Vector2(vv.x, vv.z), L.dir); } };
            System.Action<float> onGlance = into => glanced = true;
            System.Action<Obstacle, Vector3, float> onHit = (ob, p, into) => met++;
            r.LockedOnto += onLock; r.Glanced += onGlance; r.HitObstacle += onHit;
            int n = 0;
            for (float t = 0f; t < 6f; t += Dt, n++)
            {
                r.Steer = 0f;
                // (held to its line and speed until it is at the trunk: the hill would turn it down the fall line)
                if (!r.Airborne && !r.Grinding && met == 0 && !glanced && new Vector2(r.X - at.x, r.Z - at.z).magnitude > 1.6f && Vector2.Dot(new Vector2(at.x - r.X, at.z - r.Z), d) > 0f)
                    r.Body.linearVelocity = Vector3.ProjectOnPlane(new Vector3(d.x, 0f, d.y), Slope.Normal(r.X, r.Z)).normalized * 22f;
                Step(n);
                if (r.Crashed) { crashed = true; break; }
                still = r.Velocity.magnitude < 0.6f ? still + Dt : 0f;
                if (still > 2.5f) { wasStuck = true; break; }
            }
            r.LockedOnto -= onLock; r.Glanced -= onGlance; r.HitObstacle -= onHit;
            float moved = new Vector2(r.X - x0, r.Z - z0).magnitude;
            Debug.Log($"LOG {name}: {(crashed ? $"fell ('{lastCrash}')" : glanced ? "glanced off something" : met > 0 ? "met something" : "passed it")}, {(locked ? $"taken onto it going {lockAngle:0} deg off its line" : "not taken on")}, {moved:0} m on{(wasStuck ? ", STUCK" : "")}");
            if (wasStuck) { stuck++; Fail($"{name}: stuck against it"); }
            if (locked && lockAngle > Rider.LockAngle + 3f) Fail($"{name}: taken onto it going {lockAngle:0} deg across it");
            if (!crashed && moved < 20f) Fail($"{name}: went nowhere ({moved:0} m in 6 s)");
        }
        // and past it, five metres to the side: left alone
        {
            string name = $"{id} past it";
            float z0 = L.a.z - 40f, off = -L.side * 5f;
            var o = Ride(name, f, L.LineX(z0) + off, z0, Lines.Speed, true, z => L.LineX(z) + off, 5f, L.b.z + 30f);
            Debug.Log($"LOG {name}: {Tell(o)}");
            if (o.locked || o.grind) Fail($"{name}: taken onto it from 5 m to the side");
            if (o.crashed) Fail($"{name}: crashed '{o.crash}'");
        }
    }

    // ---------------------------------------------------------------- the features there already were

    static float FeatX(Course.Feature f, float z)
    {
        // (above it: its start's place across the run, carried up the hill with the run; along it: its own line)
        if (z < f.a.z) return Slope.Centre(z) + (f.a.x - Slope.Centre(f.a.z));
        return Mathf.Lerp(f.a.x, f.b.x, Mathf.Clamp01((z - f.a.z) / (f.b.z - f.a.z)));
    }

    /// <summary>(boardfeel) How far past its edge the ride is still taken onto it from the snow, with a little to spare for the bot's
    /// wandering, and how far off its line is too far.</summary>
    static float Close() => Mathf.Max(0.75f, 1.2f * r.Feel.RailReach);
    static float Far(Course.Feature f) => f.halfWidth + Rider.LockSide * r.Feel.RailReach + 0.7f;

    static string NameOf(Course.Feature f) => f.id >= Windfall.IdBase ? "windfall" : (f.id % 16 >= 4 ? "line " : "park ") + f.kind.ToString().ToLower();

    static void Existing(int seed)
    {
        var seen = new HashSet<string>();
        int n = Mathf.CeilToInt(Slope.FinishZ / Course.Cycle) + 1;
        for (int c = 0; c < n; c++)
            foreach (var f in Course.FeaturesOf(c))
            {
                if (Windfall.Is(f.id)) continue;
                string kind = NameOf(f);
                if (!seen.Add(kind)) continue;   // (one of each kind a mountain)
                string id = $"seed{seed} {kind} (cycle {c}, z{f.a.z:0})";
                float v = 30f, z0 = f.a.z - 35f;
                // (beside it by more than the old rule reached: its half-width and 0.65 m)
                float beside = f.halfWidth + Close();
                pinTo = f.a.z;
                foreach (float off in new[] { Far(f), -Far(f) })
                {
                    // (boardfeel: not close enough: left alone)
                    string name = $"{id} too far beside it, off{off:+0.0;-0.0}";
                    System.Func<float, float> line = z => FeatX(f, z) + off;
                    var o = Ride(name, f, line(z0), z0, v, true, line, 4f, f.a.z + 25f);
                    Debug.Log($"LOG {name}: {Tell(o)}");
                    if (o.locked || o.grind) Fail($"{name}: taken onto it from there");
                }
                {
                    // (boardfeel: close by its entry but going 26 degrees across it: not lined up, left alone)
                    rides++;
                    string name = $"{id} across its entry at 26 deg";
                    Vector3 e = Course.FeaturePoint(f, 0f), d = Quaternion.Euler(0f, 26f, 0f) * new Vector3(f.Dir.x, 0f, f.Dir.z).normalized;
                    Vector3 from = e - d * 9f;
                    Start(from.x, from.z, v);
                    bool locked = false; System.Action<Course.Feature> onLock = g => { if (g.id == f.id) locked = true; };
                    r.LockedOnto += onLock;
                    r.Body.linearVelocity = Vector3.ProjectOnPlane(d, Slope.Normal(from.x, from.z)).normalized * v;
                    r.Heading = Mathf.Atan2(d.x, d.z);
                    for (int k = 0; k < 90 && !r.Crashed; k++) { r.Steer = 0f; Step(k); }
                    r.LockedOnto -= onLock;
                    Debug.Log($"LOG {name}: {(locked ? "taken onto it" : "left alone")}");
                    if (locked) Fail($"{name}: taken onto it, not lined up with it");
                }
                foreach (float off in new[] { beside, -beside })
                {
                    string name = $"{id} off{off:+0.0;-0.0}";
                    System.Func<float, float> line = z => FeatX(f, z) + off;
                    var o = Ride(name, f, line(z0), z0, v, true, line, 9f, f.b.z + 30f);
                    Debug.Log($"LOG {name}: {Tell(o)}");
                    if (o.crashed) Fail($"{name}: crashed '{o.crash}'");
                    if (!o.locked) Fail($"{name}: not taken onto it from the snow");
                    else if (o.endS < f.Length * 0.9f) Fail($"{name}: slid only {o.endS:0.0} of {f.Length:0.0} m");
                    if (o.grindPts <= 0) Fail($"{name}: the grind did not score");
                }
                {
                    string name = $"{id} past it off+4.5";
                    System.Func<float, float> line = z => FeatX(f, z) + 4.5f;
                    var o = Ride(name, f, line(z0), z0, v, true, line, 4f, f.a.z + 25f);
                    Debug.Log($"LOG {name}: {Tell(o)}");
                    if (o.locked || o.grind) Fail($"{name}: taken onto it from 4.5 m to the side");
                }
                {
                    // steering hard away as it comes in beside it: left alone
                    string name = $"{id} steering away off+{beside:0.0}";
                    System.Func<float, float> line = z => FeatX(f, z) + beside;
                    pinTo = f.a.z - 16f;
                    var o = Ride(name, f, line(z0), z0, v, true, line, 4f, f.a.z + 25f, t => { if (r.Z > f.a.z - 16f && !r.Grinding) r.Steer = 0.9f; });
                    pinTo = f.a.z;
                    Debug.Log($"LOG {name}: {Tell(o)}");
                    if (o.locked || o.grind) Fail($"{name}: taken onto it while steering away from it");
                }
                {
                    // taken on from beside it, and steering hard back out before its entry: let go of again, on the snow beside it
                    string name = $"{id} steering back out once taken, off+{beside:0.0}";
                    System.Func<float, float> line = z => FeatX(f, z) + beside;
                    var o = Ride(name, f, line(z0), z0, v, true, line, 4f, f.a.z + 25f, t => { if (r.Grinding) r.Steer = 1f; });
                    Debug.Log($"LOG {name}: {Tell(o)}");
                    if (!o.locked) Fail($"{name}: was not taken on in the first place");
                    else if (o.endS > 1f) Fail($"{name}: not let go of (slid to {o.endS:0.0} m)");
                    if (o.crashed) Fail($"{name}: crashed '{o.crash}'");
                }
                {
                    // (the old rule, for the comparison: without the lock-on the same ride is not taken on)
                    Rider.LockOn = false;
                    string name = $"{id} lock-on off, off+{beside + 0.3f:0.0}";
                    System.Func<float, float> line = z => FeatX(f, z) + beside + 0.3f;   // (well past the old rule's reach, wherever the bot's line wanders)
                    var o = Ride(name, f, line(z0), z0, v, true, line, 4f, f.a.z + 25f);
                    Rider.LockOn = true;
                    Debug.Log($"LOG {name}: {Tell(o)}");
                    if (o.grind) Fail($"{name}: taken on without the lock-on (the comparison shows nothing)");
                }
                {
                    // and from the air, as before: dropped onto it from 1.2 m over its top, 0.9 m off its line
                    rides++;
                    string name = $"{id} from the air";
                    Vector3 on = Course.FeaturePoint(f, 6f / f.Length);
                    Start(on.x + 0.9f, on.z, v);
                    r.Body.position = new Vector3(on.x + 0.9f, on.y + 1.2f + Rider.R, on.z); Physics.SyncTransforms();
                    r.Airborne = true;
                    r.Body.linearVelocity = f.Dir * v + Vector3.down * 2f;
                    bool grind = false, locked = false;
                    System.Action<Course.Feature> onGrind = g => { if (g.id == f.id && r.Grinding) grind = true; };
                    System.Action<Course.Feature> onLock = g => locked = true;
                    r.GrindStart += onGrind; r.LockedOnto += onLock;
                    for (int k = 0; k < 120 && !grind && !r.Crashed; k++) Step(k);
                    r.GrindStart -= onGrind; r.LockedOnto -= onLock;
                    Debug.Log($"LOG {name}: {(grind ? "caught it" : "missed it")}{(locked ? " (as from the snow)" : "")}");
                    if (!grind) Fail($"{name}: a landing 0.9 m off its line was not caught");
                }
                pinTo = float.MinValue;
            }
        foreach (var want in new[] { "park box", "park rail" })
            if (!seen.Contains(want)) Fail($"seed{seed}: no {want} to ride");
        Debug.Log($"LOG seed{seed}: kinds ridden: {string.Join(", ", seen)}");
    }

    // ---------------------------------------------------------------- the rides

    static void SetRide(RideKind kind, bool tube) { body.SetRide(kind); r.SetRide(body.Ride); r.Tube = tube; body.SetTube(tube); }

    static void Rides(int seed)
    {
        Course.Feature box = default, rail = default; bool gotBox = false, gotRail = false;
        foreach (var f in Course.FeaturesOf(2)) { if (f.id % 16 >= 4 || Windfall.Is(f.id)) continue; if (f.kind == Course.Kind.Box && !gotBox) { box = f; gotBox = true; } if (f.kind == Course.Kind.Rail && !gotRail) { rail = f; gotRail = true; } }
        var logs = Windfall.Live;
        if (!gotBox || !gotRail || logs.Length == 0) { Fail($"seed{seed}: no box, rail or windfall for the rides"); return; }
        var wind = logs[0].Feature;
        var kinds = new (string name, RideKind kind, bool tube)[] { ("snowboard", RideKind.Snowboard, false), ("skis", RideKind.Skis, false), ("toboggan", RideKind.Toboggan, false),
            ("kayak", RideKind.Kayak, false), ("car", RideKind.Car, false), ("bike", RideKind.Bike, false), ("tube", RideKind.Snowboard, true) };
        try
        {
            foreach (var (rn, kind, tube) in kinds)
            {
                var feel = Summit.Rides.Of(kind);
                foreach (var (fn, f) in new[] { ("box", box), ("rail", rail), ("windfall", wind) })
                {
                    string name = $"seed{seed} {rn} onto the {fn}, {(kind == RideKind.Snowboard && !tube ? "close" : "1.4 m")} beside it";
                    bool isWind = Windfall.Is(f.id);
                    float v = isWind ? 40f : 28f, z0 = f.a.z - 35f;
                    System.Func<float, float> line = z => (isWind ? logs[0].LineX(z) : FeatX(f, z)) + (z < f.a.z ? (kind == RideKind.Snowboard && !tube ? f.halfWidth + 0.75f : 1.4f) : 0f);
                    rides++;
                    // (the ride is put on after the start: starting a run puts the saved one back)
                    Start(line(z0), z0, v);
                    SetRide(kind, tube);
                    rides--;
                    var o = RideOn(name, f, v, line, 12f, (isWind ? logs[0].keepTo : f.b.z + 30f));
                    Debug.Log($"LOG {name}: {Tell(o)}");
                    bool slides = !tube && (feel.Rails || fn != "rail");
                    if (tube) { if (o.locked || o.grind) Fail($"{name}: the tube was taken onto it"); }
                    else if (slides)
                    {
                        if (!o.locked) Fail($"{name}: not taken onto it from the snow");
                        else if (o.endS < f.Length * 0.9f) Fail($"{name}: slid only {o.endS:0.0} of {f.Length:0.0} m");
                        if (isWind && !o.crashed && !o.landed) Fail($"{name}: never landed off its top");
                    }
                    else if (o.locked || o.grind) Fail($"{name}: slid a rail it cannot slide");
                    if (o.crashed && !(tube && isWind)) Fail($"{name}: crashed '{o.crash}'");
                }
            }
        }
        finally { SetRide(RideKind.Snowboard, false); }
    }

    /// <summary>Ride, without its own start (the ride was chosen after the start).</summary>
    static Out RideOn(string name, Course.Feature f, float v, System.Func<float, float> line, float secs, float zEnd)
    {
        rides++;
        var o = new Out();
        float len = f.Length; Vector3 dir = f.Dir;
        System.Action<Course.Feature> onLock = g => { if (g.id == f.id) { o.locked = true; o.lockedAir = r.LockedFromAir; o.lockOff = 1.4f; } };
        System.Action<Course.Feature> onGrind = g => { if (g.id == f.id) { if (r.Grinding) { o.grind = true; o.enter = r.Speed; } else o.bonk = true; } };
        System.Action<TrickLink> onLink = l => { o.links += $" [{l.name} {l.points}]"; if (l.kind == LinkKind.Grind) o.grindPts += l.points; if (l.kind == LinkKind.Air) o.airName = l.name; };
        System.Action<float> onLand = imp => { if (o.top && !o.landed) { o.landed = true; o.impact = imp; o.air = r.AirTime; } };
        r.LockedOnto += onLock; r.GrindStart += onGrind; r.Link += onLink; r.Landed += onLand;
        int n = 0; float still = 0f, after = 0f;
        try
        {
            for (float t = 0f; t < secs && r.Z < zEnd; t += Dt, n++)
            {
                r.Steer = CarveBot.Onto(r, line, 2.4f, 12f, 1.5f);
                if (!r.Airborne && !r.Grinding && !o.grind && !o.bonk) { var vel = r.Body.linearVelocity; if (vel.magnitude > 1f) r.Body.linearVelocity = vel.normalized * v; }
                bool was = r.Grinding && r.GrindFeature.id == f.id;
                Vector3 pWas = r.transform.position; float spWas = r.Speed;
                Step(n);
                if (was && !r.Grinding) { o.endS = Vector3.Dot(pWas - f.a, dir); o.top = o.endS > len - 1.5f; o.leave = spWas; }
                if (o.top && !o.landed) o.peak = Mathf.Max(o.peak, r.AboveGround);
                if (r.Crashed) { o.crashed = true; o.crash = lastCrash; break; }
                still = r.Velocity.magnitude < 0.6f ? still + Dt : 0f;
                if (still > 2.5f) { o.stuckNow = true; break; }
                if (o.landed) { after += Dt; if (after > 1.2f) break; }
            }
        }
        finally { r.LockedOnto -= onLock; r.GrindStart -= onGrind; r.Link -= onLink; r.Landed -= onLand; }
        o.rodeTo = r.Z;
        if (o.stuckNow) { stuck++; Fail($"{name}: stuck at z{r.Z:0.0}"); }
        return o;
    }
}
