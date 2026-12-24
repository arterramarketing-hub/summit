using UnityEngine;

namespace Summit
{
    /// <summary>
    /// (mtbtricks) The mountain bike's air tricks that are posed here in the game, not in clips (BikeTricks, Ride.cs: from
    /// the One-Hander on; the first five are RiderBodyBike's clips, which this leaves as they were).
    ///
    /// A trick is a BikeTrickPose: what the bike does (turned about BikePivot, moved, the bar turned, something going
    /// round), what the body does over it (the hips moved, the body turned at the hips, the back bent, the head turned),
    /// and where each hand and foot goes: at home (the grip, the pedal, wherever the bike has taken them), off the
    /// shoulder or the hip (a hand thrown out, a leg kicked), or at a point of the bike or of its fork (the saddle, over
    /// the bar). Everything is in the bike's own frame before it is turned (x its right, y up, z its nose), points of the
    /// bike in the tool's axes (MakeRidesBike: x its left, y back, z up) so they can be read off the tool's numbers.
    ///
    /// Each trick has a weight that eases to how far the rider is into it (Rider.GrabPose; a trick going round is kept
    /// whole until it is home: Rider.BikeWhirl), so a tap that goes on to another trick fades one into the next.
    ///  - BikeHold, before the hero's layer: the weights, the bike turned and moved, the bar, the hands' holds.
    ///  - BikeTrickLayer, after it: the body moved over the bike, then every limb to its place by two-bone IK
    ///    (HeroRig.ArmTo / LegTo), the hands and feet turned with what they are on.
    /// With no posed trick in (on the snow, in a clip's trick) BikeTrickLayer does nothing at all.
    /// </summary>
    public partial class RiderBody
    {
        enum LimbTo : byte { Home, Body, Bike, Fork, Clip }
        struct BikeLimb
        {
            public LimbTo to; public Vector3 at, pole;
            public bool Poled => pole.sqrMagnitude > 1e-6f;
        }
        /// <summary>Off the shoulder (a hand) or the hip (a foot): right, up, forward (m); the elbow's or knee's way after.</summary>
        static BikeLimb Off(float x, float y, float z, float px = 0f, float py = 0f, float pz = 0f) => new BikeLimb { to = LimbTo.Body, at = new Vector3(x, y, z), pole = new Vector3(px, py, pz) };
        /// <summary>At a point of the bike (the tool's axes: x its left, y back, z up).</summary>
        static BikeLimb OnBike(float tx, float ty, float tz, float px = 0f, float py = 0f, float pz = 0f) => new BikeLimb { to = LimbTo.Bike, at = new Vector3(tx, ty, tz), pole = new Vector3(px, py, pz) };
        /// <summary>At a point of the fork and bar (the tool's axes, the bar straight): it goes round with the bar.</summary>
        static BikeLimb OnFork(float tx, float ty, float tz, float px = 0f, float py = 0f, float pz = 0f) => new BikeLimb { to = LimbTo.Fork, at = new Vector3(tx, ty, tz), pole = new Vector3(px, py, pz) };
        static BikeLimb Poled(float px, float py, float pz) => new BikeLimb { to = LimbTo.Home, pole = new Vector3(px, py, pz) };
        static readonly BikeLimb AsClip = new BikeLimb { to = LimbTo.Clip };

        class BikeTrickPose
        {
            /// <summary>The bike turned about BikePivot (the tool's yaw, roll, pitch, deg) and moved (m: right, up, forward).</summary>
            public Vector3 turn, shift;
            /// <summary>The bar turned (deg, + to the right).</summary>
            public float bar;
            /// <summary>What goes round with Rider.BikeWhirl: 1 the bar, 2 the frame (the bar held), 3 the rider (round the head tube).</summary>
            public int whirl;
            /// <summary>The hips moved (m: right, up, forward) and the body turned at them (deg: pitched forward, turned right, tipped right).</summary>
            public Vector3 hips, body;
            /// <summary>The back bent forward (deg, shared up it), the head turned right and tipped down (deg).</summary>
            public float spine, headYaw, headPitch;
            /// <summary>The toes pointed (deg) on a foot that is off its pedal.</summary>
            public float toes;
            public BikeLimb hL, hR, fL, fR;
            public bool clip;   // one of RiderBodyBike's clips: its limbs are the clip's
            /// <summary>A posed trick made on one of the clips' tricks (0..4), not on the plain air: that clip's body and
            /// its turn of the bike under what the pose adds (a turndown is a tabletop taken further).</summary>
            public int baseClip = -1;
        }

