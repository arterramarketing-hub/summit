using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Summit;

/// <summary>
/// lipalign: the jump assist (RiderLipAlign). Every kind of jump it knows, on three mountains, is ridden into twice
/// from the same start, with the assist and without it (Rider.LipAlign), the finger held still at what the case says:
///  - inside its window, hands off: going a few degrees off the jump's line from its middle (A), aimed at the lip's
///    middle from beside its line (B), and riding beside its line, parallel (C). With the assist the board must leave
///    the lip straighter (A, B: 30% less off its line at least) or nearer its middle (C, and no more than 2 degrees
///    off its line), and come down nearer the jump's line than without (A) or within the lip's own width of it (B);
///  - outside it, hands off: beside the lip's width and the margin (D), going well off its line (E), and on a line that
///    passes the lip by (F). The assist must not move the board at all (2 cm, 0.1 degrees at the lip);
///  - the thumb: a firm drag (0.6 of the throw) either way from inside the window (G): not moved at all. A light one
///    against it (H): the board must still have turned the thumb's way by the lip, never back against it;
///  - every ride (and the snow tube), and a board riding switch: A, C and G on a cruise kicker and on a line's hit;
///  - the lock-on: the park's and the lines' boxes, rails and logs are come onto the same with it and without (taken or
///    not, at the same place along it; exactly so unless a kicker's lip lies before its entry and the board is in that
///    kicker's window on the way, where it may be up to 0.25 m across from where it was);
///  - nothing stuck or crashed with the assist that was not without it.
/// A case whose ride without the assist was thrown into the air well before the lip (a roll above it), or that drifted
/// into the window by itself (D, E, F), is told and not judged.
/// Run: Unity -batchmode -nographics -projectPath . -executeMethod LipAlignTest.Run -logFile lipalign.log
/// </summary>
public static class LipAlignTest
{
    const float Dt = 1f / 120f;
    static int fails, rides, judged, skipped;
    static float worstIn;   // C: the most the board was still turned in toward the middle at the lip (deg)
    static string lastCrash = "", knock = "";
    static Rider r; static RiderBody body; static SlopeStreamer terrain; static Forest props;
    static readonly bool quick = System.Environment.GetEnvironmentVariable("LIPALIGN_QUICK") == "1";   // one mountain

    static readonly string[] LineKinds = { "Kicker", "Table", "StepDown", "StepUp", "Gap", "Spine", "Hip", "SideHit" };

    static readonly string[] KeptBy = { "", "", "", "", "beside the lip", "too far off its line", "passing it", "a ride-on feature ahead" };

    static void Fail(string what) { fails++; Debug.Log("LIPALIGN-FAIL " + what); }

    struct Case { public string name; public float w0, e0, steer; public char kind; }
    struct Out
    {
        public bool reached, early, flew, landed, crash, stuck, everIn, sw;
        public float lipW, lipE, lipX, lipHead, landW, air, most;
        public string why, knock, kept;
    }

