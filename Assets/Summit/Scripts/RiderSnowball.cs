using System.Collections.Generic;
using UnityEngine;

namespace Summit
{
    /// <summary>
    /// (snowball) The snowball's own physics, on top of the one carving model (RiderMove.cs) as the other fun rides
    /// are (RiderVehicle.cs): its size, how it grows, how its size changes the feel, and what it does to what it meets.
    /// The rules and their numbers are Snowball.cs's; nothing here applies to any other ride.
    ///
    /// The physics still rides the board's small sphere (Rider.R) on the snow: that is where the ball touches. The
    /// ball itself is a sphere of its own radius sitting on that point, and each step, before it moves, it looks for
    /// what that sphere is about to touch (BallStep): a tree, a rock, a person, an animal, a snow gun, a windfall, a
    /// rail or a box, a building. Big enough for it (Snowballs.Breaks) the thing goes down and the ball rolls on, a
    /// little slower and a share of its snow lighter; too small, or into something that never breaks, it loses more
    /// and bounces off. Signs, fences, banners and poles go down to any ball (Breakables). The board's own meeting
    /// rules (RiderRideOver: glance, crash) are not used: a snowball never crashes into anything, it only bursts when
    /// it has got too small (a fall, as the game counts any other: tap, and a new small ball rolls on).
    /// </summary>
    public partial class Rider
    {
        /// <summary>Rolling as a snowball (Ride.cs's SNOWBALL).</summary>
        public bool Snowball => Ride == RideKind.Snowball;
        float ballArea = 0.25f;   // the diameter squared (m²): what grows by the metre
        /// <summary>The ball's diameter and radius (m); 0 on any other ride.</summary>
        public float BallDiameter => Snowball ? Mathf.Sqrt(ballArea) : 0f;
        public float BallRadius => 0.5f * BallDiameter;
        /// <summary>Where the ball's middle is (the board's sphere is where it touches the snow).</summary>
        public Vector3 BallCentre => (rb != null ? rb.position : transform.position) + Vector3.up * (BallRadius - R);
        /// <summary>This run: the biggest it has been (m), the fastest (m/s), what it knocked down, what it was too small for, how often it burst.</summary>
        public float BallBiggest { get; private set; }
        public float BallFastest { get; private set; }
        public int BallBroken { get; private set; }
        public int BallBlocked { get; private set; }
        public int BallBursts { get; private set; }
        /// <summary>The different kinds of thing knocked down this run.</summary>
        public int BallKinds => ballKinds.Count;
        /// <summary>
        /// It met something: what, where, whether that went down, the share of itself it lost, and the points paid.
        /// </summary>
        public System.Action<BallHit, Vector3, bool, float, int> BallStruck;
        /// <summary>A hard landing shook snow off it: the share lost.</summary>
        public System.Action<float> BallShed;
        /// <summary>It got too small and burst (where), before the fall is raised (Crash, "Burst").</summary>
        public System.Action<Vector3> BallBurst;
        /// <summary>The last thing a hit did not pay or cost for (the test tools: there should never be one).</summary>
        public string BallFreeHit { get; private set; }

        readonly HashSet<BallHit> ballKinds = new HashSet<BallHit>();
        readonly HashSet<int> ballGone = new HashSet<int>();     // park features knocked down this run
        readonly HashSet<int> ballBonked = new HashSet<int>();   // and those it was too small for (once each)
        Collider[] ballNear = new Collider[96];   // (grown, and the look made again, whenever it comes back full: BallStep)
        /// <summary>What the ball looks for what it meets in: everything but the crevasses' ice and the rails' and boxes'
        /// own solids (CourseDressing.IceLayer: no Obstacle on them, so they only took up room). The terrain has no
        /// colliders at all (the snow is Slope's heights).</summary>
        public const int BallMask = ~(1 << CourseDressing.IceLayer);
        RideFeel ballOwnFeel;
        /// <summary>The snowball's numbers, the rider's own copy: BallFeel changes them by its size each step, and the
        /// ride's shared ones (Rides.Of) stay as they are.</summary>
        RideFeel BallOwnFeel() => ballOwnFeel ??= Rides.Of(RideKind.Snowball).Copy();
        /// <summary>The run is over (through the finish, rolling on behind the end screen, or ended): the ball meets
        /// nothing, grows no more, pays nothing and is never bogged down. Set by the game at its end; a new run clears it.</summary>
        public bool BallRunOver;
        readonly List<Course.Feature> ballFeats = new List<Course.Feature>();
        float ballGrace, ballClock, ballStill;
        /// <summary>Slower than StillSpeed (m/s) for StillFor s on end, the ball is bogged down and falls apart.</summary>
        public const float StillSpeed = 0.8f, StillFor = 5f;
        int ballMilestone, ballSpeedStep;
        Collider ballLastBlock;
        public const string BurstCause = "Burst";