        static BikeTrickPose[] bikePoses;
        static BikeTrickPose[] BikePoses => bikePoses ?? (bikePoses = MakeBikePoses());

        static BikeTrickPose[] MakeBikePoses()
        {
            var p = new BikeTrickPose[BikeTricks.Count];
            // ---- the clips' own (RiderBodyBike): only the bike's turn, and which of them let go of the bar
            for (int i = 0; i < 5; i++) p[i] = new BikeTrickPose { clip = true, turn = BikeTrickTurn[i] };
            p[BikeTricks.NoHander].hL = p[BikeTricks.NoHander].hR = AsClip;
            p[BikeTricks.Barspin].hL = p[BikeTricks.Barspin].hR = AsClip; p[BikeTricks.Barspin].whirl = 1;

            // ---- one limb off
            // a hand thrown out wide and back
            p[BikeTricks.OneHander] = new BikeTrickPose { body = new Vector3(-6f, 10f, 0f), hR = Off(0.52f, 0.26f, -0.22f, 0.4f, -0.6f, -0.7f) };
            // a foot kicked out to the side
            p[BikeTricks.OneFooter] = new BikeTrickPose { hips = new Vector3(-0.02f, 0.03f, 0f), fR = Off(0.60f, -0.46f, 0.12f, 0.7f, 0.3f, 0.7f), toes = 25f };
            // ---- both feet off, kicked out either side
            p[BikeTricks.NoFooter] = new BikeTrickPose
            {
                hips = new Vector3(0f, 0.07f, 0f), toes = 25f,
                fL = Off(-0.58f, -0.44f, 0.10f, -0.7f, 0.3f, 0.7f), fR = Off(0.58f, -0.44f, 0.10f, 0.7f, 0.3f, 0.7f),
            };
            // ---- the bar turned right round, the arms crossed
            p[BikeTricks.XUp] = new BikeTrickPose { bar = 110f, hips = new Vector3(0f, 0f, 0.12f), body = new Vector3(6f, 24f, 0f), spine = 6f, hL = Poled(-0.5f, 0.7f, -0.2f), hR = Poled(0.5f, 0.3f, -0.6f) };
            // ---- a leg over the top tube to the other side
            p[BikeTricks.CanCan] = new BikeTrickPose
            {
                hips = new Vector3(0.02f, 0.10f, 0f), body = new Vector3(0f, -8f, 0f), toes = 20f,
                fR = OnBike(0.54f, -0.10f, 0.74f, -0.1f, 0.8f, 0.6f),
            };
            // ---- a hand back on the saddle
            p[BikeTricks.SeatGrab] = new BikeTrickPose { hips = new Vector3(0f, -0.05f, -0.10f), body = new Vector3(-5f, 32f, 8f), hR = OnBike(-0.04f, 0.14f, 0.94f, 0.5f, -0.2f, -0.8f) };
            // ---- the back of the bike swung out to one side, the bar turned back the other way, a look back at it
            p[BikeTricks.Lookback] = new BikeTrickPose { turn = new Vector3(-50f, 12f, 0f), bar = -75f, body = new Vector3(0f, -15f, 0f), headYaw = -70f };
            // ---- a tabletop taken further: the bike laid over and turned across, the bar turned so the front wheel points down
            p[BikeTricks.Turndown] = new BikeTrickPose { baseClip = BikeTricks.Tabletop, turn = new Vector3(35f, -10f, 0f), bar = 70f };
            // ---- a hand on the saddle's nose, the bar turned across with the other, the nose pointed down
            p[BikeTricks.Toboggan] = new BikeTrickPose
            {
                turn = new Vector3(0f, 0f, 14f), bar = -70f, hips = new Vector3(0f, -0.06f, -0.08f), body = new Vector3(0f, 30f, 8f),
                hR = OnBike(-0.03f, 0.10f, 0.94f, 0.6f, 0.1f, -0.6f),
            };
            // ---- both legs off to one side
            p[BikeTricks.NoFootedCanCan] = new BikeTrickPose
            {
                hips = new Vector3(0.03f, 0.12f, 0f), body = new Vector3(0f, -10f, 0f), toes = 20f,
                fR = OnBike(0.46f, -0.10f, 0.62f, -0.1f, 0.8f, 0.6f), fL = Off(-0.50f, -0.55f, 0.22f, -0.6f, 0.2f, 0.8f),
            };
            // ---- a leg swung back over the back wheel to the other side
            p[BikeTricks.NacNac] = new BikeTrickPose
            {
                hips = new Vector3(0f, 0.08f, 0.04f), body = new Vector3(4f, -14f, 0f), toes = 30f,
                fR = OnBike(0.26f, 0.55f, 0.86f, 0.3f, 0.5f, -0.8f),
            };
            // ---- a leg over the bar between the arms, the foot out in front
            p[BikeTricks.CandyBar] = new BikeTrickPose
            {
                hips = new Vector3(0f, 0.10f, 0.16f), body = new Vector3(-14f, 0f, 0f), toes = 30f,
                fR = OnFork(-0.07f, -0.84f, 1.04f, 0.15f, 1f, 0.2f),
            };
            // ---- the bar pulled into the lap, the arms thrown out wide
            p[BikeTricks.TuckNoHander] = new BikeTrickPose
            {
                turn = new Vector3(0f, 0f, -10f), hips = new Vector3(0f, 0.04f, 0.13f), body = new Vector3(24f, 0f, 0f), spine = 10f, headPitch = -20f,
                hL = Off(-0.60f, 0.16f, -0.20f, -0.4f, -0.5f, -0.7f), hR = Off(0.60f, 0.16f, -0.20f, 0.4f, -0.5f, -0.7f),
            };
            // ---- nothing: no hands and no feet
            p[BikeTricks.Nothing] = new BikeTrickPose
            {
                hips = new Vector3(0f, 0.12f, 0f), body = new Vector3(-8f, 0f, 0f), toes = 25f,
                hL = Off(-0.58f, 0.30f, -0.06f, -0.4f, -0.6f, -0.7f), hR = Off(0.58f, 0.30f, -0.06f, 0.4f, -0.6f, -0.7f),
                fL = Off(-0.52f, -0.50f, 0.06f, -0.7f, 0.3f, 0.7f), fR = Off(0.52f, -0.50f, 0.06f, 0.7f, 0.3f, 0.7f),
            };
            // ---- the body stretched out flat behind, one hand on the bar and the other on the saddle
            p[BikeTricks.SupermanSeatGrab] = new BikeTrickPose
            {
                turn = new Vector3(0f, 0f, 6f), hips = new Vector3(0f, 0.16f, -0.36f), body = new Vector3(52f, 0f, 0f), spine = -6f, headPitch = -28f, toes = 50f,
                fL = Off(-0.09f, -0.02f, -0.84f, 0f, -1f, 0.2f), fR = Off(0.09f, 0.01f, -0.84f, 0f, -1f, 0.2f),
                hR = OnBike(-0.02f, 0.22f, 0.95f, 0.6f, 0.1f, -0.5f),
            };
            // ---- the frame whipped right round the head tube under the rider, the bar held, the feet lifted clear
            p[BikeTricks.Tailwhip] = new BikeTrickPose
            {
                whirl = 2, hips = new Vector3(0f, 0.14f, 0.06f), body = new Vector3(16f, 0f, 0f),
                fL = Off(-0.17f, -0.40f, -0.20f, -0.4f, 0.1f, 0.9f), fR = Off(0.17f, -0.40f, -0.20f, 0.4f, 0.1f, 0.9f),
            };
            // ---- the toes hooked under the bar, stood right up with the arms thrown up
            p[BikeTricks.Cliffhanger] = new BikeTrickPose
            {
                hips = new Vector3(0f, 0.68f, 0.30f), body = new Vector3(-34f, 0f, 0f), spine = -6f,
                fL = OnFork(0.15f, -0.44f, 0.87f, -0.3f, 0.2f, 0.9f), fR = OnFork(-0.15f, -0.44f, 0.87f, 0.3f, 0.2f, 0.9f),
                hL = Off(-0.42f, 0.52f, -0.04f, -0.6f, -0.3f, -0.7f), hR = Off(0.42f, 0.52f, -0.04f, 0.6f, -0.3f, -0.7f),
            };
            // ---- the rider thrown right round the head tube over the bike, hanging on to the bar
            p[BikeTricks.Decade] = new BikeTrickPose
            {
                whirl = 3, hips = new Vector3(0f, 0.24f, 0.10f), body = new Vector3(10f, 0f, 0f),
                fL = Off(-0.16f, -0.40f, -0.24f, -0.4f, 0.1f, 0.9f), fR = Off(0.16f, -0.40f, -0.24f, 0.4f, 0.1f, 0.9f),
            };
            for (int i = 0; i < p.Length; i++) if (p[i] == null) p[i] = new BikeTrickPose();
            return p;
        }

