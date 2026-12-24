using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Summit;

/// <summary>
/// The heat audit's checks (auditheat):
///   - Heat: each level forced in turn changes the live pipeline asset, the bloom, the lens pass, the snowfall and the
///     frame cap as it should, and Nominal puts every value back exactly; the hysteresis (hotter at once, cooler only
///     after Heat.CoolHold s, no flapping); SUMMIT_THERMAL's spellings.
///   - FramePace: 30 at the start page, paused, in the closet and on the end screen; 60 riding; the heat's 30 cap wins
///     while riding.
///   - Bystanders' ragdolls (a lift's people knocked over): cheap solver settings, no interpolation far from the camera,
///     no more than the cap tumbling at once, and no physics parts left on them once they are up; the hero's unchanged.
///   - LiftEnds' line of sight: still right (a person in view is seen, one behind the camera is not), asked only every
///     LiftEnds.SightEvery s per person, and the coarser sampling agrees with the old one.
/// Batch: -executeMethod ThermalTest.Run. Log lines: HEAT, HEAT-FAIL, last "HEAT done: N checks, M failure(s)".
/// Shots (with the GPU: no -nographics): -executeMethod ThermalTest.Shots (HEAT_OUT=dir): the same riding view at
/// Nominal and at Serious, the bloom as it was (half size, 6 passes) and now (quarter, 4), and the low sun with the
/// terrain's chunks casting shadows and not.
/// </summary>
public static class ThermalTest
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const BindingFlags NPS = BindingFlags.NonPublic | BindingFlags.Static;
    static int checks, fails;
    static void Check(string what, bool ok, string detail = "")
    {
        checks++;
        if (!ok) fails++;
        Debug.Log((ok ? "HEAT ok   " : "HEAT-FAIL ") + what + (detail.Length > 0 ? "  (" + detail + ")" : ""));
    }

    public static void Run()
    {
        var game = TestHarness.Boot();
        Physics.simulationMode = SimulationMode.Script;
        game.rider.input = null;
        try
        {
            HeatLevels(game);
            Hysteresis();
            Pace(game);
            Bystanders(game);
            Sight(game);
        }
        catch (System.Exception e) { Check("exception " + e, false); }
        Heat.Force(null); Heat.Restore();
        Ragdoll.BystanderCap = 6;
        Debug.Log($"HEAT done: {checks} checks, {fails} failure(s)");
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    static UniversalRenderPipelineAsset Asset => (QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;

    struct Snap { public float scale, shadow; public int msaa, cascades, bloomIter, snowCap, fps; public bool bloomOver, lensOff; public float heatSnow; }
    static Snap Take(Bloom bloom, Atmosphere atmo)
    {
        var a = Asset;
        var snow = atmo != null ? atmo.transform.Find("Snowfall") : null;
        return new Snap
        {
            scale = a.renderScale, shadow = a.shadowDistance, msaa = a.msaaSampleCount, cascades = a.shadowCascadeCount,
            bloomIter = bloom != null ? bloom.maxIterations.value : -1, bloomOver = bloom != null && bloom.maxIterations.overrideState,
            lensOff = LensFX.HeatOff, heatSnow = atmo != null ? atmo.HeatSnow : -1f,
            snowCap = snow != null ? snow.GetComponent<ParticleSystem>().main.maxParticles : -1, fps = Application.targetFrameRate,
        };
    }
    static string Show(Snap s) => $"scale {s.scale:0.00}, msaa {s.msaa}, shadows {s.shadow:0} m x{s.cascades}, bloom passes {s.bloomIter}, lens off {s.lensOff}, snow x{s.heatSnow:0.0} cap {s.snowCap}, fps {s.fps}";

    // ---------------------------------------------------------------- the levels

    static void HeatLevels(SummitGame game)
    {
        Check("Heat built with the game", Heat.Instance != null);
        Check("an URP asset is live", Asset != null);
        var post = (VolumeProfile)typeof(SummitGame).GetField("post", NP).GetValue(game);
        Bloom bloom = null; if (post != null) post.TryGet(out bloom);
        var atmo = Object.FindFirstObjectByType<Atmosphere>();
        Check("the post profile has its bloom", bloom != null);
        FramePace.Set(false);
        var nom = Take(bloom, atmo);
        Debug.Log($"HEAT nominal ({Asset.name}): {Show(nom)}; bloom downscale {(bloom != null ? bloom.downscale.value.ToString() : "-")}");
        Check("nominal: the bloom starts at quarter size with 4 passes", bloom != null && bloom.downscale.value == BloomDownscaleMode.Quarter && bloom.maxIterations.value == 4);
        Check("nominal: Heat at Nominal, the lens pass on, the full snowfall, 60 fps",
              Heat.Level == HeatLevel.Nominal && !nom.lensOff && nom.heatSnow == 1f && nom.snowCap == Heat.SnowCapNominal && nom.fps == 60, Show(nom));

        Heat.Force(HeatLevel.Fair);
        var f = Take(bloom, atmo);
        Debug.Log("HEAT fair: " + Show(f));
        Check("fair: render scale 0.7 (or the nominal, if lower), MSAA 2x at most, shadows as nominal, fewer bloom passes",
              Mathf.Approximately(f.scale, Mathf.Min(nom.scale, 0.7f)) && f.msaa == Mathf.Min(nom.msaa, 2) && f.shadow == nom.shadow && f.cascades == nom.cascades &&
              f.bloomIter == Mathf.Min(nom.bloomIter, 3) && !f.lensOff && f.heatSnow == 1f && f.fps == 60, Show(f));

        Heat.Force(HeatLevel.Serious);
        var s = Take(bloom, atmo);
        Debug.Log("HEAT serious: " + Show(s));
        Check("serious: render scale 0.6, no MSAA, shadows to 50 m in one cascade, no lens pass, half the snowfall, 60 fps",
              Mathf.Approximately(s.scale, Mathf.Min(nom.scale, 0.6f)) && s.msaa == 1 && s.shadow == Mathf.Min(nom.shadow, 50f) && s.cascades == 1 &&
              s.lensOff && s.heatSnow == 0.5f && s.snowCap == Heat.SnowCapNominal / 2 && s.fps == 60, Show(s));

        Heat.Force(HeatLevel.Critical);
        var c = Take(bloom, atmo);
        Debug.Log("HEAT critical: " + Show(c));
        Check("critical: as serious, and 30 fps", c.scale == s.scale && c.msaa == s.msaa && c.shadow == s.shadow && c.cascades == s.cascades && c.lensOff && c.heatSnow == 0.5f && c.fps == 30 && FramePace.HeatCap == 30, Show(c));

        Heat.Force(HeatLevel.Nominal);
        var back = Take(bloom, atmo);
        Debug.Log("HEAT back to nominal: " + Show(back));
        Check("nominal again: every value exactly as it was", back.scale == nom.scale && back.msaa == nom.msaa && back.shadow == nom.shadow && back.cascades == nom.cascades &&
              back.bloomIter == nom.bloomIter && back.bloomOver == nom.bloomOver && back.lensOff == nom.lensOff && back.heatSnow == nom.heatSnow &&
              back.snowCap == nom.snowCap && back.fps == nom.fps && FramePace.HeatCap == 0, Show(back));

        // straight from Critical to Nominal by Restore (as quitting does)
        Heat.Force(HeatLevel.Critical); Heat.Restore();
        var r = Take(bloom, atmo);
        Check("Restore (quit) from critical: every value exactly as it was", r.scale == nom.scale && r.msaa == nom.msaa && r.shadow == nom.shadow && r.cascades == nom.cascades &&
              r.bloomIter == nom.bloomIter && r.lensOff == nom.lensOff && r.snowCap == nom.snowCap && r.fps == nom.fps, Show(r));
        Heat.Force(null);

        // the environment variable's spellings
        var parse = typeof(Heat).GetMethod("ParseEnv", NPS);
        string was = System.Environment.GetEnvironmentVariable("SUMMIT_THERMAL");
        bool ok = true; string got = "";
        foreach (var (v, want) in new (string, int?)[] { ("nominal", 0), ("fair", 1), ("serious", 2), ("Critical", 3), ("2", 2), ("", null), ("hot", null) })
        {
            System.Environment.SetEnvironmentVariable("SUMMIT_THERMAL", v);
            var g = (int?)parse.Invoke(null, null);
            got += $"{v}={(g.HasValue ? g.Value.ToString() : "-")} ";
            if (g != want) ok = false;
        }
        System.Environment.SetEnvironmentVariable("SUMMIT_THERMAL", was);
        Check("SUMMIT_THERMAL reads nominal/fair/serious/critical and 0..3", ok, got.Trim());
    }

    static void Hysteresis()
    {
        var h = Heat.Instance;
        Heat.Force(null);
        h.Step(0, 3f);
        Check("following the phone: nominal while it says nominal", Heat.Level == HeatLevel.Nominal);
        h.Step(2, 3f);
        Check("hotter: straight to serious", Heat.Level == HeatLevel.Serious);
        // flapping between fair and serious: stays at serious
        bool held = true;
        for (int i = 0; i < 20; i++) { h.Step(i % 2 == 0 ? 1 : 2, 3f); if (Heat.Level != HeatLevel.Serious) held = false; }
        Check("flapping between fair and serious: quality stays at serious", held, Heat.Level.ToString());
        float t = 0f;
        while (Heat.Level == HeatLevel.Serious && t < 120f) { h.Step(0, 3f); t += 3f; }
        Check($"cooler: one step back up only after {Heat.CoolHold:0} s", Heat.Level == HeatLevel.Fair && t >= Heat.CoolHold - 0.01f, $"{Heat.Level} after {t:0} s");
        t = 0f;
        while (Heat.Level == HeatLevel.Fair && t < 120f) { h.Step(0, 3f); t += 3f; }
        Check("and the next after as long again", Heat.Level == HeatLevel.Nominal && t >= Heat.CoolHold - 0.01f, $"{Heat.Level} after {t:0} s");
        h.Step(3, 3f);
        Check("critical: at once", Heat.Level == HeatLevel.Critical && Application.targetFrameRate == 30);
        Heat.Restore();
    }

    // ---------------------------------------------------------------- 30 in the menus, 60 with the camera moving

    static void Pace(SummitGame game)
    {
        var T = typeof(SummitGame);
        void Call(string m, params object[] a)
        {
            foreach (var mi in T.GetMethods(NP)) if (mi.Name == m && mi.GetParameters().Length == a.Length) { mi.Invoke(game, a); return; }
            throw new System.Exception("no " + m);
        }
        var stateF = T.GetField("state", NP);
        void State(string s) => stateF.SetValue(game, System.Enum.Parse(stateF.FieldType, s));
        int Frame() { FramePace.Set(game.InMenu); return Application.targetFrameRate; }   // (what SummitGame.Update does each frame)

        Call("ToRiding");
        Check("riding: 60 fps", Frame() == 60, Application.targetFrameRate.ToString());
        Call("SetPaused", true);
        Check("paused: 30 fps, at once", Application.targetFrameRate == 30 && game.InMenu, Application.targetFrameRate.ToString());
        Call("SetPaused", false);
        Check("resumed: 60 fps, at once", Application.targetFrameRate == 60, Application.targetFrameRate.ToString());
        State("Buried");
        Check("the end screen: 30 fps", Frame() == 30);
        State("Title");
        Check("the start page: 30 fps", Frame() == 30);
        State("Arrive");
        Check("on the lift up: 60 fps", Frame() == 60);
        State("Hub");
        Check("walking the camp: 60 fps", Frame() == 60);
        var closet = Object.FindFirstObjectByType<ClosetStage>();
        if (closet != null)
        {
            closet.Show(RideKind.Snowboard);
            Check("the closet: 30 fps", Frame() == 30);
            closet.Hide();
            Check("out of the closet: 60 fps", Frame() == 60);
        }
        else Check("the closet is there", false);
        State("Riding");
        Heat.Force(HeatLevel.Critical);
        Check("hot (critical) and riding: 30 (the lower wins)", Frame() == 30);
        State("Title");
        Check("hot and on the start page: 30", Frame() == 30);
        Heat.Force(HeatLevel.Nominal); Heat.Force(null);
        State("Riding");
        Check("cool again, riding: 60", Frame() == 60);
        Call("ToReady");
    }

    // ---------------------------------------------------------------- bystanders' ragdolls

    static LiftEnds.End NearStation(LiftEnds ends, Summit.Rider rider, out Vector3 eye)
    {
        LiftEnds.End best = null; int most = -1; eye = default;
        foreach (var e in ends.Ends)
        {
            if (e.top) continue;
            var at = e.st + e.side * 14f + Vector3.up * 3f;
            rider.ResetAt(e.st.x, e.st.z);
            ends.Prewarm(at, 1f);
            if (e.root == null) continue;
            int n = 0;
            foreach (var a in ends.Shown()) if (a.end == e && a.hit != null && a.hit.enabled && a.down == null) n++;
            if (n > most) { most = n; best = e; eye = at; }
        }
        if (best != null) { rider.ResetAt(best.st.x, best.st.z); ends.Prewarm(eye, 1f); }
        return best;
    }

    static void Bystanders(SummitGame game)
    {
        var ends = LiftEnds.Instance;
        if (ends == null) { Check("LiftEnds is there", false); return; }
        var hero = game.body.RagdollForTest;
        var hp = hero != null ? hero.Pelvis : null;
        Check("the hero's body: 16/8 solver passes, continuous collision (unchanged; smoothed once thrown, as before)",
              hero != null && !hero.Bystander && hp != null && hp.solverIterations == 16 && hp.solverVelocityIterations == 8 &&
              hp.collisionDetectionMode == CollisionDetectionMode.ContinuousSpeculative && hp.interpolation == RigidbodyInterpolation.None /* (posed: Sleep) */,
              hp != null ? $"{hp.solverIterations}/{hp.solverVelocityIterations} {hp.collisionDetectionMode}" : "no body");

        TestBoot.NewMountain(game, 1154, game.terrain, game.props);
        var e = NearStation(ends, game.rider, out var eye);
        if (e == null) { Check("a lift's bottom station with people", false); return; }
        var cam = Camera.main;
        var rags = (Dictionary<Person, Ragdoll>)typeof(LiftEnds).GetField("rags", NP).GetValue(ends);
        var people = new List<LiftEnds.Agent>();
        foreach (var a in ends.Shown()) if (a.end == e && a.hit != null && a.hit.enabled && a.down == null) people.Add(a);
        Debug.Log($"HEAT bystanders: {people.Count} people at lift {e.lift.id}'s bottom (z {e.st.z:0})");
        if (people.Count < 3) { Check("at least three people at the station to knock over", false, people.Count.ToString()); return; }

        // one near the camera: smoothed; then the camera far off: not
        cam.transform.SetPositionAndRotation(people[0].pos + new Vector3(0f, 3f, -8f), Quaternion.LookRotation(people[0].pos - (people[0].pos + new Vector3(0f, 3f, -8f))));
        int k0 = LiftEnds.Knocked;
        ends.Knock(people[0].hit, Vector3.forward * 8f + Vector3.up * 2f, people[0].pos + Vector3.up);
        Check("a lift's person knocked over", LiftEnds.Knocked == k0 + 1);
        rags.TryGetValue(people[0].p, out var rag);
        var pv = rag != null ? rag.Pelvis : null;
        Check("their body: a bystander's, 6/1 solver passes, discrete collision",
              rag != null && rag.Bystander && pv != null && pv.solverIterations == Ragdoll.CheapIterations && pv.solverVelocityIterations == Ragdoll.CheapVelocityIterations &&
              pv.collisionDetectionMode == CollisionDetectionMode.Discrete && Ragdoll.CheapIterations <= 6,
              pv != null ? $"{pv.solverIterations}/{pv.solverVelocityIterations} {pv.collisionDetectionMode}" : "none");
        Check("near the camera (8 m): smoothed between steps", pv != null && pv.interpolation == RigidbodyInterpolation.Interpolate, pv != null ? pv.interpolation.ToString() : "");
        cam.transform.position = people[0].pos + new Vector3(0f, 40f, -60f);
        for (int i = 0; i < 31; i++) { ends.PhysicsStep(); Physics.Simulate(1f / 120f); }
        Check("the camera 70 m off: not smoothed", pv != null && pv.interpolation == RigidbodyInterpolation.None, pv != null ? pv.interpolation.ToString() : "");

        // the cap: two at once, the third lays the farthest to rest
        Ragdoll.BystanderCap = 2;
        cam.transform.position = people[1].pos + new Vector3(0f, 3f, -8f);
        ends.Knock(people[1].hit, Vector3.forward * 8f + Vector3.up * 2f, people[1].pos + Vector3.up);
        ends.Knock(people[2].hit, Vector3.forward * 8f + Vector3.up * 2f, people[2].pos + Vector3.up);
        int tumbling = Ragdoll.BystandersTumbling;
        rags.TryGetValue(people[0].p, out var r0); rags.TryGetValue(people[1].p, out var r1);
        Check("never more than the cap tumbling at once (cap 2, three thrown)", tumbling <= 2 && LiftEnds.Knocked == k0 + 3, $"{tumbling} tumbling, {LiftEnds.Knocked - k0} knocked");
        if (r0 != null && r1 != null)
        {
            var cp = cam.transform.position;
            var farther = (r0.Centre - cp).sqrMagnitude > (r1.Centre - cp).sqrMagnitude ? r0 : r1;
            var nearer = farther == r0 ? r1 : r0;
            Check("the one laid to rest is the farther of the two before it from the camera", farther.Frozen && !nearer.Frozen, $"{(r0.Centre - cp).magnitude:0.0} m {r0.Frozen}, {(r1.Centre - cp).magnitude:0.0} m {r1.Frozen}");
        }
        else Check("the first two have bodies", false);
        Ragdoll.BystanderCap = 6;

        // up again: nothing physical left on them
        var dt = 1f / 120f; float t = 0f;
        bool allUp() { foreach (var a in people.GetRange(0, 3)) if (a.down != null) return false; return true; }
        while (!allUp() && t < 30f)
        {
            ends.PhysicsStep(); Physics.Simulate(dt);
            ends.Step(dt, eye); t += dt;
        }
        Check("all three up again", allUp(), $"after {t:0.0} s");
        bool bare = true; string left = "";
        for (int i = 0; i < 3; i++)
        {
            var p = people[i].p;
            int rbs = p.GetComponentsInChildren<Rigidbody>(true).Length, joints = p.GetComponentsInChildren<Joint>(true).Length;
            int parts = rags.TryGetValue(p, out var rr) ? rr.PartCount : -1;
            left += $"{rbs} bodies, {joints} joints, {parts} parts; ";
            if (rbs != 0 || joints != 0 || parts != 0) bare = false;
        }
        Check("once up: no rigidbodies, joints or ragdoll parts left on their bones", bare, left.Trim());
        // and thrown again: the body is built afresh, cheap again
        var again = people[0];
        if (again.end != null && again.hit != null && again.hit.enabled)
        {
            again.p.gameObject.SetActive(true);
            ends.Knock(again.hit, Vector3.forward * 6f + Vector3.up * 2f, again.pos + Vector3.up);
            rags.TryGetValue(again.p, out var ra);
            Check("knocked over a second time: rebuilt, still the cheap settings", ra != null && ra.Active && ra.PartCount > 0 && ra.Pelvis.solverIterations == Ragdoll.CheapIterations, ra != null ? ra.PartCount.ToString() : "-");
            t = 0f;
            while (again.down != null && t < 30f) { ends.PhysicsStep(); Physics.Simulate(dt); ends.Step(dt, eye); t += dt; }
            Check("and up again, bare", again.down == null && again.p.GetComponentsInChildren<Rigidbody>(true).Length == 0);
        }
        else Debug.Log("HEAT (the first person was sent off before a second knock: skipped)");
    }

    // ---------------------------------------------------------------- the lift's people: line of sight

    static void Sight(SummitGame game)
    {
        var ends = LiftEnds.Instance;
        var T = typeof(LiftEnds);
        var sight = T.GetMethod("Sight", NP); var hidden = T.GetMethod("Hidden", NP); var due = T.GetMethod("HiddenDue", NP);
        var inSight = T.GetMethod("InSight", NP);
        var clockF = T.GetField("clock", NP); var frustF = T.GetField("haveFrustum", NP); var fromF = T.GetField("sightFrom", NP); var rangeF = T.GetField("sightRange", NP);
        var cam = Camera.main;
        var e = NearStation(ends, game.rider, out var eye);
        LiftEnds.Agent a = null;
        foreach (var q in ends.Shown()) if (q.end == e && q.down == null) { a = q; break; }
        if (a == null) { Check("someone at a station to look at", false); return; }
        // in view: seen; the camera turned away: not
        var from = a.pos + new Vector3(4f, 0f, 14f);   // (down the hill of them, over the snow there)
        from.y = Slope.DrawnHeight(from.x, from.z) + 3f;
        cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(a.pos + Vector3.up - from));
        sight.Invoke(ends, new object[] { from });
        bool h1 = (bool)hidden.Invoke(ends, new object[] { a });
        Check("a person 15 m off in the middle of the view: seen", !h1, $"old sampling: head {(OldInSight(from, a.pos + Vector3.up * 1.6f, 148f) ? "seen" : "hidden")}");
        cam.transform.rotation = Quaternion.LookRotation(from - a.pos);
        sight.Invoke(ends, new object[] { from });
        bool h2 = (bool)hidden.Invoke(ends, new object[] { a });
        Check("the camera turned away: not seen", h2);
        // the throttle: asked once, then not again for SightEvery s
        float clock = (float)clockF.GetValue(ends);
        a.lookAt = 0f;
        int c0 = LiftEnds.SightChecks;
        bool d1 = (bool)due.Invoke(ends, new object[] { a });
        bool d2 = (bool)due.Invoke(ends, new object[] { a });
        int c1 = LiftEnds.SightChecks;
        Check("due: a fresh look (hidden: true), then none until the next is due (answer: not hidden)", d1 && !d2 && c1 == c0 + 1, $"{d1} {d2} looks {c1 - c0}");
        Check("the next look within 0.25-0.5 s", a.lookAt - clock >= 0.239f && a.lookAt - clock <= 0.5f, $"{a.lookAt - clock:0.000} s");
        clockF.SetValue(ends, a.lookAt + 0.001f);
        bool d3 = (bool)due.Invoke(ends, new object[] { a });
        Check("due again: looked at afresh", d3 && LiftEnds.SightChecks == c1 + 1);
        clockF.SetValue(ends, clock);
        // spread: everyone shown, asked on the same frame, comes due again at different times
        var times = new HashSet<int>(); int asked = 0;
        foreach (var q in new List<LiftEnds.Agent>(ends.Shown()))
        {
            q.lookAt = 0f; due.Invoke(ends, new object[] { q }); asked++;
            times.Add(Mathf.RoundToInt((q.lookAt - clock) * 60f));   // (in frames)
        }
        Check("staggered: people asked on one frame come due again on different frames", asked >= 3 && times.Count >= Mathf.Min(asked, 5), $"{asked} people, {times.Count} different frames");

        // the coarser sampling against the old one (every 4 m on the drawn mesh), over the snow round the stations
        int same = 0, unsafeN = 0, lateN = 0, n = 0;
        foreach (int seed in new[] { 1000, 1154, 1231 })
        {
            TestBoot.NewMountain(game, seed, game.terrain, game.props);
            var rnd = new System.Random(seed);
            foreach (var st in ends.Ends)
            {
                for (int k = 0; k < 120; k++)
                {
                    float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);
                    var ex = st.st + new Vector3(R(-60f, 60f), 0f, R(-80f, 40f));
                    var eyeP = new Vector3(ex.x, Slope.DrawnHeight(ex.x, ex.z) + R(1.5f, 6f), ex.z);
                    var px = st.st + new Vector3(R(-70f, 70f), 0f, R(-30f, 120f));
                    var p = new Vector3(px.x, Slope.DrawnHeight(px.x, px.z) + (k % 2 == 0 ? 0.3f : 1.6f), px.z);
                    sight.Invoke(ends, new object[] { eyeP });
                    frustF.SetValue(ends, false); fromF.SetValue(ends, eyeP);
                    bool now = (bool)inSight.Invoke(ends, new object[] { p });
                    bool old = OldInSight(eyeP, p, (float)rangeF.GetValue(ends));
                    n++;
                    if (now == old) same++;
                    else if (!now && old) unsafeN++;   // the new says hidden where the old saw them: they could vanish in view
                    else lateN++;                      // the new still sees them: they stay a little longer
                }
            }
        }
        float agree = same * 100f / Mathf.Max(1, n), unsafePct = unsafeN * 100f / Mathf.Max(1, n);
        Debug.Log($"HEAT sight sampling: {n} eye/point pairs, {agree:0.00}% agree with the old sampling; new hidden where old saw {unsafeN} ({unsafePct:0.00}%), new sees where old hid {lateN}");
        Check("the coarser sampling agrees with the old on at least 98% of pairs", agree >= 98f, $"{agree:0.00}%");
        Check("and calls someone hidden that the old saw on at most 1% of pairs", unsafePct <= 1f, $"{unsafePct:0.00}%");
    }

    /// <summary>LiftEnds.InSight's terrain test as it was before (every 4 m, the drawn mesh), without the view's frustum.</summary>
    static bool OldInSight(Vector3 from, Vector3 p, float range)
    {
        var d = p - from;
        float dist = d.magnitude;
        if (dist > range) return false;
        if (RenderSettings.fog && RenderSettings.fogMode == FogMode.ExponentialSquared)
        {
            float f = RenderSettings.fogDensity * dist;
            if (Mathf.Exp(-f * f) < 0.04f) return false;
        }
        int n = Mathf.Clamp(Mathf.CeilToInt(dist / 4f), 2, 40);
        for (int i = 1; i < n; i++)
        {
            var q = from + d * (i / (float)n);
            if (Slope.DrawnHeight(q.x, q.z) > q.y + 0.25f) return false;
        }
        return true;
    }

    // ---------------------------------------------------------------- pictures

    public static void Shots()
    {
        string dir = System.Environment.GetEnvironmentVariable("HEAT_OUT") ?? "HeatShots";
        Directory.CreateDirectory(dir);
        TestPrefs.Pin();
        try
        {
            SummitImport.EnsureSky(); SummitImport.EnsureBackdrop();
            // the phone's quality level (Mobile_RPAsset), not the editor's: its shadows, render scale and MSAA
            var names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++) if (names[i].Contains("Mobile")) QualitySettings.SetQualityLevel(i, true);
            var game = TestHarness.Boot();
            Random.InitState(7);
            var rider = game.rider; var body = game.body;
            var cam = Camera.main; var chase = cam.GetComponent<ChaseCamera>();
            var late = typeof(ChaseCamera).GetMethod("LateUpdate", NP);
            var atmo = Object.FindFirstObjectByType<Atmosphere>();
            var aLate = typeof(Atmosphere).GetMethod("LateUpdate", NP);
            var post = (VolumeProfile)typeof(SummitGame).GetField("post", NP).GetValue(game);
            post.TryGet(out Bloom bloom);
            Physics.simulationMode = SimulationMode.Script;
            typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
            rider.input = null;
            TestBoot.NewMountain(game, 1154, game.terrain, game.props);
            ChaseCamera.TestDt = 1f / 120f;
            float z0 = 420f;
            rider.ResetAt(Slope.Centre(z0), z0); body.ResetVisual(); rider.Begin();
            rider.Body.linearVelocity = Vector3.ProjectOnPlane(Vector3.forward, Slope.Normal(Slope.Centre(z0), z0)).normalized * 30f;
            game.terrain.Prewarm(); game.props.Prewarm();
            chase.Snap();
            for (int n = 0; n < 240; n++)
            {
                rider.Steer = Mathf.Clamp((Slope.Centre(rider.Z + 15f) - rider.transform.position.x) * 0.06f - rider.Heading * 0.6f, -1f, 1f);
                TestHarness.Step(rider, body, 1f / 120f);
                if (n % 24 == 0) { game.terrain.Prewarm(); game.props.Prewarm(); }
                if (n % 2 == 0) { body.Apply(2f / 120f); late.Invoke(chase, null); aLate.Invoke(atmo, null); }
            }
            var snow = atmo.transform.Find("Snowfall").GetComponent<ParticleSystem>();
            void Shot(string name, int w = 590, int h = 1278)
            {
                snow.Simulate(2f, true, true);
                Render(cam, $"{dir}/{name}.png", w, h);
                Debug.Log($"HEAT-SHOT {name}: level {Heat.Level}, scale {Asset.renderScale}, msaa {Asset.msaaSampleCount}, shadows {Asset.shadowDistance} x{Asset.shadowCascadeCount}, bloom {bloom.downscale.value}/{bloom.maxIterations.value}, snow alive {snow.particleCount}");
            }
            TimeOfDay.TestClock = 1.4f; game.dayNight.ApplyNow();
            for (int i = 0; i < 3; i++) Render(cam, null, 590, 1278);   // (warm up)
            Shot("1-nominal");
            Heat.Force(HeatLevel.Serious); Shot("2-serious");
            Heat.Force(HeatLevel.Nominal);
            // the bloom: as it was (half size, 6 passes), and now; at the golden hour, where it shows most
            TimeOfDay.TestClock = 2.15f; game.dayNight.ApplyNow();
            var ds = bloom.downscale.value; int it = bloom.maxIterations.value;
            bloom.downscale.value = BloomDownscaleMode.Half; bloom.maxIterations.value = 6; Shot("3-bloom-was-half-6");
            bloom.downscale.value = ds; bloom.maxIterations.value = it; Shot("4-bloom-now-quarter-4");
            // the terrain's chunks casting shadows or not, low sun (evening, then the pink just before night)
            var chunks = new List<MeshRenderer>();
            foreach (var mr in game.terrain.GetComponentsInChildren<MeshRenderer>()) if (mr.shadowCastingMode == ShadowCastingMode.On) chunks.Add(mr);
            foreach (var (tag, clock) in new[] { ("golden", 2.15f), ("pink", 2.75f) })
            {
                TimeOfDay.TestClock = clock; game.dayNight.ApplyNow();
                Shot($"5-{tag}-chunk-shadows-on");
                foreach (var mr in chunks) mr.shadowCastingMode = ShadowCastingMode.Off;
                Shot($"6-{tag}-chunk-shadows-off");
                foreach (var mr in chunks) mr.shadowCastingMode = ShadowCastingMode.On;
                // and from up the slope looking across it, where long shadows would lie
                var keep = cam.transform.position; var keepR = cam.transform.rotation;
                var c = rider.transform.position + new Vector3(-30f, 14f, -10f);
                cam.transform.SetPositionAndRotation(c, Quaternion.LookRotation(rider.transform.position + new Vector3(20f, -6f, 40f) - c));
                Shot($"7-{tag}-wide-chunk-shadows-on");
                foreach (var mr in chunks) mr.shadowCastingMode = ShadowCastingMode.Off;
                Shot($"8-{tag}-wide-chunk-shadows-off");
                foreach (var mr in chunks) mr.shadowCastingMode = ShadowCastingMode.On;
                cam.transform.SetPositionAndRotation(keep, keepR);
            }
            Debug.Log($"HEAT-SHOT {chunks.Count} terrain chunks cast shadows");
            TimeOfDay.TestClock = -1f;
            ChaseCamera.TestDt = 0f;
            Heat.Force(null); Heat.Restore();
            Physics.simulationMode = SimulationMode.FixedUpdate;
        }
        finally { TestPrefs.Restore(); }
        TestHarness.Exit(0);
    }

    static void Render(Camera cam, string path, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt; cam.aspect = w / (float)h;
        var skins = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None);
        var baked = new List<GameObject>();
        foreach (var sk in skins) { if (!sk.enabled) continue; var mm = new Mesh(); sk.BakeMesh(mm); var g = new GameObject("b", typeof(MeshFilter), typeof(MeshRenderer)); g.GetComponent<MeshFilter>().sharedMesh = mm; g.GetComponent<MeshRenderer>().sharedMaterials = sk.sharedMaterials; g.transform.SetPositionAndRotation(sk.transform.position, sk.transform.rotation); sk.enabled = false; baked.Add(g); }
        cam.Render();
        foreach (var g in baked) Object.DestroyImmediate(g);
        foreach (var sk in skins) sk.enabled = true;
        if (path != null)
        {
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        cam.targetTexture = null; RenderTexture.active = null;
        Object.DestroyImmediate(rt);
    }
}
