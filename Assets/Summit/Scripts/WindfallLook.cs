using System.Collections.Generic;
using UnityEngine;

namespace Summit
{
    /// <summary>
    /// A windfall as it is drawn and as it is solid (Windfall lays it; CourseDressing builds it with the cycle it is in).
    ///
    /// Two meshes, a few thousand triangles between them, drawn as the park's own pieces are (plain MeshRenderers on the
    /// course's lit shader through Farview: no instancing, nothing new for the build to keep):
    ///   wood - the trunk, from its root flare under the snow to its snapped-off top (the firs' own bark round it, a
    ///          little out of round, tapering), torn roots standing out of the snow where it goes under, dead branches
    ///          and snapped stubs down its sides and two broken limbs propping it from under; and the dead standing tree:
    ///          its trunk beside the top end, the limb that comes round under the fallen one to cradle it, its own dead
    ///          branches and its snapped top. Two materials: the bark (the strip of it in the firs' atlas, RealTrees/
    ///          FirCards, mirrored along and round so it never shows a seam) and the pale torn wood of every snapped end
    ///          (the camp's wood atlas: rings, split grain).
    ///   snow - the snow lying along the top of the trunk (lumpy, wider and narrower), a cap in the crook, on the
    ///          cradling limb's end and on the standing tree's top.
    /// Solids: capsules along the trunk and one up the standing tree, on an Obstacle ("Log"): ridden into from the side
    /// they are met as anything solid is (RiderRideOver: a glance, or dead on and fast a fall; the low end, under
    /// Rider.StepUp, is ridden over). The board lets go of them while it slides the trunk (RiderLockOn).
    /// </summary>
    public static class WindfallLook
    {
        // the bark's strip in the firs' atlas (along the trunk: u; round it: v), and the snapped ends' parts of the wood atlas
        static readonly Rect BarkUV = new Rect(0.03f, 0.014f, 0.87f, 0.222f), EndUV = new Rect(0.5f, 0.5f, 0.5f, 0.5f), SplitUV = new Rect(0.52f, 0.02f, 0.46f, 0.46f);
        /// <summary>Metres of trunk the strip's length covers, and of its girth its height covers (it is mirrored back and forth past them).</summary>
        const float BarkLong = 4.6f, BarkRound = 1.15f;

