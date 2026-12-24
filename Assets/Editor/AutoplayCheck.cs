using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Summit;

/// <summary>
/// The device checks' autoplay, in the editor: launched as the phone is (SUMMIT_AUTOPLAY=1, SUMMIT_RIDE=snowball), the
/// game is silent, the run is ridden on the ride SUMMIT_RIDE names, and nothing the run does reaches the player's save
/// (DeviceTest.NoSave): a record score, the run's points, a mission paid, the tube put on, a ride picked by hand.
/// Every write held back is logged by the game as "SUMMIT NOSAVE ..."; this counts them. With NoSave off, the same
/// writes do reach PlayerPrefs (the guards hold back only the test's).
/// Lines start AUTOPLAY; exit 1 on a failure.
/// Run: SUMMIT_AUTOPLAY=1 SUMMIT_RIDE=snowball Unity -batchmode -nographics -quit -projectPath . -executeMethod AutoplayCheck.Run -logFile autoplay.log
/// </summary>
public static class AutoplayCheck
{
    const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 120f;
    static int fails, checks;
    static readonly List<string> held = new List<string>();

    static void Check(string what, bool ok, string got = "")
    {
        checks++; if (!ok) fails++;
        Debug.Log($"AUTOPLAY {(ok ? "PASS" : "FAIL")} {what} {got}");
    }

    static void Heard(string msg, string trace, LogType t) { if (msg.StartsWith("SUMMIT NOSAVE ")) held.Add(msg.Substring(14)); }

    /// <summary>The save as PlayerPrefs holds it, for the keys a run can touch.</summary>
    static Dictionary<string, string> Snapshot()
    {
        var ints = new List<string> { "summit_points", "summit_points_life", "summit_ride", Progress.TubeKey, TopScores.OverallKey, "summit_alyssa_talk", Forest.TreesPref, "summit_timelock" };
        ints.AddRange(TopScores.Keys());
        foreach (Progress.Up u in System.Enum.GetValues(typeof(Progress.Up))) ints.Add("summit_up_" + u);
        var d = new Dictionary<string, string>();
        foreach (var k in ints) d[k] = PlayerPrefs.HasKey(k) ? PlayerPrefs.GetInt(k).ToString() : "(none)";
        d["summit_clock"] = PlayerPrefs.HasKey("summit_clock") ? PlayerPrefs.GetFloat("summit_clock").ToString("0.000") : "(none)";
        d["summit_missions"] = PlayerPrefs.HasKey("summit_missions") ? PlayerPrefs.GetString("summit_missions") : "(none)";
        return d;
    }

