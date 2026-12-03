using UnityEngine;

namespace Summit
{
    /// <summary>
    /// (snowball) The snowball as it is drawn: no rider and no board, one lumpy ball of snow the size the physics says
    /// (Rider.BallDiameter), sitting on the snow where the board's sphere touches it and rolling the way it goes (its
    /// turn is the distance gone over its radius, about the axis across its way, so the lumps and flecks on it are
    /// seen going round). It leaves a wide shallow trough (the same SnowTrail, as wide as the ball presses), throws
    /// snow as any ride does (the spray, the landing's burst), sheds lumps on a hard landing and off anything it was
    /// too small for, and bursts into lumps when it gets too small (SnowballWreck's pool). On foot (the camp) the
    /// rider is drawn as ever and there is no ball.
    /// </summary>
    public partial class RiderBody
    {
        Transform ballRoot;
        Material ballMat;
        Quaternion ballRot = Quaternion.identity;
        Vector3 ballLast, ballSpin;   // where it was last frame; its turning now (rad/s about each axis), kept through the air
        bool ballHave, ballHooked, ballDown;
        float ballShown;

        /// <summary>Rolling as a snowball now (not on foot in the camp).</summary>
        public bool IsSnowball => Ride == RideKind.Snowball && !Walking;
        /// <summary>The ball as drawn (null until it has been): the test tools.</summary>
        public Transform BallLook => ballRoot;
        /// <summary>How far the ball has turned since it was last set down (the test tools: it rolls with its travel).</summary>
        public Quaternion BallTurn => ballRot;

        /// <summary>The ball's snow (made once): for the ball itself and the closet's copy of it.</summary>
        public Material BallMaterial()
        {
            if (ballMat == null) ballMat = Mats.Lit(Color.white, 0.12f, jacketShader != null ? jacketShader : Mats.LitShader, null, BallTexture(), new Vector2(1f, 1f));
            return ballMat;
        }

        void BuildBall()
        {
            var g = new GameObject("Snowball");
            ballRoot = g.transform;
            ballRoot.SetParent(transform.parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = SnowballWreck.BallMesh(28, 18, 0.10f, 3);
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = BallMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; mr.receiveShadows = true;
            if (!ballHooked && rider != null)
            {
                ballHooked = true;
                rider.BallShed += share => { if (IsSnowball) BallShedLook(Mathf.Clamp(Mathf.RoundToInt(share * 60f), 2, 6)); };
                rider.BallStruck += (kind, at, broke, share, pts) => { if (IsSnowball && !broke) BallShedLook(4); };
                rider.BallBurst += at =>
                {
                    if (!IsSnowball) return;
                    SnowballWreck.Instance?.Burst(at, lastVel, Mathf.Max(ballShown, Snowballs.StartDiameter));
                    spray.Emit(60);
                };
            }
        }

        void BallShedLook(int n)
        {
            SnowballWreck.Instance?.Shed(rider.BallCentre, lastVel, rider.BallDiameter, n);
            fx?.Puff(rider.BallCentre, 4f + rider.BallDiameter);
            spray.Emit(30);
        }

        /// <summary>
        /// Packed snow as it looks rolled up: white, mottled a shade bluer where it is pressed, with the odd fleck of
        /// what it rolled over (needles, bark). Small, made once.
        /// </summary>
        static Texture2D ballTex;
        static Texture2D BallTexture()
        {
            if (ballTex != null) return ballTex;
            const int N = 128;
            var t = new Texture2D(N, N, TextureFormat.RGB24, true) { name = "SnowballSkin", wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[N * N];
            Color lit = new Color(0.97f, 0.98f, 1f), shade = new Color(0.60f, 0.69f, 0.86f), fleck = new Color(0.26f, 0.23f, 0.17f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    // (tiling: the noise is read round a circle each way)
                    float a = u * Mathf.PI * 2f, b = v * Mathf.PI * 2f;
                    float n1 = Mathf.PerlinNoise(3f + 1.6f * Mathf.Cos(a) + 0.9f * Mathf.Cos(b), 7f + 1.6f * Mathf.Sin(a) + 0.9f * Mathf.Sin(b));
                    float n2 = Mathf.PerlinNoise(11f + 4.5f * Mathf.Cos(a) + 3.1f * Mathf.Sin(b), 5f + 4.5f * Mathf.Sin(a) + 3.1f * Mathf.Cos(b));
                    float k = Mathf.SmoothStep(0.38f, 0.62f, 0.6f * n1 + 0.4f * n2);
                    Color c = Color.Lerp(shade, lit, k);
                    float h = Slope.Hash01(x, y, 4177);
                    if (h > 0.988f) c = Color.Lerp(c, fleck, 0.8f);
                    px[y * N + x] = c;
                }
            t.SetPixels32(px); t.Apply(true, true);
            return ballTex = t;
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
            if (down) { ballDown = true; ballHave = false; }
            else
            {
                // (it grows smoothly; set down small again after a burst, at once)
                if (ballDown || !ballHave || dt <= 0f) { ballShown = d; ballDown = false; }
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
                // on the snow where the board's sphere touches it, pressed in a little (more in deep snow)
                float sink = Mathf.Min(0.25f * r, 0.04f * ballShown + rider.Sink);
                ballRoot.SetPositionAndRotation(foot + normal * (r - sink), ballRot);
                ballRoot.localScale = Vector3.one * ballShown;
            }

            // its trough: as wide as the ball presses into the snow, shallow, no edge to it
            bool tracking = rider.Running && !down && !rider.Airborne && !rider.Grinding && rider.Undercut < 0.05f;
            FeedSideTracks(foot, false, 1f, dt);
            trail.Mix = rider.Underfoot; trail.Bite = 0f;
            trail.Feed(foot, normal, rider.TravelHeading, tracking, Mathf.Clamp(0.6f + 1.1f * ballShown, 0.8f, 7f), 0f, 0.5f, dt);
            SprayFrame(foot, dt);
            if (skidBurst > 0f)
            {
                if (tracking) spray.Emit(Mathf.RoundToInt(Mathf.Clamp(skidBurst * 1.6f, 12f, 70f)));
                skidBurst = 0f;
            }
            wasUp = rider.Airborne;
            return true;
        }
    }
}
