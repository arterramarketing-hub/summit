using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Summit
{
    /// <summary>
    /// The first time the phone draws anything in a new way (a shader variant with its mesh layout, blend and target) it
    /// has to build that pipeline, and the frame waits for it: 65-300 ms each, a dozen of them down the first runs
    /// after every install or update (iOS keeps them after that). Resources/Warm/Phone is the list of every one of them,
    /// recorded on the phone down one run with each ride and in each light (PipelineWarmBake merges the recordings);
    /// here they are all built at start-up, on other threads, before the run needs them.
    /// A pipeline missing from the list still works, with its stutter: record again after new shaders or effects (a
    /// development build started with SUMMIT_PSO=name writes Documents/name.graphicsstate after a minute's run).
    /// </summary>
    public class PipelineWarm : MonoBehaviour
    {
        public const string Asset = "Warm/Phone";
        GraphicsStateCollection states; float began;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            if (Application.isBatchMode || Application.isEditor) return;
#if DEVELOPMENT_BUILD
            string rec = System.Environment.GetEnvironmentVariable("SUMMIT_PSO");
            if (!string.IsNullOrEmpty(rec)) { var r = new GameObject("PipelineRecord"); DontDestroyOnLoad(r); r.AddComponent<PipelineRecord>().file = rec; return; }
#endif
            var c = Resources.Load<GraphicsStateCollection>(Asset);
            if (c == null) { Debug.LogWarning("SUMMIT WARM no list"); return; }
            if (c.graphicsDeviceType != SystemInfo.graphicsDeviceType || c.runtimePlatform != Application.platform) return;   // (another machine's pipelines)
            var go = new GameObject("PipelineWarm"); DontDestroyOnLoad(go);
            var w = go.AddComponent<PipelineWarm>(); w.states = c; w.began = Time.realtimeSinceStartup;
            c.WarmUp();
        }

        void Update()
        {
            if (!states.isWarmedUp && Time.realtimeSinceStartup - began < 60f) return;
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "SUMMIT WARM {0} of {1} pipelines ({2} variants) ready {3:0.0} s after the start of it",
                states.completedWarmupCount, states.totalGraphicsStateCount, states.variantCount, Time.realtimeSinceStartup - began);
            Destroy(gameObject);
        }
    }

#if DEVELOPMENT_BUILD
    /// <summary>Records every pipeline the phone draws with, for PipelineWarmBake.</summary>
    public class PipelineRecord : MonoBehaviour
    {
        public string file; GraphicsStateCollection c;
        void Awake() { c = new GraphicsStateCollection(); c.BeginTrace(); }
        void Update()
        {
            if (Time.realtimeSinceStartup < 64f) return;
            c.EndTrace(); bool ok = c.SaveToFile(Application.persistentDataPath + "/" + file + ".graphicsstate");
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "PSOTRACE saved {0} {1}", ok, c.totalGraphicsStateCount);
            Destroy(gameObject);
        }
    }
#endif
}
