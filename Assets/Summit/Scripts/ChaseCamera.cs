using UnityEngine;

namespace Summit
{
    /// <summary>
    /// Sits behind and above the rider, looking down the line of travel.
    /// Position tracks the rider exactly in the horizontal plane (no lag that
    /// grows with speed); only height and yaw are smoothed. Everything of its own (its swing onto the line, its
    /// height, its distance, where it looks) is eased on a damped spring, never stepped toward: its speed never
    /// jumps, so the view never jolts when the snow under it, a tree behind the rider or the rider's line changes.
    ///
    /// It is also the first-person view (the pause menu's VIEW: FIRST PERSON, `pov`): a helmet camera at
    /// the rider's eyes, wide, tipped down so the board and the leading arm sit in the bottom of the frame,
    /// rolling a little with the lean. The chase view is always worked out first, exactly as before, and the
    /// first-person view is blended over it, so the two hand over to each other with a short glide:
    ///   - first person while riding, in the air, in spins and grabs, and through the avalanche's shake;
    ///   - the chase view at the start gate and the finish (the rider is standing: you see who you are),
    ///     during a flip (a head camera would whirl), from the moment of a crash until you are back up,
    ///     for the look down a crevasse and the shot of the burial. The camp has its own camera.
    /// The lens is stabilised like an action camera's: it follows a smoothed copy of where the head is over
    /// the board, never the bones themselves, and takes its direction from the line of travel.
    /// Every first-person number is in the block of Pov constants below.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ChaseCamera : MonoBehaviour
    {
        public Rider rider;
        public float shake;           // 0..1, set by the game (the slide closing in)
        public float distScale = 1f;  // the player's camera distance setting
        public float heightScale = 1f;  // the player's camera angle setting (low .. high)
        public float extraFov;          // the lens setting: wider angle
        public Vector3 peekAt;        // look down into a crevasse at this point...
        public float peek;            // ...this much (0..1)
        public Vector3 holdAt;        // the avalanche has buried the rider here: hold on a shot of the grave...
        public float hold;            // ...this much (0..1)
        public System.Func<float, float, float> floor;   // anything standing over the snow to keep above (the avalanche's debris)

        // ---- first person
        public const string PovPref = "summit_pov";   // PlayerPrefs: 1 = first person (off by default)
        public bool pov;                 // the player's choice (the pause menu); what is shown eases to it
        public RiderBody body;           // whose head bone the lens rides at, and whose head is hidden from it
        public LensFX lensFx;            // draws the streaking at the frame edges

        // Tuning, all blind (set without the game running): change them here.
        // Where the lens is.
        public static float PovEyeUp = 0.17f;        // m above the head bone (the base of the skull): eye height, a touch over
        public static float PovEyeForward = 0.13f;   // m ahead of it along the view: in front of the face and clear of the leading shoulder
        public static float PovHeadHeight = 1.0f;    // m above the rider's centre, for a rider with no head bone to follow
        public static float PovFollow = 9f;          // 1/s: how fast the lens follows the head over the board (lower: steadier, floatier)
        public static float PovGround = 0.45f;       // m: never closer to the snow than this
        public static float PovNear = 0.06f;         // m: near clip plane, so the arm and passing branches are not cut (0.2 in the chase view)
        // Where it looks.
        public static float PovPitch = 22f;          // deg down from the line of the slope ahead: more shows more board and knee, less shows more horizon
        public static float PovSlopeFollow = 0.8f;   // share of the slope's own steepness the view tips with (1: locked to the snow, 0: to the horizon)
        public static float PovAirPitch = 8f;        // deg further down when high in the air, toward the landing
        public static float PovPitchRate = 4f;       // 1/s: how fast the pitch settles
        public static float PovYawRate = 7f;         // 1/s: how fast the view swings onto the line of travel
        public static float PovLead = 0.12f;         // s: looks this far ahead into a turn...
        public static float PovLeadMax = 10f;        // ...by at most this many degrees
        public static float PovRoll = 0f;            // deg of roll per degree of the rider's lean (full lean is about 41; 0.3 before feel2: no roll with the steering)
        public static float PovRollMax = 14f;        // deg: the most the horizon tilts
        public static float PovRollRate = 5f;        // 1/s: how fast the roll follows
        public static float PovShake = 2f;           // deg the view trembles at full shake (the avalanche close behind, a hit)
        // The lens. The field of view is top to bottom: on a tall phone 108 is about 64 degrees across.
        public static float PovFov = 108f;           // deg at rest, with the LENS row on WIDE
        public static float PovFovSpeed = 6f;        // deg wider at full speed
        public static float PovFovBoost = 5f;        // deg wider on a Mountain Zoom
        public static float PovLensScale = 0.6f;     // share of the LENS row's widening used here (STANDARD -8, WIDER +5, FISHEYE +11)
        public static float PovFovMax = 124f;        // deg: never wider than this
        // Streaking at the frame edges (Resources/LensEdge.shader): the one strength value, and the speeds it grows between.
        public static float PovBlur = 0.07f;         // streak length at the frame edge at full speed, as a fraction of the screen (0: none)
        public static float PovBlurFrom = 8f, PovBlurFull = 32f;   // m/s: nothing below, all of it above
        // Handing over to the chase view and back.
        public static float PovBlendIn = 0.6f;       // s: chase view to first person
        public static float PovBlendOut = 0.35f;     // s: first person to chase view (a crash, a flip)
        public static float PovHideHead = 0.5f;      // the head stops drawing once the hand-over is this far in (0..1)

        float povBlend, povYaw, povPitch, povRoll, povFov, nearChase = 0.2f;
        Vector3 povOff, povAhead = Vector3.forward, lastRider;
        bool povOn, haveLast;
        /// <summary>How much of the first-person view is on screen now: 0 the chase view, 1 first person.</summary>
        public float Pov => Mathf.SmoothStep(0f, 1f, povBlend);
        /// <summary>First person: the line of travel along the snow ahead (the lens itself is tipped down from it).</summary>
        public Vector3 PovAhead => povAhead;

        // The chase view's height (times the angle setting): over the rider, slow .. full speed; and the least it keeps
        // over the snow directly under the lens, slow .. full speed (on steep pitches this is what holds it up).
        public static float LiftSlow = 1.35f, LiftFast = 2.75f;
        public static float ClearSlow = 2.0f, ClearFast = 3.2f;
        public static float HeldUpAim = 0.25f, HeldUpAimMax = 1.8f;   // share of that hold-up the aim rises with, and its most (m)

        /// <summary>(snowball) Per metre of the ball's radius: how much further back the chase view sits (a share of its distance),
        /// how much higher (a share of its height), and how far up the ball it looks (m).</summary>
        public static float BallPull = 0.22f, BallLift = 0.4f, BallLookUp = 0.8f;
        float ballSeen;
        /// <summary>
        /// snowcam: a big ball's own view. The view used to back off in step with the ball (above), and at a big
        /// ball's pace its height trailed metres behind the fall of the hill, so a 7.6 m ball filled the same share of
        /// the screen as a 4 m one. Now, from a ball of BallOwnFrom m across (all of it by BallOwnFull m; a small ball
        /// is seen as before), the lens is placed against the snow the ball is rolling down, not level back from it:
        ///   - BallBack + BallBackPer x radius m from the ball's middle, so the ball grows on the screen as it grows
        ///     (about a third of the screen's width at 4 m, half at 7.5 m, more at the cap), whatever its speed;
        ///   - BallOver x its height + BallOverMore m off the snow, measured square to the slope: just over its top,
        ///     so it looms and the way ahead still shows over it;
        ///   - aimed BallAhead m further down the hill per metre of radius and BallAimUp m higher, which puts the ball
        ///     in the lower half of the frame with the run above it;
        ///   - the lens opened by up to BallFov degrees (all of it from a radius of BallFovAt m; never past BallFovMost
        ///     with everything else that widens it);
        ///   - its height following the ball's fall BallEase of the usual time behind, and led by BallLead of what is
        ///     left of that lag.
        /// Never nearer the ball's skin than BallClear m. BallOwn false: the view as it was (the test tools' before).
        /// </summary>
        public static bool BallOwn = true;
        public static float BallOwnFrom = 1.5f, BallOwnFull = 3.5f;
        public static float BallBack = 8.4f, BallBackPer = 1.9f, BallOver = 1.1f, BallOverMore = 1.0f;
        public static float BallAhead = 3f, BallAimUp = 0.3f, BallFov = 7f, BallFovAt = 4f, BallFovMost = 108f;
        public static float BallEase = 0.4f, BallLead = 0.8f, BallClear = 1.5f;
        float ballSlope, ballSlopeVel;
        /// <summary>Where the lens is without the shake (the test tools: how smoothly the view itself moves).</summary>
        public Vector3 Steady { get; private set; }
        Camera cam;
        float speedCam = 5f, yaw, height, fov = 62f, focusVy, camDist = 6f, lookDrop, roll;
        float yawVel, heightVel, distVel, dropVel;   // (the springs' own speeds)
        // how soon each settles (s): the swing onto the rider's line, the height, sliding in front of a trunk and back
        // out again, the look down the slope ahead
        /// <summary>(steerB) How much of the turn the chase camera swings with (of the travel's heading off the run).</summary>
        public static float TravelShare = 0.85f;
        public static float YawEase = 0.12f, HeightEase = 0.13f, DistIn = 0.07f, DistOut = 0.3f, DropEase = 0.3f;
        /// <summary>deg: how far the camera rolls with the edge biting hardest (Rider.Bite). 0 since feel2.</summary>
        public static float BiteRoll = 0f;
        /// <summary>How much of the old roll with a hard carve's lean is kept (1: up to 9 degrees). 0 since feel2.</summary>
        public static float SteerRoll = 0f;
        /// <summary>
        /// treeline: in tight trees the view comes in (TightDist of the distance, never under TightNear m), down
        /// (TightLift of the height, TightClear of what it keeps over the snow), looks further along the way the rider is
        /// going (TightAhead m instead of 12, swung TightTurn of the way onto the line of travel) and opens the lens a
        /// little (TightFov degrees). How tight it is (Tight, 0..1) is how near the trees' crowns come to the rider and
        /// into the line from the lens to the rider, eased in over TightIn s and back out over TightOut s, so it never
        /// snaps. No roll. TightOn: off for the test tools' before.
        /// </summary>
        public static float TightDist = 0.55f, TightNear = 3.4f, TightLift = 0.66f, TightClear = 0.62f, TightAhead = 17f, TightTurn = 0.6f, TightFov = 6f, TightIn = 0.35f, TightOut = 1.4f;
        public static bool TightOn = true;
        /// <summary>Never inside a crown: the lens stops short of the first crown in its line back from the rider
        /// (CrownPad m off it, never nearer the rider than CrownMin m), eased in over CrownIn s and out over CrownOut s.
        /// And in tight trees the lens's near plane is pushed out to TightNearClip m, so a frond brushing it is not drawn.</summary>
        public static float CrownPad = 0.4f, CrownMin = 2.6f, CrownIn = 0.12f, CrownOut = 0.6f, TightNearClip = 0.8f;
        /// <summary>The view through the trees: the firs' foliage nearer the lens than the rider, inside a cone from the lens
        /// round the rider and the middle of the view, is thinned (Fir.hlsl FirSeeThrough: at most 70% of its pixels
        /// dropped, by a fixed screen pattern), so the rider and the way ahead show through and the tree is still there.
        /// The cone's half-angle is what the rider spans from the lens (SeeBody m across) plus SeeMargin radians. Off in
        /// the first-person view, over a crevasse or a burial, and with SeeOn false (the test tools' before).</summary>
        public static float SeeBody = 1.3f, SeeMargin = 0.12f;
        public static bool SeeOn = true;
        static readonly int SeeEyeId = Shader.PropertyToID("_FirSeeEye"), SeeAtId = Shader.PropertyToID("_FirSeeAt"), SeeAheadId = Shader.PropertyToID("_FirSeeAhead");
        float crownDist = 99f, crownVel, nearBase = -1f;

        /// <summary>How far back along the line from the rider (focus) to where the lens would be (`back`, the whole
        /// offset) the lens can go before it enters a tree's crown (m, measured as `dist` is: level back from the rider).</summary>
        float CrownClear(Vector3 eyeFrom, Vector3 back, float dist)
        {
            var forest = TreeBreak.Instance != null ? TreeBreak.Instance.Forest : null;
            if (forest == null) return dist;
            float clear = dist;
            for (int pass = 0; pass < 2; pass++)
            {
                forest.TreesNear(eyeFrom + back * (pass == 0 ? 0.2f : 0.8f), tightTrees);
                foreach (var t in tightTrees)
                {
                    // the line's first metre inside this crown: stepped along it, a tenth at a time
                    for (int i = 2; i <= 10; i++)
                    {
                        float u = i / 10f;
                        if (u * dist >= clear) break;
                        Vector3 q = eyeFrom + back * u;
                        float hq = Vector3.Dot(q - t.at, t.up);
                        if (hq < 0f || hq > t.top) continue;
                        Vector3 o = q - t.at - t.up * hq;
                        if (new Vector2(o.x, o.z).magnitude > Forest.CrownAt(t, hq) + CrownPad) continue;
                        clear = Mathf.Min(clear, Mathf.Max(CrownMin, (u - 0.1f) * dist));
                        break;
                    }
                }
                tightTrees.Clear();
            }
            return clear;
        }
        /// <summary>How tight the trees round the rider are now, as the view has eased onto it (0 open .. 1 tight).</summary>
        public float Tight => tight;
        float tight, tightVel;
        readonly System.Collections.Generic.List<Forest.Tree> tightTrees = new System.Collections.Generic.List<Forest.Tree>();

        /// <summary>
        /// How tight the trees are round the rider now (0..1): the nearest any crown comes to the rider (within 3 m of its
        /// edge is tight), and how far any crown reaches into the line from the lens back to the rider.
        /// </summary>
        float TightNow(Vector3 eye)
        {
            var forest = TreeBreak.Instance != null ? TreeBreak.Instance.Forest : null;
            if (forest == null || rider.Crashed) return 0f;
            Vector3 p = rider.transform.position;
            forest.TreesNear(p, tightTrees);
            float near = 0f, occl = 0f;
            Vector2 a = new Vector2(p.x, p.z), b = new Vector2(eye.x, eye.z), ab = b - a;
            float abl = Mathf.Max(1e-3f, ab.sqrMagnitude);
            foreach (var t in tightTrees)
            {
                Vector2 c = new Vector2(t.at.x, t.at.z);
                float hRider = Vector3.Dot(p - t.at, t.up) + 0.8f;
                float edge = (c - a).magnitude - Forest.CrownAt(t, Mathf.Clamp(hRider, 0f, t.top));
                near = Mathf.Max(near, Mathf.Clamp01((3f - edge) / 3f));
                // into the line of sight: the crown at the height the line passes the tree
                float k = Mathf.Clamp01(Vector2.Dot(c - a, ab) / abl);
                Vector3 on = Vector3.Lerp(p + Vector3.up * 1.1f, eye, k);
                float crown = Forest.CrownAt(t, Mathf.Clamp(Vector3.Dot(on - t.at, t.up), 0f, t.top));
                float d = (a + ab * k - c).magnitude;
                occl = Mathf.Max(occl, Mathf.Clamp01((crown + 0.3f - d) / 1.5f));
            }
            tightTrees.Clear();
            return Mathf.Max(near, occl);
        }

        public static float HardFloor = 0.7f;   // m over the snow under the lens it is never below, eased or not
        public static float FloorEase = 0.15f;  // s: how soon the height it keeps over the snow under it follows that snow (a lip passing under is not a step)
        public static float TrunkSlow = 7f;     // m/s: slower than this it slides in front of a trunk in the way; not at all by twice it
        float floorH, floorVel;
        Vector3 focus;
        bool first = true;

        void Awake() { cam = GetComponent<Camera>(); }

        public void Snap() { first = true; }
        /// <summary>Frame time for the batchmode test tools, where Time.deltaTime is always zero.</summary>
        public static float TestDt;

        void LateUpdate()
        {
            if (rider == null) return;
            if (cam == null) cam = GetComponent<Camera>();
            float dt = TestDt > 0f ? TestDt : Time.deltaTime;
            float s01 = Mathf.Clamp01(rider.Speed / 40f);
            // (snowball) a ball that has grown is looked at from further back and higher, by its size (eased: it grows
            // slowly and shrinks at a hit), so the ball and what is ahead of it both stay in the frame
            ballSeen = first ? rider.BallRadius : Mathf.Lerp(ballSeen, rider.BallRadius, 1f - Mathf.Exp(-dt * 2.5f));
            Vector3 raw = rider.transform.position + Vector3.up * (1.1f + BallLookUp * ballSeen);
            // follow sideways and forwards exactly, but spring the height: the snow is made of flat
            // facets, and following every kink is what made the whole view shudder
            if (first) { focus = raw; focusVy = 0f; }
            focus.x = raw.x; focus.z = raw.z;
            // (snowcam) how much of a big ball's own view is on: none for a small ball or any other ride
            float bw = BallOwn && rider.Snowball ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BallOwnFrom, BallOwnFull, 2f * ballSeen)) : 0f;
            float bEase = Mathf.Lerp(1f, BallEase, bw);
            focus.y = Mathf.SmoothDamp(focus.y, raw.y, ref focusVy, 0.11f * bEase, Mathf.Infinity, Mathf.Max(dt, 1e-4f));

