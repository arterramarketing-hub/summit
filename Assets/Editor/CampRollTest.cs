using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Summit;
using Progress = Summit.Progress;

/// <summary>
/// (camproll) What is drawn of the hero between a run and the camp, and of each ride before a run.
///  1. Up the Summit lift into the camp (LiftArrive, as the game plays it: SummitGame.ToHub, then its frames), on every
///     ride and the snow tube, frame by frame: the rides that go up on foot (the toboggan, the tube, the kayak, the car,
///     the bear, the bike and the snowball) must not show the ride on any frame from the chair to walking in the camp,
///     and the person must be drawn on every one of them (the owner's bug: with the snowball picked, the hero turned
///     into the ball for the glide off the deck). The board and the skis ride up on the footrest and glide off on them.
///  2. Back out of the camp to the start pad (SummitGame.ToReady): on foot in the camp to the last frame, the ride on
///     the first frame on the pad (the snowball: the ball, and no person).
///  3. Each ride's previews before a run: standing on the start pad, and in the closet's studio (its RIDE list): the
///     ride's own gear drawn (renderers on, bounds not empty, in the camera's view). A still of each:
///     12-preview-pad-&lt;ride&gt;.png and 12-preview-closet-&lt;ride&gt;.png; and of the arrival on the snowball:
///     11-arrive-snowball-*.png. CAMPROLL_OUT=dir (default the side-session's snowball-shots folder).
/// Lines start CAMPROLL; the last is "CAMPROLL done: N checks, M failure(s)". Exits 1 on any failure.
/// Batch (renders, so no -nographics): -batchmode -quit -projectPath . -executeMethod CampRollTest.Run
/// </summary>
public static class CampRollTest
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float dt = 1f / 30f;
    const int W = 590, H = 1278;
    static SummitGame game; static Camp camp; static Rider rider; static RiderBody body; static SkiLift lift; static Camera cam; static ChaseCamera chase; static MetaUi meta;
    static MethodInfo toHub, arriveStep, liftUpd, toReady, chaseLate;
    static FieldInfo stateF, arriveNextF, arriveF;
    static int fails, checks;
    static double clock = 900.0;
    static string dir;

    static void Check(string what, bool ok, string got = "")
    {
        checks++; if (!ok) fails++;
        Debug.Log($"CAMPROLL {(ok ? "PASS" : "FAIL")} {what} {got}");
    }

    struct Pick { public string name; public RideKind kind; public bool tube; }
    static readonly Pick[] Picks =
    {
        new Pick { name = "snowboard", kind = RideKind.Snowboard }, new Pick { name = "skis", kind = RideKind.Skis },
        new Pick { name = "toboggan", kind = RideKind.Toboggan }, new Pick { name = "tube", kind = RideKind.Snowboard, tube = true },
        new Pick { name = "kayak", kind = RideKind.Kayak }, new Pick { name = "car", kind = RideKind.Car },
        new Pick { name = "bear", kind = RideKind.Bear }, new Pick { name = "bike", kind = RideKind.Bike },
        new Pick { name = "snowball", kind = RideKind.Snowball },
    };

    public static void Run()
    {
        SummitImport.EnsureSky(); SummitImport.EnsureBackdrop();
        ShaderUtil.allowAsyncCompilation = false;
        dir = System.Environment.GetEnvironmentVariable("CAMPROLL_OUT") ?? "/Users/paulartuso/Library/Application Support/Claude/side-session-notes/local_88438430-15d2-453d-b407-cb1ee1254abe/snowball-shots";
        Directory.CreateDirectory(dir);
        int quality = QualitySettings.GetQualityLevel();
        QualitySettings.SetQualityLevel(0, true);   // the phone's (ClosetShot's way)
        EditorSceneManager.OpenScene("Assets/Summit/Summit.unity");
        TestPrefs.Pin();
        game = Object.FindFirstObjectByType<SummitGame>();
        TestBoot.Boot(game);
        camp = game.camp; rider = game.rider; body = game.body; meta = game.meta;
        lift = Object.FindFirstObjectByType<SkiLift>();
        toHub = typeof(SummitGame).GetMethod("ToHub", NP);
        arriveStep = typeof(SummitGame).GetMethod("ArriveStep", NP);
        liftUpd = typeof(SkiLift).GetMethod("Update", NP);
        toReady = typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null);
        stateF = typeof(SummitGame).GetField("state", NP); arriveNextF = typeof(SummitGame).GetField("arriveNext", NP); arriveF = typeof(SummitGame).GetField("arrive", NP);
        chase = Object.FindFirstObjectByType<ChaseCamera>(); cam = chase.GetComponent<Camera>(); chaseLate = typeof(ChaseCamera).GetMethod("LateUpdate", NP);
        ChaseCamera.TestDt = dt;
        TimeOfDay.TestClock = 1.4f; game.dayNight.ApplyNow();
        var vol = Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();
        if (vol != null && vol.profile.TryGet(out UnityEngine.Rendering.Universal.LensDistortion ld)) ld.intensity.Override(0f);
        try
        {
            foreach (var p in Picks) Arrive(p);
            foreach (var p in Picks) Leave(p);
            foreach (var p in Picks) Pad(p);
            foreach (var p in Picks) Closet(p);
            Switches();
        }
        catch (System.Exception e) { fails++; Debug.LogError("CAMPROLL exception " + e); }
        Choose(Picks[0]);
        ChaseCamera.TestDt = 0f; SkiLift.TestClock = -1.0; TimeOfDay.TestClock = -1f;
        cam.targetTexture = null;
        Debug.Log($"CAMPROLL done: {checks} checks, {fails} failure(s)");
        QualitySettings.SetQualityLevel(quality, true);
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    // ---------------------------------------------------------------- what is drawn

    /// <summary>Picked as the closet's RIDE list picks it (Progress: the game's ApplyOutfit puts it on the rider).</summary>
    static void Choose(Pick p)
    {
        Progress.PickRide(p.kind);
        if (p.tube) Progress.PickTube();
        if (rider.Tube != p.tube || body.Ride != p.kind) Check($"PICK {p.name}: the rider is on it once picked", false, $"ride {body.Ride}, tube {rider.Tube}");
    }

    static bool Drawn(Transform t)
    {
        if (t == null || !t.gameObject.activeInHierarchy) return false;
        foreach (var r in t.GetComponentsInChildren<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy) return true;
        return false;
    }

    /// <summary>The ride's own gear as drawn on the hero (null: nothing of its own to draw, the board and the skis).</summary>
    static Transform RideGear(Pick p)
    {
        if (p.tube) return body.TubeGear;
        switch (p.kind)
        {
            case RideKind.Toboggan: return body.SledGear;
            case RideKind.Kayak: return body.KayakGear;
            case RideKind.Car: return body.CarGear;
            case RideKind.Bear: return body.BearGear;
            case RideKind.Bike: return body.BikeGear;
            case RideKind.Snowball: return body.BallLook;
            case RideKind.Skis: return body.SkiGear;
            default: return body.BoardGear;
        }
    }

    static bool UpOnFoot(Pick p) => p.tube || (p.kind != RideKind.Snowboard && p.kind != RideKind.Skis);
    static bool PersonDrawn() => Drawn(body.Upper);

    // ---------------------------------------------------------------- 1. up the lift into the camp

    static string State() => stateF.GetValue(game).ToString();

    static void Arrive(Pick p)
    {
        Choose(p);
        LiftArrive.On = true;
        var arrive = (LiftArrive)arriveF.GetValue(game);
        arriveNextF.SetValue(game, true);
        SkiLift.TestClock = clock;
        toHub.Invoke(game, new object[] { false });
        string first = State();
        Check($"ARRIVE {p.name}: the arrival plays", first == "Arrive", $"({arrive.Why}) state {first}");
        bool onFoot = UpOnFoot(p);
        int frames = 0, rideFrames = 0, hiddenFrames = 0; string firstBad = "";
        var phases = new List<string>();
        bool ended = first != "Arrive", shotStand = false, shotGlide = false;
        float t = 0f;
        // the arrival's frames, and a second of the camp after it
        int campFrames = 0;
        while (t < 30f && campFrames < 30)
        {
            t += dt; clock += dt; SkiLift.TestClock = clock;
            liftUpd.Invoke(lift, null);
            if (LiftEnds.Instance != null) LiftEnds.Instance.Step(dt, rider.transform.position);
            if (!ended) ended = (bool)arriveStep.Invoke(game, new object[] { dt, false });
            else { camp.Walk(Vector2.zero, dt); camp.CameraStep(dt); campFrames++; }
            body.Apply(dt);
            string ph = ended ? "Camp" : arrive.Now.ToString();
            if (phases.Count == 0 || phases[phases.Count - 1] != ph) phases.Add(ph);
            frames++;
            if (onFoot)
            {
                bool ride = Drawn(RideGear(p)), person = PersonDrawn();
                if (ride) rideFrames++;
                if (!person) hiddenFrames++;
                if ((ride || !person) && firstBad == "") firstBad = $"frame {frames} ({ph}): ride {(ride ? "drawn" : "hidden")}, person {(person ? "drawn" : "hidden")}";
            }
            if (p.kind == RideKind.Snowball && !p.tube)
            {
                if (!shotStand && arrive.Now == LiftArrive.Phase.Glide) { shotStand = true; Shoot("11-arrive-snowball-1-off-the-chair"); }
                else if (!shotGlide && arrive.Now == LiftArrive.Phase.Glide) { shotGlide = true; for (int i = 0; i < 45 && arrive.Now == LiftArrive.Phase.Glide; i++) { t += dt; clock += dt; SkiLift.TestClock = clock; liftUpd.Invoke(lift, null); arriveStep.Invoke(game, new object[] { dt, false }); body.Apply(dt); frames++; if (Drawn(RideGear(p))) rideFrames++; if (!PersonDrawn()) hiddenFrames++; } Shoot("11-arrive-snowball-2-walking-off"); }
            }
        }
        if (p.kind == RideKind.Snowball && !p.tube) Shoot("11-arrive-snowball-3-in-camp");
        Debug.Log($"CAMPROLL ARRIVE {p.name}: {frames} frames, phases {string.Join(" > ", phases)}, on foot off the chair {(arrive.OnFoot ? "yes" : "no")}{(arrive.Why != "" ? ", why: " + arrive.Why : "")}");
        Check($"ARRIVE {p.name}: ended in the camp, on foot", State() == "Hub" && body.Walking && camp.Active, $"state {State()}, walking {body.Walking}");
        Check($"ARRIVE {p.name}: played out (chair, stand, off, stop)", phases.Contains("Ride") && phases.Contains("Stand") && phases.Contains("Glide") && phases.Contains("Stop"), string.Join(" > ", phases));
        if (onFoot)
        {
            Check($"ARRIVE {p.name}: walks off the chair on foot (LiftArrive.OnFoot)", arrive.OnFoot);
            Check($"ARRIVE {p.name}: the ride never drawn, the person on every frame, from the chair to the camp", rideFrames == 0 && hiddenFrames == 0, $"ride drawn on {rideFrames} of {frames} frames, person hidden on {hiddenFrames}{(firstBad != "" ? "; first: " + firstBad : "")}");
        }
        else Check($"ARRIVE {p.name}: glides off on the gear it rode up with", !arrive.OnFoot);
    }

    // ---------------------------------------------------------------- 2. out of the camp to the start pad

    static void Leave(Pick p)
    {
        Choose(p);
        arriveNextF.SetValue(game, false);
        toHub.Invoke(game, new object[] { false });
        int bad = 0;
        for (int i = 0; i < 20; i++)
        {
            camp.Walk(Vector2.zero, dt); body.Apply(dt);
            if (UpOnFoot(p) && Drawn(RideGear(p)) || !PersonDrawn()) bad++;
        }
        Check($"LEAVE {p.name}: on foot in the camp before the run (no ride, the person drawn)", bad == 0 && body.Walking, $"{bad} bad frames");
        toReady.Invoke(game, new object[] { false });
        body.Apply(dt);
        bool ride = Drawn(RideGear(p)), person = PersonDrawn();
        bool want = p.kind == RideKind.Snowball && !p.tube ? ride && !person : ride && person;
        string why = "";
        for (var x = RideGear(p); x != null; x = x.parent) if (!x.gameObject.activeSelf) { why = " (" + x.name + " switched off)"; break; }
        Check($"LEAVE {p.name}: on the start pad, the ride from the first frame{(p.kind == RideKind.Snowball ? " (the ball alone)" : "")}", want && !body.Walking, $"ride {(ride ? "drawn" : "hidden" + why)}, person {(person ? "drawn" : "hidden")}, ride {body.Ride}, tube {body.Tube}");
    }

    // ---------------------------------------------------------------- 3. the previews

    /// <summary>The gear's renderers: on, not empty, and at least one in the camera's view.</summary>
    static string Visible(Transform t, Camera c, out bool ok)
    {
        ok = false;
        if (t == null) return "no gear";
        if (!t.gameObject.activeInHierarchy) return "switched off";
        var planes = GeometryUtility.CalculateFrustumPlanes(c);
        int on = 0, inView = 0; Bounds all = default; bool any = false;
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            if ((c.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
            var b = r.bounds;
            if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null) { b = sk.localBounds; b = new Bounds(sk.transform.TransformPoint(b.center), Vector3.Scale(b.size, sk.transform.lossyScale)); }
            if (b.size.sqrMagnitude < 1e-6f) continue;
            on++;
            if (GeometryUtility.TestPlanesAABB(planes, b)) inView++;
            if (!any) { all = b; any = true; } else all.Encapsulate(b);
        }
        ok = on > 0 && inView > 0;
        return $"{on} renderer(s) on, {inView} in view, bounds {all.size.x:0.00} x {all.size.y:0.00} x {all.size.z:0.00} m";
    }

    static void Pad(Pick p)
    {
        Choose(p);
        toReady.Invoke(game, new object[] { false });
        chase.enabled = true; chase.Snap();
        for (int i = 0; i < 6; i++) { body.Apply(dt); chaseLate.Invoke(chase, null); }
        cam.aspect = W / (float)H;
        string got = Visible(RideGear(p), cam, out bool ok);
        Check($"PREVIEW pad {p.name}: the ride on the start pad, in view", ok, got);
        Shoot("12-preview-pad-" + p.name);
    }

    static void Closet(Pick p)
    {
        Choose(p);
        toHub.Invoke(game, new object[] { false });
        var stage = meta.Stage;
        if (stage == null) { Check($"PREVIEW closet {p.name}: a studio", false); return; }
        stage.Show((RideKind)Progress.Worn(Wardrobe.Cat.Ride));
        stage.ShowRide((RideKind)Progress.Worn(Wardrobe.Cat.Ride), true);
        stage.Pose(dt);
        var gear = (Transform[])typeof(ClosetStage).GetField("gear", NP).GetValue(stage);
        int slot = p.tube ? (gear.Length > 8 ? 8 : -1) : (int)p.kind;
        var g = slot >= 0 && slot < gear.Length ? gear[slot] : null;
        cam.aspect = W / (float)H;
        string got = Visible(g, cam, out bool ok);
        Check($"PREVIEW closet {p.name}: the ride in the studio, in view", ok, got);
        Shoot("12-preview-closet-" + p.name);
        stage.Hide();
    }

    /// <summary>
    /// From the snow tube to the toboggan in the closet (it stayed on the tube: no toboggan before the run), and round
    /// the start pad's RIDE button from the snowball to the tube and on to the snowboard: the one picked is the one on
    /// the pad, and nothing of the one before it.
    /// </summary>
    static void Switches()
    {
        Choose(Picks[3]);   // the tube
        toHub.Invoke(game, new object[] { false });
        Progress.PickRide(RideKind.Toboggan);   // (the closet's RIDE THIS)
        toReady.Invoke(game, new object[] { false });
        body.Apply(dt);
        Check("SWITCH tube to toboggan in the camp: the toboggan on the pad, no tube", !rider.Tube && !body.Tube && body.Ride == RideKind.Toboggan && Drawn(body.SledGear) && !Drawn(body.TubeGear),
              $"rider tube {rider.Tube}, body tube {body.Tube}, ride {body.Ride}, sled {(Drawn(body.SledGear) ? "drawn" : "hidden")}, tube {(Drawn(body.TubeGear) ? "drawn" : "hidden")}");
        var step = typeof(SummitGame).GetMethod("StepRide", NP);
        Choose(Picks[8]);   // the snowball
        toReady.Invoke(game, new object[] { false });
        step.Invoke(game, new object[] { 1 });
        for (int i = 0; i < 3; i++) body.Apply(dt);
        Check("SWITCH the RIDE button from the snowball: the tube on the pad, the person in it, no ball", rider.Tube && body.Tube && Progress.Tube && Drawn(body.TubeGear) && PersonDrawn() && !Drawn(body.BallLook),
              $"tube {(Drawn(body.TubeGear) ? "drawn" : "hidden")}, person {(PersonDrawn() ? "drawn" : "hidden")}, ball {(Drawn(body.BallLook) ? "drawn" : "hidden")}");
        step.Invoke(game, new object[] { 1 });
        for (int i = 0; i < 3; i++) body.Apply(dt);
        Check("SWITCH the RIDE button from the tube: the snowboard on the pad, no tube", !rider.Tube && !body.Tube && !Progress.Tube && body.Ride == RideKind.Snowboard && Drawn(body.BoardGear) && !Drawn(body.TubeGear),
              $"tube {(Drawn(body.TubeGear) ? "drawn" : "hidden")}, board {(Drawn(body.BoardGear) ? "drawn" : "hidden")}, ride {body.Ride}");
    }

    // ---------------------------------------------------------------- stills

    static void Shoot(string name)
    {
        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt; cam.aspect = W / (float)H;
        if (ClosetStage.Showing == null)
        {
            typeof(Forest).GetMethod("Draw", NP)?.Invoke(game.props, null);
            CliffSpires.DrawNow();
        }
        // (skinned meshes don't skin in a batch render: a baked copy of each)
        var baked = new List<GameObject>(); var off = new List<SkinnedMeshRenderer>();
        foreach (var sk in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
        {
            if (!sk.enabled || !sk.gameObject.activeInHierarchy) continue;
            var m = new Mesh(); sk.BakeMesh(m);
            var g = new GameObject("b", typeof(MeshFilter), typeof(MeshRenderer));
            g.layer = sk.gameObject.layer;
            g.GetComponent<MeshFilter>().sharedMesh = m; g.GetComponent<MeshRenderer>().sharedMaterials = sk.sharedMaterials;
            g.transform.SetPositionAndRotation(sk.transform.position, sk.transform.rotation);
            if (sk.bones.Length == 0) g.transform.localScale = sk.transform.lossyScale;
            sk.enabled = false; off.Add(sk); baked.Add(g);
        }
        cam.Render();
        foreach (var g in baked) Object.DestroyImmediate(g);
        foreach (var sk in off) sk.enabled = true;
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        string file = $"{dir}/{name}.png";
        File.WriteAllBytes(file, tex.EncodeToPNG());
        cam.targetTexture = null; RenderTexture.active = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        Debug.Log("CAMPROLL wrote " + file);
    }
}
