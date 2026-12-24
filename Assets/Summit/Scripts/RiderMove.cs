using UnityEngine;

namespace Summit
{
    /// <summary>
    /// How the rider moves on the snow: the one movement model, all of it here (steerfeel: an edge that carves).
    ///
    /// The board has a velocity (how fast it is going, and which way: its line) and a nose (Heading: which way it
    /// points). Both are kept from step to step, and three things act on them:
    ///   - Gravity, along the snow: down the path it is the speed (with the air's drag and the snow's). The shape of
    ///     the slope is what decides how fast a run is; the finger never adds speed.
    ///   - The finger: an edge. How far the thumb is dragged (or the phone tilted) is how hard the board is put on its
    ///     edge, and the edge turns the nose at a rate: a steady drag is a steady arc, and lifting the finger is a
    ///     straight line, exactly, the way the board was going. The throw is shaped (a small dead zone, then a curve:
    ///     InputExpo) so the first third of the thumb's travel is fine trim, a degree or two at a time; by SkidAt of the
    ///     throw the board is on all the edge the snow will hold. What the snow holds is a sideways pull (CarveG, a
    ///     little over two of the game's g on corduroy), so the tightest arc widens with the square of the speed
    ///     (v^2 / CarveG), and is never tighter than the board's own sidecut (CarveRadius). The same thumb is the same
    ///     sideways pull at any speed.
    ///   - The snow: grip, and a little drift. The way the board goes follows its nose a moment behind (GripLag) and
    ///     no faster than the snow can turn it (the same CarveG, less on ice and powder, less for a ride with no
    ///     edge). Asked for more than that (the last of the throw, or the same throw on ice) the nose swings in past
    ///     the way it goes (up to SkidSlip): a skid. The board goes on round at what the snow holds and the skid takes
    ///     speed off (SkidBrake), so a hard turn held tightens as it slows: that is how speed is scrubbed. (The
    ///     snowboard's edge digs in there instead, RideFeel.Dig: a tighter carve, and speed goes by turning across the hill.)
    ///   - Letting go: the edge comes off, the nose settles onto the way the board goes (AlignTime), and it runs
    ///     straight (CoastTime). Then gravity across the path has part of it (FallPull, coming on over ReturnIn): a
    ///     board left flat across a slope comes round to the fall line by itself, slowly at speed and sooner when slow.
    ///     With the finger on, the edge holds against that: a held arc is the finger's alone.
    /// Nothing is aimed at: there is no line to hold and no target. "The fall line" (FallAt) is only what Side is
    /// measured across, and where a tube's nose swings. Rider.RunHeading is the camera's.
    ///
    /// The snow it rides is the drawn snow averaged over the board's own length (SnowUnder), so the mesh's facets and
    /// the seams between its pieces are not felt, and anything low enough to ride over is a smooth rise in that
    /// surface (RiderRideOver), not a jump. A real lip, crest or drop still throws the board into the air: when the
    /// snow falls away faster than gravity can follow.
    ///
    /// In the air the flight is mostly the flight's: gravity, and a limited steer the finger's way, straight from the
    /// finger (AirDrift, never more than AirSideMost m/s over the air), to line the landing up. The board's nose is
    /// turned ahead of the flight by the finger (AirTurnMost), and it lands pointing that way: the edge takes the
    /// board where the nose points, as on the snow.
    /// </summary>
    public partial class Rider
    {
        // ---- the finger: an edge
        /// <summary>
        /// The finger's throw, shaped: nothing inside DeadZone of the middle, then the throw (past the dead zone, as a
        /// share of SkidAt) to the power InputExpo is the share of the edge the snow holds. Past SkidAt the throw asks
        /// for more than that, up to SkidOver more at the whole drag: a skid.
        /// </summary>
        public static float DeadZone = 0.02f, InputExpo = 1.6f, SkidAt = 0.8f, SkidOver = 0.6f;   // (RiderInput has its own 2.5% for the touch before this)
        /// <summary>m/s^2: the sideways pull the edge holds on corduroy (a snowboard's): the tightest carved arc at a
        /// speed is v^2 over this. m: and never tighter than this, the board's sidecut. rad/s: nor turned slower than
        /// this at the whole edge, however slow the board (finding a line at a crawl).</summary>
        public static float CarveG = 60.5f, CarveRadius = 5.5f, TurnLeast = 1.4f;
        /// <summary>s: how long the board takes to come onto the edge the finger asks for (nine tenths of it; it starts
        /// over at once and never overshoots).</summary>
        public static float EdgeTime = 0.1f;
        /// <summary>s: how far behind its nose the way the board goes follows (on corduroy, a snowboard): the little
        /// drift in every turn. rad: the most the nose is ever swung in past the way it goes in a skid. m/s^2: what a
        /// whole skid takes off the speed, and what a whole carve does.</summary>
        public static float GripLag = 0.04f, SkidSlip = 0.6f, SkidBrake = 9.9f, CarveDrag = 1f;
        /// <summary>
        /// Let go: the board runs straight on its line (CoastTime s), then gravity across the path has FallPull of its
        /// way with it (coming on over ReturnIn s): the flat board comes round toward the fall line. The nose settles
        /// onto the way it goes in AlignTime.
        /// </summary>
        public static float CoastTime = 0.5f, ReturnIn = 0.8f, FallPull = 0.45f, AlignTime = 0.2f;
        /// <summary>The SHARP EDGES upgrade: how much more the edge holds (1: stock).</summary>
        public static float SideGrip = 1f;
        /// <summary>(boardfeel) How many times as slowly the weight comes onto the edge as the first of it (RideFeel.Weight), and
        /// comes off it again when the finger lifts.</summary>
        public static float WeightLag = 3.5f, WeightOff = 2.5f;
        /// <summary>(boardfeel) deg: how much further than BodyLeanMost the body goes down in with the edge dug right in (RideFeel.Dig).</summary>
        public static float BodyLeanDug = 7f;
        public static float LeanSpring = 30f;                        // (the look) how fast the body's own chatter settles
        /// <summary>The body's lean into the turn: degrees per degree of the pull's own lean (the angle that holds a rider up
        /// against it), degrees at a whole edge, the most, and its spring (rad/s: settles in about a quarter second).</summary>
        public static float BodyLeanPull = 0.9f, BodyLeanSlide = 14f, BodyLeanMost = 34f, BodySpring = 16f;
        public static float MaxSlip = 1.2f;                          // the most the nose is ever off the way the board goes (rad: through an air)
        /// <summary>
        /// THE PACE KNOB: gravity's pull along the snow, as a share of G (1: as it always was; 1.15 since slide). It is what sets how
        /// fast a run is: the speed the board runs out to goes with its square root (0.64 is four fifths of the
        /// speed, 0.36 three fifths). It does not touch the air: jumps fly and land as they do.
        /// </summary>
        public static float Pace = 1.15f;
        /// <summary>In the air (aircontrol): m/s^2 a whole drag swings the flight sideways, straight from the finger (about a
        /// quarter of what the edge gives on the snow); the most sideways speed (m/s) the finger may add or take over one
        /// air, so the landing can be lined up, not moved somewhere else; how far ahead of the flight the nose is turned
        /// (rad) and how fast (rad/s). A snow tube has no nose to turn and less to steer with (TubeAir of the drift).</summary>
        public static float AirDrift = 12f, AirSideMost = 5f, AirTurnMost = 0.4f, AirTurnRate = 4f, TubeAir = 0.45f;

