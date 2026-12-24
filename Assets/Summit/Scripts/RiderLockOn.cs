using System.Collections.Generic;
using UnityEngine;

namespace Summit
{
    /// <summary>
    /// Lock-on (loggrind): a rider who rides into a ride-on feature's entry on the snow is taken onto it, instead of
    /// having to land on it from the air.
    ///
    /// From the snow: within LockSide of its edge either side, from LockLead seconds of travel above its entry to a
    /// little way down it, riding within LockAngle of its line and on a line that meets its entry (not one that passes
    /// it), and not steering away from it. The board hops across and up onto it (a smooth step over LockOffset, with a
    /// small arc: Hopped) and the grind is the usual one from there: aligned to its axis, paid by the metre from its
    /// entry on, popped off with a tap. Steering hard back the way it came before it reaches the entry lets go again.
    /// From the air: the old catch, a little wider (AirSide, AirOver, AirBefore); and a board in the air low over the
    /// entry (LowOver) is taken down onto it as it would be from the snow.
    /// A ride that cannot slide a rail (Rides: Rails) is still only knocked off one, by the old narrow rule.
    ///
    /// The same door serves every Course.Feature the rider slides: the park's boxes and rails, the feature lines'
    /// logs, boxes and rails, a roof's ridge, and a windfall's trunk (Windfall), which adds three things of its own
    /// here: its solids are let go of while the board is on it (HoldSolids), the board lies along it (GrindUp), and it
    /// is left with a small lift, not a rail's hop (ExitLift).
    /// </summary>
    public partial class Rider
    {
        /// <summary>Off, a feature is only come onto as it was before (the test tools compare).</summary>
        public static bool LockOn = System.Environment.GetEnvironmentVariable("LOCKON_OFF") != "1";
        /// <summary>From the snow: how far either side of the feature's edge (m), how long before its entry (s of travel, and
        /// in metres at least and at most), how far down it (m, and as a share of it), and within what angle of its line.</summary>
        public const float LockSide = 1.8f, LockLead = 0.28f, LockLeadMin = 3f, LockLeadMax = 12f, LockInto = 6f, LockIntoShare = 0.35f, LockAngle = 32f;
        /// <summary>(boardfeel) These for the ride it is (RideFeel.RailReach, RailAngle): the snowboard is only taken on from
        /// close by and lined up. In the air, no less than the old narrow catch (OldSide, OldOver).</summary>
        float LockSideNow => LockSide * feel.RailReach;
        float LockCos => Mathf.Cos(Mathf.Min(feel.RailAngle, 60f) * Mathf.Deg2Rad);
        const float OldSide = 0.65f, OldOver = 1f, OldBefore = 1.5f;
        float AirReachNow(float old, float wide) => Mathf.LerpUnclamped(old, wide, feel.RailReach);
        /// <summary>Steering this hard away from it, it is not taken; taken from beside it and not yet at its entry, steering
        /// harder than LockLetGoAt back the way it came for LockLetGoFor seconds lets go of it again.</summary>
        public const float LockSteerOff = 0.55f, LockLetGoAt = 0.8f, LockLetGoFor = 0.1f;
        /// <summary>From the air: either side of its edge (was 0.65), over its top (was 1.0), before its start (was 1.5).</summary>
        public const float AirSide = 1.15f, AirOver = 1.5f, AirBefore = 2.5f;
        /// <summary>Coming in by its entry in the air, no higher than this over its top (m), a board is taken down onto it as
        /// from the snow (a windfall's trunk, out on its own at the piste's edge, from higher).</summary>
        public const float LowOver = 1.5f, LowOverTree = 3.2f;

        /// <summary>Taken onto a feature from the snow, or from low over its entry (not landed on it).</summary>
        public System.Action<Course.Feature> LockedOnto;
        /// <summary>The grind the board is on (or was last on) began from the snow.</summary>
        public bool LockedOn { get; private set; }
        /// <summary>...and that time the board was in the air, low over its entry (not on the snow).</summary>
        public bool LockedFromAir { get; private set; }