        public static void Build(Transform parent, Course.Feature f, Material bark, Material wood, Material snow)
        {
            if (!Windfall.Of(f.id, out var L)) return;
            var root = new GameObject("Windfall " + (f.id - Windfall.IdBase));
            root.transform.SetParent(parent, false);
            root.transform.position = L.a;
            root.AddComponent<Obstacle>().label = "Log";
            var w = new Writer(L.a); var s = new Writer(L.a);
            var made = new List<Collider>();
            int seed = f.id * 31 + Slope.Seed % 977;
            float H(int i, int salt) => Slope.Hash01(seed, i, salt);
            float len = L.Length;
            Vector3 dir = L.Dir;
            Vector3 sv = Vector3.Cross(Vector3.up, dir).normalized;          // across it, level
            Vector3 nrm = Vector3.Cross(dir, sv).normalized;                 // square to it, upward
            Vector3 flatDir = new Vector3(dir.x, 0f, dir.z).normalized;
            Vector3 Top(float u) => L.a + dir * u;
            // (its girth: the taper, a flare into the roots under the snow, and the swell of an old trunk here and there)
            float Rad(float u) => L.Radius(Mathf.Max(0f, u)) * (u < 0f ? 1f + 0.45f * Mathf.Clamp01(-u / 1.5f) * Mathf.Clamp01(-u / 1.5f) : 1f);
            Vector3 Axis(float u) => Top(u) - nrm * L.Radius(Mathf.Max(0f, u));

            // ---- the trunk: from its root flare, under the snow, to its snapped top
            const float back = 1.7f;
            {
                var c = new List<Vector3>(); var r = new List<float>();
                for (float u = -back; u < len - 0.01f; u += 0.5f) { c.Add(Axis(u)); r.Add(Rad(u)); }
                c.Add(Axis(len)); r.Add(Rad(len) * 0.94f);
                w.Tube(c, r, 14, seed, 0.07f);
                w.Snapped(Axis(len), dir, Rad(len) * 0.94f, seed + 3, 0.5f, 4);
                // (its solids: from where it stands clear of the snow)
                for (float u = 0.3f; u < len - 0.2f; u += 2.4f)
                {
                    float u1 = Mathf.Min(len, u + 2.4f), um = (u + u1) * 0.5f, rr = Rad(um);
                    var g = new GameObject("WindfallTrunk");
                    g.transform.SetParent(root.transform, false);
                    g.transform.SetPositionAndRotation(Axis(um), Quaternion.LookRotation(dir, nrm));
                    var cc = g.AddComponent<CapsuleCollider>();
                    cc.direction = 2; cc.radius = rr; cc.height = (u1 - u) + 2f * rr * 0.6f;
                    made.Add(cc);
                }
            }

            // ---- torn roots, standing out of the snow where the trunk goes under (to the sides: the way onto it stays open)
            for (int i = 0; i < 8; i++)
            {
                float h = H(i, 301), h2 = H(i, 302), h3 = H(i, 303);
                float sgn = i % 2 == 0 ? 1f : -1f;
                float ang = (36f + 44f * h) * Mathf.Deg2Rad;                  // off straight up, to one side
                float u = -back + 0.1f + 0.9f * h2;
                Vector3 o = Axis(u);
                Vector3 d = (nrm * Mathf.Cos(ang) + sv * sgn * Mathf.Sin(ang) - dir * (0.1f + 0.55f * h3)).normalized;
                float rl = 1.5f + 1.0f * h3;
                Vector3 bend = (d * 0.6f + sv * sgn * 0.55f + Vector3.down * 0.3f - dir * 0.25f).normalized;
                Vector3 mid = o + d * rl * 0.62f, end = mid + bend * rl * 0.38f;
                w.Limb(o, mid, end, 0.19f - 0.05f * h, 0.055f, 7, seed + 10 + i, 0.14f);
                // (and a thinner root off it, as they fork)
                if (h2 > 0.3f) w.Limb(Vector3.Lerp(o, mid, 0.7f), mid + (d + sv * -sgn * 0.7f + nrm * 0.3f).normalized * 0.5f, mid + (d * 0.6f + sv * -sgn * 0.9f + nrm * 0.2f).normalized * 0.95f, 0.085f, 0.022f, 5, seed + 20 + i, 0f);
            }

            // ---- its branches, down its sides and underside (never on top: that is slid), leaning toward its top: most
            //      snapped off short, a few long, thin and dead
            int stubs = 0;
            for (float u = 2.6f; u < len - 1.0f; u += 1.05f, stubs++)
            {
                float h = H(stubs, 311), h2 = H(stubs, 312), h3 = H(stubs, 313), h4 = H(stubs, 314);
                float sgn = (stubs % 2 == 0) == (h3 < 0.75f) ? 1f : -1f;
                float ang = (68f + 86f * h) * Mathf.Deg2Rad;
                float uu = u + 0.7f * h2;
                Vector3 radial = nrm * Mathf.Cos(ang) + sv * sgn * Mathf.Sin(ang);
                Vector3 o = Axis(uu) + radial * (Rad(uu) * 0.6f);
                Vector3 d = (radial + dir * (0.35f + 0.45f * h2)).normalized;
                bool longOne = h4 > 0.7f && uu > 5f;
                float bl = longOne ? 1.3f + 1.1f * h3 : 0.22f + 0.5f * h3;
                float r0 = (longOne ? 0.06f : 0.075f) * (0.8f + 0.5f * h) * Mathf.Lerp(1.15f, 0.8f, uu / len);
                // (a dead branch sweeps up a little toward its end; a long one ends in a point, a stub is snapped)
                Vector3 end = o + (d + nrm * 0.12f + dir * 0.1f).normalized * bl;
                w.Limb(o, o + d * bl * 0.5f, end, r0, longOne ? 0.012f : r0 * 0.78f, 6, seed + 40 + stubs, longOne ? 0f : r0 * 1.4f);
                if (longOne) w.Limb(o + d * bl * 0.45f, o + d * bl * 0.6f + sv * sgn * 0.18f, o + d * bl * 0.75f + (sv * sgn + dir * 0.3f) * 0.45f, r0 * 0.45f, 0.01f, 4, seed + 60 + stubs, 0f);
            }
            // (and two broken limbs under it, down into the snow: what it came to rest on)
            int prop = 0;
            foreach (float u in new[] { len * 0.4f, len * 0.63f })
            {
                float h = H(prop, 321);
                float sgn = prop++ == 0 ? L.side : -L.side;
                Vector3 o = Axis(u) - nrm * (Rad(u) * 0.55f) + sv * sgn * (Rad(u) * 0.35f);
                float gy = Slope.DrawnHeight(o.x + sv.x * sgn * 0.6f, o.z + sv.z * sgn * 0.6f);
                Vector3 foot = new Vector3(o.x, 0f, o.z) + sv * sgn * (0.5f + 0.35f * h) + flatDir * 0.55f; foot.y = gy - 0.4f;
                Vector3 knee = Vector3.Lerp(o, foot, 0.4f) + sv * sgn * 0.3f + flatDir * 0.2f;
                w.Limb(o, knee, foot, 0.11f, 0.06f, 7, seed + 70 + prop, 0f);
            }

            // ---- the standing dead tree, beside the top end, and the limb that comes round under the trunk to hold it
            float uc = L.CrookAt, rc = Rad(uc);
            Vector3 cAxis = Axis(uc);
            const float sr = 0.31f;                                          // its radius at the crook
            Vector3 beside = cAxis + sv * L.side * (rc + sr - 0.05f);
            float sgy = Slope.DrawnHeight(beside.x, beside.z);
            Vector3 lean = (Vector3.up + sv * L.side * 0.05f + flatDir * 0.03f).normalized;
            float below = (beside.y - sgy) / lean.y + 0.7f, above = 3.6f + 1.2f * H(1, 331);
            Vector3 top0 = beside + lean * above;
            float SnagR(float y) { float t = Mathf.InverseLerp(-below, above, y); return Mathf.Lerp(0.43f, 0.15f, t) * (1f + 0.4f * Mathf.Pow(Mathf.Clamp01(1f - t * 6f), 2f)); }
            Vector3 SnagAt(float y) => beside + lean * y + sv * (0.06f * Mathf.Sin(y * 0.8f + seed)) + flatDir * (0.05f * Mathf.Sin(y * 0.55f + seed * 1.7f));
            // (always the bare dead tree built here: a forest fir's crown at the crook hid the trunk's top, the rider and the
            // launch from the camera behind)
            {
                var c = new List<Vector3>(); var r = new List<float>();
                int n = Mathf.CeilToInt((below + above) / 0.55f);
                for (int i = 0; i <= n; i++) { float y = Mathf.Lerp(-below, above, i / (float)n); c.Add(SnagAt(y)); r.Add(SnagR(y)); }
                w.Tube(c, r, 12, seed + 5, 0.08f);
                // (its top snapped off on a slant, the long side standing)
                w.Snapped(c[c.Count - 1], (lean + sv * 0.35f).normalized, r[r.Count - 1], seed + 6, 0.55f, 3);
            }
            {
                var g = new GameObject("WindfallSnag");
                g.transform.SetParent(root.transform, false);
                Vector3 mid = (beside - lean * (below - 0.7f) + top0) * 0.5f;
                g.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(Vector3.Cross(lean, sv).normalized, lean));
                var cc = g.AddComponent<CapsuleCollider>();
                cc.direction = 1; cc.radius = 0.3f; cc.height = below - 0.7f + above;
                made.Add(cc);
            }
            {
                // the cradling limb: out of the standing trunk below the fallen one, under it, and up its far side
                Vector3 p0 = beside - lean * (rc + 0.8f);
                Vector3 p1 = cAxis - nrm * (rc + 0.12f) - sv * L.side * 0.05f;
                Vector3 p2 = cAxis - sv * L.side * (rc + 0.2f) + nrm * 0.02f;
                Vector3 p3 = p2 + (-sv * L.side * 0.4f + Vector3.up * 1.05f);
                var c = new List<Vector3>(); var r = new List<float>();
                for (int i = 0; i <= 10; i++) { float t = i / 10f; c.Add(Curve(p0, p1, p2, p3, t)); r.Add(Mathf.Lerp(0.2f, 0.11f, t)); }
                w.Tube(c, r, 8, seed + 8, 0.06f);
                w.Snapped(p3, (p3 - p2).normalized, 0.11f, seed + 9, 0.22f, 2);
                s.Blob(p3 - (p3 - p2).normalized * 0.04f, 0.19f, 0.13f, seed + 9);
                s.Blob(cAxis + sv * L.side * (rc + 0.02f) + nrm * (rc * 0.7f), 0.3f, 0.17f, seed + 12);   // (in the crook, against the standing trunk)
            }
            {
                // (the standing tree's own dead branches: in rough whorls, drooping, longest half way up, thin and pointed)
                int branches = 0;
                for (float y = -below + 2.4f; y < above - 0.25f; y += 0.42f, branches++)
                {
                    float h = H(branches, 341), h2 = H(branches, 342), h3 = H(branches, 343);
                    if (Mathf.Abs(y) < 0.95f) continue;                           // (none where the trunk lies against it)
                    // (round its far side from the line and the fallen trunk: the half turn that faces away)
                    float a = (L.side > 0f ? -75f : 105f) + 150f * h2;
                    if (y > 1.6f) a = 360f * h2;                                 // (above the trunk: all round)
                    Vector3 radial = Quaternion.AngleAxis(a, Vector3.up) * Vector3.right;
                    Vector3 o = SnagAt(y) + radial * (SnagR(y) * 0.6f);
                    float t = Mathf.InverseLerp(-below + 2.4f, above, y);
                    float bl = (0.5f + 1.5f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 0.9f + 0.1f))) * (0.55f + 0.6f * h3);
                    Vector3 d = (radial + Vector3.down * (0.1f + 0.35f * h)).normalized;
                    bool snapped = h3 < 0.3f;
                    if (snapped) bl *= 0.35f;
                    float r0 = 0.035f + 0.03f * h3 + 0.02f * (1f - t);
                    Vector3 end = o + d * bl + Vector3.down * (0.18f * bl) + Vector3.up * (0.1f * bl * h);
                    w.Limb(o, o + d * bl * 0.5f, end, r0, snapped ? r0 * 0.75f : 0.009f, 5, seed + 90 + branches, snapped ? r0 * 1.3f : 0f);
                }
                s.Blob(top0 - lean * 0.1f - sv * 0.03f, 0.15f, 0.13f, seed + 15);

            }
            // ---- the snow along the top of the trunk
            {
                float u0 = -0.9f, u1 = len - 0.3f;
                const int across = 6;
                int n = Mathf.CeilToInt((u1 - u0) / 0.45f);
                int b0 = s.Count;
                for (int i = 0; i <= n; i++)
                {
                    float u = Mathf.Lerp(u0, u1, i / (float)n);
                    float ends = Mathf.Clamp01(Mathf.Min((u - u0) / 0.3f, (u1 - u) / 0.6f));
                    float n1 = Mathf.PerlinNoise(u * 0.55f + seed * 0.13f, 3.3f), n2 = Mathf.PerlinNoise(u * 1.7f + seed * 0.29f, 9.1f);
                    float wide = (40f + 32f * n1) * Mathf.Deg2Rad, thick = (0.05f + 0.075f * n2) * ends;
                    float rr = Rad(u);
                    Vector3 cx = Axis(u);
                    for (int j = 0; j <= across; j++)
                    {
                        float t = j / (float)across * 2f - 1f, ph = t * wide;
                        Vector3 rad = nrm * Mathf.Cos(ph) + sv * Mathf.Sin(ph);
                        float th = thick * Mathf.Pow(Mathf.Max(0f, 1f - t * t), 0.6f) - (Mathf.Abs(t) > 0.99f ? 0.03f : 0f);
                        s.V(cx + rad * (rr * 1.05f + th), (rad + nrm * 0.6f).normalized, new Vector2(u * 0.5f, 0.5f + 0.5f * t * rr));
                    }
                }
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < across; j++)
                    {
                        int q = b0 + i * (across + 1) + j;
                        s.Quad(q, q + across + 1, q + across + 2, q + 1);
                    }
            }

            // ---- where the forest does not reach it, a stand of its own firs planted by it (Windfall.StandOf): grown and
            //      buried as the forest grows them there, each solid at its trunk as a tree is
            foreach (var t in Windfall.StandOf(L))
            {
                var g = Forest.PlantLike(root.transform, t.at, t.pick, t.yaw, "StandFir", out float vis, out _);
                if (g == null) continue;
                var hit = new GameObject("StandTrunk");
                hit.transform.SetParent(root.transform, false);
                hit.transform.position = t.at + Vector3.up * 2f;
                var ob = hit.AddComponent<Obstacle>();
                ob.label = "Tree"; ob.standHeight = Mathf.Max(0.1f, vis);   // (a snowball knows it by its height: RiderSnowball)
                var tc = hit.AddComponent<CapsuleCollider>();
                tc.direction = 1; tc.radius = 0.38f; tc.height = Mathf.Min(5f, vis + 1f);
                g.transform.SetParent(hit.transform, true);   // (its fir under its own trunk: knocked down, only that tree goes)
            }

            var wr = Part(root.transform, "WindfallWood", w.Mesh("WindfallWood", false), bark, true);
            wr.sharedMaterials = new[] { bark, wood };
            Part(root.transform, "WindfallSnow", s.Mesh("WindfallSnow", true), snow, false);
            Windfall.Solids(f.id, made);
        }

        /// <summary>A curve from a to d by way of b and c (a Catmull-Rom through the four).</summary>
        static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            if (t < 1f / 3f) return CatmullRom(a + (a - b), a, b, c, t * 3f);
            if (t < 2f / 3f) return CatmullRom(a, b, c, d, t * 3f - 1f);
            return CatmullRom(b, c, d, d + (d - c), t * 3f - 2f);
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t) =>
            0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (3f * p1 - p0 - 3f * p2 + p3) * t * t * t);

        static MeshRenderer Part(Transform root, string name, Mesh mesh, Material m, bool shadows)
        {
            var g = new GameObject(name);
            g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            return r;
        }

        /// <summary>A mesh being gathered, its points given in the world and kept about `origin`: bark (sub-mesh 0) and torn wood (1).</summary>
        class Writer
        {
            readonly Vector3 origin;
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> tri = new List<int>(), pale = new List<int>();
            List<int> into;
            public Writer(Vector3 origin) { this.origin = origin; into = tri; }
            public int Count => v.Count;

            public int V(Vector3 p, Vector3 nn, Vector2 t) { v.Add(p - origin); n.Add(nn); uv.Add(t); return v.Count - 1; }
            /// (each triangle turned to face the way its corners' normals point)
            public void Tri(int a, int b, int c)
            {
                if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n[a] + n[b] + n[c]) < 0f) { int s = b; b = c; c = s; }
                into.Add(a); into.Add(b); into.Add(c);
            }
            public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

            static Vector2 In(Rect r, float x, float y) => new Vector2(r.x + r.width * x, r.y + r.height * y);

            /// <summary>Bark round a line of centres (each with its radius), a little out of round. The bark's strip runs along
            /// it, mirrored back and forth every BarkLong, and round it, mirrored every BarkRound: no seam either way.</summary>
            public void Tube(List<Vector3> c, List<float> r, int sides, int seed, float wobble)
            {
                int rings = c.Count;
                float rAvg = 0f; for (int i = 0; i < rings; i++) rAvg += r[i]; rAvg /= rings;
                // (a whole number of there-and-backs round it)
                int turns = Mathf.Max(1, Mathf.RoundToInt(2f * Mathf.PI * rAvg / (2f * BarkRound)));
                // a frame carried along it (no twist where it bends)
                var ps = new Vector3[rings]; var qs = new Vector3[rings];
                Vector3 t0 = (c[1] - c[0]).normalized;
                Vector3 p = Vector3.Cross(t0, Mathf.Abs(t0.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var dist = new float[rings];
                for (int i = 0; i < rings; i++)
                {
                    Vector3 t = (c[Mathf.Min(rings - 1, i + 1)] - c[Mathf.Max(0, i - 1)]).normalized;
                    p = (p - t * Vector3.Dot(p, t)).normalized;
                    ps[i] = p; qs[i] = Vector3.Cross(t, p);
                    dist[i] = i == 0 ? 0f : dist[i - 1] + Vector3.Distance(c[i], c[i - 1]);
                }
                float off = (seed % 17) * 0.37f;
                float Rad(int j, int i) => r[i] * (1f + wobble * 2f * (Mathf.PerlinNoise(seed * 3.7f + (j % sides) * 0.9f, dist[i] * 0.8f + seed * 0.31f) - 0.5f));
                int b0 = v.Count;
                for (int j = 0; j <= sides; j++)
                {
                    float th = j / (float)sides * Mathf.PI * 2f;
                    float round = Mathf.PingPong(j / (float)sides * 2f * turns, 1f);
                    for (int i = 0; i < rings; i++)
                    {
                        Vector3 d = ps[i] * Mathf.Cos(th) + qs[i] * Mathf.Sin(th);
                        V(c[i] + d * Rad(j, i), d, In(BarkUV, Mathf.PingPong((dist[i] + off) / BarkLong, 1f), round));
                    }
                }
                for (int j = 0; j < sides; j++)
                    for (int i = 0; i < rings - 1; i++)
                    {
                        int c0 = b0 + j * rings + i, c1 = c0 + rings;
                        Quad(c0, c1, c1 + 1, c0 + 1);
                    }
            }

            /// <summary>A limb from a through b to c (a bend at b), tapering; its end snapped (pale wood, splinters `snap` long) or, snap 0, left as it tapers.</summary>
            public void Limb(Vector3 a, Vector3 b, Vector3 c, float r0, float r1, int sides, int seed, float snap)
            {
                var cs = new List<Vector3>(); var rs = new List<float>();
                const int n = 4;
                for (int i = 0; i <= n; i++)
                {
                    float t = i / (float)n;
                    cs.Add(Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t));
                    rs.Add(Mathf.Lerp(r0, r1, t));
                }
                Tube(cs, rs, sides, seed, 0.1f);
                if (snap > 0f) Snapped(c, (c - b).normalized, r1, seed, snap, 1);
            }

            /// <summary>A snapped end at o, facing d: pale torn wood across it, jagged, and a few splinters standing out of it.</summary>
            public void Snapped(Vector3 o, Vector3 d, float r, int seed, float reach, int shards)
            {
                into = pale;
                Vector3 p = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized, q = Vector3.Cross(d, p);
                const int sides = 10;
                // a jagged face of split wood: high on one side, low on the other, as a trunk tears
                int cc = V(o + d * (reach * 0.12f), d, In(EndUV, 0.5f, 0.5f));
                int f0 = v.Count;
                for (int j = 0; j <= sides; j++)
                {
                    float th = j / (float)sides * Mathf.PI * 2f;
                    Vector3 rad = p * Mathf.Cos(th) + q * Mathf.Sin(th);
                    float jag = (j % 2 == 0 ? 0.1f : -0.03f) + 0.16f * Mathf.Cos(th + seed);
                    V(o + rad * r * 1.02f + d * (reach * jag), (d + rad * 0.5f).normalized, In(EndUV, 0.5f + Mathf.Cos(th) * 0.46f, 0.5f + Mathf.Sin(th) * 0.46f));
                }
                for (int j = 0; j < sides; j++) Tri(cc, f0 + j, f0 + j + 1);
                // splinters: short flat shards along the grain, on the high side
                for (int k = 0; k < shards; k++)
                {
                    float h = Slope.Hash01(seed, k, 351), h2 = Slope.Hash01(seed, k, 352);
                    float th = -seed + (k - (shards - 1) * 0.5f) * 0.7f + (h - 0.5f) * 0.4f;
                    Vector3 rad = p * Mathf.Cos(th) + q * Mathf.Sin(th), tan = Vector3.Cross(d, rad);
                    Vector3 basePt = o + rad * r * (0.55f + 0.35f * h2);
                    float wdt = r * 0.3f, ln = reach * (0.45f + 0.5f * h);
                    Vector3 tip = basePt + d * ln + tan * (wdt * (h2 - 0.5f));
                    int i0 = V(basePt + tan * wdt - d * 0.04f, rad, In(SplitUV, 0.1f, 0.05f));
                    int i1 = V(basePt - tan * wdt - d * 0.04f, rad, In(SplitUV, 0.35f, 0.05f));
                    int i2 = V(tip, rad, In(SplitUV, 0.22f, 0.9f));
                    Tri(i0, i1, i2);
                    int j0 = V(basePt + tan * wdt - d * 0.04f, -rad, In(SplitUV, 0.6f, 0.05f));
                    int j1 = V(basePt - tan * wdt - d * 0.04f, -rad, In(SplitUV, 0.85f, 0.05f));
                    int j2 = V(tip, -rad, In(SplitUV, 0.72f, 0.9f));
                    Tri(j0, j1, j2);
                }
                into = tri;
            }

            /// <summary>A lump of snow sat at o: a low dome, r across, h high.</summary>
            public void Blob(Vector3 o, float r, float h, int seed)
            {
                const int rings = 3, spokes = 8;
                int top = V(o + Vector3.up * h, Vector3.up, new Vector2(0.5f, 0.5f));
                int b0 = v.Count;
                for (int i = 1; i <= rings; i++)
                    for (int j = 0; j <= spokes; j++)
                    {
                        float a = i / (float)rings * Mathf.PI * 0.5f, th = j / (float)spokes * Mathf.PI * 2f;
                        float wob = 1f + 0.15f * Mathf.Sin(th * 3f + seed);
                        Vector3 d = new Vector3(Mathf.Cos(th) * Mathf.Sin(a) * wob, Mathf.Cos(a), Mathf.Sin(th) * Mathf.Sin(a) * wob);
                        V(o + new Vector3(d.x * r, d.y * h - (i == rings ? 0.06f : 0f), d.z * r), new Vector3(d.x, d.y + 0.4f, d.z).normalized, new Vector2(0.5f + d.x * 0.5f, 0.5f + d.z * 0.5f));
                    }
                for (int j = 0; j < spokes; j++) Tri(top, b0 + j, b0 + j + 1);
                for (int i = 0; i < rings - 1; i++)
                    for (int j = 0; j < spokes; j++)
                    {
                        int q = b0 + i * (spokes + 1) + j;
                        Quad(q, q + spokes + 1, q + spokes + 2, q + 1);
                    }
            }

            public Mesh Mesh(string name, bool smooth)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
                m.subMeshCount = pale.Count > 0 ? 2 : 1;
                m.SetTriangles(tri, 0);
                if (pale.Count > 0) m.SetTriangles(pale, 1);
                if (smooth) m.RecalculateNormals();
                m.RecalculateTangents();
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