        // the hill's own fall line where the board is: taken at five places across, out to FallReach m either side,
        // each over FallBase m, ground steeper than FallGentle (rise over run) counting for little; followed this
        // slowly (s), and never taken as more than FallLineMax off the mountain's
        public static float FallReach = 12f, FallBase = 3f, FallGentle = 0.5f, FallLineMax = 1.2f, FallLineLag = 0.35f;
        /// <summary>
        /// Where the run itself swings across the hill (a traverse along a cliff band), its heading off the fall line at
        /// z (rad, + to the right; 0 everywhere else). The terrain fills this in (Slope.Init). The camera looks along it
        /// and the grooming's lines follow it; the board's physics never read it.
        /// </summary>
        public static System.Func<float, float> RunHeading = z => 0f;
        /// <summary>The run's own heading under the board, as much of it as counts at this speed (0 off a traverse): for the camera.</summary>
        public float RunNow { get; private set; }

        // what a turn shows goes by the swing of the board over this long (s), not step by step
        public static float YawEase = 0.06f;
        float yawSmooth;
        // ---- the snow under the board
        public static float BoardLength = 1.5f;                      // m of snow the board bridges: the surface it rides is averaged over it
        public static float SnowSink = 0.03f;                        // m: the most that averaging may put the board under the drawn snow (the crest of a lip)

        // ---- the snow underfoot (Surfaces): what it is under the board, and what that does to how soon the board
        //      answers the push, how long it slides on, and the snow's drag. Kept through an air
        /// <summary>The snow under the board (the last it rode, while it is in the air).</summary>
        public SnowMix Underfoot { get; private set; }
        /// <summary>How that snow rides (Surfaces.Feel).</summary>
        public SnowFeel SnowFeel => snowFeel;
        SnowFeel snowFeel = Summit.SnowFeel.Firm;

        float edge, edgeVel;   // the lean (rad, + right) and its rate: the look's own (Lean is this, and the body's chatter on top)
        float ask;             // the edge the board is on now, as the turn it asks for (+ right): 1 is all the snow holds on corduroy, past it a skid
        float askFirst, askLast;   // (boardfeel) the two parts of it: what comes at once, and the weight behind it (RideFeel.Weight)
        float airTurn;         // in the air: how far the nose is turned off the flight (rad)
        float airSide;         // in the air: the sideways speed the finger has given the flight so far (m/s, + right; AirSideMost)
        float sideNow;         // the edge now over the whole edge, -1..1: what the lean shows
        float sideFrom;        // (kept for RiderGroundSpin's snapshot)
        bool pushing;          // the finger is on the edge (out of the dead zone)
        float easeFor;         // s since the finger came off: the coast, then gravity's pull
        float deepIn;          // 0..1: how far the board has sunk into deep powder
        float latSmooth, biteNow, bodyLean, bodyLeanVel, crouchNow, crouchVel;   // the look's own: lateral pull, bite, the body's lean and crouch
        bool wasSliding, spinSeen;

        /// <summary>How far the board's nose is off the way it is going (rad, + to the right): a few degrees in a carve, SkidSlip in a skid.</summary>
        public float Slip { get; private set; }
        /// <summary>The sideways speed across the fall line (m/s, + right).</summary>
        public float Side { get; private set; }
        /// <summary>This step's pull across the way the board is going (m/s^2, + right): the edge's (SideEdge), and
        /// gravity's on a board let go (the snow's own tilt: SideSlope). The test tools.</summary>
        public float SideEdge { get; private set; }
        public float SideSlope { get; private set; }
        /// <summary>The edge has let go and the board is skidding (the look: the spray's burst).</summary>
        public bool Sliding { get; private set; }
        public System.Action<float> Skidded;
        /// <summary>The edge the board is on now, as the turn it asks for: 1 is all the snow holds on corduroy (the test tools).</summary>
        public float EdgeNow => ask;

