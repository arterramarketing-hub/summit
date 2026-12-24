using System.Collections.Generic;
using UnityEngine;

namespace Summit
{
    /// <summary>
    /// steerB: the feel's own numbers, live, for playtesting: the pause menu's TUNE tab draws one slider per knob (SettingsSheet
    /// AddSlider), each setting the very static the physics or the camera reads, so a value dragged mid-run is felt the
    /// moment the run resumes. Kept in PlayerPrefs ("summit_tune_" + key); RESET SHARED SLIDERS puts back the numbers the
    /// game ships with (taken from the statics before anything saved is applied).
    ///
    /// steerfeel: the steering is a new model (an edge that carves: RiderMove.cs), so the knobs are its own, ranged
    /// round its defaults, and what a player had saved for the old model's knobs is dropped once (Version): numbers
    /// tuned for the old steering would be nonsense on the new one, and some keys are reused. The TURN setting
    /// (SteerPrefs) goes back to its middle with them, for the same reason.
    ///
    /// ridetune: over them on the tab, each ride's own (RideKnob): what is being ridden now, against how it ships.
    /// </summary>
    public static class Tuning
    {
        public class Knob
        {
            public string label, key, unit;
            public float min, max, def, step;
            public System.Func<float> get;
            public System.Action<float> set;
            /// <summary>The value as the slider shows it.</summary>
            public string Text => Format(get());
            public string Format(float v) => (step >= 1f ? v.ToString("0") : step >= 0.1f ? v.ToString("0.0") : v.ToString("0.00")) + unit;
            /// <summary>Where it sits along its slider, 0..1.</summary>
            public float T { get => Mathf.InverseLerp(min, max, get()); set => Set(Mathf.Lerp(min, max, Mathf.Clamp01(value))); }
            public void Set(float v)
            {
                v = Mathf.Clamp(v, min, max);
                if (step > 0f) v = Mathf.Round(v / step) * step;
                set(v);
            }
        }

        /// <summary>
        /// The one switch for all of it: the TUNE tab in the pause menu, and the saved numbers put over the game's own at
        /// start. On, in release builds too, while the owner playtests release builds on the phone; off, the game rides
        /// on the numbers it ships with and the tab is not there (anything saved stays saved, unused).
        /// </summary>
        public static readonly bool Enabled = true;

        public const string Prefix = "summit_tune_";
        /// <summary>
        /// Which set of knobs and defaults the saved numbers belong to (PlayerPrefs VersionKey). Bump it whenever the
        /// defaults change enough that old saved values should not ride over them: Load then drops everything saved
        /// under an older number, once. 2: steerfeel's carving model.
        /// (lipalign added the JUMP ASSIST knobs under keys of their own: nothing saved is made wrong by them, so it stands at 2.)
        /// </summary>
        public const int Version = 2;
        public const string VersionKey = "summit_tune_ver";
        /// <summary>Every key an older version saved under (dropped by Load when the version moves on).</summary>
        static readonly string[] OldKeys =
        {
            "side", "sidefast", "expo", "ramp", "coast", "return", "yawshare", "yawcap", "camshare", "camease",
            "airdrift", "airmost", "pace", "falllag",
        };
        public static readonly List<Knob> Knobs = new List<Knob>();
        static bool loaded;

