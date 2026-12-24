using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Summit;

/// <summary>
/// The people at the lifts made one a frame, as on the phone (LiftEnds.Spread), against all at once (as the batch tools
/// have them). Riding down to every lift end of two mountains at 160 km/h: never more than one person made in a frame,
/// all of them there before they can be seen (PeopleRange), and the same crowd as all at once. Beside a lift already (a
/// respawn) they are all there at once. HeadsHash prints every head and gear shape's mesh as a number, to compare two
/// versions of the code. Lines start LIFTSPREAD; exit 1 on a failure.
/// Run: Unity -batchmode -nographics -quit -projectPath . -executeMethod LiftSpreadTest.Run -logFile spread.log
/// </summary>
public static class LiftSpreadTest
{
    static int fails, checks;
    static void Check(string what, bool ok, string got) { checks++; if (!ok) fails++; if (!ok || checks < 12) Debug.Log($"LIFTSPREAD {(ok ? "PASS" : "FAIL")} {what}: {got}"); }
    static string Crowd(LiftEnds.End e) => string.Join(",", e.people.GroupBy(a => a.job).OrderBy(g => g.Key).Select(g => g.Key + " " + g.Count()));

    public static void Run()
    {
        TestHarness.Boot();
        var ends = LiftEnds.Instance;
        var clear = typeof(LiftEnds).GetMethod("Clear", BindingFlags.NonPublic | BindingFlags.Instance);
        var clock = typeof(LiftEnds).GetField("clock", BindingFlags.NonPublic | BindingFlags.Instance);
        const float dt = 1f / 60f, speed = 45f;
        int seen = 0, most = 0; float latest = float.MaxValue;
        foreach (int seed in new[] { 1000, 4242 })
        {
            Slope.Init(seed);
            LiftEnds.Spread = false; clear.Invoke(ends, null); ends.Step(0f, Vector3.up * 9000f);
            int count = ends.Ends.Count();
            for (int i = 0; i < count; i++)
            {
                Vector3 st = ends.Ends.ElementAt(i).st;
                // all at once, down the same way (another end near may have some of the cap: it must be the same some)
                LiftEnds.Spread = false; clear.Invoke(ends, null); clock.SetValue(ends, 0f);
                LiftEnds.End e = null; string want = "";
                for (float d = 330f; d > LiftEnds.PeopleRange && want == ""; d -= speed * dt) { ends.Step(dt, st + Vector3.back * d); e = ends.Ends.ElementAt(i); want = Crowd(e); }
                if (want == "") continue;   // (the cap went to nearer ends)
                seen++;
                // ridden down to
                LiftEnds.Spread = true; clear.Invoke(ends, null); clock.SetValue(ends, 0f);
                int before = 0, worst = 0; float doneAt = -1f;
                for (float d = 330f; d > LiftEnds.PeopleRange; d -= speed * dt)
                {
                    ends.Step(dt, st + Vector3.back * d);
                    e = ends.Ends.ElementAt(i);
                    if (e.filling != null || doneAt < 0f) worst = Mathf.Max(worst, e.people.Count - before);
                    before = e.people.Count;
                    if (doneAt < 0f && e.people.Count > 0 && e.filling == null) { doneAt = d; Check($"seed {seed} {e.lift.id} {(e.top ? "top" : "bottom")} the same people", Crowd(e) == want, $"{Crowd(e)} (all at once: {want})"); }
                }
                most = Mathf.Max(most, worst); if (doneAt > 0f) latest = Mathf.Min(latest, doneAt);
                Check($"seed {seed} {e.lift.id} {(e.top ? "top" : "bottom")} one a frame, all there in time", worst == 1 && doneAt > LiftEnds.PeopleRange, $"at most {worst} a frame, all there at {doneAt:0} m");
                // beside it at once
                clear.Invoke(ends, null); clock.SetValue(ends, 0f); ends.Step(0f, st + Vector3.back * 20f);
                e = ends.Ends.ElementAt(i);
                Check($"seed {seed} {e.lift.id} {(e.top ? "top" : "bottom")} beside it, all at once", e.filling == null && e.people.Count > 0, $"{e.people.Count} people");
            }
        }
        LiftEnds.Spread = false;
        Check("lift ends with people", seen >= 6, $"{seen}");
        Debug.Log($"LIFTSPREAD done: {checks} checks, {fails} failure(s); {seen} ends, at most {most} made in a frame, the last there at {latest:0} m (they show from {LiftEnds.PeopleRange:0})");
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    public static void HeadsHash()
    {
        TestHarness.Boot(); PeopleKit.Load();
        var done = new SortedDictionary<int, string>();
        for (int s = 0; s < 6000; s++)
        {
            var l = PersonLook.Random(s, 0.5f); if (done.ContainsKey(l.ShapeKey)) continue;
            ulong h = 14695981039346656037; int n = 0;
            void Add(float f) { h = (h ^ (uint)System.BitConverter.SingleToInt32Bits(f)) * 1099511628211; n++; }
            foreach (var m in new[] { PeopleKit.Head(l), PeopleKit.Gear(l) })
            {
                foreach (var v in m.vertices) { Add(v.x); Add(v.y); Add(v.z); }
                foreach (var v in m.normals) { Add(v.x); Add(v.y); Add(v.z); }
                foreach (var v in m.uv) { Add(v.x); Add(v.y); }
                foreach (var w in m.boneWeights) { Add(w.boneIndex0); Add(w.boneIndex1); Add(w.weight0); Add(w.weight1); Add(w.weight2); Add(w.weight3); }
                foreach (int t in m.triangles) Add(t);
                foreach (var b in m.bindposes) for (int k = 0; k < 16; k++) Add(b[k]);
            }
            done[l.ShapeKey] = $"HEADHASH {l.ShapeKey} {n} {h:x}";
        }
        foreach (var d in done.Values) Debug.Log(d);
        TestPrefs.Restore(); TestHarness.Exit(true);
    }
}