        /// <summary>What the edge holds at this speed, for the ride it is (m/s^2 across the way it goes): corduroy's CarveG, less
        /// on softer snow and ice, more with SHARP EDGES, next to none on the avalanche's debris.</summary>
        public float GripAt(float sp) => CarveG * AtSpeed(sp) * Mathf.Max(0.5f, SideGrip) * Mathf.Lerp(1f, Mathf.Max(0.2f, snowFeel.grip), SnowGrip) * Mathf.Pow(Mathf.Max(0.05f, feel.Grip), RideGrip) / (1f + 2f * Mathf.Clamp01(Undercut));
        /// <summary>
        /// GRIP AT SPEED: the edge holds this much more for each SpeedGripFrom m/s over SpeedGripFrom (0: the arc is
        /// v^2 / CarveG at any speed, as on real snow). This mountain is ridden at 130 to 200 km/h, twice what a board
        /// carves at, and its runs were laid out for a board that could turn there: with a little more hold at speed the
        /// arc still widens with speed (15 m at 108 km/h, 22 m at 150, 31 m at 200) but a line through a cliff band's
        /// bench can still be made without stopping first.
        /// </summary>
        public static float SpeedGrip = 0.5f, SpeedGripFrom = 25f;
        static float AtSpeed(float sp) => 1f + SpeedGrip * Mathf.Max(0f, sp - SpeedGripFrom) / Mathf.Max(1f, SpeedGripFrom);
        /// <summary>How much of the snow's own grip (Surfaces: ice 0.45 of corduroy's) the edge feels: 1 all of it, 0 every snow holds as corduroy does.</summary>
        public static float SnowGrip = 0.8f;
        /// <summary>How much of a ride's own grip (Ride.cs: the toboggan 0.4 of the board's) the edge's hold goes by (its power): the drift is the rest of it.</summary>
        public static float RideGrip = 0.4f;

        /// <summary>The turn a whole edge asks of the nose at this speed (rad/s), for the ride it is, on any snow: the
        /// arc v^2 / CarveG, never tighter than the sidecut, never slower than TurnLeast.</summary>
        public float TurnFull(float sp)
        {
            sp = Mathf.Max(sp, 0.5f);
            float g = CarveG * AtSpeed(sp) * Mathf.Max(0.5f, SideGrip) * feel.TurnRate;
            return Mathf.Min(Mathf.Max(sp * feel.TurnRate / CarveRadius, TurnLeast), g / sp);
        }
        /// <summary>The most the way the board goes can be turned at this speed on this snow (rad/s): what the edge holds.</summary>
        public float TurnHold(float sp)
        {
            sp = Mathf.Max(sp, 0.5f);
            return Mathf.Min(Mathf.Max(sp * feel.TurnRate / CarveRadius, TurnLeast), GripAt(sp) / sp);
        }

        /// <summary>The turn the finger asks for now (+ right; 1: all the edge holds on corduroy, more: a skid): the TURN
        /// setting is how much the same drag asks, the throw shaped (Shape); a tuck rides a flatter board.</summary>
        float Asked() => Shape(Steer * Mathf.Clamp(TurnScale, 0.25f, 4f), feel.SkidAt, feel.Dig) * Mathf.Lerp(1f, 0.7f, Tuck);

        /// <summary>(boardfeel) 0..1: how far the edge is dug in past a whole carve (RideFeel.Dig; 0 on a ride that skids there).</summary>
        public float DugIn => feel.Dig > 0f ? Mathf.Clamp01((Mathf.Abs(ask) - 1f) / feel.Dig) : 0f;

        /// <summary>
        /// In the air (aircontrol): the share of the whole air steer the finger asks for, -1..1. In proportion to the throw
        /// (no expo: the air is short, what is asked is had at once). In an air long enough to trick, a throw past FlickAt
        /// is a spin (RiderTricks), so there the whole air steer comes just short of it (AirReach of FlickAt): a drag
        /// steers, a flick spins.
        /// </summary>
        float AirAsked()
        {
            float th = Steer * Mathf.Clamp(TurnScale, 0.25f, 4f), a = Mathf.Abs(th);
            if (a <= DeadZone) return 0f;
            float reach = trickAir ? FlickAt * AirReach : 1f;
            return Mathf.Sign(th) * Mathf.Clamp01((a - DeadZone) / Mathf.Max(0.05f, reach - DeadZone));
        }
        /// <summary>In an air long enough to trick: the whole air steer at this share of the flick's throw (FlickAt).</summary>
        public static float AirReach = 0.9f;

        /// <summary>A throw (-1..1) to the turn it asks for: none in the dead zone, then the curve up to 1 (all the edge
        /// holds on corduroy) at SkidAt of the throw, then on in a straight line to 1 + SkidOver at the whole throw.
        /// `ride`: the ride's own share of SkidAt (RideFeel.SkidAt); `dig`: its RideFeel.Dig, in SkidOver's place.</summary>
        public static float Shape(float throw_, float ride = 1f, float dig = 0f)
        {
            float a = Mathf.Abs(Mathf.Clamp(throw_, -1f, 1f));
            if (a <= DeadZone) return 0f;
            a = (a - DeadZone) / (1f - DeadZone);
            float knee = Mathf.Clamp(SkidAt * ride, 0.3f, 1f);
            float u = a <= knee ? Mathf.Pow(a / knee, InputExpo) : 1f + (dig > 0f ? dig : SkidOver) * (a - knee) / Mathf.Max(1e-3f, 1f - knee);
            return Mathf.Sign(throw_) * u;
        }
        /// <summary>Shape undone: the throw that asks for this turn (1: the whole carve), for the test tools' bots.</summary>
        public static float Unshape(float turn, float ride = 1f, float dig = 0f)
        {
            float u = Mathf.Abs(turn);
            if (u <= 1e-5f) return 0f;
            float knee = Mathf.Clamp(SkidAt * ride, 0.3f, 1f);
            float a = u <= 1f ? knee * Mathf.Pow(u, 1f / InputExpo) : knee + (1f - knee) * Mathf.Min(1f, (u - 1f) / Mathf.Max(1e-3f, dig > 0f ? dig : SkidOver));
            return Mathf.Sign(turn) * Mathf.Min(1f, DeadZone + (1f - DeadZone) * a);
        }
        /// <summary>The whole throw's turn (1 + SkidOver, or 1 with no skid to ask for).</summary>
        public static float ShapeMost => ShapeMostOn(1f);
        public static float ShapeMostOn(float ride, float dig = 0f) => SkidAt * ride >= 1f ? 1f : 1f + (dig > 0f ? dig : SkidOver);

