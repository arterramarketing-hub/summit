using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Summit;
using Progress = Summit.Progress;

/// <summary>
/// (snowpolish) Three small things the owner asked for, held:
///  - DOT: riding the snowball, nothing but the ball draws round it (no piece of the rider's kit, the chest torch,
///    the lamp's beam, the glow, the shield ...), by day and at night;
///  - VOICE: on the snowball no human voice of the rider's is started (screams, grunts, groans, the "nooo", the
///    buddy's lines) across runs with falls, airs and a burst; the cries of people it bowls over are theirs and kept;
///  - BIRDS: no birds (flocks, crows) and no birdsong or crows' cries at night or in a storm or heavy snow, on any ride;
///    birds about by clear and cloudy day as before.
/// Lines start POLISH; the last is "POLISH done: ... N failure(s)". Exits 1 on any failure.
/// Batch: -batchmode -nographics -quit -projectPath . -executeMethod PolishTest.Run
/// </summary>
public static class PolishTest
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 120f;
    static int fails, checks;
    static SummitGame game; static Rider r; static RiderBody body;

    static void Check(string what, bool ok, string got = "")
    {
        checks++; if (!ok) fails++;
        Debug.Log($"POLISH {(ok ? "PASS" : "FAIL")} {what} {got}");
    }

    public static void Run()
    {
        bool probe = System.Environment.GetEnvironmentVariable("POLISH_PROBE") == "1";
        try
        {
            Weather.TestChoice = 1;   // (the weather is built only if a test asks for one: CLEAR, and the birds' part changes it)
            SnowballTest.Boot();
            game = SnowballTest.game; r = SnowballTest.r; body = SnowballTest.body;
            Dot(probe);
            if (!probe) { Voice(); Birds(); }
        }
        catch (System.Exception e) { Debug.LogError("POLISH exception " + e); fails++; }
        Debug.Log($"POLISH done: {checks} checks, {fails} failure(s)");
        TimeOfDay.TestClock = -1f; Weather.TestChoice = -1;
        RiderInput.TestDrive = false; RiderInput.TestFingers = 0; MountainRiders.TestWant = -1;
        Progress.PickRide(RideKind.Snowboard);
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }

    static void Steps(int n) { for (int i = 0; i < n; i++) SnowballTest.Step(i); }

    // ---------------------------------------------------------------- the dot

    /// <summary>Every renderer drawing in the column round and over the ball (from its foot to 2.5 m over its top,
    /// 0.6 m out from its sides) that is not the ball, nor the world (the snow, the trees: anything bigger than a
    /// room), nor a particle (the spray it throws).</summary>
    static List<string> Round(bool all)
    {
        var found = new List<string>();
        var look = body.BallLook;
        Vector3 c = r.BallCentre; float rad = 0.5f * r.BallDiameter;
        var col = new Bounds(c + Vector3.up * 1.25f, new Vector3(2f * rad + 1.2f, 2f * rad + 2.5f, 2f * rad + 1.2f));
        foreach (var rd in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!rd.enabled || !rd.gameObject.activeInHierarchy) continue;
            if (look != null && rd.transform.IsChildOf(look)) continue;
            if (!rd.bounds.Intersects(col)) continue;
            bool particle = rd is ParticleSystemRenderer || rd is TrailRenderer;
            bool world = rd.bounds.size.magnitude > 12f || rd.transform.root.name == "SnowTrail";   // (the trough it rolls is the snow's)
            if (!all && (particle || world)) continue;
            string path = rd.name; for (var t = rd.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            found.Add($"{path} [{rd.GetType().Name}{(particle ? " particle" : "")}{(world ? " world" : "")}] at {rd.bounds.center - c} size {rd.bounds.size} mat {(rd.sharedMaterial != null ? rd.sharedMaterial.name : "none")}");
        }
        return found;
    }

    static void Dot(bool probe)
    {
        MountainRiders.TestWant = 0;
        SnowballTest.StartRun(1000, true, false);
        r.Steer = 0f;
        foreach (var (name, clock) in new[] { ("day", 1.4f), ("night", 3.4f) })
        {
            TimeOfDay.TestClock = clock; game.dayNight.ApplyNow();
            Steps(360);
            body.Apply(Dt); game.dayNight.ApplyNow();
            var near = Round(probe);
            if (probe) foreach (var s in near) Debug.Log($"POLISH PROBE {name}: {s}");
            Check($"DOT {name}: riding the snowball, nothing but the ball draws round and over it", near.Count == 0 && body.IsSnowball && body.BallLook != null && body.BallLook.gameObject.activeInHierarchy,
                  near.Count == 0 ? $"ball {r.BallDiameter:0.00} m" : string.Join("; ", near));
        }
        // and on a board, at night, the rider's kit is all still there (the torch on the chest)
        Progress.PickRide(RideKind.Snowboard);
        typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
        typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
        r.input = null; r.Steer = 0f;
        Steps(240); body.Apply(Dt); game.dayNight.ApplyNow();
        var torch = GameObject.Find("ChestTorch");
        Check("DOT on a board at night the chest torch is still worn", torch != null && torch.activeInHierarchy);
        TimeOfDay.TestClock = 1.4f; game.dayNight.ApplyNow();
    }

    // ---------------------------------------------------------------- the voice

    static object G(string f) => typeof(SummitGame).GetField(f, NP).GetValue(game);
    static void Call(string name, params object[] args)
    {
        foreach (var m in typeof(SummitGame).GetMethods(NP))
            if (m.Name == name && m.GetParameters().Length == args.Length) { m.Invoke(game, args); return; }
        throw new System.Exception("no SummitGame." + name);
    }

    /// <summary>Every voiced sound there is, asked for straight (the gate is SoundMix's own, whoever asks).</summary>
    static void AskAll(SoundMix fx)
    {
        foreach (Sfx k in System.Enum.GetValues(typeof(Sfx))) if (SoundMix.IsVoice(k)) fx.Play(k);
        fx.StartScreaming(); fx.ScreamHit(); fx.NoooFor(1.5f); fx.StopScreaming(true);
    }

    static void Voice()
    {
        var fx = (SoundMix)G("audioFx");
        // a wrecking run with the mountain's people on it: falls, airs, a burst, people bowled over
        MountainRiders.TestWant = -1;
        SnowballTest.StartRun(1000, true, true);
        SoundMix.RiderVoices = 0; SoundMix.PersonVoices = 0; SoundMix.VoicesHeld = 0; SoundMix.LastRiderVoice = null;
        int crashes = 0, airs = 0, bursts0 = r.BallBursts; bool wasAir = false;
        System.Action<string> onCrash = why => crashes++;
        r.Crash += onCrash;
        int n = 0;
        for (float t = 0f; t < 400f; t += Dt, n++)
        {
            r.Steer = r.Crashed ? 0f : SnowballTest.Steer(SnowballTest.Line.Wreck, t, r.Body.position);
            if (r.Crashed && r.CanGetUp) r.RequestUp = true;
            if (r.Crashed && r.StayDown) break;
            // (a burst for sure, whatever the line meets: most of its snow gone at once, as a hit too big for it takes it)
            if (n >= 2400 && bursts0 == r.BallBursts && !r.Crashed && r.InvincibleTime <= 0f && r.Running)
            {
                float was = r.BallDiameter;
                typeof(Rider).GetMethod("BallLose", NP).Invoke(r, new object[] { 0.95f });
                Debug.Log($"POLISH VOICE a burst at {t:0.0} s: ball {was:0.00} m to {r.BallDiameter:0.00} m, down {r.Crashed}, bursts {r.BallBursts - bursts0}");
            }
            SnowballTest.Step(n);
            if (r.Airborne && !wasAir) airs++;
            wasAir = r.Airborne;
            if (!r.Crashed && !r.Airborne && r.Z > Slope.FinishZ + 30f) break;
        }
        r.Crash -= onCrash;
        int bursts = r.BallBursts - bursts0;
        // and everything that cries out in the game, through the game's own doors, on the ball: a hard landing, a big
        // trick, a close call, a burst, a crevasse, then straight at the sound; and the end screen with a new best
        if ((string)G("state").ToString() == "Riding")
        {
            Call("OnRough", "Hard landing");
            Call("OnLink", new TrickLink { name = "Big Air", points = 900, kind = LinkKind.Air });
            Call("OnLink", new TrickLink { name = "Close call", points = 100, kind = LinkKind.CloseCall });
            Call("OnCrash", Rider.BurstCause);
            Call("OnCrash", "Crevasse");
        }
        AskAll(fx);
        foreach (var k in TopScores.Keys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetInt(TopScores.SplitKey, 1); TopScores.Forget();
        Call("ToEnd", "YOU SURVIVED", false, false);
        bool record = game.LastRecord;
        Debug.Log($"POLISH VOICE snowball run: {crashes} falls ({bursts} bursts), {airs} airs, rider voices {SoundMix.RiderVoices}, people's {SoundMix.PersonVoices}, held back {SoundMix.VoicesHeld}, end-screen new best {record}");
        Check("VOICE snowball: no voice of the rider's is started on the ball, across falls, airs, a burst, a crevasse and a new best", SoundMix.RiderVoices == 0 && crashes > 0 && airs > 0 && bursts > 0 && record && SoundMix.VoicesHeld > 0,
              $"started {SoundMix.RiderVoices}{(SoundMix.LastRiderVoice != null ? " (last " + SoundMix.LastRiderVoice + ")" : "")}; falls {crashes}, bursts {bursts}, airs {airs}, record {record}, held {SoundMix.VoicesHeld}");
        // the people it bowls over still cry out (theirs), and on a board the rider has a voice as ever
        int person = SoundMix.PersonVoices;
        fx.PlayPerson(Sfx.Yelp);
        Check("VOICE snowball: a person bowled over still cries out", SoundMix.PersonVoices == person + 1, $"{person} in the run");
        Progress.PickRide(RideKind.Snowboard);
        typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
        typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
        r.input = null;
        SoundMix.RiderVoices = 0;
        fx.StopScreaming(true); fx.Play(Sfx.Grunt); fx.StartScreaming(); fx.StopScreaming(true);
        Check("VOICE snowboard: the rider's voice as ever", SoundMix.RiderVoices >= 2, $"{SoundMix.RiderVoices} started");
    }

    // ---------------------------------------------------------------- the birds

    static void Birds()
    {
        var wild = (Wildlife)G("wild");
        var fx = (SoundMix)G("audioFx");
        var upd = typeof(Wildlife).GetMethod("Update", NP);
        var world = typeof(SoundMix).GetMethod("UpdateWorld", NP);
        Check("BIRDS the weather is on for this", Weather.Active != null, Weather.Active == null ? "(not built: Weather.TestChoice before the boot)" : "");
        foreach (var k in new[] { RideKind.Snowboard, RideKind.Snowball })
        {
            Progress.PickRide(k);
            typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
            typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
            r.input = null;
            // (WINDY: clear with blowing snow; FOG: in the cloud; CLOUD SEA: under a grey ceiling)
            foreach (var (name, clock, choice, want) in new[] { ("day clear", 1.4f, 1, true), ("day windy", 1.4f, 2, true), ("day fog", 1.4f, 5, true), ("day cloud sea", 1.4f, 6, true),
                                                                ("morning clear", 0.4f, 1, true), ("night clear", 3.4f, 1, false), ("day storm", 1.4f, 4, false), ("day snow", 1.4f, 3, false),
                                                                ("night storm", 3.4f, 4, false), ("day clear again", 1.4f, 1, true) })
            {
                TimeOfDay.TestClock = clock; Weather.TestChoice = choice;
                if (Weather.Active != null) Weather.Active.Step(0f);
                game.dayNight.ApplyNow();
                for (int i = 0; i < 3; i++) upd.Invoke(wild, null);
                int calls = SoundMix.BirdCalls;
                for (int i = 0; i < 40; i++) { upd.Invoke(wild, null); world.Invoke(fx, new object[] { 8f }); }
                calls = SoundMix.BirdCalls - calls;
                bool flock = wild.NearestFlock(r.transform.position, 1e5f, out _);
                int shown = wild.BirdsShown;
                string got = $"darkness {game.dayNight.Darkness:0.00}, weather {(Weather.Active != null ? Weather.Active.Base + (Weather.Active.Windy ? " windy" : "") + $" snow {Weather.Active.Now.snow:0.00}" : "off")}: {shown} birds, a flock to hear {flock}, {calls} calls";
                if (want) Check($"BIRDS {Rides.Of(k).Name} {name}: birds about", shown > 0 && flock, got);
                else Check($"BIRDS {Rides.Of(k).Name} {name}: no birds and nothing of them heard", shown == 0 && !flock && calls == 0, got);
            }
        }
        TimeOfDay.TestClock = 1.4f; Weather.TestChoice = 1;
    }
}