        /// <summary>
        /// (ridetune) One number of a ride's own (RideFeel), as a percentage of what that ride ships with: the TUNE tab's THIS
        /// RIDE sliders, the same set for every ride, each ride's kept apart (by slot: TopScores.Slot). They write the
        /// very numbers the physics reads (Rides.OfSlot), on top of the shared knobs above; at 100% nothing is changed.
        /// </summary>
        public class RideKnob
        {
            public string label, key;
            public float min, max, step;
            public System.Func<RideFeel, float> get;
            public System.Action<RideFeel, float> set;
            readonly float[] at = new float[TopScores.Count];
            public RideKnob() { for (int i = 0; i < at.Length; i++) at[i] = 100f; }
            /// <summary>It does nothing on the snow tube (no edge to set, skid or let go) or on the snowball (no tricks).</summary>
            public bool notTube, notBall;
            /// <summary>(boardfeel) It is about the skid at the end of the throw: nothing on a ride that carves there (RideFeel.Dig).</summary>
            public bool skid;
            /// <summary>The ride has any of it to change (the snowball ships with no jump assist).</summary>
            public bool Has(int slot) => get(Rides.Shipped(slot)) != 0f && !(notTube && slot >= Rides.Count) && !(notBall && slot == (int)RideKind.Snowball) && !(skid && Rides.Shipped(slot).Dig > 0f);
            /// <summary>Where the slider stands for a ride (percent of its shipped number).</summary>
            public float At(int slot) => at[slot];
            public string Text(int slot) => Has(slot) ? at[slot].ToString("0") + "%" : "NONE";
            public float T(int slot) => Mathf.InverseLerp(min, max, at[slot]);
            public void SetT(int slot, float t) => Set(slot, Mathf.Lerp(min, max, Mathf.Clamp01(t)));
            public void Set(int slot, float percent)
            {
                if (!Has(slot)) return;
                at[slot] = Mathf.Round(Mathf.Clamp(percent, min, max) / step) * step;
                float ships = get(Rides.Shipped(slot));
                set(Rides.OfSlot(slot), at[slot] == 100f ? ships : ships * at[slot] / 100f);
            }
            public string Pref(int slot) => Prefix + "ride_" + (slot >= Rides.Count ? "tube" : ((RideKind)slot).ToString().ToLowerInvariant()) + "_" + key;
        }
        public static readonly List<RideKnob> RideKnobs = new List<RideKnob>();
        static void R(string label, string key, float min, float max, float step, System.Func<RideFeel, float> get, System.Action<RideFeel, float> set, bool notTube = false, bool notBall = false, bool skid = false)
            => RideKnobs.Add(new RideKnob { skid = skid, notTube = notTube, notBall = notBall, label = label, key = key, min = min, max = max, step = step, get = get, set = set });

        static void K(string label, string key, float min, float max, float step, string unit, System.Func<float> get, System.Action<float> set)
            => Knobs.Add(new Knob { label = label, key = key, min = min, max = max, step = step, unit = unit, get = get, set = set, def = get() });