        /// <summary>For the test tools' bots: the finger that asks the nose to turn at `rate` rad/s now (+ right), the
        /// TURN setting and the tuck undone. Past what the throw can ask it is the whole throw.</summary>
        public float ThrowFor(float rate)
        {
            float full = TurnFull(Speed) * Mathf.Lerp(1f, 0.7f, Tuck);
            return Mathf.Clamp(Unshape(rate / Mathf.Max(1e-3f, full), feel.SkidAt, feel.Dig) / Mathf.Clamp(TurnScale, 0.25f, 4f), -1f, 1f);
        }
        /// <summary>The finger that carves no harder than the edge holds here (never into a skid): ThrowFor, capped at
        /// `most` of what this snow holds.</summary>
        public float CarveFor(float rate, float most = 0.95f)
        {
            float hold = TurnHold(Speed) * most;
            return ThrowFor(Mathf.Clamp(rate, -hold, hold));
        }

        /// <summary>The sideways pull across the way the board goes, smoothed (m/s^2, + right): what the body leans
        /// into, the camera kicks with and the spray and the edge's sound build on.</summary>
        public float LateralAccel => latSmooth;
        /// <summary>0..1: how hard the edge is biting now (the sideways pull against what the edge can give).</summary>
        public float Bite => biteNow;
        /// <summary>deg: how far the body leans into the turn (+ to the right), on a spring.</summary>
        public float BodyLean => bodyLean;
        /// <summary>0..1: how far the knees bend into a hard turn, on a spring.</summary>
        public float Crouch => crouchNow;
        /// <summary>m: the most the board sinks into deep powder (the look only).</summary>
        public static float DeepSink = 0.12f;
        /// <summary>m: how far the board sinks into deep snow (the look).</summary>
        public float Sink { get; private set; }

        /// <summary>
        /// The look of the ride: the board over on the edge it is on (the finger's, as the edge's own spring has it;
        /// in the air the finger tips it), with the chatter of a knock, a hard landing or rock under the board laid on
        /// it; the body leaning into the pull. Nothing here goes back into the motion.
        /// </summary>
        void EdgeStep(float dt)
        {
            float target = MaxLean * Mathf.Clamp(Airborne ? 0.55f * Mathf.Clamp(Asked(), -1f, 1f) : sideNow, -1f, 1f);
            float spring = LeanSpring * feel.TurnResponse;
            float acc = spring * spring * (target - edge) - 2f * spring * edgeVel;
            edgeVel += acc * dt;
            edge = Mathf.Clamp(edge + edgeVel * dt, -MaxLean, MaxLean);
            // the body: into the turn by its pull (the lean that holds a rider up against it) and by the edge
            // itself, on a softer spring than the board's edge so it rolls in rather than snapping; the knees bend
            // with how hard the edge is pushing
            float g = Mathf.Atan2(latSmooth, G) * Mathf.Rad2Deg * 0.45f;
            float mostLean = BodyLeanMost + BodyLeanDug * DugIn;
            float leanTo = Airborne || Crashed ? 0f : Mathf.Clamp(BodyLeanPull * g + BodyLeanSlide * sideNow, -mostLean, mostLean);
            float bs = BodySpring;
            bodyLeanVel += (bs * bs * (leanTo - bodyLean) - 2f * bs * bodyLeanVel) * dt;
            bodyLean += bodyLeanVel * dt;
            float crouchTo = Airborne || Crashed ? 0f : Mathf.Clamp01(0.75f * biteNow + 0.35f * Mathf.Abs(sideNow));
            crouchVel += (bs * bs * (crouchTo - crouchNow) - 2f * bs * crouchVel) * dt;
            crouchNow = Mathf.Clamp01(crouchNow + crouchVel * dt);
            if (Tube && !Airborne) { Lean = Mathf.Lerp(Lean, Steer * 0.35f, 1f - Mathf.Exp(-dt * 6f)); return; }
            Lean = edge + (wobble > 0f ? MaxLean * 0.3f * Mathf.Sin(churnT * 13f) * Mathf.Min(1f, wobble / 0.35f) : 0f);
        }

        /// <summary>
        /// The hill's own fall line at (x, z), as a heading: which way the ground falls at five places across the hill
        /// (FallReach either side), each over FallBase m, the gentler ground counting for far more. So a kicker or a
        /// roller under the board does not turn it, and beside something steep (a ridge's flank, a cliff band's face,
        /// a bank) it is still the way the rideable snow runs: down a ridge's crest, along a band's bench. `was`
        /// where it is as good as level or falls back up the hill.
        /// </summary>
        static float FallAt(float x, float z, float was)
        {
            float b = FallBase, sx = 0f, sz = 0f;
            for (int i = -2; i <= 2; i++)
            {
                float px = x + i * 0.5f * FallReach;
                float gx = Slope.Height(px - b, z) - Slope.Height(px + b, z), gz = Slope.Height(px, z - b) - Slope.Height(px, z + b);   // (the drop each way)
                float drop = Mathf.Sqrt(gx * gx + gz * gz);
                if (drop < 0.06f * b) continue;
                float steep = drop / (2f * b) / FallGentle;
                float w = (i == 0 ? 2f : 1f) / (1f + steep * steep * steep * steep);
                sx += w * gx / drop; sz += w * gz / drop;
            }
            float m = Mathf.Sqrt(sx * sx + sz * sz);
            if (m < 1e-3f || sz < -0.5f * m) return was;
            return Mathf.Clamp(Mathf.Atan2(sx, sz), -FallLineMax, FallLineMax);
        }
        float fallSeen; int fallClock;   // the hill's fall line as last looked at (every fourth step: it is followed slowly anyway)

        bool groundKnown;   // groundVy is last step's: the snow's own vertical speed under the board then
        /// <summary>The snow's surface slope along the path this step: its rise per metre gone (the test tools).</summary>
        public float PathSlope { get; private set; }