        void BallReset()
        {
            ballArea = Snowballs.StartDiameter * Snowballs.StartDiameter;
            BallBiggest = Snowballs.StartDiameter; BallFastest = 0f; BallBroken = 0; BallBlocked = 0; BallBursts = 0; BallFreeHit = null;
            BallRunOver = false;
            ballKinds.Clear(); ballGone.Clear(); ballBonked.Clear(); ballGrace = 0f; ballClock = 0f; ballStill = 0f; ballMilestone = 0; ballSpeedStep = 0; ballLastBlock = null;
            lastPersonId = -1; lastPersonAt = -9f;
            if (Snowball) BallFeel();
        }

        /// <summary>Up again after a burst: a new small ball.</summary>
        void BallReform()
        {
            ballArea = Snowballs.StartDiameter * Snowballs.StartDiameter;
            ballGrace = 1.2f; ballStill = 0f;
        }

        /// <summary>The test tools: a ball this big, now.</summary>
        public void SetBall(float diameter)
        {
            ballArea = Mathf.Clamp(diameter, 0.05f, Snowballs.MaxDiameter) * Mathf.Clamp(diameter, 0.05f, Snowballs.MaxDiameter);
            BallBiggest = Mathf.Max(BallBiggest, diameter);
            if (Snowball) BallFeel();
        }

        /// <summary>
        /// The feel from the size: light and quick to turn small; big, it answers late, turns wide, drifts on, runs
        /// faster flat out, hops less and has little say in the air (the ride's own numbers, Ride.cs, set each step).
        /// </summary>
        void BallFeel()
        {
            float t = Mathf.Clamp01(Mathf.InverseLerp(Snowballs.StartDiameter, Snowballs.HeavyAt, BallDiameter) * Snowballs.Heaviness);
            // (ridetune) what the TUNE tab has put on the snowball's own numbers goes on at every size
            var now = Rides.Of(RideKind.Snowball); var was = Rides.Shipped((int)RideKind.Snowball);
            feel.TurnResponse = Mathf.Lerp(1.35f, 0.4f, t) * (now.TurnResponse / was.TurnResponse);
            feel.TurnRate = Mathf.Lerp(1.05f, 0.55f, t) * (now.TurnRate / was.TurnRate);
            feel.Grip = Mathf.Lerp(0.85f, 0.5f, t) * (now.Grip / was.Grip);
            feel.TopSpeed = Mathf.Lerp(0.92f, 1.1f, t) * (now.TopSpeed / was.TopSpeed);
            feel.Pop = Mathf.Lerp(1f, 0.7f, t) * (now.Pop / was.Pop);
            feel.AirControl = Mathf.Lerp(0.8f, 0.3f, t) * (now.AirControl / was.AirControl);
            feel.SkidAt = now.SkidAt; feel.SkidBrake = now.SkidBrake; feel.Coast = now.Coast;
            feel.JumpAssist = now.JumpAssist; feel.Spin = now.Spin; feel.Flip = now.Flip;
        }

        /// <summary>The ball loses this share of its snow (0..1, before Snowballs.LossScale). Too small after it, it bursts.</summary>
        void BallLose(float share)
        {
            if (InvincibleTime > 0f || BallRunOver) return;   // (the star: nothing takes any of it; nor anything once the run is over)
            share = Mathf.Clamp01(share * Snowballs.LossScale);
            // (its snow goes with the cube of its diameter: the diameter squared with the two-thirds power of what is left)
            ballArea *= Mathf.Pow(1f - share, 2f / 3f);
            if (BallDiameter < Snowballs.BurstDiameter && !Crashed)
            {
                BallBursts++;
                BallBurst?.Invoke(BallCentre);
                DoCrash(BurstCause);
            }
        }

        /// <summary>Down from an air: a hard landing shakes snow off it (a slam a lot of it).</summary>
        void BallLanded(float impact)
        {
            if (!Snowball || impact <= 14f) return;
            float share = Mathf.Min(0.08f, (impact - 14f) * 0.006f);
            BallShed?.Invoke(share);
            BallLose(share);
        }

