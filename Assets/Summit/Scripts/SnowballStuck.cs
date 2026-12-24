using UnityEngine;

namespace Summit
{
    /// <summary>
    /// (snowlook) What is stuck in the snowball: part of each thing it knocks down ends up in it, where it was met, and
    /// goes round with it: a small fir whole or a bough of a big one, a fence's slats, a sign on its post, a piste pole
    /// and its flag, a banner on a stake, a ski, a pole, a snowboard, a hat, goggles or a glove off whoever it bowled
    /// over (never anybody: only their kit), a length of rail, a box's panel, a snow gun's nozzle, a hydrant's cap, a
    /// lamp post's head, a stone.
    ///
    /// Each is a few plain pieces (SnowballWreck's meshes and materials: a cube, a cylinder, a cone, a lump) under one
    /// slot, set into the ball along the line from its middle to where the thing was met, leaning a little, part of it
    /// under the snow and the rest standing out. It keeps its own size and its distance from the ball's middle, so as
    /// the ball grows the snow comes up it and it is buried (its slot is then free); when the ball loses snow more of it
    /// shows, and a hit, a hard landing or a burst throws the loosest of them off as tumbling pieces (ThrowOff: into
    /// SnowballWreck's pool).
    ///
    /// Bounded and plain: Cap slots of Parts pieces each, all made once with the ball (no colliders, no rigidbodies,
    /// nothing instanced at run time, no shadows cast, nothing allocated as things stick or come off); when every slot is
    /// taken the one most nearly buried gives its place up. It is only drawn: the ball's size, its hits and its way are
    /// the rider's (RiderSnowball), which knows nothing of this. Its own numbers (never Unity's shared ones).
    /// </summary>
    public class SnowballStuck
    {
        public const int Cap = 24, Parts = 3;
        /// <summary>The test tools: nothing sticks while this is off (a run is the same with it and without).</summary>
        public static bool On = true;

        class Slot
        {
            public Transform t; public Transform[] part = new Transform[Parts]; public MeshFilter[] mf = new MeshFilter[Parts]; public MeshRenderer[] mr = new MeshRenderer[Parts];
            public bool on; public Vector3 dir; public Quaternion lean; public float baseR, len; public int parts; public BallHit kind;
        }
        readonly Slot[] slots = new Slot[Cap];
        Transform root;
        uint rng = 123456789u;
        float shownNow = 1f;

        /// <summary>How many things are in the ball now; how many have ever stuck, been buried and been thrown off this run (the test tools).</summary>
        public int Count { get { int n = 0; foreach (var s in slots) if (s != null && s.on) n++; return n; } }
        public int Stuck { get; private set; }
        public int Buried { get; private set; }
        public int Thrown { get; private set; }
        /// <summary>Those that gave their place up to a newer one while every slot was taken (the most nearly buried goes first).</summary>
        public int Replaced { get; private set; }
        /// <summary>Every renderer of every slot (the test tools: none has a collider, none casts a shadow).</summary>
        public Transform Root => root;

        float Rnd() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }
        float Rr(float a, float b) => a + (b - a) * Rnd();

        /// <summary>The slots, made once, under the ball as it turns.</summary>
        public void Build(Transform ball)
        {
            root = ball;
            for (int i = 0; i < Cap; i++)
            {
                var s = new Slot();
                var g = new GameObject("Stuck");
                s.t = g.transform; s.t.SetParent(ball, false);
                for (int k = 0; k < Parts; k++)
                {
                    var pg = new GameObject("StuckPart");
                    s.part[k] = pg.transform; s.part[k].SetParent(s.t, false);
                    s.mf[k] = pg.AddComponent<MeshFilter>(); s.mr[k] = pg.AddComponent<MeshRenderer>();
                    s.mr[k].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; s.mr[k].receiveShadows = true;
                    pg.SetActive(false);
                }
                g.SetActive(false);
                slots[i] = s;
            }
        }