    public static void Run()
    {
        var game = TestHarness.Boot();
        Physics.simulationMode = SimulationMode.Script;
        r = game.rider; body = game.body; terrain = game.terrain; props = game.props;
        r.input = null;
        r.Crash += why => lastCrash = why;
        r.Glanced += into => knock = "glanced off something";
        r.HitObstacle += (ob, at, into) => knock = "met " + (ob != null ? ob.label : "something");
        bool was = Rider.LipAlign;
        var kindsSeen = new SortedDictionary<string, int>();
        float bestE = 0f, sumE = 0f, sumE0 = 0f, sumLand = 0f, sumLand0 = 0f; int nE = 0, nLand = 0;
        Debug.Log($"LIPALIGN strength {Rider.LipStrength:0.00}, from {Rider.LipLead:0.00} s before the lip ({Rider.LipLeadMin:0} to {Rider.LipLeadMax:0} m), {Rider.LipSide:0.0} m outside its width, within {Rider.LipAngle:0} deg; gain {Rider.LipGain:0.0}/s at the lip ({Rider.LipFar:0.00} of it at the start), toward the middle {Rider.LipLat:0.00} (from {Rider.LipLatWhole:0.0} to {Rider.LipLatGone:0.0} s before the lip); the thumb from {Rider.LipSteerFrom:0.00} to none at {Rider.LipSteerOff:0.00}, and never more than {Rider.LipAgainst:0.00} of the finger's own turn against it; never over {Rider.LipTurnMost * Mathf.Rad2Deg:0} deg/s or {Rider.LipHoldShare:0.00} of the edge's hold");
        try
        {
            // (three mountains, every kind each has; then further mountains only for the kinds of line hit those three did not have)
            for (int seed = 0; seed < (quick ? 1 : 16); seed++)
            {
                var missing = new List<string>();
                foreach (var want in LineKinds) if (!kindsSeen.ContainsKey(want)) missing.Add(want);
                bool extra = seed >= 3;
                if (extra)
                {
                    if (missing.Count == 0) break;
                    Slope.Init(1000 + seed * 77);
                    bool has = false;
                    foreach (var L in Lines.All()) foreach (var h in L.hits) if (h.Air && missing.Contains(h.kind.ToString())) has = true;
                    if (!has) continue;
                }
                TestBoot.NewMountain(game, 1000 + seed * 77, terrain, props);
                var jumps = Jumps(seed);
                foreach (var j in jumps)
                {
                    if (extra && !missing.Contains(j.name)) continue;
                    kindsSeen.TryGetValue(j.name, out int n); kindsSeen[j.name] = n + 1;
                    float v = j.name.Contains("kicker") ? 26f : 40f;
                    string jn = $"seed{seed} {j.name} z{j.lip.y:0}";
                    // (the lip is a lip: the snow stands up there)
                    float up = Slope.Kicker(j.lip.x - j.dir.x, j.lip.y - j.dir.y);
                    if (up < 0.3f) Fail($"{jn}: its line's lip is not on a jump (the snow is raised {up:0.00} m there)");
                    foreach (var c in Cases(j, v))
                    {
                        var off = Ride(j, v, c, false);
                        var on = Ride(j, v, c, true);
                        Judge($"{jn} v{v:0} {c.name}", j, c, off, on, ref bestE, ref sumE, ref sumE0, ref nE, ref sumLand, ref sumLand0, ref nLand);
                    }
                }
                if (seed == 0) { RideKinds(jumps); LockOn(); }
            }
        }
        catch (System.Exception e) { Debug.LogError("LIPALIGN exception " + e); fails++; }
        finally { Rider.LipAlign = was; SetRide(RideKind.Snowboard, false); }
        foreach (var want in new[] { "kicker", "park kicker", "Kicker", "Table", "StepDown", "StepUp", "Gap", "Spine", "Hip", "SideHit" })
            if (!kindsSeen.ContainsKey(want)) Debug.Log($"LIPALIGN (no {want} on these mountains: not ridden)");
        if (!kindsSeen.ContainsKey("kicker") || !kindsSeen.ContainsKey("park kicker")) Fail("no cruise kicker or no park kicker was ridden");
        if (judged == 0) Fail("nothing was judged");
        Debug.Log($"LIPALIGN jumps ridden: {string.Join(", ", System.Linq.Enumerable.Select(kindsSeen, kv => kv.Key + " x" + kv.Value))}");
        if (nE > 0) Debug.Log($"LIPALIGN inside the window, hands off ({nE} approaches going off the line): at the lip {sumE0 / nE:0.00} deg off the jump's line without it, {sumE / nE:0.00} deg with it (the worst with it {bestE:0.00} deg); the landing {(nLand > 0 ? sumLand0 / nLand : 0f):0.00} m off the line without, {(nLand > 0 ? sumLand / nLand : 0f):0.00} m with ({nLand} landings)");
        Debug.Log($"LIPALIGN riding beside the line (C): at most {worstIn:0.00} deg off the jump's line at the lip with the assist");
        Debug.Log($"LIPALIGN done: {rides} rides, {judged} pairs judged, {skipped} not judged; {fails} failure(s)");
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    /// <summary>The mountain's jumps as the rider finds them, top to bottom: two cruise kickers, the first park's pair, and the first of each kind of line hit.</summary>
    static List<Rider.JumpLine> Jumps(int seed)
    {
        var list = new List<Rider.JumpLine>();
        var count = new Dictionary<string, int>();
        float z = 80f;
        while (z < Slope.FinishZ - 300f)
        {
            if (!Rider.NextJump(Slope.Centre(z), z, Rider.LipLeadMax, out var j)) { z += 30f; continue; }
            z = j.lip.y + 1f;
            count.TryGetValue(j.name, out int n);
            if (n >= (j.name.Contains("kicker") ? 2 : 1)) continue;
            count[j.name] = n + 1;
            list.Add(j);
        }
        Debug.Log($"LIPALIGN seed{seed}: {list.Count} jumps to ride: {string.Join(", ", System.Linq.Enumerable.Select(list, j => $"{j.name} z{j.lip.y:0} half {j.half:0.0}"))}");
        return list;
    }

    static float Lead(float v) => Mathf.Clamp(v * Rider.LipLead, Rider.LipLeadMin, Rider.LipLeadMax);

    static IEnumerable<Case> Cases(Rider.JumpLine j, float v)
    {
        float s0 = Lead(v) + 4f, reach = j.half + Rider.LipSide;
        float eA = Mathf.Atan(0.6f * reach / s0), wB = 0.9f * j.half, wC = 0.8f * j.half;
        foreach (float sg in new[] { 1f, -1f })
        {
            string side = sg > 0f ? "right" : "left";
            yield return new Case { kind = 'A', name = $"A going {eA * Mathf.Rad2Deg:0.0} deg off its line to the {side}", w0 = 0f, e0 = sg * eA };
            yield return new Case { kind = 'B', name = $"B aimed at the lip from {wB:0.0} m to the {side}", w0 = sg * wB, e0 = -sg * Mathf.Atan(wB / s0) };
            yield return new Case { kind = 'C', name = $"C riding {wC:0.0} m to the {side} of its line", w0 = sg * wC, e0 = 0f };
            yield return new Case { kind = 'D', name = $"D outside: {reach + 1f:0.0} m to the {side}", w0 = sg * (reach + 1f), e0 = 0f };
            yield return new Case { kind = 'E', name = $"E outside: going {Rider.LipAngle + 10f:0} deg off to the {side}", w0 = 0f, e0 = sg * (Rider.LipAngle + 10f) * Mathf.Deg2Rad };
            yield return new Case { kind = 'G', name = $"G a firm thumb to the {side}, going {eA * Mathf.Rad2Deg:0.0} deg off to the right", w0 = 0f, e0 = eA, steer = sg * 0.6f };
        }
        yield return new Case { kind = 'F', name = "F passing it by", w0 = 0.5f * j.half, e0 = Mathf.Atan((reach + 3f - 0.5f * j.half) / s0) };
        yield return new Case { kind = 'H', name = "H a light thumb (0.25) against it", w0 = 0f, e0 = eA, steer = 0.25f };
    }

    static void Judge(string name, Rider.JumpLine j, Case c, Out off, Out on, ref float worst, ref float sumE, ref float sumE0, ref int nE, ref float sumLand, ref float sumLand0, ref int nLand)
    {
        float dE = Mathf.Abs(Mathf.DeltaAngle(off.lipHead, on.lipHead)), dX = Mathf.Abs(on.lipX - off.lipX);
        string tell = $"LIPALIGN {name}: without {Tell(off)} | with {Tell(on)}";
        // nothing stuck or crashed that did not without it
        if (on.stuck && !off.stuck) Fail($"{name}: stuck with the assist (not without)");
        // (a thumb that has steered both rides off the jump, clear past its lip: what they meet out among the trees after that
        // goes by the last half metre, not by the help: told, not judged)
        bool gone = on.reached && off.reached && Mathf.Abs(on.lipW) > j.half + Rider.LipSide + 3f && Mathf.Abs(off.lipW) > j.half + Rider.LipSide + 3f;
        if (on.crash && !off.crash && !gone) Fail($"{name}: crashed with the assist '{on.why}' (not without)");
        if (!off.reached || !on.reached) { skipped++; Debug.Log(tell + " | (the lip not reached: not judged)"); return; }
        bool inside = c.kind == 'A' || c.kind == 'B' || c.kind == 'C';
        if (inside)
        {
            if (off.early || on.early) { skipped++; Debug.Log(tell + " | (thrown into the air well before the lip: not judged)"); return; }
            // (something stands in the way of this approach, with no assist at all: not a clean approach to judge by)
            if (off.knock != "") { skipped++; Debug.Log(tell + $" | (without the assist it {off.knock} on the way in: not judged)"); return; }
            if (on.knock != "") Debug.Log($"LIPALIGN {name}: (with the assist it {on.knock} on the way in; not without)");
            judged++;
            float e0 = Mathf.Abs(off.lipE), e1 = Mathf.Abs(on.lipE), w0 = Mathf.Abs(off.lipW), w1 = Mathf.Abs(on.lipW);
            if (on.most <= 0f) Fail($"{name}: inside the window, the assist never came on");
            if (c.kind == 'C')
            {
                // (nearer its middle at the lip; or, where the hill itself brought it in as far, down nearer the jump's line)
                bool nearer = w1 <= w0 - 0.01f || (off.landed && on.landed && Mathf.Abs(on.landW) <= Mathf.Abs(off.landW) - 0.05f);
                if (!nearer) Fail($"{name}: with the assist it left the lip {w1:0.00} m off the middle, {w0:0.00} m without, and came down no nearer the line");
                worstIn = Mathf.Max(worstIn, e1);
                if (e1 > Mathf.Max(2f, e0 + 0.5f)) Fail($"{name}: with the assist it left the lip {e1:0.00} deg off the line ({e0:0.00} without): less straight");
            }
            else
            {
                sumE += e1; sumE0 += e0; nE++; worst = Mathf.Max(worst, e1);
                if (e1 > 0.7f * e0) Fail($"{name}: with the assist it left the lip {e1:0.00} deg off the line, {e0:0.00} without (30% straighter asked)");
                if (off.landed && on.landed)
                {
                    float l0 = Mathf.Abs(off.landW), l1 = Mathf.Abs(on.landW);
                    sumLand += l1; sumLand0 += l0; nLand++;
                    // (A: nearer the jump's line. B, aimed at the lip's middle and crossing it, comes down near the line
                    // off a short air whatever it does: straightened, it must still come down within the lip's own width)
                    if (c.kind == 'A' && l1 > l0 - 0.05f) Fail($"{name}: with the assist it came down {l1:0.00} m off the jump's line, {l0:0.00} m without (no nearer)");
                    if (c.kind == 'B' && l1 > j.half && l1 > l0) Fail($"{name}: with the assist it came down {l1:0.00} m off the jump's line, outside the lip's own {j.half:0.0} m ({l0:0.00} m without)");
                }
            }
            Debug.Log(tell);
            return;
        }
        if (c.kind == 'H')
        {
            // (a light thumb against it: helped a little, but the board still turned the thumb's way)
            judged++;
            float e0 = c.e0 * Mathf.Rad2Deg;
            if (on.lipE < e0 - 0.3f) Fail($"{name}: a light thumb to the right from {e0:0.0} deg off, and the assist turned the board back the other way: {on.lipE:0.00} deg at the lip ({off.lipE:0.00} without)");
            Debug.Log(tell + $" | (the lip {dX:0.00} m and {dE:0.00} deg from the ride without)");
            return;
        }
        if (c.kind != 'G' && off.everIn) { skipped++; Debug.Log(tell + " | (it drifted into the window by itself: not judged)"); return; }
        judged++;
        if (dX > 0.02f || dE > 0.1f || on.most > 0f)
            Fail($"{name}: {(c.kind == 'G' ? "a firm thumb" : "outside the window")}, and the assist moved it: {dX:0.000} m and {dE:0.00} deg at the lip (assist up to {on.most:0.00})");
        Debug.Log(tell);
    }

    static string Tell(Out o)
        => !o.reached ? (o.crash ? $"CRASHED '{o.why}' before the lip" : o.stuck ? "STUCK" : "never at the lip")
         : $"lip {o.lipW:+0.00;-0.00} m, {o.lipE:+0.00;-0.00} deg{(o.early ? " (in the air early)" : "")}{(o.landed ? $", down {o.landW:+0.00;-0.00} m off the line after {o.air:0.00} s" : o.flew ? ", not down" : ", no air")}{(o.most > 0f ? $", assist up to {o.most:0.00}" : "")}{(string.IsNullOrEmpty(o.knock) ? "" : $", {o.knock}")}{(o.kept != null ? $" (kept off for a time: {o.kept})" : "")}{(o.crash ? $", CRASHED '{o.why}'" : "")}{(o.stuck ? ", STUCK" : "")}";

    static void Step(int n)
    {
        TestHarness.Step(r, body, Dt);
        if (n % 24 == 0) { terrain.Prewarm(); props.Prewarm(); }
        if (n % 4 == 0 || r.Crashed) body.Apply(r.Crashed ? Dt : 4 * Dt);
    }

    /// <summary>
    /// From a little above where the approach begins, w0 off the jump's line and going e0 off it at v, the finger held
    /// at the case's steer to the lip (off, from there): where and how it left the lip (the last step on the snow before
    /// it, or before it flew), where it came down, and whether it rode away (1.5 s on).
    /// </summary>
    static Out Ride(Rider.JumpLine j, float v, Case c, bool assist, bool sw = false)
    {
        rides++;
        Rider.LipAlign = assist;
        Vector2 d = j.dir, right = new Vector2(d.y, -d.x);
        float s0 = Lead(v) + 4f, lead = Lead(v), reach = j.half + Rider.LipSide;
        Vector2 at = j.lip - d * s0 + right * c.w0;
        float head = Mathf.Atan2(d.x, d.y) + c.e0;
        r.ResetAt(at.x, at.y); body.ResetVisual(); r.Begin();
        r.Heading = head; r.Speed = v;
        r.Body.linearVelocity = Vector3.ProjectOnPlane(new Vector3(Mathf.Sin(head), 0f, Mathf.Cos(head)), Slope.Normal(at.x, at.y)).normalized * v;
        if (sw) typeof(Rider).GetProperty("Switch").SetValue(r, true);
        lastCrash = ""; knock = ""; terrain.Prewarm(); props.Prewarm(); Physics.SyncTransforms();
        var o = new Out { why = "", knock = "" };
        bool past = false; float after = 0f, still = 0f, airClock = 0f, eWas = float.NaN; int n = 0;
        for (float t = 0f; t < 9f; t += Dt, n++)
        {
            Vector3 p = r.transform.position, vel = r.Velocity;
            Vector2 to = new Vector2(j.lip.x - p.x, j.lip.y - p.z);
            float s = Vector2.Dot(to, d), w = -Vector2.Dot(to, right);
            float e = Mathf.DeltaAngle(Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg);
            // (turned more in one step than any edge or any help turns a board: something in the way knocked it)
            if (!past && !r.Airborne && !float.IsNaN(eWas) && Mathf.Abs(Mathf.DeltaAngle(eWas, e)) > 3f && knock == "") knock = $"was knocked {Mathf.Abs(Mathf.DeltaAngle(eWas, e)):0} deg off its way by something";
            eWas = r.Airborne ? float.NaN : e;
            if (!past)
            {
                if (r.Airborne || s <= 0f) { past = true; o.reached = s < lead; o.early = s > 6f; o.flew = r.Airborne; }
                else
                {
                    o.lipW = w; o.lipE = e; o.lipX = p.x; o.lipHead = Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg; o.sw = r.Switch;
                    if (s <= lead && Mathf.Abs(w) < reach && Mathf.Abs(e) < Rider.LipAngle && Mathf.Abs(w + Mathf.Tan(e * Mathf.Deg2Rad) * s) < reach + 1.5f) o.everIn = true;
                }
            }
            r.Steer = past ? 0f : c.steer; r.TrickX = 0f; r.TrickY = 0f;
            Step(n);
            if (!past) { o.most = Mathf.Max(o.most, r.LipAssist); o.knock = knock; if (assist && !r.Airborne && s <= lead && r.LipKept > 3 && (o.kept == null || !o.kept.Contains(KeptBy[r.LipKept]))) o.kept += (o.kept == null ? "" : ", ") + KeptBy[r.LipKept]; }
            else if (o.knock == "" && knock != "" && after == 0f) o.knock = knock;
            if (r.Crashed) { o.crash = true; o.why = lastCrash; break; }
            if (past)
            {
                if (r.Airborne) { o.flew = true; airClock += Dt; }
                else if (o.flew && !o.landed && airClock > 0.15f)
                {
                    o.landed = true; o.air = airClock;
                    Vector3 q = r.transform.position;
                    o.landW = -Vector2.Dot(new Vector2(j.lip.x - q.x, j.lip.y - q.z), right);
                }
                after += Dt;
                if ((o.landed && after > airClock + 1.5f) || after > 5f) break;
            }
            still = r.Velocity.magnitude < 0.6f ? still + Dt : 0f;
            if (still > 2f) { o.stuck = true; break; }
        }
        if (!past && !o.crash) o.stuck = true;
        return o;
    }

    // ---------------------------------------------------------------- every ride, and switch

    static void SetRide(RideKind kind, bool tube) { body.SetRide(kind); r.SetRide(body.Ride); r.Tube = tube; body.SetTube(tube); }

    static void RideKinds(List<Rider.JumpLine> jumps)
    {
        var on = new List<Rider.JumpLine>();
        foreach (var j in jumps) if (j.name == "kicker") { on.Add(j); break; }
        foreach (var j in jumps) if (j.name == "Kicker" || j.name == "Table" || j.name == "StepDown") { on.Add(j); break; }
        var kinds = new (string name, RideKind kind, bool tube)[] { ("snowboard", RideKind.Snowboard, false), ("skis", RideKind.Skis, false), ("toboggan", RideKind.Toboggan, false),
            ("kayak", RideKind.Kayak, false), ("car", RideKind.Car, false), ("bear", RideKind.Bear, false), ("bike", RideKind.Bike, false), ("tube", RideKind.Snowboard, true) };
        float w = 0f, s0 = 0f, s1 = 0f, s2 = 0f, s3 = 0f; int n0 = 0;
        try
        {
            foreach (var (rn, kind, tube) in kinds)
            {
                SetRide(kind, tube);
                if (r.Ride != kind) { Fail($"{rn}: the ride could not be put on (it is {r.Ride})"); continue; }
                if (Mathf.Abs(r.Feel.JumpAssist - 1f) > 1e-4f) Debug.Log($"LIPALIGN {rn}: its own share of the assist is {r.Feel.JumpAssist:0.00}");
                foreach (var j in on)
                {
                    float v = j.name == "kicker" ? 26f : 40f;
                    foreach (var c in Cases(j, v))
                    {
                        if (!c.name.Contains("right") || (c.kind != 'A' && c.kind != 'C' && c.kind != 'G')) continue;
                        var off = Ride(j, v, c, false);
                        var onn = Ride(j, v, c, true);
                        Judge($"{rn} {j.name} z{j.lip.y:0} v{v:0} {c.name}", j, c, off, onn, ref w, ref s0, ref s1, ref n0, ref s2, ref s3, ref n0);
                    }
                }
            }
            // a board riding switch: helped the same, and still switch at the lip
            SetRide(RideKind.Snowboard, false);
            foreach (var j in on)
            {
                float v = j.name == "kicker" ? 26f : 40f;
                foreach (var c in Cases(j, v))
                {
                    if (c.kind != 'A' || !c.name.Contains("right")) continue;
                    var off = Ride(j, v, c, false, true);
                    var onn = Ride(j, v, c, true, true);
                    string name = $"switch {j.name} z{j.lip.y:0} v{v:0} {c.name}";
                    Judge(name, j, c, off, onn, ref w, ref s0, ref s1, ref n0, ref s2, ref s3, ref n0);
                    if (!off.sw) Debug.Log($"LIPALIGN {name}: (the board did not stay switch without the assist either)");
                    else if (!onn.sw) Fail($"{name}: with the assist the board was no longer switch at the lip");
                }
            }
        }
        finally { SetRide(RideKind.Snowboard, false); }
    }

    // ---------------------------------------------------------------- the lock-on, left alone

    /// <summary>The park's and the lines' ride-on features, ridden into from 1 m beside their line: taken onto at the same place with the assist and without.</summary>
    static void LockOn()
    {
        var feats = new List<Course.Feature>();
        for (int c = 0; c < 6; c++)
            foreach (var f in Course.FeaturesOf(c))
                if (!Windfall.Is(f.id) && feats.Count < 14) feats.Add(f);
        int same = 0; float shift = 0f;
        foreach (var f in feats)
        {
            var a = Onto(f, false); var b = Onto(f, true);
            string name = $"lock-on {f.kind} id{f.id} z{f.a.z:0}";
            Debug.Log($"LIPALIGN {name}: without {(a.locked ? $"taken at z{a.z:0.00}" : "not taken")} | with {(b.locked ? $"taken at z{b.z:0.00}" : "not taken")}{(b.most > 0f ? $" (assist up to {b.most:0.00} on the way)" : "")}");
            // (taken or not the same, at the same place along it; where a kicker's lip lies before its entry and the board is on the
            // edge of that kicker's window, the help may have moved it a little across on the way: told, 0.25 m at most)
            float across = Mathf.Abs(a.x - b.x);
            shift = Mathf.Max(shift, across);
            if (a.locked != b.locked || Mathf.Abs(a.z - b.z) > 0.05f || across > (b.most > 0f ? 0.25f : 0.02f)) Fail($"{name}: come onto differently with the assist (taken {b.locked} at z{b.z:0.00} x{b.x:0.00}; without, {a.locked} at z{a.z:0.00} x{a.x:0.00})");
            else same++;
        }
        if (feats.Count == 0) Fail("no ride-on feature to check the lock-on on");
        Debug.Log($"LIPALIGN lock-on: {same} of {feats.Count} ride-on features come onto the same with the assist and without (taken or not, and where along it); the most the board was moved across on the way to one, {shift:0.00} m");
    }

    static (bool locked, float x, float z, float most) Onto(Course.Feature f, bool assist)
    {
        rides++;
        Rider.LipAlign = assist;
        Vector3 dir = f.Dir; Vector3 rt = new Vector3(dir.z, 0f, -dir.x).normalized;
        Vector3 at = f.a - new Vector3(dir.x, 0f, dir.z).normalized * 30f + rt * 1f;
        r.ResetAt(at.x, at.z); body.ResetVisual(); r.Begin();
        r.Heading = Mathf.Atan2(dir.x, dir.z);
        r.Body.linearVelocity = Vector3.ProjectOnPlane(new Vector3(dir.x, 0f, dir.z), Slope.Normal(at.x, at.z)).normalized * 24f;
        terrain.Prewarm(); props.Prewarm(); Physics.SyncTransforms();
        bool locked = false; float most = 0f;
        System.Action<Course.Feature> onLock = g => { if (g.id == f.id) locked = true; };
        r.LockedOnto += onLock;
        try
        {
            for (int n = 0; n < 360 && !locked && !r.Crashed && r.Z < f.a.z + 8f; n++)
            {
                r.Steer = 0f; r.TrickX = 0f; r.TrickY = 0f;
                Step(n);
                most = Mathf.Max(most, r.LipAssist);
            }
        }
        finally { r.LockedOnto -= onLock; }
        return (locked, r.transform.position.x, r.transform.position.z, most);
    }
}