        static Tuning()
        {
            // (the defaults are read here, from the statics as compiled, before Load applies anything saved)
            // ---- the edge (RiderMove.cs)
            K("CARVE GRIP", "grip", 1.4f, 4.2f, 0.05f, " g", () => Rider.CarveG / Rider.G, v => Rider.CarveG = v * Rider.G);
            K("GRIP AT SPEED", "gripfast", 0f, 1.5f, 0.05f, "", () => Rider.SpeedGrip, v => Rider.SpeedGrip = v);
            K("TIGHTEST CARVE", "radius", 3f, 12f, 0.1f, " m", () => Rider.CarveRadius, v => Rider.CarveRadius = v);
            K("INPUT CURVE", "curve", 1f, 3f, 0.05f, "", () => Rider.InputExpo, v => Rider.InputExpo = v);
            K("DEAD ZONE", "dead", 0f, 0.12f, 0.01f, "", () => Rider.DeadZone, v => Rider.DeadZone = v);
            K("EDGE RAMP", "edge", 0.04f, 0.4f, 0.01f, " s", () => Rider.EdgeTime, v => Rider.EdgeTime = v);
            K("SKID AT", "skidat", 0.5f, 1f, 0.01f, "", () => Rider.SkidAt, v => Rider.SkidAt = v);
            K("SKID BRAKE", "skidbrake", 0f, 1.4f, 0.02f, " g", () => Rider.SkidBrake / Rider.G, v => Rider.SkidBrake = v * Rider.G);
            K("DRIFT", "drift", 0.01f, 0.2f, 0.01f, " s", () => Rider.GripLag, v => Rider.GripLag = v);
            K("COAST TIME", "hold", 0f, 2f, 0.05f, " s", () => Rider.CoastTime, v => Rider.CoastTime = v);
            K("FALL LINE PULL", "fallpull", 0f, 1.5f, 0.05f, "", () => Rider.FallPull, v => Rider.FallPull = v);
            // ---- the camera
            K("CAMERA FOLLOW", "camfollow", 0.3f, 1f, 0.01f, "", () => ChaseCamera.TravelShare, v => ChaseCamera.TravelShare = v);
            K("CAMERA EASE", "cameasing", 0.02f, 0.5f, 0.01f, " s", () => ChaseCamera.YawEase, v => ChaseCamera.YawEase = v);
            // ---- the air
            K("AIR CONTROL", "air", 0f, 30f, 0.5f, "", () => Rider.AirDrift, v => Rider.AirDrift = v);
            K("AIR BUDGET", "airbudget", 0f, 12f, 0.1f, " m/s", () => Rider.AirSideMost, v => Rider.AirSideMost = v);
            K("AIR NOSE TURN", "airnose", 0f, 45f, 1f, "°", () => Rider.AirTurnMost * Mathf.Rad2Deg, v => Rider.AirTurnMost = v * Mathf.Deg2Rad);
            // ---- the jumps (lipalign: RiderLipAlign.cs): how much of the help onto a jump's line, from how long before its
            //      lip, how far outside the lip's own width, and within what angle of its line
            K("JUMP ASSIST", "lipassist", 0f, 2f, 0.05f, "", () => Rider.LipStrength, v => Rider.LipStrength = v);
            K("JUMP ASSIST REACH", "lipreach", 0.3f, 2f, 0.05f, " s", () => Rider.LipLead, v => Rider.LipLead = v);
            K("JUMP ASSIST WIDTH", "lipside", 0f, 4f, 0.1f, " m", () => Rider.LipSide, v => Rider.LipSide = v);
            K("JUMP ASSIST ANGLE", "lipangle", 5f, 40f, 1f, "°", () => Rider.LipAngle, v => Rider.LipAngle = v);
            // ---- the run
            K("PACE", "speed", 0.6f, 1.6f, 0.01f, "", () => Rider.Pace, v => Rider.Pace = v);
            // ---- the snowball (Snowball.cs). (snowlook: the ball is half as big again, so growth and the most it grows to are
            // kept under new keys: a number saved for the old ball would hold the new one to the old size)
            K("BALL GROWTH", "ballgrow2", 4f, 50f, 0.5f, "", () => Snowballs.GrowRate * 1000f, v => Snowballs.GrowRate = v / 1000f);
            K("BALL MAX SIZE", "ballmax2", 3f, 12f, 0.1f, " m", () => Snowballs.MaxDiameter, v => Snowballs.MaxDiameter = v);
            K("BALL LOSS", "ballloss", 0.2f, 2.5f, 0.05f, "", () => Snowballs.LossScale, v => Snowballs.LossScale = v);
            K("BALL HEAVINESS", "ballheavy", 0f, 2f, 0.05f, "", () => Snowballs.Heaviness, v => Snowballs.Heaviness = v);
            // ---- each ride's own (ridetune: Ride.cs). (named apart from the shared knobs: both are on the one tab)
            R("TURN SHARPNESS", "turn", 40f, 200f, 5f, f => f.TurnRate, (f, v) => f.TurnRate = v);
            R("EDGE TO EDGE", "edge", 40f, 200f, 5f, f => f.TurnResponse, (f, v) => f.TurnResponse = v, notTube: true);
            R("GRIP", "grip", 40f, 200f, 5f, f => f.Grip, (f, v) => f.Grip = v);
            R("SKID POINT", "skidat", 50f, 125f, 1f, f => f.SkidAt, (f, v) => f.SkidAt = v, notTube: true);
            R("SKID SLOWDOWN", "skidbrake", 0f, 250f, 5f, f => f.SkidBrake, (f, v) => f.SkidBrake = v, notTube: true, skid: true);
            // (boardfeel: NONE on a ride that has none of it: the snowboard's)
            R("CARVE WEIGHT", "weight", 0f, 250f, 5f, f => f.Weight, (f, v) => f.Weight = v, notTube: true);
            R("FULL TURN", "dig", 0f, 250f, 5f, f => f.Dig, (f, v) => f.Dig = v, notTube: true);
            R("GLIDE", "coast", 0f, 300f, 5f, f => f.Coast, (f, v) => f.Coast = v, notTube: true);
            R("TOP SPEED", "top", 70f, 130f, 1f, f => f.TopSpeed, (f, v) => f.TopSpeed = v);
            R("JUMP POP", "pop", 40f, 180f, 5f, f => f.Pop, (f, v) => f.Pop = v);
            R("AIR STEER", "air", 0f, 250f, 5f, f => f.AirControl, (f, v) => f.AirControl = v);
            R("JUMP HELP", "lip", 0f, 200f, 5f, f => f.JumpAssist, (f, v) => f.JumpAssist = v);
            R("RAIL HELP", "rail", 0f, 250f, 5f, f => f.RailReach, (f, v) => f.RailReach = v, notTube: true, notBall: true);
            R("SPIN SPEED", "spin", 50f, 180f, 5f, f => f.Spin, (f, v) => f.Spin = v, notBall: true);
            R("FLIP SPEED", "flip", 50f, 180f, 5f, f => f.Flip, (f, v) => f.Flip = v, notBall: true);
        }