        /// <summary>A new run: nothing in the ball.</summary>
        public void Clear()
        {
            foreach (var s in slots) if (s != null && s.on) { s.on = false; s.t.gameObject.SetActive(false); }
            Stuck = 0; Buried = 0; Thrown = 0; Replaced = 0; rng = 123456789u;
        }

        /// <summary>How much of it still stands out of a ball of this radius (m; under 0: the snow is over its tip).</summary>
        static float Out(Slot s, float radius) => s.baseR + s.len - radius;

        Slot Free(float radius)
        {
            Slot worst = null; float least = float.MaxValue;
            foreach (var s in slots)
            {
                if (!s.on) return s;
                float share = Out(s, radius) / Mathf.Max(0.05f, s.len);
                if (share < least) { least = share; worst = s; }
            }
            Replaced++;
            return worst;
        }

        void Part(Slot s, Mesh mesh, Material mat, Vector3 pos, Vector3 euler, Vector3 scale)
        {
            if (s.parts >= Parts || mesh == null || mat == null) return;
            int k = s.parts++;
            s.mf[k].sharedMesh = mesh; s.mr[k].sharedMaterial = mat;
            s.part[k].localPosition = pos; s.part[k].localRotation = Quaternion.Euler(euler); s.part[k].localScale = scale;
            if (!s.part[k].gameObject.activeSelf) s.part[k].gameObject.SetActive(true);
        }

        /// <summary>
        /// Something the ball knocked down sticks in it: `dir` is where it was met, from the ball's middle, in the
        /// ball's own turning frame; `diameter` the ball's now. A person leaves two things (one long, one small), a big
        /// fir a bough as well as its top.
        /// </summary>
        public void Stick(BallHit kind, Vector3 dir, float diameter)
        {
            if (!On || root == null || SnowballWreck.Instance == null) return;
            switch (kind)
            {
                case BallHit.Animal: case BallHit.Solid: return;   // (a bear gets up and walks off; what never breaks leaves nothing)
                case BallHit.Person: One(kind, dir, diameter, 0); One(kind, dir, diameter, 1); break;
                case BallHit.BigFir: case BallHit.SkiRack: case BallHit.Fence: case BallHit.WindFence: One(kind, dir, diameter, 0); One(kind, dir, diameter, 1); break;
                default: One(kind, dir, diameter, 0); break;
            }
        }

