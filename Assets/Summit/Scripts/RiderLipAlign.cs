using UnityEngine;

namespace Summit
{
    /// <summary>
    /// Jump assist (lipalign): coming into a jump on the snow, the way the board goes is eased onto the jump's line, so
    /// it leaves the lip straight and near enough its middle to come down on the landing. A help, not a lock (the
    /// ride-on features' lock-on is RiderLockOn): nothing is taken hold of and nothing steps. Each step on the snow the
    /// way the board goes and its nose are turned together, a little, toward the jump's line (and, further out, a
    /// little in toward its middle), and that is all of it.
    ///
    /// Only for a rider plausibly aiming at it: on the snow, within LipLead seconds of travel of the lip (LipLeadMin to
    /// LipLeadMax m), across from its line by no more than the lip's own half width and LipSide, going within LipAngle
    /// of its line, and on a line that meets the lip (not one that passes beside it). Each of those eases the help in
    /// over its last part, so a rider at the edge of any of them feels next to nothing and there is no step.
    ///
    /// The thumb always wins: the help fades as the finger goes over (from LipSteerFrom of the throw) and is none at
    /// LipSteerOff, a firm drag, whichever way it is: a rider steering round a jump, off it, or onto it by hand is left
    /// to it. And against the finger, however light, it never takes back more than LipAgainst of the turn the finger
    /// is making: the board always turns the finger's way. It is weakest where the approach begins (LipFar of it) and
    /// whole at the lip, where the board is only straightened (the pull in toward the middle has gone by then:
    /// LipLatGone), and it never turns the board faster than LipTurnMost, nor than a share of what the edge holds
    /// (LipHoldShare).
    ///
    /// The jumps: every one with a lip of its own width and a landing below it (NextJump): the cruise kickers and the park's
    /// pair (Slope.Kicker: the line through the lip's middle the way the piste runs there), and a feature line's kickers, tables, step-downs, step-ups, gaps, spines, hips and wind lips
    /// (Lines: ridden down the lane, as each was laid and flown). Not the ones that run the whole width of the piste (a
    /// jump cliff, a blind roll, a rock step, the start's lip, a band's ledges): there is no line to be on, only the
    /// piste. Not rollers (no lip, no landing).
    ///
    /// One number a ride: RideFeel.JumpAssist (1 on every ride as it ships), on LipStrength, the TUNE tab's.
    /// </summary>
    public partial class Rider
    {
        /// <summary>Off, nothing here turns the board (the test tools compare).</summary>
        public static bool LipAlign = System.Environment.GetEnvironmentVariable("LIPALIGN_OFF") != "1";
        /// <summary>How much of it there is (0 none, 1 as tuned, 2 twice as firm): on LipGain, with the ride's own (RideFeel.JumpAssist).</summary>
        public static float LipStrength = 1f;
        /// <summary>How long before the lip it begins (s of travel; and in metres at least and at most).</summary>
        public static float LipLead = 0.9f, LipLeadMin = 8f, LipLeadMax = 45f;
        /// <summary>How far outside the lip's own half width it still reaches (m: eased out over it), and within what
        /// angle of the jump's line the board must be going (deg: eased out over the last LipAngleEase of it).</summary>
        public static float LipSide = 1.5f, LipAngle = 20f, LipAngleEase = 0.4f;
        /// <summary>1/s: how fast what is left between the way the board goes and the jump's line is taken up, at the
        /// lip; the share of that where the approach begins.</summary>
        public static float LipGain = 5f, LipFar = 0.15f;
        /// <summary>The pull in toward the jump's middle: how hard the board is aimed in at it (the angle in is this
        /// times how far off it is, over the way to the lip and LipLatAhead m on), never by more than LipLatMost off the
        /// jump's line (rad); whole from LipLatWhole s of travel before the lip and gone by LipLatGone s before it,
        /// where the board is only straightened. It makes up about a quarter of how far off the board is.</summary>
        public static float LipLat = 0.8f, LipLatAhead = 8f, LipLatMost = 0.15f, LipLatWhole = 0.65f, LipLatGone = 0.3f;
        /// <summary>The thumb: whole below this much of the throw, none from this much (either way); and against the
        /// finger, never more than this share of the turn the finger is making.</summary>
        public static float LipSteerFrom = 0.08f, LipSteerOff = 0.45f, LipAgainst = 0.5f;
        /// <summary>Never faster than this (rad/s), nor than this share of what the edge holds here.</summary>
        public static float LipTurnMost = 0.5f, LipHoldShare = 0.3f;