        /// <summary>
        /// One step of being a snowball, before the step moves it: the feel for its size, the snow it picks up, the
        /// sizes and speeds that pay, and whatever its sphere is about to touch. Hands back the velocity to go on with.
        /// </summary>
        Vector3 BallStep(float dt, Vector3 p, Vector3 v)
        {
            BallFeel();
            if (BallRunOver) return v;   // (past the end: only rolling on out, as it is)
            ballClock += dt;
            ballGrace -= dt;
            float flat = Mathf.Sqrt(v.x * v.x + v.z * v.z);
            // ---- it grows with the distance rolled on snow (nothing in the air, on rock, on a roof, in the slide's debris)
            if (!Airborne && !Grinding && !OnRock && roofUnder == null && Undercut <= 0f)
                ballArea = Mathf.Min(Snowballs.MaxDiameter * Snowballs.MaxDiameter, ballArea + Snowballs.GrowRate * Snowballs.Growth(Underfoot) * flat * dt);
            float d = BallDiameter, r = 0.5f * d;
            // bogged down: a ball that has all but stopped and stays stopped (a hollow it cannot roll out of, wedged where
            // nothing gives) falls apart where it sits, as a burst: a fall, and the new ball is set down clear (Recover)
            ballStill = !Airborne && flat < StillSpeed ? ballStill + dt : 0f;
            if (ballStill > StillFor) { ballStill = 0f; BallBursts++; BallBurst?.Invoke(BallCentre); DoCrash(BurstCause); return v; }
            if (d > BallBiggest) BallBiggest = d;
            if (flat > BallFastest) BallFastest = flat;
            while (ballMilestone < Snowballs.Milestones.Length && d >= Snowballs.Milestones[ballMilestone])
            {
                float m = Snowballs.Milestones[ballMilestone++];
                Emit(Snowballs.MilestoneName(m), Snowballs.MilestonePoints(m), LinkKind.Bonus);
            }
            while (ballSpeedStep < Snowballs.Speeds.Length && flat * 3.6f >= Snowballs.Speeds[ballSpeedStep])
            {
                int kmh = Snowballs.Speeds[ballSpeedStep++];
                Emit(kmh + " km/h", Snowballs.SpeedPoints(kmh), LinkKind.Bonus);
            }

            // ---- what the ball is about to touch
            Vector3 c = p + Vector3.up * (r - R), c2 = c + v * dt;
            float reachR = Mathf.Max(r * 0.94f, R);
            int k = Physics.OverlapCapsuleNonAlloc(c, c2, reachR, ballNear, BallMask, QueryTriggerInteraction.Ignore);
            // (full: there may be more it did not hand back, and which it left out would be the physics' choice. Room for
            // twice as many, and the look again)
            while (k == ballNear.Length && ballNear.Length < 4096)
            {
                ballNear = new Collider[ballNear.Length * 2];
                k = Physics.OverlapCapsuleNonAlloc(c, c2, reachR, ballNear, BallMask, QueryTriggerInteraction.Ignore);
            }
            for (int i = 0; i < k && !Crashed; i++)
            {
                var col = ballNear[i];
                if (col == null || !col.enabled || col == ownCol || (col.attachedRigidbody != null && col.attachedRigidbody == rb)) continue;
                var ob = col.GetComponentInParent<Obstacle>();
                if (ob == null || ob.roof || RidesOver(col)) continue;
                Vector3 at = Obstacle.Nearest(col, c);
                if (ob.person != null) { if (ballGrace <= 0f && invulnerable <= 0f) v = BallMeetsPerson(ob, col, at, v); continue; }
                BallHit kind = BallKindOf(ob, col, out bool forest);
                bool breaks = Snowballs.Breaks(kind, d);
                // just bounced off something, just re-formed, or still beside what it last bounced off: nothing is
                // paid or lost, and it slides along whatever it touches (never pressed into it, never through it)
                if (ballGrace > 0f || invulnerable > 0f || (!breaks && col == ballLastBlock && ballGrace > -0.6f))
                {
                    Vector3 off = c - at; off.y = 0f;
                    if (off.sqrMagnitude > 1e-6f) v = Slide(v, off);
                    continue;
                }
                if (breaks)
                {
                    // down it goes: the forest's trees and rocks and the animals as an invincible rider smashes them
                    // (Smashed: the game topples, shatters, bowls); the rest are SnowballWreck's
                    Vector3 was = v;
                    if (forest || ob.always) { if (!Smash(ob, col)) continue; }
                    else BallKnock(ob, kind, at, was);
                    v = BallHitDone(kind, true, at, v);
                }
                else
                {
                    ballLastBlock = col;
                    Vector3 n = c - at; n.y = 0f;
                    v = BallBounce(v, n);
                    v = BallHitDone(kind, false, at, v);
                    break;
                }
            }
            if (Crashed) return v;

            // ---- the park's boxes and rails and the lines' logs: no solids of their own for a board, so by their lines
            if (ballGrace <= 0f && invulnerable <= 0f && (Course.At(p.z) == Course.Section.Park || Course.At(p.z + 10f) == Course.Section.Park || Lines.JibNear(p.z)))
            {
                Course.FeaturesNear(p.z, ballFeats);
                for (int i = 0; i < ballFeats.Count && !Crashed; i++)
                {
                    var f = ballFeats[i];
                    if (Windfall.Is(f.id) || f.id >= Roofs.IdBase || ballGone.Contains(f.id) || ballBonked.Contains(f.id)) continue;   // (a windfall has solids: above)
                    Vector3 ab = f.b - f.a;
                    float len = ab.magnitude;
                    if (len < 0.1f) continue;
                    float s = Mathf.Clamp(Vector3.Dot(c - f.a, ab / len), 0f, len);
                    Vector3 on = Course.FeaturePoint(f, s / len);
                    float reach = r + f.halfWidth;
                    if ((c - on).sqrMagnitude > reach * reach) continue;
                    BallHit kind = f.kind == Course.Kind.Box ? BallHit.Box : f.kind == Course.Kind.Rail ? BallHit.Rail : BallHit.Log;
                    if (kind != BallHit.Log) GrindStart?.Invoke(f);   // (it counts as that rail or box for the day's missions, and rings as one; a log is neither)
                    if (Snowballs.Breaks(kind, d))
                    {
                        ballGone.Add(f.id);
                        SnowballWreck.Instance?.Knock(f, kind, on, v);
                        v = BallHitDone(kind, true, on, v);
                    }
                    else
                    {
                        // too small for it: knocked aside off it, once
                        ballBonked.Add(f.id);
                        Vector3 side = c - on; side.y = 0f;
                        if (side.sqrMagnitude < 1e-4f) side = new Vector3(v.z, 0f, -v.x);
                        v += side.normalized * 3f;
                        v = BallHitDone(kind, false, on, v * 0.85f);
                    }
                }
            }
            return v;
        }

