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
/// SNOWBALL_PART=look: the ball's look (snowlook), stills named 13-... (LookRun).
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
            else if (part == "look") LookRun(seed);
            else if (part == "cam") CamRun(seed);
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
        if (r.Snowball && r.BallDiameter > 0f && !close)
        {
            float share = SnowballTest.BallShare(cam.transform.position, cam.transform.rotation, cam.fieldOfView, r.BallCentre, r.BallRadius, out float top, out float mid);
            Debug.Log($"SNOWBALLSHOT view {name}: ball {r.BallDiameter:0.00} m fills {share * 100f:0}% of the width, its top {top * 100f:0}% and its middle {mid * 100f:0}% up the screen; lens {new Vector2(cam.transform.position.x - r.BallCentre.x, cam.transform.position.z - r.BallCentre.z).magnitude:0.0} m back, {cam.transform.position.y - (r.BallCentre.y - r.BallRadius):0.0} m over the snow under the ball, {cam.transform.position.y - Slope.Height(cam.transform.position.x, cam.transform.position.z):0.0} m over the snow under itself, {cam.fieldOfView:0} deg; the way ahead hidden behind the ball for {SnowballTest.HiddenAhead(cam.transform.position, r.BallCentre, r.BallRadius, r.TravelHeading):0} m; {r.Speed * 3.6f:0} km/h");
        }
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

    /// <summary>
    /// (snowlook) The ball's look, start to finish of one mixed run (SNOWBALL_PART=look; stills named 13-...): small and
    /// early, mid-run, huge near the bottom with what is stuck in it, close up, two frames a tenth of a second apart (it
    /// is seen turning), at night, a hit with the thing going into the ball, and the burst.
    /// </summary>
    static void LookRun(int seed)
    {
        SnowballTest.StartRun(seed, true);
        chase.Snap(); hud.Clear(); hud.SetAlpha(1f); meta.SetEndAlpha(0f);
        float hitAt = -1f, rotAt = -1f, burstAt = -1f, lateHitAt = -1f;
        System.Action<BallHit, Vector3, bool, float, int> onHit = (kind, at, broke, share, pts) =>
        {
            if (broke && hitAt < 0f && r.BallDiameter > 2.5f && kind != BallHit.Person) hitAt = clock;
            if (broke && lateHitAt < 0f && r.BallDiameter > 4.5f && (kind == BallHit.Fir || kind == BallHit.BigFir || kind == BallHit.YoungFir)) lateHitAt = clock;
            Debug.Log($"SNOWBALLSHOT look hit {kind}{(broke ? "" : " (too small)")} at z {at.z:0}, ball {r.BallDiameter:0.00} m, stuck {body.BallStuck.Count}");
        };
        r.BallStruck += onHit;
        var took = new HashSet<string>();
        bool Once(string key, bool when, bool close = false) { if (when && took.Add(key)) { Shot(key, close); return true; } return false; }
        void After(string key, float since, float wait, bool close = false) { if (since >= 0f && clock - since >= wait && took.Add(key)) Shot(key, close); }
        for (float t = 0f; t < 400f; t += Dt)
        {
            float along = r.Z / Slope.FinishZ;
            // (wrecking all the way but the last of it: things to stick in the ball, and a big ball still)
            var line = along > 0.25f && along < 0.62f ? SnowballTest.Line.Wreck : SnowballTest.Line.Clean;
            r.Steer = r.Crashed ? 0f : SnowballTest.Steer(line, t, r.Body.position);
            if (r.Crashed && burstAt < 0f && r.CanGetUp) r.RequestUp = true;
            Step();
            bool up = !r.Airborne && !r.Crashed;
            Once("13-01-small-early", t > 3.5f && up);
            Once("13-01b-small-close", t > 5f && up, true);
            Once("13-02-mid-run", along > 0.42f && up);
            Once("13-04-close-up-surface", along > 0.6f && up, true);
            Once("13-04b-three-quarters", along > 0.75f && up);
            if (Once("13-05a-rolling-frame-1", along > 0.5f && up && r.Speed > 12f)) rotAt = clock;
            After("13-05b-rolling-frame-2-0.1s-later", rotAt, 0.1f);
            After("13-05c-rolling-frame-3-0.2s-later", rotAt, 0.2f);
            After("13-07-hit-embedding", hitAt, 0.12f);
            After("13-07b-hit-0.5s-later", hitAt, 0.5f);
            After("13-07c-big-hit", lateHitAt, 0.15f);
            After("13-07d-big-hit-close", lateHitAt, 0.4f, true);
            if (along > 0.78f && up && took.Add("night"))
            {
                TimeOfDay.TestClock = 3.4f; game.dayNight.ApplyNow();
                Shot("13-06-night"); Shot("13-06b-night-close", true);
                for (int i = 0; i < 12; i++) Step();
                Shot("13-06c-night-0.1s-later");
                TimeOfDay.TestClock = 1.4f; game.dayNight.ApplyNow();
            }
            Once("13-03-huge-near-bottom", along > 0.93f && up);
            Once("13-03b-huge-close", along > 0.935f && up, true);
            if (along > 0.955f && up && burstAt < 0f)
            {
                // the burst, as a hit that takes the last of it does it
                Debug.Log($"SNOWBALLSHOT look: bursting a {r.BallDiameter:0.00} m ball with {body.BallStuck.Count} thing(s) stuck in it (stuck {body.BallStuck.Stuck}, buried {body.BallStuck.Buried}, made way {body.BallStuck.Replaced}, thrown {body.BallStuck.Thrown} this run), dirt {body.BallDirt:0.00}, craggy {body.BallCraggy:0.00}");
                typeof(Rider).GetMethod("BallLose", NP).Invoke(r, new object[] { 0.9999f });
                burstAt = clock;
            }
            After("13-08-burst", burstAt, 0.1f); After("13-08b-burst-0.35s-later", burstAt, 0.35f);
            if (burstAt >= 0f && clock - burstAt > 0.6f) break;
            if (up && r.Z > Slope.FinishZ + 30f) break;
        }
        r.BallStruck -= onHit;
        Debug.Log($"SNOWBALLSHOT look run done: {took.Count} stills");
        // and the clean line: as big as a run gets, and what the camera shows ahead of it
        SnowballTest.StartRun(seed, false);
        chase.Snap(); hud.Clear(); hud.SetAlpha(1f); meta.SetEndAlpha(0f);
        for (float t = 0f; t < 400f; t += Dt)
        {
            float along = r.Z / Slope.FinishZ;
            r.Steer = r.Crashed ? 0f : SnowballTest.Steer(SnowballTest.Line.Clean, t, r.Body.position);
            if (r.Crashed && r.CanGetUp) r.RequestUp = true;
            Step();
            bool up = !r.Airborne && !r.Crashed;
            Once("13-09a-clean-run-two-thirds", along > 0.66f && up);
            Once("13-09b-clean-run-biggest", along > 0.955f && up);
            Once("13-09c-clean-run-biggest-slow-turn", along > 0.985f && up);
            if (up && r.Z > Slope.FinishZ + 30f) break;
        }
    }

    /// <summary>
    /// (snowcam) The chase view of the ball as it grows (SNOWBALL_PART=cam; stills named 14-...): the clean line at 1,
    /// 2.5, 4 and 6 m, at night, and at the two places 13-09b and 13-09c were taken (7.6 and 7.8 m); then the same line
    /// with the ball made as big as it gets half way down, and a big loss off it. SNOWBALL_CAMOLD=1: the view as it
    /// was, the stills named ...-before.
    /// </summary>
    static void CamRun(int seed)
    {
        bool old = System.Environment.GetEnvironmentVariable("SNOWBALL_CAMOLD") == "1";
        ChaseCamera.BallOwn = !old;
        string end = old ? "-before" : "";
        var took = new HashSet<string>();
        bool Once(string key, bool when) { if (when && took.Add(key)) { Shot(key + end); return true; } return false; }
        void After(string key, float since, float wait) { if (since >= 0f && clock - since >= wait && took.Add(key)) Shot(key + end); }
        SnowballTest.StartRun(seed, false);
        chase.Snap(); hud.Clear(); hud.SetAlpha(1f); meta.SetEndAlpha(0f);
        for (float t = 0f; t < 400f; t += Dt)
        {
            float along = r.Z / Slope.FinishZ, d = r.BallDiameter;
            r.Steer = r.Crashed ? 0f : SnowballTest.Steer(SnowballTest.Line.Clean, t, r.Body.position);
            if (r.Crashed && r.CanGetUp) r.RequestUp = true;
            Step();
            bool up = !r.Airborne && !r.Crashed;
            Once("14-01-ball-1.0m", d >= 1f && up);
            Once("14-02-ball-2.5m", d >= 2.5f && up);
            Once("14-03-ball-4.0m", d >= 4f && up);
            Once("14-04-ball-6.0m", d >= 6f && up);
            if (d >= 6.6f && up && took.Add("night"))
            {
                TimeOfDay.TestClock = 3.4f; game.dayNight.ApplyNow();
                Shot("14-05-night-6.6m" + end);
                TimeOfDay.TestClock = 1.4f; game.dayNight.ApplyNow();
            }
            Once("14-06-ball-7.6m-where-13-09b-was", along > 0.955f && up);
            Once("14-07-ball-7.8m-where-13-09c-was", along > 0.985f && up);
            if (up && r.Z > Slope.FinishZ + 30f) break;
        }
        // as big as it gets, and a big loss off it
        SnowballTest.StartRun(seed, false);
        chase.Snap(); hud.Clear(); hud.SetAlpha(1f); meta.SetEndAlpha(0f);
        float capAt = -1f, lossAt = -1f;
        for (float t = 0f; t < 400f; t += Dt)
        {
            float along = r.Z / Slope.FinishZ;
            r.Steer = r.Crashed ? 0f : SnowballTest.Steer(SnowballTest.Line.Clean, t, r.Body.position);
            Step();
            bool up = !r.Airborne && !r.Crashed;
            if (capAt < 0f && along > 0.5f && up) { r.SetBall(Snowballs.MaxDiameter - 0.05f); capAt = clock; }
            After("14-08-ball-at-the-cap-9.4m", capAt, 4f);
            if (capAt >= 0f && lossAt < 0f && clock - capAt > 4.5f && up)
            {
                float was = r.BallDiameter;
                typeof(Rider).GetMethod("BallLose", NP).Invoke(r, new object[] { 0.45f });
                Debug.Log($"SNOWBALLSHOT cam: a big loss, {was:0.00} m to {r.BallDiameter:0.00} m");
                lossAt = clock;
            }
            After("14-09a-big-loss-0.1s-after", lossAt, 0.1f); After("14-09b-big-loss-0.5s-after", lossAt, 0.5f); After("14-09c-big-loss-1.5s-after", lossAt, 1.5f);
            if (lossAt >= 0f && clock - lossAt > 1.6f) break;
            if (r.Crashed || r.Z > Slope.FinishZ) break;
        }
        ChaseCamera.BallOwn = true;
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