        /// <summary>A jump's line: the middle of its lip on the map, the way it is ridden (a unit vector on the map), and half the width of its lip's top.</summary>
        public struct JumpLine { public Vector2 lip, dir; public float half; public string name; }

        /// <summary>0..1: how much of the help the board has this step (the test tools; 0 off the approach to any jump).</summary>
        public float LipAssist { get; private set; }
        /// <summary>What kept the help off this step (the test tools): 0 nothing, 1 off or the ride's state, 2 the thumb, 3 no
        /// jump ahead or not yet on its approach, 4 beside its lip, 5 going too far off its line, 6 on a line that passes it,
        /// 7 a ride-on feature it is coming onto.</summary>
        public int LipKept { get; private set; }
        /// <summary>The jump being helped onto (while LipAssist is over 0).</summary>
        public JumpLine LipJump => lipJump;

        JumpLine lipJump; bool lipHas; int lipClock; float lipAskedZ = float.NaN;

        /// <summary>
        /// The next jump with a lip of its own down the hill from (x, z), its lip no further than `reach` on: the nearest
        /// of the cruise kicker ahead, the park's kickers and a feature line's hits.
        /// </summary>
        public static bool NextJump(float x, float z, float reach, out JumpLine found)
        {
            found = default;
            float best = float.MaxValue;
            // ---- the cruise kickers: round their own middle (Slope.KickShape), ridden the way the piste runs there (PisteWay)
            if (Slope.NextKicker(z, out var at) && at.z - z <= reach)
            {
                best = at.z;
                found = new JumpLine { lip = new Vector2(at.x, at.z), dir = PisteWay(at.z), half = Slope.KickWidth * KickTop, name = "kicker" };
            }
            // ---- the park's pair, in the middle of the piste
            for (float zz = z; zz <= z + reach + 1f; zz += reach + 1f)
            {
                if (Course.At(zz) != Course.Section.Park) continue;
                float zs = Course.CycleBase(zz) + Course.ParkAt;
                foreach (float pk in Course.ParkKickers)
                {
                    float z0 = zs + pk, lipZ = z0 + Slope.KickRamp * 1.15f;
                    if (lipZ < z || lipZ - z > reach || lipZ >= best || Course.At(lipZ) != Course.Section.Park) continue;
                    best = lipZ;
                    found = new JumpLine { lip = new Vector2(Slope.Centre(z0), lipZ), dir = PisteWay(lipZ), half = Slope.KickWidth * 1.15f * KickTop, name = "park kicker" };
                }
            }
            // ---- a feature line's hits: down the lane, as each was laid and flown (Lines.RideIn), a turned one too
            for (float zz = z; zz <= z + reach + 1f; zz += reach + 1f)
            {
                if (!Lines.LineNear(zz, 0f, out var L)) continue;
                bool nat = L.style == Lines.Style.Natural;
                for (int i = 0; i < L.hits.Length; i++)
                {
                    ref var h = ref L.hits[i];
                    if (!h.Air) continue;
                    float lipZ = h.LipZ;
                    if (lipZ < z || lipZ - z > reach || lipZ >= best) continue;
                    best = lipZ;
                    float slope = (Slope.Centre(lipZ + 1f) - Slope.Centre(lipZ - 1f)) * 0.5f;
                    // (its top: what is inside its soft shoulders; a spine's is its crest, and a turned lip is crossed
                    // on the lane, off its own middle, so only the lane's own middle counts as on it)
                    float half = h.kind == Lines.Kind.Spine ? 0.3f * (h.half + 2f) : h.half - (nat ? 2.25f : 1.5f);
                    if (h.yaw != 0f) half = Mathf.Min(half, 2f);
                    found = new JumpLine { lip = new Vector2(Slope.Centre(lipZ) + h.lane, lipZ), dir = new Vector2(slope, 1f).normalized, half = Mathf.Max(1.2f, half), name = h.kind.ToString() };
                }
            }
            return best < float.MaxValue;
        }
        /// <summary>
        /// The way the piste runs from a kicker's lip (on the map, a unit vector): from 10 m above it to 30 m below, where a
        /// flight off it comes down. A kicker's own shape is square to the map, but its landing is the piste: where the
        /// piste swings across the hill, a board straightened square to the map would be flown off the side of it.
        /// </summary>
        static Vector2 PisteWay(float lipZ) => new Vector2((Slope.Centre(lipZ + 30f) - Slope.Centre(lipZ - 10f)) / 40f, 1f).normalized;