        /// <summary>The PlayerPrefs keys (the test tools pin them): the knobs', the version's, and the older versions'.</summary>
        public static IEnumerable<string> Keys() { foreach (var k in Knobs) yield return Prefix + k.key; foreach (var k in OldKeys) yield return Prefix + k; foreach (var k in RideKnobs) for (int i = 0; i < TopScores.Count; i++) yield return k.Pref(i); }

        /// <summary>
        /// Saved under an older version (or none): everything saved for the knobs is dropped, the TURN setting with it,
        /// and the version noted. True if anything was dropped.
        /// </summary>
        public static bool Migrate()
        {
            if (PlayerPrefs.GetInt(VersionKey, 0) == Version) return false;
            bool any = false;
            foreach (var key in Keys()) if (PlayerPrefs.HasKey(key)) { PlayerPrefs.DeleteKey(key); any = true; }
            if (PlayerPrefs.HasKey(SteerPrefs.TurnKey)) { PlayerPrefs.DeleteKey(SteerPrefs.TurnKey); any = true; }
            PlayerPrefs.SetInt(VersionKey, Version);
            PlayerPrefs.Save();
            return any;
        }

        /// <summary>Apply what was saved (once, at start), after dropping anything an older version saved.</summary>
        public static void Load()
        {
            loaded = true;
            if (Migrate()) SteerPrefs.Apply();
            if (!Enabled) return;
            foreach (var k in Knobs) if (PlayerPrefs.HasKey(Prefix + k.key)) k.Set(PlayerPrefs.GetFloat(Prefix + k.key));
            foreach (var k in RideKnobs) for (int i = 0; i < TopScores.Count; i++) if (PlayerPrefs.HasKey(k.Pref(i))) k.Set(i, PlayerPrefs.GetFloat(k.Pref(i)));
        }

        /// <summary>Keep one knob's value (as a drag on its slider ends).</summary>
        public static void Save(Knob k) { PlayerPrefs.SetFloat(Prefix + k.key, k.get()); PlayerPrefs.SetInt(VersionKey, Version); PlayerPrefs.Save(); }

        /// <summary>(ridetune) Keep one ride's value of one of its own.</summary>
        public static void Save(RideKnob k, int slot) { if (!k.Has(slot)) return; PlayerPrefs.SetFloat(k.Pref(slot), k.At(slot)); PlayerPrefs.SetInt(VersionKey, Version); PlayerPrefs.Save(); }

        /// <summary>Everything back to the numbers the game ships with, the shared knobs and every ride's own, and nothing saved.</summary>
        public static void Reset() { ResetShared(); for (int i = 0; i < TopScores.Count; i++) ResetRide(i); }

        /// <summary>(ridetune) One ride's own back to what it ships with; every other ride's, and the shared knobs, as they are.</summary>
        public static void ResetRide(int slot)
        {
            foreach (var k in RideKnobs) { k.Set(slot, 100f); PlayerPrefs.DeleteKey(k.Pref(slot)); }
            PlayerPrefs.Save();
        }

        /// <summary>The knobs every ride shares back to the numbers the game ships with; the rides' own as they are.</summary>
        public static void ResetShared()
        {
            foreach (var k in Knobs) { k.set(k.def); PlayerPrefs.DeleteKey(Prefix + k.key); }
            PlayerPrefs.Save();
        }

        /// <summary>Anything moved off its default.</summary>
        public static bool Changed { get { foreach (var k in Knobs) if (Mathf.Abs(k.get() - k.def) > k.step * 0.5f + 1e-5f) return true; for (int i = 0; i < TopScores.Count; i++) if (RideChanged(i)) return true; return false; } }
        /// <summary>(ridetune) Any of this ride's own moved.</summary>
        public static bool RideChanged(int slot) { foreach (var k in RideKnobs) if (k.At(slot) != 100f) return true; return false; }
        public static bool Loaded => loaded;
    }
}
