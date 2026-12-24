using System.Collections.Generic;
using UnityEngine;

namespace Summit
{
    /// <summary>
    /// Windfalls (loggrind): a big fallen tree on the piste's edge, its broken root end buried in the snow facing up the
    /// hill and its top resting in the crook of a dead standing tree. A rider coming down onto the low end is taken onto
    /// it (Rider.TryGrind's lock-on), slides up the trunk as the snow falls away under it, and leaves its top four metres
    /// over the slope: a grind and then a big air, onto open piste kept clear for it.
    ///
    /// Laid once per mountain, a pure function of it (like Lines), in two steps:
    ///   Sites   - where one goes, from the course's layout alone (nothing that reads the snow's height decides it): down
    ///             the run wherever there is open piste for its lane, its flight and its landing (Free: cruising piste,
    ///             or the danger stretch's open side, never the park; no cliff, ridge, band, bowl,
    ///             blind roll or feature line's stretch), with no kicker, crack or hamlet on its line and no box, rail or
    ///             line's log within TrickClear up or down the hill of it. It lies at the piste's edge, by the tree line. At least
    ///             Gap apart: two a mountain, give or take one. Each site's run-in is GRADED (Grade, as a feature line's
    ///             stretch is): the fall line's rollers and benches eased out above it, so a rider comes down to it on
    ///             the snow, able to line it up, not thrown off a roll over the top of it.
    ///   The log - on the graded snow: the run-in ridden at every speed (Lines.RideIn), and its top end set as high as
    ///             its flights allow (flown with Lines.Fly at the slow, typical and fast speeds, and popped: all down on
    ///             the piste, none harder than a feature line's landings; lowered until they are, down to 2 m, where
    ///             a landing may be a little harder: 17.6 m/s at the typical speed, still under the rider's "hard").
    ///
    /// The trunk is a ride-on feature (Course.FeaturesOf: a Course.Kind.Log whose id is from IdBase, its top line straight
    /// from end to end, not following the snow). Its lane, flight and landing are kept clear through Course.NearFeature
    /// (trees, rocks, lifts' towers and hills, lights, the hill's riders, pickups). Its look and its solids are built by
    /// WindfallLook; the rider's part is in RiderLockOn.cs.
    /// </summary>
    public static class Windfall
    {
        public static bool On = System.Environment.GetEnvironmentVariable("WINDFALL_OFF") != "1";

        /// <summary>A windfall's feature is numbered from here: clear of the park's and the lines' (cycle * 16 + n) and under the roofs' (Course.RoofIdBase).</summary>
        public const int IdBase = 1 << 18;
        public static bool Is(int id) => id >= IdBase && id < IdBase + 4096;

        /// <summary>The trunk, in plan (m); how far from the piste's middle its low end lies; half the width that is slid.</summary>
        public const float PlanLen = 19f, Lane = 18f, HalfWidth = 0.36f;
        /// <summary>Where across the piste its low end may lie (m from the middle), tried in turn.</summary>
        static readonly float[] lanes = { Lane, 17f };   // (at the piste's edge, by the tree line: the standing tree is the first of the forest)
        /// <summary>The trunk's top at its low end, over the snow (it comes up out of it), and its radius at each end.</summary>
        public const float EntryUp = 0.2f, RootR = 0.5f, TipR = 0.27f;
        /// <summary>Kept clear: this far either side of its line, from this far above it to this far past its fast landing.</summary>
        public const float KeepOut = 3f, KeepOutTop = 6.5f, KeepHalf = 6.5f, RunIn = 45f, RunOut = 10f;
        /// <summary>No box, rail or line's log within this far of it, its flight or its landing (over the map), and never in the park: it lies on its own, away from the trick sections.</summary>
        public const float TrickClear = 30f;
        /// <summary>The least run between two of them.</summary>
        public const float Gap = 150f;
        /// <summary>The little lift off its top end (the park's features give 3.5: this one is high enough).</summary>
        public const float ExitPop = 1.2f;
        /// <summary>How high its top end may stand over the snow, tried from the highest down.</summary>
        static readonly float[] rises = { 4.4f, 4.0f, 3.6f, 3.2f, 2.8f, 2.4f, 2.0f };