        // ---- this frame's blend
        readonly float[] bikeW = new float[BikeTricks.Count];
        float bikeProc, bikeSum, bikeRiderWhirl;
        Vector3 bikeForkAt, bikePVec;
        Quaternion bikePRot = Quaternion.identity, bikeHandTurn = Quaternion.identity;
        readonly Quaternion[] bikeFootLocal = new Quaternion[2], bikeHandLocal = new Quaternion[2];

        /// <summary>The test tools: how much of the rider's pose is a posed trick's now (0..1), and one trick's weight.</summary>
        public float BikeTrickPosed => bikeProc;
        public float BikeTrickWeight(int trick) => trick >= 0 && trick < bikeW.Length ? bikeW[trick] : 0f;
        /// <summary>The test tools: where a hand (0 left, 1 right) holds its grip, and the middle of a pedal.</summary>
        public Vector3 BikeGripAt(int s) => (s == 0 ? bikeGripL : bikeGripR).position + (s == 0 ? bikeGripL : bikeGripR).up * 0.065f;
        /// <summary>The test tools: how far each limb (left hand, right hand, left foot, right foot) ended from where the
        /// tricks in hand wanted it (m: more than a few centimetres is out of reach), and how much it is at home (0..1).</summary>
        public float BikeLimbMiss(int limb) => bikeMiss[limb];
        public float BikeLimbHome(int limb) => bikeOnIt[limb];
        readonly float[] bikeMiss = new float[4], bikeOnIt = new float[4];
        public Vector3 BikeSaddleAt => bikeTrick.TransformPoint(BikeP(new Vector3(0f, 0.19f, 0.90f)));

