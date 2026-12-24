using UnityEngine;
using Summit;

/// <summary>
/// Hands open and close the same whoever's rig it is, and whatever pose the model was in when the rig was made (the
/// closet's rider is copied off one already standing about): Batch: -executeMethod HandRestTest.Run  (logs HANDS lines)
/// </summary>
public static class HandRestTest
{
    static int fails;
    static void Check(bool ok, string what) { Debug.Log((ok ? "HANDS ok   " : "HANDS FAIL ") + what); if (!ok) fails++; }

    public static void Run()
    {
        fails = 0; int code = 0;
        try
        {
            var table = Resources.Load<TextAsset>("Rider/HeroAnim");
            foreach (var who in new[] { "Hero", "HeroF", "Buddy", "Breanna", "BreannaPJ", "Paul", "PaulB", "Alyssa", "Nicholas" })
            {
                var go = Object.Instantiate(Resources.Load<GameObject>("Rider/" + who));
                var h = new HeroRig(go.transform, table);
                Vector3 hips = h.Hips.position;
                for (int s = 0; s < 2; s++)
                {
                    // as made, the arms hang and the palms face the body: a closing fist moves the finger tips that way
                    var tip = Find(go.transform, (s == 0 ? "Left" : "Right") + "IndexDistal"); Vector3 a = tip.position, to = hips - h.Hand[s].position; to.y = 0f;
                    h.Close(s, 1f); Check(Vector3.Dot(tip.position - a, to) > 0f, $"{who}: the {(s == 0 ? "left" : "right")} hand closes toward its palm");
                }
                Object.DestroyImmediate(go);
                go = Object.Instantiate(Resources.Load<GameObject>("Rider/" + who));
                h = new HeroRig(go.transform, table);
                float open = Stand(h, go.transform);
                foreach (var pose in new[] { "Stand_Val", "Ski_Ride", "Run" })
                {
                    h.Begin(); h.Want(h.Id(pose), 1f); h.Snap(); h.Evaluate(0f);
                    var copy = Object.Instantiate(go); float o2 = Stand(new HeroRig(copy.transform, table), copy.transform);
                    Check(Mathf.Abs(o2 - open) < 2f, $"{who}: copied in {pose}, stands with the same hands ({o2:0.0} deg, {open:0.0})");
                    Object.DestroyImmediate(copy);
                }
                Check(open < 60f, $"{who}: standing, the hands are open ({open:0.0} deg)");
                h.Begin(); h.Want(h.Id("Ski_Ride"), 1f); h.Snap(); h.Evaluate(0f);
                Check(Bend(go.transform) > 120f, $"{who}: on skis the hands are round the poles ({Bend(go.transform):0.0} deg)");
                Object.DestroyImmediate(go);
            }
        }
        catch (System.Exception e) { Debug.LogError("HANDS exception " + e); code = 1; }
        Debug.Log($"HANDS done, {fails} failed"); TestHarness.Exit(code != 0 || fails > 0 ? 1 : 0);
    }

    static float Stand(HeroRig h, Transform root) { h.Begin(); h.Want(h.Id("Stand"), 1f); h.Snap(); h.Evaluate(0f); return Bend(root); }
    /// <summary>How far the fingers are bent, from the hand to the last joint.</summary>
    static float Bend(Transform root)
    {
        float most = 0f;
        foreach (var s in new[] { "Left", "Right" })
        {
            Transform a = Find(root, s + "IndexProximal"), b = Find(root, s + "IndexIntermediate"), c = Find(root, s + "IndexDistal"), w = Find(root, s + "Hand");
            most = Mathf.Max(most, Vector3.Angle(a.position - w.position, b.position - a.position) + Vector3.Angle(b.position - a.position, c.position - b.position));
        }
        return most;
    }
    static Transform Find(Transform r, string n) { foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }
}