        /// <summary>The share of a kicker's whole width (Slope.KickWidth, out to where its shoulders end) that is its top.</summary>
        public const float KickTop = 0.45f;

        /// <summary>
        /// How far the way the board goes is turned toward the jump's line this step (rad, + to the right), on the snow
        /// at p going along `line` at sp (GroundStep's, after the finger's own turn, `finger` rad/s, + right): 0 anywhere
        /// but on the approach to a jump it is aimed at, with the thumb light.
        /// </summary>
        float LipAlignTurn(float dt, Vector3 p, float line, float sp, float finger)
        {
            LipAssist = 0f; LipKept = 1;
            if (!LipAlign || LipStrength <= 0f || feel.JumpAssist <= 0f || sp < 6f) return 0f;
            if (Undercut > 0f || GroundSpinning || OnRock || roofUnder != null || Mathf.Abs(SpinOut) > 0.05f) return 0f;
            float thumb = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(Steer) - LipSteerFrom) / Mathf.Max(0.01f, LipSteerOff - LipSteerFrom));
            LipKept = 2;
            if (thumb <= 0f) return 0f;
            LipKept = 3;
            // the jump ahead (looked for a few times a second, and again once its lip is behind)
            if (lipClock-- <= 0 || float.IsNaN(lipAskedZ) || p.z < lipAskedZ - 1f || (lipHas && p.z > lipJump.lip.y))
            {
                lipClock = 6; lipAskedZ = p.z;
                lipHas = NextJump(p.x, p.z, LipLeadMax + 4f, out lipJump);
            }
            if (!lipHas) return 0f;
            Vector2 d = lipJump.dir, right = new Vector2(d.y, -d.x);
            Vector2 to = new Vector2(lipJump.lip.x - p.x, lipJump.lip.y - p.z);
            float s = Vector2.Dot(to, d);                       // m to the lip, along its line
            float lead = Mathf.Clamp(sp * LipLead, LipLeadMin, LipLeadMax);
            if (s <= 0f || s > lead) return 0f;
            float w = -Vector2.Dot(to, right);                  // m off its line (+ to its right)
            float reach = lipJump.half + LipSide;
            LipKept = 4;
            if (Mathf.Abs(w) >= reach) return 0f;
            LipKept = 5;
            float e = Mathf.DeltaAngle(Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, line * Mathf.Rad2Deg) * Mathf.Deg2Rad;   // the way it goes, off the jump's line (+ right)
            float most = LipAngle * Mathf.Deg2Rad;
            if (Mathf.Abs(e) >= most) return 0f;
            // (on the line it is riding it passes the lip by: left alone)
            float meets = Mathf.Abs(w + Mathf.Tan(e) * s);
            LipKept = 6;
            if (meets >= reach + 1.5f) return 0f;
            LipKept = 7;
            // (a ride-on feature it could be taken onto from here: that is the lock-on's, RiderLockOn)
            if (LockNear(p, sp, s)) return 0f;
            float k = thumb
                    * (LipSide > 0f ? 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(w) - lipJump.half) / LipSide) : 1f)
                    * (1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(e) / most - (1f - LipAngleEase)) / Mathf.Max(0.01f, LipAngleEase)))
                    * (1f - Mathf.SmoothStep(0f, 1f, (meets - reach) / 1.5f));
            LipKept = 0;
            if (k <= 0f) return 0f;
            float near = 1f - s / lead;
            k *= Mathf.Lerp(LipFar, 1f, near);
            LipAssist = k;
            // where it should be going: along the jump's line, and (further out) a little in toward its middle
            float inward = Mathf.Clamp(-LipLat * w / (s + LipLatAhead), -LipLatMost, LipLatMost)
                         * Mathf.SmoothStep(0f, 1f, (s / sp - LipLatGone) / Mathf.Max(0.01f, LipLatWhole - LipLatGone));
            float rate = (inward - e) * LipGain * LipStrength * feel.JumpAssist * k;
            float cap = Mathf.Min(LipTurnMost, LipHoldShare * TurnHold(sp));
            // (against the finger: never more than a share of the finger's own turn, so the board still turns its way)
            if (finger * rate < 0f) cap = Mathf.Min(cap, LipAgainst * Mathf.Abs(finger));
            return Mathf.Clamp(rate, -cap, cap) * dt;
        }

        /// <summary>A ride-on feature this ride slides that the board is coming onto: by its entry (the lock-on's own lead and 4 m
        /// more, to its end) within the lock-on's reach of its line; or, further up (as far above its entry as the help itself
        /// reaches), lined up on it (within LockLinedUp m of its line, carried up the piste). One whose entry lies past the
        /// jump's lip (toLip m on) is come to after the jump, and the park's lanes lie close enough beside its kickers that a
        /// board on a kicker's left or right half can be as near a rail's lane 12 m past it: that one only counts for a board
        /// dead in line with it, by its own line carried straight back as well. The help keeps off, all the way in.</summary>
        public const float LockLinedUp = 1.2f;
        bool LockNear(Vector3 p, float sp, float toLip)
        {
            if (Tube || !LockOn) return false;
            bool park = Course.At(p.z) == Course.Section.Park || Course.At(p.z + 10f) == Course.Section.Park || Lines.JibNear(p.z) || Windfall.Near(p.z);
            if (!park) return false;
            Course.FeaturesNear(p.z, grindNear);
            float near = Mathf.Clamp(sp * LockLead, LockLeadMin, LockLeadMax) + 4f, lead = Mathf.Max(near, LipLeadMax);
            foreach (var feat in grindNear)
            {
                if (!Slides(feat)) continue;
                Vector3 dir = feat.Dir;
                float len = feat.Length, s = Vector3.Dot(p - feat.a, dir);
                if (s < -lead || s > len) continue;
                bool past = s < -near && -s >= toLip;   // (its entry lies past the jump's lip)
                Vector2 d2 = new Vector2(dir.x, dir.z).normalized, right = new Vector2(d2.y, -d2.x);
                Vector3 on = feat.a + dir * Mathf.Clamp(s, 0f, len);
                float off = Mathf.Abs(Vector2.Dot(new Vector2(p.x - on.x, p.z - on.z), right));
                // (well above the entry of one laid along the piste: its line carried up the piste, as the piste bends, not
                // straight back off its own end)
                if (s < -near && !Windfall.Is(feat.id))
                {
                    float lane = Mathf.Abs(p.x - (feat.a.x + Slope.Centre(p.z) - Slope.Centre(feat.a.z)));
                    // (one past the lip: only a board dead in line with it, by its own line and by its lane up the piste both)
                    off = past ? Mathf.Max(off, lane) : lane;
                }
                else if (past) continue;
                if (off <= feat.halfWidth + (s >= -near ? LockSide : LockLinedUp)) return true;
            }
            return false;
        }

        void LipReset() { lipHas = false; lipClock = 0; lipAskedZ = float.NaN; LipAssist = 0f; }
    }
}
