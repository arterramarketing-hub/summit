using UnityEngine;

namespace Summit
{
    /// <summary>Marks a collider the rider can hit (a tree, a rock, an animal).</summary>
    /// <summary>(ridercrash) Someone the rider can run into who goes down when hit (MountainRiders): how they were moving, and knocking them over.</summary>
    public interface IPersonHit
    {
        Vector3 VelocityOf(Collider c);
        /// <summary>Who this is (a capsule is passed from one rider to the next: the same collider, someone else).</summary>
        int IdOf(Collider c);
        /// <summary>Hit: thrown down. False if nobody went down (already down, not one to knock over, nobody there).</summary>
        bool Knock(Collider c, Vector3 throwVelocity, Vector3 at);
    }

    public class Obstacle : MonoBehaviour
    {
        public string label = "Tree";
        /// <summary>A person on the mountain (null for everything else): hit, they ragdoll; the rider has one free hit a run (Rider.MeetPerson).</summary>
        public IPersonHit person;
        public bool always;   // knocks you down however lightly it touches (animals)
        /// <summary>A roof's solid, under the snow that is ridden (Roofs): riding past it on top is no close call.</summary>
        public bool roof;
        /// <summary>What the invincible rider smashes through: trees, rocks and animals. Everything else (cabins, cars,
        /// fences, lamp posts, lift towers and stations) stays solid.</summary>
        public bool Smashable => always || label == "Tree" || label == "Rock";
        /// <summary>A fir planted by a windfall (WindfallLook's stand: not the forest's own): how tall it stands out of
        /// the snow (m), for a snowball to know it by (Snowballs.TreeKind). 0 for anything else.</summary>
        public float standHeight;
        /// <summary>m: the snow drawn banked against it (a house's walls: Hamlets), out this far from its side, waist deep
        /// at the wall; drawn, not solid, so no one is stood up in it (StandClear). 0 for anything else.</summary>
        public float drift;

        /// <summary>
        /// This obstacle's own colliders, into `into` (cleared first): those under it that are not under another Obstacle
        /// nested in it (a windfall's planted firs are each their own).
        /// </summary>
        public void OwnColliders(System.Collections.Generic.List<Collider> into, bool inactiveToo = false)
        {
            into.Clear();
            GetComponentsInChildren(inactiveToo, into);
            for (int i = into.Count - 1; i >= 0; i--) if (into[i].GetComponentInParent<Obstacle>(true) != this) into.RemoveAt(i);
        }

        /// <summary>The same for its renderers.</summary>
        public void OwnRenderers(System.Collections.Generic.List<Renderer> into)
        {
            into.Clear();
            GetComponentsInChildren(false, into);
            for (int i = into.Count - 1; i >= 0; i--) if (into[i].GetComponentInParent<Obstacle>(true) != this) into.RemoveAt(i);
        }

        /// <summary>
        /// The point of a collider's surface nearest p, as Collider.ClosestPoint gives it; a solid that is not convex (a
        /// crag's broken rock, the ice in a crevasse) it cannot answer for, so for one of those: where a level line from
        /// p toward its middle meets it (or, missing it, where a line to its middle does; or its box).
        /// </summary>
        public static Vector3 Nearest(Collider c, Vector3 p)
        {
            if (!(c is MeshCollider m) || m.convex) return c.ClosestPoint(p);
            var b = c.bounds;
            Vector3 level = new Vector3(b.center.x, p.y, b.center.z) - p, mid = b.center - p;
            float reach = mid.magnitude + b.extents.magnitude;
            if (level.sqrMagnitude > 1e-6f && c.Raycast(new Ray(p, level.normalized), out var hit, reach)) return hit.point;
            if (mid.sqrMagnitude > 1e-6f && c.Raycast(new Ray(p, mid.normalized), out hit, reach)) return hit.point;
            return c.ClosestPointOnBounds(p);
        }

        /// <summary>The collider of this obstacle the rider last hit (Rider.HitCollider) if it is one of its own, else its first.</summary>
        public Collider HitBy(Rider r) => r != null && r.HitCollider != null && r.HitCollider.GetComponentInParent<Obstacle>() == this ? r.HitCollider : GetComponentInChildren<Collider>();
    }
}
