using UnityEngine;

namespace Summit
{
    /// <summary>
    /// (snowball) The snowball as it is drawn: no rider and no board, one ball of packed, rolled snow the size the
    /// physics says (Rider.BallDiameter), sitting on the snow where the board's sphere touches it and rolling the way it
    /// goes (its turn is the distance gone over its radius, about the axis across its way).
    ///
    /// (snowlook) It is made to be seen turning, at any speed, by day and at night:
    ///  - its skin (BallSkin) is rolled snow, not a plain white: bands of layers wound round it with dark seams between
    ///    them, mottled where it is pressed, and what it has rolled over worked into it: dirty patches, pine needles,
    ///    twigs and grit, more of them the further it has rolled and the more of that off the piste (Dirt, 0..1: the
    ///    skin is painted again each sixteenth of it, from two pictures made once);
    ///  - its shape (BallShape) starts all but round and gets lumpy, craggy and ridged along its layers as it grows
    ///    (the same mesh, its corners moved between a round set and a craggy one each quarter metre it grows);
    ///  - it is pressed flat a little where it meets the snow, more at speed and a lot for a moment as it lands (Squash);
    ///  - what it knocks down sticks in it and goes round with it (SnowballStuck);
    ///  - snow sprays off its trailing edge and its sides, and lumps of it are flung off as it spins fast;
    ///  - its trough is as wide as the ball.
    /// It sheds lumps on a hard landing and off anything it was too small for, and bursts into lumps when it gets too
    /// small (SnowballWreck's pool), throwing off whatever was stuck in it. On foot (the camp) the rider is drawn as
    /// ever and there is no ball.
    /// </summary>
    public partial class RiderBody
    {
        Transform ballRoot, ballPress;
        Material ballMat;
        Quaternion ballRot = Quaternion.identity;
        Vector3 ballLast, ballSpin;   // where it was last frame; its turning now (rad/s about each axis), kept through the air
        bool ballHave, ballHooked, ballDown;
        float ballShown;
        // (snowlook)
        Mesh ballMesh;
        float ballShaped = -1f, ballSquash, ballSquashVel, ballLandKick, ballDirt, ballFling, ballSprayOwed;
        int ballDirtStep = -1;
        uint ballRng = 2463534242u;
        readonly SnowballStuck ballStuck = new SnowballStuck();

        /// <summary>Rolling as a snowball now (not on foot in the camp).</summary>
        public bool IsSnowball => Ride == RideKind.Snowball && !Walking;
        /// <summary>The ball as drawn (null until it has been): the test tools.</summary>
        public Transform BallLook => ballRoot;
        /// <summary>How far the ball has turned since it was last set down (the test tools: it rolls with its travel).</summary>
        public Quaternion BallTurn => ballRot;
        /// <summary>(snowlook) What is stuck in the ball (the test tools).</summary>
        public SnowballStuck BallStuck => ballStuck;
        /// <summary>(snowlook) How much of what it rolled over is worked into its skin (0 clean .. 1), how far it is pressed
        /// flat on the snow (a share of its height), and how craggy its shape is (0 round .. 1): the test tools.</summary>
        public float BallDirt => ballDirt;
        public float BallSquash => ballSquash;
        public float BallCraggy => Mathf.Max(0f, ballShaped);
        /// <summary>(snowlook) The ball's turning now (rad/s): the game's sounds go by it.</summary>
        public float BallSpinRate => ballSpin.magnitude;

        /// <summary>The ball's snow (made once): for the ball itself and the closet's copy of it.</summary>
        public Material BallMaterial()
        {
            if (ballMat == null) ballMat = Mats.Lit(Color.white, 0.10f, jacketShader != null ? jacketShader : Mats.LitShader, null, BallSkin.Texture(), new Vector2(1f, 1f));
            return ballMat;
        }

