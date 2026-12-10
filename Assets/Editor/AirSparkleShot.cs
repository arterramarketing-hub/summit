using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Summit;

/// <summary>
/// A kicker hit at speed and the air off it, from the chase camera at phone size, as the phone draws it: the rider's
/// own spray, SnowFX's systems, the weather and the atmosphere all stepped each frame. Midday on a clear day (where the
/// snow's old glints were strongest), on the groomed run, in powder and on ice on the snowboard, and on skis. Each case:
/// the lip, then four moments in the air, each with a 2x crop of the snow round and behind the rider. At the second
/// moment in the air the frame is drawn again with SnowFX's systems, the rider's spray and the weather's particles each
/// left out, and SnowFX's alone on black; the log says how many pixels each changed (what in the air is which), and
/// what twinkle (_Sparkle) the rider's spray materials carry.
/// (Where SnowFX still has its glints, Sprinkle and glintRate, they are stepped as its LateUpdate did, found by
/// reflection: so the tool shoots the code from before they went too, for before/after stills.)
/// Batch: -executeMethod AirSparkleShot.Run -logFile x.log   (no -nographics: it renders)
/// Writes into $AIRSPARK_OUT (or AirSparkleShots/), names suffixed by $AIRSPARK_TAG (e.g. "-before"; none by default).
/// $AIRSPARK_FULL=1: the phone's full 1179 x 2556 (else half that). $AIRSPARK_ONLY: one case by name.
/// </summary>
public static class AirSparkleShot
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    static readonly bool Full = System.Environment.GetEnvironmentVariable("AIRSPARK_FULL") == "1";
    static readonly int W = Full ? 1179 : 590, H = Full ? 2556 : 1278;
    const float Dt = 1f / 60f;
    static SummitGame game; static Camera cam; static Rider rider; static RiderBody body; static SlopeStreamer terrain; static Forest props;
    static DayNight dayNight; static Atmosphere atmo; static Weather weather; static ChaseCamera chase; static SnowFX fx;
    static MethodInfo camStep, aLate, sprinkle; static FieldInfo glintRate;
    static string outDir, tag;
    static float glintCarry;

    public static void Run()
    {
        SummitImport.EnsureSky(); SummitImport.EnsureBackdrop(); CampAssets.Ensure();
        EditorSceneManager.OpenScene("Assets/Summit/Summit.unity");
        outDir = System.Environment.GetEnvironmentVariable("AIRSPARK_OUT") ?? "AirSparkleShots";
        tag = System.Environment.GetEnvironmentVariable("AIRSPARK_TAG") ?? "";
        Directory.CreateDirectory(outDir);
        TestPrefs.Pin();
        ShaderUtil.allowAsyncCompilation = false;
        Weather.TestChoice = 1;   // CLEAR
        game = Object.FindFirstObjectByType<SummitGame>();
        TestBoot.Boot(game);
        T Get<T>(string f) => (T)typeof(SummitGame).GetField(f, NP).GetValue(game);
        rider = game.rider; body = game.body; terrain = game.terrain; props = game.props;
        dayNight = game.dayNight; weather = Get<Weather>("weather"); fx = Get<SnowFX>("fx");
        cam = Camera.main; chase = cam.GetComponent<ChaseCamera>(); atmo = Object.FindFirstObjectByType<Atmosphere>();
        camStep = typeof(ChaseCamera).GetMethod("LateUpdate", NP); aLate = typeof(Atmosphere).GetMethod("LateUpdate", NP);
        sprinkle = typeof(SnowFX).GetMethod("Sprinkle"); glintRate = typeof(SnowFX).GetField("glintRate");
        cam.aspect = W / (float)H;
        Physics.simulationMode = SimulationMode.Script;
        typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
        rider.input = null;

        TimeOfDay.TestClock = 1.4f;   // midday
        weather.Step(0f);
        for (int i = 0; i < 30; i++) Frame(1f / 30f);
        dayNight.ApplyNow();
        Debug.Log($"AIRSPARK snowfx: {(sprinkle != null ? $"glints, rate {(float)glintRate.GetValue(fx):0.00}" : "no glints")}; systems {Names(fx.GetComponentsInChildren<ParticleSystem>(true))}");

        Slope.NextKicker(Course.First + 300f, out Vector3 kick);
        string only = System.Environment.GetEnvironmentVariable("AIRSPARK_ONLY");
        var cases = new (string name, Snow snow, RideKind ride)[]
        {
            ("groomed", Snow.Corduroy, RideKind.Snowboard), ("powder", Snow.Powder, RideKind.Snowboard),
            ("ice", Snow.Ice, RideKind.Snowboard), ("skis", Snow.Corduroy, RideKind.Skis),
        };
        foreach (var (name, snow, ride) in cases)
        {
            if (!string.IsNullOrEmpty(only) && !name.StartsWith(only)) continue;
            body.SetRide(ride);
            Surfaces.Force = SnowMix.Only(snow);
            Case(name, kick);
        }
        body.SetRide(RideKind.Snowboard);
        Surfaces.Force = null;

        ChaseCamera.TestDt = 0f;
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TimeOfDay.TestClock = -1f;
        TestPrefs.Restore();
        TestHarness.Exit(0);
    }

    static string Names(IEnumerable<ParticleSystem> all) { var s = new List<string>(); foreach (var ps in all) s.Add(ps.name); return string.Join(" ", s); }

    static IEnumerable<ParticleSystem> World()
    {
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true)) yield return ps;
        foreach (var ps in atmo.GetComponentsInChildren<ParticleSystem>(true)) yield return ps;
        if (weather != null) foreach (var ps in weather.GetComponentsInChildren<ParticleSystem>(true)) yield return ps;
        foreach (var ps in cam.GetComponentsInChildren<ParticleSystem>(true)) yield return ps;
    }

    /// <summary>One frame of the world round the rider: wind, weather, atmosphere, light, any glints (as SnowFX.LateUpdate did), every particle moved on.</summary>
    static void Frame(float dt)
    {
        TreeWind.Advance(dt, cam.transform.position);
        weather.Step(dt);
        aLate.Invoke(atmo, null);
        dayNight.ApplyNow();
        if (sprinkle != null && dt > 0f && dt < 0.1f)
        {
            glintCarry += dt * 420f * (float)glintRate.GetValue(fx);
            int n = (int)glintCarry; glintCarry -= n;
            sprinkle.Invoke(fx, new object[] { n });
        }
        foreach (var ps in World()) ps.Simulate(dt, false, false, false);
    }

    static void Case(string name, Vector3 kick)
    {
        float V = 22f, z0 = kick.z - 45f, x0 = kick.x;
        rider.ResetAt(x0, z0); body.ResetVisual(); rider.Begin();
        rider.Heading = 0f; rider.Steer = 0f;
        rider.Body.linearVelocity = Vector3.ProjectOnPlane(Vector3.forward, Slope.Normal(x0, z0)).normalized * V;
        terrain.Prewarm(); props.Prewarm(); Physics.SyncTransforms();
        chase.rider = rider; chase.Snap();
        foreach (var ps in body.GetComponentsInChildren<ParticleSystem>(true)) ps.Clear(true);
        foreach (var ps in World()) ps.Clear(true);
        ChaseCamera.TestDt = Dt;
        float upAt = -1f, maxAir = 0f; bool lip = false; int air = 0;
        float[] moments = { 0.15f, 0.3f, 0.45f, 0.6f };
        for (int n = 0; n < 60 * 9; n++)
        {
            float t = n * Dt;
            rider.Steer = !rider.Airborne && upAt < 0f ? Mathf.Clamp((kick.x - rider.transform.position.x) * 0.08f - rider.Heading * 1.2f, -1f, 1f) : 0f;
            if (!rider.Airborne && rider.Speed > V * 1.1f) rider.Body.linearVelocity *= V * 1.1f / rider.Speed;
            TestHarness.Step(rider, body, Dt);
            if (n % 20 == 0) { terrain.Prewarm(); props.Prewarm(); }
            body.Apply(Dt);
            camStep.Invoke(chase, null);
            Surfaces.Step(rider.Body.position, rider.RunNow, Dt, true);
            foreach (var ps in body.GetComponentsInChildren<ParticleSystem>(true)) ps.Simulate(Dt, false, false, false);
            Frame(Dt);

            if (!lip && rider.Z > kick.z - 2.5f && !rider.Airborne) { lip = true; Shoot($"{name}-0-lip"); }
            if (rider.Airborne && upAt < 0f && rider.Z > kick.z - 3f) { upAt = t; Debug.Log($"AIRSPARK {name}: off the lip at z {rider.Z:0.0}, {rider.Speed * 3.6f:0} km/h"); }
            if (rider.Airborne) maxAir = Mathf.Max(maxAir, rider.AboveGround);
            if (upAt >= 0f && air < moments.Length && t - upAt >= moments[air])
            {
                if (rider.Airborne)
                {
                    string f = $"{name}-{air + 1}-air-{moments[air]:0.00}s";
                    Shoot(f);
                    if (air == 1) Isolate(f);
                }
                air++;
            }
            if (upAt >= 0f && (air >= moments.Length || (!rider.Airborne && t - upAt > 0.3f))) break;
        }
        Debug.Log($"AIRSPARK {name}: z {rider.Z:0}, {rider.Speed * 3.6f:0} km/h, crashed {rider.Crashed}, highest {maxAir:0.0} m over the snow, took off {(upAt >= 0f ? "yes" : "NO")}");
    }

    /// <summary>The same frame again with each source left out: how many pixels it changed, all and the bright ones.</summary>
    static void Isolate(string baseName)
    {
        var full = Grab();
        var fxR = new List<Renderer>(); var sprayR = new List<Renderer>(); var airR = new List<Renderer>();
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true)) fxR.Add(ps.GetComponent<Renderer>());
        foreach (var ps in body.GetComponentsInChildren<ParticleSystem>(true)) sprayR.Add(ps.GetComponent<Renderer>());
        foreach (var ps in atmo.GetComponentsInChildren<ParticleSystem>(true)) airR.Add(ps.GetComponent<Renderer>());
        if (weather != null) foreach (var ps in weather.GetComponentsInChildren<ParticleSystem>(true)) airR.Add(ps.GetComponent<Renderer>());
        foreach (var (what, rs) in new[] { ("snowfx", fxR), ("spray", sprayR), ("weather", airR) })
        {
            foreach (var r in rs) r.enabled = false;
            var img = Grab();
            foreach (var r in rs) r.enabled = true;
            int diff = 0, bright = 0;
            for (int i = 0; i < full.Length; i++)
            {
                float d = Mathf.Abs(full[i].r - img[i].r) + Mathf.Abs(full[i].g - img[i].g) + Mathf.Abs(full[i].b - img[i].b);
                if (d > 0.06f) diff++;
                if (d > 0.06f && full[i].grayscale > img[i].grayscale + 0.08f) bright++;
            }
            Debug.Log($"AIRSPARK isolate {baseName} without {what}: {diff} pixels differ, {bright} of them brighter with it ({rs.Count} renderers)");
        }
        // SnowFX's systems alone, on black: where they are and how big
        int mask = cam.cullingMask; var clear = cam.clearFlags; var bg = cam.backgroundColor;
        var lay = new List<int>(); foreach (var r in fxR) { lay.Add(r.gameObject.layer); r.gameObject.layer = 31; }
        cam.cullingMask = 1 << 31; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        var alone = Grab();
        for (int i = 0; i < fxR.Count; i++) fxR[i].gameObject.layer = lay[i];
        cam.cullingMask = mask; cam.clearFlags = clear; cam.backgroundColor = bg;
        int lit = 0; foreach (var c in alone) if (c.grayscale > 0.1f) lit++;
        Save($"{baseName}-snowfx-alone", alone, false);
        int fxN = 0; foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true)) fxN += ps.particleCount;
        int sp = 0; foreach (var ps in body.GetComponentsInChildren<ParticleSystem>(true)) sp += ps.particleCount;
        var tw = new List<string>();
        foreach (var r in sprayR) { var m = r.sharedMaterial; if (m != null && m.HasProperty("_Sparkle")) tw.Add($"{r.name} {m.GetFloat("_Sparkle"):0.00}"); }
        Debug.Log($"AIRSPARK isolate {baseName}: SnowFX alone lights {lit} pixels ({fxN} particles alive); the rider's spray {sp} alive, its twinkle (_Sparkle): {string.Join(", ", tw)}");
    }

    static Color[] Grab()
    {
        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt; cam.aspect = W / (float)H;
        var skins = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None);
        var baked = new List<GameObject>();
        foreach (var sk in skins)
        {
            if (!sk.enabled || !sk.gameObject.activeInHierarchy) continue;
            var m = new Mesh(); sk.BakeMesh(m);
            var g = new GameObject("b", typeof(MeshFilter), typeof(MeshRenderer));
            g.layer = sk.gameObject.layer;
            g.GetComponent<MeshFilter>().sharedMesh = m; g.GetComponent<MeshRenderer>().sharedMaterials = sk.sharedMaterials;
            g.transform.SetPositionAndRotation(sk.transform.position, sk.transform.rotation);
            sk.enabled = false; baked.Add(g);
        }
        cam.Render();
        foreach (var g in baked) Object.DestroyImmediate(g);
        foreach (var sk in skins) sk.enabled = true;
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        var px = tex.GetPixels();
        Object.DestroyImmediate(tex);
        cam.targetTexture = null; RenderTexture.active = null; rt.Release();
        return px;
    }

    /// <summary>The frame, and a 2x crop of the snow round and behind the rider (from just above them down toward the camera).</summary>
    static void Save(string name, Color[] px, bool crop = true)
    {
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.SetPixels(px); tex.Apply();
        File.WriteAllBytes(Path.Combine(outDir, $"{name}{tag}.png"), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        if (!crop) return;
        cam.aspect = W / (float)H;
        Vector3 s = cam.WorldToViewportPoint(rider.transform.position);
        int cw = W / 2, ch = W / 2;
        int cx = Mathf.Clamp(Mathf.RoundToInt(s.x * W) - cw / 2, 0, W - cw), cy = Mathf.Clamp(Mathf.RoundToInt(s.y * H) - ch * 3 / 4, 0, H - ch);
        var c = new Texture2D(cw * 2, ch * 2, TextureFormat.RGB24, false);
        for (int y = 0; y < ch * 2; y++)
            for (int x = 0; x < cw * 2; x++)
                c.SetPixel(x, y, px[(cy + y / 2) * W + cx + x / 2]);
        c.Apply();
        File.WriteAllBytes(Path.Combine(outDir, $"{name}-crop{tag}.png"), c.EncodeToPNG());
        Object.DestroyImmediate(c);
    }

    static void Shoot(string name)
    {
        Save(name, Grab());
        Debug.Log($"AIRSPARK wrote {name}{tag}: rider {rider.AboveGround:0.0} m over the snow, {rider.Speed * 3.6f:0} km/h");
    }
}
