using System.Reflection;
using UnityEngine;
using Summit;

/// <summary>
/// (fixreal) A limb torn off by a hit really comes off. The game tears it off from inside the hit's own contact
/// callback (Impact.OnCollisionEnter -> RiderBody.Sever -> Ragdoll.Sever), where Unity refuses DestroyImmediate
/// ("Destroying components immediately is not permitted during physics trigger/contact"): the joint stayed, and the
/// limb was counted as off while it still hung on the body. Batch mode sends no collision messages, so the callback is
/// stood in for (Ragdoll.TestInContact) and the sever made from inside it, as a hit makes it:
///  1. inside a contact: severed, and its joint let go of at once (nothing holds the piece) but left for now;
///  2. at the next physics step: the joint gone, nothing left waiting;
///  3. the piece flies free (its distance from the bone it hung from opens up);
///  4. a leg torn off inside a contact takes its binding with it the same way (the board stays on the other foot);
///  5. outside a callback (the tools' direct call): the joint gone at once;
///  6. up again: every part on one joint of its own, nothing waiting.
/// Lines start SEVERTEST; the last is "SEVERTEST done: N checks, M failure(s)". Exits 1 on any failure.
/// Batch: -batchmode -nographics -projectPath . -executeMethod SeverTest.Run
/// </summary>
public static class SeverTest
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 60f;
    static int checks, fails;
    static SummitGame game; static Rider rider; static RiderBody body; static SlopeStreamer terrain; static Forest props; static RiderRig rig;
    static MethodInfo tUpd, fUpd;

    static void Check(string what, bool ok, string got = "")
    {
        checks++; if (!ok) fails++;
        Debug.Log($"SEVERTEST {(ok ? "ok  " : "FAIL")} {what}{(got.Length > 0 ? " (" + got + ")" : "")}");
    }

    public static void Run()
    {
        try { Sequence(); }
        catch (System.Exception e) { fails++; Debug.LogError("SEVERTEST exception " + e); }
        Physics.simulationMode = SimulationMode.FixedUpdate;
        Debug.Log($"SEVERTEST done: {checks} checks, {fails} failure(s)");
        TestHarness.Exit(fails == 0 && checks > 0);
    }

    static void Step()
    {
        for (int k = 0; k < 2; k++) { rider.Tick(Dt / 2f); body.PhysicsStep(); Physics.Simulate(Dt / 2f); }
        tUpd.Invoke(terrain, null); fUpd.Invoke(props, null);
        body.Apply(Dt);
    }

    static void Crash(float z)
    {
        rider.ResetAt(Slope.Centre(z), z); body.ResetVisual(); rider.Begin();
        terrain.Prewarm(); props.Prewarm();
        rider.Body.linearVelocity = new Vector3(0f, -1f, 14f);
        body.Apply(Dt);
        rider.DoCrash("test");
        for (float t = 0f; t < 0.3f; t += Dt) Step();
    }

    static int Joints(Transform b) => b.GetComponents<ConfigurableJoint>().Length;

    static void Sequence()
    {
        game = TestHarness.Boot();
        rider = game.rider; body = game.body; terrain = game.terrain; props = game.props;
        rig = (RiderRig)typeof(RiderBody).GetField("rig", NP).GetValue(body);
        tUpd = typeof(SlopeStreamer).GetMethod("Update", NP); fUpd = typeof(Forest).GetMethod("Update", NP);
        Physics.simulationMode = SimulationMode.Script;
        typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
        rider.input = null;
        int lost = 0; body.LimbLost += (limb, at, whole) => { lost++; Debug.Log($"SEVERTEST sever {limb}{(whole ? " (whole)" : "")} at {at}"); };
        Random.InitState(7);

        // ---- crash 1: a forearm from inside a contact, then a lower leg from outside one
        Crash(Course.First + 120f);
        var rd = body.RagdollForTest;
        Check("thrown: the ragdoll is live", rd != null && rd.Active && rider.Crashed);
        if (rd == null || !rd.Active) return;
        var arm = rig.LowerL;
        float held = Vector3.Distance(arm.position, rig.UpperL.position);
        bool cut = false;
        Ragdoll.TestInContact(() => cut = body.Sever(arm, false, Vector3.up));
        var j = arm.GetComponent<ConfigurableJoint>();
        Check("1 in a contact: the forearm is severed", cut && !rd.Attached(arm) && lost == 1, $"severed {cut}, attached {rd.Attached(arm)}, lost {lost}");
        Check("1 in a contact: its joint let go of at once (every motion free, no drive) and left until after the callback",
            j != null && rd.TornPending == 1 && j.xMotion == ConfigurableJointMotion.Free && j.angularXMotion == ConfigurableJointMotion.Free && j.slerpDrive.positionSpring == 0f,
            j == null ? "no joint" : $"pending {rd.TornPending}, x {j.xMotion}, twist {j.angularXMotion}, spring {j.slerpDrive.positionSpring}");
        Step();
        Check("2 at the next physics step: the joint is gone, nothing waiting", Joints(arm) == 0 && rd.TornPending == 0, $"joints {Joints(arm)}, pending {rd.TornPending}");
        for (float t = 0f; t < 0.5f; t += Dt) Step();
        float apart = Vector3.Distance(arm.position, rig.UpperL.position);
        Check("3 the forearm flies free of the upper arm", Mathf.Abs(apart - held) > 0.3f, $"{held:0.00} m held, {apart:0.00} m after 0.5 s");

        var shin = rig.ShinR;
        bool cut2 = body.Sever(shin, false, Vector3.up);
        Check("5 outside a callback: the lower leg's joint is gone at once", cut2 && Joints(shin) == 0 && rd.TornPending == 0, $"severed {cut2}, joints {Joints(shin)}, pending {rd.TornPending}");
        Check("both counted as lost", lost == 2, $"{lost}");

        // ---- up again, then crash 2: the other leg (still bound to the board) from inside a contact
        for (float t = 0f; t < 12f && rider.Crashed; t += Dt) { if (rider.CanGetUp) rider.RequestUp = true; Step(); }
        Check("up again after crash 1", !rider.Crashed);
        int partsJoint = 0, partsTwo = 0;
        foreach (var b in new[] { rig.UpperL, rig.UpperR, rig.ThighL, rig.ThighR, rig.ShinL }) { int n = Joints(b); if (n == 1) partsJoint++; if (n > 1) partsTwo++; }
        Check("6 up again: each part still on the body has one joint, none doubled", partsJoint == 5 && partsTwo == 0 && rd.TornPending == 0, $"{partsJoint} of 5 with one, {partsTwo} with more, pending {rd.TornPending}");

        Crash(Course.First + 300f);
        rd = body.RagdollForTest;
        var leg = rig.ShinL;
        var bindF = typeof(Ragdoll).GetField("bindL", NP);
        var bind = bindF.GetValue(rd) as ConfigurableJoint;
        bool cut3 = false;
        Ragdoll.TestInContact(() => cut3 = body.Sever(leg, false, Vector3.up));
        Check("4 in a contact: the bound leg is severed, its joint and binding both left to go after the callback",
            cut3 && bindF.GetValue(rd) == null && rd.TornPending == (bind != null ? 2 : 1), $"severed {cut3}, bound before {bind != null}, pending {rd.TornPending}");
        Step();
        Check("4 at the next physics step: the leg's joint and its binding are gone", Joints(leg) == 0 && bind == null && rd.TornPending == 0,
            $"joints {Joints(leg)}, binding {(bind == null ? "gone" : "still there")}, pending {rd.TornPending}");
        for (float t = 0f; t < 12f && rider.Crashed; t += Dt) { if (rider.CanGetUp) rider.RequestUp = true; Step(); }
        Check("up again after crash 2, nothing waiting", !rider.Crashed && rd.TornPending == 0);
        body.ResetVisual();
    }
}
