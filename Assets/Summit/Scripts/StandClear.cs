using UnityEngine;

namespace Summit
{
    /// <summary>
    /// Where a knocked-over bystander stands up (LiftEnds, MountainRiders: standclear). The thrown body comes to rest
    /// wherever it lands, often flat against a chalet's wall, a lift station, a fence or a rock, or slid in under a deck,
    /// and a person stood up where the body lay was standing in it: a lying body fits where a standing one (a capsule
    /// Radius round and Height tall) does not. So the spot is checked as a standing body: clear of anything solid, nothing
    /// over the head lower than that, feet on ground a person can stand on, at the level the body lay at (the snow, or the
    /// deck or step it lay on; on the snow, not in the snow drawn banked against a house's walls: Obstacle.drift), and not
    /// where the caller says no (a lift's queue, off the run). If it isn't, the nearest
    /// spot that is, in rings out to Within metres round it, the side away from what it lay in first; only where it can
    /// be reached from the body (from where the body last was clear, if it is in something) without going through
    /// anything, over a drop or off the deck's edge, and never into the rider's way. Failing that, the person's home
    /// (or, if no one can stand there now, the nearest spot round it that will do).
    /// The caller slides them there while they get up (Slide: never a jump).
    /// </summary>
    public static class StandClear
    {
        public const float Radius = 0.35f, Height = 1.8f;
        /// <summary>m: how far round the body to look for a clear spot; and the rings' spacing.</summary>
        public static float Within = 3.5f, Ring = 0.3f;
        /// <summary>m: how far up or down a deck can step and still be the deck the body lay on.</summary>
        public const float Level = 0.35f;
        /// <summary>m/s: the most a person is slid getting up (a scoot, not a snap); and the least time it takes (s).</summary>
        public static float SlideSpeed = 1.6f, SlideMin = 0.9f;
        /// <summary>Off only for the test tools' before numbers: stood up where the body lay, as before.</summary>
        public static bool On = true;
        /// <summary>Stood up somewhere other than where the body lay, and of those sent home (for the tests).</summary>
        public static int Moved, Homed;
        /// <summary>ms: the longest one Find has taken (for the tests).</summary>
        public static double MaxMs;
        static readonly System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();

        static readonly Collider[] buf = new Collider[48];
        static readonly RaycastHit[] hits = new RaycastHit[24];

        /// <summary>Solid to a person standing: still (static or kinematic), not a thrown body or its snow, not a person (they move).</summary>
        public static bool Solid(Collider c)
        {
            if (c == null || c.isTrigger || !c.enabled) return false;
            var rb = c.attachedRigidbody;
            if (rb != null && !rb.isKinematic) return false;   // (the rider's ball, anything thrown)
            if (Ragdoll.IsSlab(c) || Ragdoll.Of(c) != null) return false;
            var ob = c.GetComponentInParent<Obstacle>();
            return ob == null || ob.person == null;
        }

        /// <summary>Is a standing body with its feet here clear of everything solid (head room included)?</summary>
        public static bool Fits(Vector3 feet)
        {
            int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (Radius + 0.06f), feet + Vector3.up * (Height + 0.05f - Radius), Radius, buf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Solid(buf[i])) return false;
            return true;
        }