        /// <summary>
        /// Before the hero's layer: the tricks' weights eased, the bike turned and moved for them, the bar steered, turned
        /// and spun, and the hands' holds on the grips wherever that leaves them. d's board is the bike's root (not turned).
        /// </summary>
        void BikeHold(ref HeroRig.Drive d, bool down, float dt)
        {
            if (bikeTrick == null) return;
            var poses = BikePoses;
            bool air = rider.Airborne && !down;
            int g = air ? rider.TrickGrab - 1 : -1, wk = air ? rider.BikeWhirlKind - 1 : -1;
            float k = g >= 0 ? rider.GrabPose : 0f;
            bikeSum = 0f;
            for (int i = 0; i < bikeW.Length; i++)
            {
                float want = i == g ? k : 0f;
                if (i == wk) want = 1f;   // (going round: held whole until it is home)
                bikeW[i] = dt <= 0f || !air ? want : Mathf.MoveTowards(bikeW[i], want, dt * 9f);
                bikeSum += bikeW[i];
            }
            float sc = bikeSum > 1f ? 1f / bikeSum : 1f;
            Vector3 turnAll = Vector3.zero, turnClip = Vector3.zero, shift = Vector3.zero;
            float bar = 0f, barWhirl = 0f, frameWhirl = 0f, freeHands = 0f;
            bikeProc = 0f; bikeRiderWhirl = 0f;
            for (int i = 0; i < bikeW.Length; i++)
            {
                float w = bikeW[i] * sc;
                if (w <= 0f) continue;
                var p = poses[i];
                Vector3 under = !p.clip && p.baseClip >= 0 ? BikeTrickTurn[p.baseClip] : Vector3.zero;   // (the clip it is made on)
                turnAll += (p.turn + under) * w; shift += p.shift * w; bar += p.bar * w;
                if (p.clip) { turnClip += p.turn * w; if (p.hL.to == LimbTo.Clip) freeHands += w; }
                else { turnClip += under * w; bikeProc += w; }
                if (i == wk)
                {
                    // (what goes round goes the whole way round whatever its weight: a part turn would not come home)
                    float a = rider.BikeWhirl;
                    if (p.whirl == 1) barWhirl = a; else if (p.whirl == 2) frameWhirl = a; else if (p.whirl == 3) bikeRiderWhirl = a;
                }
            }
            // the bike: turned about its pivot and moved; whipped, round the head tube as well
            Quaternion qa = BikeTrickQ(turnAll), qc = BikeTrickQ(turnClip);
            Vector3 pv = BikeP(TPivot), c = bikeForkAt;
            Quaternion qw = Quaternion.AngleAxis(frameWhirl, bikeSteerAxis);
            bikeTrick.localRotation = qa * qw;
            bikeTrick.localPosition = pv + qa * (c - qw * c - pv) + shift;
            // (what the posed tricks add to the clips' own turn: the feet and hands at home are carried by it)
            bikePRot = qa * Quaternion.Inverse(qc); bikePVec = pv - bikePRot * pv + shift;
            // the bar: steered with the lean (the other way rolling backwards), turned for the trick, spun in a barspin,
            // held still as the frame whips, gone round with the rider in a decade
            float steer = down ? 0f : Mathf.Clamp(rider.Lean / Rider.MaxLean * StanceSign, -1f, 1f) * BikeSteerTurn;
            bikeFork.localRotation = Quaternion.AngleAxis(steer + bar + barWhirl - frameWhirl + bikeRiderWhirl, bikeSteerAxis) * bikeForkRest;
            bikeHandTurn = qa * Quaternion.AngleAxis(bar, bikeSteerAxis) * Quaternion.Inverse(qc);
            // (the shoulders turn with the bar, as a rider's do: the grip going forward is reached for, not out of reach)
            d.twist += -steer * 1.1f;
            // what the clip gave the ankles and wrists, before the layer locks them (a limb off its pedal or grip keeps it)
            if (hero != null) for (int s = 0; s < 2; s++) { bikeFootLocal[s] = hero.Foot[s].localRotation; bikeHandLocal[s] = hero.Hand[s].localRotation; }
            // the hands on the grips (the clip's own hands' turn kept), unless the clip's trick lets go
            float held = down ? 0f : Mathf.Clamp01(1f - freeHands * 1.5f);
            if (held <= 0.01f || hero == null) { d.holdL.ok = d.holdR.ok = false; return; }
            var h = hero;
            Quaternion dR = d.board.rotation * d.rootRotInBoard * Quaternion.Inverse(h.Root.rotation);
            Vector3 rootTarget = d.board.TransformPoint(d.rootInBoard);
            HeroRig.Hold At(Transform grip, Transform hand)
            {
                Vector3 wrist = grip.position + grip.up * 0.065f;   // (a hand's depth above where the fingers close)
                Vector3 p = h.Root.position + Quaternion.Inverse(dR) * (wrist - rootTarget);
                return new HeroRig.Hold { ok = true, pos = h.Root.InverseTransformPoint(p), rot = Quaternion.Inverse(h.Root.rotation) * hand.rotation };
            }
            d.holdL = At(bikeGripL, h.Hand[0]); d.holdR = At(bikeGripR, h.Hand[1]);
            d.handL = d.handR = held;
        }