        void BuildBall()
        {
            // (the press: on the snow under the ball, its up the snow's own, flattened along that; the ball turns inside it)
            ballPress = new GameObject("SnowballPress").transform;
            ballPress.SetParent(transform.parent, false);
            var g = new GameObject("Snowball");
            ballRoot = g.transform;
            ballRoot.SetParent(ballPress, false);
            ballMesh = BallShape.Make();
            g.AddComponent<MeshFilter>().sharedMesh = ballMesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = BallMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; mr.receiveShadows = true;
            ballStuck.Build(ballRoot);
            ballShaped = -1f; ballDirtStep = -1;
            if (!ballHooked && rider != null)
            {
                ballHooked = true;
                rider.BallShed += share => { if (IsSnowball) { BallShedLook(Mathf.Clamp(Mathf.RoundToInt(share * 60f), 2, 6)); BallThrowOff(Mathf.RoundToInt(share * 22f)); } };
                rider.BallStruck += (kind, at, broke, share, pts) =>
                {
                    if (!IsSnowball) return;
                    if (!broke) { BallShedLook(4); BallThrowOff(Mathf.CeilToInt(share * 16f)); return; }
                    // what went down is partly in the ball now, where it was met; a big toll shakes some of the rest loose
                    if (share >= 0.1f) BallThrowOff(Mathf.CeilToInt((share - 0.09f) * 25f));
                    Vector3 from = at - rider.BallCentre;
                    ballStuck.Stick(kind, Quaternion.Inverse(ballRot) * (from.sqrMagnitude > 1e-4f ? from.normalized : Vector3.forward), rider.BallDiameter);
                    if (kind == BallHit.Sapling || kind == BallHit.YoungFir || kind == BallHit.Fir || kind == BallHit.BigFir || kind == BallHit.Log) ballDirt = Mathf.Min(1f, ballDirt + 0.012f);
                };
                rider.BallBurst += at =>
                {
                    if (!IsSnowball) return;
                    BallThrowOff(SnowballStuck.Cap);
                    SnowballWreck.Instance?.Burst(at, lastVel, Mathf.Max(ballShown, Snowballs.StartDiameter));
                    spray.Emit(60);
                };
                rider.Crash += why => { if (IsSnowball) { BallThrowOff(SnowballStuck.Cap); ballDirt = 0f; } };   // (a crevasse, a cliff, the slide: whatever was in it goes with it)
                rider.Landed += impact => { if (IsSnowball && impact > 2f) ballLandKick = Mathf.Max(ballLandKick, Mathf.Clamp01(impact / 22f)); };
            }
        }

        /// <summary>(snowlook) A new run: a clean ball with nothing in it.</summary>
        public void BallNewRun()
        {
            ballStuck.Clear();
            ballDirt = 0f; ballFling = 0f; ballSquash = 0f; ballSquashVel = 0f; ballLandKick = 0f; ballSprayOwed = 0f;
            ballRng = 2463534242u;
        }

        float BallRand() { ballRng ^= ballRng << 13; ballRng ^= ballRng >> 17; ballRng ^= ballRng << 5; return (ballRng & 0xFFFFFF) / 16777216f; }

        /// <summary>The n loosest of what is stuck in the ball come off it: thrown on and out, tumbling (SnowballWreck's pool).</summary>
        void BallThrowOff(int n)
        {
            if (n <= 0 || ballRoot == null) return;
            ballStuck.ThrowOff(n, SnowballWreck.Instance, rider.BallCentre, lastVel, ballSpin);
        }

        void BallShedLook(int n)
        {
            SnowballWreck.Instance?.Shed(rider.BallCentre, lastVel, rider.BallDiameter, n);
            fx?.Puff(rider.BallCentre, 4f + rider.BallDiameter);
            spray.Emit(30);
        }