        /// <summary>
        /// The snow the board rides at (x, z), going along `d`: the drawn snow averaged over the board's length along
        /// its line (a 1.5 m board bridges the mesh's facets and seams; it does not drop into each crease), never more
        /// than SnowSink under the drawn snow itself. A roof is ridden as it is.
        /// </summary>
        float SnowUnder(float x, float z, float refY, Vector2 d, out Roofs.Roof roof)
        {
            if (Roofs.Under(x, z, refY, out float y, out _, out roof)) return y;
            float a = BoardLength * 0.25f, b = BoardLength * 0.5f;
            float ax = d.x * a, az = d.y * a, bx = d.x * b, bz = d.y * b;
            float here = Slope.DrawnHeight(x, z);
            float mean = 0.25f * (here + Slope.DrawnHeight(x - ax, z - az) + Slope.DrawnHeight(x + ax, z + az))
                       + 0.125f * (Slope.DrawnHeight(x - bx, z - bz) + Slope.DrawnHeight(x + bx, z + bz));
            return Mathf.Max(mean, here - SnowSink);
        }

        Vector3 GroundStep(float dt, Vector3 p, Vector3 v)
        {
            // ---- where it is: which way the ground under the board faces (a roof's pitch, or the snow's)
            if (!Roofs.Under(p.x, p.z, p.y, out _, out Vector3 n, out var roofHere)) n = Slope.Normal(p.x, p.z);
            OnRock = !Tube && roofHere == null && RockFace.IsRock(n, p.x, p.z);
            Vector3 downS = Vector3.ProjectOnPlane(Vector3.down, n);
            float slopeS = downS.magnitude;   // (the sine of the ground's slope)

            // ---- what it is doing: its speed and the way it is going, read from its velocity (without last step's
            //      nudge onto the snow, fixVy, which is not riding)
            Vector3 vIn = v - Vector3.up * fixVy;
            float sp = vIn.magnitude;
            float flat = Mathf.Sqrt(v.x * v.x + v.z * v.z);
            float line = flat > 0.5f ? Mathf.Clamp(Mathf.Atan2(v.x, v.z), -MaxHeading, MaxHeading) : Heading;

            // ---- the snow underfoot here (a roof is its own thing; rock answers the push late)
            if (roofHere == null && !OnRock) { Underfoot = Surfaces.Surface(p.x, p.z); snowFeel = Surfaces.Feel(Underfoot, sp); }
            else { Underfoot = default; snowFeel = OnRock ? Summit.SnowFeel.Rock : Summit.SnowFeel.Firm; }
            // (deep snow: the board sinks into it over a moment, DeepSinkIn, and comes up out of it quicker: its drag
            // goes with how far it has sunk. And it sinks a little in the look too)
            {
                float deepHere = Underfoot.Deep;
                deepIn = Mathf.Lerp(deepIn, deepHere, 1f - Mathf.Exp(-dt / (deepHere > deepIn ? Surfaces.DeepSinkIn : Surfaces.DeepSinkOut)));
            }
            Sink = Tube ? 0f : DeepSink * deepIn;

            // ---- 1. the snow's own fall line here (the hill's, a moment behind): what "sideways" is across, where a
            //      board left to itself eases back to, where a tube's nose swings. And the run's heading, for the camera
            {
                if (roofHere != null) fallSeen = slopeS > 0.02f && downS.z > -0.5f * slopeS ? Mathf.Clamp(Mathf.Atan2(downS.x, downS.z), -FallLineMax, FallLineMax) : FallLine;
                else if (fallClock++ % 4 == 0) fallSeen = FallAt(p.x, p.z, FallLine);
                FallLine = Mathf.Lerp(FallLine, fallSeen, 1f - Mathf.Exp(-dt / FallLineLag));
                RunNow = RunHeading(p.z) * Mathf.Clamp01((sp - 5f) / 5f);
            }

            // ---- 2. what turns the way it is going: gravity across the path (the snow's tilt, as it lies on the map),
            //      and the finger's push across the fall line against the snow's resistance to the slide
            float sinL = Mathf.Sin(line), cosL = Mathf.Cos(line);
            float sideSlope = G * Pace * n.y * (n.x * cosL - n.z * sinL);
            float sideEdge = 0f, brake = 0f, yaw, thrown = 0f, fingerTurn;
            float across = Mathf.Max(flat, 2f);
            float headWas = Heading;
            if (Tube)
            {
                line = Mathf.Clamp(line + sideSlope / across * dt, -MaxHeading, MaxHeading);
                // a tube has no edge: gravity has it, leaning nudges its nose round, slowly, the nose swings back
                // down the snow's own fall line, and the way it slides follows the nose a moment behind
                float nose = Heading;
                // (ridetune: its own TURN SHARPNESS is how hard it leans, its GRIP how soon it goes where it points)
                float leanTurn = Steer * 0.75f * TubeOwn(feel.TurnRate);
                yaw = leanTurn - Mathf.Sin(nose - FallLine) * 1.1f * Mathf.Clamp01(sp / 5f);
                fingerTurn = leanTurn;
                nose = Mathf.Clamp(nose + yaw * dt, -MaxHeading, MaxHeading);
                line = Mathf.Lerp(line, nose, 1f - Mathf.Exp(-2.5f * TubeOwn(feel.Grip) * dt));
                Heading = nose;
                Slip = 0f; Side = flat * Mathf.Sin(line - FallLine); sideNow = 0f;
            }
            else
            {
                float asked = Asked();
                bool released = Mathf.Abs(asked) < 1e-4f;
                pushing = !released;
                easeFor = released ? easeFor + dt : 0f;
                // (a flat spin on the snow begins, RiderGroundSpin: the swipe's own moment of drag is taken back, the edge it
                // put the board on with it)
                if (GroundSpinning && !spinSeen) ask = 0f;
                spinSeen = GroundSpinning;
                // what the snow and the ride hold: the sideways pull the edge can give (grip), and how soon the way the
                // board goes follows its nose (bite: softer snow and a ride with no edge drift further)
                float grip = GripAt(sp);
                float bite = Mathf.Max(0.2f, snowFeel.bite) * Mathf.Max(0.15f, feel.Grip);
                float turnFull = TurnFull(sp);
                // ---- the edge follows the finger: it starts over at once and is nine tenths there in EdgeTime (the rider's
                //      weight going over; the way the board goes then follows its nose, below, so nothing steps)
                {
                    float tau = Mathf.Max(0.005f, EdgeTime / 2.3f) / (feel.TurnResponse * Mathf.Sqrt(Mathf.Max(0.2f, snowFeel.bite)));
                    // (boardfeel: a share of it, the rider's weight, comes behind the rest: the turn starts at once and builds.
                    // `ask` may have been set from outside, a reset or a flat spin: the two parts start from it)
                    if (Mathf.Abs(askFirst + askLast - ask) > 1e-4f) { askFirst = ask * (1f - feel.Weight); askLast = ask * feel.Weight; }
                    askFirst = Mathf.Lerp(askFirst, asked * (1f - feel.Weight), 1f - Mathf.Exp(-dt / tau));
                    askLast = Mathf.Lerp(askLast, asked * feel.Weight, 1f - Mathf.Exp(-dt / (tau * (released ? WeightOff : WeightLag))));
                    ask = askFirst + askLast;
                    if (released && Mathf.Abs(ask) < 0.002f) ask = 0f;
                }
                // ---- the edge turns the nose: a steady drag is a steady arc. The nose is never further in past the way
                //      the board goes than a skid's (SkidSlip)
                float turnHold = TurnHold(sp) * (1f + feel.Dig * DugIn);   // (boardfeel: dug in, the edge holds more)
                float lineWas = line;
                float nose = Mathf.Clamp(Heading, line - SkidSlip, line + SkidSlip);
                nose += ask * turnFull * dt;
                fingerTurn = ask * turnFull;
                if (feel.Vehicle) nose += VehiclePull(dt, Mathf.Clamp(asked, -1f, 1f), sp) / across * dt;   // (a paddle stroke: RiderVehicle)
                nose = Mathf.Clamp(nose, line - SkidSlip, line + SkidSlip);
                // ---- the snow turns the way the board goes after its nose: a moment behind (GripLag), and no faster than
                //      the edge holds. Asked for more, the nose stays swung in: a skid
                float lagNow = Mathf.Max(0.01f, GripLag / bite);
                {
                    float lag = lagNow;
                    float step = (nose - line) * (1f - Mathf.Exp(-dt / lag));
                    float most = turnHold * dt;
                    line = Mathf.Clamp(line + Mathf.Clamp(step, -most, most), -MaxHeading, MaxHeading);
                }
                sideEdge = (line - lineWas) * across / dt;
                // ---- let go: the nose settles onto the way the board goes, it runs straight (CoastTime), and then
                //      gravity across the path has its share (FallPull): a flat board comes round to the fall line. With
                //      the finger on, the edge holds against it
                float gravity = 0f;
                if (released)
                {
                    nose = Mathf.Lerp(nose, line, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, AlignTime)));
                    float k = Mathf.SmoothStep(0f, 1f, (easeFor - CoastTime * feel.Coast) / Mathf.Max(dt, ReturnIn)) * (1f - Mathf.Clamp01(Mathf.Abs(ask) / 0.08f));
                    gravity = sideSlope * FallPull * k;
                    float turned = gravity / across * dt;
                    float to = Mathf.Clamp(line + turned, -MaxHeading, MaxHeading);
                    nose += to - line; line = to;
                }
                sideSlope = gravity;
                Heading = Mathf.Clamp(nose, -MaxHeading, MaxHeading);
                Slip = Heading - line;
                Side = flat * Mathf.Sin(line - FallLine);
                sideNow = Mathf.Clamp(ask / ShapeMostOn(feel.SkidAt, feel.Dig) + 0.35f * Mathf.Clamp(Slip / Mathf.Max(0.05f, SkidSlip), -1f, 1f), -1f, 1f);
                // ---- what it costs: a carve next to nothing, a skid a lot (the more the nose is swung in past a
                //      carve's own few degrees, and no more than the snow can push back with)
                // (a carve's own slip is the way it goes following its nose a moment behind: not a skid, on any snow or ride)
                float carveSlip = Mathf.Min(0.7f * SkidSlip, Mathf.Abs(line - lineWas) / dt * lagNow + 0.05f);
                float skidding = Mathf.Clamp01((Mathf.Abs(Slip) - carveSlip) / Mathf.Max(0.05f, SkidSlip - carveSlip));
                brake = SkidBrake * feel.SkidBrake * skidding * Mathf.Clamp01(sp / 8f) * Mathf.Min(1f, grip / Mathf.Max(1f, CarveG * AtSpeed(sp)))
                      + CarveDrag * Mathf.Min(1f, ask * ask);
                thrown = skidding;
                // (the look: the pull across the path, and how hard that is for the edge, built fast and let go slower)
                latSmooth = Mathf.Lerp(latSmooth, sideEdge, 1f - Mathf.Exp(-dt / 0.05f));
                float biteTo = Mathf.Clamp01(Mathf.Abs(latSmooth) / Mathf.Max(1f, grip));
                biteNow = Mathf.Lerp(biteNow, biteTo, 1f - Mathf.Exp(-dt / (biteTo > biteNow ? 0.06f : 0.25f)));
            }
            // ---- coming into a jump it is aimed at, the thumb light: the way it goes and its nose are eased, together,
            //      onto the jump's line (RiderLipAlign: a help, never a hold; the finger's own turn above is untouched)
            {
                float eased = LipAlignTurn(dt, p, line, sp, fingerTurn);
                if (eased != 0f)
                {
                    float to = Mathf.Clamp(line + eased, -MaxHeading, MaxHeading);
                    Heading = Mathf.Clamp(Heading + (to - line), -MaxHeading, MaxHeading); line = to;
                }
            }
            // the body onto its edge (the look)
            EdgeStep(dt);
            // stalled: swing back downhill, down this ground's own fall line (on a valley's wall or a ridge's flank that
            // is across the mountain, not down it), as near as the board's nose may point
            if (sp < 3f)
            {
                float fallHeading = slopeS > 0.07f ? Mathf.Clamp(Mathf.Atan2(downS.x, downS.z), -MaxHeading, MaxHeading) : 0f;
                float k = 1f - sp / 3f;
                line = Mathf.MoveTowards(line, fallHeading, dt * 1.4f * k);
                if (!Tube) { Heading = Mathf.MoveTowards(Heading, line, dt * 2.5f * k); Slip = Heading - line; }
            }
            yaw = (Heading - headWas) / dt;
            SideEdge = sideEdge; SideSlope = sideSlope;
            // (thrown across from one way to the other: a burst of spray, once a throw. Only the look)
            Sliding = thrown > 0.5f && sp > 6f;
            if (!Sliding) wasSliding = false;
            else if (!wasSliding) { wasSliding = true; Skidded?.Invoke(sp); }
            yawSmooth = Mathf.Lerp(yawSmooth, yaw, 1f - Mathf.Exp(-dt / YawEase));
            YawRate = yawSmooth;
            var d = new Vector2(Mathf.Sin(line), Mathf.Cos(line));