        void One(BallHit kind, Vector3 dir, float d, int which)
        {
            float radius = 0.5f * d;
            // (where it was met, and a little round from there: things met one after another do not all stand in a row)
            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            dir = (dir + side * Rr(-0.55f, 0.55f) + Vector3.Cross(dir, side) * Rr(-0.35f, 0.35f) + (which > 0 ? side * (Rnd() < 0.5f ? -0.5f : 0.5f) : Vector3.zero)).normalized;
            var s = Free(radius);
            var w = SnowballWreck.Instance;
            s.parts = 0; s.kind = kind;
            for (int k = 0; k < Parts; k++) if (s.part[k].gameObject.activeSelf) s.part[k].gameObject.SetActive(false);
            // bigger on a bigger ball (it is looked at from further back), never out of proportion to it
            float k1 = Mathf.Clamp(0.6f + 0.16f * d, 0.7f, 1.9f);
            float len, sunk = 0.38f, tilt = 28f;
            Material hue = Rnd() < 0.34f ? w.Orange : Rnd() < 0.5f ? w.Cloth : w.Red;
            // (each piece is laid out up its own length: y from its foot, 0, to its tip, len)
            switch (kind)
            {
                case BallHit.Flag:
                    len = 1.7f * k1;
                    Part(s, w.Cyl, w.Orange, new Vector3(0f, len * 0.5f, 0f), Vector3.zero, new Vector3(0.06f * k1, len * 0.5f, 0.06f * k1));
                    Part(s, w.Cube, w.Red, new Vector3(0.2f * k1, len * 0.86f, 0f), Vector3.zero, new Vector3(0.4f * k1, 0.26f * k1, 0.02f));
                    break;
                case BallHit.Banner:
                    len = 1.5f * k1;
                    Part(s, w.Cyl, w.Wood, new Vector3(0f, len * 0.5f, 0f), Vector3.zero, new Vector3(0.07f * k1, len * 0.5f, 0.07f * k1));
                    Part(s, w.Cube, hue, new Vector3(0.5f * k1, len * 0.72f, 0f), new Vector3(0f, 0f, -12f), new Vector3(1.0f * k1, 0.5f * k1, 0.03f));
                    break;
                case BallHit.Fence: case BallHit.WindFence:
                    len = (kind == BallHit.WindFence ? 1.7f : 1.3f) * k1; tilt = 50f;
                    Part(s, w.Cube, w.Wood, new Vector3(0f, len * 0.5f, 0f), Vector3.zero, new Vector3(0.14f * k1, len, 0.04f * k1));
                    Part(s, w.Cube, w.Wood, new Vector3(0.12f * k1, len * 0.45f, 0.05f), new Vector3(0f, 0f, 24f), new Vector3(0.14f * k1, len * 0.9f, 0.04f * k1));
                    if (which == 0) Part(s, w.Cube, kind == BallHit.Fence ? w.Orange : w.Wood, new Vector3(0f, len * 0.6f, 0.04f), new Vector3(0f, 0f, 90f), new Vector3(0.1f * k1, len * 0.8f, 0.03f));
                    break;
                case BallHit.Sign:
                    len = 1.5f * k1;
                    Part(s, w.Cyl, w.Wood, new Vector3(0f, len * 0.4f, 0f), Vector3.zero, new Vector3(0.09f * k1, len * 0.4f, 0.09f * k1));
                    Part(s, w.Cube, Rnd() < 0.5f ? w.Yellow : w.Panel, new Vector3(0f, len * 0.8f, 0.05f * k1), Vector3.zero, new Vector3(0.75f * k1, 0.55f * k1, 0.05f));
                    Part(s, w.Cube, w.White, new Vector3(0f, len * 0.8f, 0.08f * k1), Vector3.zero, new Vector3(0.5f * k1, 0.12f * k1, 0.02f));
                    break;
                case BallHit.Sapling: case BallHit.YoungFir: case BallHit.Fir: case BallHit.BigFir:
                {
                    // a small fir whole, a bigger one's top; a big fir's second piece is a bough, lying flatter
                    float h = kind == BallHit.Sapling ? 1.7f : kind == BallHit.YoungFir ? 2.6f : kind == BallHit.Fir ? 3.4f : 4.4f;
                    len = Mathf.Min(h * Mathf.Clamp(0.7f + 0.1f * d, 0.8f, 1.5f), 0.4f + 0.7f * d);
                    if (which == 1) { len *= 0.6f; tilt = 60f; }
                    float wide = len * (which == 1 ? 0.5f : 0.36f);
                    sunk = 0.3f;
                    Part(s, w.Cyl, w.Bark, new Vector3(0f, len * 0.25f, 0f), Vector3.zero, new Vector3(0.07f * len, len * 0.25f, 0.07f * len));
                    Part(s, w.Cone, w.Needles, new Vector3(0f, len * 0.52f, 0f), Vector3.zero, new Vector3(wide, len * 0.55f, wide));
                    Part(s, w.Cone, w.Needles, new Vector3(0f, len * 0.78f, 0f), Vector3.zero, new Vector3(wide * 0.68f, len * 0.44f, wide * 0.68f));
                    break;
                }
                case BallHit.Boulder:
                    len = 0.7f * k1; sunk = 0.55f;
                    Part(s, w.Lump, w.Rock, new Vector3(0f, len * 0.5f, 0f), new Vector3(Rr(0f, 90f), Rr(0f, 90f), 0f), new Vector3(len * 1.2f, len, len * 0.9f));
                    break;
                case BallHit.Person:
                    if (which == 0)
                    {
                        int pick = (int)(Rnd() * 3f);
                        if (pick == 0)
                        {   // a ski, its tip turned up, its binding
                            len = 1.7f * k1; tilt = 55f;
                            Part(s, w.Cube, hue, new Vector3(0f, len * 0.5f, 0f), Vector3.zero, new Vector3(0.11f * k1, len, 0.025f));
                            Part(s, w.Cube, hue, new Vector3(0f, len * 1.0f, 0.04f * k1), new Vector3(-35f, 0f, 0f), new Vector3(0.11f * k1, 0.2f * k1, 0.025f));
                            Part(s, w.Cube, w.Dark, new Vector3(0f, len * 0.5f, 0.04f), Vector3.zero, new Vector3(0.09f * k1, 0.3f * k1, 0.06f));
                        }
                        else if (pick == 1)
                        {   // a snowboard
                            len = 1.5f * k1; tilt = 55f;
                            Part(s, w.Cube, hue, new Vector3(0f, len * 0.5f, 0f), Vector3.zero, new Vector3(0.3f * k1, len, 0.03f));
                            Part(s, w.Cube, w.Dark, new Vector3(0f, len * 0.36f, 0.04f), Vector3.zero, new Vector3(0.26f * k1, 0.1f * k1, 0.07f));
                            Part(s, w.Cube, w.Dark, new Vector3(0f, len * 0.66f, 0.04f), Vector3.zero, new Vector3(0.26f * k1, 0.1f * k1, 0.07f));
                        }
                        else
                        {   // a ski pole: its shaft, its basket, its grip
                            len = 1.25f * k1; tilt = 45f;
                            Part(s, w.Cyl, w.Steel, new Vector3(0f, len * 0.5f, 0f), Vector3.zero, new Vector3(0.035f * k1, len * 0.5f, 0.035f * k1));
                            Part(s, w.Cyl, w.Dark, new Vector3(0f, len * 0.82f, 0f), Vector3.zero, new Vector3(0.16f * k1, 0.012f, 0.16f * k1));
                            Part(s, w.Cyl, hue, new Vector3(0f, len * 0.96f, 0f), Vector3.zero, new Vector3(0.05f * k1, 0.09f * k1, 0.05f * k1));
                        }
                    }
                    else
                    {
                        int pick = (int)(Rnd() * 3f);
                        sunk = 0.3f;
                        if (pick == 0)
                        {   // a bobble hat
                            len = 0.5f * k1;
                            Part(s, w.Cone, hue, new Vector3(0f, len * 0.5f, 0f), Vector3.zero, new Vector3(0.42f * k1, len * 0.8f, 0.42f * k1));
                            Part(s, w.Cyl, w.White, new Vector3(0f, len * 0.16f, 0f), Vector3.zero, new Vector3(0.44f * k1, 0.05f * k1, 0.44f * k1));
                            Part(s, w.Lump, w.White, new Vector3(0f, len * 0.93f, 0f), Vector3.zero, Vector3.one * 0.15f * k1);
                        }
                        else if (pick == 1)
                        {   // goggles: the lens, its frame, the strap
                            len = 0.34f * k1; sunk = 0.45f;
                            Part(s, w.Cube, w.Orange, new Vector3(0f, len * 0.8f, 0f), Vector3.zero, new Vector3(0.34f * k1, 0.06f, 0.15f * k1));
                            Part(s, w.Cube, w.Dark, new Vector3(0f, len * 0.7f, 0f), Vector3.zero, new Vector3(0.38f * k1, 0.06f, 0.19f * k1));
                            Part(s, w.Cube, w.Dark, new Vector3(0f, len * 0.55f, 0f), Vector3.zero, new Vector3(0.6f * k1, 0.02f, 0.07f * k1));
                        }
                        else
                        {   // a glove: its palm, its cuff, its thumb
                            len = 0.42f * k1;
                            Part(s, w.Lump, hue, new Vector3(0f, len * 0.68f, 0f), Vector3.zero, new Vector3(0.22f * k1, 0.3f * k1, 0.12f * k1));
                            Part(s, w.Cyl, w.Dark, new Vector3(0f, len * 0.3f, 0f), Vector3.zero, new Vector3(0.17f * k1, 0.07f * k1, 0.13f * k1));
                            Part(s, w.Lump, hue, new Vector3(0.13f * k1, len * 0.6f, 0f), new Vector3(0f, 0f, -40f), new Vector3(0.08f * k1, 0.16f * k1, 0.08f * k1));
                        }
                    }
                    break;
                case BallHit.SkiRack:
                    len = 1.7f * k1; tilt = 55f;
                    Part(s, w.Cube, which == 0 ? w.Orange : w.White, new Vector3(0f, len * 0.5f, 0f), Vector3.zero, new Vector3((which == 0 ? 0.11f : 0.28f) * k1, len, 0.025f));
                    Part(s, w.Cube, which == 0 ? w.Cloth : w.Red, new Vector3(0.2f * k1, len * 0.45f, 0.05f), new Vector3(0f, 0f, 14f), new Vector3(0.11f * k1, len * 0.9f, 0.025f));
                    break;
                case BallHit.Hydrant:
                    len = 0.7f * k1; sunk = 0.3f;
                    Part(s, w.Cyl, w.Red, new Vector3(0f, len * 0.4f, 0f), Vector3.zero, new Vector3(0.24f * k1, len * 0.4f, 0.24f * k1));
                    Part(s, w.Cyl, w.Steel, new Vector3(0f, len * 0.88f, 0f), Vector3.zero, new Vector3(0.3f * k1, len * 0.1f, 0.3f * k1));
                    Part(s, w.Cyl, w.Steel, new Vector3(0.16f * k1, len * 0.5f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.12f * k1, 0.1f * k1, 0.12f * k1));
                    break;
                case BallHit.SnowGun:
                    // its nozzle: the mast's top and the yellow drum, the ring round its mouth
                    len = 1.9f * k1;
                    Part(s, w.Cyl, w.Steel, new Vector3(0f, len * 0.35f, 0f), Vector3.zero, new Vector3(0.14f * k1, len * 0.35f, 0.14f * k1));
                    Part(s, w.Cyl, w.Yellow, new Vector3(0f, len * 0.8f, 0f), Vector3.zero, new Vector3(0.55f * k1, len * 0.2f, 0.55f * k1));
                    Part(s, w.Cyl, w.Dark, new Vector3(0f, len * 1.0f, 0f), Vector3.zero, new Vector3(0.48f * k1, 0.02f, 0.48f * k1));
                    break;
                case BallHit.Log:
                    len = 1.9f * k1; tilt = 60f;
                    Part(s, w.Cyl, w.Bark, new Vector3(0f, len * 0.5f, 0f), Vector3.zero, new Vector3(0.34f * k1, len * 0.5f, 0.34f * k1));
                    Part(s, w.Cyl, w.Wood, new Vector3(0f, len * 1.0f, 0f), Vector3.zero, new Vector3(0.3f * k1, 0.01f, 0.3f * k1));   // (its snapped end, pale)
                    Part(s, w.Cyl, w.Bark, new Vector3(0.2f * k1, len * 0.6f, 0f), new Vector3(0f, 0f, -55f), new Vector3(0.08f * k1, 0.3f * k1, 0.08f * k1));
                    break;
                case BallHit.Rail:
                    len = 2.0f * k1; tilt = 60f;
                    Part(s, w.Cyl, w.Steel, new Vector3(0f, len * 0.5f, 0f), Vector3.zero, new Vector3(0.12f * k1, len * 0.5f, 0.12f * k1));
                    Part(s, w.Cyl, w.Steel, new Vector3(0.22f * k1, len * 0.7f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.09f * k1, 0.22f * k1, 0.09f * k1));
                    break;
                case BallHit.Box:
                    len = 1.5f * k1; tilt = 50f;
                    Part(s, w.Cube, w.Panel, new Vector3(0f, len * 0.5f, 0f), Vector3.zero, new Vector3(0.8f * k1, len, 0.1f));
                    Part(s, w.Cube, w.Steel, new Vector3(0f, len * 0.5f, 0.06f), Vector3.zero, new Vector3(0.84f * k1, len * 1.02f, 0.03f));
                    break;
                case BallHit.LampPost:
                    len = 2.8f * k1;
                    Part(s, w.Cyl, w.Dark, new Vector3(0f, len * 0.42f, 0f), Vector3.zero, new Vector3(0.13f * k1, len * 0.42f, 0.13f * k1));
                    Part(s, w.Cube, w.Yellow, new Vector3(0f, len * 0.9f, 0f), Vector3.zero, new Vector3(0.36f * k1, 0.4f * k1, 0.36f * k1));
                    Part(s, w.Cube, w.Dark, new Vector3(0f, len * 0.9f + 0.22f * k1, 0f), Vector3.zero, new Vector3(0.52f * k1, 0.05f, 0.52f * k1));
                    break;
                default: return;
            }
            if (s.parts == 0) return;
            s.on = true; s.dir = dir; s.len = len;
            s.baseR = Mathf.Max(0.02f, radius - sunk * len);
            s.lean = Quaternion.FromToRotation(Vector3.up, dir) * Quaternion.Euler(Rr(-tilt, tilt), Rr(0f, 360f), Rr(-tilt, tilt));
            Stuck++;
            Place(s);
            if (!s.t.gameObject.activeSelf) s.t.gameObject.SetActive(true);
        }