        /// <summary>
        /// The frame's drawing when a snowball is ridden: true, and nothing of the rider or the gear is drawn (their
        /// whole frame is skipped). False on any other ride or on foot: the ball put away, the rider drawn as ever.
        /// </summary>
        bool SnowballApply(Vector3 p, float dt)
        {
            if (!IsSnowball)
            {
                if (ballRoot != null && ballRoot.gameObject.activeSelf) ballRoot.gameObject.SetActive(false);
                if (!pivot.gameObject.activeSelf) pivot.gameObject.SetActive(true);
                ballHave = false;
                return false;
            }
            if (ballRoot == null) BuildBall();
            if (pivot.gameObject.activeSelf) pivot.gameObject.SetActive(false);
            if (shield != null && shield.gameObject.activeSelf) shield.gameObject.SetActive(false);

            bool down = rider.Crashed;
            if (ballRoot.gameObject.activeSelf == down) ballRoot.gameObject.SetActive(!down);
            Vector3 foot = p + Vector3.down * Rider.R;
            float d = rider.BallDiameter;
            bool onSnow = rider.Running && !down && !rider.Airborne && !rider.Grinding;
            float speed = rider.Speed;
            Vector3 vel = rider.Velocity; vel.y = 0f;
            Vector3 fwd = vel.sqrMagnitude > 0.25f ? vel.normalized : new Vector3(Mathf.Sin(rider.TravelHeading), 0f, Mathf.Cos(rider.TravelHeading));
            if (down) { ballDown = true; ballHave = false; }
            else
            {
                // (it grows smoothly; set down small again after a burst, at once)
                if (ballDown || !ballHave || dt <= 0f) { ballShown = d; ballDown = false; ballSquash = 0f; ballSquashVel = 0f; }
                else ballShown = Mathf.Lerp(ballShown, d, 1f - Mathf.Exp(-dt * 6f));
                float r = 0.5f * ballShown;
                // rolling: the way it went this frame over its radius, about the axis across that way; in the air it
                // goes on turning as it left
                if (ballHave && dt > 0f)
                {
                    Vector3 move = p - ballLast;
                    if (!rider.Airborne && rider.Running)
                    {
                        Vector3 along = Vector3.ProjectOnPlane(move, normal);
                        ballSpin = r > 0.01f ? Vector3.Cross(normal, along) / (r * dt) : Vector3.zero;
                    }
                    else if (!rider.Running) ballSpin = Vector3.zero;
                    float w = ballSpin.magnitude;
                    if (w > 1e-4f) ballRot = Quaternion.AngleAxis(w * dt * Mathf.Rad2Deg, ballSpin / w) * ballRot;
                }
                ballLast = p; ballHave = true;

                // ---- its shape for its size, its skin for what it has rolled over
                float craggy = Mathf.Clamp01(Mathf.InverseLerp(0.8f, 6.5f, ballShown));
                if (Mathf.Abs(craggy - ballShaped) > 0.04f) { ballShaped = craggy; BallShape.Set(ballMesh, craggy); }
                if (onSnow && dt > 0f)
                {
                    // (needles, bark and grit lie under the trees and on thin snow, not on a groomed piste)
                    float off = Mathf.Clamp01((Mathf.Abs(p.x - Slope.Centre(p.z)) - Slope.Half(p.z) + 4f) / 8f);
                    ballDirt = Mathf.Min(1f, ballDirt + speed * dt * (0.00010f + 0.0004f * off));
                }
                int step = Mathf.RoundToInt(ballDirt * BallSkin.Steps);
                if (step != ballDirtStep) { ballDirtStep = step; BallSkin.Paint(step); }

                // ---- pressed flat where it meets the snow: a little by its own weight, more at speed, a lot as it lands
                float want = rider.Airborne ? -0.02f : 0.035f + 0.045f * Mathf.Clamp01(speed / 45f) + 0.02f * Mathf.Clamp01(ballShown / 8f);
                if (dt > 0f)
                {
                    if (ballLandKick > 0f) { ballSquashVel += ballLandKick * 4.5f; ballLandKick = 0f; }
                    float step2 = Mathf.Min(dt, 0.05f);
                    ballSquashVel += ((want - ballSquash) * 160f - ballSquashVel * 13f) * step2;   // (a spring: it bulges back and settles)
                    ballSquash = Mathf.Clamp(ballSquash + ballSquashVel * step2, -0.06f, 0.24f);
                }
                // on the snow where the board's sphere touches it, pressed in a little (more in deep snow)
                float sink = Mathf.Min(0.25f * r, 0.04f * ballShown + rider.Sink);
                Quaternion lie = Quaternion.FromToRotation(Vector3.up, normal);
                ballPress.SetPositionAndRotation(foot - normal * sink, lie);
                ballPress.localScale = new Vector3(1f + 0.5f * ballSquash, 1f - ballSquash, 1f + 0.5f * ballSquash);
                ballRoot.localPosition = Vector3.up * r;
                ballRoot.localRotation = Quaternion.Inverse(lie) * ballRot;
                ballRoot.localScale = Vector3.one * ballShown;
                ballStuck.Frame(ballShown);

                // ---- snow off it: a spray from where it leaves the snow and off its sides, lumps flung off its top at speed
                if (onSnow && dt > 0f && speed > 3f) BallSprayFrame(foot, fwd, r, speed, dt);
            }

            // its trough: as wide as the ball, shallow, no edge to it
            bool tracking = rider.Running && !down && !rider.Airborne && !rider.Grinding && rider.Undercut < 0.05f;
            FeedSideTracks(foot, false, 1f, dt);
            trail.Mix = rider.Underfoot; trail.Bite = 0f;
            trail.HalfWidth = Mathf.Max(0.3f, 0.46f * ballShown);
            trail.Feed(foot, normal, rider.TravelHeading, tracking, Mathf.Clamp(0.8f + 0.5f * ballShown, 0.8f, 4.5f), 0f, 0.5f, dt);
            trail.HalfWidth = 0f;
            SprayFrame(foot, dt);
            if (skidBurst > 0f)
            {
                if (tracking) spray.Emit(Mathf.RoundToInt(Mathf.Clamp(skidBurst * 1.6f, 12f, 70f)));
                skidBurst = 0f;
            }
            wasUp = rider.Airborne;
            return true;
        }

