using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Summit
{
    /// <summary>How hot the phone says it is (iOS's thermal state), as the game's quality steps.</summary>
    public enum HeatLevel { Nominal = 0, Fair = 1, Serious = 2, Critical = 3 }

    /// <summary>
    /// The phone's thermal state: iOS's NSProcessInfo.thermalState through a tiny native plugin
    /// (Assets/Plugins/iOS/SummitThermal.mm). Unity has no API for it (Adaptive Performance would need its iOS provider
    /// package, which isn't in the project). Nominal everywhere else, the editor included.
    /// </summary>
    public static class Thermal
    {
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int SummitThermalState();
        public static int State() { try { return Mathf.Clamp(SummitThermalState(), 0, 3); } catch { return 0; } }
#else
        public static int State() => 0;
#endif
    }

    /// <summary>
    /// The frame rate the game asks for: 60 while there is camera motion the player drives (riding, the lift up, the
    /// camp walk), 30 in the menus (paused, settings, the closet, the start page, the shop panels, the end screen), and
    /// never above the heat's cap (Heat at Critical: a steady 30 rather than iOS's uneven throttling). The lower wins.
    /// </summary>
    public static class FramePace
    {
        public const int Play = 60, Menu = 30;
        /// <summary>The heat's cap (0: none).</summary>
        public static int HeatCap { get; private set; }
        public static bool InMenu { get; private set; }
        public static int Wanted => HeatCap > 0 ? Mathf.Min(InMenu ? Menu : Play, HeatCap) : (InMenu ? Menu : Play);

        /// <summary>Each frame, from the game: is a menu up?</summary>
        public static void Set(bool menu) { InMenu = menu; Push(); }
        public static void Cap(int fps) { HeatCap = fps; Push(); }
        static void Push() { int w = Wanted; if (Application.targetFrameRate != w) Application.targetFrameRate = w; }
    }

    /// <summary>
    /// Heat-adaptive quality. Every few seconds the phone's thermal state is read (Thermal); the game steps its
    /// rendering down as the phone heats and back up as it cools, with hysteresis: up a level at once, down a level
    /// only once the phone has stayed cooler for CoolHold seconds, so it never flaps between two.
    ///   Nominal  the settings as shipped (Mobile_RPAsset: 0.8 render scale, MSAA 4x, 2048 shadows in 2 cascades to 80 m;
    ///            bloom; the lens pass and halation as the player has them)
    ///   Fair     render scale 0.7, MSAA 2x, bloom with fewer passes
    ///   Serious  render scale 0.6, no MSAA, shadows to 50 m in one cascade, no lens pass or halation, half the snowfall
    ///   Critical as Serious, and 30 fps (FramePace)
    /// Everything is changed at run time on the live pipeline asset, the post profile's bloom and the components, and
    /// put back exactly as found when the game ends (quit, or leaving play mode in the editor), so the assets are never
    /// left changed. SUMMIT_THERMAL=nominal|fair|serious|critical (or 0..3) pins a level (device fps runs); Force is the
    /// tests' hook. Each change logs "THERMAL level X (state Y)".
    /// </summary>
    public class Heat : MonoBehaviour
    {
        public static Heat Instance { get; private set; }
        public static HeatLevel Level { get; private set; }
        public const float Poll = 3f;        // s between reads of the state
        public const float CoolHold = 30f;   // s the phone must stay cooler before quality steps back up
        public const int SnowCapNominal = 3500;

        static int? forced = ParseEnv();
        Atmosphere atmo;
        Bloom bloom;
        float pollT, coolT;
        int lastState;

        // what Nominal is: read off the live assets as the game starts
        struct Nominal { public float scale, shadowDist; public int msaa, cascades, bloomIter; public bool bloomIterOverride; }
        static UniversalRenderPipelineAsset nomAsset;
        static Nominal nom;
        static Bloom nomBloom;
        static bool changed;

        static int? ParseEnv()
        {
            var s = System.Environment.GetEnvironmentVariable("SUMMIT_THERMAL");
            if (string.IsNullOrEmpty(s)) return null;
            switch (s.Trim().ToLowerInvariant())
            {
                case "0": case "nominal": return 0;
                case "1": case "fair": return 1;
                case "2": case "serious": return 2;
                case "3": case "critical": return 3;
            }
            return null;
        }

        public void Build(VolumeProfile post, Atmosphere atmosphere)
        {
            Instance = this;
            atmo = atmosphere;
            bloom = null;
            if (post != null) post.TryGet(out bloom);
            Capture();
            pollT = 0f; coolT = 0f;
            Level = HeatLevel.Nominal;
            lastState = Thermal.State();
            int start = forced ?? lastState;
            if (start != 0) Apply((HeatLevel)start, lastState);
        }

        static UniversalRenderPipelineAsset Asset => (QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;

        void Capture()
        {
            var a = Asset;
            if (changed && a == nomAsset && bloom == nomBloom) return;   // (still ours from before: Nominal is what was captured then)
            nomAsset = a; nomBloom = bloom;
            if (a != null) nom = new Nominal { scale = a.renderScale, msaa = a.msaaSampleCount, shadowDist = a.shadowDistance, cascades = a.shadowCascadeCount };
            if (bloom != null) { nom.bloomIter = bloom.maxIterations.value; nom.bloomIterOverride = bloom.maxIterations.overrideState; }
        }

        /// <summary>The tests' hook: pin a level (null: back to following the phone).</summary>
        public static void Force(HeatLevel? level)
        {
            forced = level.HasValue ? (int?)level.Value : null;
            if (Instance != null) Instance.Apply(level ?? (HeatLevel)Thermal.State(), Thermal.State());
        }

        void Update()
        {
            pollT += Time.unscaledDeltaTime;
            if (pollT < Poll) return;
            float dt = pollT; pollT = 0f;
            Step(Thermal.State(), dt);
        }

        /// <summary>A poll: the state read now, and the time since the last one (public for the tests).</summary>
        public void Step(int state, float dt)
        {
            lastState = state;
            if (forced.HasValue) { if ((int)Level != forced.Value) Apply((HeatLevel)forced.Value, state); return; }
            int lv = (int)Level;
            if (state > lv) { coolT = 0f; Apply((HeatLevel)state, state); }   // hotter: at once
            else if (state < lv)
            {
                coolT += dt;   // cooler: one level back up once it has stayed so
                if (coolT >= CoolHold) { coolT = 0f; Apply((HeatLevel)(lv - 1), state); }
            }
            else coolT = 0f;
        }

        void Apply(HeatLevel level, int state)
        {
            if (level == Level && changed == (level != HeatLevel.Nominal)) return;
            Level = level;
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "THERMAL level {0} (state {1})", level.ToString().ToLowerInvariant(), StateName(state));
            if (level == HeatLevel.Nominal) { Restore(); return; }
            changed = true;
            int k = (int)level;
            var a = nomAsset;
            if (a != null)
            {
                a.renderScale = Mathf.Min(nom.scale, k >= 2 ? 0.6f : 0.7f);
                a.msaaSampleCount = Mathf.Min(nom.msaa, k >= 2 ? 1 : 2);
                a.shadowDistance = k >= 2 ? Mathf.Min(nom.shadowDist, 50f) : nom.shadowDist;
                a.shadowCascadeCount = k >= 2 ? 1 : nom.cascades;
            }
            if (nomBloom != null) nomBloom.maxIterations.Override(Mathf.Min(nom.bloomIter, 3));
            LensFX.HeatOff = k >= 2;
            if (atmo != null) atmo.HeatSnow = k >= 2 ? 0.5f : 1f;
            FramePace.Cap(k >= 3 ? 30 : 0);
        }

        static string StateName(int s) => s == 0 ? "nominal" : s == 1 ? "fair" : s == 2 ? "serious" : s == 3 ? "critical" : s.ToString();

        /// <summary>Everything back to Nominal, exactly as it was found.</summary>
        public static void Restore()
        {
            if (changed)
            {
                if (nomAsset != null)
                {
                    nomAsset.renderScale = nom.scale; nomAsset.msaaSampleCount = nom.msaa;
                    nomAsset.shadowDistance = nom.shadowDist; nomAsset.shadowCascadeCount = nom.cascades;
                }
                if (nomBloom != null) { nomBloom.maxIterations.value = nom.bloomIter; nomBloom.maxIterations.overrideState = nom.bloomIterOverride; }
            }
            changed = false;
            LensFX.HeatOff = false;
            if (Instance != null && Instance.atmo != null) Instance.atmo.HeatSnow = 1f;
            FramePace.Cap(0);
            Level = HeatLevel.Nominal;
        }

        void OnApplicationQuit() => Restore();
        void OnDestroy() { Restore(); if (Instance == this) Instance = null; }
    }
}