            // ---- 3. the snow along the way it is going: the slope of the path, measured on the surface the board rides
            float g0 = -(n.x * d.x + n.z * d.y) / Mathf.Max(n.y, 0.05f);            // (the ground's own slope that way: where to look)
            float look = Mathf.Max(0.02f, sp * dt / Mathf.Sqrt(1f + g0 * g0));
            float snowHere = SnowUnder(p.x, p.z, p.y, d, out roofHere);
            float snowAhead = SnowUnder(p.x + d.x * look, p.z + d.y * look, p.y, d, out var roofNext);
            // (onto or off a roof the surface steps: that is an edge to fly off, below, not a slope to ride)
            bool roofEdge = roofHere != roofNext;
            float g = roofEdge ? g0 : (snowAhead - snowHere) / look;
            PathSlope = g;
            float cosP = 1f / Mathf.Sqrt(1f + g * g), sinP = g * cosP;

            // ---- the snow falls away faster than gravity can follow (a kicker's lip, a crest, the edge of a drop): fly.
            //      Decided here, before the board is laid onto the new slope: it leaves as it came, with the speed over
            //      the ground it had and the vertical speed the snow had just before it fell away. (Laid onto the
            //      falling snow first, it was turned down the drop and left a quarter of its speed on the lip)
            // (set down this step, by a new run, a getting up or the test tools: there is no "before" to fall away from)
            if (!groundKnown) { groundVy = sp * sinP; groundKnown = true; }
            bool lip = sp * sinP < groundVy - G * dt * 1.2f;
            // (never more than 2 m/s off the ground's own line here: where the snow tips over a long crest rather than
            // breaks at a lip, the board has tipped with it, and it only leaves if the snow still falls away from that)
            float tipped = sp * g0 / Mathf.Sqrt(1f + g0 * g0);
            Vector3 asCame = new Vector3(d.x * flat, Mathf.Clamp(groundVy, tipped - 2f, tipped + 2f), d.y * flat);
            if (lip && sp > 7f && !roofEdge && Undercut <= 0f && !popPending && n.y >= 0.62f && FallsAway(p, asCame))
            {
                Speed = sp;
                return TakeOff(p, asCame, 0.08f);
            }