        /// <summary>
        /// The ball's own snow in the air: a rooster tail thrown back and up from where its skin lifts off the snow, a
        /// curl off each side, and lumps flung from its top, more the faster it spins. All from the rider's own spray and
        /// clumps (no new particle systems), by the ball's own numbers.
        /// </summary>
        void BallSprayFrame(Vector3 foot, Vector3 fwd, float r, float speed, float dt)
        {
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float big = 1f + 0.22f * ballShown;
            ballSprayOwed += dt * Mathf.Clamp(speed * (1.2f + 0.5f * ballShown), 0f, 110f);
            int n = Mathf.Min(8, (int)ballSprayOwed);
            ballSprayOwed -= n;
            for (int i = 0; i < n; i++)
            {
                float side = BallRand() * 2f - 1f, k = BallRand();
                var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
                if (i % 3 == 0)
                {
                    // off a side, out and up
                    float s = side < 0f ? -1f : 1f;
                    ep.position = foot + right * s * r * (0.55f + 0.3f * k) + Vector3.up * (0.05f + 0.2f * r * k) - fwd * r * 0.2f;
                    ep.velocity = right * s * (1.5f + 3f * k) + Vector3.up * (1.5f + 2.5f * BallRand()) + fwd * speed * 0.35f;
                }
                else
                {
                    // the tail: carried up the back of the ball by its skin, then let go
                    float up = 0.15f + 0.9f * k;
                    ep.position = foot - fwd * r * Mathf.Sqrt(Mathf.Max(0f, 1f - (1f - up) * (1f - up))) * 0.95f + Vector3.up * r * up + right * side * r * 0.6f;
                    ep.velocity = fwd * speed * (0.25f + 0.3f * k) + Vector3.up * Mathf.Min(9f, speed * 0.22f) * (0.4f + BallRand()) + right * side * 1.5f;
                }
                ep.startSize = (0.12f + 0.2f * BallRand()) * big;
                spray.Emit(ep, 1);
            }
            // lumps off its top, thrown on ahead and up: only when it spins fast enough to throw them (the rider's own
            // clumps: particles, lit as the snow is)
            float spin = ballSpin.magnitude;
            if (clumps == null || speed < 14f) return;
            ballFling += dt * Mathf.Clamp((speed - 14f) * 0.12f + 0.06f * spin, 0f, 5f);
            int lumps = Mathf.Min(3, (int)ballFling);
            ballFling -= lumps;
            for (int i = 0; i < lumps; i++)
            {
                float sd = BallRand() * 2f - 1f;
                var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
                ep.position = foot + Vector3.up * r * (1.2f + 0.7f * BallRand()) + right * sd * r * 0.6f - fwd * r * 0.3f;
                ep.velocity = fwd * speed * (0.3f + 0.3f * BallRand()) + Vector3.up * (1.5f + 2.5f * BallRand()) + right * sd * 3f;
                ep.startSize = Mathf.Clamp(ballShown * (0.035f + 0.04f * BallRand()), 0.08f, 0.34f);
                ep.startLifetime = 0.9f + 0.6f * BallRand();
                clumps.Emit(ep, 1);
            }
        }
    }

