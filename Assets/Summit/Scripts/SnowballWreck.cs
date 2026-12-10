using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Summit
{
    /// <summary>
    /// (snowball) What is left of the things a snowball knocks down that nothing else breaks up: a snow gun and its
    /// hydrant (PisteKit), a windfall or a line's log, the park's rails and boxes (CourseDressing); and the ball's own
    /// burst. The thing itself is hidden for the rest of the run (its solids are already off: RiderSnowball) and its
    /// pieces are thrown from where it stood: pipes, drum plates, lengths of trunk, bars and panels, tumbling on down
    /// the hill with the ball's speed, bouncing on the snow, then sinking away. A new run puts everything back
    /// (RestoreAll). The forest's trees and rocks, the signs and fences, the people and the animals have their own
    /// ways down (Smasher, Breakable, MountainRiders, Wildlife).
    ///
    /// The pieces are a fixed pool of plain objects (Pool of them, each a MeshRenderer on a shared mesh and one of a
    /// few shared materials; no colliders, no rigidbodies, nothing instanced at run time, nothing allocated per hit):
    /// when the pool is full the oldest piece is taken.
    /// </summary>
    public class SnowballWreck : MonoBehaviour
    {
        public static SnowballWreck Instance { get; private set; }
        public const int Pool = 96;
        const float Life = 4.6f, SinkAt = 3.6f, Gravity = 22f;

        class Bit { public Transform t; public MeshFilter mf; public MeshRenderer mr; public Vector3 vel, axis; public float spin, age, rest; public bool on; }
        readonly Bit[] bits = new Bit[Pool];
        int next;
        SnowFX fx; Smasher smasher;
        Mesh cube, cyl, lump, cone;
        Material steel, yellow, red, bark, panel, snowMat, wood, needles, orange, cloth, rock, dark, white;
        // (snowlook) the same few meshes and materials, for what sticks in the ball (SnowballStuck): nothing of its own
        public Mesh Cube => cube; public Mesh Cyl => cyl; public Mesh Lump => lump; public Mesh Cone => cone;
        public Material Steel => steel; public Material Yellow => yellow; public Material Red => red; public Material Bark => bark;
        public Material Panel => panel; public Material Snow => snowMat; public Material Wood => wood; public Material Needles => needles;
        public Material Orange => orange; public Material Cloth => cloth; public Material Rock => rock; public Material Dark => dark; public Material White => white;
        readonly List<GameObject> lightsOff = new List<GameObject>();
        static readonly List<Light> ownLights = new List<Light>();
        // what is hidden this run, to put back
        readonly List<Obstacle> knocked = new List<Obstacle>();
        readonly List<Renderer> unseen = new List<Renderer>();
        readonly List<GameObject> off = new List<GameObject>();
        readonly List<GameObject> pisteDown = new List<GameObject>();
        readonly List<Collider> solidsOff = new List<Collider>();
        System.Random rng = new System.Random(7);
        static readonly List<Renderer> ownRenderers = new List<Renderer>();
        static readonly List<Collider> ownColliders = new List<Collider>();

        /// <summary>Pieces in the air or on the snow now, and things hidden this run (the test tools).</summary>
        public int Live { get { int n = 0; foreach (var b in bits) if (b != null && b.on) n++; return n; } }
        public int Hidden => knocked.Count + off.Count;
        /// <summary>What the last thing knocked down was, and whether its own pieces were found to hide (the test tools).</summary>
        public string LastNote { get; private set; } = "";

        public void Build(SnowFX snow, Smasher smash, Shader lit)
        {
            Instance = this;
            fx = snow; smasher = smash;
            cube = Primitive(PrimitiveType.Cube); cyl = Primitive(PrimitiveType.Cylinder);
            lump = BallMesh(8, 6, 0.16f, 11);
            steel = Mats.Lit(new Color(0.55f, 0.57f, 0.60f), 0.55f, lit, 0.6f);
            yellow = Mats.Lit(new Color(0.93f, 0.72f, 0.10f), 0.4f, lit);
            red = Mats.Lit(new Color(0.75f, 0.12f, 0.10f), 0.4f, lit);
            bark = Mats.Lit(new Color(0.19f, 0.145f, 0.11f), 0.05f, lit);
            panel = Mats.Lit(new Color(0.16f, 0.30f, 0.52f), 0.3f, lit);
            snowMat = Mats.Lit(new Color(0.93f, 0.95f, 0.99f), 0.15f, lit);
            wood = Mats.Lit(new Color(0.50f, 0.36f, 0.22f), 0.1f, lit);
            needles = Mats.Lit(new Color(0.10f, 0.24f, 0.13f), 0.08f, lit);
            orange = Mats.Lit(new Color(0.95f, 0.38f, 0.08f), 0.3f, lit);
            cloth = Mats.Lit(new Color(0.12f, 0.45f, 0.78f), 0.2f, lit);
            rock = Mats.Lit(new Color(0.42f, 0.43f, 0.45f), 0.1f, lit);
            dark = Mats.Lit(new Color(0.07f, 0.07f, 0.09f), 0.5f, lit);
            white = Mats.Lit(new Color(0.92f, 0.92f, 0.90f), 0.3f, lit);
            cone = ConeMesh(9);
            for (int i = 0; i < Pool; i++)
            {
                var g = new GameObject("WreckBit");
                g.transform.SetParent(transform, false);
                var b = new Bit { t = g.transform, mf = g.AddComponent<MeshFilter>(), mr = g.AddComponent<MeshRenderer>() };
                b.mr.shadowCastingMode = ShadowCastingMode.On; b.mr.receiveShadows = true;
                g.SetActive(false);
                bits[i] = b;
            }
            enabled = false;   // (snowfix: nothing thrown, nothing to step: no Update at all until a piece is)
        }
        int live;   // pieces out now

        void OnDestroy() { if (Instance == this) Instance = null; }

        static Mesh Primitive(PrimitiveType t)
        {
            var g = GameObject.CreatePrimitive(t);
            var m = g.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Destroy(g); else DestroyImmediate(g);
            return m;
        }

        /// <summary>
        /// A lumpy ball of snow, radius 0.5 (a diameter of one, to scale): a sphere pushed in and out by `lumps` of its
        /// radius, with uvs round it. The snowball itself (RiderBodySnowball) and the chunks it bursts into.
        /// </summary>
        public static Mesh BallMesh(int around, int up, float lumps, int seed)
        {
            int w = around + 1, h = up + 1;
            var v = new Vector3[w * h]; var uv = new Vector2[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float u = i / (float)around, t = j / (float)up;
                    float lon = u * Mathf.PI * 2f, lat = (t - 0.5f) * Mathf.PI;
                    var dir = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    // (the same push where the seam meets itself, and none at the poles' pinch)
                    var q = dir * 2.3f + new Vector3(seed * 0.37f, seed * 0.11f, seed * 0.23f);
                    float n = Mathf.PerlinNoise(q.x + 7.1f, q.y + 3.3f) + Mathf.PerlinNoise(q.y + 1.7f, q.z + 9.2f) + Mathf.PerlinNoise(q.z + 4.4f, q.x + 5.5f);
                    float r = 0.5f * (1f + lumps * (n / 1.5f - 1f));
                    v[j * w + i] = dir * r; uv[j * w + i] = new Vector2(u * 2f, t);
                }
            var tri = new int[around * up * 6];
            int k = 0;
            for (int j = 0; j < up; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = j * w + i, b = a + 1, c = a + w, d = c + 1;
                    tri[k++] = a; tri[k++] = c; tri[k++] = b; tri[k++] = b; tri[k++] = c; tri[k++] = d;
                }
            var m = new Mesh { name = "SnowLump" };
            m.vertices = v; m.uv = uv; m.triangles = tri;
            m.RecalculateNormals(); m.RecalculateBounds();
            // (the seam's two columns share their normals, so the light does not show it)
            var nr = m.normals;
            for (int j = 0; j < h; j++) { var s = (nr[j * w] + nr[j * w + around]).normalized; nr[j * w] = s; nr[j * w + around] = s; }
            m.normals = nr;
            return m;
        }

        /// <summary>A cone, its base (radius 0.5) at y -0.5 and its tip at y 0.5, as the cylinder stands: a fir's boughs, a beanie.</summary>
        public static Mesh ConeMesh(int around)
        {
            var v = new Vector3[around * 2 + 2]; var tri = new int[around * 6];
            for (int i = 0; i < around; i++)
            {
                float a = i * Mathf.PI * 2f / around;
                v[i] = v[around + i] = new Vector3(0.5f * Mathf.Cos(a), -0.5f, 0.5f * Mathf.Sin(a));
            }
            v[around * 2] = new Vector3(0f, 0.5f, 0f); v[around * 2 + 1] = new Vector3(0f, -0.5f, 0f);
            int k = 0;
            for (int i = 0; i < around; i++)
            {
                int j = (i + 1) % around;
                tri[k++] = i; tri[k++] = around * 2; tri[k++] = j;                       // the side
                tri[k++] = around + j; tri[k++] = around * 2 + 1; tri[k++] = around + i; // the base
            }
            var m = new Mesh { name = "Cone" };
            m.vertices = v; m.triangles = tri;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>(snowlook) A piece thrown as it is (what was stuck in the ball, flung off it): one of the pool's, as any other.</summary>
        public void Toss(Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, Vector3 vel) => Throw(mesh, mat, pos, rot, scale, vel);
        /// <summary>The pool's own numbers, for throwing (never Unity's shared ones: a run's people are placed by those).</summary>
        public float Rand(float a, float b) => Rr(a, b);

        float R01() => (float)rng.NextDouble();
        float Rr(float a, float b) => a + (b - a) * R01();
        Vector3 Rdir() { var d = new Vector3(Rr(-1f, 1f), Rr(-1f, 1f), Rr(-1f, 1f)); return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.up; }

        void Throw(Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, Vector3 vel)
        {
            if (bits[0] == null) return;
            var b = bits[next]; next = (next + 1) % Pool;
            if (!b.on) live++;
            enabled = true;
            b.mf.sharedMesh = mesh; b.mr.sharedMaterial = mat;
            b.t.SetPositionAndRotation(pos, rot); b.t.localScale = scale;
            b.vel = vel; b.axis = Rdir(); b.spin = Rr(160f, 520f); b.age = 0f; b.on = true;
            b.rest = 0.5f * Mathf.Min(scale.x, Mathf.Min(scale.y, scale.z)) + 0.03f;
            if (!b.t.gameObject.activeSelf) b.t.gameObject.SetActive(true);
        }

        /// <summary>Thrown from a hit: on with a share of the ball's speed, up and out.</summary>
        Vector3 Fling(Vector3 v, float up)
        {
            Vector3 flat = new Vector3(v.x, 0f, v.z);
            return flat * Rr(0.35f, 0.85f) + Vector3.up * Rr(0.5f * up, up) + new Vector3(Rr(-3f, 3f), 0f, Rr(-1.5f, 3f));
        }

        // ---------------------------------------------------------------- what goes down

        /// <summary>A solid thing (a snow gun, a hydrant, a windfall): hidden for the run, its pieces thrown.</summary>
        public void Knock(Obstacle ob, BallHit kind, Vector3 at, Vector3 v)
        {
            if (ob == null) return;
            knocked.Add(ob);
            Vector3 foot = ob.transform.position;
            int was = unseen.Count;
            bool piste = PisteKit.Knock(ob.gameObject, true);
            if (piste) pisteDown.Add(ob.gameObject);
            else if ((kind == BallHit.SkiRack || kind == BallHit.LampPost) && ob.transform.parent != null)
            {
                // (snowlook) a ski rack, a hamlet's lamp post: the whole of it (the solid that was met is one box under it;
                // what is drawn, any other solid of it and its lamp are its other pieces)
                Transform whole = ob.transform.parent;
                foot = whole.position;
                whole.GetComponentsInChildren(false, ownRenderers);
                foreach (var r in ownRenderers) if (r.enabled) { r.enabled = false; unseen.Add(r); }
                ownRenderers.Clear();
                whole.GetComponentsInChildren(false, ownColliders);
                foreach (var c in ownColliders) if (c.enabled) { c.enabled = false; solidsOff.Add(c); }
                ownColliders.Clear();
                whole.GetComponentsInChildren(false, ownLights);
                foreach (var l in ownLights) { l.gameObject.SetActive(false); lightsOff.Add(l.gameObject); }
                ownLights.Clear();
            }
            else
            {
                // (its own: a windfall's trunk, its wood and its snow, not the firs planted by it, each an Obstacle of its own)
                ob.OwnRenderers(ownRenderers);
                foreach (var r in ownRenderers) if (r.enabled) { r.enabled = false; unseen.Add(r); }
                ownRenderers.Clear();
            }
            LastNote = $"{ob.name} ({kind}) {(piste ? "out of the piste kit's mesh" : (unseen.Count - was) + " renderer(s) hidden")}";
            if (kind == BallHit.Hydrant)
            {
                for (int i = 0; i < 3; i++) Throw(cyl, red, foot + Vector3.up * (0.15f + 0.28f * i), Quaternion.identity, new Vector3(0.22f, 0.14f, 0.22f), Fling(v, 6f));
                Throw(cyl, steel, foot + Vector3.up * 0.9f, Quaternion.identity, new Vector3(0.18f, 0.04f, 0.18f), Fling(v, 8f));
            }
            else if (kind == BallHit.SnowGun)
            {
                for (int i = 0; i < 4; i++) Throw(cyl, steel, foot + Vector3.up * (0.4f + 0.85f * i), Quaternion.identity, new Vector3(0.15f, 0.42f, 0.15f), Fling(v, 6f));
                Vector3 head = foot + Vector3.up * PisteKit.GunMast;
                for (int i = 0; i < 4; i++) Throw(cube, i < 3 ? steel : yellow, head + Rdir() * 0.3f, Quaternion.LookRotation(Rdir()), new Vector3(0.7f, 0.06f, 0.55f), Fling(v, 9f));
                Throw(cyl, yellow, head, Quaternion.LookRotation(Rdir()), new Vector3(0.9f, 0.08f, 0.9f), Fling(v, 9f));
            }
            else if (kind == BallHit.SkiRack)
            {
                // the rail and its posts, and the skis and boards that leant on it
                for (int i = 0; i < 3; i++) Throw(cube, wood, at + Vector3.up * (0.4f + 0.3f * i), Quaternion.LookRotation(Rdir()), new Vector3(0.1f, 0.1f, 1.3f), Fling(v, 7f));
                for (int i = 0; i < 6; i++) Throw(cube, i % 3 == 0 ? orange : i % 3 == 1 ? white : cloth, at + Rdir() * 0.6f + Vector3.up * 0.8f, Quaternion.LookRotation(Rdir()), new Vector3(i % 2 == 0 ? 0.09f : 0.26f, 0.03f, 1.6f), Fling(v, 10f));
                smasher?.Splinters(at, v.sqrMagnitude > 0.01f ? v.normalized : Vector3.forward, 30, v.magnitude);
            }
            else if (kind == BallHit.WindFence)
            {
                Quaternion along = ob.transform.rotation;
                for (int i = 0; i < 7; i++) Throw(cube, wood, ob.transform.position + along * new Vector3(0f, 0.8f, (i - 3) * 0.33f), along, new Vector3(0.04f, 1.5f, 0.2f), Fling(v, 8f));
                smasher?.Splinters(at, v.sqrMagnitude > 0.01f ? v.normalized : Vector3.forward, 50, v.magnitude);
            }
            else if (kind == BallHit.LampPost)
            {
                for (int i = 0; i < 4; i++) Throw(cyl, dark, foot + Vector3.up * (0.5f + 0.9f * i), Quaternion.identity, new Vector3(0.14f, 0.45f, 0.14f), Fling(v, 7f));
                Throw(cube, yellow, foot + Vector3.up * 3.8f, Quaternion.LookRotation(Rdir()), new Vector3(0.4f, 0.4f, 0.4f), Fling(v, 10f));
                Throw(cube, dark, foot + Vector3.up * 4.1f, Quaternion.LookRotation(Rdir()), new Vector3(0.6f, 0.06f, 0.6f), Fling(v, 10f));
            }
            else if (ob.standHeight > 0f)
            {
                // a fir planted by a windfall: lengths of its trunk, from the snow up
                Vector3 ground = foot - Vector3.up * 2f;   // (WindfallLook: its trunk's solid stands 2 m above where it grows)
                Trunk(ground, ground + Vector3.up * Mathf.Max(1.5f, ob.standHeight * 0.8f), Mathf.Clamp(0.04f * ob.standHeight, 0.12f, 0.35f), v);
                smasher?.Splinters(at, v.sqrMagnitude > 0.01f ? v.normalized : Vector3.forward, 40, v.magnitude);
            }
            else
            {
                // a windfall: lengths of its trunk, from its root to its snapped top (WindfallLook names it by its number)
                if (ob.name.StartsWith("Windfall ") && int.TryParse(ob.name.Substring(9), out int wn) && Windfall.Of(Windfall.IdBase + wn, out var L))
                    Trunk(L.a, L.a + L.Dir * L.Length, Mathf.Max(0.2f, L.Radius(L.Length * 0.5f)), v);
                else Trunk(at - Vector3.forward * 3f, at + Vector3.forward * 3f, 0.3f, v);
            }
            fx?.Impact(at, 12f, new Vector3(v.x, 0f, v.z) * 0.3f);
            if (kind == BallHit.Log) smasher?.Splinters(at, v.sqrMagnitude > 0.01f ? v.normalized : Vector3.forward, 60, v.magnitude);
        }

        /// <summary>A park feature (a rail, a box, a line's log): its pieces hidden for the run, its bars or panels thrown.</summary>
        public void Knock(Course.Feature f, BallHit kind, Vector3 at, Vector3 v)
        {
            bool known = CourseDressing.FeatureRoots.TryGetValue(f.id, out var root) && root != null;
            if (known && root.activeSelf) { root.SetActive(false); off.Add(root); }
            LastNote = $"feature {f.id} ({kind}) {(known ? "hidden: " + root.name + ", " + root.transform.childCount + " pieces" : "has no pieces of its own to hide")}";
            float len = f.Length;
            if (kind == BallHit.Log) { Trunk(f.a - Vector3.up * 0.25f, f.b - Vector3.up * 0.25f, 0.28f, v); smasher?.Splinters(at, v.sqrMagnitude > 0.01f ? v.normalized : Vector3.forward, 60, v.magnitude); }
            else
            {
                int n = Mathf.Clamp(Mathf.RoundToInt(len / 2.4f), 4, 8);
                Quaternion along = Quaternion.LookRotation(f.Dir, Vector3.up);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = Course.FeaturePoint(f, (i + 0.5f) / n);
                    if (kind == BallHit.Rail)
                    {
                        Throw(cyl, steel, p, along * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.16f, len / n * 0.5f, 0.16f), Fling(v, 7f));
                        if (i % 2 == 0) Throw(cyl, steel, p - Vector3.up * 0.4f, Quaternion.identity, new Vector3(0.1f, 0.35f, 0.1f), Fling(v, 5f));
                    }
                    else
                    {
                        Throw(cube, panel, p - Vector3.up * 0.3f, along, new Vector3(2f * f.halfWidth, 0.5f, len / n * 0.8f), Fling(v, 6f));
                        if (i % 2 == 0) Throw(cube, steel, p, along, new Vector3(2f * f.halfWidth + 0.06f, 0.06f, len / n * 0.8f), Fling(v, 9f));
                    }
                }
            }
            fx?.Impact(at, 12f, new Vector3(v.x, 0f, v.z) * 0.3f);
        }

        void Trunk(Vector3 a, Vector3 b, float radius, Vector3 v)
        {
            float len = Vector3.Distance(a, b);
            int n = Mathf.Clamp(Mathf.RoundToInt(len / 1.1f), 4, 10);
            Vector3 dir = len > 0.01f ? (b - a) / len : Vector3.forward;
            var rot = Quaternion.FromToRotation(Vector3.up, dir);
            for (int i = 0; i < n; i++)
                Throw(cyl, bark, Vector3.Lerp(a, b, (i + 0.5f) / n) + Vector3.up * 0.3f, rot, new Vector3(2f * radius, len / n * 0.45f, 2f * radius), Fling(v, 7f));
        }

        /// <summary>The ball bursts: lumps of it thrown on and out, and a cloud of its snow.</summary>
        public void Burst(Vector3 centre, Vector3 v, float diameter)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(6f + 4f * diameter), 6, 28);
            for (int i = 0; i < n; i++)
            {
                float s = Mathf.Max(0.12f, diameter * Rr(0.14f, 0.36f));
                Throw(lump, snowMat, centre + Rdir() * diameter * 0.25f, Quaternion.LookRotation(Rdir()), Vector3.one * s, Fling(v, 6f) + Rdir() * 2f);
            }
            fx?.Impact(centre, 10f + 3f * diameter, new Vector3(v.x, 0f, v.z) * 0.4f);
        }

        /// <summary>Lumps shaken off the ball (a hard landing, something it was too small for).</summary>
        public void Shed(Vector3 centre, Vector3 v, float diameter, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float s = Mathf.Max(0.08f, diameter * Rr(0.08f, 0.2f));
                Throw(lump, snowMat, centre + Rdir() * diameter * 0.45f, Quaternion.LookRotation(Rdir()), Vector3.one * s, Fling(v, 4f) + Rdir() * 1.5f);
            }
        }

        // ---------------------------------------------------------------- each frame

        void Update() { Step(Time.deltaTime); }

        /// <summary>The pieces move on (public so the test tools can drive it).</summary>
        public void Step(float dt)
        {
            if (dt <= 0f) return;
            for (int i = 0; i < Pool; i++)
            {
                var b = bits[i];
                if (b == null || !b.on) continue;
                b.age += dt;
                if (b.age > Life) { b.on = false; b.t.gameObject.SetActive(false); live--; continue; }
                Vector3 p = b.t.position;
                b.vel.y -= Gravity * dt;
                p += b.vel * dt;
                float g = Slope.DrawnHeight(p.x, p.z) + b.rest;
                if (b.age > SinkAt) g -= (b.age - SinkAt) * 1.2f;   // then it sinks away
                if (p.y < g)
                {
                    p.y = g;
                    if (b.vel.y < 0f) b.vel = new Vector3(b.vel.x * 0.6f, -b.vel.y * 0.28f, b.vel.z * 0.6f);
                    b.spin *= 0.7f;
                }
                b.t.position = p;
                b.t.rotation = Quaternion.AngleAxis(b.spin * dt, b.axis) * b.t.rotation;
            }
            if (live <= 0) { live = 0; enabled = false; }
        }

        /// <summary>A new run: everything a snowball knocked down stands again, and no pieces lie about.</summary>
        public void RestoreAll()
        {
            foreach (var ob in knocked) if (ob != null) { ob.OwnColliders(ownColliders, true); foreach (var c in ownColliders) c.enabled = true; ownColliders.Clear(); }
            foreach (var g in pisteDown) if (g != null) PisteKit.Knock(g, false);
            foreach (var r in unseen) if (r != null) r.enabled = true;
            foreach (var g in off) if (g != null) g.SetActive(true);
            foreach (var c in solidsOff) if (c != null) c.enabled = true;
            foreach (var g in lightsOff) if (g != null) g.SetActive(true);
            solidsOff.Clear(); lightsOff.Clear();
            knocked.Clear(); pisteDown.Clear(); unseen.Clear(); off.Clear();
            foreach (var b in bits) if (b != null && b.on) { b.on = false; b.t.gameObject.SetActive(false); }
            rng = new System.Random(7);
            live = 0; enabled = false;
        }
    }
}