            // ---- 4. the speed: gravity down the path, the air, the snow, and the little a sideways slide costs
            sp -= G * Pace * sinP * dt;
            if (sp < 0f) sp = 0f;   // (run out up a rise: it stops, and the stalled board's rules turn it downhill)
            if (sp > 1e-3f)
            {
                // momentum builds while you hold speed, and drains when you scrub it away
                if (sp > 20f) Flow = Mathf.Min(1f, Flow + dt / 14f);
                else if (sp < 12f) Flow = Mathf.Max(0f, Flow - dt / 3f);
                // (momentum carries you up to about 170 km/h; past that the air takes over again, so it never runs away)
                float flowK = Mathf.Lerp(1f, FlowDrag, Flow * Mathf.Clamp01((52f - sp) / 8f));
                // (the snow underfoot: its own friction, and what the board has to plough through)
                float drag = (Tube ? DragOpen * 1.15f : Mathf.Lerp(DragOpen, DragTuck, Tuck)) * feel.Drag * (BoostTime > 0f ? 0.6f : 1f) * flowK * sp * sp
                           + snowFeel.drag * sp * sp
                           + Mathf.Min(snowFeel.deep * sp * sp, Surfaces.DeepMost * G) * deepIn
                           + (Tube ? Friction * 1.3f * snowFeel.friction : Friction * snowFeel.friction + (OnRock ? RockFriction : 0f)) * G * n.y;
                sp -= Mathf.Min(sp, (drag + brake) * dt);
            }
            if (BoostTime > 0f) sp += BoostAccel * dt;
            if (feel.Vehicle) sp = VehicleDrive(dt, sp, sinP, slopeS);   // (the paddle, the engine, the bear's legs: RiderVehicle)
            if (sp < 3f)
            {
                // a stalled board is eased on along its line, never up the ground's own slope (on anything steeper
                // than a degree: the push is three times gravity's pull on a 4-degree slope)
                bool uphill = slopeS > 0.02f && sinP / slopeS > 0.05f;
                if (!uphill) sp += 6f * dt;
            }
            // (tracked snow, crust and ice chatter under the board: the look and the sound only)
            if (snowFeel.chatter > 0.05f && sp > 6f && !Tube) wobble = Mathf.Max(wobble, 0.13f * snowFeel.chatter);
            if (OnRock && sp > 3f)
            {
                wobble = Mathf.Max(wobble, 0.3f);   // (the body chatters: the look only)
                rockScrapeT -= dt;
                if (rockScrapeT <= 0f) { rockScrapeT = 0.18f; Scraped?.Invoke(Mathf.Clamp(sp * 0.25f, 1f, 8f)); }
            }