        static readonly List<Collider> ballOwn = new List<Collider>();
        /// <summary>
        /// Something that is no forest tree, rock or animal goes down: its own solids off (not those of anything with an
        /// Obstacle of its own under it: a windfall's planted firs stand until they are hit themselves) and SnowballWreck
        /// hides it and throws its pieces.
        /// </summary>
        void BallKnock(Obstacle ob, BallHit kind, Vector3 at, Vector3 v)
        {
            ob.OwnColliders(ballOwn);
            foreach (var oc in ballOwn) oc.enabled = false;
            ballOwn.Clear();
            SnowballWreck.Instance?.Knock(ob, kind, at, v);
        }

        /// <summary>A park feature the ball has knocked down this run (nothing left to slide).</summary>
        public bool BallWrecked(int featureId) => ballGone.Contains(featureId);

        /// <summary>What kind of thing this solid is to a snowball; forest: one of the forest's own trees or rocks.</summary>
        BallHit BallKindOf(Obstacle ob, Collider col, out bool forest)
        {
            forest = false;
            if (ob.always) return BallHit.Animal;
            switch (ob.label)
            {
                case "Tree":
                {
                    if (ob.standHeight > 0f) return Snowballs.TreeKind(ob.standHeight);   // (a fir planted by a windfall: by its height, as the forest's)
                    var woods = col.GetComponentInParent<Forest>();
                    if (woods == null || !woods.TreeOf(col, out var t)) return BallHit.Solid;   // (a windfall's standing snag, the start's tape trees)
                    forest = true;
                    return Snowballs.TreeKind(t.top);
                }
                case "Rock":
                    forest = col.GetComponentInParent<Forest>() != null;
                    return forest ? BallHit.Boulder : BallHit.Solid;   // (a crag is the mountain)
                case "Hydrant": return BallHit.Hydrant;
                case "Snow Gun": return BallHit.SnowGun;
                case "Log": return BallHit.Log;
                case "Ski rack": return BallHit.SkiRack;
                case "Wind fence": return BallHit.WindFence;
                case "Lamp post!": return BallHit.LampPost;
                default: return BallHit.Solid;
            }
        }