        /// <summary>The bike's turn for these angles (the tool's yaw, roll, pitch, deg), as a turn here.</summary>
        static Quaternion BikeTrickQ(Vector3 t)
            => Quaternion.AngleAxis(-t.x, Vector3.up) * Quaternion.AngleAxis(t.y, Vector3.forward) * Quaternion.AngleAxis(t.z, Vector3.right);

        /// <summary>
        /// After the hero's layer, with a posed trick in: the body moved and turned over the bike, each hand and foot put
        /// where the tricks in hand have it (weighed against home: the grip, the pedal), and the rider taken round the head
        /// tube in a decade.
        /// </summary>
        void BikeTrickLayer()
        {
            if (bikeTrick == null || hero == null || !hero.Ok || rider.Crashed || bikeProc <= 1e-3f) return;
            var h = hero; var poses = BikePoses; Transform R = bikeRoot;
            float sc = bikeSum > 1f ? 1f / bikeSum : 1f, home = 1f - Mathf.Min(1f, bikeSum);
            // ---- where the layer left the feet and the hands
            Vector3[] foot0 = { h.Foot[0].position, h.Foot[1].position };
            Quaternion[] footRot0 = { h.Foot[0].rotation, h.Foot[1].rotation }, handRot0 = { h.Hand[0].rotation, h.Hand[1].rotation };

            // ---- the body over the bike
            Vector3 hips = Vector3.zero, body = Vector3.zero; float spine = 0f, headYaw = 0f, headPitch = 0f, toes = 0f;
            for (int i = 0; i < bikeW.Length; i++)
            {
                float w = bikeW[i] * sc; var p = poses[i];
                if (w <= 0f || p.clip) continue;
                hips += p.hips * w; body += p.body * w; spine += p.spine * w; headYaw += p.headYaw * w; headPitch += p.headPitch * w; toes += p.toes * w;
            }
            Quaternion rr = R.rotation, rri = Quaternion.Inverse(rr);
            Quaternion World(Quaternion local) => rr * local * rri;
            Quaternion bodyQ = World(Quaternion.AngleAxis(body.y, Vector3.up) * Quaternion.AngleAxis(body.x, Vector3.right) * Quaternion.AngleAxis(-body.z, Vector3.forward));
            h.Hips.position += R.TransformVector(hips);
            h.Hips.rotation = bodyQ * h.Hips.rotation;
            Vector3 bodyRight = bodyQ * R.right, bodyUp = bodyQ * R.up;
            if (spine != 0f)
            {
                var q = Quaternion.AngleAxis(spine / 3f, bodyRight);
                if (h.Spine != null) h.Spine.rotation = q * h.Spine.rotation;
                if (h.Chest != null) h.Chest.rotation = q * h.Chest.rotation;
                if (h.UpperChest != null) h.UpperChest.rotation = q * h.UpperChest.rotation;
            }
            if (headYaw != 0f || headPitch != 0f)
            {
                var q = Quaternion.AngleAxis(headYaw * 0.5f, bodyUp) * Quaternion.AngleAxis(headPitch * 0.5f, bodyRight);
                if (h.Neck != null) h.Neck.rotation = q * h.Neck.rotation;
                h.Head.rotation = q * h.Head.rotation;
            }

            // ---- the limbs: where the tricks in hand want each one (weighed against home: the grip, the pedal)
            // (in a decade the body is posed with the bar where it was before it went round, then taken round with it: below)
            Vector3 whirlAxis = bikeTrick.TransformDirection(bikeSteerAxis), whirlAt = bikeFork.position;
            Quaternion whirlQ = Quaternion.AngleAxis(bikeRiderWhirl, whirlAxis), whirlBack = Quaternion.Inverse(whirlQ);
            Vector3 Unwhirl(Vector3 p) => bikeRiderWhirl != 0f ? whirlAt + whirlBack * (p - whirlAt) : p;
            Vector3 forkPoint(Vector3 tool) => Unwhirl(bikeFork.TransformPoint(Quaternion.Inverse(bikeForkRest) * (BikeP(tool) - bikeForkAt)));
            float armLen = (h.LowerArm[0].position - h.UpperArm[0].position).magnitude + (h.Hand[0].position - h.LowerArm[0].position).magnitude;
            float legLen = (h.LowerLeg[0].position - h.UpperLeg[0].position).magnitude + (h.Foot[0].position - h.LowerLeg[0].position).magnitude;
            // limb: 0, 1 the hands, 2, 3 the feet. held: how much of it is at a place of the bike's (not just off the body)
            Vector3 Target(int limb, out Vector3 pole, out float poled, out float onIt, out float held, out Vector3 heldAt)
            {
                int sd = limb & 1; bool hand = limb < 2;
                Vector3 joint = hand ? h.UpperArm[sd].position : h.UpperLeg[sd].position;
                Vector3 at0 = hand ? Unwhirl(BikeGripAt(sd)) : R.TransformPoint(bikePVec + bikePRot * R.InverseTransformPoint(foot0[sd]));
                Vector3 cur = hand ? h.Hand[sd].position : at0;
                float reach = (hand ? armLen : legLen) * 0.985f;
                Vector3 target = at0 * home; pole = Vector3.zero; poled = 0f; onIt = home; held = home; heldAt = at0 * home;
                for (int i = 0; i < bikeW.Length; i++)
                {
                    float w = bikeW[i] * sc; if (w <= 0f) continue;
                    var p = poses[i];
                    var l = hand ? (sd == 0 ? p.hL : p.hR) : (sd == 0 ? p.fL : p.fR);
                    switch (l.to)
                    {
                        case LimbTo.Home: target += at0 * w; onIt += w; held += w; heldAt += at0 * w; break;
                        case LimbTo.Clip: target += cur * w; onIt += w; break;
                        case LimbTo.Body: target += (joint + R.TransformVector(Vector3.ClampMagnitude(l.at, reach))) * w; break;
                        case LimbTo.Bike: { Vector3 q = bikeTrick.TransformPoint(BikeP(l.at)); target += q * w; held += w; heldAt += q * w; break; }
                        case LimbTo.Fork: { Vector3 q = forkPoint(l.at); target += q * w; held += w; heldAt += q * w; break; }
                    }
                    if (l.Poled) { pole += l.pole.normalized * w; poled += w; }
                }
                if (held > 1e-4f) heldAt /= held;
                return target;
            }

            // ---- within reach: a foot on its pedal (or hooked on the bike) further off than the leg is long takes the hips to it
            for (int it = 0; it < 2; it++)
                for (int s = 0; s < 2; s++)
                {
                    Target(2 + s, out _, out _, out _, out float held, out Vector3 heldAt);
                    if (held < 0.5f) continue;
                    Vector3 d = heldAt - h.UpperLeg[s].position;
                    float over = (d.magnitude - legLen * 0.98f) * Mathf.Clamp01(held * 2f - 1f);
                    if (over > 0f) h.Hips.position += d.normalized * Mathf.Min(over, 0.25f);
                }
            // ---- within reach: the arms only go so far, so the body is leant toward whatever its hands hold on the bike
            // (the shoulders turned about the hips), and past a fair lean the hips go with it
            float leant = 0f;
            for (int it = 0; it < 8; it++)
            {
                Vector3 pull = Vector3.zero; float worst = 0f;
                for (int s = 0; s < 2; s++)
                {
                    Target(s, out _, out _, out _, out float held, out Vector3 heldAt);
                    if (held < 0.5f) continue;
                    Vector3 d = heldAt - h.UpperArm[s].position;
                    float over = (d.magnitude - armLen * 0.97f) * Mathf.Clamp01(held * 2f - 1f);
                    if (over > 0f) { pull += d.normalized * over; worst = Mathf.Max(worst, over); }
                }
                if (worst < 0.003f) break;
                Vector3 mid = (h.UpperArm[0].position + h.UpperArm[1].position) * 0.5f, arm = mid - h.Hips.position;
                Vector3 axis = Vector3.Cross(arm, pull);
                if (it < 5 && leant < 20f && axis.sqrMagnitude > 1e-8f)
                {
                    float a = Mathf.Min(pull.magnitude / Mathf.Max(arm.magnitude, 0.1f) * Mathf.Rad2Deg, 12f);
                    h.Hips.rotation = Quaternion.AngleAxis(a, axis.normalized) * h.Hips.rotation; leant += a;
                }
                else h.Hips.position += Vector3.ClampMagnitude(pull, 0.2f);
            }

            for (int s = 0; s < 2; s++)
            {
                // a hand
                {
                    Vector3 joint = h.UpperArm[s].position, elbow = h.LowerArm[s].position;
                    Vector3 target = Target(s, out Vector3 pole, out float poled, out float onIt, out _, out _);
                    Vector3 hint = poled > 0f && pole.sqrMagnitude > 1e-6f ? Vector3.Lerp(elbow, joint + R.TransformDirection(pole.normalized) * 0.6f, Mathf.Clamp01(poled)) : elbow;
                    h.ArmTo(s, target, hint);
                    bikeMiss[s] = (h.Hand[s].position - target).magnitude; bikeOnIt[s] = Mathf.Clamp01(onIt);
                    // on the grip the hand turns with the bar; off it, the wrist is as the clip had it on the arm
                    h.Hand[s].localRotation = bikeHandLocal[s];
                    h.Hand[s].rotation = Quaternion.Slerp(h.Hand[s].rotation, World(bikeHandTurn) * handRot0[s], Mathf.Clamp01(onIt));
                }
                // a foot
                {
                    Vector3 joint = h.UpperLeg[s].position, knee = h.LowerLeg[s].position;
                    Vector3 target = Target(2 + s, out Vector3 pole, out float poled, out float onIt, out _, out _);
                    Vector3 hint = poled > 0f && pole.sqrMagnitude > 1e-6f ? Vector3.Lerp(knee, joint + R.TransformDirection(pole.normalized) * 0.6f, Mathf.Clamp01(poled)) : knee;
                    h.LegTo(s, target, hint);
                    bikeMiss[2 + s] = (h.Foot[s].position - target).magnitude; bikeOnIt[2 + s] = Mathf.Clamp01(onIt);
                    h.Foot[s].localRotation = bikeFootLocal[s];
                    if (toes != 0f)
                    {
                        // (the toes pointed: about the knee's own hinge)
                        Vector3 hinge = Vector3.Cross(h.LowerLeg[s].position - h.UpperLeg[s].position, h.Foot[s].position - h.LowerLeg[s].position);
                        if (hinge.sqrMagnitude > 1e-8f) h.Foot[s].rotation = Quaternion.AngleAxis(toes * (1f - Mathf.Clamp01(onIt)), hinge.normalized) * h.Foot[s].rotation;
                    }
                    h.Foot[s].rotation = Quaternion.Slerp(h.Foot[s].rotation, World(bikePRot) * footRot0[s], Mathf.Clamp01(onIt));
                }
            }

            // ---- a decade: the rider, hanging on to the bar, gone round the head tube with it
            if (bikeRiderWhirl != 0f)
            {
                h.Hips.position = whirlAt + whirlQ * (h.Hips.position - whirlAt);
                h.Hips.rotation = whirlQ * h.Hips.rotation;
            }
        }
    }
}
