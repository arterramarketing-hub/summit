using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Summit;
using Progress = Summit.Progress;
using BodyPart = Summit.BodyPart;

/// <summary>
/// (endscreen) The end of a run, laid out on the phone as it is: every ending there is (WIPED OUT after the last fall,
/// a long bill off a cliff, buried by the avalanche, YOU SURVIVED clean and with a bill, the snowball across the line
/// with every row of its score and its burst), with and without a new best on the ride, on an iPhone's portrait
/// screen and safe area (1179 x 2556, the Dynamic Island and the home indicator), the shortest iPhone the game runs
/// on (16:9, an SE) and an iPad (3:4). Held, from the fade in to the slip scrolling through a long bill: the title
/// (YOU SURVIVED / WIPED OUT) never meets the slip, the score line, TO CAMP, RIDE AGAIN, the points card or the best
/// line under them, nor anything else the HUD still shows; none of them meet each other; all of them stay inside the
/// safe area.
/// Lines start ENDSCREEN; the last is "ENDSCREEN done: N checks, M failure(s)". Exits 1 on any failure.
/// Check:  -batchmode -nographics -quit -projectPath . -executeMethod EndScreenTest.Run
/// Stills: -batchmode -quit -projectPath . -executeMethod EndScreenTest.Shots (no -nographics: it renders);
///         ENDSCREEN_OUT=dir, ENDSCREEN_TAG=before|after (the stills are named 17-...-TAG.png).
/// </summary>
public static class EndScreenTest
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 120f;
    static int fails, checks;
    static SummitGame game; static Rider r; static RiderBody body; static Camera cam; static Hud hud; static MetaUi meta;

    /// <summary>A screen: its size in pixels and how much of its top and bottom are outside the safe area.</summary>
    struct Phone { public string name; public int w, h, top, bottom; public bool island; }
    static readonly Phone[] Phones =
    {
        new Phone { name = "iphone", w = 1179, h = 2556, top = 177, bottom = 102, island = true },   // iPhone 15/16 Pro: 59 pt and 34 pt
        new Phone { name = "se", w = 750, h = 1334, top = 0, bottom = 0 },                         // iPhone SE (2nd, 3rd): 16:9, the shortest iPhone
        new Phone { name = "ipad", w = 1620, h = 2160, top = 0, bottom = 0 },                      // iPad (9th): 3:4, the shortest screen there is
    };

    enum Ending { BoardWiped, BoardCliff, BoardBuried, BoardClean, BoardSurvivedBill, BallFinish, BallBurst }
    static readonly (Ending e, string name, bool record)[] Cases =
    {
        (Ending.BoardWiped, "wipedout-bill", false),
        (Ending.BoardCliff, "wipedout-cliff-long-bill", false),
        (Ending.BoardBuried, "wipedout-buried-avalanche", false),
        (Ending.BoardClean, "survived-clean-newbest", true),
        (Ending.BoardSurvivedBill, "survived-short-bill", false),
        (Ending.BallFinish, "snowball-finish-all-rows-newbest", true),
        (Ending.BallBurst, "snowball-burst-short", false),
    };

    static void Check(string what, bool ok, string got = "")
    {
        checks++; if (!ok) fails++;
        Debug.Log($"ENDSCREEN {(ok ? "PASS" : "FAIL")} {what} {got}");
    }

    static T F<T>(object o, string name) => (T)o.GetType().GetField(name, NP).GetValue(o);
    static void Call(string name, params object[] args)
    {
        foreach (var m in typeof(SummitGame).GetMethods(NP))
            if (m.Name == name && m.GetParameters().Length == args.Length) { m.Invoke(game, args); return; }
        throw new System.Exception("no SummitGame." + name);
    }

    public static void Run() => Go(false);
    public static void Shots() => Go(true);

    static void Go(bool shots)
    {
        string dir = System.Environment.GetEnvironmentVariable("ENDSCREEN_OUT") ?? "endscreen-shots";
        string tag = System.Environment.GetEnvironmentVariable("ENDSCREEN_TAG") ?? "after";
        pre = System.Environment.GetEnvironmentVariable("ENDSCREEN_PREFIX") ?? "17";
        try
        {
            if (shots) { SummitImport.EnsureSnowTextures(); SummitImport.EnsureSky(); SummitImport.EnsureBackdrop(); ShaderUtil.allowAsyncCompilation = false; Directory.CreateDirectory(dir); }
            SnowballTest.Boot();
            game = SnowballTest.game; r = SnowballTest.r; body = SnowballTest.body; cam = SnowballTest.cam;
            hud = F<Hud>(game, "hud"); meta = F<MetaUi>(game, "meta");
            if (shots) { SnowballTest.OwnCamera = true; MountainRiders.TestNoDraw = true; ChaseCamera.TestDt = 2 * Dt; TimeOfDay.TestClock = 1.4f; game.dayNight.ApplyNow(); }
            // the canvases drawn by the camera (an overlay canvas sizes to the editor's window, and draws into no texture)
            meta.UseCamera(cam);
            var hc = hud.GetComponent<Canvas>(); hc.renderMode = RenderMode.ScreenSpaceCamera; hc.worldCamera = cam; hc.planeDistance = 0.6f;
            var vol = Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();
            if (vol != null && vol.profile.TryGet(out UnityEngine.Rendering.Universal.LensDistortion ld)) ld.intensity.Override(0f);
            SnowballTest.Mountain(1000);
            foreach (var ph in Phones)
                foreach (var c in Cases)
                    OneCase(ph, c.e, c.name, c.record, shots, dir, tag);
        }
        catch (System.Exception e) { Debug.LogError("ENDSCREEN exception " + e); fails++; }
        Debug.Log($"ENDSCREEN done: {checks} checks, {fails} failure(s)");
        Brand.TestSafe = null;
        if (cam != null) cam.targetTexture = null;
        if (screenRt != null) { Object.DestroyImmediate(screenRt); screenRt = null; }
        ChaseCamera.TestDt = 0f; SnowballTest.OwnCamera = false; MountainRiders.TestNoDraw = false; TimeOfDay.TestClock = -1f;
        RiderInput.TestDrive = false; RiderInput.TestFingers = 0;
        Progress.PickRide(RideKind.Snowboard);
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(shots ? 0 : fails == 0 ? 0 : 1);
    }

    // ---------------------------------------------------------------- the screen

    static RenderTexture screenRt;

    /// <summary>The camera drawing into a phone-sized picture, and the game's canvases laid out on it and its safe area.</summary>
    static void UsePhone(Phone ph)
    {
        if (screenRt != null) { cam.targetTexture = null; Object.DestroyImmediate(screenRt); }
        screenRt = new RenderTexture(ph.w, ph.h, 24);
        cam.targetTexture = screenRt; cam.aspect = ph.w / (float)ph.h;
        Brand.TestSafe = new Rect(0f, ph.bottom / (float)ph.h, 1f, (ph.h - ph.top - ph.bottom) / (float)ph.h);
        // the scale the canvases' scalers give a screen this size (1080 x 1920, half by width and half by height)
        float scale = Mathf.Sqrt(ph.w / 1080f * (ph.h / 1920f));
        foreach (var cv in new[] { hud.GetComponent<Canvas>(), meta.GetComponent<Canvas>() })
        {
            var sc = cv.GetComponent<CanvasScaler>();
            if (sc != null && sc.enabled) sc.enabled = false;
            cv.scaleFactor = scale;
        }
        Canvas.ForceUpdateCanvases();
        typeof(Hud).GetMethod("ApplySafeArea", NP).Invoke(hud, null);
        typeof(MetaUi).GetMethod("ApplySafeArea", NP).Invoke(meta, null);
        Canvas.ForceUpdateCanvases();
        var cr = ((RectTransform)hud.transform).rect;
        Debug.Log($"ENDSCREEN screen {ph.name} {ph.w}x{ph.h}: canvas {cr.width:0}x{cr.height:0} at x{hud.GetComponent<Canvas>().scaleFactor:0.000}, safe {F<RectTransform>(hud, "safe").rect.size}, camera {cam.pixelWidth}x{cam.pixelHeight}");
    }

    static Rect SafePx(Phone ph) => new Rect(0f, ph.bottom, ph.w, ph.h - ph.top - ph.bottom);

    // ---------------------------------------------------------------- the endings

    static void Best(bool record)
    {
        foreach (var k in TopScores.Keys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetInt(TopScores.SplitKey, 1); TopScores.Forget();
        if (!record) for (int i = 0; i < TopScores.Count; i++) TopScores.Submit(i, 9_999_999);
    }

    static void Ride(RideKind k, float seconds)
    {
        if (k == RideKind.Snowball) SnowballTest.StartRun(1000, false, false);
        else
        {
            MountainRiders.TestWant = 0;
            Progress.PickRide(k); r.Tube = false; body.SetTube(false);
            typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
            typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
            r.input = null;
        }
        var chase = cam.GetComponent<ChaseCamera>();
        chase.Snap(); hud.Clear(); hud.SetAlpha(1f); meta.SetEndAlpha(0f);
        int n = Mathf.RoundToInt(seconds / Dt);
        for (int i = 0; i < n; i++) { r.Steer = 0f; SnowballTest.Step(i); }
    }

    static Injury Hit(BodyPart p, float speed, Surface on, bool broke = false, bool face = false, int side = 0) =>
        new Injury { part = p, speed = speed, on = on, broke = broke, face = face, side = side };

    /// <summary>A fall on the bill: its hits, then (unless it is the last) the rider up again and the slip gone.</summary>
    static void Fall(bool last, params Injury[] hits)
    {
        var bill = game.Bill;
        bill.Ride = r.Ride; bill.Tube = r.Tube; bill.Begin();
        foreach (var h in hits) bill.Hit(h);
        for (int i = 0; i < 90; i++) game.TestPoints(Dt);   // (the live slip prints)
        if (last) return;
        bill.Rest(); bill.Close(); hud.BillBank();
        for (int i = 0; i < 150; i++) game.TestPoints(Dt);
    }

    /// <summary>A combo still running as the run ends (it banks at the end: the number and its lines over the corner,
    /// then the number flying up to the score), as a finish in the middle of a line has it.</summary>
    static void LiveCombo(params (string name, int pts, LinkKind kind)[] links)
    {
        foreach (var l in links) { Call("OnLink", new TrickLink { name = l.name, points = l.pts, kind = l.kind }); for (int i = 0; i < 30; i++) game.TestPoints(Dt); }
    }

    static void Setup(Ending e)
    {
        switch (e)
        {
            case Ending.BoardWiped:
                Ride(RideKind.Snowboard, 2f);
                Fall(false, Hit(BodyPart.ForearmR, 6f, Surface.Snow), Hit(BodyPart.ArmR, 7f, Surface.Snow));
                Fall(false, Hit(BodyPart.Head, 12f, Surface.Rock, face: true), Hit(BodyPart.ShinL, 14f, Surface.Rock));
                Fall(true, Hit(BodyPart.Chest, 13f, Surface.Tree, side: 1), Hit(BodyPart.ThighL, 8f, Surface.Snow));
                Call("ToEnd", "WIPED OUT", false, false);
                break;
            case Ending.BoardCliff:
                Ride(RideKind.Snowboard, 2f);
                Fall(false, Hit(BodyPart.ForearmL, 9f, Surface.Ice, broke: true), Hit(BodyPart.Head, 11f, Surface.Tree), Hit(BodyPart.ThighR, 9f, Surface.Snow));
                Fall(false, Hit(BodyPart.Chest, 16f, Surface.Rock, side: -1), Hit(BodyPart.ShinR, 15f, Surface.Rock, broke: true), Hit(BodyPart.ArmL, 12f, Surface.Metal));
                Fall(true, Hit(BodyPart.Pelvis, 34f, Surface.Rock), Hit(BodyPart.ThighL, 31f, Surface.Rock, broke: true), Hit(BodyPart.Chest, 30f, Surface.Rock),
                     Hit(BodyPart.Head, 26f, Surface.Rock, face: true), Hit(BodyPart.ForearmR, 22f, Surface.Rock, broke: true), Hit(BodyPart.ShinL, 24f, Surface.Rock, broke: true));
                game.Bill.Killed(130f, true);
                Call("ToEnd", "WIPED OUT", false, false);
                break;
            case Ending.BoardBuried:
                Ride(RideKind.Snowboard, 2f);
                Fall(true, Hit(BodyPart.ShinR, 9f, Surface.Snow), Hit(BodyPart.Chest, 10f, Surface.Snow));
                Call("ToBuried");
                break;
            case Ending.BoardClean:
                Ride(RideKind.Snowboard, 2.5f);
                Call("ToEnd", "YOU SURVIVED", false, true);
                break;
            case Ending.BoardSurvivedBill:
                Ride(RideKind.Snowboard, 2f);
                Fall(false, Hit(BodyPart.ForearmL, 7f, Surface.Snow), Hit(BodyPart.Pelvis, 8f, Surface.Snow));
                LiveCombo(("Backflip", 1500, LinkKind.Trick), ("Indy", 400, LinkKind.Trick), ("Rail", 700, LinkKind.Trick), ("Close call", 100, LinkKind.CloseCall), ("Big Air", 800, LinkKind.Air));
                Call("ToEnd", "YOU SURVIVED", false, true);
                break;
            case Ending.BallFinish:
            case Ending.BallBurst:
            {
                Ride(RideKind.Snowball, 3f);
                var s = F<SnowballScore>(game, "ballScore");
                int sum = 0;
                void Link(string name, int pts, LinkKind kind) { s.Linked(new TrickLink { name = name, points = pts, kind = kind }); sum += pts; }
                if (e == Ending.BallFinish)
                {
                    Link("Fir", 6010, LinkKind.Smash); Link("4.7 m Snowball", 10700, LinkKind.Trick); Link("Big Air", 12975, LinkKind.Air);
                    Link("168 km/h", 2640, LinkKind.Trick); Link("3 Kinds", 500, LinkKind.Trick); Link("Close call", 400, LinkKind.CloseCall);
                    s.Banked(sum + 142045); sum += 142045;
                    s.FinishLine = 2500; s.Shields = 750; sum += 3250;
                }
                else { Link("Big Air", 1840, LinkKind.Air); s.Banked(sum); }
                var tp = typeof(SummitGame).GetField("trickPoints", NP); tp.SetValue(game, (int)tp.GetValue(game) + sum);
                if (e == Ending.BallFinish) LiveCombo(("6.2 m Snowball", 900, LinkKind.Trick), ("Fir", 450, LinkKind.Smash), ("152 km/h", 600, LinkKind.Trick), ("Big Air", 1200, LinkKind.Air));
                Call("ToEnd", e == Ending.BallFinish ? "YOU SURVIVED" : "WIPED OUT", false, e == Ending.BallFinish);
                break;
            }
        }
    }

    // ---------------------------------------------------------------- what is on the end screen, and where

    struct Block { public string name; public Rect px; }

    static bool Shown(Component c)
    {
        if (c == null || !c.gameObject.activeInHierarchy) return false;
        if (c is Behaviour b && !b.enabled) return false;
        float a = 1f;
        if (c is Graphic g) { a = g.color.a; if (g.canvasRenderer != null) a *= g.canvasRenderer.GetAlpha(); }
        for (var t = c.transform; t != null; t = t.parent)
        {
            var cg = t.GetComponent<CanvasGroup>();
            if (cg != null) { a *= cg.alpha; if (cg.ignoreParentGroups) break; }
        }
        if (c is Text tx && string.IsNullOrEmpty(tx.text)) return false;
        return a > 0.02f;
    }

    /// <summary>A point of a canvas's, in screen pixels (y up): through the canvas's own units, wherever its camera is.</summary>
    static Vector2 ToPx(Transform under, Vector3 world)
    {
        var root = under.GetComponentInParent<Canvas>().rootCanvas;
        var rr = (RectTransform)root.transform;
        Vector2 local = rr.InverseTransformPoint(world);
        return (local - rr.rect.min) * root.scaleFactor;
    }

    static Rect Px(RectTransform rt)
    {
        var w = new Vector3[4]; rt.GetWorldCorners(w);
        Vector2 a = ToPx(rt, w[0]), b = a;
        for (int i = 1; i < 4; i++) { var p = ToPx(rt, w[i]); a = Vector2.Min(a, p); b = Vector2.Max(b, p); }
        return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
    }

    /// <summary>A line of type as it stands: its line's height and its letters' width, round where its alignment puts them.</summary>
    static Rect TextPx(Text t)
    {
        var rt = t.rectTransform; Rect r = rt.rect;
        float w = t.preferredWidth, h = t.preferredHeight;
        int col = (int)t.alignment % 3, row = (int)t.alignment / 3;   // (Upper, Middle, Lower) x (Left, Center, Right)
        float x0 = col == 0 ? r.xMin : col == 1 ? r.center.x - w * 0.5f : r.xMax - w;
        float y1 = row == 0 ? r.yMax : row == 1 ? r.center.y + h * 0.5f : r.yMin + h;
        var local = new[] { new Vector3(x0, y1 - h), new Vector3(x0 + w, y1) };
        Vector2 a = ToPx(rt, rt.TransformPoint(local[0])), b = ToPx(rt, rt.TransformPoint(local[1]));
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    static Rect Union(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

    /// <summary>The end screen's parts that are showing (screen pixels, y up), and the transforms they cover.</summary>
    static List<Block> Blocks(List<Transform> covered)
    {
        var list = new List<Block>();
        void Add(string name, Rect px, params Transform[] cover) { list.Add(new Block { name = name, px = px }); covered.AddRange(cover); }
        var big = F<Text>(hud, "big");
        if (Shown(big)) Add("title", TextPx(big), big.transform);
        var small = F<Text>(hud, "small"); var smallPlate = F<Image>(hud, "smallPlate");
        if (Shown(small)) Add("score line", Shown(smallPlate) ? Union(Px(smallPlate.rectTransform), TextPx(small)) : TextPx(small), small.transform, smallPlate.transform);
        var hint = F<Text>(hud, "hint"); var hintPlate = F<Image>(hud, "hintPlate");
        if (Shown(hint)) Add("best line", Shown(hintPlate) ? Union(Px(hintPlate.rectTransform), TextPx(hint)) : TextPx(hint), hint.transform, hintPlate.transform);
        var rcpt = F<RectTransform>(hud, "rcpt"); var paper = F<Image>(hud, "rPaper"); var edge = F<Image>(hud, "rEdge");
        if (Shown(paper)) Add("slip", Union(Px(paper.rectTransform), Px(edge.rectTransform)), rcpt);
        else covered.Add(rcpt);
        var play = F<RectTransform>(hud, "playBtn");
        if (Any(play)) Add("TO CAMP", Px(play), play);
        bool Any(RectTransform rt) { foreach (var g in rt.GetComponentsInChildren<Graphic>(false)) if (Shown(g)) return true; return false; }
        var ride = F<RectTransform>(meta, "rideBtn");
        if (Any(ride)) Add("RIDE AGAIN", Px(ride), ride);
        var card = F<RectTransform>(meta, "endRoot");
        if (Any(card)) Add("points card", Px(card), card);
        return list;
    }

    /// <summary>Anything else either canvas still draws (what is left of the run's HUD, a toast...).</summary>
    static List<Block> Others(List<Transform> covered)
    {
        var list = new List<Block>();
        foreach (var root in new Transform[] { hud.transform, meta.transform })
            foreach (var g in root.GetComponentsInChildren<Graphic>(false))
            {
                if (!Shown(g)) continue;
                if (g.name.Contains("Glow") || g.name.Contains("Glint")) continue;   // (soft light round a number or across a line: no part of the layout)
                bool inside = false;
                foreach (var c in covered) if (g.transform == c || g.transform.IsChildOf(c)) { inside = true; break; }
                if (inside) continue;
                string path = g.name; for (var t = g.transform.parent; t != null && t != root; t = t.parent) path = t.name + "/" + path;
                list.Add(new Block { name = path, px = g is Text tx ? TextPx(tx) : Px(g.rectTransform) });
            }
        return list;
    }

    static string R(Rect p) => $"[{p.xMin:0},{p.yMin:0} .. {p.xMax:0},{p.yMax:0}]";
    static bool Meet(Rect a, Rect b) => a.xMin < b.xMax && b.xMin < a.xMax && a.yMin < b.yMax && b.yMin < a.yMax;
    static bool Within(Rect a, Rect safe) => a.xMin >= safe.xMin - 0.5f && a.xMax <= safe.xMax + 0.5f && a.yMin >= safe.yMin - 0.5f && a.yMax <= safe.yMax + 0.5f;

    /// <summary>What is wrong with the end screen as it is now (empty: nothing). `seen` gathers what showed.</summary>
    static List<string> Faults(Phone ph, HashSet<string> seen, ref float titleGap)
    {
        Canvas.ForceUpdateCanvases();
        var covered = new List<Transform>();
        var blocks = Blocks(covered); var others = Others(covered);
        var bad = new List<string>();
        Rect safe = SafePx(ph);
        Block? title = null;
        foreach (var b in blocks) { seen.Add(b.name); if (b.name == "title") title = b; }
        for (int i = 0; i < blocks.Count; i++)
        {
            if (!Within(blocks[i].px, safe)) bad.Add($"{blocks[i].name} {R(blocks[i].px)} outside the safe area {R(safe)}");
            for (int j = i + 1; j < blocks.Count; j++)
                if (Meet(blocks[i].px, blocks[j].px)) bad.Add($"{blocks[i].name} {R(blocks[i].px)} meets {blocks[j].name} {R(blocks[j].px)}");
        }
        foreach (var o in others)
        {
            seen.Add("other: " + o.name);
            if (!Within(o.px, safe)) bad.Add($"{o.name} {R(o.px)} outside the safe area {R(safe)}");
            if (title.HasValue && Meet(title.Value.px, o.px)) bad.Add($"title {R(title.Value.px)} meets {o.name} {R(o.px)}");
        }
        if (title.HasValue)
            foreach (var b in blocks)
                if (b.name == "slip") titleGap = Mathf.Min(titleGap, b.px.yMin - title.Value.px.yMax);
        return bad;
    }

    static void HudOff()
    {
        // (what SummitGame.Update tells the HUD when the run is over)
        hud.SetBall(0f); hud.SetRun(0f, 0, 1f, 9999f, 160f, false); hud.SetPower(0f, 0, false); hud.SetTimers(false, 0f, 1f, 0f, 1f, 0f, 1f);
        hud.SetAltitude(0f, false); hud.SetMedical(0f, false); hud.SetFalls(0, 3, false);
    }

    static readonly MethodInfo stepFade = typeof(SummitGame).GetMethod("StepEndFade", NP);
    /// <summary>(fixui) MetaUi's toast, a frame (its Update, which batch mode never runs, steps it so).</summary>
    static readonly MethodInfo stepToast = typeof(MetaUi).GetMethod("StepToast", NP);
    /// <summary>The stills' names start with this (ENDSCREEN_PREFIX; 17 as they always have).</summary>
    static string pre = "17";

    static void OneCase(Phone ph, Ending e, string name, bool record, bool shots, string dir, string tag)
    {
        UsePhone(ph);
        Best(record);
        Setup(e);
        bool newBest = game.LastRecord;
        string title = F<Text>(hud, "big").text;
        var seen = new HashSet<string>();
        var faults = new List<string>(); var faultKeys = new HashSet<string>(); float gap = float.MaxValue;
        // (fixui) a mission finished as the run ended (the score or the finish one, in ToEnd): its toast waits for the
        // end screen to settle, then comes up over the points card, never over the slip, the title or the buttons
        meta.ToastClear();
        // (in the stills, only two endings get one, so the rest show the card's breakdown)
        bool stillToast = shots && stepToast != null && Missions.Today.Count > 0 && (e == Ending.BoardWiped || e == Ending.BallFinish);
        bool toasting = stepToast != null && Missions.Today.Count > 0 && (!shots || stillToast);
        if (toasting && !shots) meta.Toast(Missions.Today[0]);   // (in the stills: once the plain one is taken)
        var toastFaults = new List<string>(); float toastFirst = -1f; bool toastShot = false;
        var toastCard = (RectTransform)meta.transform.Find("Safe/Toast/ToastCard");
        float end = shots ? (stillToast ? 8f : 3.05f) : e == Ending.BoardCliff ? 16f : 6f;
        var chase = cam.GetComponent<ChaseCamera>();
        int n = 0;
        for (float t = 0f; t < end; t += Dt, n++)
        {
            if (stepFade != null) stepFade.Invoke(game, new object[] { Dt });   // (the end screen's fade in, as the game steps it)
            else { float a = Mathf.Clamp01(t / 1.4f); hud.SetAlpha(a); meta.SetEndAlpha(a); }   // (a game from before it had one: the fade as it was)
            r.Steer = 0f;
            if (shots || t < 1.5f) SnowballTest.Step(n); else game.TestPoints(Dt);
            HudOff();
            if (toasting) stepToast.Invoke(meta, new object[] { Dt });
            if (toasting && meta.ToastAlpha > 0.02f)
            {
                if (toastFirst < 0f) toastFirst = t;
                if (n % 3 == 0)
                {
                    Canvas.ForceUpdateCanvases();
                    var tp = Px(toastCard);
                    if (!Within(tp, SafePx(ph))) toastFaults.Add($"at {t:0.00} s the toast {R(tp)} outside the safe area");
                    foreach (var b in Blocks(new List<Transform>()))
                        if (b.name != "points card" && Meet(tp, b.px)) toastFaults.Add($"at {t:0.00} s the toast {R(tp)} meets {b.name} {R(b.px)}");
                }
            }
            if (shots)
            {
                // (the long bill also as it is carried up from where the last fall left it)
                if (e == Ending.BoardCliff && t >= 0.4f && t - Dt < 0.4f) Shot($"{dir}/{pre}-{ph.name}-{name}-carrying-{tag}.png", ph);
                // (and a finish in the middle of a combo as the combo banks)
                if ((e == Ending.BoardSurvivedBill || e == Ending.BallFinish) && t >= 0.25f && t - Dt < 0.25f) Shot($"{dir}/{pre}-{ph.name}-{name}-combo-banking-{tag}.png", ph);
                if (t >= 3.0f && t - Dt < 3.0f) { Shot($"{dir}/{pre}-{ph.name}-{name}-{tag}.png", ph); if (!stillToast) break; meta.Toast(Missions.Today[0]); }
                // (fixui) and the toast of a mission finished at the end, as it holds
                if (stillToast && !toastShot && meta.ToastAlpha >= 0.99f) { toastShot = true; Shot($"{dir}/{pre}-{ph.name}-{name}-toast-{tag}.png", ph); }
                if (stillToast && toastShot && t >= 3.0f) break;
                continue;
            }
            // from the first frame (whatever shows at all), every 25 ms: carried, fading in, printing, held, scrolling back and on
            if (n % 3 == 0)
            {
                foreach (var f in Faults(ph, seen, ref gap))
                {
                    string key = System.Text.RegularExpressions.Regex.Replace(f, @"\[[^\]]*\]", "");   // (each kind of fault once, at its first)
                    if (faultKeys.Add(key)) faults.Add($"at {t:0.00} s: {f}");
                }
            }
        }
        if (shots) return;
        Debug.Log($"ENDSCREEN {ph.name} {name}: \"{title}\" new best {newBest}, {game.Bill.Merged(true).Count} bill line(s), shown: {string.Join(", ", seen)}; slip to title {(gap < float.MaxValue ? gap.ToString("0") + " px" : "(no slip)")}");
        Check($"{ph.name} {name}: the title clear of the slip, the score and best lines, the buttons, the card and the rest, and all inside the safe area",
              faults.Count == 0 && seen.Contains("title") && seen.Contains("TO CAMP") && seen.Contains("RIDE AGAIN") && seen.Contains("points card") && newBest == record,
              faults.Count == 0 ? (newBest == record ? "" : $"new best {newBest}, wanted {record}") : string.Join("; ", faults));
        bool wantSlip = e != Ending.BoardClean;
        Check($"{ph.name} {name}: the slip {(wantSlip ? "shows" : "is not shown (nothing to bill)")}", seen.Contains("slip") == wantSlip);
        if (toasting)
        {
            Check($"{ph.name} {name}: a mission's toast from the end of the run waits for the end screen to settle, then shows over the points card, clear of the slip, the title, the score and best lines and the buttons",
                  toastFirst >= 0f && toastFaults.Count == 0, toastFirst < 0f ? "it never showed" : $"up at {toastFirst:0.00} s; " + string.Join("; ", toastFaults.GetRange(0, Mathf.Min(4, toastFaults.Count))));
            meta.ToastClear();
        }
    }

    // ---------------------------------------------------------------- stills

    static void Shot(string file, Phone ph)
    {
        var chase = cam.GetComponent<ChaseCamera>();
        body.Apply(Dt);
        typeof(ChaseCamera).GetMethod("LateUpdate", NP).Invoke(chase, null);
        var atmo = Object.FindFirstObjectByType<Atmosphere>();
        if (atmo != null) typeof(Atmosphere).GetMethod("LateUpdate", NP).Invoke(atmo, null);
        typeof(Forest).GetMethod("Draw", NP).Invoke(SnowballTest.props, null);
        CliffSpires.DrawNow();
        F<Smasher>(game, "smasher")?.Draw();
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = screenRt;
        var tex = new Texture2D(ph.w, ph.h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, ph.w, ph.h), 0, 0);
        // the phone's own: outside the safe area a little darker, the Dynamic Island and the home indicator drawn on
        var px = tex.GetPixels32();
        for (int y = 0; y < ph.h; y++)
        {
            bool outSafe = y < ph.bottom || y >= ph.h - ph.top;
            for (int x = 0; x < ph.w; x++)
            {
                int i = y * ph.w + x; var c = px[i];
                if (outSafe) { c.r = (byte)(c.r * 0.7f); c.g = (byte)(c.g * 0.7f); c.b = (byte)(c.b * 0.7f); }
                if (ph.island)
                {
                    // 126 x 37 pt, 11 pt down; the home bar 134 x 5 pt, 8 pt up (3 px to the pt)
                    float iy = ph.h - 33 - 55.5f, ix = ph.w * 0.5f;
                    float dx = Mathf.Max(0f, Mathf.Abs(x - ix) - (189f - 55.5f)), dy = y - iy;
                    if (dx * dx + dy * dy <= 55.5f * 55.5f) c = new Color32(0, 0, 0, 255);
                    float hy = 24 + 7.5f, hdx = Mathf.Max(0f, Mathf.Abs(x - ix) - (201f - 7.5f)), hdy = y - hy;
                    if (hdx * hdx + hdy * hdy <= 7.5f * 7.5f) c = new Color32(235, 235, 235, 255);
                }
                px[i] = c;
            }
        }
        tex.SetPixels32(px); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = null;
        Object.DestroyImmediate(tex);
        Debug.Log($"ENDSCREEN wrote {file}");
    }
}