        /// <summary>What this solid would be to a snowball (the test tools, and anything that wants to say before the hit); false if it is nothing it can meet.</summary>
        public bool BallKindFor(Collider col, out BallHit kind)
        {
            kind = BallHit.Solid;
            if (col == null || !col.enabled) return false;
            var ob = col.GetComponentInParent<Obstacle>();
            if (ob == null || ob.roof) return false;
            kind = ob.person != null ? BallHit.Person : BallKindOf(ob, col, out _);
            return true;
        }

        /// <summary>Into someone: bowled over, thrown on and up (their own fall: MountainRiders, LiftEnds), and the ball rolls on.</summary>
        Vector3 BallMeetsPerson(Obstacle ob, Collider col, Vector3 at, Vector3 v)
        {
            int who = ob.person.IdOf(col);
            if (who == lastPersonId && ballClock - lastPersonAt < 0.8f) { lastPersonAt = ballClock; return v; }
            lastPersonId = who; lastPersonAt = ballClock;
            Vector3 theirs = ob.person.VelocityOf(col), rel = v - theirs;
            float closing = new Vector3(rel.x, 0f, rel.z).magnitude;
            if (closing < PersonHitMin) return v;
            // (nobody went down: the camp's own people, someone already down, nobody there to throw. Nothing paid)
            if (!ob.person.Knock(col, theirs + new Vector3(rel.x, 0f, rel.z) * 0.85f + Vector3.up * Mathf.Min(6f, 1.5f + 0.15f * closing), at)) return v;
            PeopleHit++; RunOverCount++;
            return BallHitDone(BallHit.Person, true, at, v);
        }

        /// <summary>Too small for it, or it never breaks: back off it, most of the speed gone, and clear of everything for a moment.</summary>
        Vector3 BallBounce(Vector3 v, Vector3 normal)
        {
            Vector3 nb = new Vector3(normal.x, 0f, normal.z);
            if (nb.sqrMagnitude < 1e-4f) nb = -new Vector3(v.x, 0f, v.z);
            if (nb.sqrMagnitude < 1e-4f) nb = Vector3.back;
            nb.Normalize();
            float vn = Vector3.Dot(v, nb);
            if (vn < 0f) v -= nb * vn * 1.5f;
            v *= 0.6f;
            // (and a shove clear of it, so the next step is not still against it)
            v += nb * 1.5f;
            if (v.x * v.x + v.z * v.z > 1f) Heading = Mathf.Clamp(Mathf.Atan2(v.x, v.z), -MaxHeading, MaxHeading);
            ballGrace = 0.45f;
            return v;
        }

        /// <summary>The hit's toll and its pay: points first (a hit that bursts the ball loses them with the combo), then the snow.</summary>
        Vector3 BallHitDone(BallHit kind, bool broke, Vector3 at, Vector3 v)
        {
            float d = BallDiameter;
            float share = Snowballs.Loss(kind, broke);
            int pts = broke ? Snowballs.Points(kind, d) : 0;
            if (broke) BallBroken++; else BallBlocked++;
            if (share <= 0f && pts <= 0) BallFreeHit = kind.ToString();
            HitPoint = at;
            if (pts > 0) Emit(Snowballs.Of(kind).name, pts, LinkKind.Smash);
            if (broke && ballKinds.Add(kind) && ballKinds.Count >= 2) Emit(Snowballs.VarietyName(ballKinds.Count), Snowballs.VarietyPoints(ballKinds.Count), LinkKind.Bonus);
            BallStruck?.Invoke(kind, at, broke, share * Snowballs.LossScale, pts);
            if (broke) v *= 1f - 0.6f * share;   // (through it: a little of the speed with the snow)
            BallLose(share);
            return v;
        }

        /// <summary>
        /// A sign, a fence, a banner or a pole in the ball's way (Breakables asks): any ball takes it down. The toll and
        /// the pay, as for anything else.
        /// </summary>
        public void BallBreaks(Breakable.Kind what, Vector3 at)
        {
            if (!Snowball || !Running || Crashed || BallRunOver || rb == null) return;
            BallHit kind = what == Breakable.Kind.Sign ? BallHit.Sign : what == Breakable.Kind.Fence ? BallHit.Fence : what == Breakable.Kind.Banner ? BallHit.Banner : BallHit.Flag;
            BallHitDone(kind, true, at, rb.linearVelocity);   // (what it costs in speed is Breakables': Breakthrough)
        }
    }
}