        /// <summary>
        /// The floor at (x, z) for a body at height y: the top of something solid (a deck, a step) under y + reach and
        /// above the snow, or the snow. deck: it is the top of something.
        /// </summary>
        public static float Floor(float x, float z, float y, float reach, out bool deck)
        {
            float snow = Slope.DrawnHeight(x, z), best = snow;
            deck = false;
            float from = Mathf.Max(y + reach, snow + 0.1f);
            int n = Physics.RaycastNonAlloc(new Vector3(x, from, z), Vector3.down, hits, from - snow + 0.05f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.normal.y < 0.7f || h.point.y <= snow + 0.05f || h.point.y <= best || !Solid(h.collider)) continue;
                best = h.point.y; deck = true;
            }
            return best;
        }

        /// <summary>Snow a person can stand on: not too steep (about 50 degrees: not a cliff's face), not down in a crevasse.</summary>
        public static bool Snow(float x, float z) => Slope.Normal(x, z).y >= 0.64f && Course.CrevasseCut(x, z) <= 0.1f;

        /// <summary>m: the widest Obstacle.drift (a chalet's).</summary>
        const float MaxDrift = 1.7f;

        /// <summary>
        /// Feet on the snow in the snow drawn banked against a house's walls (Obstacle.drift: no collider, up to the waist
        /// at the wall)? away: plus the way out of it.
        /// </summary>
        static bool InDrift(Vector3 feet, ref Vector3 away)
        {
            Vector3 q = feet + Vector3.up * 0.3f;
            int n = Physics.OverlapSphereNonAlloc(q, MaxDrift, buf, ~0, QueryTriggerInteraction.Ignore);
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                var c = buf[i];
                if (c.isTrigger || !(c is BoxCollider)) continue;
                var ob = c.GetComponent<Obstacle>();
                if (ob == null || ob.drift <= 0f) continue;
                Vector3 o = q - c.ClosestPoint(q); o.y = 0f;
                if (o.sqrMagnitude >= ob.drift * ob.drift) continue;
                any = true;
                away += o.sqrMagnitude > 1e-6f ? o.normalized : Vector3.zero;
            }
            return any;
        }

        static Vector3 ignore;
        static bool InDrift(Vector3 feet) => InDrift(feet, ref ignore);

        // the houses' walls with a drift round a ring search's middle, found once for all its spots (InDriftNear)
        static readonly Collider[] wide = new Collider[256];
        static readonly System.Collections.Generic.List<(BoxCollider box, float drift)> drifts = new System.Collections.Generic.List<(BoxCollider, float)>();

        static void GatherDrifts(Vector3 at)
        {
            drifts.Clear();
            int n = Physics.OverlapSphereNonAlloc(at, Within + MaxDrift + 0.5f, wide, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (!(wide[i] is BoxCollider b) || b.isTrigger) continue;
                var ob = b.GetComponent<Obstacle>();
                if (ob != null && ob.drift > 0f) drifts.Add((b, ob.drift));
            }
        }

        /// <summary>InDrift, against the walls GatherDrifts found.</summary>
        static bool InDriftNear(Vector3 feet)
        {
            Vector3 q = feet + Vector3.up * 0.3f;
            foreach (var (box, drift) in drifts)
            {
                Vector3 o = q - box.ClosestPoint(q); o.y = 0f;
                if (o.sqrMagnitude < drift * drift) return true;
            }
            return false;
        }

        /// <summary>A deck's top a person can stand on: their whole footing on it, level (not a rail, a post's top or its edge).</summary>
        static bool Footing(Vector3 feet)
        {
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f;
                float x = feet.x + Mathf.Cos(a) * 0.25f, z = feet.z + Mathf.Sin(a) * 0.25f;
                float f = Floor(x, z, feet.y, 0.2f, out bool deck);
                if (!deck || Mathf.Abs(f - feet.y) > 0.12f) return false;
            }
            return true;
        }

        /// <summary>Anything solid on the straight line between two points (either way: a line from inside a thing does not see it).</summary>
        static bool Blocked(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; float m = d.magnitude;
            if (m < 1e-3f) return false;
            d /= m;
            int n = Physics.RaycastNonAlloc(a, d, hits, m, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Solid(hits[i].collider)) return true;
            n = Physics.RaycastNonAlloc(b, -d, hits, m, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Solid(hits[i].collider)) return true;
            return false;
        }

        /// <summary>
        /// Can a person get from the body (from: its clear point) to feet at `to` on the level it lay at: nothing solid
        /// in the way (low and at the waist), no drop or crevasse on the way on the snow, never off the deck it lay on.
        /// </summary>
        static bool Reach(Vector3 from, Vector3 rest, float floor, bool deck, Vector3 to)
        {
            if (Blocked(from, to + Vector3.up * 0.3f) || Blocked(from, to + Vector3.up * 0.9f)) return false;
            float dx = to.x - rest.x, dz = to.z - rest.z, m = Mathf.Sqrt(dx * dx + dz * dz);
            int steps = Mathf.Max(1, Mathf.CeilToInt(m / 0.25f));
            float prev = deck ? floor : Slope.DrawnHeight(rest.x, rest.z);
            bool below = Deadly.Below(rest.x, rest.z);   // (at a deadly cliff's foot, or above it: never from one to the other)
            for (int i = 1; i <= steps; i++)
            {
                float x = rest.x + dx * i / steps, z = rest.z + dz * i / steps;
                float f = Floor(x, z, floor, Level + 0.1f, out bool onDeck);
                if (deck ? (!onDeck || Mathf.Abs(f - floor) > Level) : (onDeck && f > Slope.DrawnHeight(x, z) + Level)) return false;
                if (!deck && (Mathf.Abs(f - prev) > 0.45f || Deadly.Below(x, z) != below || Course.CrevasseCut(x, z) > 0.1f)) return false;
                prev = f;
            }
            return true;
        }

        /// <summary>In the rider's way: within a body's width or so of where the rider will be over the next two seconds.</summary>
        static bool InWay(Vector3 p, Vector3 heroPos, Vector3 heroVel)
        {
            heroVel.y = 0f;
            if (heroVel.sqrMagnitude < 4f) return false;
            Vector3 a = new Vector3(heroPos.x, 0f, heroPos.z), ab = heroVel * 2f, f = new Vector3(p.x, 0f, p.z);
            float t = Mathf.Clamp01(Vector3.Dot(f - a, ab) / ab.sqrMagnitude);
            return (a + ab * t - f).sqrMagnitude < 1.6f * 1.6f;
        }

        /// <summary>
        /// Where a person whose body lies at `body` (its pelvis) stands up: their feet (and lay: their feet where the body lay). `clear`: a point the body last
        /// passed that was in nothing (Ragdoll.LastClear), for when the pelvis is in something. `no`: anywhere else the
        /// caller won't have them (a queue; off the run); `home`: where to go if nowhere near will do. heroPos/heroVel:
        /// the rider, whose way is kept clear. Returns whether they were moved off the spot the body lay on.
        /// </summary>
        public static bool Find(Vector3 body, Vector3 clear, Vector3 home, System.Func<Vector3, bool> no, Vector3 heroPos, Vector3 heroVel, out Vector3 lay, out Vector3 feet)
        {
            sw.Restart();
            bool moved = Search(body, clear, home, no, heroPos, heroVel, out lay, out feet);
            MaxMs = System.Math.Max(MaxMs, sw.Elapsed.TotalMilliseconds);
            return moved;
        }

        static bool Search(Vector3 body, Vector3 clear, Vector3 home, System.Func<Vector3, bool> no, Vector3 heroPos, Vector3 heroVel, out Vector3 lay, out Vector3 feet)
        {
            // the level the body lay at: the deck or step under it, or the snow (a body slid in under a deck is on the snow)
            float floor = Floor(body.x, body.z, body.y, 0.3f, out bool deck);
            feet = lay = new Vector3(body.x, floor, body.z);
            if (!On) { feet.y = lay.y = Slope.DrawnHeight(body.x, body.z); return false; }
            if (Standable(feet, deck, no)) return false;
            // where to reach from: the pelvis if it is in nothing, else the last clear point the body passed
            int n = Physics.OverlapSphereNonAlloc(body, 0.06f, buf, ~0, QueryTriggerInteraction.Ignore);
            bool inside = false;
            for (int i = 0; i < n && !inside; i++) inside = Solid(buf[i]);
            Vector3 from = inside ? clear : body;
            // the side away from what it is in: toward where the body came from clear, or out of what the standing body hits
            Vector3 away = Vector3.zero;
            if (inside) away = clear - body;
            else
            {
                Vector3 mid = feet + Vector3.up * (Height * 0.5f);
                n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (Radius + 0.06f), feet + Vector3.up * (Height + 0.05f - Radius), Radius, buf, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    if (!Solid(buf[i])) continue;
                    // (ClosestPoint will not do a concave mesh: its box's middle then)
                    Vector3 o = buf[i] is MeshCollider mc && !mc.convex ? Vector3.zero : mid - buf[i].ClosestPoint(mid);
                    if (o.sqrMagnitude < 1e-6f) o = mid - buf[i].bounds.center;
                    o.y = 0f;
                    if (o.sqrMagnitude > 1e-6f) away += o.normalized;
                }
                if (!deck) InDrift(feet, ref away);   // (and out of a house's drift)
            }
            away.y = 0f;
            if (away.sqrMagnitude > 1e-6f) away.Normalize();
            if (Rings(body, from, floor, deck, away, no, heroPos, heroVel, out feet)) { Moved++; return true; }
            // nowhere near on the level it lay at: home (where they stood when they went down), or if they can't stand
            // there now (something has come to rest there; they were stood where no one should be), the nearest spot
            // round it that will do, on its level
            Moved++; Homed++;
            bool homeDeck = home.y > Slope.DrawnHeight(home.x, home.z) + 0.05f;
            if (!Standable(home, homeDeck, no) && Rings(home, home + Vector3.up * 0.5f, home.y, homeDeck, Vector3.zero, no, heroPos, heroVel, out feet)) return true;
            feet = home;
            return true;
        }

        /// <summary>Can a person stand with their feet here: fits, on footing (the deck; or the snow, out of a house's drift), and the caller doesn't say no.</summary>
        static bool Standable(Vector3 feet, bool deck, System.Func<Vector3, bool> no)
            => Fits(feet) && (deck ? Footing(feet) : Snow(feet.x, feet.z) && !InDrift(feet)) && (no == null || !no(feet));

        /// <summary>
        /// The nearest spot a person can stand round `at` (its level: the deck at `floor`, or the snow), in rings out to
        /// Within, the side `away` counting as nearer; reached from `from` (Reach), out of the rider's way.
        /// </summary>
        static bool Rings(Vector3 at, Vector3 from, float floor, bool deck, Vector3 away, System.Func<Vector3, bool> no, Vector3 heroPos, Vector3 heroVel, out Vector3 feet)
        {
            float bestCost = float.MaxValue; Vector3 best = Vector3.zero; bool found = false;
            if (!deck) GatherDrifts(at);
            for (float r = Ring; r <= Within + 1e-3f && !found; r += Ring)
            {
                int k = Mathf.Max(8, Mathf.RoundToInt(2f * Mathf.PI * r / Ring));
                for (int i = 0; i < k; i++)
                {
                    float ang = (i + 0.5f * (Mathf.RoundToInt(r / Ring) & 1)) * Mathf.PI * 2f / k;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    float cost = r * (1f + 0.5f * (1f - Vector3.Dot(dir, away)));
                    if (cost >= bestCost) continue;
                    float x = at.x + dir.x * r, z = at.z + dir.z * r;
                    float f = Floor(x, z, floor, Level + 0.1f, out bool onDeck);
                    if (deck ? (!onDeck || Mathf.Abs(f - floor) > Level) : onDeck) continue;   // (the same level: on the deck it lay on, or the snow)
                    var p = new Vector3(x, f, z);
                    if ((no != null && no(p)) || InWay(p, heroPos, heroVel)) continue;
                    if (deck ? !Footing(p) : !Snow(x, z) || InDriftNear(p)) continue;
                    if (!Fits(p) || !Reach(from, at, floor, deck, p)) continue;
                    bestCost = cost; best = p;
                }
                // (a spot on this ring, or the next: on the next one only if it is on the better side, by its cost)
                if (bestCost < float.MaxValue && bestCost <= r + Ring) found = true;
            }
            feet = best;
            return bestCost < float.MaxValue;
        }

        /// <summary>How long the slide from where the body lay to where they stand takes (s).</summary>
        public static float SlideTime(Vector3 from, Vector3 to)
        {
            float d = new Vector2(to.x - from.x, to.z - from.z).magnitude;
            // (eased in and out: its fastest is half again its mean)
            return Mathf.Max(SlideMin, d * 1.5f / SlideSpeed);
        }

        /// <summary>
        /// Where they are, t seconds into a slide of `time` seconds from `from` to `to` (eased in and out): on the snow
        /// all the way, or level along a deck; from one level to the other (home: Find), the height over the snow eased
        /// from the one to the other, never a jump.
        /// </summary>
        public static Vector3 Slide(Vector3 from, Vector3 to, float t, float time)
        {
            float s = Mathf.Clamp01(t / Mathf.Max(1e-3f, time));
            s = s * s * (3f - 2f * s);
            var p = Vector3.Lerp(from, to, s);
            float s0 = Slope.DrawnHeight(from.x, from.z), s1 = Slope.DrawnHeight(to.x, to.z), sp = Slope.DrawnHeight(p.x, p.z);
            bool deck0 = from.y > s0 + 0.05f, deck1 = to.y > s1 + 0.05f;
            if (!deck0 && !deck1) p.y = sp;
            else if (deck0 != deck1) p.y = sp + Mathf.Lerp(from.y - s0, to.y - s1, s);
            return p;
        }
    }
}