        bool lockEasing; float lockT, lockDur, lockHop, lockSide, lockAway; Vector3 lockFrom, lockVel;

        /// <summary>
        /// Does the board come onto this feature this step? As ever (on it, or coming down on it: `onLine` its top there),
        /// or, `locked`, taken from the snow by its entry. s: how far along it the board is (negative: above its start).
        /// </summary>
        bool Catches(Course.Feature feat, Vector3 p, Vector3 v, Vector3 dir, float len, float s, out Vector3 onLine, out float along, out bool locked)
        {
            locked = false; onLine = default;
            along = Vector3.Dot(v, dir);
            if (along < 4f) return false;
            // only lined up with it (within 45 degrees): boarded from across it, the grind keeps only the speed along
            // it, and a rider crossing a box at 90 km/h was stopped in his tracks onto a 30 km/h slide
            Vector2 d2 = new Vector2(dir.x, dir.z).normalized, v2 = new Vector2(v.x, v.z);
            float flatSp = v2.magnitude, flatAlong = Vector2.Dot(v2, d2);
            bool wide = LockOn && Slides(feat);
            float bottom = p.y - R;
            float before = wide && Airborne ? AirReachNow(OldBefore, AirBefore) : OldBefore;
            if (s >= -before && s <= len * 0.8f)
            {
                onLine = Course.FeaturePoint(feat, s / len);
                float lateral = new Vector2(p.x - onLine.x, p.z - onLine.z).magnitude;
                float side = wide && Airborne ? AirReachNow(OldSide, AirSide) : OldSide, over = wide && Airborne ? AirReachNow(OldOver, AirOver) : OldOver;
                if (lateral <= feat.halfWidth + side && bottom >= onLine.y - feat.height - 0.3f && bottom <= onLine.y + over && flatAlong >= 0.707f * flatSp) return true;
            }
            if (!wide || JustMet(feat)) return false;   // (nor when it has just glanced off its side)
            // from the snow by its entry, or from low over it there (the hill throws a board off every roll: the last of
            // a small air that comes in over its entry is taken down onto it the same way)
            float lead = Mathf.Clamp(flatSp * LockLead, LockLeadMin, LockLeadMax);
            if (s < -lead || s > Mathf.Min(len * LockIntoShare, LockInto)) return false;
            if (flatAlong < LockCos * flatSp) return false;
            onLine = GrindPoint(feat, s, len);
            Vector2 right = new Vector2(d2.y, -d2.x);
            float w = Vector2.Dot(new Vector2(p.x - onLine.x, p.z - onLine.z), right);
            float reach = feat.halfWidth + LockSideNow;
            if (Mathf.Abs(w) > reach) return false;
            // (on the line it is riding it passes the entry by: aimed past it, it is left alone)
            // (with a metre to spare: a feature seldom lies dead along the lane a board comes down beside it)
            if (s < 0f && Mathf.Abs(w + Vector2.Dot(v2, right) / Mathf.Max(1f, flatAlong) * -s) > reach + feel.RailReach) return false;
            // (steering away from it on purpose)
            if (Mathf.Abs(w) > feat.halfWidth + 0.4f && Steer * w > 0f && Mathf.Abs(Steer) > LockSteerOff) return false;
            // (its top within a hop of the board; or the board low over it, and not on its way up)
            float up = onLine.y - bottom;
            if (Airborne)
            {
                if (up > 0.4f || -up > (Windfall.Is(feat.id) ? LowOverTree : LowOver)) return false;
                if (v.y - dir.y * along > 3.5f) return false;
            }
            else if (up > 1.6f || up < -1.0f) return false;
            LockedFromAir = Airborne;
            lockSide = Mathf.Abs(w) > feat.halfWidth + 0.4f ? Mathf.Sign(w) : 0f;   // (come from beside it, and which side)
            locked = true;
            return true;
        }

        /// <summary>Can this ride slide it? (A ride with no edges is knocked off a rail; everything slides a box and a windfall's wide trunk.)</summary>
        bool Slides(Course.Feature feat) => feel.Rails || feat.kind == Course.Kind.Box || Windfall.Is(feat.id);