        public struct Log
        {
            public int id, cycle;
            public float side, lane;         // which side of the piste (-1/+1), and its low end's place across it
            public Vector3 a, b;             // the ends of its top line: low (up the hill), high (in the crook)
            public Vector2 dir;              // its direction in plan (x, z)
            public float rise;               // how high the top end is over the snow under it
            public float keepFrom, keepTo;   // the stretch kept clear for it (z)
            public float landLo, landZ, landHi, impact, impactLo, impactHi, air, exit;   // its flights as laid (slow, typical, fast)
            public Vector3 Dir => (b - a).normalized;
            public float Length => Vector3.Distance(a, b);
            /// <summary>Its line across the hill at z: the lane above it; its own line, and the flight's, from its low end to
            /// where the flight comes down; from there on down the run with the piste again.</summary>
            public float LineX(float z)
            {
                if (z < a.z) return Slope.Centre(z) + lane;
                float zs = landZ > a.z ? Mathf.Min(z, landZ) : z;
                return a.x + dir.x / dir.y * (zs - a.z) + (z > zs ? Slope.Centre(z) - Slope.Centre(zs) : 0f);
            }
            /// <summary>The trunk's radius s metres up it.</summary>
            public float Radius(float s) => Mathf.Lerp(RootR, TipR, Mathf.Clamp01(s / Mathf.Max(1f, Length)));
            /// <summary>Where the standing tree holds it, in metres up it.</summary>
            public float CrookAt => Length - 2.1f;
            public Course.Feature Feature => new Course.Feature { kind = Course.Kind.Log, a = a, b = b, halfWidth = HalfWidth, height = 0.4f, id = id };
        }

        static readonly Log[] none = new Log[0];
        static readonly object gate = new object();
        static Log[] logs = none; static int forSeed = int.MinValue;
        [System.ThreadStatic] static bool laying;
        /// <summary>Being laid on this thread (the snow is read without the lifts' hills: they are laid after, round it).</summary>
        public static bool Laying => laying;
        /// <summary>For the test tools: why each place tried was turned down.</summary>
        public static System.Action<string> Told;
        /// <summary>How long the last laying took (ms), for the test tools.</summary>
        public static double LaidMs;

        public static void Forget() { lock (gate) { live = none; liveSeed = int.MinValue; logs = none; forSeed = int.MinValue; sites = noSites; sitesSeed = int.MinValue; } }

        /// <summary>Can they be asked for now? (Not from inside their own laying, nor a feature line's: Lines are laid first.)</summary>
        static bool Ready => On && !laying && !Lines.Laying;

        /// <summary>Every windfall on today's mountain, top to bottom (laid the first time it is asked for).</summary>
        public static Log[] All
        {
            get
            {
                if (!On) return none;
                if (forSeed == Slope.Seed) return logs;
                if (!Ready) return none;
                lock (gate)
                {
                    if (forSeed == Slope.Seed) return logs;
                    int seed = Slope.Seed;
                    var at = Sites;
                    laying = true;
                    Log[] made;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    try { made = Lay(at); }
                    finally { laying = false; }
                    LaidMs = watch.Elapsed.TotalMilliseconds;
                    if (seed != Slope.Seed) return none;
                    logs = made; forSeed = seed;
                    return logs;
                }
            }
        }

        static Log[] Lay(Site[] at)
        {
            var list = new List<Log>();
            Lines.All();
            foreach (var st in at)
            {
                if (!Try(st, out var L, out string why)) { Told?.Invoke($"site z{st.z0:0} side {st.side:+0;-0}: {why}"); continue; }
                L.id = IdBase + list.Count;
                list.Add(L);
            }
            return list.ToArray();
        }

        // ---------------------------------------------------------------- the stretch they claim

        /// <summary>
        /// Does cycle c's late stretch (below its danger section, where a ridge or a cliff band would be) belong to the
        /// windfalls? The high one, just below the glacier, on the mountains whose feature lines do not take it (Lines.
        /// ClaimHigh: half of them): open cruising piste there, as a line's stretch is, with room for two or three of them
        /// down its edges. Never a lower one: a mountain keeps its cliff band or ridge down there. Asked by Lines.Claims (and
        /// so by Ridge, CliffBand and the fall line's drops): a pure function of the seed and the cycle.
        /// </summary>
        public static bool Claims(int c) => On && Lines.On && c == 1 && Slope.Hash01(7, 1, 133) >= Lines.ClaimHigh;

        // ---------------------------------------------------------------- where they go (from the layout alone)

        /// <summary>A place for one: its low end (z), which side of the piste, and its line in plan.</summary>
        public struct Site { public float z0, side, lane, x0; public Vector2 dir; }

        static readonly Site[] noSites = new Site[0];
        static Site[] sites = noSites; static int sitesSeed = int.MinValue;
        /// <summary>How long the last siting took (ms), for the test tools.</summary>
        public static double SitedMs;

        /// <summary>The run above a site that is graded: from this far above its low end (easing in over GradeIn) to GradeBelow past its top end, under the first of its flight (easing out over GradeOut).</summary>
        public const float GradeAbove = 85f, GradeIn = 30f, GradeBelow = 30f, GradeOut = 30f;
        /// <summary>How far above its low end the run must be calm (Calm): a jump cliff's flight and landing, and room to line up.</summary>
        public const float CalmAbove = 70f;
        /// <summary>How far past its low end the piste must be open: the trunk, the longest flight and the run-out.</summary>
        public const float Reach = PlanLen + 52f + RunOut;