            // look where the rider is going, not just where the board points
            // follow the line you are travelling, part way and a little behind: you see the rider carve
            // across the frame instead of the whole world swinging round with the board
            // (where the run itself swings across the hill, along the run: the part way is measured off that)
            float run = rider.RunNow;
            float wantYaw = rider.Crashed ? yaw : Mathf.Clamp(run + (Mathf.Clamp(rider.TravelHeading, -1.4f, 1.4f) - run) * TravelShare, -1.4f, 1.4f);   // never round to face uphill
            if (first) { yaw = wantYaw; yawVel = 0f; }
            else yaw = Mathf.SmoothDamp(yaw, wantYaw, ref yawVel, YawEase, Mathf.Infinity, Mathf.Max(dt, 1e-4f));
            var f = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));

            // low and close when slow; the faster you go the further back it pulls, to show what is coming
            // (eased both ways, so slowing down or a crash glides it back in rather than snapping)
            // (how tight the trees are, from where the lens was last frame: eased in quickly, out slowly)
            float tightTo = TightOn && !first ? TightNow(transform.position) : 0f;
            if (first) { tight = tightTo; tightVel = 0f; }
            else tight = Mathf.SmoothDamp(tight, tightTo, ref tightVel, tightTo > tight ? TightIn : TightOut, Mathf.Infinity, Mathf.Max(dt, 1e-4f));
            float tk = Mathf.SmoothStep(0f, 1f, tight);
            // (and in tight trees a frond brushing the lens is not drawn: the near plane pushed out a little)
            if (nearBase < 0f) nearBase = cam.nearClipPlane;
            if (!povOn && povBlend <= 0f) cam.nearClipPlane = Mathf.Lerp(nearBase, Mathf.Max(nearBase, TightNearClip), TightOn ? tk : 0f);
            float speedDist = Mathf.Lerp(4.4f, 10.5f, Mathf.SmoothStep(0f, 1f, s01)) * distScale * (1f + BallPull * ballSeen);
            // (snowcam) the big ball's view: back along the snow it is on and up square to it, from the ball's middle
            float ballBack = 0f, ballUp = 0f;
            if (bw > 0f)
            {
                float fall = (Slope.Height(raw.x - f.x * 6f, raw.z - f.z * 6f) - Slope.Height(raw.x + f.x * 6f, raw.z + f.z * 6f)) / 12f;
                fall = Mathf.Clamp(fall, 0f, 1f);
                if (first) { ballSlope = fall; ballSlopeVel = 0f; }
                else ballSlope = Mathf.SmoothDamp(ballSlope, fall, ref ballSlopeVel, 0.3f, Mathf.Infinity, Mathf.Max(dt, 1e-4f));
                float cs = 1f / Mathf.Sqrt(1f + ballSlope * ballSlope), sn = ballSlope * cs;
                float far = (BallBack + BallBackPer * ballSeen) * Mathf.Lerp(1f, distScale, 0.6f);
                float off = ((2f * BallOver - 1f) * ballSeen + BallOverMore) * Mathf.Lerp(1f, heightScale / 0.9f, 0.5f);   // (off the snow, less the radius)
                off = Mathf.Min(off, 0.85f * far);
                float along = Mathf.Sqrt(far * far - off * off);
                ballBack = Mathf.Max(0.2f * far, along * cs - off * sn);
                ballUp = along * sn + off * cs;
                speedDist = Mathf.Lerp(speedDist, ballBack, bw);
            }
            else { ballSlope = 0f; ballSlopeVel = 0f; }
            speedCam = first ? speedDist : Mathf.Lerp(speedCam, speedDist, 1f - Mathf.Exp(-dt * 1.8f));
            // (in tight trees, in closer: on top of the speed's own distance, eased by Tight itself)
            float dist = Mathf.Min(speedCam, Mathf.Max(TightNear, speedCam * Mathf.Lerp(1f, TightDist, tk)));
            // never left behind a tree trunk: slide in front of it, and ease back out after. Looked for along the line
            // from the rider up to where the lens is (level back from the rider, on a steep pitch, it ran into the
            // hill, and every rock and stump just passed pulled the view in), never for what the board rides over, and
            // only at a crawl: at speed a trunk is behind the rider for a frame or two, and the view lurching in and
            // out for it was worse than the trunk
            float slow = 1f - Mathf.Clamp01((rider.Speed - TrunkSlow) / TrunkSlow);
            if (slow > 0f && !first)
            {
                Vector3 back = -f * dist + Vector3.up * (height - focus.y);
                float len = back.magnitude;
                if (len > 0.5f && Physics.SphereCast(focus, 0.35f, back / len, out RaycastHit hit, len, ~0, QueryTriggerInteraction.Ignore) &&
                    hit.collider.GetComponentInParent<Obstacle>() != null && !rider.RidesOver(hit.collider))
                    dist = Mathf.Lerp(dist, Mathf.Max(2.5f, hit.distance * dist / len), slow);
            }
            if (first) { camDist = dist; distVel = 0f; }
            else camDist = Mathf.SmoothDamp(camDist, dist, ref distVel, dist < camDist ? DistIn : DistOut, Mathf.Infinity, Mathf.Max(dt, 1e-4f));
            dist = camDist;
            // (treeline) never inside a crown: short of the first one in the line back to the lens, eased
            {
                float clearTo = TightOn && !first ? CrownClear(focus, -f * dist + Vector3.up * (height - focus.y), dist) : 99f;
                if (first) { crownDist = clearTo; crownVel = 0f; }
                else crownDist = Mathf.SmoothDamp(crownDist, clearTo, ref crownVel, clearTo < crownDist ? CrownIn : CrownOut, Mathf.Infinity, Mathf.Max(dt, 1e-4f));
                dist = Mathf.Min(dist, crownDist);
            }
            if (ballSeen > 0.3f) dist = Mathf.Max(dist, Mathf.Lerp(2.4f + 2.6f * ballSeen, 0f, bw));   // (never in on top of a big ball, in the tightest trees; its own view: kept off it below)
            Vector3 pos = focus - f * dist;
            float hs = Mathf.SmoothStep(0f, 1f, s01);
            float lift = Mathf.Lerp(LiftSlow, LiftFast, hs) * heightScale * Mathf.Lerp(1f, distScale, 0.7f) * Mathf.Lerp(1f, TightLift, tk) * (1f + BallLift * ballSeen);
            float wantH = focus.y + lift;
            // (snowcam: over the ball's middle by its own view's height, led by what its fall leaves the springs behind)
            if (bw > 0f)
            {
                float mid = focus.y - (1.1f + BallLookUp * ballSeen) + ballSeen;
                float lead = Mathf.Min(0f, focusVy) * (0.11f + HeightEase) * bEase * BallLead;
                wantH = Mathf.Lerp(wantH, mid + ballUp + lead, bw);
            }
            // On a steep pitch at speed the camera is far enough back up the hill that the snow under it is higher than
            // the rider-relative height above. It used to sit on a fixed floor there (1.3 m, or the 2.4 m debris floor),
            // the same at every angle setting: pitched down with a wide lens, the bottom of the frame then looked almost
            // straight down at snow three metres away, which perspective blew up and swung about (tracks and craters at
            // the bottom bending away from the rest of the picture). Now it keeps a clear height over the snow under it,
            // set by the angle setting and growing with speed, so the near snow stays well away from the lens.
            float snowUnder = Slope.Height(pos.x, pos.z);
            float floorWant = snowUnder + Mathf.Max(1.3f, Mathf.Lerp(ClearSlow, ClearFast, hs) * heightScale * Mathf.Lerp(1f, TightClear, tk));
            if (first) { floorH = floorWant; floorVel = 0f; }
            else floorH = Mathf.SmoothDamp(floorH, floorWant, ref floorVel, FloorEase, Mathf.Infinity, Mathf.Max(dt, 1e-4f));
            wantH = Mathf.Max(wantH, floorH);
            // ...or inside the avalanche's debris: ride up over it
            if (floor != null) wantH = Mathf.Max(wantH, Slope.Height(pos.x, pos.z) + floor(pos.x, pos.z) + 2.4f);
            if (first) { height = wantH; heightVel = 0f; }
            else height = Mathf.SmoothDamp(height, wantH, ref heightVel, HeightEase * bEase, Mathf.Infinity, Mathf.Max(dt, 1e-4f));
            // (eased, it may lag snow rising under it: never into it)
            if (height < snowUnder + HardFloor) { height = snowUnder + HardFloor; heightVel = Mathf.Max(heightVel, 0f); }
            pos.y = height;
            // (snowcam) never in the ball, nor close enough on its skin to fill the frame with it
            if (ballSeen > 0.3f && BallOwn && rider.Snowball)
            {
                Vector3 c = rider.BallCentre, o = pos - c;
                float least = rider.BallRadius + BallClear, m = o.magnitude;
                if (m < least) { pos = c + (m > 1e-3f ? o / m : Vector3.up) * least; if (pos.y > height) { height = pos.y; heightVel = Mathf.Max(heightVel, 0f); } }
            }
            Steady = pos;

            if (shake > 0f)
            {
                float t = Time.time * 31f;
                pos += new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * shake * 0.5f;
            }

            // aim along the slope ahead, but only part way down it, so the horizon and the far ranges stay in view
            // (in tight trees, further ahead and more along the way the rider is going: the gap they are heading for)
            Vector3 travel = new Vector3(Mathf.Sin(rider.TravelHeading), 0f, Mathf.Cos(rider.TravelHeading));
            Vector3 aimDir = Vector3.Slerp(f, travel, TightTurn * tk).normalized;
            Vector3 ahead = focus + aimDir * (Mathf.Lerp(12f, TightAhead, tk) + BallAhead * ballSeen * bw);
            float drop = Slope.Height(ahead.x, ahead.z) - Slope.Height(focus.x, focus.z);
            if (first) { lookDrop = drop; dropVel = 0f; }
            else lookDrop = Mathf.SmoothDamp(lookDrop, drop, ref dropVel, DropEase, Mathf.Infinity, Mathf.Max(dt, 1e-4f));
            // held up by the snow behind, it aims up by part of that, so the horizon sits where the angle setting puts it
            // instead of the view tipping down at the slope under the lens
            // (capped: off a lift-station lip the rider drops far below a camera still over the lip, and must stay in frame)
            float aimUp = Mathf.Min(Mathf.Max(0f, height - (focus.y + lift)) * HeldUpAim, HeldUpAimMax);
            Vector3 look = ahead + Vector3.up * (lookDrop * 0.55f - 0.6f + aimUp + BallAimUp * ballSeen * bw);
            if (peek > 0.001f)
            {
                // the rider went into a crevasse: lean out over the edge and look straight down after them
                float k = Mathf.SmoothStep(0f, 1f, peek);
                // from over the crevasse's middle line, backed off up it (from over a lip, its white top looked like a
                // pillar standing straight down the ice wall)
                Vector3 over = peekAt, back = f;
                if (Course.CrevasseNear(peekAt.x, peekAt.z, 4f, out var cv))
                {
                    over = Course.CrevasseMiddle(cv, peekAt);
                    back = new Vector3(cv.dx, 0f, cv.dz) * (cv.dz < 0f ? -1f : 1f);   // along it, from its uphill end
                }
                Vector3 rim = new Vector3(over.x, Mathf.Max(focus.y, Slope.Height(over.x, over.z) + 1f), over.z);
                pos = Vector3.Lerp(pos, rim - back * 1.8f + Vector3.up * 3.2f, k);
                look = Vector3.Lerp(look, peekAt, k);
            }
            if (hold > 0.001f)
            {
                // buried: rise and stand off to one side, uphill of the pile, looking down on it with the
                // settling cloud rolling on beyond
                float k = Mathf.SmoothStep(0f, 1f, hold);
                Vector3 stand = holdAt + new Vector3(4.5f, 0f, -8.5f);
                stand.y = Mathf.Max(holdAt.y, Slope.Height(stand.x, stand.z) + (floor != null ? floor(stand.x, stand.z) : 0f)) + 5.5f;
                pos = Vector3.Lerp(pos, stand, k);
                look = Vector3.Lerp(look, holdAt + new Vector3(0f, 0.4f, 3f), k);
            }
            // bank with a hard carve: nothing on gentle turns, up to about 9 degrees on a full-edge turn at speed
            float hard = Mathf.Clamp01((Mathf.Abs(rider.Lean) - 0.3f) / 0.42f) * Mathf.Clamp01((rider.Speed - 8f) / 17f);
            // (feel2: no roll with the steering at all, neither with the lean nor with the edge's bite: the playtest found
            // it bothersome. The horizon stays level; the bite is felt in the spray, the sound and the body)
            float wantRoll = (rider.Crashed || rider.Airborne || peek > 0.001f || hold > 0.001f ? 0f : -Mathf.Sign(rider.Lean) * 9f * hard * hard) * SteerRoll;
            if (!rider.Crashed && !rider.Airborne && peek <= 0.001f && hold <= 0.001f) wantRoll -= Mathf.Sign(rider.LateralAccel) * BiteRoll * rider.Bite * Mathf.Clamp01((rider.Speed - 6f) / 10f);
            roll = first ? wantRoll : Mathf.Lerp(roll, wantRoll, 1f - Mathf.Exp(-dt * 3f));
            Quaternion rot = Quaternion.LookRotation(look - pos, Vector3.up) * Quaternion.Euler(0f, 0f, roll);

            float wantFov = Mathf.Lerp(80f, 94f, s01 * s01) + extraFov + (rider.BoostTime > 0f ? 8f : 0f) + TightFov * tk;   // a wide-angle lens (a little wider in tight trees)
            // (snowcam: a little wider the bigger the ball, the weight of it)
            if (bw > 0f) wantFov = Mathf.Max(wantFov, Mathf.Min(BallFovMost, wantFov + BallFov * bw * Mathf.SmoothStep(0f, 1f, ballSeen / BallFovAt)));
            fov = first ? wantFov : Mathf.Lerp(fov, wantFov, 1f - Mathf.Exp(-dt * 2f));
            float view = fov;
            // first person, over the chase view worked out above (which keeps running underneath, so handing back is seamless)
            if (pov || povBlend > 0f) StepPov(dt, s01, ref pos, ref rot, ref view);
            transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = view;
            // the view through the trees (SeeOn)
            float see = SeeOn && peek <= 0.001f && hold <= 0.001f ? 1f - Pov : 0f;
            float toRider = Vector3.Distance(pos, raw);
            Shader.SetGlobalVector(SeeEyeId, new Vector4(pos.x, pos.y, pos.z, see));
            Shader.SetGlobalVector(SeeAtId, new Vector4(raw.x, raw.y, raw.z, Mathf.Atan(SeeBody / Mathf.Max(toRider, 1f)) + SeeMargin));
            Shader.SetGlobalVector(SeeAheadId, new Vector4(look.x, look.y, look.z, 0f));
            lastRider = rider.transform.position; haveLast = true;
            first = false;
        }

        /// <summary>The first-person view for this frame, blended over the chase view's place, direction and lens.</summary>
        void StepPov(float dt, float s01, ref Vector3 pos, ref Quaternion rot, ref float view)
        {
            bool flipping = rider.Airborne && rider.TrickName != null && Mathf.Abs(rider.TrickFlip) > 0.01f;
            bool want = pov && rider.Running && !rider.Crashed && !flipping && peek <= 0.001f && hold <= 0.001f && !rider.Snowball;   // (a snowball has no head to look out of: the chase view)
            // the hand-over runs on the real clock: it still glides through a crash's slow motion, and a change made
            // in the pause menu shows behind it
            float rdt = TestDt > 0f ? TestDt : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool begin = povBlend <= 0f;   // coming in from the chase view: nothing of the last time is carried over
            povBlend = first ? (want ? 1f : 0f) : Mathf.MoveTowards(povBlend, want ? 1f : 0f, rdt / Mathf.Max(0.01f, want ? PovBlendIn : PovBlendOut));
            if (povBlend > 0f != povOn)
            {
                povOn = povBlend > 0f;
                if (povOn) { nearChase = cam.nearClipPlane; cam.nearClipPlane = PovNear; }
                else cam.nearClipPlane = nearChase;
            }
            if (body != null) body.SetPovHead(povBlend > PovHideHead && !rider.Crashed);
            if (!povOn) { if (lensFx != null) lensFx.Blur = 0f; return; }
            float k = Mathf.SmoothStep(0f, 1f, povBlend);

            // where the head is over the board: read from the body as it was drawn last frame (the body is posed
            // after this camera), and followed on a spring, never copied: the bones jiggle and the snow under the
            // board is made of facets. Held where it was through a fall or a flip, when the head goes its own way.
            Vector3 rp = rider.transform.position;
            Vector3 off = begin ? Vector3.up * PovHeadHeight : povOff;
            Transform head = body != null ? body.PovHead : null;
            if (head == null) off = Vector3.up * PovHeadHeight;
            else if (haveLast && !rider.Crashed && !flipping)
            {
                Vector3 o = head.position - lastRider;
                if (o.y > 0.1f && o.sqrMagnitude < 2.5f * 2.5f) off = o;   // (not a frame the rider was moved in)
            }
            povOff = begin ? off : Vector3.Lerp(povOff, off, 1f - Mathf.Exp(-dt * PovFollow));

            // along the line of travel, a little into the turn; never round to face uphill
            float lead = rider.Airborne ? 0f : Mathf.Clamp(rider.YawRate * PovLead, -PovLeadMax * Mathf.Deg2Rad, PovLeadMax * Mathf.Deg2Rad);
            float wantYaw = rider.Crashed ? povYaw : Mathf.Clamp(rider.TravelHeading + lead, -1.5f, 1.5f);
            povYaw = begin ? wantYaw : Mathf.Lerp(povYaw, wantYaw, 1f - Mathf.Exp(-dt * PovYawRate));
            // tipped down from the slope ahead (the chase view's own eased reading of it, over the next 12 m)
            float slope = Mathf.Clamp(Mathf.Atan2(-lookDrop, 12f) * Mathf.Rad2Deg, -10f, 45f);
            float air = rider.Airborne ? Mathf.Clamp01(rider.AboveGround / 4f) : 0f;
            float wantPitch = Mathf.Clamp(PovPitch + slope * PovSlopeFollow + PovAirPitch * air, 0f, 65f);
            povPitch = begin ? wantPitch : Mathf.Lerp(povPitch, wantPitch, 1f - Mathf.Exp(-dt * PovPitchRate));
            // rolling with the lean, as the head does (level in the air)
            float wantRoll = rider.Airborne || rider.Crashed ? 0f
                : Mathf.Clamp(-rider.Lean * Mathf.Rad2Deg * PovRoll, -PovRollMax, PovRollMax) * Mathf.Clamp01((rider.Speed - 3f) / 8f);
            povRoll = begin ? wantRoll : Mathf.Lerp(povRoll, wantRoll, 1f - Mathf.Exp(-dt * PovRollRate));

            float yawDeg = povYaw * Mathf.Rad2Deg;
            Quaternion eyeRot = Quaternion.Euler(povPitch, yawDeg, povRoll);
            povAhead = Quaternion.Euler(slope * PovSlopeFollow, yawDeg, 0f) * Vector3.forward;
            if (shake > 0f)
            {
                // a tremble of the view rather than of its place: the body is a hand's width from the lens
                float t = Time.time * 31f;
                eyeRot *= Quaternion.Euler((Mathf.PerlinNoise(t, 0.3f) - 0.5f) * shake * PovShake, (Mathf.PerlinNoise(0.7f, t) - 0.5f) * shake * PovShake, 0f);
            }
            // on the rider's own place (its height sprung, as the chase view's is), at the eyes, a little ahead of the face
            Vector3 flat = new Vector3(Mathf.Sin(povYaw), 0f, Mathf.Cos(povYaw));
            Vector3 eye = new Vector3(rp.x, focus.y - 1.1f, rp.z) + povOff + Vector3.up * PovEyeUp + flat * PovEyeForward;
            float ground = Slope.Height(eye.x, eye.z) + (floor != null ? Mathf.Max(0f, floor(eye.x, eye.z)) : 0f);
            eye.y = Mathf.Max(eye.y, ground + PovGround);

            float wantFov = Mathf.Min(PovFovMax, PovFov + PovFovSpeed * s01 * s01 + extraFov * PovLensScale + (rider.BoostTime > 0f ? PovFovBoost : 0f));
            povFov = begin ? wantFov : Mathf.Lerp(povFov, wantFov, 1f - Mathf.Exp(-dt * 2f));

            pos = Vector3.Lerp(pos, eye, k);
            rot = Quaternion.Slerp(rot, eyeRot, k);
            view = Mathf.Lerp(view, povFov, k);

            // the streaks run out from the point on screen you are travelling toward
            if (lensFx != null)
            {
                Vector2 centre = new Vector2(0.5f, 0.5f);
                Vector3 v = rider.Velocity;
                if (v.sqrMagnitude > 4f)
                {
                    Vector3 d = Quaternion.Inverse(rot) * v.normalized;
                    float th = Mathf.Tan(view * 0.5f * Mathf.Deg2Rad);
                    if (d.z > 0.2f)
                        centre = new Vector2(Mathf.Clamp(0.5f + 0.5f * d.x / (d.z * th * Mathf.Max(0.1f, cam.aspect)), 0.2f, 0.8f),
                                             Mathf.Clamp(0.5f + 0.5f * d.y / (d.z * th), 0.2f, 0.8f));
                }
                lensFx.BlurCentre = centre;
                lensFx.Blur = PovBlur * k * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PovBlurFrom, PovBlurFull, rider.Speed));
            }
        }

        // switched off (the camp takes the camera over): the chase view's clip plane, the head and a clear lens back
        void OnDisable()
        {
            if (povOn && cam != null) cam.nearClipPlane = nearChase;
            povOn = false; povBlend = 0f;
            if (body != null) body.SetPovHead(false);
            if (lensFx != null) lensFx.Blur = 0f;
            Shader.SetGlobalVector(SeeEyeId, Vector4.zero);   // (no thinning for whoever has the camera now)
        }
    }
}
