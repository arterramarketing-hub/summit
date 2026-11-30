using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Summit;

/// <summary>
/// A windfall (Windfall), shot: ridden in on the snow at the typical speed with the chase camera (coming up to it, taken
/// onto it, half way up it, leaving its top, in the air, landed), and stills of it from up the hill, from beside it and
/// close on its buried end and on the crook that holds it.
/// LOG_SEED=seed, LOG_INDEX=which one on the mountain, LOG_OUT=dir. Batch: -executeMethod LogGrindShots.Shots (no -nographics: it renders).
/// </summary>
public static class LogGrindShots
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const int W = 590, H = 1280, OW = 1600, OH = 900;
    const float Dt = 1f / 120f;
    static SummitGame game; static Camera cam; static Rider r; static RiderBody body; static SlopeStreamer terrain; static Forest props;
    static DayNight dayNight; static Atmosphere atmo; static Weather weather; static ChaseCamera chase;
    static MethodInfo camStep, aLate;
    static RenderTexture rt, ort; static Texture2D tex, otex;
    static ParticleSystem[] bodyFx;

    public static void Shots()
    {
        SummitImport.EnsureSnowTextures(); SummitImport.EnsureSky(); SummitImport.EnsureBackdrop();
        EditorSceneManager.OpenScene("Assets/Summit/Summit.unity");
        string outDir = System.Environment.GetEnvironmentVariable("LOG_OUT") ?? "loggrind-shots";
        System.IO.Directory.CreateDirectory(outDir);
        TestPrefs.Pin();
        ShaderUtil.allowAsyncCompilation = false;
        Weather.TestChoice = 1;
        game = Object.FindFirstObjectByType<SummitGame>();
        TestBoot.Boot(game);
        T Get<T>(string f) => (T)typeof(SummitGame).GetField(f, NP).GetValue(game);
        r = game.rider; body = game.body; terrain = game.terrain; props = game.props;
        dayNight = game.dayNight; weather = Get<Weather>("weather");
        atmo = Object.FindFirstObjectByType<Atmosphere>();
        camStep = typeof(ChaseCamera).GetMethod("LateUpdate", NP); aLate = typeof(Atmosphere).GetMethod("LateUpdate", NP);
        Physics.simulationMode = SimulationMode.Script;
        int seed = int.TryParse(System.Environment.GetEnvironmentVariable("LOG_SEED"), out int ss) ? ss : 1000;
        int index = int.TryParse(System.Environment.GetEnvironmentVariable("LOG_INDEX"), out int ii) ? ii : 0;
        TestBoot.NewMountain(game, seed, terrain, props);
        typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
        r.input = null;
        cam = Camera.main; chase = cam.GetComponent<ChaseCamera>();
        if (chase == null) chase = Object.FindFirstObjectByType<ChaseCamera>();
        chase.enabled = false;
        rt = new RenderTexture(W, H, 24); tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        ort = new RenderTexture(OW, OH, 24); otex = new Texture2D(OW, OH, TextureFormat.RGB24, false);
        bodyFx = body.GetComponentsInChildren<ParticleSystem>(true);
        var dress = Object.FindFirstObjectByType<CourseDressing>();
        if (dress != null) { dress.target = null; dress.Rebuild(); }
        Show(1, 1.4f);
        _ = LiftLine.Lifts;
        var all = Windfall.Live;
        Debug.Log($"WSHOT seed{seed}: {all.Length} windfall(s)");
        if (all.Length == 0) { Leave(1); return; }
        var L = all[Mathf.Clamp(index, 0, all.Length - 1)];
        string id = $"{outDir}/s{seed}_log{L.id - Windfall.IdBase}";

        // ---- the stills (the ground, the trees and the dressing built round each view)
        var focus = new GameObject("WindfallShotFocus").transform;
        if (dress != null) dress.target = focus;
        terrain.target = focus; props.target = focus;
        Vector3 mid = (L.a + L.b) * 0.5f, dir = L.Dir;
        Vector3 sv = Vector3.Cross(Vector3.up, dir).normalized;
        Vector3 Ground(Vector3 p, float up) => new Vector3(p.x, Slope.DrawnHeight(p.x, p.z) + up, p.z);
        // from up the hill on its lane: 70 m, 40 m and 18 m above it, at a rider's eye height
        foreach (float d in new[] { 70f, 40f, 18f })
        {
            float z = L.a.z - d;
            Vector3 from = Ground(new Vector3(L.LineX(z) - L.side * 4f, 0f, z), 2.6f);
            Still(focus, dress, from, Vector3.Lerp(L.a, L.b, 0.55f) + Vector3.down * 0.5f, mid, $"{id}_still_above{d:0}.png", 60f);
        }
        // from beside it, on the piste's side, the whole of it
        Still(focus, dress, Ground(mid - sv * L.side * 17f - new Vector3(dir.x, 0f, dir.z) * 3f, 3.2f), mid + Vector3.down * 0.8f, mid, $"{id}_still_side.png", 50f);
        // from below, looking back up at its top end and the tree that holds it
        Still(focus, dress, Ground(L.b + new Vector3(dir.x, 0f, dir.z) * 11f - sv * L.side * 6f, 1.8f), L.a + dir * L.CrookAt + Vector3.up * 0.4f, mid, $"{id}_still_below.png", 50f);
        // close on its buried end, and on the crook
        Still(focus, dress, Ground(L.a - new Vector3(dir.x, 0f, dir.z) * 6.5f - sv * L.side * 3.4f, 1.7f), L.a - dir * 0.3f, mid, $"{id}_still_root.png", 50f);
        Still(focus, dress, Ground(L.a + dir * (L.CrookAt - 5.5f) - sv * L.side * 4.5f, 0f) + Vector3.up * (L.rise * 0.75f + 1.2f), L.a + dir * L.CrookAt + Vector3.up * 0.3f, mid, $"{id}_still_crook.png", 45f);
        Object.DestroyImmediate(focus.gameObject);

        // ---- the ride, with the chase camera
        if (dress != null) dress.target = r.transform;
        terrain.target = r.transform; props.target = r.transform;
        Ride(L, id, dress);
        Leave(0);
    }

    static void Still(Transform focus, CourseDressing dress, Vector3 from, Vector3 at, Vector3 round, string file, float fov)
    {
        focus.position = round;
        if (dress != null) dress.Prewarm();
        Surfaces.Step(round, 0f, 0f, true);
        terrain.Prewarm(); props.Prewarm();
        var q = Quaternion.LookRotation(at - from);
        cam.transform.SetPositionAndRotation(from, q);
        float was = cam.fieldOfView; cam.fieldOfView = fov;
        Air(0.5f, from, q);
        Grab(file, true);
        Grab(file, true);   // (the first frame drawn can come out without the snow's own look)
        cam.fieldOfView = was;
    }

    static void Ride(Windfall.Log L, string id, CourseDressing dress)
    {
        var f = L.Feature;
        float len = L.Length; Vector3 dir = L.Dir;
        float z0 = L.a.z - 60f, v = Lines.Speed;
        // (in from a metre and a half beside its line: taken onto it from the snow)
        System.Func<float, float> line = z => L.LineX(z) + (z < L.a.z ? -L.side * 1.4f : 0f);
        r.ResetAt(line(z0), z0); body.ResetVisual(); r.Begin();
        r.Body.linearVelocity = Vector3.ProjectOnPlane(Vector3.forward, Slope.Normal(r.X, z0)).normalized * v;
        terrain.Prewarm(); props.Prewarm(); Physics.SyncTransforms();
        if (dress != null) dress.Prewarm();
        chase.rider = r; chase.Snap();
        var took = new HashSet<string>();
        bool warmed = false, left = false, landed = false; float air = 0f, ground = 0f; int n = 0;
        bool locked = false; r.LockedOnto += g => { if (g.id == f.id) locked = true; };
        for (; n < 120 * 20 && r.Z < L.keepTo + 30f; n++)
        {
            r.Steer = CarveBot.Onto(r, line, 2.4f, 12f, 1.5f);
            if (!r.Airborne && !r.Grinding && !left) { var vel = r.Body.linearVelocity; if (vel.magnitude > 1f) r.Body.linearVelocity = vel.normalized * v; }
            bool was = r.Grinding;
            r.TestContacts(Dt);
            TestHarness.Step(r, body, Dt);
            if (n % 24 == 0) { terrain.Prewarm(); props.Prewarm(); if (dress != null) dress.Prewarm(); }
            if (n % 2 == 0)
            {
                body.Apply(2 * Dt);
                ChaseCamera.TestDt = 2 * Dt;
                camStep.Invoke(chase, null);
                Surfaces.Step(r.Body.position, r.RunNow, 2 * Dt, true);
                foreach (var ps in bodyFx) ps.Simulate(2 * Dt, false, false, false);
            }
            if (r.Crashed) { Debug.Log($"WSHOT {id}: crashed at z{r.Z:0}"); break; }
            if (was && !r.Grinding) left = true;
            if (left && r.Airborne) air += Dt;
            if (left && !r.Airborne) { landed = true; ground += Dt; }
            float s = Vector3.Dot(r.transform.position - f.a, dir);
            if (!warmed && r.Z > L.a.z - 55f) { Grab(id + "_warmup.png", false); System.IO.File.Delete(id + "_warmup.png"); warmed = true; }
            void Once(string key, bool when) { if (when && took.Add(key)) Grab($"{id}_ride_{key}.png", false); }
            Once("1far", r.Z > L.a.z - 48f);
            Once("2approach", r.Z > L.a.z - 24f);
            Once("3near", r.Z > L.a.z - 11f);
            Once("4on", r.Grinding && s > 2.5f);
            Once("5mid", r.Grinding && s > len * 0.5f);
            Once("6top", r.Grinding && s > len * 0.86f);
            Once("7launch", left && air > 0.2f);
            Once("8air", left && air > 0.62f);
            Once("9landed", landed && ground > 0.2f);
            if (landed && ground > 0.5f) break;
        }
        Debug.Log($"WSHOT {id}: rode to z{r.Z:0}, taken on from the snow={locked}, left its top={left}, {air:0.00} s up, landed={landed}");
    }

    static void Show(int choice, float clock)
    {
        Weather.TestChoice = choice; TimeOfDay.TestClock = clock;
        weather.Step(0f); dayNight.ApplyNow();
        foreach (var ps in Systems()) ps.Clear();
        if (choice == 1) Surfaces.Day = default;
    }

    static void Air(float seconds, Vector3 p, Quaternion q)
    {
        for (float t = 0f; t < seconds; t += 1f / 30f)
        {
            cam.transform.SetPositionAndRotation(p, q);
            TreeWind.Advance(1f / 30f, p);
            weather.Step(1f / 30f);
            aLate.Invoke(atmo, null);
            dayNight.ApplyNow();
            foreach (var ps in Systems()) ps.Simulate(1f / 30f, false, false, false);
        }
        cam.transform.SetPositionAndRotation(p, q);
    }

    static IEnumerable<ParticleSystem> Systems()
    {
        if (atmo != null) foreach (var ps in atmo.GetComponentsInChildren<ParticleSystem>()) yield return ps;
        foreach (var ps in weather.GetComponentsInChildren<ParticleSystem>(true)) yield return ps;
        foreach (var ps in cam.GetComponentsInChildren<ParticleSystem>()) yield return ps;
    }

    static void Grab(string file, bool wide)
    {
        typeof(Forest).GetMethod("Draw", NP)?.Invoke(props, null); CliffSpires.DrawNow();
        var t = wide ? ort : rt; var x = wide ? otex : tex;
        cam.targetTexture = t; cam.aspect = (float)t.width / t.height; cam.Render();
        RenderTexture.active = t; x.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); x.Apply();
        System.IO.File.WriteAllBytes(file, x.EncodeToPNG());
        cam.targetTexture = null; RenderTexture.active = null;
        Debug.Log("WSHOT-FILE " + file);
    }

    static void Leave(int code)
    {
        Weather.TestChoice = 1; TimeOfDay.TestClock = 1f + TimeOfDay.HeldAt;
        if (weather != null) { weather.Step(0f); dayNight.ApplyNow(); Object.DestroyImmediate(weather.gameObject); }
        TimeOfDay.TestClock = -1f; Weather.TestChoice = -1;
        ChaseCamera.TestDt = 0f;
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(code);
    }
}
