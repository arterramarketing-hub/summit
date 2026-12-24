using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Summit;
using Progress = Summit.Progress;

/// <summary>
/// (fixui) The pause menu and the settings sheet laid out on the phone as it is, every tab, on an iPhone 15 Pro, a
/// Pro Max, an SE (16:9, the shortest iPhone) and an iPad (3:4): PAUSED (or SETTINGS), RESUME and RESTART RUN (or
/// DONE) and every tab inside the safe area and clear of each other, the rows shown inside the safe area and under the
/// tabs, and RESUME / DONE answering a tap where they are drawn. On TUNE (more rows than any screen has room for) the
/// list scrolls under a finger: dragged up, its last row (RESET SHARED SLIDERS) comes into view inside the safe area and
/// answers a tap; a drag that starts on a slider and goes up and down scrolls and leaves the slider as it was. The
/// menu opens on its first tab every time.
/// Lines start PAUSELAYOUT; the last is "PAUSELAYOUT done: N checks, M failure(s)". Exits 1 on any failure.
/// Check:  -batchmode -nographics -quit -projectPath . -executeMethod PauseLayoutTest.Run
/// Stills: -batchmode -quit -projectPath . -executeMethod PauseLayoutTest.Shots (no -nographics: it renders);
///         PAUSELAYOUT_OUT=dir, PAUSELAYOUT_TAG=before|after (18-PHONE-pause-....-TAG.png).
/// </summary>
public static class PauseLayoutTest
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 120f;
    static int fails, checks;
    static SummitGame game; static Rider r; static RiderBody body; static Camera cam; static Hud hud; static MetaUi meta;

    struct Phone { public string name; public int w, h, top, bottom; public bool island; }
    static readonly Phone[] Phones =
    {
        new Phone { name = "iphone", w = 1179, h = 2556, top = 177, bottom = 102, island = true },    // iPhone 15/16 Pro: 59 pt and 34 pt
        new Phone { name = "promax", w = 1290, h = 2796, top = 177, bottom = 102, island = true },    // iPhone 15 Pro Max
        new Phone { name = "se", w = 750, h = 1334, top = 0, bottom = 0 },                          // iPhone SE: 16:9
        new Phone { name = "ipad", w = 1620, h = 2160, top = 0, bottom = 0 },                       // iPad (9th): 3:4
    };

    static void Check(string what, bool ok, string got = "")
    {
        checks++; if (!ok) fails++;
        Debug.Log($"PAUSELAYOUT {(ok ? "PASS" : "FAIL")} {what} {got}");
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
        string dir = System.Environment.GetEnvironmentVariable("PAUSELAYOUT_OUT") ?? "pause-shots";
        string tag = System.Environment.GetEnvironmentVariable("PAUSELAYOUT_TAG") ?? "after";
        try
        {
            if (shots) { SummitImport.EnsureSnowTextures(); SummitImport.EnsureSky(); SummitImport.EnsureBackdrop(); ShaderUtil.allowAsyncCompilation = false; Directory.CreateDirectory(dir); }
            SnowballTest.Boot();
            game = SnowballTest.game; r = SnowballTest.r; body = SnowballTest.body; cam = SnowballTest.cam;
            hud = F<Hud>(game, "hud");
            meta = F<MetaUi>(game, "meta");
            meta.UseCamera(cam);
            if (shots) { SnowballTest.OwnCamera = true; MountainRiders.TestNoDraw = true; ChaseCamera.TestDt = 2 * Dt; TimeOfDay.TestClock = 1.4f; game.dayNight.ApplyNow(); }
            var hc = hud.GetComponent<Canvas>(); hc.renderMode = RenderMode.ScreenSpaceCamera; hc.worldCamera = cam; hc.planeDistance = 0.6f;
            var vol = Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();
            if (vol != null && vol.profile.TryGet(out UnityEngine.Rendering.Universal.LensDistortion ld)) ld.intensity.Override(0f);
            SnowballTest.Mountain(1000);
            foreach (var ph in Phones) OnePhone(ph, shots, dir, tag);
        }
        catch (System.Exception e) { Debug.LogError("PAUSELAYOUT exception " + e); fails++; }
        Debug.Log($"PAUSELAYOUT done: {checks} checks, {fails} failure(s)");
        try { if ((bool)typeof(SummitGame).GetField("paused", NP).GetValue(game)) Call("SetPaused", false); } catch { }
        Brand.TestSafe = null;
        if (cam != null) cam.targetTexture = null;
        if (screenRt != null) { Object.DestroyImmediate(screenRt); screenRt = null; }
        ChaseCamera.TestDt = 0f; SnowballTest.OwnCamera = false; MountainRiders.TestNoDraw = false; TimeOfDay.TestClock = -1f;
        RiderInput.TestDrive = false; RiderInput.TestFingers = 0;
        Tuning.Reset();
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(shots ? 0 : fails == 0 ? 0 : 1);
    }

    // ---------------------------------------------------------------- the screen

    static RenderTexture screenRt;

    static void UsePhone(Phone ph)
    {
        if (screenRt != null) { cam.targetTexture = null; Object.DestroyImmediate(screenRt); }
        screenRt = new RenderTexture(ph.w, ph.h, 24);
        cam.targetTexture = screenRt; cam.aspect = ph.w / (float)ph.h;
        Brand.TestSafe = new Rect(0f, ph.bottom / (float)ph.h, 1f, (ph.h - ph.top - ph.bottom) / (float)ph.h);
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
        Debug.Log($"PAUSELAYOUT screen {ph.name} {ph.w}x{ph.h}: canvas {cr.width:0}x{cr.height:0} at x{scale:0.000}");
    }

    static Rect SafePx(Phone ph) => new Rect(0f, ph.bottom, ph.w, ph.h - ph.top - ph.bottom);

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

    /// <summary>A line of type as it stands (its letters' width and line height, where its alignment puts them).</summary>
    static Rect TextPx(Text t)
    {
        var rt = t.rectTransform; Rect rc = rt.rect;
        float w = t.preferredWidth, h = t.preferredHeight;
        int col = (int)t.alignment % 3, row = (int)t.alignment / 3;
        float x0 = col == 0 ? rc.xMin : col == 1 ? rc.center.x - w * 0.5f : rc.xMax - w;
        float y1 = row == 0 ? rc.yMax : row == 1 ? rc.center.y + h * 0.5f : rc.yMin + h;
        Vector2 a = ToPx(rt, rt.TransformPoint(new Vector3(x0, y1 - h))), b = ToPx(rt, rt.TransformPoint(new Vector3(x0 + w, y1)));
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    /// <summary>A point in the canvas's pixels (as Px gives them) where the camera sees it on the screen: what a finger
    /// there reports. (The camera has moved with the run since the canvas was last placed in front of it: taps go through it.)</summary>
    static Vector2 Cam(Vector2 px)
    {
        var root = hud.GetComponent<Canvas>(); var rr = (RectTransform)root.transform;
        Vector2 local = px / root.scaleFactor + rr.rect.min;
        return RectTransformUtility.WorldToScreenPoint(cam, rr.TransformPoint(local));
    }

    static string R(Rect p) => $"[{p.xMin:0},{p.yMin:0} .. {p.xMax:0},{p.yMax:0}]";
    static bool Meet(Rect a, Rect b) => a.xMin < b.xMax - 0.5f && b.xMin < a.xMax - 0.5f && a.yMin < b.yMax - 0.5f && b.yMin < a.yMax - 0.5f;
    static bool Within(Rect a, Rect safe) => a.xMin >= safe.xMin - 0.5f && a.xMax <= safe.xMax + 0.5f && a.yMin >= safe.yMin - 0.5f && a.yMax <= safe.yMax + 0.5f;

    static Transform Deep(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++) { var t = Deep(root.GetChild(i), name); if (t != null) return t; }
        return null;
    }

    static RectTransform Sheet => (RectTransform)hud.transform.Find("Pause/Settings");
    /// <summary>The rows' scrolling window, if the sheet has one (fixui); null on a sheet without.</summary>
    static RectTransform View => (RectTransform)Deep(Sheet, "List");

    /// <summary>The part of a row that can be seen: the row's rectangle, clipped to the list's window if there is one.</summary>
    static Rect Seen(RectTransform row, out bool any)
    {
        Rect p = Px(row);
        var v = View;
        if (v != null)
        {
            Rect w = Px(v);
            p = Rect.MinMaxRect(Mathf.Max(p.xMin, w.xMin), Mathf.Max(p.yMin, w.yMin), Mathf.Min(p.xMax, w.xMax), Mathf.Min(p.yMax, w.yMax));
        }
        any = p.width > 1f && p.height > 1f;
        return p;
    }

    // ---------------------------------------------------------------- the checks

    /// <summary>What is wrong with the menu as it is now, on this tab (empty: nothing).</summary>
    static List<string> Faults(Phone ph, bool run, int tab)
    {
        Canvas.ForceUpdateCanvases();
        var bad = new List<string>();
        Rect safe = SafePx(ph);
        var blocks = new List<(string name, Rect px)>();
        var title = hud.transform.Find("Pause/PauseTop/PausedTitle").GetComponent<Text>();
        blocks.Add(("title " + title.text, TextPx(title)));
        foreach (var b in run ? new[] { "RestartRun", "Resume" } : new[] { "Done" })
            blocks.Add((b, Px((RectTransform)hud.transform.Find("Pause/PauseTop/" + b))));
        var sheet = hud.PauseSettings;
        Rect tabs = default; bool firstTab = true;
        for (int k = 0; k < Hud.TabName.Length; k++)
        {
            var t = (RectTransform)Deep(Sheet, Hud.TabName[k] + "Tab");
            if (t == null) continue;
            var p = Px(t);
            if (!Within(p, safe)) bad.Add($"tab {Hud.TabName[k]} {R(p)} outside the safe area {R(safe)}");
            tabs = firstTab ? p : Rect.MinMaxRect(Mathf.Min(tabs.xMin, p.xMin), Mathf.Min(tabs.yMin, p.yMin), Mathf.Max(tabs.xMax, p.xMax), Mathf.Max(tabs.yMax, p.yMax));
            firstTab = false;
        }
        blocks.Add(("tab row", tabs));
        for (int i = 0; i < blocks.Count; i++)
        {
            if (!Within(blocks[i].px, safe)) bad.Add($"{blocks[i].name} {R(blocks[i].px)} outside the safe area {R(safe)}");
            for (int j = i + 1; j < blocks.Count; j++)
                if (Meet(blocks[i].px, blocks[j].px))
                    bad.Add($"{blocks[i].name} {R(blocks[i].px)} meets {blocks[j].name} {R(blocks[j].px)}");
        }
        // the rows to be seen: inside the safe area, under the tabs
        int shown = 0;
        foreach (var lbl in RowLabels(tab))
        {
            var row = (RectTransform)Deep(Sheet, lbl);
            if (row == null || !row.gameObject.activeInHierarchy) continue;
            var p = Seen(row, out bool any);
            if (!any) continue;
            shown++;
            if (!Within(p, safe)) bad.Add($"row {lbl} {R(p)} outside the safe area");
            if (p.yMax > tabs.yMin + 0.5f) bad.Add($"row {lbl} {R(p)} over the tabs {R(tabs)}");
        }
        if (shown == 0) bad.Add("no row to be seen");
        // the way out answers a tap where it is drawn
        var way = (RectTransform)hud.transform.Find("Pause/PauseTop/" + (run ? "Resume" : "Done"));
        Vector2 c = Px(way).center;
        bool hit = run ? hud.OnResume(Cam(c)) : hud.OnDone(Cam(c));
        if (!hit) bad.Add($"{(run ? "RESUME" : "DONE")} does not answer a tap at its middle {c}");
        return bad;
    }

    static List<string> RowLabels(int tab)
    {
        var list = new List<string>();
        var sheet = hud.PauseSettings;
        // (from each row's text, "TAB / LABEL = value": Labels() runs the labels together, spaces and all)
        for (int i = 0; ; i++)
        {
            string t;
            try { t = sheet.RowText(i); } catch { break; }
            string tabName = t.Substring(0, t.IndexOf(" / "));
            string rest = t.Substring(t.IndexOf(" / ") + 3);
            string label = rest.Substring(0, rest.IndexOf(" = "));
            if (tabName == Hud.TabName[tab]) list.Add(label);
        }
        return list;
    }

    static int RowIndex(string tab, string label) => hud.PauseSettings.RowIndex(tab, label);

    /// <summary>A finger: down at `from`, moved to `to` over `frames` frames, lifted. As the game feeds the sheet: a
    /// press goes to the menu's buttons, then the sheet; each frame after, the drag.</summary>
    static void Swipe(Vector2 from, Vector2 to, int frames)
    {
        hud.OnPauseSettings(Cam(from));
        for (int i = 1; i <= frames; i++) hud.PauseDrag(Cam(Vector2.Lerp(from, to, i / (float)frames)), true);
        hud.PauseDrag(Cam(to), false);
    }

    static void Tap(Vector2 at)
    {
        hud.OnPauseSettings(Cam(at));
        hud.PauseDrag(Cam(at), true);
        hud.PauseDrag(Cam(at), false);
    }

    static void OnePhone(Phone ph, bool shots, string dir, string tag)
    {
        UsePhone(ph);
        Tuning.Reset();
        // a run under way, paused
        MountainRiders.TestWant = 0;
        Progress.PickRide(RideKind.Snowboard); r.Tube = false; body.SetTube(false);
        typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
        typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
        r.input = null;
        cam.GetComponent<ChaseCamera>().Snap(); hud.Clear(); hud.SetAlpha(1f);
        for (int i = 0; i < 90; i++) { r.Steer = 0f; SnowballTest.Step(i); }
        Call("SetPaused", true);
        var sheet = hud.PauseSettings;
        Debug.Log($"PAUSELAYOUT {ph.name} the canvas as the camera sees it: corners at {Cam(Vector2.zero)} and {Cam(new Vector2(ph.w, ph.h))} (screen {ph.w}x{ph.h})");
        for (int k = 0; k < Hud.TabName.Length; k++)
        {
            hud.ShowTab(k);
            var f = Faults(ph, true, k);
            Check($"{ph.name} pause {Hud.TabName[k]}: PAUSED, RESTART RUN, RESUME and the tabs inside the safe area and clear of each other, the rows under the tabs, RESUME answering", f.Count == 0, string.Join("; ", f));
            if (shots && (k == 0 || k == 4)) Shot($"{dir}/18-{ph.name}-pause-{Hud.TabName[k].ToLowerInvariant()}-{tag}.png", ph);
        }

        // TUNE: the list under a finger
        hud.ShowTab(4);
        Canvas.ForceUpdateCanvases();
        int reset = RowIndex("TUNE", "RESET SHARED SLIDERS"), first = RowIndex("TUNE", "THIS RIDE");
        var resetRt = (RectTransform)Deep(Sheet, "RESET SHARED SLIDERS");
        var firstRt = (RectTransform)Deep(Sheet, "THIS RIDE");
        var view = View;
        Rect win = view != null ? Px(view) : Px(firstRt);
        // a finger on a row's name near the foot of the list, pushed up to near its top, over and over
        float gx = Mathf.Lerp(win.xMin, win.xMax, 0.15f);
        Vector2 low = new Vector2(gx, win.yMin + win.height * 0.08f), high = new Vector2(gx, win.yMax - win.height * 0.08f);
        for (int n = 0; n < 9; n++) Swipe(low, high, 12);   // (ridetune: a longer list)
        Canvas.ForceUpdateCanvases();
        var rp = Seen(resetRt, out bool resetSeen);
        bool whole = resetSeen && Mathf.Abs(rp.height - Px(resetRt).height) < 1f;
        Check($"{ph.name} TUNE: dragged up, the last row (RESET SHARED SLIDERS) comes into view, whole, inside the safe area",
              whole && Within(rp, SafePx(ph)), $"seen {R(rp)} of {R(Px(resetRt))}, safe {R(SafePx(ph))}");
        if (shots) Shot($"{dir}/18-{ph.name}-pause-tune-scrolled-{tag}.png", ph);
        // and it answers a tap there: a knob moved, RESET puts it back
        float def = Rider.CarveRadius;
        Rider.CarveRadius = def + 1f; Tuning.Save(Tuning.Knobs.Find(k => k.key == "radius"));
        Tap(rp.center);
        Check($"{ph.name} TUNE: a tap on RESET there puts the knobs back", Mathf.Approximately(Rider.CarveRadius, def), $"tightest carve {Rider.CarveRadius:0.00}, default {def:0.00}");
        var f2 = Faults(ph, true, 4);
        Check($"{ph.name} TUNE scrolled to its foot: PAUSED, the buttons and the tabs still inside the safe area", f2.Count == 0, string.Join("; ", f2));
        // back down: the first row in view again; a drag that starts on a slider, up then down, leaves it as it was
        for (int n = 0; n < 9; n++) Swipe(high, low, 12);
        Canvas.ForceUpdateCanvases();
        var fp = Seen(firstRt, out bool firstSeen);
        Check($"{ph.name} TUNE: dragged back down, the first row is in view again", firstSeen && Mathf.Abs(fp.height - Px(firstRt).height) < 1f, R(fp));
        float turn = r.Feel.TurnRate;
        Rect rail = Px((RectTransform)Deep(Deep(Sheet, "TURN SHARPNESS"), "Rail"));
        Vector2 Along(float t) => new Vector2(Mathf.Lerp(rail.xMin, rail.xMax, t), rail.center.y);
        Vector2 on = Along(0.95f);
        hud.OnPauseSettings(Cam(on));
        for (int i = 1; i <= 10; i++) hud.PauseDrag(Cam(on + Vector2.up * (win.height * 0.3f * i / 10f)), true);
        hud.PauseDrag(Cam(on), true); hud.PauseDrag(Cam(on), false);
        Check($"{ph.name} TUNE: a drag that starts on a slider and runs up the list leaves the slider where it was", Mathf.Abs(r.Feel.TurnRate - turn) < 1e-4f, $"{turn:0.00} -> {r.Feel.TurnRate:0.00}");
        // and a finger along a slider still sets it
        on = Along(0.1f);
        hud.OnPauseSettings(Cam(on));
        for (int i = 1; i <= 6; i++) hud.PauseDrag(Cam(on + Vector2.right * (i * 4f)), true);
        hud.PauseDrag(Cam(Along(0.9f)), true); hud.PauseDrag(Cam(Along(0.9f)), false);
        Check($"{ph.name} TUNE: a finger along a slider still sets it", r.Feel.TurnRate > turn + 0.05f, $"{turn:0.00} -> {r.Feel.TurnRate:0.00}");
        Tuning.Reset();

        // the menu opens on its first tab every time
        hud.ShowTab(4);
        Call("SetPaused", false);
        Call("SetPaused", true);
        Check($"{ph.name}: paused again, the menu opens on its first tab", hud.PauseTab == 0, $"tab {hud.PauseTab}");
        Call("SetPaused", false);

        // down after a fall, the tap-to-get-up cue showing: a mission's toast comes up clear of it
        var stepToast = typeof(MetaUi).GetMethod("StepToast", NP);
        if (stepToast != null && Missions.Today.Count > 0)
        {
            r.DoCrash("Tree!");
            for (int i = 0; i < 30; i++) { r.Steer = 0f; SnowballTest.Step(i); }
            meta.ToastClear();
            meta.Toast(Missions.Today[0]);
            Rect cue = default, card = default; bool met = false;
            var ripple = (RectTransform)hud.transform.Find("Safe/TapRipple");
            float half = 75f * hud.GetComponent<Canvas>().scaleFactor;   // (the ripple at its widest: 150 across)
            for (int i = 0; i < 120; i++)
            {
                hud.SetTapCue(true);
                stepToast.Invoke(meta, new object[] { Dt });
                if (i % 10 != 9) continue;
                Canvas.ForceUpdateCanvases();
                Vector2 c = Px(ripple).center;
                cue = new Rect(c.x - half, c.y - half, 2f * half, 2f * half);
                card = Px((RectTransform)meta.transform.Find("Safe/Toast/ToastCard"));
                if (meta.ToastAlpha > 0.02f && Meet(card, cue)) met = true;
            }
            Check($"{ph.name} down after a fall: a mission's toast stays clear of the tap-to-get-up cue", !met && meta.ToastAlpha > 0.5f, $"toast {R(card)}, cue {R(cue)}, alpha {meta.ToastAlpha:0.00}");
            if (shots) Shot($"{dir}/18-{ph.name}-run-toast-over-tapcue-{tag}.png", ph);
            hud.SetTapCue(false); meta.ToastClear();
        }

        // a fall's slip printing a long name with a big amount: as the amount stamps in it never reaches the name
        var stepReceipt = typeof(Hud).GetMethod("StepReceipt", NP);
        var linesF = typeof(Hud).GetField("rLines", NP);
        if (stepReceipt != null && linesF != null)
        {
            hud.BillLine("Open fracture, femur, with surgical repair", 123456, 3, false);
            hud.BillLine("Collapsed lung", 9999, 2, false);
            float worstGap = float.MaxValue; string worstRow = ""; bool shot = false;
            for (int i = 0; i < 150; i++)
            {
                stepReceipt.Invoke(hud, new object[] { Dt, true });
                foreach (var row in (System.Collections.IList)linesF.GetValue(hud))
                {
                    var rt = (RectTransform)row.GetType().GetField("rt").GetValue(row);
                    var name = (Text)row.GetType().GetField("name").GetValue(row);
                    var amount = (Text)row.GetType().GetField("amount").GetValue(row);
                    if (amount.color.a < 0.05f || string.IsNullOrEmpty(name.text)) continue;
                    float nameRight = name.rectTransform.anchoredPosition.x + name.preferredWidth * name.rectTransform.localScale.x;
                    float amountLeft = rt.rect.width + amount.rectTransform.anchoredPosition.x - amount.preferredWidth * amount.rectTransform.localScale.x;
                    float gap = amountLeft - nameRight;
                    if (gap < worstGap) { worstGap = gap; worstRow = $"\"{name.text}\" / \"{amount.text}\" at x{amount.rectTransform.localScale.x:0.00}"; }
                    if (shots && !shot && amount.color.a > 0.2f && name.text.Length > 30) { shot = true; Shot($"{dir}/18-{ph.name}-receipt-stamping-{tag}.png", ph); }
                }
            }
            Check($"{ph.name} fall slip: an amount stamping in never reaches its row's name", worstGap >= 0f, $"closest {worstGap:0.0} ({worstRow})");
        }

        // the same sheet from the start pad: SETTINGS and DONE
        typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
        Call("OpenSettings");
        for (int k = 0; k < Hud.TabName.Length; k++)
        {
            hud.ShowTab(k);
            var f = Faults(ph, false, k);
            Check($"{ph.name} settings {Hud.TabName[k]}: SETTINGS, DONE and the tabs inside the safe area and clear of each other, DONE answering", f.Count == 0, string.Join("; ", f));
        }
        Call("CloseSettings");
        Call("OpenSettings");
        Check($"{ph.name}: settings again, they open on the first tab", hud.PauseTab == 0, $"tab {hud.PauseTab}");
        Call("CloseSettings");

        // the start pad's RIDE button: every ride's name with a seven-figure best inside the button
        var btn = (RectTransform)hud.transform.Find("Safe/RiderButton");
        var label = F<Text>(hud, "riderLabel");
        string worst = ""; float most = 0f;
        foreach (RideKind k in System.Enum.GetValues(typeof(RideKind)))
        {
            foreach (bool tube in k == RideKind.Snowboard ? new[] { false, true } : new[] { false })
            {
                Progress.PickRide(k); r.Tube = tube;
                TopScores.Submit(TopScores.Slot(k, tube), 9_999_999);
                Call("ShowRider");
                Canvas.ForceUpdateCanvases();
                float w = Brand.Width(label) * label.rectTransform.localScale.x;
                if (w > most) { most = w; worst = label.text; }
            }
        }
        r.Tube = false; Progress.PickRide(RideKind.Snowboard);
        Check($"{ph.name} start pad: the RIDE button's words fit inside it, every ride with a seven-figure best", most <= btn.rect.width - 2f * 24f, $"widest \"{worst}\" {most:0} of {btn.rect.width:0}");
        if (shots)
        {
            Progress.PickRide(RideKind.Bike); Call("ShowRider");
            cam.GetComponent<ChaseCamera>().Snap();
            Shot($"{dir}/18-{ph.name}-start-pad-ride-{tag}.png", ph);
            Progress.PickRide(RideKind.Snowboard); Call("ShowRider");
        }
    }

    // ---------------------------------------------------------------- stills (as EndScreenTest draws them)

    static void Shot(string file, Phone ph)
    {
        var chase = cam.GetComponent<ChaseCamera>();
        body.Apply(Dt);
        typeof(ChaseCamera).GetMethod("LateUpdate", NP).Invoke(chase, null);
        var atmo = Object.FindFirstObjectByType<Atmosphere>();
        if (atmo != null) typeof(Atmosphere).GetMethod("LateUpdate", NP).Invoke(atmo, null);
        typeof(Forest).GetMethod("Draw", NP).Invoke(SnowballTest.props, null);
        CliffSpires.DrawNow();
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = screenRt;
        var tex = new Texture2D(ph.w, ph.h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, ph.w, ph.h), 0, 0);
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
        Debug.Log($"PAUSELAYOUT wrote {file}");
    }
}