    static string Changed(Dictionary<string, string> a, Dictionary<string, string> b)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var kv in a) if (b[kv.Key] != kv.Value) sb.Append($" {kv.Key}: {kv.Value} -> {b[kv.Key]};");
        return sb.ToString();
    }

    public static void Run()
    {
        Application.logMessageReceived += Heard;
        try
        {
            string envRide = System.Environment.GetEnvironmentVariable("SUMMIT_RIDE");
            Check("launched as the phone is (SUMMIT_AUTOPLAY=1, SUMMIT_RIDE=snowball)", DeviceTest.Autoplay && DeviceTest.NoSave && envRide != null && envRide.ToLowerInvariant() == "snowball",
                  $"autoplay={DeviceTest.Autoplay} nosave={DeviceTest.NoSave} SUMMIT_RIDE={envRide ?? "(unset)"}");
            AudioListener.volume = 1f;   // (BatchMute holds it at 0 between editor updates; the game's own Awake must)
            var game = TestHarness.Boot();
            Physics.simulationMode = SimulationMode.Script;
            Check("SILENT: the game's start-up turned the listener down", AudioListener.volume == 0f, $"volume {AudioListener.volume}");
            Check("RIDE: SUMMIT_RIDE picks the snowball for this launch", Progress.Ride == RideKind.Snowball && !Progress.Tube, $"ride {Progress.Ride} tube {Progress.Tube}");

            var before = Snapshot();
            // as the autoplay goes: the camp, then the pad, then the run (SummitGame.Update, State.Hub and State.Ready)
            var r = game.rider; var body = game.body;
            typeof(SummitGame).GetMethod("ToReady", NP, null, new[] { typeof(bool) }, null).Invoke(game, new object[] { false });
            typeof(SummitGame).GetMethod("ToRiding", NP).Invoke(game, null);
            r.input = null; r.Steer = 0f;
            float z0 = r.Z;
            for (int i = 0; i < 360 && !r.Crashed; i++) { TestHarness.Step(r, body, Dt); if (i % 2 == 1) body.Apply(2 * Dt); }
            Check("SNOWBALL: the run starts on the ball, and it rolls and grows", r.Ride == RideKind.Snowball && r.Snowball && body.IsSnowball && r.BallDiameter > 0f && r.Z - z0 > 5f,
                  $"ride {r.Ride} ball={r.Snowball} drawn={body.IsSnowball} diameter {r.BallDiameter:0.00} m, {r.Z - z0:0} m down in 3 s");

            // the end of a record run, as the autoplay reaches it after a fatal fall (SummitGame.ToEnd: TopScores.Submit,
            // Missions, Progress.EndRun)
            typeof(SummitGame).GetField("trickPoints", NP).SetValue(game, 5000000);
            typeof(SummitGame).GetMethod("ToEnd", NP).Invoke(game, new object[] { "YOU SURVIVED", false, false });
            Check("END: the run ended as a record", game.LastRecord, $"record={game.LastRecord}");
            // and everything else a launch can save on its way
            Progress.Add(1234);
            Missions.ForceComplete(0);
            Missions.Flush();
            CampTalk.Next();
            TimeOfDay.TestClock = -1f; TimeOfDay.Save(); TimeOfDay.TestClock = 1f + TimeOfDay.HeldAt;
            TopScores.Forget(); TopScores.Migrate();
            Progress.PickTube();
            Check("TUBE: put on in memory, not saved", Progress.Tube, $"tube {Progress.Tube}");
            Progress.PickRide(RideKind.Skis);
            Check("PICK: a ride picked by hand is ridden (SUMMIT_RIDE's forgotten), not saved", Progress.Ride == RideKind.Skis && !Progress.Tube, $"ride {Progress.Ride} tube {Progress.Tube}");
            var after = Snapshot();
            string diff = Changed(before, after);
            Check("NOSAVE: nothing reached the player's save", diff.Length == 0, diff.Length == 0 ? $"({before.Count} keys unchanged)" : diff);
            Check("NOSAVE: each write held back was logged", held.Count >= 6, $"{held.Count} held back");
            foreach (var h in held) Debug.Log("AUTOPLAY would have written: " + h);

            // the guards hold back only the test's writes: with NoSave off the same calls save (TestPrefs puts them back)
            DeviceTest.NoSave = false;
            int slot = TopScores.Slot(RideKind.Snowball, false);
            TopScores.Submit(slot, 4242);
            Missions.Flush();
            Progress.PickRide(RideKind.Bike);
            Check("SAVES: with NoSave off, a best, the missions and a pick are written", PlayerPrefs.GetInt(TopScores.Key(slot), 0) == 4242 && PlayerPrefs.HasKey("summit_missions") && PlayerPrefs.GetInt("summit_ride", -1) == (int)RideKind.Bike,
                  $"best {PlayerPrefs.GetInt(TopScores.Key(slot), 0)}, missions {(PlayerPrefs.HasKey("summit_missions") ? "saved" : "none")}, ride {PlayerPrefs.GetInt("summit_ride", -1)}");
            DeviceTest.NoSave = DeviceTest.Autoplay;
        }
        catch (System.Exception e) { Debug.LogError("AUTOPLAY exception " + e); fails++; }
        Application.logMessageReceived -= Heard;
        Debug.Log(fails == 0 ? $"AUTOPLAY PASS ({checks} checks)" : $"AUTOPLAY FAIL ({fails} of {checks})");
        Physics.simulationMode = SimulationMode.FixedUpdate;
        TestPrefs.Restore();
        TestHarness.Exit(fails == 0);
    }
}