        /// <summary>The feature's top s metres along it; above its start (s under 0), its line carried on up the hill at its entry's height over the snow.</summary>
        static Vector3 GrindPoint(Course.Feature feat, float s, float len)
        {
            if (s >= 0f) return Course.FeaturePoint(feat, s / len);
            // (s is metres along its own line, as TryGrind measures it: carried back along that line, not along the level)
            Vector3 e = Course.FeaturePoint(feat, 0f), d = feat.Dir;
            float x = e.x + d.x * s, z = e.z + d.z * s;
            return new Vector3(x, Slope.DrawnHeight(x, z) + (e.y - Slope.DrawnHeight(e.x, e.z)), z);
        }

        /// <summary>A grind begins: from the snow (locked), the step across onto it is set up; a windfall's solids are let go of.</summary>
        void LockBegin(Course.Feature feat, bool locked, Vector3 p, float s, float along)
        {
            LockedOn = locked; lockEasing = locked;
            HoldSolids(feat);
            if (!locked) return;
            lockFrom = p - (GrindPoint(feat, s, feat.Length) + Vector3.up * R);
            float w = new Vector2(lockFrom.x, lockFrom.z).magnitude;
            lockT = 0f; lockAway = 0f;
            // (there by its entry when taken above it; an unhurried step when taken beside it)
            lockDur = Mathf.Clamp(Mathf.Max(s < 0f ? -s / Mathf.Max(4f, along) : 0f, 0.18f + 0.08f * w + 0.07f * Mathf.Max(0f, lockFrom.y)), 0.18f, 0.5f);
            lockHop = Airborne ? 0f : Mathf.Clamp(0.15f + 0.1f * w, 0.15f, 0.45f);   // (from the air it comes down onto it: no hop)
            // (the way it was going, against the way the point it is taken to goes: carried into the step, so nothing of
            // its speed is taken off in one go)
            float len = feat.Length;
            Vector3 goes = (GrindPoint(feat, s + along * 0.02f, len) - GrindPoint(feat, s, len)) / 0.02f;
            lockVel = Vector3.ClampMagnitude(lastV - goes, 14f);
            grindOff = lockFrom;
            if (!Airborne) Hopped?.Invoke(lockHop + Mathf.Max(0f, -lockFrom.y));
            LockedOnto?.Invoke(feat);
        }

        /// <summary>How far off the feature's line the board still is this step: the step across from the snow (a smooth
        /// blend with a little arc over it), or, landed on, the old easing.</summary>
        Vector3 LockOffset(float dt)
        {
            if (!lockEasing) { grindOff *= Mathf.Exp(-dt * 12f); return grindOff; }
            lockT += dt;
            float k = Mathf.Clamp01(lockT / lockDur);
            if (k >= 1f) { lockEasing = false; grindOff = Vector3.zero; return grindOff; }
            // (a Hermite step: from where it was, going as it was across the line, to on the line and going along it)
            float k2 = k * k, k3 = k2 * k;
            grindOff = lockFrom * (2f * k3 - 3f * k2 + 1f) + lockVel * (lockDur * (k3 - 2f * k2 + k));
            // (and the hop over it: up and down again with no kick at either end)
            float hop = Mathf.Sin(Mathf.PI * k);
            return grindOff + Vector3.up * (lockHop * hop * hop);
        }

        /// <summary>Taken from beside it and not yet at its entry, steering hard back the way it came for a moment: let go of
        /// (v: the board's way on from here, shoved back out to that side, clear of it).</summary>
        bool LockLetGo(float dt, Course.Feature feat, ref Vector3 v)
        {
            if (!lockEasing || grindS >= 0f || lockSide == 0f) return false;
            lockAway = Steer * lockSide > 0f && Mathf.Abs(Steer) > LockLetGoAt ? lockAway + dt : 0f;
            if (lockAway < LockLetGoFor) return false;
            Vector3 d = feat.Dir;
            Vector3 right = new Vector3(d.z, 0f, -d.x).normalized;
            v = d * grindSpeed + right * (lockSide * 5f);
            lockEasing = false;
            return true;
        }