        void Place(Slot s)
        {
            // (the ball's own frame is the ball's size across: a metre here is 1 / shown of it)
            float inv = 1f / Mathf.Max(0.05f, shownNow);
            s.t.localPosition = s.dir * (s.baseR * inv);
            s.t.localRotation = s.lean;
            s.t.localScale = Vector3.one * inv;
        }

        /// <summary>The frame: everything kept its own size in a ball now `shown` m across; what the snow has grown over is gone, and
        /// in a ball that has got smaller each sits as deep as it still can.</summary>
        public void Frame(float shown)
        {
            if (root == null) return;
            bool same = Mathf.Abs(shown - shownNow) < 1e-4f;
            shownNow = shown;
            float radius = 0.5f * shown;
            foreach (var s in slots)
            {
                if (!s.on) continue;
                float o = Out(s, radius);
                if (o < 0.1f * s.len) { s.on = false; s.t.gameObject.SetActive(false); Buried++; continue; }
                // (a smaller ball: it is not left hanging in the air over the snow, it sits as deep as it can)
                float hold = Mathf.Max(0.02f, radius - 0.15f * s.len);
                if (s.baseR > hold) { s.baseR = hold; Place(s); }
                else if (!same) Place(s);
            }
        }

        /// <summary>
        /// The n loosest (most of them out of the snow) are thrown off: each piece on its own, with the ball's speed, the
        /// speed of its skin where it was, and a kick outward.
        /// </summary>
        public void ThrowOff(int n, SnowballWreck wreck, Vector3 centre, Vector3 vel, Vector3 spin)
        {
            if (root == null) return;
            float radius = 0.5f * shownNow;
            for (; n > 0; n--)
            {
                Slot pick = null; float most = float.MinValue;
                foreach (var s in slots)
                {
                    if (!s.on) continue;
                    float share = Out(s, radius) / Mathf.Max(0.05f, s.len);
                    if (share > most) { most = share; pick = s; }
                }
                if (pick == null) return;
                pick.on = false;
                Thrown++;
                if (wreck != null)
                {
                    Vector3 outward = (pick.t.position - centre).normalized;
                    Vector3 skin = Vector3.Cross(spin, pick.t.position - centre);
                    for (int k = 0; k < pick.parts; k++)
                    {
                        var pt = pick.part[k];
                        wreck.Toss(pick.mf[k].sharedMesh, pick.mr[k].sharedMaterial, pt.position, pt.rotation, pt.lossyScale,
                                   new Vector3(vel.x, 0f, vel.z) * wreck.Rand(0.5f, 0.9f) + skin * 0.35f + outward * wreck.Rand(2f, 5f) + Vector3.up * wreck.Rand(2f, 6f));
                    }
                }
                pick.t.gameObject.SetActive(false);
            }
        }
    }
}