    /// <summary>
    /// (snowlook) The snowball's shape: one sphere's worth of corners (Around by Up), kept twice over: all but round, as
    /// a ball just made is, and craggy, as one rolled a long way is (lumps, flats where it was pressed, and ridges along
    /// the layers wound round it). Set moves the mesh's corners between the two (and its normals: both sets worked out
    /// once, so nothing is recalculated and nothing allocated as it grows). Radius 0.5: a diameter of one, to scale.
    /// </summary>
    public static class BallShape
    {
        public const int Around = 40, Up = 26;
        static Vector3[] dir, nRound, nCraggy, work, workN;
        static float[] rRound, rCraggy;
        static int[] tri; static Vector2[] uv;

        static float Noise3(Vector3 q) => (Mathf.PerlinNoise(q.x + 7.1f, q.y + 3.3f) + Mathf.PerlinNoise(q.y + 1.7f, q.z + 9.2f) + Mathf.PerlinNoise(q.z + 4.4f, q.x + 5.5f)) / 1.5f - 1f;

        static void Prepare()
        {
            if (dir != null) return;
            int w = Around + 1, h = Up + 1, n = w * h;
            dir = new Vector3[n]; rRound = new float[n]; rCraggy = new float[n]; uv = new Vector2[n]; work = new Vector3[n]; workN = new Vector3[n];
            // (the layers are wound about an axis of their own, tilted off the mesh's poles, so no seam runs along a line of corners)
            Vector3 axis = new Vector3(0.35f, 0.25f, 0.9f).normalized, ax1 = Vector3.Cross(axis, Vector3.up).normalized, ax2 = Vector3.Cross(axis, ax1);
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float u = (i % Around) / (float)Around, t = j / (float)Up;
                    float lon = u * Mathf.PI * 2f, lat = (t - 0.5f) * Mathf.PI;
                    var dv = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    int k = j * w + i;
                    dir[k] = dv; uv[k] = new Vector2(i / (float)Around * 2f, t);
                    float big = Noise3(dv * 1.5f + new Vector3(1.1f, 0.3f, 0.7f)), mid = Noise3(dv * 3.4f + new Vector3(5.3f, 2.9f, 8.1f)), fine = Noise3(dv * 7f + new Vector3(2.2f, 6.1f, 4.7f));
                    // pressed flat where it lay: the lumps' tops cut off
                    float lump = Mathf.Min(big, 0.18f) * 1.25f;
                    // the layers: a wide ridge along each turn of the winding, with a sharp step down to the next
                    float along = Mathf.Atan2(Vector3.Dot(dv, ax2), Vector3.Dot(dv, ax1)), across = Mathf.Asin(Mathf.Clamp(Vector3.Dot(dv, axis), -1f, 1f));
                    float turn = Mathf.Repeat((across / Mathf.PI + 0.5f) * 4.5f + along / (2f * Mathf.PI) + 0.25f * mid, 1f);
                    float ridge = Mathf.SmoothStep(0f, 1f, turn / 0.82f) * (1f - Mathf.SmoothStep(0.82f, 1f, turn)) - 0.5f;
                    float fade = Mathf.Cos(across); fade *= fade;   // (no ridges where the winding closes on its ends)
                    rRound[k] = 0.5f * (1f + 0.035f * big + 0.012f * mid);
                    rCraggy[k] = 0.5f * (1f + 0.15f * lump + 0.055f * mid + 0.02f * fine + 0.06f * ridge * fade);
                }
            tri = new int[Around * Up * 6];
            int q = 0;
            for (int j = 0; j < Up; j++)
                for (int i = 0; i < Around; i++)
                {
                    int a = j * w + i, b = a + 1, c = a + w, e = c + 1;
                    tri[q++] = a; tri[q++] = c; tri[q++] = b; tri[q++] = b; tri[q++] = c; tri[q++] = e;
                }
            nRound = Normals(rRound); nCraggy = Normals(rCraggy);
        }