        /// <summary>How high the board is over the snow on this feature.</summary>
        float GrindAbove(Course.Feature feat, Vector3 p) => Windfall.Is(feat.id) ? Mathf.Max(0f, p.y - R - Slope.DrawnHeight(p.x, p.z)) : feat.height;

        /// <summary>The lift off a feature's end (a rail's little hop; a windfall's top is high enough already).</summary>
        static float ExitLift(Course.Feature feat) => Windfall.Is(feat.id) ? Windfall.ExitPop : 3.5f;

        /// <summary>The board's up on what it is sliding: straight up, but along a windfall's trunk the board lies on it.</summary>
        public Vector3 GrindUp
        {
            get
            {
                if (!Grinding || !Windfall.Is(GrindFeature.id)) return Vector3.up;
                Vector3 d = GrindFeature.Dir;
                Vector3 n = Vector3.up - d * d.y;
                return n.sqrMagnitude > 1e-4f ? n.normalized : Vector3.up;
            }
        }

        // ---------------------------------------------------------------- a windfall's solids

        List<Collider> held; int heldId; float heldFor;

        /// <summary>The trunk (and the tree that holds it) is solid to a rider who rides into its side; on it, the board
        /// lets go of it, until a moment after it has left.</summary>
        void HoldSolids(Course.Feature feat)
        {
            if (!Windfall.Is(feat.id)) return;
            ReleaseSolids();
            held = Windfall.SolidsOf(feat.id); heldId = feat.id; heldFor = 0.7f;
            Ignore(true);
        }

        int ignoredLive = -1;
        /// <summary>The held solids now live (enabled, in the world), as a count: changes when one is switched off or on.</summary>
        int LiveHeld()
        {
            int n = 0;
            for (int i = 0; i < held.Count; i++) if (held[i] != null && held[i].enabled && held[i].gameObject.activeInHierarchy) n++;
            return n;
        }

        void Ignore(bool on)
        {
            ignoredLive = on && held != null ? LiveHeld() : -1;
            if (held == null || ownCol == null) return;
            for (int i = 0; i < held.Count; i++)
                if (held[i] != null && (on || !over.Contains(held[i]))) Physics.IgnoreCollision(ownCol, held[i], on);
        }

        void ReleaseSolids() { Ignore(false); held = null; }

        /// <summary>Each step (after OverStep, which hands colliders back as it leaves them).</summary>
        void LockStep(float dt)
        {
            if (held == null) return;
            if (Grinding && GrindFeature.id == heldId) heldFor = 0.7f; else heldFor -= dt;
            if (heldFor <= 0f && rb != null)
            {
                // (not while the board is still in among them: let go of beside the trunk, it is clear of it first)
                Vector3 p = rb.position;
                for (int i = 0; i < held.Count && heldFor <= 0f; i++)
                    if (held[i] != null && (held[i].ClosestPoint(p) - p).sqrMagnitude < (R + 0.2f) * (R + 0.2f)) heldFor = 0.1f;
            }
            if (heldFor <= 0f) ReleaseSolids();
            else if (LiveHeld() != ignoredLive) Ignore(true);   // (only when the set changes: a solid switched off loses its IgnoreCollision)
        }

        /// <summary>The board met one of this windfall's solids within the last three seconds (rode into its side): it is not then taken onto it.</summary>
        bool JustMet(Course.Feature feat)
        {
            if (!Windfall.Is(feat.id)) return false;
            var cols = Windfall.SolidsOf(feat.id);
            if (cols == null) return false;
            for (int i = 0; i < cols.Count; i++)
                if (cols[i] != null && touched.TryGetValue(cols[i], out float at) && contactClock - at < 3f) return true;
            return false;
        }

        /// <summary>One of the solids the board has let go of (on a windfall, or just off it).</summary>
        bool Held(Collider c) => held != null && c != null && held.Contains(c);

        void LockReset() { ReleaseSolids(); lockEasing = false; LockedOn = false; LockedFromAir = false; }
    }
}