            // ---- 5. what stands in the way: something tall met square on is a crash, anything else is slid along
            Vector3 vt = new Vector3(d.x * cosP, sinP, d.y * cosP) * sp;
            if (sp > 0.2f)
            {
                Vector3 was = vt;
                if (Contact(dt, p, ref vt)) return vt;
                if (vt != was)
                {
                    float h = Mathf.Sqrt(vt.x * vt.x + vt.z * vt.z), h0 = Mathf.Sqrt(was.x * was.x + was.z * was.z);
                    sp *= h0 > 1e-4f ? Mathf.Min(1f, h / h0) : 0f;
                    if (h > 0.05f)
                    {
                        // (slid along its face: the board is turned with the way it goes, by as much, so the face
                        // leaves no slip behind for the edge to kick against)
                        float turned = Mathf.Clamp(Mathf.Atan2(vt.x, vt.z), -MaxHeading, MaxHeading) - line;
                        line += turned;
                        if (Mathf.Abs(turned) > 0.02f) easeFor = Mathf.Min(easeFor, 0f);   // (turned off its way: the board eases back from here, as if just let go)
                        d = new Vector2(Mathf.Sin(line), Mathf.Cos(line));
                        Heading = Mathf.Clamp(Tube ? line : Heading + turned, -MaxHeading, MaxHeading);
                    }
                    vt = new Vector3(d.x * cosP, sinP, d.y * cosP) * sp;
                }
            }
            Speed = sp;

            // ---- the look of it (from the motion, never into it): how much the board is being thrown sideways, and how hard it is over on its edge
            float sliding = Tube ? Mathf.Clamp01(Mathf.Abs(Mathf.DeltaAngle(line * Mathf.Rad2Deg, Heading * Mathf.Rad2Deg)) * Mathf.Deg2Rad * 4f)
                                 : thrown * Mathf.Clamp01(sp / 6f);
            Skid = Mathf.Lerp(Skid, sliding, 1f - Mathf.Exp(-dt * 10f));
            Carve = Mathf.Lerp(Carve, Tube ? 0f : Mathf.Clamp01(Mathf.Abs(edge) / MaxLean) * Mathf.Clamp01(sp / 8f), 1f - Mathf.Exp(-dt * 12f));

            // ---- 6. follow the snow: where the board is next, and the vertical speed that puts it there. Anything
            //      low in the way lifts it, smoothly (overLift: the legs take it up and over; it is not a slope and
            //      not a jump). What is not riding in that vertical speed is kept apart (fixVy)
            float hd = sp * cosP * dt;
            float churn = Lift + Undercut * (0.3f + 0.08f * Mathf.Sin(churnT * 9f));   // lifted on the churning snow
            float liftWas = overLift;
            OverLiftStep(dt, p.x + d.x * hd, p.z + d.y * hd, d, sp, roofNext != null);
            float hereY = snowHere + liftWas + R + churn;
            float wantY = (roofEdge ? snowAhead : snowHere + g * hd) + overLift + R + churn;
            float surfVy = roofEdge ? (snowAhead - snowHere) / dt : vt.y;   // (the snow's own rise or fall under the path: what tells a lip from a slope)
            float vy = (wantY - p.y) / dt;
            float fix = vy - vt.y;
            AboveGround = 0f;

            // carried on the avalanche's debris: it holds the board down in it, no jumping off and no flying off
            // its lumps (or off the slope's features under it)
            if (Undercut > 0f) { popPending = false; groundVy = surfVy; fixVy = fix; return new Vector3(vt.x, vy, vt.z); }
            if (popPending)
            {
                popPending = false;
                Jumped?.Invoke();
                // pop up off the snow; on a face that tilts back up the hill, push straight up rather than
                // along its normal, which would send a slow rider backwards
                Vector3 popDir = n.z < 0f ? Vector3.Slerp(n, Vector3.up, 0.85f) : n;
                float pop = Mathf.Lerp(5.5f, 8f, Mathf.Clamp01(popHold / 0.8f)) * feel.Pop;
                // Super Jump: SuperJumpLift times the height, straight up off the snow so the extra air is height,
                // not a launch down the hill (height goes with the square of the pop's speed)
                bool super = SuperJumpTime > 0f && !Tube;
                if (super) { pop *= Mathf.Sqrt(SuperJumpLift); popDir = Vector3.Slerp(popDir, Vector3.up, 0.5f); }
                var leave = TakeOff(p, (lip && sp > 7f ? asCame : vt) + popDir * pop, 0.15f);   // (off a lip: as it came, not laid down the drop)
                superAir = super;
                return leave;
            }
            // off a roof's edge (the eave, the gable's end), or onto a roof lower down: into the air, as off any lip
            if ((roofHere != null || roofNext != null) && wantY < hereY - 0.4f) { RoofStep(null); return TakeOff(p, vt, 0.08f); }
            // (or already past the edge: down on its very edge, the step carried the board off it)
            if (roofHere == null && roofUnder != null && p.y > hereY + 0.4f) { RoofStep(null); return TakeOff(p, vIn, 0.08f); }
            // a face too steep to ride: you are falling, not riding
            if (n.y < 0.62f)
            {
                // off the edge of a drop: the face falls away from the way you are going, so you leave it on your own
                // line (laid onto that face, the speed into the air would be taken away, or turned back up the hill)
                // (the fall counts from where you last stood on rideable snow, not from each touch on the way down)
                if (Vector3.Dot(vIn, n) >= 0f) return TakeOff(p, vIn, 0.05f, false);
                // running into a wall that rises in front must not turn the speed into a launch straight up, so the
                // climb is capped at the ground's own rate
                vt.y = Mathf.Min(vt.y, Mathf.Max(groundVy, 0f) + 1.5f);
                return TakeOff(p, vt, 0.05f, false);
            }

            groundVy = surfVy; fixVy = fix;
            DropFrom = p;
            RoofStep(roofHere);
            return new Vector3(vt.x, vy, vt.z);
        }
    }
}
