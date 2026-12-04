using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Summit;

/// <summary>
/// (snowball) Stills of the snowball, as the game draws it with the chase camera and the HUD: on the start pad (the RIDE
/// button with its best), small just after the start, mid-run, massive near the bottom, the end screen's breakdown; and
/// from a wrecking run, a tree going down and a person bowled over. SNOWBALL_OUT=dir, SNOWBALL_SEED=seed.
/// Batch: -executeMethod SnowballShots.Run (no -nographics: it renders). The closet's RIDE list is ClosetShot.Rides.
/// </summary>
public static class SnowballShots
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 120f;
    const int W = 590, H = 1278;
    static SummitGame game; static Rider r; static RiderBody body; static Camera cam; static ChaseCamera chase; static Hud hud; static MetaUi meta;
    static Smasher smasher; static Atmosphere atmo; static CourseDressing dress; static MethodInfo late;
    static string dir; static int step; static float clock;

    static T F<T>(string name) => (T)typeof(SummitGame).GetField(name, NP).GetValue(game);
    static void Call(string name, params object[] args)
    {
        foreach (var m in typeof(SummitGame).GetMethods(NP))
            if (m.Name == name && m.GetParameters().Length == args.Length) { m.Invoke(game, args); return; }
        Debug.LogError("SNOWBALLSHOT no method " + name);
    }

    public static void Run()
    {
        SummitImport.EnsureSnowTextures(); SummitImport.EnsureSky(); SummitImport.EnsureBackdrop();
        ShaderUtil.allowAsyncCompilation = false;
        dir = System.Environment.GetEnvironmentVariable("SNOWBALL_OUT") ?? "snowball-shots";
        Directory.CreateDirectory(dir);
        int seed = int.TryParse(System.Environment.GetEnvironmentVariable("SNOWBALL_SEED"), out int ss) ? ss : 1000;
        try
        {
            SnowballTest.Boot();
            SnowballTest.OwnCamera = true; MountainRiders.TestNoDraw = true;
            game = SnowballTest.game; r = SnowballTest.r; body = SnowballTest.body; cam = SnowballTest.cam;
            hud = F<Hud>("hud"); meta = F<MetaUi>("meta"); smasher = F<Smasher>("smasher");
            chase = cam.GetComponent<ChaseCamera>(); late = typeof(ChaseCamera).GetMethod("LateUpdate", NP);
            atmo = Object.FindFirstObjectByType<Atmosphere>(); dress = Object.FindFirstObjectByType<CourseDressing>();
            meta.UseCamera(cam);
            var hc = hud.GetComponent<Canvas>(); hc.renderMode = RenderMode.ScreenSpaceCamera; hc.worldCamera = cam; hc.planeDistance = 0.6f;
            var vol = Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();
            if (vol != null && vol.profile.TryGet(out UnityEngine.Rendering.Universal.LensDistortion ld)) ld.intensity.Override(0f);
            ChaseCamera.TestDt = 2 * Dt;
            TimeOfDay.TestClock = 1.4f; game.dayNight.ApplyNow();
            // (a best from an earlier run, so the pad's RIDE button and its line have one to show)
            foreach (var k in TopScores.Keys()) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.SetInt(TopScores.SplitKey, 1); TopScores.Forget();
            TopScores.Submit(TopScores.Slot(RideKind.Snowball, false), 184250); TopScores.Submit(0, 48210);

            string part = System.Environment.GetEnvironmentVariable("SNOWBALL_PART") ?? "";
            if (part == "close") CloseRun(seed);
            else
            {
                if (part == "wreck") { SnowballTest.Mountain(seed); Summit.Progress.PickRide(RideKind.Snowball); }
                else CleanRun(seed, part == "pad");
                if (part != "pad" && part != "clean") WreckRun(seed);
            }
        }
        catch (System.Exception e) { Debug.LogError("SNOWBALLSHOT exception " + e); }
        ChaseCamera.TestDt = 0f; SnowballTest.OwnCamera = false; MountainRiders.TestNoDraw = false;
        RiderInput.TestDrive = false;
        Summit.Progress.PickRide(RideKind.Snowboard);
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(0);
    }

    static void HudFrame()
    {
        bool riding = F<object>("state").ToString() == "Riding";
        int score = (int)typeof(SummitGame).GetProperty("Score", NP).GetValue(game);
        hud.SetBall(r.Snowball && riding ? r.BallDiameter : 0f);
        hud.SetRun(r.Speed * 3.6f, score, 1f, 9999f, 160f, riding);
        hud.SetPower(clock + 21.4f, r.Shields, riding);
        hud.SetTimers(riding, r.BoostTime, 3f, r.SuperJumpTime, 10f, r.InvincibleTime, 8f);
        hud.SetAltitude(Slope.AltitudeFeet(r.Z), riding);
        hud.SetMedical(0f, riding);
        hud.SetFalls(3 - F<int>("falls"), 3, riding);
    }

    static void Step()
    {
        SnowballTest.Step(step);
        HudFrame();
        smasher.Step(Dt); Breakable.Step(Dt);
        if (step % 24 == 0) dress?.Prewarm();
        if (step % 2 == 0)
        {
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (ps.name != "Snowfall") ps.Simulate(2 * Dt, false, false, false);
            late.Invoke(chase, null);
            Surfaces.Step(r.Body.position, r.RunNow, 2 * Dt, true);
        }
        step++; clock += Dt;
    }

    static void Shot(string name) => Shot(name, false);

    /// <summary>A still. close: the camera put a few metres behind the ball and a little over it, looking at its top
    /// (what the owner saw: anything left of the rider over the ball), and the light placed for this moment.</summary>
    static void Shot(string name, bool close)
    {
        body.Apply(Dt);
        late.Invoke(chase, null);
        if (close)
        {
            game.dayNight.ApplyNow();   // (the headlamp and the chest torch placed where the rider is now)
            Vector3 c = r.BallCentre; float rad = r.BallRadius;
            float th = r.TravelHeading;
            Vector3 fwd = new Vector3(Mathf.Sin(th), 0f, Mathf.Cos(th));
            Vector3 eye = c - fwd * (rad + 2.2f) + Vector3.up * (rad + 0.9f);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(c + Vector3.up * (rad + 0.4f) + fwd * 1.5f - eye));
        }
        typeof(Atmosphere).GetMethod("LateUpdate", NP).Invoke(atmo, null);
        typeof(Forest).GetMethod("Draw", NP).Invoke(SnowballTest.props, null);
        CliffSpires.DrawNow();
        smasher.Draw();
        // (the stretch's mesh without what was knocked out of it, and the people as this camera sees them)
        foreach (var pk in Object.FindObjectsByType<PisteKit>(FindObjectsSortMode.None)) typeof(PisteKit).GetMethod("Update", NP)?.Invoke(pk, null);
        MountainRiders.TestNoDraw = false; SnowballTest.mr?.Step(1e-4f, cam); MountainRiders.TestNoDraw = true;
        string file = $"{dir}/{name}.png";
        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt; cam.aspect = W / (float)H;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        cam.targetTexture = null; RenderTexture.active = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        var look = body.BallLook;
        Debug.Log($"SNOWBALLSHOT wrote {file}: ball {r.BallDiameter:0.00} m at z {r.Z:0}, speed {r.Speed * 3.6f:0} km/h, camera {Vector3.Distance(cam.transform.position, r.BallCentre):0.0} m off; drawn at {(look != null ? look.position.ToString() + " x" + look.lossyScale.x.ToString("0.00") + (look.gameObject.activeInHierarchy ? "" : " (hidden)") : "nowhere")}, rider at {r.transform.position}, camera at {cam.transform.position}");
    }

    /// <summary>The pad, then the clean line from top to bottom: small, mid-run, massive, and the end screen.</summary>
    static void CleanRun(int seed, bool padOnly)
    {
        SnowballTest.Mountain(seed);
        Summit.Progress.PickRide(RideKind.Snowball);
        Call("ToReady", false);
        SnowballTest.terrain.Prewarm(); SnowballTest.props.Prewarm(); dress?.Prewarm(); chase.Snap();
        step = 0; clock = 0f;
        HudFrame(); game.TestPoints(Dt);
        for (int i = 0; i < 3; i++) Shot("warmup");
        File.Delete(dir + "/warmup.png");
        Shot("01-start-pad-ride-and-best");
        SnowballTest.StartRun(seed, false);
        chase.Snap(); hud.Clear();
        var took = new HashSet<string>();
        void Once(string key, bool when) { if (when && took.Add(key)) Shot(key); }
        bool finished = false;
        for (float t = 0f; t < 400f; t += Dt)
        {
            r.Steer = r.Crashed ? 0f : SnowballTest.Steer(SnowballTest.Line.Clean, t, r.Body.position);
            if (r.Crashed && r.CanGetUp) r.RequestUp = true;
            Step();
            float along = r.Z / Slope.FinishZ;
            Once("02-small-just-started", t > 2.2f);
            if (padOnly && t > 6f) return;
            Once("03-mid-run", along > 0.42f && !r.Airborne);
            Once("03b-two-thirds", along > 0.68f && !r.Airborne);
            Once("04-massive-near-bottom", along > 0.93f && !r.Airborne);
            if (!r.Crashed && !r.Airborne && r.Z > Slope.FinishZ + 30f) { finished = true; break; }
        }
        Call("ToEnd", finished ? "YOU SURVIVED" : "WIPED OUT", false, finished);
        for (float t = 0f; t < 7f; t += Dt)
        {
            float a = Mathf.Clamp01(t / 1.4f);
            hud.SetAlpha(a); meta.SetEndAlpha(a);
            r.Steer = 0f;
            Step();
            if (t >= 1.3f && t - Dt < 1.3f) Shot("07a-end-breakdown-printing");
            if (t >= 6.5f && t - Dt < 6.5f) Shot("07-end-breakdown");
        }
        hud.SetAlpha(1f); meta.SetEndAlpha(1f);
    }

    /// <summary>
    /// (snowpolish) Close behind the ball, by day and at night (SNOWBALL_PART=close, SNOWBALL_TAG names them): a few
    /// seconds into a clean run, where the owner saw a black dot over the ball (the chest torch, left at the rider's
    /// chest height when the rider is not drawn).
    /// </summary>
    static void CloseRun(int seed)
    {
        string tag = System.Environment.GetEnvironmentVariable("SNOWBALL_TAG") ?? "after";
        SnowballTest.StartRun(seed, true);
        chase.Snap(); hud.Clear(); hud.SetAlpha(1f); meta.SetEndAlpha(0f);
        bool day = false, night = false;
        for (float t = 0f; t < 30f && !(day && night); t += Dt)
        {
            r.Steer = r.Crashed ? 0f : SnowballTest.Steer(SnowballTest.Line.Clean, t, r.Body.position);
            Step();
            if (t < 6f || r.Crashed || r.Airborne) continue;
            if (!day) { TimeOfDay.TestClock = 1.4f; game.dayNight.ApplyNow(); Shot($"10-{tag}-close-day", true); Shot($"10-{tag}-chase-day"); day = true; }
            else if (t > 7f && !night) { TimeOfDay.TestClock = 3.4f; game.dayNight.ApplyNow(); Shot($"10-{tag}-close-night", true); Shot($"10-{tag}-chase-night"); night = true; }
        }
        TimeOfDay.TestClock = 1.4f; game.dayNight.ApplyNow();
    }

    /// <summary>The wrecking line: a tree going down, a person bowled over, a snow gun or a rail in pieces if one comes.</summary>
    static void WreckRun(int seed)
    {
        SnowballTest.StartRun(seed, false);
        chase.Snap(); hud.Clear(); hud.SetAlpha(1f); meta.SetEndAlpha(0f);
        float treeAt = -1f, personAt = -1f, otherAt = -1f, blockAt = -1f; string other = "";
        System.Action<BallHit, Vector3, bool, float, int> onHit = (kind, at, broke, share, pts) =>
        {
            bool tree = kind == BallHit.YoungFir || kind == BallHit.Fir || kind == BallHit.BigFir;
            if (broke && tree && treeAt < 0f && r.BallDiameter > 2.2f) treeAt = clock;
            if (broke && kind == BallHit.Person && personAt < 0f) personAt = clock;
            if (broke && otherAt < 0f && (kind == BallHit.SnowGun || kind == BallHit.Rail || kind == BallHit.Box || kind == BallHit.Log || kind == BallHit.Hydrant)) { otherAt = clock; other = kind.ToString().ToLowerInvariant(); }
            if (!broke && blockAt < 0f) blockAt = clock;
            Debug.Log($"SNOWBALLSHOT hit {kind}{(broke ? "" : " (too small)")} at z {at.z:0}, ball {r.BallDiameter:0.00} m, +{pts}; {(game.Wreck != null ? game.Wreck.LastNote : "")}");
        };
        r.BallStruck += onHit;
        var took = new HashSet<string>();
        void After(string key, float since, float wait) { if (since >= 0f && clock - since >= wait && took.Add(key)) Shot(key); }
        for (float t = 0f; t < 400f; t += Dt)
        {
            r.Steer = r.Crashed ? 0f : SnowballTest.Steer(SnowballTest.Line.Wreck, t, r.Body.position);
            if (r.Crashed && r.CanGetUp) r.RequestUp = true;
            if (r.Crashed && r.StayDown) break;
            Step();
            After("05-tree-hit", treeAt, 0.3f); After("05b-tree-falling", treeAt, 0.8f);
            After("06a-person-hit", personAt, 0.25f); After("06b-person-thrown", personAt, 0.7f);
            After("08-" + other + "-in-pieces", otherAt, 0.3f);
            After("09-too-small-bounced-off", blockAt, 0.2f);
            if (!r.Crashed && !r.Airborne && r.Z > Slope.FinishZ + 30f) break;
        }
        r.BallStruck -= onHit;
        Debug.Log($"SNOWBALLSHOT wrecking run: tree {(treeAt >= 0f)}, person {(personAt >= 0f)}, other {(otherAt >= 0f ? other : "none")}, bounced {(blockAt >= 0f)}");
    }
}
