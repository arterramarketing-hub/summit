using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Summit;
using Progress = Summit.Progress;

/// <summary>
/// (auditbugs) The snowball's and the game's fixes from the read-only audit, each held to:
///  1. a fir planted by a windfall (its stand) is a tree to a snowball, by its height, and knocked down only it goes;
///  2. a windfall knocked down takes its trunk, its wood and its snow, never the firs planted by it;
///  3. the snowball's end-screen rows add up to the score with SHIELDS FULL's points in it (the finish line's: SnowballTest);
///  4. through the finish, the ball rolling on meets nothing, grows no more and never bursts bogged down;
///  5. the avalanche on a snowball: a burst, nothing billed, no fall counted, and the slip adds up;
///  6. the piste kit knows no more snow guns and hydrants than are standing (a new mountain, the stretches streamed);
///  7. the closet's snowball mesh is made once, however often the rider is copied;
///  8. a person hit pays only when someone goes down;
///  9. a log is not a rail: not for the missions, and the ball meeting one does not ring as a rail or a box;
/// 10. the ball finds what it meets in a crowd of colliders (more than its first look had room for);
/// 11. the snowball's feel is the rider's own copy: the ride's shared numbers are never changed;
/// 12. the old single best is the best on anything and no ride's; a save split before keeps what it has.
/// (13, a course cycle rebuilt mid-run bringing back a rail the ball knocked down: not real, see the report.)
/// Lines start AUDITBUGS; the last is "AUDITBUGS done: N checks, M failure(s)". Exits 1 on any failure.
/// Batch: -batchmode -nographics -quit -projectPath . -executeMethod AuditBugsTest.Run
/// </summary>
public static class AuditBugsTest
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 120f;
    static int checks, fails;
    static SummitGame game => SnowballTest.game;
    static Rider r => SnowballTest.r;
    static readonly Collider[] buf = new Collider[4096];
    static readonly List<Obstacle> obs = new List<Obstacle>();
    static readonly List<GameObject> made = new List<GameObject>();

    static void Check(string what, bool ok, string got = "")
    {
        checks++; if (!ok) fails++;
        Debug.Log($"AUDITBUGS {(ok ? "PASS" : "FAIL")} {what} {got}");
    }

    public static void Run()
    {
        try
        {
            SnowballTest.Boot();
            var feel = Rides.Of(RideKind.Snowball);
            float turn0 = feel.TurnResponse, grip0 = feel.Grip, top0 = feel.TopSpeed, air0 = feel.AirControl;
            Migration();
            int seed = StandSeed();
            SnowballTest.StartRun(seed, false, false);
            Feel(turn0, grip0, top0, air0);
            Stand();
            Person();
            Crowd();
            Logs(seed);
            Shields(seed);
            Avalanche(seed);
            Finish(seed);
            Piste();
            Closet();
        }
        catch (System.Exception e) { Debug.LogError("AUDITBUGS exception " + e); fails++; }
        foreach (var g in made) if (g != null) Object.DestroyImmediate(g);
        Debug.Log($"AUDITBUGS done: {checks} checks, {fails} failure(s)");
        RiderInput.TestDrive = false; RiderInput.TestFingers = 0; MountainRiders.TestWant = -1;
        Progress.PickRide(RideKind.Snowboard);
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    // ---------------------------------------------------------------- helpers

    static Vector3 BallStep(Vector3 p, Vector3 v) => (Vector3)typeof(Rider).GetMethod("BallStep", NP).Invoke(r, new object[] { Dt, p, v });

    /// <summary>A new ball of this size, nothing met yet (and nothing put aside from the last look).</summary>
    static void NewBall(float d)
    {
        typeof(Rider).GetMethod("BallReset", NP).Invoke(r, null);
        r.SetBall(d);
    }

    static float Reach(float d) => Mathf.Max(0.5f * d * 0.94f, Rider.R);

    /// <summary>The obstacles (not roofs) the ball's look from p, going v, would find.</summary>
    static void Look(Vector3 p, Vector3 v, float d, List<Collider> into)
    {
        into.Clear();
        Vector3 c = p + Vector3.up * (0.5f * d - Rider.R);
        int n = Physics.OverlapCapsuleNonAlloc(c, c + v * Dt, Reach(d), buf, Rider.BallMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) { var ob = buf[i].GetComponentInParent<Obstacle>(); if (ob != null && !ob.roof) into.Add(buf[i]); }
    }

    static bool AllOn(List<Collider> cs) { foreach (var c in cs) if (c == null || !c.enabled) return false; return true; }
    static bool AllOff(List<Collider> cs) { foreach (var c in cs) if (c != null && c.enabled) return false; return true; }
    static bool AllShown(List<Renderer> rs) { foreach (var x in rs) if (x == null || !x.enabled) return false; return true; }
    static bool AllHidden(List<Renderer> rs) { foreach (var x in rs) if (x != null && x.enabled) return false; return true; }

    static int RowSum(out string rows, out int score)
    {
        int sum = 0; rows = "";
        foreach (var row in game.BallRows) { sum += row.points; rows += $" [{row.name}: {row.points}]"; }
        score = (int)typeof(SummitGame).GetProperty("Score", NP).GetValue(game);
        return sum;
    }

    static int RowOf(string name) { foreach (var row in game.BallRows) if (row.name == name) return row.points; return 0; }

    // ---------------------------------------------------------------- 12: the old best

    static void Migration()
    {
        foreach (var k in TopScores.Keys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetInt(TopScores.OverallKey, 4321);
        TopScores.Forget();
        bool none = true;
        for (int i = 0; i < TopScores.Count; i++) none &= TopScores.Best(i) == 0;
        Check("12 BEST a save from before: the old best is the best on anything, and no ride's (not the snowboard's)", none && TopScores.Overall == 4321 && PlayerPrefs.GetInt(TopScores.SplitKey, 0) == 1,
              $"board {TopScores.Best(0)}, overall {TopScores.Overall}");
        foreach (var k in TopScores.Keys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetInt(TopScores.OverallKey, 4321); PlayerPrefs.SetInt(TopScores.SplitKey, 1); PlayerPrefs.SetInt(TopScores.Key(0), 4321);
        TopScores.Forget();
        Check("12 BEST a save split before (the old best given to the snowboard then): left as it is", TopScores.Best(0) == 4321 && TopScores.Overall == 4321, $"board {TopScores.Best(0)}");
        foreach (var k in TopScores.Keys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.DeleteKey(TopScores.OverallKey);
        TopScores.Forget();
    }

    // ---------------------------------------------------------------- 11: the feel

    static void Feel(float turn0, float grip0, float top0, float air0)
    {
        var shared = Rides.Of(RideKind.Snowball);
        r.SetBall(0.5f); typeof(Rider).GetMethod("BallFeel", NP).Invoke(r, null);
        float small = r.Feel.TurnResponse;
        r.SetBall(5.5f); typeof(Rider).GetMethod("BallFeel", NP).Invoke(r, null);
        float big = r.Feel.TurnResponse;
        Check("11 FEEL the snowball's feel is the rider's own copy, and its size changes it", r.Snowball && !ReferenceEquals(r.Feel, shared) && big < small - 0.1f, $"turn {small:0.00} small, {big:0.00} big");
        Check("11 FEEL the ride's shared numbers are as they were after a big ball", shared.TurnResponse == turn0 && shared.Grip == grip0 && shared.TopSpeed == top0 && shared.AirControl == air0,
              $"turn {shared.TurnResponse} (was {turn0}), grip {shared.Grip} (was {grip0})");
        NewBall(Snowballs.StartDiameter);
    }

    // ---------------------------------------------------------------- 1, 2, 4: a windfall's stand

    static readonly List<Obstacle> stands = new List<Obstacle>();
    static Obstacle windfall;

    /// <summary>A mountain with a windfall that has a stand of its own planted by it (and that windfall's cycle built).</summary>
    static int StandSeed()
    {
        var seeds = new List<int> { 1000, 1077, 1154, 1231, 1308, 2131, 1777 };
        for (int i = 0; i < 17; i++) seeds.Add(3001 + i * 613);
        foreach (int seed in seeds)
        {
            SnowballTest.Mountain(seed);
            _ = LiftLine.Lifts;
            foreach (var L in Windfall.Live)
            {
                if (Windfall.StandOf(L).Count == 0) continue;
                // (its cycle, built now: the course's dressing looks from a stand-in by it)
                var dress = Object.FindFirstObjectByType<CourseDressing>();
                var was = dress.target;
                var at = new GameObject("AuditBugsLook"); made.Add(at);
                at.transform.position = L.a;
                dress.target = at.transform; dress.Prewarm(); dress.target = was;
                Physics.SyncTransforms();
                stands.Clear(); windfall = null;
                foreach (var ob in Object.FindObjectsByType<Obstacle>(FindObjectsSortMode.InstanceID))
                    if (ob.standHeight > 0f && Vector3.Distance(ob.transform.position, L.a) < 80f) stands.Add(ob);
                if (stands.Count > 0) windfall = stands[0].transform.parent != null ? stands[0].transform.parent.GetComponent<Obstacle>() : null;
                if (stands.Count > 0 && windfall != null)
                {
                    Debug.Log($"AUDITBUGS seed {seed}: windfall {windfall.name} at z {L.a.z:0} with a stand of {stands.Count} ({Windfall.StandOf(L).Count} planned)");
                    return seed;
                }
            }
        }
        Check("1 STAND a mountain with a windfall's planted stand, built", false, "none found");
        return 1000;
    }

    static void Stand()
    {
        if (windfall == null) return;
        // 1: each planted fir is a tree by its height, with its fir under its own trunk
        bool kinds = true, own = true; string got = "";
        foreach (var st in stands)
        {
            var col = st.GetComponent<Collider>();
            bool k = r.BallKindFor(col, out var kind);
            var want = Snowballs.TreeKind(st.standHeight);
            kinds &= k && kind == want && kind != BallHit.Solid;
            own &= st.GetComponentsInChildren<Renderer>().Length > 0;
            got += $" [{st.standHeight:0.0} m: {kind}]";
        }
        Check("1 STAND each fir planted by a windfall is a tree to the ball, by its height", kinds, got);
        Check("1 STAND each planted fir is drawn under its own trunk", own);

        var rootCols = new List<Collider>(); windfall.OwnColliders(rootCols);
        var rootRends = new List<Renderer>(); windfall.OwnRenderers(rootRends);
        bool parts = rootCols.Count > 0 && rootRends.Count >= 2;
        foreach (var x in rootRends) parts &= x.name == "WindfallWood" || x.name == "WindfallSnow";
        foreach (var c in rootCols) parts &= c.name == "WindfallTrunk" || c.name == "WindfallSnag";
        Check("2 WINDFALL its own parts are its trunk's solids, its wood and its snow (not the stand's)", parts, $"{rootCols.Count} solids, {rootRends.Count} renderers");

        // 1: the ball rolled into one fir of the stand, beside nothing else: that one goes down, alone
        var sorted = new List<Obstacle>(stands); sorted.Sort((a, b) => a.standHeight.CompareTo(b.standHeight));
        var near = new List<Collider>();
        Obstacle hit = null; Vector3 p = default, v = default; float d = 0f;
        foreach (var st in sorted)
        {
            var kind = Snowballs.TreeKind(st.standHeight);
            d = Mathf.Max(Snowballs.Of(kind).min + 0.2f, 1.6f);
            var col = st.GetComponent<Collider>();
            Vector3 axis = col.bounds.center;
            for (int i = 0; i < 16 && hit == null; i++)
            {
                float a = i * Mathf.PI / 8f;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float dist = 0.38f + Reach(d) - 0.12f;
                float x = axis.x + dir.x * dist, z = axis.z + dir.z * dist;
                p = new Vector3(x, Slope.DrawnHeight(x, z) + Rider.R, z); v = -dir * 8f;
                Look(p, v, d, near);
                if (near.Count == 1 && near[0] == col) hit = st;
            }
            if (hit != null) break;
        }
        if (hit == null) { Check("1 STAND a fir of the stand the ball can be rolled into alone", false); return; }
        var hitCol = hit.GetComponent<Collider>();
        var hitRends = new List<Renderer>(hit.GetComponentsInChildren<Renderer>());
        var otherCols = new List<Collider>(); var otherRends = new List<Renderer>();
        foreach (var st in stands) if (st != hit) { otherCols.Add(st.GetComponent<Collider>()); otherRends.AddRange(st.GetComponentsInChildren<Renderer>()); }

        // 4 first: with the run over, the ball meets it and nothing happens
        NewBall(d);
        r.BallRunOver = true;
        int broke0 = r.BallBroken;
        float d0 = r.BallDiameter;
        BallStep(p, v);
        Check("4 OVER with the run over, the ball meets nothing (the fir stands) and grows no more", hitCol.enabled && r.BallBroken == broke0 && Mathf.Abs(r.BallDiameter - d0) < 1e-5f, $"broke {r.BallBroken - broke0}, grew {r.BallDiameter - d0:0.0000} m");

        NewBall(d);
        broke0 = r.BallBroken;
        BallStep(p, v);
        Check($"1 STAND rolled into a {hit.standHeight:0.0} m fir of the stand with a {d:0.0} m ball: it goes down", !hitCol.enabled && AllHidden(hitRends) && r.BallBroken == broke0 + 1,
              $"solid {(hitCol.enabled ? "on" : "off")}, {hitRends.Count} renderer(s), broke {r.BallBroken - broke0}");
        Check("1 STAND only that fir: the windfall and the rest of its stand stand", AllOn(rootCols) && AllShown(rootRends) && AllOn(otherCols) && AllShown(otherRends));

        // 2: the windfall itself knocked down: its trunk, wood and snow, not its stand
        game.Wreck.RestoreAll();
        typeof(Rider).GetMethod("BallKnock", NP).Invoke(r, new object[] { windfall, BallHit.Log, windfall.transform.position, Vector3.forward * 10f });
        var standCols = new List<Collider>(); var standRends = new List<Renderer>();
        foreach (var st in stands) { standCols.Add(st.GetComponent<Collider>()); standRends.AddRange(st.GetComponentsInChildren<Renderer>()); }
        Check("2 WINDFALL knocked down: its trunk's solids off, its wood and snow hidden", AllOff(rootCols) && AllHidden(rootRends), game.Wreck.LastNote);
        Check("2 WINDFALL knocked down: every fir planted by it still stands, solid and drawn", AllOn(standCols) && AllShown(standRends));
        game.Wreck.RestoreAll();
        Check("2 WINDFALL a new run: all of it back", AllOn(rootCols) && AllShown(rootRends) && AllOn(standCols) && AllShown(standRends));
        NewBall(Snowballs.StartDiameter);
    }

    // ---------------------------------------------------------------- 8: a person hit

    class FakePerson : IPersonHit
    {
        public bool falls; public int asked;
        public Vector3 VelocityOf(Collider c) => Vector3.zero;
        public int IdOf(Collider c) => c.GetInstanceID();
        public bool Knock(Collider c, Vector3 throwVelocity, Vector3 at) { asked++; return falls; }
    }

    /// <summary>High over the mountain, out of everything's way: a thing of its own made in front of the ball.</summary>
    static Vector3 Sky => new Vector3(Slope.Centre(900f), 900f, 900f);

    static GameObject Someone(Vector3 at, IPersonHit who, string label)
    {
        var g = new GameObject("AuditBugs" + label); made.Add(g);
        g.transform.position = at;
        var ob = g.AddComponent<Obstacle>(); ob.label = label; ob.person = who;
        var cc = g.AddComponent<CapsuleCollider>(); cc.radius = 0.3f; cc.height = 1.8f;
        Physics.SyncTransforms();
        return g;
    }

    static void Person()
    {
        float d = 1.6f;
        Vector3 p = Sky, v = Vector3.forward * 8f, c = p + Vector3.up * (0.5f * d - Rider.R);
        foreach (bool falls in new[] { false, true })
        {
            NewBall(d);
            var who = new FakePerson { falls = falls };
            var g = Someone(c + Vector3.forward * (Reach(d) + 0.25f), who, "Person");
            int people = r.PeopleHit, broke = r.BallBroken, paid = 0;
            System.Action<BallHit, Vector3, bool, float, int> onHit = (kind, at, b, share, pts) => { if (kind == BallHit.Person) paid += pts + 1; };
            r.BallStruck += onHit;
            BallStep(p, v);
            r.BallStruck -= onHit;
            Object.DestroyImmediate(g); Physics.SyncTransforms();
            if (falls) Check("8 PERSON someone who goes down: paid for", who.asked == 1 && r.PeopleHit == people + 1 && r.BallBroken == broke + 1 && paid > 0, $"asked {who.asked}, people {r.PeopleHit - people}, paid {paid}");
            else Check("8 PERSON nobody went down (camp staff, already down, no body to throw): nothing paid, nothing counted", who.asked == 1 && r.PeopleHit == people && r.BallBroken == broke && paid == 0, $"asked {who.asked}, people {r.PeopleHit - people}, paid {paid}");
        }
        NewBall(Snowballs.StartDiameter);
    }

    // ---------------------------------------------------------------- 10: a crowd of colliders

    static void Crowd()
    {
        float d = 3f;
        Vector3 p = Sky + Vector3.right * 40f, v = Vector3.forward * 8f, c = p + Vector3.up * (0.5f * d - Rider.R);
        var holder = new GameObject("AuditBugsCrowd"); made.Add(holder);
        holder.transform.position = c;
        var rng = new System.Random(5);
        // (a hundred and fifty solids of nothing a ball meets, and as many of the crevasses' ice, all in its reach)
        for (int i = 0; i < 300; i++)
        {
            var b = new GameObject("Junk" + i) { layer = i % 2 == 0 ? 0 : CourseDressing.IceLayer };
            b.transform.SetParent(holder.transform, false);
            b.transform.localPosition = new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);
            b.AddComponent<BoxCollider>().size = Vector3.one * 0.1f;
        }
        var hyd = Someone(c + Vector3.forward * 1.2f, null, "Hydrant");
        var hydCol = hyd.GetComponent<Collider>();
        NewBall(d);
        int broke = r.BallBroken;
        BallStep(p, v);
        Check("10 CROWD among 300 other solids the ball still finds the hydrant in its way, and knocks it down", !hydCol.enabled && r.BallBroken == broke + 1, $"broke {r.BallBroken - broke}");
        Object.DestroyImmediate(holder); Object.DestroyImmediate(hyd); Physics.SyncTransforms();
        NewBall(Snowballs.StartDiameter);
    }

    // ---------------------------------------------------------------- 9: logs

    static bool FindFeature(Course.Kind kind, out Course.Feature found)
    {
        var list = new List<Course.Feature>();
        for (float z = Course.First; z < Slope.FinishZ; z += 30f)
        {
            Course.FeaturesNear(z, list);
            foreach (var f in list)
            {
                if (f.kind != kind || Windfall.Is(f.id) || f.id >= Roofs.IdBase || f.Length < 1f) continue;
                Vector3 on = Course.FeaturePoint(f, 0.5f);
                if (Course.At(on.z) == Course.Section.Park || Course.At(on.z + 10f) == Course.Section.Park || Lines.JibNear(on.z)) { found = f; return true; }
            }
        }
        found = default; return false;
    }

    static void Logs(int seed)
    {
        // the missions: a log is neither a rail nor a box
        var kept = new List<Missions.Mission>(Missions.Today);
        Missions.Today.Clear();
        var rails = new Missions.Mission { kind = Missions.Kind.Rails, target = 99, title = "rails" };
        var boxes = new Missions.Mission { kind = Missions.Kind.Boxes, target = 99, title = "boxes" };
        Missions.Today.Add(rails); Missions.Today.Add(boxes);
        r.GrindStart?.Invoke(new Course.Feature { kind = Course.Kind.Log });
        bool logNone = rails.progress == 0f && boxes.progress == 0f;
        r.GrindStart?.Invoke(new Course.Feature { kind = Course.Kind.Rail });
        r.GrindStart?.Invoke(new Course.Feature { kind = Course.Kind.Box });
        Missions.Today.Clear(); Missions.Today.AddRange(kept);
        Check("9 MISSIONS a log slid counts as no rail and no box; a rail and a box count as theirs", logNone && rails.progress == 1f && boxes.progress == 1f, $"rails {rails.progress}, boxes {boxes.progress}");

        // the ball meeting a line's log: met (knocked down or too small for it), but not rung as a rail or a box
        foreach (var kind in new[] { Course.Kind.Log, Course.Kind.Rail })
        {
            if (!FindFeature(kind, out var f)) { Check($"9 LOGS a {kind} to roll into", false, "none found"); continue; }
            SnowballTest.StartRun(seed, false, false);   // (a ball that is up: the last may have burst on what it met)
            float d = 1.4f;   // (too small for either: knocked off it, once)
            NewBall(d);
            Vector3 on = Course.FeaturePoint(f, 0.5f);
            Vector3 p = on - Vector3.up * (0.5f * d - Rider.R);
            int rung = 0;
            System.Action<Course.Feature> onGrind = _ => rung++;
            r.GrindStart += onGrind;
            BallStep(p, f.Dir * 8f);
            r.GrindStart -= onGrind;
            var bonked = (HashSet<int>)typeof(Rider).GetField("ballBonked", NP).GetValue(r);
            var seenNear = new List<Collider>(); Look(p, f.Dir * 8f, d, seenNear);
            string what = ""; foreach (var x in seenNear) what += $" [{x.name}:{x.GetComponentInParent<Obstacle>().label}]";
            Debug.Log($"AUDITBUGS {kind} {f.id} at {on} ({Course.At(on.z)}), ball {d:0.0} m, near:{what}");
            bool met = r.BallWrecked(f.id) || bonked.Contains(f.id);
            if (kind == Course.Kind.Log) Check("9 LOGS the ball meets a line's log: no rail's or box's grind raised", met && rung == 0, $"met {met}, raised {rung}");
            else Check("9 LOGS the ball meets a rail: it counts as that rail (raised once)", met && rung == 1, $"met {met}, raised {rung}");
        }
        NewBall(Snowballs.StartDiameter);
    }

    // ---------------------------------------------------------------- 3: shields full

    static void Shields(int seed)
    {
        SnowballTest.StartRun(seed, false, false);
        for (int i = 0; i < Rider.MaxShields; i++) r.AddShield();
        typeof(SummitGame).GetMethod("OnPickup", NP).Invoke(game, new object[] { PowerUps.Kind.Shield });
        typeof(SummitGame).GetMethod("ToEnd", NP).Invoke(game, new object[] { "WIPED OUT", false, false });
        int sum = RowSum(out string rows, out int score);
        Check("3 SHIELDS full, one more picked up: its 250 its own row, and the rows add up to the score", RowOf("Shields") == 250 && sum == score, $"{sum} / {score}:{rows}");
    }

    // ---------------------------------------------------------------- 5: the avalanche on a snowball

    static void Avalanche(int seed)
    {
        SnowballTest.StartRun(seed, false, false);
        for (int n = 0; n < 240; n++) SnowballTest.Step(n);   // (a little way down: something on the slip)
        game.Wreck.RestoreAll();
        var fallsF = typeof(SummitGame).GetField("falls", NP | BindingFlags.Public);
        int falls0 = (int)fallsF.GetValue(game);
        r.DoCrash(Summit.Avalanche.Cause);
        Check("5 AVALANCHE on a snowball: it bursts (its lumps thrown), no fall counted, nothing on a bill", r.Crashed && game.Wreck.Live > 0 && (int)fallsF.GetValue(game) == falls0 && !game.Bill.Open,
              $"lumps {game.Wreck.Live}, falls {(int)fallsF.GetValue(game) - falls0}, bill open {game.Bill.Open}");
        typeof(SummitGame).GetMethod("ToEnd", NP).Invoke(game, new object[] { "WIPED OUT", true, false });
        int sum = RowSum(out string rows, out int score);
        Check("5 AVALANCHE buried: the snowball's own slip, adding up, and no receipt", sum == score && score > 0 && !game.Bill.Open && game.BallRows.Count > 0, $"{sum} / {score}:{rows}");
    }

    // ---------------------------------------------------------------- 3, 4: through the finish

    static void Finish(int seed)
    {
        SnowballTest.StartRun(seed, false, false);
        float z = Slope.FinishZ + 40f;
        r.ResetAt(Slope.Centre(z), z);
        r.Begin();
        bool through = (bool)typeof(SummitGame).GetMethod("FinishStep", NP).Invoke(game, null);
        int sum = RowSum(out string rows, out int score);
        Check("3 FINISH through the game's own finish: the finish line's points a row of their own, and the rows add up", through && RowOf("Finish line") == SummitGame.FinishLinePoints && sum == score, $"{sum} / {score}:{rows}");
        // 4: rolling on behind the end screen, held still for longer than bogs a ball down
        int bursts = r.BallBursts, broke = r.BallBroken, blocked = r.BallBlocked; float d = r.BallDiameter, biggest = r.BallBiggest;
        r.input = null; r.Steer = 0f;
        for (int n = 0; n < (int)((Rider.StillFor + 2.5f) / Dt); n++)
        {
            if (n % 60 == 0) r.Body.linearVelocity = Vector3.zero;   // (stopped, and kept stopped)
            SnowballTest.Step(n);
        }
        Check("4 OVER rolling on after the finish: no burst bogged down, nothing met, no growth", r.BallRunOver && !r.Crashed && r.BallBursts == bursts && r.BallBroken == broke && r.BallBlocked == blocked && Mathf.Abs(r.BallDiameter - d) < 1e-5f,
              $"bursts {r.BallBursts - bursts}, crashed {r.Crashed}, broke {r.BallBroken - broke}, grew {r.BallDiameter - d:0.0000} m");
        // and a new run clears it
        SnowballTest.StartRun(seed, false, false);
        Check("4 OVER a new run: the ball is live again", !r.BallRunOver);
    }

    // ---------------------------------------------------------------- 6: the piste kit's solids

    static int Standing(PisteKit pk)
    {
        int n = 0;
        foreach (var ob in pk.GetComponentsInChildren<Obstacle>(true)) if (ob.label == "Snow Gun" || ob.label == "Hydrant") n++;
        return n;
    }

    static void Piste()
    {
        var pk = Object.FindFirstObjectByType<PisteKit>();
        if (pk == null) { Check("6 PISTE a piste kit", false); return; }
        int most = 0; string got = "";
        bool same = true;
        foreach (int seed in new[] { 1077, 1154 })
        {
            SnowballTest.StartRun(seed, true, false);
            for (float z = Course.First; z < Slope.FinishZ; z += 400f)
            {
                r.ResetAt(Slope.Centre(z), z);
                pk.Prewarm();
                int known = PisteKit.SolidsKnown, standing = Standing(pk);
                most = Mathf.Max(most, standing);
                same &= known == standing;
                if (known != standing) got += $" [seed {seed} z {z:0}: knows {known}, {standing} standing]";
            }
        }
        Check("6 PISTE the snow guns and hydrants known are only those standing (stretches streamed, new mountains)", same && most > 0, $"most standing at once {most}{got}");
        // and one is still knocked down and put back by it
        GameObject gun = null;
        foreach (var ob in pk.GetComponentsInChildren<Obstacle>()) if (ob.label == "Snow Gun" || ob.label == "Hydrant") { gun = ob.gameObject; break; }
        bool knock = gun != null && PisteKit.Knock(gun, true) && PisteKit.Knock(gun, false);
        Check("6 PISTE a snow gun or hydrant is still known to knock down and put back", knock);
    }

    // ---------------------------------------------------------------- 7: the closet's snowball

    static int Lumps() { int n = 0; foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>()) if (m.name == "SnowLump") n++; return n; }

    static void Closet()
    {
        var stage = Object.FindFirstObjectByType<ClosetStage>(FindObjectsInactive.Include);
        if (stage == null) { Check("7 CLOSET a studio", false); return; }
        stage.Show(RideKind.Snowball);
        var gear = (Transform[])typeof(ClosetStage).GetField("gear", NP).GetValue(stage);
        bool ball = gear != null && gear.Length > (int)RideKind.Snowball && gear[(int)RideKind.Snowball] != null;
        int before = Lumps();
        for (int i = 0; i < 6; i++) stage.Recopy();
        stage.Hide(); stage.Show(RideKind.Snowball); stage.Hide();
        int after = Lumps();
        Check("7 CLOSET the snowball's mesh is made once, however often the rider is copied", ball && after == before, $"snowball shown {ball}, lumps {before} then {after}");
    }
}