        /// <summary>The sites on today's mountain (worked out the first time they are asked for; none while they are).</summary>
        public static Site[] Sites
        {
            get
            {
                if (!On) return noSites;
                if (sitesSeed == Slope.Seed) return sites;
                if (laying) return noSites;
                lock (gate)
                {
                    if (sitesSeed == Slope.Seed) return sites;
                    int seed = Slope.Seed;
                    laying = true;
                    Site[] made;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    try { made = FindSites(); }
                    finally { laying = false; }
                    SitedMs = watch.Elapsed.TotalMilliseconds;
                    if (seed != Slope.Seed) return noSites;
                    sites = made; sitesSeed = seed;
                    return sites;
                }
            }
        }

        const float Stride = 5f;

        static Site[] FindSites()
        {
            var list = new List<Site>();
            float from = TopZ, to = Course.ClearFrom - Reach;
            // which 5 m of the run are open piste, on each side: asked once each (a site needs a run of them)
            int n = Mathf.CeilToInt((Course.ClearFrom - from) / Stride) + 2, need = Mathf.CeilToInt((Reach + 6f) / Stride);
            var open = new bool[2][];
            for (int k = 0; k < 2; k++)
            {
                open[k] = new bool[n];
                for (int i = 0; i < n; i++) open[k][i] = OpenAt(from - 6f + i * Stride, k == 0 ? -1f : 1f);
            }
            if (Told != null)
                for (int k = 0; k < 2; k++)
                {
                    string runs = ""; int a0 = -1;
                    for (int i = 0; i <= n; i++) { bool o = i < n && open[k][i]; if (o && a0 < 0) a0 = i; if (!o && a0 >= 0) { runs += $" {from - 6f + a0 * Stride:0}-{from - 6f + i * Stride:0}"; a0 = -1; } }
                    Told($"open piste, side {(k == 0 ? -1 : 1)}:{runs}");
                }
            // (and how far up the hill from each the run is calm: a site needs CalmAbove of it over its low end; asked
            // only where the piste is open, as it comes up)
            int back = Mathf.CeilToInt(CalmAbove / Stride);
            var calm = new sbyte[n + back];
            bool CalmAt(int j) { if (calm[j] == 0) calm[j] = (sbyte)(Calm(from - 6f + (j - back) * Stride) ? 1 : -1); return calm[j] > 0; }
            // below the glacier first, among the trees (top to bottom, Gap apart); then, if the mountain has fewer than two,
            // on the glacier's open piste as well
            int split = Mathf.Max(0, Mathf.CeilToInt((Course.GlacierBottom + 20f - from) / Stride));
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1 && list.Count >= 2) break;
                for (int i = pass == 0 ? split : 0; (pass == 0 || i < split) && from + i * Stride < to; i++)
                {
                    float z = from + i * Stride;
                    bool far = true;
                    foreach (var o in list) if (Mathf.Abs(o.z0 - z) < Gap) { far = false; break; }
                    if (!far) continue;
                    float first = Slope.Hash01(Mathf.RoundToInt(z / Stride), 5, 171) < 0.5f ? -1f : 1f;
                    for (int k = 0; k < 2; k++)
                    {
                        float side = k == 0 ? first : -first;
                        var row = open[side < 0f ? 0 : 1];
                        bool run = true;
                        for (int j = i; j <= i + need && run; j++) run = j < n && row[j];
                        for (int j = i; j <= i + back && run; j++) run = CalmAt(j);
                        if (!run)
                        {
                            if (Told != null && row[i])
                            {
                                int o = i; while (o < n && row[o]) o++;
                                string c = ""; for (int j = i; j <= i + back; j++) if (!CalmAt(j)) { float zc = from - 6f + (j - back) * Stride; c = $"; not calm at z{zc:0} (jump cliff {Cliffs.JumpNear(zc, 25f, out _)}, step {Slope.StepNear(zc, 25f, out _)}, ridge {Ridge.Has(zc) || Ridge.InCanyons(zc)}, band {CliffBand.Near(zc, 30f, out _)}, bowl {Bowl.Near(zc, 30f, out _)})"; break; }
                                Told($"z{z:0} side {side:+0;-0}: open for {(o - i) * Stride:0} m on (needs {Reach + 6f:0}){c}");
                            }
                            continue;
                        }
                        bool found = false;
                        foreach (float lane in lanes)
                        {
                            if (!SiteAt(z, side, lane, out var st, out string why)) { if (Told != null && why != null) Told($"z{z:0} side {side:+0;-0} lane {lane:0.0}: {why}"); continue; }
                            list.Add(st); found = true;
                            break;
                        }
                        if (found) break;
                    }
                }
            }
            list.Sort((p, q) => p.z0.CompareTo(q.z0));
            return list.ToArray();
        }

        /// <summary>
        /// How much of the fall line's short rollers, benches and roll-overs (Slope.FallLine) are graded out at z: 1 down a
        /// site's run-in and along its trunk, easing in above and out below (0 while the sites are being worked out: they
        /// are chosen without it).
        /// </summary>
        public static float Grade(float z)
        {
            if (!On) return 0f;
            var at = sitesSeed == Slope.Seed ? sites : Sites;
            float g = 0f;
            for (int i = 0; i < at.Length; i++)
            {
                float a = at[i].z0 - GradeAbove, b = at[i].z0 + PlanLen + GradeBelow + GradeOut;
                if (z <= a || z >= b) continue;
                float t = Mathf.Clamp01(Mathf.Min((z - a) / GradeIn, (b - z) / GradeOut));
                g = Mathf.Max(g, t * t * (3f - 2f * t));
            }
            return g;
        }

        /// <summary>None above here: the summit face and the first of the glacier are the start's.</summary>
        public const float TopZ = 420f;

        /// <summary>
        /// Is z free for one on `side` of the piste: open cruising piste, or the danger stretch on the side
        /// away from its deadly wall, with nothing else built on it or beside it. Lines.Free's own rules, but for the glacier, which a
        /// windfall may lie on (its cracks are kept off its line one by one: Clean).
        /// </summary>
        static bool Free(float z, float side)
        {
            if (z < TopZ || z > Course.ClearFrom - 20f) return false;
            var sec = Course.At(z);
            bool wallNear = Cliffs.WallNear(z, 30f, out var wall);
            if (sec == Course.Section.Danger)
            {
                if (Cliffs.WallOf(Course.CycleOf(z), out var w0) && w0.side == side) return false;
            }
            else if (sec != Course.Section.Cruise) return false;   // (never in the park)
            if (wallNear && wall.side == side) return false;
            if (Ridge.Has(z) || Ridge.InCanyons(z)) return false;
            if (CliffBand.Near(z, 25f, out _) || Bowl.Near(z, 30f, out _)) return false;
            if (Cliffs.JumpNear(z, 25f, out _)) return false;
            if (Slope.StepNear(z, 25f, out _)) return false;
            int s = Mathf.FloorToInt(z / Slope.DropSeg);
            for (int k = s - 1; k <= s + 1; k++)
                if (Slope.DropOf(k, out var d) && d.blind && z > d.LipZ - 45f && z < d.FootZ + 25f) return false;
            return true;
        }

        /// <summary>
        /// Nothing at z that throws a rider down onto what is below it, or turns the run: no jump cliff (its flight and its
        /// landing reach 90 m), rock step, ridge, band or bowl. Asked of the run above a site, whatever section
        /// that is.
        /// </summary>
        static bool Calm(float z)
        {
            if (Cliffs.JumpNear(z, 25f, out _) || Slope.StepNear(z, 25f, out _)) return false;
            if (Ridge.Has(z) || Ridge.InCanyons(z) || CliffBand.Near(z, 30f, out _) || Bowl.Near(z, 30f, out _)) return false;
            return true;
        }

        /// <summary>A blind roll-over at z (what is past its lip is out of sight): none in the last 40 m above a site.</summary>
        static bool Blind(float z)
        {
            int s = Mathf.FloorToInt(z / Slope.DropSeg);
            for (int k = s - 1; k <= s + 1; k++)
                if (Slope.DropOf(k, out var d) && d.blind && z > d.LipZ - 45f && z < d.FootZ + 25f) return true;
            return false;
        }

        /// <summary>Open piste on this side at z: free, of the usual width, and no feature line's stretch near.</summary>
        static bool OpenAt(float z, float side) =>
            Free(z, side) && (!LineStretch(z, 45f) || BesideLine(z, side)) && Slope.Half(z) >= Slope.PisteHalf * 0.97f && Slope.Half(z) <= Slope.PisteHalf * 1.2f;

        /// <summary>
        /// In a feature line's stretch, on the half of the piste the line leaves clear: where the stretch is graded right
        /// through (so a windfall's own grading changes nothing there, and the line rides as it was laid) and the line here,
        /// if there is one, runs down the other side.
        /// </summary>
        static bool BesideLine(float z, float side) =>
            Lines.Grade(z) >= 0.999f && (!Lines.LineNear(z, 45f, out var L) || L.side == -side);

        /// <summary>In (or within `margin` of) a feature line's stretch: asked of its window, which is the layout's, not of the lines laid in it.</summary>
        static bool LineStretch(float z, float margin)
        {
            int c = Course.CycleOf(z);
            for (int cc = c - 1; cc <= c + 1; cc++)
                if (Lines.Window(cc, out float a, out float b, out _) && z > a - margin && z < b + margin) return true;
            return false;
        }

        /// <summary>No kicker, wall, crack or hamlet on the line (and `wide` metres either side of it) from zA to zB; or what there is.</summary>
        static string Unclean(in Site L, float zA, float zB, float wide, bool above = false)
        {
            for (float z = zA; z <= zB; z += 1.5f)
            {
                float x = z < L.z0 ? Slope.Centre(z) + L.side * L.lane : L.x0 + L.dir.x / L.dir.y * (z - L.z0);
                for (int i = -1; i <= 1; i++)
                {
                    float xx = x + i * wide;
                    // (on its line no kicker at all; beside it, or on its lane above it, no more than a kicker's low shoulder)
                    if (Mathf.Abs(Slope.Kicker(xx, z)) > (above || i != 0 ? 0.25f : 0.02f)) return $"a kicker (z{z:0}, {xx - Slope.Centre(z):0.0} from the middle)";
                    if (Cliffs.WallCut(xx, z) < -0.01f) return "a wall";
                }
                if (Course.CrevasseNear(x, z, 9f)) return "a crack";
                if (!above && JibBy(x, z, TrickClear)) return $"a box or a rail (z{z:0}, {x - Slope.Centre(z):0.0} from the middle)";
                if (Slope.OnPad(x, z)) return "the pad";
                if (above) continue;   // (above it: only what would be on its lane)
                if (Hamlets.Taken(x + L.side * 2.5f, z) || Hamlets.Taken(x, z)) return "a hamlet";
            }
            return null;
        }

        /// <summary>A box, a rail or a line's log within `clear` metres of (x, z), as the crow flies over the map; and how far the nearest is.</summary>
        public static bool JibBy(float x, float z, float clear) => JibDistance(x, z) < clear;

        public static float JibDistance(float x, float z)
        {
            float best = float.MaxValue;
            int c = Course.CycleOf(z);
            for (int k = Mathf.Max(0, c - 1); k <= c + 1; k++)
                foreach (var f in Course.FeaturesOf(k))
                {
                    if (Is(f.id)) continue;
                    float zc = Mathf.Clamp(z, f.a.z, f.b.z);
                    float fx = Mathf.Lerp(f.a.x, f.b.x, Mathf.Clamp01((zc - f.a.z) / Mathf.Max(0.01f, f.b.z - f.a.z)));
                    best = Mathf.Min(best, new Vector2(x - fx, z - zc).magnitude - f.halfWidth);
                }
            return best;
        }

        static bool SiteAt(float z0, float side, float lane, out Site st, out string why)
        {
            st = default; why = null;
            for (float z = z0 - 40f; z < z0; z += 5f) if (Blind(z)) { why = "a blind roll just above it"; return false; }
            // (its graded run-in: clear of a feature line's stretch, or wholly inside one's graded middle, on its clear side)
            for (float z = z0 - GradeAbove; z < z0; z += 5f)
                if (LineStretch(z, 45f) && !BesideLine(z, side)) { why = "a feature line's stretch above it"; return false; }
            st.z0 = z0; st.side = side;
            st.lane = lane;
            st.x0 = Slope.Centre(z0) + side * lane;
            // along the run as it goes on from here to where the flight comes down (the piste winds: a line by its
            // heading here alone ends up metres across it by then), a touch in toward its middle
            const float chord = PlanLen + 45f;
            float dxdz = (Slope.Centre(z0 + chord) - Slope.Centre(z0)) / chord - side * 0.03f;
            st.dir = new Vector2(dxdz, 1f).normalized;
            // (above it only its own lane: what flies off a kicker in the middle of the run comes down in the middle)
            why = Unclean(st, z0 - 80f, z0 - 6f, 2.5f, true) ?? Unclean(st, z0 - 6f, z0 + Reach, 4f);
            if (why != null) { why += " on its line"; return false; }
            // (its flight stays on the piste, straight on from its line)
            for (float d = PlanLen; d <= Reach - RunOut + 12f; d += 8f)
            {
                float z = z0 + st.dir.y * d, x = st.x0 + st.dir.x * d;
                if (Mathf.Abs(Slope.Across(x, z)) > Slope.Half(z) - 1.5f) { why = "its flight leaves the piste"; return false; }
            }
            return true;
        }

        static bool Try(Site st, out Log L, out string why)
        {
            L = default; why = null;
            float z0 = st.z0, side = st.side;
            L.side = side; L.lane = side * st.lane; L.cycle = Course.CycleOf(z0);
            float x0 = st.x0;
            L.dir = st.dir;
            float x1 = x0 + L.dir.x * PlanLen, z1 = z0 + L.dir.y * PlanLen;
            float g0 = Slope.DrawnHeight(x0, z0), g1 = Slope.DrawnHeight(x1, z1);
            L.a = new Vector3(x0, g0 + EntryUp, z0);
            // the run-in, graded: on the snow for the last of it at every speed, on its lane and beside it (not in the air
            // off something above it: a jump cliff's flight, say)
            foreach (float off in new[] { 0f, 1.6f, -1.6f })
                foreach (float v in new[] { Lines.SpeedLo, Lines.Speed, Lines.SpeedHi })
                {
                    if (!Lines.RideIn(L.lane + off, z0 - RunIn - 40f, z0 - 1f, v, float.NaN, out float takeZ, out float landZ, out _, out float air)) { why = "run-in not ridden"; return false; }
                    // (a real air that comes down at its entry or past it; a skip of a few metres off a ripple is nothing: a
                    // board low over the entry is taken onto it as from the snow, RiderLockOn)
                    if (!float.IsNaN(takeZ) && takeZ < z0 - 1.5f && landZ > z0 - 14f && air > 0.4f) { why = $"flown over at {v:0} (z{takeZ:0}-{landZ:0})"; return false; }
                }
            // its top end: as high as its flights allow
            foreach (float rise in rises)
            {
                L.rise = rise;
                L.b = new Vector3(x1, g1 + rise, z1);
                // (clear of the snow all the way up, and rising over it)
                bool lies = true;
                for (int i = 1; i <= 8 && lies; i++)
                {
                    float t = i / 8f; var q = Vector3.Lerp(L.a, L.b, t);
                    float over = q.y - Slope.DrawnHeight(q.x, q.z);
                    if (over < EntryUp + 0.7f * rise * t - 0.5f || over > rise + 0.8f) lies = false;
                }
                if (!lies) { why = "the snow under it is not even"; continue; }
                // (the lowest it goes is let land a little harder: still under what the rider calls a hard landing at the typical
                // speed, on a site that has nothing gentler to give)
                if (!Flights(ref L, rise == rises[rises.Length - 1], out why)) continue;
                L.keepFrom = z0 - RunIn; L.keepTo = L.landHi + RunOut;
                if (L.keepTo > z0 + Reach + 0.5f) { why = $"rise {rise:0.0}: flies past the open piste ({L.landHi - z1:0} m)"; continue; }
                why = null;
                return true;
            }
            return false;
        }

        /// <summary>The speed a rider who came onto it at v leaves its top with (Rider.GrindStep's own sum).</summary>
        public static float ExitSpeed(in Log L, float v)
        {
            float len = L.Length, dy = L.Dir.y, s = 0f;
            const float dt = 1f / 120f;
            for (int n = 0; n < 2000 && s < len; n++) { v = Mathf.Max(3f, v + (Rider.G * -dy - 0.06f * Rider.G) * dt); s += v * dt; }
            return v;
        }

        /// <summary>Its flights at the slow, typical and fast speeds (and popped off its top): all down on the piste, none hard.</summary>
        static bool Flights(ref Log L, bool last, out string why)
        {
            why = null;
            L.landZ = 0f;
            Vector3 d = L.Dir;
            float[] vs = { Lines.SpeedLo, Lines.Speed, Lines.SpeedHi };
            for (int i = 0; i < 3; i++)
            {
                float ve = ExitSpeed(L, vs[i]);
                Vector3 vel = d * ve + Vector3.up * ExitPop;
                if (!Lines.Fly(L.b.x, L.b.y, L.b.z, vel, out float landZ, out float imp, out float air)) { why = "flight never lands"; return false; }
                float lx = L.a.x + L.dir.x / L.dir.y * (landZ - L.a.z);   // (the flight is straight on)
                if (Mathf.Abs(Slope.Across(lx, landZ)) > Slope.Half(landZ) - 1.5f) { why = "lands off the piste"; return false; }
                if (imp > (i == 1 ? 15f : 17f) + (last ? 2.6f : 0f)) { why = $"rise {L.rise:0.0}: lands at {imp:0.0} m/s at {vs[i]:0}"; return false; }
                if (i == 0) { L.landLo = landZ; L.impactLo = imp; }
                else if (i == 1) { L.landZ = landZ; L.impact = imp; L.air = air; L.exit = ve; if (air < 0.7f) { why = "too little air"; return false; } }
                else { L.landHi = landZ; L.impactHi = imp; }
            }
            // (and popped off it at the typical speed: a tap's 5.5 up)
            if (!Lines.Fly(L.b.x, L.b.y, L.b.z, d * L.exit + Vector3.up * 5.5f, out float lp, out float ip, out _)) { why = "popped flight never lands"; return false; }
            if (ip > (last ? 24f : 21f)) { why = $"rise {L.rise:0.0}: popped lands at {ip:0.0} m/s"; return false; }
            L.landHi = Mathf.Max(L.landHi, lp - 14f);   // (kept clear to RunOut past the fast landing; a popped one has less to spare)
            return true;
        }

        // ---------------------------------------------------------------- what the course asks

        /// <summary>The windfalls of a cycle, as ride-on features, added to `into`. False if they cannot be asked for just now
        /// (a line is being laid): the caller must not keep its list.</summary>
        public static bool JibsOf(int cycle, List<Course.Feature> into)
        {
            if (!On) return true;
            var lv = Live;
            if (liveSeed != Slope.Seed) return false;
            foreach (var L in lv) if (L.cycle == cycle) into.Add(L.Feature);
            return true;
        }

        static Log[] live = none; static int liveSeed = int.MinValue;
        [System.ThreadStatic] static bool living;

        /// <summary>
        /// The windfalls that are there to ride: All, less any a lift crosses and any with neither the forest's trees by it nor room to plant a stand (TreesNear, StandOf) (its cable and chairs over the trunk, the
        /// flight or the landing, a tower or a hill on them: LiftLine.Taken). The lifts are laid after the windfalls, round
        /// their kept lanes (towers and hills keep off them through Course.Keep), but a cable may still span one: that one
        /// is not built. None until today's lifts are laid.
        /// </summary>
        public static Log[] Live
        {
            get
            {
                if (!On) return none;
                if (liveSeed == Slope.Seed) return live;
                if (!Ready || !LiftLine.Laid || living) return none;   // (nor from inside its own working out: the forest asks what is kept)
                var all = All;
                if (forSeed != Slope.Seed) return none;
                lock (gate)
                {
                    if (liveSeed == Slope.Seed) return live;
                    int seed = Slope.Seed;
                    var list = new List<Log>();
                    living = true;
                    try { foreach (var L in all) if (!Crossed(L) && TreesNear(L, TreeLine) + StandOf(L).Count >= TreesWanted) list.Add(L); }
                    finally { living = false; }
                    live = list.ToArray(); liveSeed = seed;
                    return live;
                }
            }
        }

        /// <summary>A windfall lies by the trees: at least TreesWanted of the forest's own standing within TreeLine metres of its trunk (the forest stands back from the piste's edge: its first trees are 10 to 15 m out, 25 to 30 m from a trunk on the edge), or it is not built.</summary>
        public const float TreeLine = 35f;
        public const int TreesWanted = 3;

        /// <summary>How many of the forest's trees stand within `within` metres of its trunk (over the map).</summary>
        /// <summary>A tree of a planted stand: where it stands, its share of the forest's variety, its turn.</summary>
        public struct StandTree { public Vector3 at; public float pick, yaw, rad; }

        /// <summary>
        /// The stand planted by a windfall the forest does not reach (fewer than TreesWanted of its trees within TreeLine):
        /// four to seven of the forest's own firs, of mixed sizes, on the forest side of the trunk and out behind the
        /// standing tree, off the piste and clear of the kept lane (their crowns out of the camera's way at the top and the
        /// launch), of the lifts, the hamlets and the kickers. Empty where the forest is there already. A pure function of
        /// the windfall (once the lifts are laid); WindfallLook plants them.
        /// </summary>
        public static List<StandTree> StandOf(in Log L)
        {
            var list = new List<StandTree>();
            if (TreesNear(L, TreeLine) >= TreesWanted) return list;
            int seed = L.id * 131 + Slope.Seed % 911;
            int want = 4 + Mathf.FloorToInt(Slope.Hash01(seed, 0, 371) * 3.99f);
            float len = PlanLen;
            Vector2 d = L.dir, o = new Vector2(d.y, -d.x) * L.side;   // along it, and out toward the forest
            for (int i = 0; i < 60 && list.Count < want; i++)
            {
                float h = Slope.Hash01(seed, i, 372), h2 = Slope.Hash01(seed, i, 373), pick = Slope.Hash01(seed, i, 374);
                // (down its length and a little past each end; the first of them out behind the standing tree)
                // (the last tries: tight in by its lower half, between the piste's edge and a lift's swath, where one runs close by)
                bool tight = i >= 24;
                // (and the very last: along the same edge just above it and just below its flight's first stretch, within TreeLine)
                bool beyond = i >= 40;
                float u = i == 0 ? len - 3f : beyond ? (i % 2 == 0 ? Mathf.Lerp(-33f, -14f, h) : Mathf.Lerp(len + 17f, len + 33f, h)) : tight ? Mathf.Lerp(-16f, len * 0.45f, h) : Mathf.Lerp(-10f, len + 12f, h);
                float x0 = L.a.x + d.x * u, z0 = L.a.z + d.y * u;
                Forest.Growth(x0, z0, pick, out float full, out float sink);
                int v = RealFir.Pick(Forest.Low(z0), Mathf.Repeat(pick * 7.31f, 1f));
                float rad = RealFir.Ready ? Mathf.Max(0.02f * full, 0.7f * RealFir.CrownRadius(v, sink / full) * full) : 2.5f;
                // (close in behind the kept lane first; the later tries further out, past a lift's cleared swath if one runs by)
                float w = beyond ? KeepOut + rad + 0.6f + 12f * h2 : tight ? KeepOut + rad + 0.6f + 2.5f * h2 : KeepOutTop + rad + 1f + (i < 12 ? 9f * h2 * h2 : 12f + 16f * h2);
                float x = x0 + o.x * w, z = z0 + o.y * w;
                if (Mathf.Abs(Slope.Across(x, z)) < Slope.Half(z) + 1.5f) continue;                 // off the piste
                if (Keep(x, z, rad)) continue;                                                     // (this one's lane or another's)
                if (LiftLine.Taken(x, z, tight || beyond ? 0.5f : 3.5f) || Hamlets.Taken(x, z) || Slope.OnPad(x, z)) continue;
                if (Mathf.Abs(Slope.Kicker(x, z)) > 0.01f || Cliffs.WallCut(x, z) < -0.01f || Course.CrevasseNear(x, z, 4f)) continue;
                bool crowded = false;
                foreach (var t in list) if (new Vector2(t.at.x - x, t.at.z - z).magnitude < 3.5f) { crowded = true; break; }
                if (crowded) continue;
                list.Add(new StandTree { at = new Vector3(x, Slope.DrawnHeight(x, z), z), pick = pick, yaw = Slope.Hash01(seed, i, 375) * 360f, rad = rad });
            }
            return list;
        }

        public static int TreesNear(in Log L, float within) => TreesNear(new Vector2(L.a.x, L.a.z), new Vector2(L.b.x, L.b.z), within, false);

        /// <summary>...of a trunk from a to b on the map; `grows`: counting what would grow before the course's and the lifts' keeps (for the siting, which comes before them).</summary>
        static int TreesNear(Vector2 a, Vector2 b, float within, bool grows)
        {
            float x0 = Mathf.Min(a.x, b.x) - within, x1 = Mathf.Max(a.x, b.x) + within;
            int n = 0;
            Vector2 ab = b - a;
            for (int cz = Mathf.FloorToInt((a.y - within) / Forest.Cell); cz <= Mathf.FloorToInt((b.y + within) / Forest.Cell); cz++)
                for (int cx = Mathf.FloorToInt(x0 / Forest.Cell); cx <= Mathf.FloorToInt(x1 / Forest.Cell); cx++)
                {
                    if (Forest.At(cx, cz, out var pos, out _, out _, grows) != Forest.Kind.Tree) continue;
                    var p = new Vector2(pos.x, pos.z);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    if ((p - (a + ab * t)).magnitude <= within) n++;
                }
            return n;
        }

        /// <summary>A lift's swath, hill or unload on its lane from 15 m above it to its fast landing.</summary>
        public static bool Crossed(in Log L)
        {
            for (float z = L.a.z - 15f; z <= L.landHi + 4f; z += 3f)
            {
                float x = L.LineX(z);
                // (a hill or an unload wing on it; or a lift's own line, cable and chairs, within 5 m of it: one running by
                // beside the piste is not over it)
                if (LiftLine.OnHill(x, z, 2f) || LiftLine.InUnload(x, z, 2f) || LiftLine.Taken(x, z, -LiftLine.Swath + 5f)) return true;
            }
            return false;
        }

        /// <summary>One near z (for the rider, who looks for ride-on features only where there are some).</summary>
        public static bool Near(float z)
        {
            var all = Live;
            for (int i = 0; i < all.Length; i++) if (z > all[i].a.z - 30f && z < all[i].b.z + 12f) return true;
            return false;
        }

        public static bool Of(int id, out Log found)
        {
            found = default;
            var all = All;
            int i = id - IdBase;
            if (i < 0 || i >= all.Length) return false;
            found = all[i];
            return true;
        }

        /// <summary>On a windfall's lane, its flight's line or its landing, with margin: nothing else stands there.</summary>
        public static bool Keep(float x, float z, float margin)
        {
            var all = All;
            for (int i = 0; i < all.Length; i++)
            {
                ref var L = ref all[i];
                if (z < L.keepFrom - margin || z > L.keepTo + margin) continue;
                // (toward the piste the whole lane; toward the forest only as far as the standing tree and a board's width
                // past it: the trees behind it stay)
                float w = (x - L.LineX(z)) * L.side;
                // (and wider there by the trunk's upper half and the first of the flight: no crown between the camera and the
                // rider at the top and the launch)
                float outTo = z > (L.a.z + L.b.z) * 0.5f && z < L.b.z + 16f ? KeepOutTop : KeepOut;
                if (w > -KeepHalf - margin && w < outTo + margin) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- its solids (WindfallLook makes them; the rider lets go of them while on it)

        static readonly Dictionary<int, List<Collider>> solids = new Dictionary<int, List<Collider>>();

        public static void Solids(int id, List<Collider> made) { lock (solids) solids[id] = made; }

        /// <summary>The colliders of a windfall's trunk and standing tree, if it is built (null if not).</summary>
        public static List<Collider> SolidsOf(int id) { lock (solids) return solids.TryGetValue(id, out var l) ? l : null; }
    }
}