        static Vector3[] Normals(float[] rad)
        {
            int w = Around + 1, h = Up + 1;
            var v = new Vector3[dir.Length];
            for (int k = 0; k < v.Length; k++) v[k] = dir[k] * rad[k];
            var m = new Mesh { vertices = v, triangles = tri };
            m.RecalculateNormals();
            var nr = m.normals;
            // (the seam's two columns share their normals, and each pole's ring one, so the light does not show them)
            for (int j = 0; j < h; j++) { var s = (nr[j * w] + nr[j * w + Around]).normalized; nr[j * w] = s; nr[j * w + Around] = s; }
            for (int i = 0; i < w; i++) { nr[i] = Vector3.down; nr[Up * w + i] = Vector3.up; }
            Object.DestroyImmediate(m);
            return nr;
        }

        /// <summary>A new ball's mesh, round.</summary>
        public static Mesh Make()
        {
            Prepare();
            var m = new Mesh { name = "Snowball" };
            m.MarkDynamic();
            for (int k = 0; k < work.Length; k++) { work[k] = dir[k] * rRound[k]; workN[k] = nRound[k]; }
            m.vertices = work; m.normals = workN; m.uv = uv; m.triangles = tri;
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1.3f);
            return m;
        }

        /// <summary>The mesh's corners for a ball this craggy (0 round .. 1). Nothing allocated.</summary>
        public static void Set(Mesh m, float craggy)
        {
            if (m == null) return;
            Prepare();
            craggy = Mathf.Clamp01(craggy);
            for (int k = 0; k < work.Length; k++)
            {
                work[k] = dir[k] * Mathf.Lerp(rRound[k], rCraggy[k], craggy);
                workN[k] = Vector3.Lerp(nRound[k], nCraggy[k], craggy).normalized;
            }
            m.SetVertices(work); m.SetNormals(workN);
        }
    }

    /// <summary>
    /// (snowlook) The snowball's skin: packed snow as it looks rolled up. Two pictures of the same ball are made once:
    /// clean (white, mottled bluer where it is pressed, wound round in bands with a dark seam and a bright lip between
    /// each layer and the next, the odd crack across them), and that with everything a long roll works into it (dirty
    /// patches, needles, twigs, bark and grit). Every dot of the second has the dirt it shows at (0..255); Paint(step)
    /// writes the one texture from the two for that much dirt. Steps repaints in a whole run at most, each a plain
    /// copy with nothing allocated.
    /// </summary>
    public static class BallSkin
    {
        public const int N = 512, Steps = 16;
        static Texture2D tex;
        static Color32[] clean, dirty, shown;
        static byte[] from;
        static int painted = -1;
        static uint rng;
        static float Rnd() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }

        /// <summary>The one texture (every ball shares it: the ridden one and the closet's).</summary>
        public static Texture2D Texture()
        {
            if (tex != null) return tex;
            tex = new Texture2D(N, N, TextureFormat.RGB24, true) { name = "SnowballSkin", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            Build();
            Paint(0);
            return tex;
        }

        /// <summary>How much dirt is painted now (0..Steps): the test tools.</summary>
        public static int Painted => painted;

        /// <summary>The texture for this much dirt (0 clean .. Steps).</summary>
        public static void Paint(int step)
        {
            if (tex == null) { Texture(); }
            step = Mathf.Clamp(step, 0, Steps);
            if (step == painted) return;
            painted = step;
            // (a clean ball still has a fleck or two: the first of them show from the start)
            int level = 10 + step * 245 / Steps;
            for (int i = 0; i < shown.Length; i++) shown[i] = from[i] <= level ? dirty[i] : clean[i];
            tex.SetPixels32(shown);
            tex.Apply(true, false);
        }

        // (tiling noise: read round a circle each way)
        static float Tile(float u, float v, float fu, float fv, float ox, float oy)
        {
            float a = u * Mathf.PI * 2f, b = v * Mathf.PI * 2f;
            return Mathf.PerlinNoise(ox + fu * Mathf.Cos(a) + 0.6f * fv * Mathf.Cos(b), oy + fu * Mathf.Sin(a) + 0.6f * fv * Mathf.Sin(b)) * 0.5f
                 + Mathf.PerlinNoise(ox + 9.3f + fv * Mathf.Cos(b) + 0.4f * fu * Mathf.Sin(a), oy + 4.1f + fv * Mathf.Sin(b) + 0.4f * fu * Mathf.Cos(a)) * 0.5f;
        }

        static void Build()
        {
            clean = new Color32[N * N]; dirty = new Color32[N * N]; shown = new Color32[N * N]; from = new byte[N * N];
            Color lit = new Color(0.98f, 0.985f, 1f), press = new Color(0.70f, 0.78f, 0.92f), seam = new Color(0.33f, 0.42f, 0.60f), lip = new Color(1f, 1f, 1f),
                  layerA = new Color(0.93f, 0.95f, 1f), layerB = new Color(0.76f, 0.83f, 0.95f), mud = new Color(0.60f, 0.53f, 0.43f), grey = new Color(0.66f, 0.68f, 0.72f);
            const float Bands = 6f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float n1 = Tile(u, v, 1.3f, 1.1f, 3f, 7f), n2 = Tile(u, v, 3.6f, 3.2f, 11f, 5f), n3 = Tile(u, v, 9f, 8f, 21f, 15f);
                    // the layers: wound round it on a slant (one turn of the picture climbs one band), their edges wandering
                    // (two bands a turn and an even count of them, so the picture meets itself: every other layer is a shade greyer)
                    float wind = v * Bands + 2f * u + 0.38f * (n1 - 0.5f) + 0.10f * (n3 - 0.5f);
                    float w = Mathf.Repeat(wind, 1f);
                    int band = Mathf.FloorToInt(Mathf.Repeat(wind, Bands));
                    Color c = Color.Lerp(press, lit, Mathf.SmoothStep(0.30f, 0.66f, 0.55f * n2 + 0.45f * n3));
                    c *= (band % 2 == 0 ? layerA : layerB);
                    // within a layer: brighter toward its top, where the next one overhangs it in shade
                    c = Color.Lerp(c, c * 0.86f, Mathf.SmoothStep(0.55f, 0f, w) * 0.6f);
                    float edge = Mathf.Min(w, 1f - w);
                    if (w > 0.5f) c = Color.Lerp(c, lip, Mathf.SmoothStep(0.10f, 0.02f, edge) * 0.8f);
                    else c = Color.Lerp(c, seam, Mathf.SmoothStep(0.13f, 0.025f, edge) * 0.92f);
                    // (the poles of the mesh pinch the picture: plain pressed snow there, no bands)
                    float pole = Mathf.SmoothStep(0.10f, 0.03f, Mathf.Min(v, 1f - v));
                    c = Color.Lerp(c, Color.Lerp(press, lit, n2), pole);
                    int k = y * N + x;
                    clean[k] = c;
                    // dirty patches: where it lay in the trees' litter, soaked brown and grey; the worst of them first
                    float patch = Tile(u, v, 2.1f, 1.9f, 31f, 44f), grain = Tile(u, v, 14f, 13f, 51f, 61f);
                    float p = Mathf.SmoothStep(0.58f, 0.76f, patch + 0.12f * (grain - 0.5f));
                    Color dc = c;
                    byte at = 255;
                    if (p > 0.02f)
                    {
                        dc = Color.Lerp(c, Color.Lerp(mud, grey, n3) * Mathf.Lerp(0.8f, 1.1f, grain), Mathf.Min(0.5f, p * 0.6f));
                        at = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(250f, 70f, Mathf.Clamp01((patch - 0.58f) / 0.2f)) + 40f * (grain - 0.5f)), 60, 252);
                    }
                    dirty[k] = dc; from[k] = at;
                }
            // what it picked up, drawn over both: needles (short, dark green), twigs (longer, brown, forked), bark and grit
            rng = 88172645u;
            Color32 needle = new Color(0.10f, 0.22f, 0.10f), needle2 = new Color(0.20f, 0.30f, 0.12f), twig = new Color(0.27f, 0.19f, 0.11f), bark = new Color(0.36f, 0.27f, 0.17f), grit = new Color(0.22f, 0.21f, 0.20f);
            for (int i = 0; i < 620; i++)
            {
                float x = Rnd() * N, y = (0.13f + 0.74f * Rnd()) * N, a = Rnd() * Mathf.PI, len = 5f + 7f * Rnd();
                Dash(x, y, a, len, 1, Rnd() < 0.6f ? needle : needle2, Level(i, 620));
            }
            for (int i = 0; i < 64; i++)
            {
                float x = Rnd() * N, y = (0.14f + 0.72f * Rnd()) * N, a = Rnd() * Mathf.PI, len = 14f + 22f * Rnd();
                byte lv = Level(i, 64);
                Dash(x, y, a, len, 2, twig, lv);
                if (Rnd() < 0.6f) Dash(x + Mathf.Cos(a) * len * 0.5f, y + Mathf.Sin(a) * len * 0.5f, a + (Rnd() < 0.5f ? 0.7f : -0.7f), len * 0.45f, 1, twig, lv);
            }
            for (int i = 0; i < 120; i++)
            {
                float x = Rnd() * N, y = (0.13f + 0.74f * Rnd()) * N;
                Dash(x, y, Rnd() * Mathf.PI, 2f + 3f * Rnd(), 3, bark, Level(i, 120));
            }
            for (int i = 0; i < 1400; i++)
            {
                int x = (int)(Rnd() * N), y = (int)((0.1f + 0.8f * Rnd()) * N);
                Dot(x, y, grit, Level(i, 1400), 0.75f);
            }
        }

        /// <summary>The dirt the i-th of n shows at: a few from the start, the rest spread over the whole of it.</summary>
        static byte Level(int i, int n) => (byte)Mathf.Clamp(Mathf.RoundToInt(255f * Mathf.Pow(i / (float)n, 0.8f)), 0, 255);

        static void Dot(int x, int y, Color32 c, byte level, float a)
        {
            x = (x % N + N) % N; if (y < 0 || y >= N) return;
            int k = y * N + x;
            dirty[k] = Color32.Lerp(dirty[k], c, a);
            if (level < from[k]) from[k] = level;
        }

        static void Dash(float x, float y, float ang, float len, int wide, Color32 c, byte level)
        {
            float dx = Mathf.Cos(ang), dy = Mathf.Sin(ang);
            for (float t = 0f; t <= len; t += 0.5f)
                for (int o = 0; o < wide; o++)
                    Dot(Mathf.RoundToInt(x + dx * t - dy * o), Mathf.RoundToInt(y + dy * t + dx * o), c, level, 0.9f);
        }
    }
}
