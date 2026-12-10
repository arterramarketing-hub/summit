using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Summit;
using Progress = Summit.Progress;

/// <summary>
/// (snowball) The snowball, ridden: whole runs down seeded mountains on three scripted lines, as the game plays them
/// (the rider's own step, the ball's look for what it meets, the mountain's people, the combo, the end screen):
///  - clean: down the piste round everything in the way, to finish with as big a ball as it can;
///  - wrecking: at whatever is ahead that a ball its size can knock down, all the way;
///  - mixed: clean until the ball is big, then wrecking.
/// (snowlook) And what sticks in the ball (never more than its cap, none of it solid, gone at a burst and on a new run,
/// and a run the same with it and without), and its sounds (the rolling loop on the snow and silent in the air, deeper
/// the bigger the ball, and not one of its clips a voice).
/// Fails on: a clean run's ball that does not grow, or that finishes under Massive m or over MassiveMost; a hit that neither knocked the
/// thing down nor cost the ball anything; a ball stuck (no way made for StuckFor s while up); a position, speed or
/// size that is not a number, or a speed past any sense; a score that does not come out the same for the same mountain
/// and line; an end screen whose rows do not add up to the score; and a ride's best score that is not saved, not read
/// back, or that shows up under any other ride (the old single best stays the best on anything, given to no ride; a save
/// that gave it to the snowboard before keeps it there). A finished run ends through the game's own finish (FinishStep).
/// Lines start SNOWBALL; the last is "SNOWBALL done: ..." with the ride count, the final diameters, the scores and
/// "N failure(s)". Exits 1 on any failure.
/// Batch: -batchmode -nographics -quit -projectPath . -executeMethod SnowballTest.Run
/// </summary>
public static class SnowballTest
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 120f;
    public const float CamGap = 1.5f, CamFloor = 0.5f, CamJump = 1.2f;   // (snowcam) m: off the ball's skin, over the snow, moved against the ball in one frame
    public const float Massive = 6.3f, MassiveMost = 9f, StuckFor = 12f;   // (snowlook: it was 4 m, while the ball stopped at 6: a clean run now ends between these)
    static int stuckMost;
    public static SummitGame game; public static Rider r; public static RiderBody body; public static SlopeStreamer terrain; public static Forest props; public static MountainRiders mr; public static Camera cam;
    /// <summary>The shot tool's: the camera is its own (the chase camera's), not put behind the rider for the people's sake.</summary>
    public static bool OwnCamera;
    static int fails, checks;
    static readonly Collider[] seen = new Collider[1024];   // (room for everything in reach: cut short, which ones it got would be the physics' choice, not the same twice)
    static readonly List<Course.Feature> feats = new List<Course.Feature>();
    static string freeHit;
    static int tolls;   // (hits, sheddings and bursts so far: the only things that make a ball smaller)
    static readonly List<string> events = new List<string>();

    public enum Line { Clean, Wreck, Mixed }
    public struct Result { public List<string> events; public bool people; public int seed; public Line line; public float final, biggest, time; public int score, wrecked, blocked, kinds, bursts, falls, stuck; public bool finished; public string rows, rank; }

    // ---------------------------------------------------------------- the chase view of the ball (snowcam)

    /// <summary>The phone's frame, upright (the stills' own 590 x 1278).</summary>
    public const float Portrait = 590f / 1278f;
    /// <summary>How much of the screen's width the ball fills (1: all of it) seen from `eye`, and where its top and its
    /// middle are up the screen (0 bottom .. 1 top).</summary>
    public static float BallShare(Vector3 eye, Quaternion rot, float fov, Vector3 c, float rad, out float top, out float mid)
    {
        Vector3 q = Quaternion.Inverse(rot) * (c - eye);
        float tv = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), th = tv * Portrait;
        float a = Mathf.Asin(Mathf.Clamp01(rad / Mathf.Max(1e-3f, new Vector2(q.x, q.z).magnitude))), ph = Mathf.Atan2(q.x, q.z);
        float av = Mathf.Asin(Mathf.Clamp01(rad / Mathf.Max(1e-3f, new Vector2(q.y, q.z).magnitude))), pv = Mathf.Atan2(q.y, q.z);
        top = 0.5f + 0.5f * Mathf.Tan(Mathf.Min(1.5f, pv + av)) / tv; mid = 0.5f + 0.5f * Mathf.Tan(pv) / tv;
        return (Mathf.Tan(Mathf.Min(1.5f, ph + a)) - Mathf.Tan(Mathf.Max(-1.5f, ph - a))) / (2f * th);
    }
    /// <summary>How far down the line of travel past the ball the snow is hidden behind it from `eye` (m; 0: none of it).</summary>
    public static float HiddenAhead(Vector3 eye, Vector3 c, float rad, float heading)
    {
        Vector3 f = new Vector3(Mathf.Sin(heading), 0f, Mathf.Cos(heading));
        float hid = 0f;
        for (float m = rad + 2f; m < 200f; m += 2f)
        {
            Vector3 g = c + f * m; g.y = Slope.Height(g.x, g.z) + 0.5f;
            Vector3 d = g - eye; float len = d.magnitude; d /= len;
            float along = Vector3.Dot(c - eye, d);
            if (along > 0f && along < len && (eye + d * along - c).sqrMagnitude < rad * rad) hid = m; else if (m > hid + 12f) break;
        }
        return hid;
    }

    const int Bins = 20;   // (half a metre of ball each)
    static readonly float[] shareSum = new float[Bins], hidSum = new float[Bins], distSum = new float[Bins], upSum = new float[Bins], fovSum = new float[Bins], topSum = new float[Bins]; static readonly int[] shareN = new int[Bins];
    static ChaseCamera chase; static MethodInfo chaseLate;
    static Vector3 camP, camSteady, camOff, camVel; static Quaternion camR; static float camFov, camNear, camFovWas; static bool camHave;
    struct CamSeen { public float gap, floor, drawn, jump, jumpAtLoss, fovStep, swing; public int frames, inCrown, inSolid; public string solid, jumpWhere; public float sinceToll; }
    static CamSeen seenCam;
    static readonly List<Forest.Tree> camTrees = new List<Forest.Tree>();

    /// <summary>One frame of the game's own chase view (every other step, as the game draws at 60 a second), and what it
    /// shows of the ball. The ride does not see it: the camera is put back where the ride had it.</summary>
    static void CamStep(bool snap)
    {
        if (chase == null) { chase = cam.GetComponent<ChaseCamera>(); chaseLate = typeof(ChaseCamera).GetMethod("LateUpdate", NP); }
        if (chase == null) return;
        var tr = cam.transform; Vector3 p0 = tr.position; Quaternion r0 = tr.rotation; float f0 = cam.fieldOfView, n0 = cam.nearClipPlane;
        if (snap) { chase.Snap(); camHave = false; seenCam = new CamSeen { gap = 99f, floor = 99f, drawn = 99f, sinceToll = 9f }; }
        if (camHave) { tr.SetPositionAndRotation(camP, camR); cam.fieldOfView = camFov; cam.nearClipPlane = camNear; }
        ChaseCamera.TestDt = 2f * Dt;
        chaseLate.Invoke(chase, null);
        ChaseCamera.TestDt = 0f;
        Vector3 offWas = camOff, velWas = camVel; bool had = camHave; camVel = r.Body.linearVelocity;
        camP = tr.position; camR = tr.rotation; camFovWas = had ? camFov : cam.fieldOfView; camFov = cam.fieldOfView; camNear = cam.nearClipPlane; camSteady = chase.Steady; camHave = true;
        camOff = camSteady - r.transform.position;
        tr.SetPositionAndRotation(p0, r0); cam.fieldOfView = f0; cam.nearClipPlane = n0;
        if (!r.Snowball || r.BallDiameter <= 0f) return;
        Vector3 c = r.BallCentre; float rad = r.BallRadius;
        seenCam.frames++;
        if (!r.Crashed)
        {
            seenCam.gap = Mathf.Min(seenCam.gap, Vector3.Distance(camP, c) - rad);
            // (how smoothly it moves, as the rider sees it: the lens against the ball, from one frame to the next)
            if (had)
            {
                // (its distance and its height, which the ball's size sets. Its swing round onto a new line after a bounce
                // is every ride's, and told apart)
                Vector3 dj0 = camOff - offWas, fl0 = new Vector3(offWas.x, 0f, offWas.z).normalized;
                float across = Mathf.Abs(Vector3.Dot(dj0, Vector3.Cross(Vector3.up, fl0)));
                seenCam.swing = Mathf.Max(seenCam.swing, across);
                float j = new Vector2(Vector3.Dot(dj0, fl0), dj0.y).magnitude;
                if (j > seenCam.jump)
                {
                    Vector3 dj = camOff - offWas; Vector3 fl = new Vector3(offWas.x, 0f, offWas.z).normalized;
                    seenCam.jump = j; seenCam.jumpWhere = $"z {r.Z:0}, ball {r.BallDiameter:0.0} m, {(r.Airborne ? "in the air" : "on the snow")}, {seenCam.sinceToll:0.00} s after a loss: {Vector3.Dot(dj, fl):0.00} m back, {dj.y:0.00} m up, {Vector3.Dot(dj, Vector3.Cross(Vector3.up, fl)):0.00} m across; the ball itself {(r.Body.linearVelocity - velWas).magnitude:0.0} m/s different from the frame before";
                }
                if (seenCam.sinceToll < 1.5f) seenCam.jumpAtLoss = Mathf.Max(seenCam.jumpAtLoss, j);
                seenCam.fovStep = Mathf.Max(seenCam.fovStep, Mathf.Abs(camFov - camFovWas));
            }
        }
        seenCam.floor = Mathf.Min(seenCam.floor, camP.y - Slope.Height(camP.x, camP.z));
        seenCam.drawn = Mathf.Min(seenCam.drawn, camP.y - Slope.DrawnHeight(camP.x, camP.z));
        // (in a fir's crown, or in anything solid)
        props.TreesNear(camP, camTrees);
        bool crown = false;
        foreach (var t in camTrees)
        {
            float h = Vector3.Dot(camP - t.at, t.up);
            if (h < 0f || h > t.top) continue;
            Vector3 o = camP - t.at - t.up * h;
            if (new Vector2(o.x, o.z).magnitude < Forest.CrownAt(t, h)) { crown = true; break; }
        }
        camTrees.Clear();
        if (crown) seenCam.inCrown++;
        int ns = Physics.OverlapSphereNonAlloc(camP, 0.2f, seen, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < ns; i++)
        {
            if (seen[i].attachedRigidbody == r.Body || seen[i] is TerrainCollider || seen[i].GetComponentInParent<Obstacle>() == null) continue;
            seenCam.inSolid++; if (seenCam.solid == null) seenCam.solid = $"{seen[i].name} at z {camP.z:0}"; break;
        }
        // what the ball fills of the screen, by its size: riding, on the snow, at a run's pace, in the open
        if (!r.Crashed && !r.Airborne && r.Speed > 14f && chase.Tight < 0.05f && seenCam.sinceToll > 1.5f)
        {
            int b = Mathf.Clamp(Mathf.RoundToInt(r.BallDiameter * 2f), 0, Bins - 1);
            shareSum[b] += BallShare(camP, camR, camFov, c, rad, out float top, out _); topSum[b] += top;
            hidSum[b] += HiddenAhead(camP, c, rad, r.TravelHeading);
            distSum[b] += new Vector2(camP.x - c.x, camP.z - c.z).magnitude; upSum[b] += camP.y - (c.y - rad); fovSum[b] += camFov; shareN[b]++;
        }
    }

    /// <summary>What the ball fills of the screen at each size, over every ride so far.</summary>
    static void CamTable(string tag, bool check)
    {
        string row = ""; float last = -1f; bool rising = true; string dip = "";
        for (int b = 1; b < Bins; b++)
        {
            if (shareN[b] < 60) continue;   // (a second of it at least)
            float sh = shareSum[b] / shareN[b];
            row += $"\nSNOWBALL CAMERA {tag} {b * 0.5f:0.0} m: {sh * 100f:0}% of the width, its top {topSum[b] / shareN[b] * 100f:0}% up the screen, lens {distSum[b] / shareN[b]:0.0} m back and {upSum[b] / shareN[b]:0.0} m over the snow under the ball, {fovSum[b] / shareN[b]:0} deg, the way ahead hidden behind it for {hidSum[b] / shareN[b]:0} m ({shareN[b] / 60f:0} s of riding)";
            if (b > 4 && sh < last) { rising = false; dip += $" {b * 0.5f:0.0} m ({sh * 100f:0.0}% after {last * 100f:0.0}%)"; }
            last = sh;
        }
        Debug.Log($"SNOWBALL CAMERA {tag}: the ball on the screen by its size" + row);
        if (!check) return;
        Check("CAMERA the bigger the ball, the more of the screen it fills (every half metre of it from 2 m, over all the rides; smaller, it is seen as it was, nearer the slower it rolls)", rising && last > 0f, dip);
        float at75 = shareN[15] > 0 ? shareSum[15] / shareN[15] : 0f, at4 = shareN[8] > 0 ? shareSum[8] / shareN[8] : 0f, at1 = shareN[2] > 0 ? shareSum[2] / shareN[2] : 0f;
        Check("CAMERA a 7.5 m ball fills 45 to 55% of the screen's width", shareN[15] >= 60 && at75 >= 0.45f && at75 <= 0.55f, $"{at75 * 100f:0.0}% ({shareN[15] / 60f:0} s of riding), 4 m {at4 * 100f:0.0}%, 1 m {at1 * 100f:0.0}%");
    }

    static void Check(string what, bool ok, string got = "")
    {
        checks++; if (!ok) fails++;
        Debug.Log($"SNOWBALL {(ok ? "PASS" : "FAIL")} {what} {got}");
    }

    public static void Boot()
    {
        game = TestHarness.Boot();
        Physics.simulationMode = SimulationMode.Script;
        r = game.rider; body = game.body; terrain = game.terrain; props = game.props; cam = UnityEngine.Camera.main;
        RiderInput.TestDrive = true; RiderInput.TestFingers = 0;
        r.BallStruck += (kind, at, broke, share, pts) =>
        {
            if (!broke && share <= 0f) freeHit = kind + " at z " + at.z.ToString("0");
            events.Add($"{kind}{(broke ? "" : "(too small)")} z {at.z:0.0} x {at.x:0.0} ball {r.BallDiameter:0.000}");
            tolls++;
        };
        r.BallShed += share => tolls++;
        r.Crash += why => tolls++;
    }

    public static void Mountain(int seed)
    {
        TestBoot.NewMountain(game, seed, terrain, props);
        var dress = Object.FindFirstObjectByType<CourseDressing>();
        if (dress != null) { var tgt = dress.target; dress.target = null; dress.Rebuild(); dress.target = tgt; }
        mr = MountainRiders.Current;
    }

    /// <summary>Each line twice on one mountain, and where the two first differ (quicker than the whole test).</summary>
    public static void Repeat()
    {
        try
        {
            Boot();
            foreach (Line line in new[] { Line.Clean, Line.Wreck, Line.Mixed })
            {
                var first = Ride(1000, line, false); var again = Ride(1000, line, false);
                Check($"REPEAT seed 1000 {line}: the same score and ball", again.score == first.score && Mathf.Abs(again.final - first.final) < 1e-3f, $"{first.score} / {again.score}");
                for (int i = 0; i < Mathf.Max(first.events.Count, again.events.Count); i++)
                {
                    string a = i < first.events.Count ? first.events[i] : "(none)", b = i < again.events.Count ? again.events[i] : "(none)";
                    if (a == b) continue;
                    Debug.Log($"SNOWBALL REPEAT {line}: first differs at hit {i}: [{a}] / [{b}]" + (i > 0 ? $" after [{first.events[i - 1]}]" : ""));
                    break;
                }
            }
        }
        catch (System.Exception e) { Debug.LogError("SNOWBALL exception " + e); fails++; }
        Debug.Log($"SNOWBALL repeat done: {fails} failure(s)");
        RiderInput.TestDrive = false; Progress.PickRide(RideKind.Snowboard);
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    /// <summary>(snowcam) Only the chase view of the ball: a clean line and a wrecking one on one mountain, and what the
    /// ball fills of the screen by its size (quicker than the whole test). SNOWBALL_CAMOLD=1: with the view as it was.</summary>
    public static void CameraOnly()
    {
        try
        {
            Boot();
            bool old = System.Environment.GetEnvironmentVariable("SNOWBALL_CAMOLD") == "1";
            ChaseCamera.BallOwn = !old;
            Ride(1000, Line.Clean, false); Ride(1000, Line.Wreck, true);
            CamTable(old ? "before" : "now", !old);
        }
        catch (System.Exception e) { Debug.LogError("SNOWBALL exception " + e); fails++; }
        ChaseCamera.BallOwn = true;
        Debug.Log($"SNOWBALL camera done: {checks} checks, {fails} failure(s)");
        RiderInput.TestDrive = false; Progress.PickRide(RideKind.Snowboard);
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    public static void Run()
    {
        var results = new List<Result>();
        try
        {
            Boot();
            bool camOld = System.Environment.GetEnvironmentVariable("SNOWBALL_CAMOLD") == "1";   // (the view as it was, for its numbers: told, not checked)
            ChaseCamera.BallOwn = !camOld;
            Scores();
            Rules();
            int[] seeds = { 1000, 1077, 1154 };
            foreach (int seed in seeds)
                foreach (Line line in new[] { Line.Clean, Line.Wreck, Line.Mixed })
                    results.Add(Ride(seed, line, true));
            // the same line on the same mountain gives the same run, twice over. (With nobody else on the mountain: its
            // people are not part of a run. They ride on from one to the next by their own clock and Unity's shared random
            // numbers, and are not the same twice in this tool either, so a run that meets them is not repeated to the point)
            foreach (Line line in new[] { Line.Clean, Line.Wreck, Line.Mixed })
            {
                var first = Ride(seeds[0], line, false); var again = Ride(seeds[0], line, false);
                Check($"REPEAT seed {seeds[0]} {line}: the same score and ball", again.score == first.score && Mathf.Abs(again.final - first.final) < 1e-3f && again.wrecked == first.wrecked,
                      $"{first.score} / {again.score}, {first.final:0.000} / {again.final:0.000} m, wrecked {first.wrecked} / {again.wrecked}");
                for (int i = 0; i < Mathf.Max(first.events.Count, again.events.Count); i++)
                {
                    string a = i < first.events.Count ? first.events[i] : "(none)", b = i < again.events.Count ? again.events[i] : "(none)";
                    if (a == b) continue;
                    Debug.Log($"SNOWBALL REPEAT seed {seeds[0]} {line}: first differs at hit {i}: [{a}] / [{b}]" + (i > 0 ? $" after [{first.events[i - 1]}]" : ""));
                    break;
                }
                results.Add(first); results.Add(again);
            }
            // (snowlook) what is stuck in the ball is only drawn: the same wrecking run with nothing sticking is the same run
            {
                var with = results.FindLast(x => x.seed == seeds[0] && x.line == Line.Wreck && !x.people);
                SnowballStuck.On = false;
                var without = Ride(seeds[0], Line.Wreck, false);
                SnowballStuck.On = true;
                bool same = without.score == with.score && Mathf.Abs(without.final - with.final) < 1e-4f && without.wrecked == with.wrecked && without.events.Count == with.events.Count;
                for (int i = 0; same && i < with.events.Count; i++) same &= with.events[i] == without.events[i];
                Check($"STUCK seed {seeds[0]} Wreck: the run is the same with things sticking in the ball and without (hit for hit)", same && with.stuck > 0 && without.stuck == 0,
                      $"with: {with.score}, {with.final:0.000} m, {with.events.Count} hits, {with.stuck} stuck; without: {without.score}, {without.final:0.000} m, {without.events.Count} hits, {without.stuck} stuck");
            }
            CamTable(camOld ? "before" : "now", !camOld);
            ChaseCamera.BallOwn = true;
            Stuck();
            Sounds();
            MountainRiders.TestWant = -1;
            // the lines against each other (told, not failed: the balance is the designer's to judge)
            foreach (int seed in seeds)
            {
                var c = results.Find(x => x.seed == seed && x.line == Line.Clean && x.people); var w = results.Find(x => x.seed == seed && x.line == Line.Wreck && x.people); var m = results.Find(x => x.seed == seed && x.line == Line.Mixed && x.people);
                Debug.Log($"SNOWBALL BALANCE seed {seed}: clean {c.score:N0} ({c.final:0.0} m), wrecking {w.score:N0} ({w.final:0.0} m, x{w.wrecked}), mixed {m.score:N0} ({m.final:0.0} m, x{m.wrecked}): best {(m.score >= c.score && m.score >= w.score ? "mixed" : c.score >= w.score ? "clean" : "wrecking")}");
            }
            OtherRides();
        }
        catch (System.Exception e) { Debug.LogError("SNOWBALL exception " + e); fails++; }
        string ds = "", ss = "";
        foreach (var x in results) { ds += (ds.Length > 0 ? " " : "") + x.final.ToString("0.00"); ss += (ss.Length > 0 ? " " : "") + x.score; }
        Debug.Log($"SNOWBALL done: {results.Count} rides, final diameters [{ds}] m, scores [{ss}], {checks} checks, {fails} failure(s)");
        RiderInput.TestDrive = false; RiderInput.TestFingers = 0; MountainRiders.TestWant = -1;
        Progress.PickRide(RideKind.Snowboard);
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    // ---------------------------------------------------------------- the rules, as numbers

    static void Rules()
    {
        // the table is consistent: what a ball can knock down never shrinks as it grows, and everything costs or pays
        for (int k = 0; k < Snowballs.Kinds; k++)
        {
            var kind = (BallHit)k; var rule = Snowballs.Of(kind);
            bool mono = true, was = false;
            for (float d = 0.3f; d <= Snowballs.MaxDiameter; d += 0.1f) { bool b = Snowballs.Breaks(kind, d); if (was && !b) mono = false; was = b; }
            Check($"RULE {rule.name}: breaks from {(rule.min < 0f ? "never" : rule.min.ToString("0.0") + " m")}, costs {rule.cost * 100f:0.#}% (too small {Snowballs.Loss(kind, false) * 100f:0.#}%), pays {rule.points} x size",
                  mono && rule.cost > 0f && Snowballs.Loss(kind, false) > 0f && (rule.min < 0f || rule.points > 0));
        }
        Check("RULE the finish bonus grows steeply with the ball", Snowballs.FinishBonus(5f) > 4 * Snowballs.FinishBonus(3f) && Snowballs.FinishBonus(3f) > 3 * Snowballs.FinishBonus(2f),
              $"2 m {Snowballs.FinishBonus(2f)}, 3 m {Snowballs.FinishBonus(3f)}, 4 m {Snowballs.FinishBonus(4f)}, 5 m {Snowballs.FinishBonus(5f)}, 6 m {Snowballs.FinishBonus(6f)}, 7.5 m {Snowballs.FinishBonus(7.5f)}, 9.5 m {Snowballs.FinishBonus(9.5f)}");
        Check("RULE the ball grows to 9 m and more, its sizes pay all the way up, and a big ball flattens what never broke",
              Snowballs.MaxDiameter >= 9f && Snowballs.Milestones[Snowballs.Milestones.Length - 1] >= Snowballs.MaxDiameter - 0.01f && Snowballs.MilestonePoints(9f) > Snowballs.MilestonePoints(6f)
              && Snowballs.Breaks(BallHit.LampPost, 6f) && !Snowballs.Breaks(BallHit.LampPost, 5f) && Snowballs.Breaks(BallHit.WindFence, 4f) && Snowballs.Breaks(BallHit.SkiRack, 3f) && !Snowballs.Breaks(BallHit.Solid, 9.5f),
              $"most {Snowballs.MaxDiameter} m, last milestone {Snowballs.Milestones[Snowballs.Milestones.Length - 1]} m; size factor 1 m {Snowballs.SizeFactor(1f):0.00}, 5 m {Snowballs.SizeFactor(5f):0.00}, 8 m {Snowballs.SizeFactor(8f):0.00}");
        string ranks = "";
        for (int i = 0; i < Snowballs.RankCount; i++) ranks += $" {Snowballs.RankName(i)} {Snowballs.RankFrom(i)}+";
        Debug.Log("SNOWBALL RANKS" + ranks);
    }

    // ---------------------------------------------------------------- each ride's own best

    static void Scores()
    {
        // (the keys are pinned by TestPrefs: a fresh player's, and the player's own put back when the run ends)
        foreach (var k in TopScores.Keys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.DeleteKey(TopScores.OverallKey);
        TopScores.Forget();
        bool none = true;
        for (int i = 0; i < TopScores.Count; i++) none &= TopScores.Best(i) == 0;
        Check("BEST a fresh player has none on any ride", none && TopScores.Overall == 0);
        // the old single best stays the best on anything, and is no ride's
        foreach (var k in TopScores.Keys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetInt(TopScores.OverallKey, 4321);
        TopScores.Forget();
        bool noRide = true;
        for (int i = 0; i < TopScores.Count; i++) noRide &= TopScores.Best(i) == 0;
        Check("BEST the old single best is the best on anything, and no ride's", noRide && TopScores.Overall == 4321 && PlayerPrefs.GetInt(TopScores.SplitKey, 0) == 1, $"board {TopScores.Best(0)}, overall {TopScores.Overall}");
        // a save split before (the old best given to the snowboard then): left as it is
        foreach (var k in TopScores.Keys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetInt(TopScores.OverallKey, 4321); PlayerPrefs.SetInt(TopScores.SplitKey, 1); PlayerPrefs.SetInt(TopScores.Key(0), 4321);
        TopScores.Forget();
        Check("BEST a save split before keeps the snowboard's best as it was", TopScores.Best(0) == 4321 && TopScores.Overall == 4321, $"board {TopScores.Best(0)}, overall {TopScores.Overall}");
        foreach (var k in TopScores.Keys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.DeleteKey(TopScores.OverallKey);
        TopScores.Forget();
        // each ride keeps its own
        for (int i = 0; i < TopScores.Count; i++)
        {
            int score = 5000 + 1000 * i;
            bool rec = TopScores.Submit(i, score);
            bool lower = TopScores.Submit(i, score - 1);
            TopScores.Forget();
            bool own = TopScores.Best(i) == score, others = true;
            for (int j = i + 1; j < TopScores.Count; j++) others &= TopScores.Best(j) == 0;
            for (int j = 1; j < i; j++) others &= TopScores.Best(j) == 5000 + 1000 * j;
            Check($"BEST {TopScores.Name(i)} keeps its own ({TopScores.Key(i)}), read back from what is saved, none of it under another ride", rec && !lower && own && others && PlayerPrefs.GetInt(TopScores.Key(i), -1) == score,
                  $"saved {PlayerPrefs.GetInt(TopScores.Key(i), -1)}");
        }
        Check("BEST the best on anything is still kept under the old key", TopScores.Overall == 5000 + 1000 * (TopScores.Count - 1) && PlayerPrefs.GetInt(TopScores.OverallKey, 0) == TopScores.Overall, $"{TopScores.Overall}");
        foreach (var k in TopScores.Keys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.DeleteKey(TopScores.OverallKey);
        TopScores.Forget();
    }

    // ---------------------------------------------------------------- a run

    static float lookAt, aimShift, targetX; static bool haveTarget, mixedWrecking;

    /// <summary>Is the way from here to (x, z ahead) clear of anything a ball would meet (solid things, signs and fences, rails and boxes)?</summary>
    static bool Clear(Vector3 p, float x, float ahead, float radius)
    {
        var q = new Vector3(x, 0f, p.z + ahead); q.y = Slope.DrawnHeight(q.x, q.z) + radius + 0.2f;
        var from = new Vector3(p.x, Slope.DrawnHeight(p.x, p.z) + radius + 0.2f, p.z);
        for (int i = 1; i <= 5; i++)
        {
            Vector3 s = Vector3.Lerp(from, q, i / 5f);
            if (Course.CrevasseNear(s.x, s.z, 2.5f) || Deadly.Below(s.x, s.z) || Slope.Normal(s.x, s.z).y < 0.7f) return false;
        }
        int n = Physics.OverlapCapsuleNonAlloc(from + (q - from) * 0.12f, q, radius + 1.5f, seen, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var c = seen[i];
            if (c.attachedRigidbody == r.Body) continue;
            if (c.isTrigger) { var bk = c.GetComponent<Breakable>(); if (bk != null && !bk.Down) return false; continue; }
            if (r.RidesOver(c)) continue;
            if (r.BallKindFor(c, out _)) return false;
        }
        Course.FeaturesNear(p.z + ahead * 0.5f, feats);
        foreach (var f in feats)
        {
            if (f.id >= Roofs.IdBase || r.BallWrecked(f.id)) continue;
            if (f.b.z < p.z || f.a.z > p.z + ahead) continue;
            float fx = (f.a.x + f.b.x) * 0.5f, lx = Mathf.Lerp(p.x, x, Mathf.Clamp01(((f.a.z + f.b.z) * 0.5f - p.z) / ahead));
            if (Mathf.Abs(fx - lx) < radius + f.halfWidth + 1.5f) return false;
        }
        return true;
    }

    /// <summary>The nearest thing ahead that this ball would knock down: where it is across the hill.</summary>
    static bool Target(Vector3 p, float d, out float x)
    {
        x = 0f;
        float best = float.MaxValue;
        int n = Physics.OverlapSphereNonAlloc(p + Vector3.forward * 30f, 34f, seen, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var c = seen[i];
            if (c.attachedRigidbody == r.Body) continue;
            if (c.isTrigger) { var bk = c.GetComponent<Breakable>(); if (bk == null || bk.Down) continue; }
            else if (r.RidesOver(c) || !r.BallKindFor(c, out var kind) || !Snowballs.Breaks(kind, d)) continue;
            Vector3 at = c.bounds.center;
            float dz = at.z - p.z, dx = at.x - p.x;
            if (dz < 7f || dz > 55f || Mathf.Abs(dx) > 0.45f * dz + 2f) continue;
            if (Mathf.Abs(at.x - Slope.Centre(at.z)) > Slope.Half(at.z) + 30f) continue;   // (not off into the far trees)
            if (Course.CrevasseNear(at.x, at.z, 4f) || Deadly.Below(at.x, at.z)) continue;
            float cost = dz + 1.5f * Mathf.Abs(dx);
            // (two as near, a sign either side of the line: the one further left, whatever order the physics hands them over in)
            if (cost < best - 1e-3f || (Mathf.Abs(cost - best) <= 1e-3f && at.x < x)) { best = cost; x = at.x; }
        }
        return best < float.MaxValue;
    }

    public static float Steer(Line line, float t, Vector3 p)
    {
        float d = r.BallDiameter, rad = 0.5f * d;
        float ahead = Mathf.Clamp(r.Speed * (1.2f + 0.3f * d), 16f, 95f);   // (a big ball turns late: it looks further on)
        // (mixed: grow first; wreck only while the ball is big enough for the big things, back to growing when it has
        // paid for them, and the last of the run kept for the finish's bonus)
        if (d >= 3.5f) mixedWrecking = true; else if (d < 3f) mixedWrecking = false;
        if (r.Z > Slope.FinishZ * 0.88f) mixedWrecking = false;
        bool wreck = line == Line.Wreck || (line == Line.Mixed && mixedWrecking);
        if (t >= lookAt && !r.Airborne)
        {
            lookAt = t + 0.15f;
            haveTarget = wreck && Target(p, d, out targetX);
            if (!haveTarget)
            {
                float centre = Slope.Centre(p.z + ahead);
                float found = aimShift; bool any = false;
                foreach (float dx in new[] { 0f, 4f, -4f, 8f, -8f, 12f, -12f, 16f, -16f, 20f, -20f })
                    if (Clear(p, centre + dx, ahead, rad)) { found = dx; any = true; break; }
                if (any) aimShift = found;
            }
        }
        float wantX = haveTarget ? targetX : Slope.Centre(p.z + ahead) + aimShift;
        // (all but stopped: hands off, as anyone would, and the ball rolls away down whatever fall line it is on. Held
        // across a rise at a standstill, the finger only keeps it there)
        if (r.Speed < 3f && !r.Airborne) return 0f;
        float want = Mathf.Atan2(wantX - p.x, haveTarget ? Mathf.Max(8f, ahead * 0.6f) : ahead);
        return Mathf.Clamp((want - r.Heading) * 2.4f, -1f, 1f);
    }

    public static void StartRun(int seed, bool newMountain, bool people = true)
    {
        MountainRiders.TestWant = people ? -1 : 0;
        Random.InitState(seed * 31 + 7);   // (the mountain's people and animals are placed by Unity's shared random numbers: the same for the same run)
        if (newMountain) Mountain(seed);
        // (the people on the mountain are not part of a run: they ride on from one to the next by their own clock. Here
        // they are placed afresh for each ride, from the same numbers, so the same ride meets the same people)
        if (mr != null)
        {
            foreach (var (f, v) in new (string, object)[] { ("placedAll", false), ("clock", 0f), ("frame", 0), ("want", 0) })
            {
                var fi = typeof(MountainRiders).GetField(f, NP);
                if (fi != null) fi.SetValue(mr, v); else Debug.Log("SNOWBALL note: MountainRiders has no field " + f);
            }
        }
        Progress.PickRide(RideKind.Snowball);
        r.Tube = false; body.SetTube(false);
        typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
        terrain.Prewarm(); props.Prewarm();
        typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
        r.input = null;
        lookAt = 0f; aimShift = 0f; haveTarget = false; mixedWrecking = false; freeHit = null;
        Random.InitState(seed * 131 + 5);   // (and from here on: whatever setting the run up drew, the ride itself starts from the same numbers)
    }

    public static void Step(int n)
    {
        TestHarness.Step(r, body, Dt);
        mr?.PhysicsStep(); LiftEnds.Instance?.PhysicsStep();
        game.TestPoints(Dt);
        if (n % 24 == 0) { terrain.Prewarm(); props.Prewarm(); }
        if (n % 2 == 0) { body.Apply(2f * Dt); game.Wreck?.Step(2f * Dt); }
        if (n % 4 == 0 && mr != null && cam != null)
        {
            var p = r.transform.position;
            if (!OwnCamera) cam.transform.SetPositionAndRotation(p + new Vector3(0f, 3f, -7f), Quaternion.LookRotation(new Vector3(0f, -2.5f, 7f)));
            mr.Step(4f * Dt, cam);
        }
    }

    static Result Ride(int seed, Line line, bool people)
    {
        StartRun(seed, true, people);
        events.Clear();
        var res = new Result { seed = seed, line = line, people = people };
        Check($"STUCK seed {seed} {line}: a new run's ball has nothing in it", body.BallStuck.Count == 0 && body.BallStuck.Stuck == 0 && body.BallDirt == 0f, $"{body.BallStuck.Count} in it, dirt {body.BallDirt:0.00}");
        stuckMost = 0; int voicesWas = SoundMix.RiderVoices;
        Check($"START seed {seed} {line}: a snowball, about knee-high", r.Snowball && body.IsSnowball && Mathf.Abs(r.BallDiameter - Snowballs.StartDiameter) < 0.01f, $"{r.BallDiameter:0.00} m");
        float t = 0f, lastZ = r.Z, stuckT = 0f, downFor = 0f, d25 = 0f, d50 = 0f, d75 = 0f, fastest = 0f, rolled = 0f, turned = 0f;
        bool bad = false, stuck = false; int n = 0, falls = 0;
        System.Action<string> onCrash = why => falls++;
        r.Crash += onCrash;
        Vector3 lastP = r.Body.position; Quaternion lastRot = body.BallTurn;
        float dWas = r.BallDiameter, shrankBy = 0f, grewOnSnow = 0f; int tollsWas = tolls; bool downWas = false;
        CamStep(true); int camTolls = tolls;
        for (; t < 600f; t += Dt, n++)
        {
            Vector3 p = r.Body.position, v = r.Body.linearVelocity;
            float d = r.BallDiameter;
            if (float.IsNaN(p.x + p.y + p.z + v.x + v.y + v.z + d) || float.IsInfinity(p.sqrMagnitude + v.sqrMagnitude) || v.magnitude > 120f || d > Snowballs.MaxDiameter + 0.01f || Mathf.Abs(p.x) > 5000f) { bad = true; break; }
            fastest = Mathf.Max(fastest, v.magnitude);
            r.Steer = r.Crashed ? 0f : Steer(line, t, p);
            if (r.Crashed && r.CanGetUp) r.RequestUp = true;
            downFor = r.Crashed ? downFor + Dt : 0f;
            if (r.Crashed && r.StayDown) break;
            if (downFor > 6f) { stuck = true; break; }
            // (way made: 4 m further down the hill at least every StuckFor s while it is up)
            if (r.Z > lastZ + 4f) { lastZ = r.Z; stuckT = 0f; } else if (!r.Crashed) stuckT += Dt;
            if (stuckT > StuckFor) { stuck = true; break; }
            float along = r.Z / Slope.FinishZ;
            if (d25 == 0f && along >= 0.25f) d25 = d; if (d50 == 0f && along >= 0.5f) d50 = d; if (d75 == 0f && along >= 0.75f) d75 = d;
            Step(n);
            // (it only ever gets smaller by a hit, a hard landing's shedding or a burst; rolling on snow it gets bigger)
            {
                float dn = r.BallDiameter;
                if (dn < dWas - 1e-5f && tolls == tollsWas && !r.Crashed && !downWas) shrankBy = Mathf.Max(shrankBy, dWas - dn);   // (up again after a fall, it is a new small ball)
                if (dn > dWas) grewOnSnow += dn - dWas;
                dWas = dn; tollsWas = tolls; downWas = r.Crashed;
            }
            // (it rolls: how far it has gone on the snow, against how far its skin has turned)
            if (n % 2 == 0)
            {
                Vector3 np = r.Body.position;
                if (!r.Airborne && !r.Crashed && r.Speed > 4f && body.BallLook != null)
                {
                    rolled += Vector3.Distance(np, lastP) / Mathf.Max(0.1f, 0.5f * body.BallLook.localScale.x);
                    turned += Quaternion.Angle(lastRot, body.BallTurn) * Mathf.Deg2Rad;
                }
                lastP = np; lastRot = body.BallTurn;
            }
            if (n % 8 == 0) stuckMost = Mathf.Max(stuckMost, body.BallStuck.Count);
            if (n % 2 == 1) { if (tolls != camTolls) { camTolls = tolls; seenCam.sinceToll = 0f; } else seenCam.sinceToll += 2f * Dt; CamStep(false); }
            if (!r.Crashed && !r.Airborne && r.Z > Slope.FinishZ + 30f) { res.finished = true; break; }
        }
        r.Crash -= onCrash;
        res.stuck = body.BallStuck.Stuck;
        if (stuck)
        {
            Vector3 sp = r.Body.position, sn = Slope.Normal(sp.x, sp.z);
            string nearBy = "";
            int nn = Physics.OverlapSphereNonAlloc(r.BallCentre, r.BallRadius + 1.5f, seen, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < nn; i++) { var ob = seen[i].GetComponentInParent<Obstacle>(); nearBy += $" [{seen[i].name}{(ob != null ? ":" + ob.label : "")}{(r.RidesOver(seen[i]) ? " over" : "")}]"; }
            Debug.Log($"SNOWBALL STUCK seed {seed} {line}: at {sp}, vel {r.Body.linearVelocity}, heading {r.Heading:0.00}, fall line {r.FallLine:0.00}, normal {sn}, air {r.Airborne}, rock {r.OnRock}, above {r.AboveGround:0.00}, steer {r.Steer:0.00}, ball {r.BallDiameter:0.00}, section {Course.At(sp.z)}, snow height here {Slope.DrawnHeight(sp.x, sp.z):0.0} / 5 m on {Slope.DrawnHeight(sp.x, sp.z + 5f):0.0} / 5 m back {Slope.DrawnHeight(sp.x, sp.z - 5f):0.0} / left {Slope.DrawnHeight(sp.x - 5f, sp.z):0.0} / right {Slope.DrawnHeight(sp.x + 5f, sp.z):0.0}, near:{nearBy}");
        }
        res.events = new List<string>(events);
        res.final = r.BallDiameter; res.biggest = r.BallBiggest; res.time = t; res.wrecked = r.BallBroken; res.blocked = r.BallBlocked; res.kinds = r.BallKinds; res.bursts = r.BallBursts; res.falls = falls;
        int hidden = game.Wreck != null ? game.Wreck.Hidden : 0, bits = game.Wreck != null ? game.Wreck.Live : 0;
        int bestBefore = TopScores.Best(RideKind.Snowball, false), boardBefore = TopScores.Best(RideKind.Snowboard, false), tubeBefore = TopScores.Best(RideKind.Snowboard, true);
        // the end, as the game ends it: through the finish (FinishStep: the finish line's points, the ball's bonus), or
        // ended where it is; the ride's best, the slip's rows
        bool through = res.finished && (bool)typeof(SummitGame).GetMethod("FinishStep", NP).Invoke(game, null);
        if (res.finished) Check($"FINISH seed {seed} {line}{(people ? "" : " (nobody about)")}: through the game's own finish", through);
        if (!through) typeof(SummitGame).GetMethod("ToEnd", NP).Invoke(game, new object[] { res.finished ? "YOU SURVIVED" : "WIPED OUT", false, false });
        int score = (int)typeof(SummitGame).GetProperty("Score", NP).GetValue(game);
        res.score = score; res.rank = Snowballs.Rank(score);
        int sum = 0; string rows = "";
        foreach (var row in game.BallRows) { sum += row.points; rows += $" [{row.name}: {row.points}]"; }
        res.rows = rows;
        string tag = $"seed {seed} {line}{(people ? "" : " (nobody about)")}";
        Debug.Log($"SNOWBALL RIDE {tag}: {(res.finished ? "finished" : "ended")} at {t:0.0} s, z {r.Z:0} of {Slope.FinishZ:0}, ball {res.final:0.00} m (biggest {res.biggest:0.00}; at 25/50/75% {d25:0.00}/{d50:0.00}/{d75:0.00}), fastest {fastest * 3.6f:0} km/h, wrecked {res.wrecked} ({res.kinds} kinds), too small for {res.blocked}, bursts {res.bursts}, falls {falls}, score {score:N0} {res.rank}, things hidden {hidden}, pieces out {bits}");
        Debug.Log($"SNOWBALL ROWS {tag}:{rows}");
        Check($"SANE {tag}: every number a number, no speed past sense", !bad, $"fastest {fastest * 3.6f:0} km/h");
        Check($"MOVING {tag}: never stuck", !stuck, $"z {r.Z:0} x {r.X:0.0} (centre {Slope.Centre(r.Z):0.0}), speed {r.Speed:0.0}, down {r.Crashed}, last hit {(events.Count > 0 ? events[events.Count - 1] : "none")}");
        Check($"HITS {tag}: every hit knocked it down or cost the ball", freeHit == null && r.BallFreeHit == null, freeHit ?? r.BallFreeHit ?? "");
        Check($"ROLLS {tag}: the ball turns as far as it travels", rolled > 10f && Mathf.Abs(turned / rolled - 1f) < 0.2f, $"turned {turned:0} rad over {rolled:0} rad of travel");
        Check($"SIZE {tag}: the ball only gets smaller by a hit, a hard landing or a burst, and grows rolling on snow", shrankBy <= 0f && grewOnSnow > 1f, $"shrank by itself {shrankBy:0.0000} m, grew {grewOnSnow:0.00} m in all");
        Check($"ROWS {tag}: the end screen's rows add up to the score", sum == score, $"{sum} / {score}");
        if (line == Line.Clean)
        {
            Check($"GROWS {tag}: a clean run's ball grows (bigger at a quarter, at half way, and at the end than at half way)", res.finished && d25 > Snowballs.StartDiameter + 0.3f && d50 > d25 && res.final > d50, $"{d25:0.00} {d50:0.00} {d75:0.00} {res.final:0.00} m");
            Check($"MASSIVE {tag}: a clean run ends with a ball of {Massive} to {MassiveMost} m", res.finished && res.final >= Massive && res.final <= MassiveMost, $"{res.final:0.00} m");
        }
        if (line == Line.Wreck) Check($"WRECKS {tag}: the wrecking line knocks things down", res.wrecked >= 10, $"{res.wrecked}");
        if (SnowballStuck.On)
        {
            var st = body.BallStuck;
            Check($"STUCK {tag}: never more in the ball than its cap, and none of it solid", stuckMost <= SnowballStuck.Cap && st.Root != null && st.Root.GetComponentsInChildren<Collider>(true).Length == 0 && st.Root.GetComponentsInChildren<Rigidbody>(true).Length == 0
                  && (line != Line.Wreck || st.Stuck > 0), $"most at once {stuckMost} of {SnowballStuck.Cap}; this run {st.Stuck} stuck, {st.Buried} buried, {st.Replaced} made way for newer ones, {st.Thrown} thrown off, {st.Count} in it at the end; dirt {body.BallDirt:0.00}, craggy {body.BallCraggy:0.00}");
        }
        Check($"CAMERA {tag}: the chase view never in the ball, never under the snow, and never jumps (a loss or a burst included)",
              seenCam.frames > 600 && seenCam.gap > CamGap && seenCam.floor > CamFloor && seenCam.jump < CamJump && seenCam.fovStep < 1f && seenCam.inSolid <= 8,
              $"nearest {seenCam.gap:0.0} m off the ball's skin, lowest {seenCam.floor:0.00} m over the snow ({seenCam.drawn:0.00} as drawn), most it moved nearer, further, up or down against the ball in a frame {seenCam.jump:0.00} m ({seenCam.jumpWhere}), within 1.5 s of a loss {seenCam.jumpAtLoss:0.00} m, its swing round the ball onto a new line at most {seenCam.swing:0.00} m, lens {seenCam.fovStep:0.00} deg; {seenCam.inCrown} of {seenCam.frames} frames in a fir's crown, {seenCam.inSolid} in something solid{(seenCam.solid != null ? " (first " + seenCam.solid + ")" : "")}");
        Check($"VOICE {tag}: no voice of the rider's from the ball", SoundMix.RiderVoices == voicesWas, $"{SoundMix.RiderVoices - voicesWas} started{(SoundMix.RiderVoices != voicesWas ? " (last " + SoundMix.LastRiderVoice + ")" : "")}");
        // this ride's best, and nobody else's
        bool record = score > bestBefore;
        TopScores.Forget();
        Check($"BEST {tag}: the snowball's own best is the best of its runs, saved, and under no other ride", TopScores.Best(RideKind.Snowball, false) == Mathf.Max(bestBefore, score) && game.LastRecord == record
              && TopScores.Best(RideKind.Snowboard, false) == boardBefore && TopScores.Best(RideKind.Snowboard, true) == tubeBefore && PlayerPrefs.GetInt(TopScores.Key(TopScores.Slot(RideKind.Snowball, false)), 0) == Mathf.Max(bestBefore, score),
              $"{TopScores.Best(RideKind.Snowball, false)} (was {bestBefore}, this run {score}), board {TopScores.Best(RideKind.Snowboard, false)}, tube {TopScores.Best(RideKind.Snowboard, true)}");
        return res;
    }

    // ---------------------------------------------------------------- (snowlook) what sticks in the ball, and its sounds

    /// <summary>More things than there is room for stuck in one ball, then a burst, then a new run.</summary>
    static void Stuck()
    {
        StartRun(1000, true, false);
        r.Steer = 0f;
        for (int n = 0; n < 240; n++) Step(n);
        r.SetBall(4f);
        for (int n = 0; n < 24; n++) Step(n);
        var st = body.BallStuck;
        var kinds = new[] { BallHit.Flag, BallHit.Banner, BallHit.Fence, BallHit.Sign, BallHit.Sapling, BallHit.YoungFir, BallHit.Fir, BallHit.BigFir, BallHit.Boulder, BallHit.Person, BallHit.Hydrant, BallHit.SnowGun, BallHit.Log, BallHit.Rail, BallHit.Box, BallHit.SkiRack, BallHit.WindFence, BallHit.LampPost };
        int renderers = 0, most = 0;
        Vector3 p0 = r.Body.position, v0 = r.Body.linearVelocity; float d0 = r.BallDiameter;
        for (int i = 0; i < 60; i++)
        {
            st.Stick(kinds[i % kinds.Length], Quaternion.Euler(i * 37f, i * 71f, 0f) * Vector3.forward, r.BallDiameter);
            most = Mathf.Max(most, st.Count);
        }
        foreach (var mr2 in st.Root.GetComponentsInChildren<MeshRenderer>(false)) if (mr2.transform != st.Root) renderers++;
        Check("STUCK sixty things stuck in one ball: never more than the cap in it, never more pieces drawn than the cap allows, none solid, and the ball itself untouched",
              most == SnowballStuck.Cap && st.Count == SnowballStuck.Cap && renderers > 0 && renderers <= SnowballStuck.Cap * SnowballStuck.Parts && st.Root.GetComponentsInChildren<Collider>(true).Length == 0
              && r.Body.position == p0 && r.Body.linearVelocity == v0 && r.BallDiameter == d0,
              $"{st.Count} in it (most {most}, cap {SnowballStuck.Cap}), {renderers} pieces drawn (cap {SnowballStuck.Cap * SnowballStuck.Parts}), {st.Stuck} stuck in all");
        int stuckWas = st.Stuck;
        st.Stick(BallHit.Animal, Vector3.up, 4f); st.Stick(BallHit.Solid, Vector3.up, 4f);
        Check("STUCK nothing of an animal or of what never breaks sticks in the ball (no bodies in it)", st.Stuck == stuckWas, $"{st.Stuck - stuckWas} stuck");
        // it grows: what the snow comes over is gone
        int before = st.Count;
        r.SetBall(9f);
        for (int n = 0; n < 240; n++) Step(n);
        Check("STUCK a ball that grows buries what was in it", st.Count < before && st.Buried > 0 && st.Stuck == st.Count + st.Buried + st.Replaced + st.Thrown, $"{before} in it at 4 m, {st.Count} at {r.BallDiameter:0.0} m; {st.Stuck} stuck = {st.Buried} buried + {st.Replaced} made way + {st.Thrown} thrown + {st.Count} in it");
        for (int i = 0; i < 10; i++) st.Stick(kinds[i], Quaternion.Euler(i * 53f, i * 29f, 0f) * Vector3.forward, r.BallDiameter);
        int had = st.Count, piecesWas = game.Wreck.Live;
        typeof(Rider).GetMethod("BallLose", NP).Invoke(r, new object[] { 0.99999f });
        body.Apply(Dt);
        Check("STUCK the burst throws everything off the ball, as pieces", had > 0 && r.Crashed && st.Count == 0 && game.Wreck.Live > piecesWas && game.Wreck.Live <= SnowballWreck.Pool,
              $"{had} in it before, {st.Count} after; pieces out {piecesWas} -> {game.Wreck.Live} (pool {SnowballWreck.Pool})");
        StartRun(1000, false, false);
        Check("STUCK a new run: nothing in the ball, no pieces about, a clean round ball", st.Count == 0 && st.Stuck == 0 && game.Wreck.Live == 0 && body.BallDirt == 0f, $"{st.Count} in it, {game.Wreck.Live} pieces, dirt {body.BallDirt:0.00}");
    }

    /// <summary>The ball's sounds: the rolling loops by size and speed, the packing crunch, and none of it a voice.</summary>
    static void Sounds()
    {
        var mix = (SoundMix)typeof(SummitGame).GetField("audioFx", NP).GetValue(game);
        if (mix == null) { Check("SOUND the game has its sounds", false); return; }
        float Roll(float ball, float speed, bool onSnow, float spin)
        {
            for (int i = 0; i < 120; i++) mix.TestBall(new RideSound { ball = ball, ballSpin = spin, speed = speed, onSnow = onSnow, riding = true }, 1f / 60f);
            return mix.BallRollLevel;
        }
        int crunchWas = SoundMix.BallCrunches;
        float small = Roll(0.8f, 0.5f, true, 30f), smallPitch = mix.BallRollPitch;
        float big = Roll(8f, 0.5f, true, 4f), bigPitch = mix.BallRollPitch;
        float fast = Roll(8f, 1f, true, 8f);
        int crunches = SoundMix.BallCrunches - crunchWas;
        float air = Roll(8f, 1f, false, 8f);
        float none = Roll(0f, 0.8f, true, 0f);
        Check("SOUND the ball's rolling loop: heard on the snow, louder faster and bigger, deeper bigger, silent in the air and on any other ride",
              small > 0.05f && big > small && fast > big && bigPitch < smallPitch * 0.8f && air < 0.01f && none < 0.01f,
              $"level small {small:0.00}, big {big:0.00}, big and fast {fast:0.00}, in the air {air:0.00}, no ball {none:0.00}; pitch small {smallPitch:0.00}, big {bigPitch:0.00}");
        Check("SOUND the snow packing onto the ball crunches as it turns, never more than six a second", crunches >= 6 && crunches <= 36 + 1, $"{crunches} in 6 s");
        int shotsWas = SoundMix.BallShotsPlayed;
        mix.BallHit(SoundMix.BallSound.Wood, 0.7f, 30f, true); mix.BallHit(SoundMix.BallSound.Metal, 0.3f, 20f, true); mix.BallHit(SoundMix.BallSound.Soft, 0.5f, 20f, true);
        mix.BallLand(0.8f, 15f); mix.BallBurstSound(0.6f);
        string voices = ""; int clips = 0;
        foreach (var c in mix.BallClips()) { clips++; if (c == null) voices += " (a missing clip)"; else if (mix.IsVoiceClip(c)) voices += " " + c.name; }
        Check("SOUND a hit by what it was, a landing and the burst all sound, and not one of the ball's clips is a voice or missing", SoundMix.BallShotsPlayed - shotsWas >= 12 && clips > 20 && voices == "",
              $"{SoundMix.BallShotsPlayed - shotsWas} one-shots, {clips} clips{(voices != "" ? "; voices:" + voices : "")}");
    }

    // ---------------------------------------------------------------- nothing of it on any other ride

    static void OtherRides()
    {
        foreach (var k in new[] { RideKind.Snowboard, RideKind.Skis, RideKind.Bike })
        {
            Progress.PickRide(k);
            typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
            typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
            r.input = null; r.Steer = 0f;
            for (int n = 0; n < 240; n++) Step(n);
            Check($"OTHER {Rides.Of(k).Name}: no ball, the rider drawn", !r.Snowball && r.BallDiameter == 0f && !body.IsSnowball && (body.BallLook == null || !body.BallLook.gameObject.activeSelf) && r.Ride == k, $"ride {r.Ride}");
        }
    }
}
