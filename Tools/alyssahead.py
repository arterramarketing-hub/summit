# Alyssa's head, sculpted after her photos (References/Characters/Alyssa, never committed), and what goes with it: her
# hair under the beanie, the ribbed beanie, her goggles (worn, and pushed up on the beanie), the two plaits and the hood
# lying behind her neck. MakeHero.py builds it all into Alyssa.fbx.
#
# The skin, eyes and brows are Val's (Tools/valhead.py), with her own measures: a soft oval with full cheeks and a
# small round chin, calm almond eyes, a straight nose with a round tip, a closed warm smile. The grid's rows bend to follow the smile
# (Head), so the lips and the line between them are clean in the one skin.
#
# Head units as in valhead.py (x to her left, y to the back, z up, the eyes about 0); the plaits and the hood lie on the
# hoodie and are in metres.

import math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import valhead

K = valhead.variant("alyssa")
Part, sst, g, FRONT = K.Part, K.sst, K.g, K.FRONT

K.EX, K.EZ, K.ER = 0.0428, 0.0004, 0.0242
K.EW, K.EUP, K.ELOW = 0.0212, 0.0083, 0.0071
K.MOUTH_Z, K.MOUTH_W = -0.0856, 0.0362
K.BROW = [(0.0120, 0.0194, 0.0035), (0.0220, 0.0204, 0.0047), (0.0340, 0.0215, 0.0049), (0.0460, 0.0226, 0.0042), (0.0570, 0.0217, 0.0030), (0.0690, 0.0178, 0.0013)]      # x, z, half its height
K.ROWS = [
    (0.1200, 0.1200, 0.1200, 0.0330, 0.0360, 0.0400), (0.1060, 0.1060, 0.1060, 0.0630, 0.0650, 0.0760),
    (0.0840, 0.0840, 0.0840, 0.0825, 0.0840, 0.0980), (0.0600, 0.0600, 0.0600, 0.0912, 0.0935, 0.1080),
    (0.0360, 0.0360, 0.0340, 0.0936, 0.0970, 0.1115), (0.0120, 0.0120, 0.0060, 0.0938, 0.0965, 0.1100),
    (-0.0140, -0.0140, -0.0220, 0.0926, 0.0970, 0.1030), (-0.0400, -0.0400, -0.0500, 0.0892, 0.0980, 0.0910),
    (-0.0660, -0.0640, -0.0760, 0.0842, 0.0980, 0.0790), (-0.0900, -0.0850, -0.0980, 0.0750, 0.0968, 0.0680),
    (-0.1110, -0.1030, -0.1140, 0.0628, 0.0945, 0.0600), (-0.1280, -0.1170, -0.1270, 0.0520, 0.0850, 0.0560),
    (-0.1390, -0.1300, -0.1380, 0.0480, 0.0660, 0.0550), (-0.1450, -0.1420, -0.1490, 0.0482, 0.0500, 0.0550),
    (-0.1560, -0.1560, -0.1600, 0.0488, 0.0430, 0.0560), (-0.1760, -0.1750, -0.1760, 0.0500, 0.0430, 0.0590),
    (-0.2020, -0.2020, -0.2020, 0.0580, 0.0500, 0.0670)]

# ---- the mouth: a closed, warm smile. Heights of its lines at a distance from the middle
def smile(ax):
    """The top of the upper lip, the line between the lips, the lower edge of the lower lip."""
    q = np.clip(np.abs(ax) / K.MOUTH_W, 0, 1)
    c = K.MOUTH_Z + 0.0094 * q ** 2.0
    up = c + 0.0056 * np.clip(1 - q ** 1.9, 0, 1) ** 0.95 - 0.0009 * g(ax, 0.0, 0.0036)
    low = c - 0.0082 * np.clip(1 - (q / 0.96) ** 2.0, 0, 1) ** 0.95
    return up, c, low

def sculpt(x, z):
    ax = np.abs(x)
    d = 0.0022 * g(ax, 0.038, 0.034) * g(z, 0.026, 0.013)                    # a soft brow
    d = d - 0.0066 * g(ax, K.EX - 0.003, 0.023) * g(z, K.EZ + 0.001, 0.0165)     # the sockets
    d = d - 0.0024 * g(ax, 0.0, 0.015) * g(z, 0.014, 0.012)
    # the nose: straight and slim, a rounded tip, small wings
    k = sst(0.026, -0.040, z)
    tall = 0.0178 * k ** 1.05 * sst(-0.0690, -0.0380, z)
    d = d + tall * np.exp(-(ax / (0.0072 + 0.0056 * k)) ** 2.1)
    d = d + 0.0062 * g(ax, 0.0, 0.0124) * g(z, -0.0432, 0.0108)
    d = d + 0.0050 * g(ax, 0.0138, 0.0064) * g(z, -0.0482, 0.0070)
    d = d - 0.0010 * g(ax, 0.0224, 0.0042) * g(z, -0.048, 0.008)
    # the cheeks: full and lifted by the smile, a soft fold beside the mouth
    d = d + 0.0066 * g(ax, 0.050, 0.023) * g(z, -0.040, 0.021)
    d = d + 0.0036 * g(ax, 0.053, 0.018) * g(z, -0.070, 0.019)
    d = d - 0.0012 * g(ax, 0.0325 + 0.42 * np.clip(-0.052 - z, 0, 0.03), 0.0066) * g(z, -0.066, 0.013)
    # round the mouth, and the chin
    d = d + 0.0036 * np.exp(-(ax / 0.031) ** 2.6) * g(z, -0.086, 0.018)
    d = d - 0.0010 * g(ax, K.MOUTH_W + 0.0010, 0.0075) * g(z, K.MOUTH_Z + 0.0094, 0.0075)
    d = d - 0.0024 * g(ax, 0.0, 0.022) * g(z, -0.1070, 0.0058)
    d = d + 0.0066 * g(ax, 0.0, 0.022) * g(z, -0.1190, 0.0125)
    return d
K.sculpt = sculpt

def place(x, z):
    """Where on the outline a point of the face is: how far down (rows) and round (radians)."""
    th, t = math.asin(max(-1, min(1, x / 0.097))), 8.0
    f = lambda t_, th_: np.array([float(q) for q in K.outline(np.array(t_), np.array(th_))])[[0, 2]]
    for _ in range(12):
        p = f(t, th); e = 1e-4
        J = np.column_stack(((f(t + e, th) - p) / e, (f(t, th + e) - p) / e))
        s = np.linalg.solve(J, np.array([x, z]) - p); t += float(np.clip(s[0], -1, 1)); th += float(np.clip(s[1], -0.3, 0.3))
    return t, th

TOP = [0.036, 0.029, 0.021, 0.013, 0.005, -0.003, -0.011, -0.019, -0.027, -0.0335, -0.0385, -0.0425, -0.0465, -0.0505, -0.0545, -0.0590, -0.0640]
MOUTH_ROWS = 11                                # the rows that follow the smile (below TOP's), even at the cheeks
def rows_and_columns():
    zs = TOP + list(np.linspace(-0.0700, -0.1015, MOUTH_ROWS)) + [-0.1060, -0.1125, -0.1200, -0.1300, -0.1375]
    fine = np.linspace(0, len(K.ROWS) - 1, 4000); fz = K.curve(fine)[:, 0]
    at = lambda z: float(fine[np.argmin(np.abs(fz[:3400] - z))])
    corner = math.degrees(place(K.MOUTH_W, float(smile(K.MOUTH_W)[1]))[1])          # (a column runs through each corner of the mouth)
    half = [corner * k for k in (0.0, 0.125, 0.25, 0.375, 0.5, 0.63, 0.76, 0.89, 1.0)] + [26.4, 30.0, 34.0, 38.5, 43.5, 49.5, 56.5, 65.0, 76.0, 90.0, 108.0, 130.0, 155.0, 180.0]
    return [0.0, 1.0, 2.0, 3.0] + [at(z) for z in zs] + [12.6, 13.2, 14.0, 15.0, 16.0], [math.radians(a) for a in [-a for a in half[:0:-1]] + half]
K.rows_and_columns = rows_and_columns

class Head(K.Head):
    def __init__(self):
        super().__init__()
        M, r0, W = self.M, 4 + len(TOP), K.MOUTH_W; vs = {}
        for c in range(M):
            th = self.ths[c]
            if abs(th) > 1.1: continue
            flat = [self.v[(r0 + i) * M + c] for i in range(MOUTH_ROWS)]; x = flat[5].x
            u, c_, low = [float(q) for q in smile(max(-W, min(W, x)))]; q = min(1.0, abs(x) / W); full = max(0.0, 1 - q * q)
            k = float(sst(W * 0.98, W + 0.016, abs(x)))
            lines = [(u + 0.0058, 0.0), (u + 0.0018, 0.0002 * full), (u, 0.0006 * full), (u * 0.5 + c_ * 0.5, 0.0017 * full), (c_ + 0.0006, 0.0010 * full), (c_, -0.0009 * full),
                     (c_ - 0.0007, 0.0012 * full), (c_ * 0.5 + low * 0.5, 0.0029 * full), (low, 0.0008 * full), (low - 0.0020, 0.0), (low - 0.0056, 0.0)]
            for i, (z, lift) in enumerate(lines):
                m_ = float(sst(0.84, 1.0, q)); z = z * (1 - m_) + (c_ + (5 - i) * 0.0019) * m_          # (at the corners the rows spread evenly again)
                z = z * (1 - k) + flat[i].z * k; t = self.ts[r0 + i]
                for _ in range(20):                                                  # (the row that is at that height in this column)
                    e = 1e-3; z0, z1 = float(K.outline(np.array(t), np.array(th))[2]), float(K.outline(np.array(t + e), np.array(th))[2]); t += max(-0.5, min(0.5, (z - z0) / ((z1 - z0) / e)))
                j = (r0 + i) * M + c; self.v[j] = Vector([float(q_) for q_ in K.surface(np.array(t), np.array(th))]) + Vector((0, -lift, 0)); vs[j] = float(K.v_of(t))
        for i, f in enumerate(self.f):
            if len(f) == 4 and any(j in vs for j in f): self.fuv[i] = tuple((uv[0], vs.get(j, uv[1])) for j, uv in zip(f, self.fuv[i]))
        self.tree = BVHTree.FromPolygons(self.v, self.f)
K.Head = Head

# ---- the eyes: almond, calm, a little narrowed by the smile; a thin dark line of lashes
def crease(ax): return K.EZ + 0.0114 - 9.0 * (ax - K.EX) ** 2                     # the fold over the lid
def eye(H, sx, skin, balls, shapes):
    EX, EZ, ER, EW = K.EX, K.EZ, K.ER, K.EW
    cx = sx * EX; cy = H.on(cx, EZ).y - 0.0034 + ER
    def on_ball(x, z, lift):
        rr = (ER + lift) ** 2 - (x - cx) ** 2 - (z - EZ) ** 2
        return cy - math.sqrt(rr) if rr > 0 else 9.0
    n = 16; u0, v0, k0 = K.EYE_P
    def puv(x, z): return (u0 + k0 * (0.5 + (x - cx) * sx / 0.046), v0 + k0 * (0.5 + (z - EZ) / 0.046))
    def edge(u, up):     # almond: highest a little inside the middle above, a little outside it below; the outer corner a touch higher
        w = u + 0.10 * (1 - u * u) if up else u - 0.12 * (1 - u * u)
        arch = max(0.0, 1 - abs(w) ** 2.0) ** 0.92
        return EZ + 0.0011 * u + (K.EUP if up else -K.ELOW) * arch
    def open_(x, z): u = max(-1.0, min(1.0, (x - cx) * sx / EW)); return edge(u, False) - 0.0012 < z < edge(u, True) + 0.0012
    rings = []
    for a, wx, wz in ((0.24, 1, 1), (0.50, 1, 0.80), (0.80, 1, 0.62), (1.12, 0.95, 0.52)):        # (only as much of the ball as the lids cover)
        r = ER * math.sin(a); row = []
        for i in range(n):
            b = 2 * math.pi * i / n; x, z = cx + r * wx * math.cos(b), EZ + r * wz * math.sin(b); y = on_ball(x, z, 0.0); row.append(balls.add((x, y if a < 0.7 or open_(x, z) else max(y, H.on(x, z).y + 0.0016), z), puv(x, z)))      # (past the lids it stays under the skin)
        rings.append(row)
    mid = balls.add((cx, cy - ER, EZ), puv(cx, EZ))
    for i in range(n): balls.face((rings[0][i], rings[0][(i + 1) % n], mid), out=FRONT)
    for a, b in zip(rings, rings[1:]):
        for i in range(n): balls.face((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]), out=FRONT)
    m = 13
    def y_at(x, z, lift, sink): return min(H.on(x, z).y + sink, on_ball(x, z, lift))
    def move(P, ix, x, z, lift, sink): shapes.setdefault("Blink", []).append((P.v[ix].copy(), Vector((x, y_at(x, z, lift, sink), z))))
    dark = (K.HAIR_P[0] + 0.01, K.HAIR_P[1] + 0.006); up, low, lash = [], [], []
    for i in range(m):
        u = -math.cos(math.pi * i / (m - 1)) * 0.45 + (-1 + 2 * i / (m - 1)) * 0.55; x = cx + sx * u * EW
        z1, z0 = edge(u, True), edge(u, False); reach = 0.0062 * (0.45 + 0.55 * max(0.0, 1 - u * u)); col = []; fold = crease(abs(x))
        for k, (dz, lift, sink) in enumerate(((0.0, 0.0008, 0.0006), (0.0004, 0.0018, 0.0003), (0.42 * reach, 0.0018, 0.0002), (0.72 * reach, 0.0010, 0.0004), (reach, -0.0200, 0.0006))):
            z = z1 + dz; ix = skin.add((x, y_at(x, z, lift, sink), z), H.uv(x, (z1 - 0.0060, z1 - 0.0056, min(z, fold - 0.0030), min(z, fold - 0.0012), z)[k])); col.append(ix)
            if k < 4: move(skin, ix, x, z - (z1 - z0 + 0.0012 * (1 - u * u)) * (1.0, 0.97, 0.52, 0.06)[k], (0.0020, 0.0028, 0.0028, 0.0022)[k], (0.0, -0.0012, -0.0014, -0.0010)[k])
        up.append(col)
        d_ = 0.40 + 0.60 * (1 - u * u)
        low.append([skin.add((x, y_at(x, z0 + dz * d_, lift, sink), z0 + dz * d_), H.uv(x, z0 + dz * d_)) for dz, lift, sink in ((0.0, 0.0006, 0.0006), (-0.0005, 0.0008, 0.0002), (-0.0026, 0.0002, 0.0001), (-0.0052, -0.0200, 0.0006))])
        # the lashes: a dark line along the lid's edge that sweeps out and up, longer toward the outer corner
        w = max(0.0, 1 - u * u) ** 0.5; out = max(0.0, u + 0.25) / 1.25
        x = cx + sx * (u * EW * 0.97); l_ = []
        for dz, dx, dy, lift in ((-0.0005 * w - 0.0001, 0.0, 0.0, 0.0020), (0.0004 + 0.0004 * out, 0.0, 0.0, 0.0022), (0.0008 + 0.0013 * out, 0.0006 * out, -0.0005 - 0.0003 * out, 0.0021)):
            y = y_at(x, z1 + dz * 0.5, lift, -0.0010) + dy; ix = balls.add((x + sx * dx, y, z1 + dz), dark); l_.append(ix)
            zz = z0 - 0.0012 * (1 - u * u) + dz * 0.6
            shapes.setdefault("Blink", []).append((balls.v[ix].copy(), Vector((x + sx * dx, y_at(x, zz, 0.0034, -0.0018) + dy, zz - (0.0006 * out if dy else 0)))))
        lash.append(l_)
    for S in (up, low):          # the lids run out into the skin past the corners
        for e_, at_ in ((-1, 0), (1, len(S))):
            x = cx + sx * e_ * (EW + 0.0056); c = S[0 if e_ < 0 else -1]; zs = [EZ + (skin.v[j].z - EZ) * 0.7 for j in c]
            S.insert(at_, [skin.add((x, H.on(x, z).y + 0.0008, z), H.uv(x, z)) for z in zs])
    for S, P in ((up, skin), (low, skin), (lash, balls)):
        for a, b in zip(S, S[1:]):
            for k in range(len(a) - 1): P.face((a[k], a[k + 1], b[k + 1], b[k]), out=FRONT)
K.eye = eye

# ---- brows: painted on the head itself, so nothing shows round them; the shape that lifts them moves the head's own points
def brow_at(ax): b = np.array(K.BROW); return np.interp(ax, b[:, 0], b[:, 1]), np.interp(ax, b[:, 0], b[:, 2])
def brows(H, P, shapes):
    for p in list(H.v):
        ax = abs(p.x)
        if p.y > 0 or ax > 0.092: continue
        zc = float(brow_at(ax)[0]); w = float(np.exp(-abs((p.z - zc) / 0.0125) ** 2.4) * (0.45 + 0.55 * sst(0.0, 0.016, ax)) * sst(0.092, 0.060, ax))
        if w > 0.02: shapes.setdefault("Brows", []).append((p.copy(), H.on(p.x, p.z + 0.0062 * w)))
K.brows = brows

# ---- the hair on her head: parted in the middle and drawn back close to the head, down over the ears to the plaits
C0 = K.DOME
STRANDS, KNIT = (0.47, 0.874, 0.32, 0.112), (0.82, 0.874, 0.15, 0.112)          # on the picture: across a strand (0 its ridge, 1 its underside), and along it
def kuv(valley, up): return (KNIT[0] + KNIT[2] * valley, KNIT[1] + KNIT[3] * min(1.0, max(0.0, up)))      # the knit: 0 the top of a rib, 1 between two
def huv(across, along): return (STRANDS[0] + STRANDS[2] * min(1.0, max(0.0, across)), STRANDS[1] + STRANDS[3] * min(1.0, max(0.0, along)))
def hairline(az): return float(np.interp(abs(az), [0, 4, 10, 19, 27, 45, 55, 66, 76, 86, 98, 112, 135, 180], [0.072, 0.0600, 0.0548, 0.0545, 0.0550, 0.0415, 0.0225, 0.0110, 0.0045, -0.0150, -0.0420, -0.054, -0.048, -0.044]))
def brim(az): return float(np.interp(abs(az), [0, 20, 40, 55, 66, 76, 86, 98, 112, 140, 180], [0.0570, 0.0555, 0.0470, 0.0290, 0.0080, -0.0150, -0.0380, -0.0520, -0.0560, -0.0580, -0.0590]))
def skin_dist(tree, d):
    hit = tree.ray_cast(C0 + d * 0.5, -d)[0]
    return (hit - C0).length if hit else 0.09
def el_of(tree, az, z):
    """How far up from the middle of the head (degrees) its skin is at a height, in a direction round it."""
    lo, hi = -75.0, 80.0
    for _ in range(30):
        e = (lo + hi) / 2; d = K.ray(az, e)
        if (C0 + d * skin_dist(tree, d)).z < z: lo = e
        else: hi = e
    return (lo + hi) / 2

def hair(H, P):
    n = 40; azs = [-180 + 360 * (i + 0.5) / n for i in range(n)]; rings = []
    def on(az, el, lift): d = K.ray(az, el); return C0 + d * (skin_dist(H.tree, d) + lift)
    for f, lift in ((-0.02, -0.0020), (0.03, 0.0022), (0.14, 0.0040), (0.34, 0.0054), (0.60, 0.0062), (0.84, 0.0060)):
        row = []
        for az in azs:
            e0 = el_of(H.tree, az, hairline(az)); part = 0.0026 * math.exp(-(az / 5.0) ** 2)
            row.append(P.add(on(az, e0 + (90 - e0) * f, lift - part), huv(0.45 + 0.35 * abs(math.sin(az * 0.21)), 0.5)))
        rings.append(row)
    top = P.add(on(0, 90, 0.0042), huv(0.4, 0.5))
    for a, b in zip(rings, rings[1:]):
        for i in range(n): P.face((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]), away=C0)
    for i in range(n): P.face((rings[-1][i], rings[-1][(i + 1) % n], top), away=C0)
    # what shows under the beanie: strands from the parting, along the hairline and back over the ears
    for sx in (1, -1):
        for j, (a0, a1, up, w) in enumerate(((1.0, 30.0, 0.8, 0.0018), (46.0, 110.0, 2.2, 0.0022), (44.0, 112.0, 4.6, 0.0034))):
            m = 8 if j == 0 else 12; path = []
            for k in range(m + 1):
                u = k / m; az = a0 + (a1 - a0) * u
                e = el_of(H.tree, az, hairline(az)) + up + 0.35 * math.sin(u * 9 + j * 2)
                path.append(on(sx * az, e, 0.0026 + 0.0008 * j))
            rows = []
            for k, q in enumerate(path):
                t = (path[min(k + 1, m)] - path[max(k - 1, 0)]).normalized(); nr = q - C0; nr = (nr - t * nr.dot(t)).normalized(); sd = t.cross(nr); u = k / m
                wk = w * (0.35 + 0.65 * min(1.0, u * 5)) * (1.0 if u < 0.85 else 1 - 0.8 * (u - 0.85) / 0.15)
                rows.append([P.add(q + sd * wk * a + nr * wk * h, huv(c, 0.35 + 0.5 * math.sin(math.pi * u))) for a, h, c in ((-1.0, -0.45, 0.95), (-0.45, 0.45, 0.30), (0.40, 0.50, 0.05), (1.0, -0.45, 0.95))])
            for k, (a, b) in enumerate(zip(rows, rows[1:])):
                for i in range(3): P.face((a[i], a[i + 1], b[i + 1], b[i]), out=(path[k] - C0))
K.hair = hair

LAST = {}
# asked for in the character studio (see valhead.asked): where her or his head stands on the page, and the sliders
K.SCALE, K.LEAN, K.EYES = 0.9951, math.radians(5.8), (0.0065, -0.0738)
K.WIDE, K.NOSE, K.TACHE, K.MOUTH, K.CHIN = 0.096, -0.045, -0.08, -0.092, -0.14
K.ASKED = dict(jawW=0.05, faceL=-0.20, chin=0.10, eyeS=0.05, eyeGap=-0.25, eyeH=-0.15)
HEAD_SIZE = -0.05                               # (the whole head: MakeHero.py)

def build():
    parts, shapes, _ = K.build()
    del parts["Ears"]                        # (under the beanie, always: no ears and no studs)
    LAST.update(parts)
    return parts, shapes, []

# ---- the beanie and the goggles
class Cover:
    """What the beanie has to cover, as distances from the middle of the head round it, smoothed; and the beanie on it."""
    def __init__(self):
        v, f = [], []
        for nm in ("Head", "HairCurls"):
            o = len(v); v += LAST[nm].v; f += [tuple(i + o for i in q) for q in LAST[nm].f]
        tree = BVHTree.FromPolygons(v, f); self.head = LAST["Head"].tree
        self.azs, self.els = np.arange(-180, 181, 5.0), np.arange(-60, 91, 5.0)
        D = np.array([[skin_dist(tree, K.ray(a, e)) for e in self.els] for a in self.azs])
        for i, a in enumerate(self.azs):       # a soft knit dome: it stands off the top of the head, and a little to the back
            for j, e in enumerate(self.els):
                d = K.ray(a, e); p = 2.15
                k = (abs(d.x) / 0.1015) ** p + (abs(d.y) / (0.1040 if d.y < 0 else 0.1210)) ** p + (abs(d.z) / 0.1060) ** p
                D[i, j] = max(D[i, j] + 0.0030, k ** (-1 / p) if e > 0 else 0)
        for _ in range(4):
            E = np.pad(D[:-1], ((1, 1), (0, 0)), mode="wrap"); E = np.pad(E, ((0, 0), (1, 1)), mode="edge")
            S = (E[1:-1, 1:-1] * 2 + E[:-2, 1:-1] + E[2:, 1:-1] + E[1:-1, :-2] + E[1:-1, 2:]) / 6
            D = np.maximum(np.vstack((S, S[:1])), D - 0.0012)
        self.D = D; self.low = {}
    def edge(self, az):          # how far up its edge is (degrees)
        az = (az + 180) % 360 - 180; k = round(az * 4)
        if k not in self.low: self.low[k] = el_of(self.head, az, brim(az))
        return self.low[k]
    def base(self, az, el):
        az = (az + 180) % 360 - 180; i, j = (az + 180) / 5, (min(max(el, -60), 90) + 60) / 5
        a, b = min(int(i), len(self.azs) - 2), min(int(j), len(self.els) - 2); s, t = i - a, j - b; D = self.D
        return float((D[a, b] * (1 - s) + D[a + 1, b] * s) * (1 - t) + (D[a, b + 1] * (1 - s) + D[a + 1, b + 1] * s) * t)
    CUFF = 19.0
    def thick(self, az, el):     # how far the knit stands off that: the turned cuff, then the crown
        r = el - self.edge(az)
        return 0.0068 if -8 <= r <= self.CUFF else 0.0026
    def on(self, az, el, lift=0.0): return C0 + K.ray(az, el) * (self.base(az, el) + self.thick(az, el) + lift)

def beanie(Cv):
    P = Part(); n = 80; rows = []
    #      degrees over the edge (or a share of the way to the crown), how far off the head, how deep the ribs
    spec = [("e", 1.5, -0.0030, 0.0), ("e", -0.4, 0.0012, 0.3), ("e", 0.5, 0.0056, 0.8), ("e", 5.0, 0.0072, 1.0), ("e", 13.0, 0.0074, 1.0), ("e", 18.6, 0.0054, 0.8), ("e", 19.4, 0.0012, 0.5),
            ("c", 0.08, 0.0030, 0.9), ("c", 0.24, 0.0032, 0.9), ("c", 0.41, 0.0032, 0.8), ("c", 0.58, 0.0030, 0.8), ("c", 0.75, 0.0026, 0.7), ("c", 0.90, 0.0022, 0.5)]
    for k, (kind, a, off, rib) in enumerate(spec):
        row = []
        for i in range(n):
            az = 360 * i / n - 180; e = Cv.edge(az)
            el = e + a if kind == "e" else e + 19.4 + (90 - e - 19.4) * a
            row.append(P.add(C0 + K.ray(az, el) * (Cv.base(az, el) + off + (0.0011 * rib if i % 2 else -0.0011 * rib)), kuv(0.0 if i % 2 else rib, (k % 2) * 0.9 + 0.05)))
        rows.append(row)
    top = P.add(C0 + K.ray(0, 90) * (Cv.base(0, 90) + 0.0018), kuv(0.5, 0.5))
    for k, (a, b) in enumerate(zip(rows, rows[1:])):
        for i in range(n):
            i1 = (i + 1) % n; q = (a[i], a[i1], b[i1], b[i]); mid = sum((P.v[j] for j in q), Vector()) / 4
            P.face(q, out=(C0 - mid) if k == 0 else Vector((0, 0, 1)) if k == 5 else (mid - C0))
    for i in range(n): P.face((rows[-1][i], rows[-1][(i + 1) % n], top), away=C0)
    return P

def goggles(Cv, sw):
    """Her goggles, over the eyes, and where each point goes when they are pushed up on the beanie."""
    P = Part(); up = []
    W, TOP, LOW, R = 0.0880, 0.0405, 0.0370, 0.092
    # the frame's outline, from the front: a rounded box with room for the nose
    a = np.linspace(0, 2 * math.pi, 1441)[:-1]; c, s = np.cos(a), np.sin(a); p = 2 / 3.6
    X = W * np.sign(c) * np.abs(c) ** p; Z = np.where(s > 0, TOP, LOW) * np.sign(s) * np.abs(s) ** p
    Z = Z + np.where(s < 0, 0.0215 * np.exp(-(np.abs(X) / 0.0215) ** 2.2), 0) - np.where(s > 0, 0.0050 * (X / W) ** 2, 0)
    ln = np.concatenate(([0], np.cumsum(np.hypot(np.diff(np.append(X, X[0])), np.diff(np.append(Z, Z[0]))))))
    n = 40; at = np.linspace(0, ln[-1], n + 1)[:-1] + ln[-1] / n * 0.25
    X, Z = np.interp(at, ln, np.append(X, X[0])), np.interp(at, ln, np.append(Z, Z[0]))
    tx, tz = np.roll(X, -1) - np.roll(X, 1), np.roll(Z, -1) - np.roll(Z, 1); l = np.hypot(tx, tz); nx, nz = -tz / l, tx / l      # inward
    v = [Vector(q) for q in LAST["Head"].v]; f = list(LAST["Head"].f)
    for nm in ("HairCurls", "Beanie"): o = len(v); v += LAST[nm].v; f += [tuple(i + o for i in q) for q in LAST[nm].f]
    tree = BVHTree.FromPolygons(v, f)
    tilt = math.radians(43); el0 = 36.0; mid = Cv.on(0, el0); U, O = Vector((0, math.sin(tilt), math.cos(tilt))), Vector((0, -math.cos(tilt), math.sin(tilt)))
    def worn(s_, h, d): return Vector((s_, -0.1085 - d + s_ * s_ / (2 * R), 0.0030 + h))
    def raised(s_, h, d): return mid + Vector((s_, 0, 0)) + U * h + O * (0.0090 + d - s_ * s_ / (2 * R))
    def put(s_, h, d, col, foam=False):
        q, r = worn(s_, h, d), raised(s_, h, d)
        if foam:                         # the foam's back edge meets the face (and, pushed up, the knit)
            for w_, dr in ((0, Vector((0, 1, 0))), (1, -O)):
                o = q if w_ == 0 else r; hit = tree.ray_cast(o - dr * 0.05, dr)[0]
                if hit is not None and -0.012 < (hit - o).dot(dr) < 0.060: o = hit + dr * 0.0015
                if w_ == 0: q = o
                else:
                    near = tree.find_nearest(r)[0]
                    if near is not None: r = (o + near * 2) / 3 + (C0 - near).normalized() * 0.0020
        ix = P.add(q, sw(col)); up.append((q.copy(), r)); return ix
    foam, fr, ls = "frame", "frame2", "lens3"
    layers = [(foam, 0.0050, 0.0, True), (foam, 0.0030, 0.001, False), (foam, 0.0022, 0.0075, False)], \
             [(fr, 0.0022, 0.0070, False), (fr, 0.0, 0.0075, False), (fr, -0.0004, 0.0130, False), (fr, 0.0012, 0.0165, False), (fr, 0.0064, 0.0172, False), (fr, 0.0076, 0.0150, False)], \
             [(foam, 0.0074, 0.0150, False), (foam, 0.0100, 0.0149, False)]
    last = None
    for group in layers:
        rings = [[put(X[i] + nx[i] * ins, Z[i] + nz[i] * ins, d, col, fm) for i in range(n)] for col, ins, d, fm in group]
        for r0, r1 in zip(rings, rings[1:]):
            for i in range(n):
                i1 = (i + 1) % n; q = (r0[i], r0[i1], r1[i1], r1[i]); m_ = sum((P.v[j] for j in q), Vector()) / 4
                face_in = group is layers[1] and r0 is rings[-2]
                inward = Vector((nx[i], 0, nz[i]))
                P.face(q, out=(inward if face_in else FRONT * (1.0 if (r0 is rings[-2] or group is layers[2]) and group is not layers[0] else 0.35) - inward * (0.0 if group is layers[2] else 0.8)))
    li, lz = X + nx * 0.0074, Z + nz * 0.0074; cols = []
    for k in range(17):
        x = -1 + 2 * k / 16; x = (x * 0.7 + 0.3 * math.sin(x * math.pi / 2)) * float(li.max()) * 0.999; col = []
        hi, lo = [float(np.interp(x, li[o][np.argsort(li[o])], lz[o][np.argsort(li[o])])) for o in (lz > 0.004, lz <= 0.004)]
        for j in range(4): u = j / 3; col.append(put(x, hi + (lo - hi) * u, 0.0143 + 0.0034 * (1 - (x / W) ** 2) * math.sin(math.pi * u), ls))
        cols.append(col)
    for a_, b_ in zip(cols, cols[1:]):
        for j in range(3): P.face((a_[j], a_[j + 1], b_[j + 1], b_[j]), out=FRONT)
    # the strap: round the beanie from the frame's ends, low at the back; a slider on it
    def polar(q): d = q - C0; return K.angles(d) + (d.length,)
    m = 22; rows = []
    for k in range(m + 1):
        u = k / m; row = []
        for j, (w_, lift) in enumerate(((-1.0, -0.0012), (-0.88, 0.0050), (0.88, 0.0050), (1.0, -0.0012))):
            pos = []
            for fn, back in ((worn, -10.0), (raised, -14.0)):
                a0, e0, r0 = polar(fn(W - 0.004, 0.0, 0.0080)); a0 = abs(a0)
                az = a0 + (360 - 2 * a0) * u; sd = math.sin(math.pi * min(u, 1 - u)); e = e0 + (back - e0) * min(1.0, sd * 1.15)
                half = 8.6 - 1.6 * min(1.0, sd * 1.6)
                q = Cv.on(az, e + w_ * half, lift); near = max(0.0, 1 - min(u, 1 - u) * m / 1.6)
                if near > 0: q = q.lerp(C0 + (q - C0).normalized() * max((q - C0).length, r0 - 0.002), near)
                pos.append(q)
            ix = P.add(pos[0], sw("strap")); up.append((pos[0].copy(), pos[1])); row.append(ix)
        rows.append(row)
    for a_, b_ in zip(rows, rows[1:]):
        for j in range(3): P.face((a_[j], a_[j + 1], b_[j + 1], b_[j]), away=C0)
    for sgn in (1, -1):
        k = 4 if sgn > 0 else m - 4; q = []
        for w_, du, lift in ((-1.25, -1, 0.0005), (1.25, -1, 0.0005), (1.25, 1, 0.0005), (-1.25, 1, 0.0005), (-1.05, -0.7, 0.0062), (1.05, -0.7, 0.0062), (1.05, 0.7, 0.0062), (-1.05, 0.7, 0.0062)):
            r = rows[k]; pos = []
            for which in (0, 1):
                g_ = lambda i: up[i][which]
                lo, hi = g_(r[0]), g_(r[3]); mid_ = (lo + hi) / 2; t_ = (g_(rows[k + 1][1]) - g_(rows[k - 1][1])).normalized(); nr = (mid_ - C0).normalized()
                pos.append(mid_ + (hi - lo) / 2 * w_ + t_ * 0.0075 * du + nr * (0.0030 + lift))
            q.append(P.add(pos[0], sw("frame"))); up.append((pos[0].copy(), pos[1]))
        for fc in ((4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)): P.face([q[i] for i in fc], away=sum((P.v[i] for i in q[:4]), Vector()) / 4 - (P.v[q[0]] - C0).normalized() * 0.004)
    return P, up

def wear(sw):
    """The beanie and the goggles, all on the head: the parts and the shape that pushes the goggles up. sw: a swatch's
    place (the beanie is on the picture, with the hair)."""
    Cv = Cover(); LAST["Beanie"] = b = beanie(Cv); gg, up = goggles(Cv, sw)
    return {"Beanie": b, "Goggles": gg}, {"GogglesUp": up}

# ---- the hood, lying down behind the neck (metres): a soft roll that starts at the throat, stands up beside the neck and
# opens into a deep fold down the back. Each column is its section there: how far from the neck's middle, how high
NECK = Vector((0, 0.015, 0))
HOOD = {0: [(0.088, 1.374), (0.093, 1.392), (0.101, 1.399), (0.112, 1.394), (0.124, 1.379), (0.133, 1.360), (0.122, 1.346)],
        28: [(0.074, 1.400), (0.080, 1.434), (0.090, 1.446), (0.104, 1.441), (0.119, 1.416), (0.129, 1.386), (0.117, 1.370)],
        60: [(0.072, 1.415), (0.080, 1.464), (0.092, 1.480), (0.109, 1.475), (0.126, 1.444), (0.133, 1.412), (0.120, 1.394)],
        100: [(0.076, 1.420), (0.088, 1.468), (0.104, 1.492), (0.125, 1.490), (0.146, 1.458), (0.150, 1.418), (0.130, 1.394)],
        140: [(0.080, 1.415), (0.096, 1.448), (0.124, 1.490), (0.154, 1.490), (0.182, 1.446), (0.178, 1.385), (0.140, 1.360)],
        180: [(0.082, 1.410), (0.104, 1.436), (0.142, 1.482), (0.172, 1.480), (0.198, 1.430), (0.190, 1.345), (0.140, 1.318)]}
def hood():
    """Vertices (with how much each hangs from the hood's own bone) and faces."""
    P = Part(); w = []; ks = sorted(HOOD); n = 34; rings = []
    for i in range(n):
        ph = 360 * (i + 0.5) / n - 180; a = abs(ph)
        k1 = next(k for k in ks if k >= a); k0 = max([k for k in ks if k <= a]); t = (a - k0) / (k1 - k0) if k1 > k0 else 0; t = t * t * (3 - 2 * t) if k0 else t
        sec = [np.array(p) * (1 - t) + np.array(q) * t for p, q in zip(HOOD[k0], HOOD[k1])]
        # (a finer section through the seven)
        pts = []; m = 11
        for j in range(m):
            u = j / (m - 1) * 6; b = min(int(u), 5); f = u - b; p = [sec[min(max(b + o, 0), 6)] for o in (-1, 0, 1, 2)]
            pts.append(0.5 * (2 * p[1] + (p[2] - p[0]) * f + (2 * p[0] - 5 * p[1] + 4 * p[2] - p[3]) * f * f + (3 * p[1] - p[0] - 3 * p[2] + p[3]) * f ** 3))
        row = []; r_ = math.radians(ph); d = Vector((math.sin(r_), -math.cos(r_), 0))
        for j, (r, z) in enumerate(pts):
            s = math.sin(math.pi * j / (m - 1)); soft = sst(20, 70, a)
            r += s * soft * (0.0032 * math.sin(ph * 0.095 + 1.0 + j * 0.35) + 0.0012 * math.sin(ph * 0.19 + 0.4 - j * 0.5)); z += s * soft * 0.0040 * math.sin(ph * 0.085 + 2.0)
            if a > 170 and j > 4: r -= 0.0035                                                     # the seam down its middle
            row.append(P.add(NECK + d * r + Vector((0, 0, z)), (0.5, 0.5)))
            w.append(float(sst(75, 130, a) * sst(1, 6, j)))
        rings.append(row)
    for i in range(n):
        a, b = rings[i], rings[(i + 1) % n]
        for j in range(len(a) - 1):
            q = (a[j], a[j + 1], b[j + 1], b[j]); c = sum((P.v[k] for k in q), Vector()) / 4
            mid = sum((P.v[k] for k in a + b), Vector()) / (2 * len(a))
            P.face(q, away=mid)
    return P, w

# ---- the plaits (metres)
def plaits(tree):
    """Two real plaits, three strands each, over the front of the shoulders: out from under the beanie, clear of whatever
    is in `tree` (the hoodie and its hood; faces turned out), a tie near the end and a loose tuft."""
    P = Part(); tie = Part()
    def smooth(q, m):
        q = [q[0] * 2 - q[1]] + q + [q[-1] * 2 - q[-2]]; out = []
        for i in range(m):
            u = i / (m - 1) * (len(q) - 3); j = min(int(u), len(q) - 4); t = u - j; a, b, c, d = q[j:j + 4]
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
        return out
    for sx in (1, -1):
        ctrl = [Vector((sx * x, y, z)) for x, y, z in ((0.078, 0.034, 1.585), (0.087, 0.018, 1.548), (0.093, -0.012, 1.512), (0.098, -0.058, 1.476), (0.100, -0.108, 1.432), (0.099, -0.142, 1.375),
                                                       (0.097, -0.160, 1.315), (0.095, -0.168, 1.255), (0.094, -0.172, 1.195), (0.094, -0.174, 1.135))]
        path = smooth(ctrl, 60)
        for _ in range(60):
            for i, q in enumerate(path):
                if q.z > 1.50: continue
                need = 0.0205 - 0.004 * i / 59; hit, nm, _i, dist = tree.find_nearest(q)
                if hit is None: continue
                gap = (q - hit).dot(nm)
                if gap < need: q += nm * min(0.004, need - gap)
                elif q.z < 1.40 and gap > need + 0.002: q -= nm * min(0.002, gap - need)
            path = [path[0]] + [path[i] * 0.5 + (path[i - 1] + path[i + 1]) * 0.25 for i in range(1, 59)] + [path[-1]]
        L = [0.0]
        for a, b in zip(path, path[1:]): L.append(L[-1] + (b - a).length)
        def at(d):
            d = min(max(d, 0), L[-1] - 1e-6); i = next(i for i in range(1, 60) if L[i] >= d); t = (d - L[i - 1]) / (L[i] - L[i - 1])
            q = path[i - 1].lerp(path[i], t); tn = (path[min(i + 1, 59)] - path[max(i - 2, 0)]).normalized()
            o = Vector((sx * 0.55 * float(sst(1.40, 1.50, q.z)), -1, 0.25 * float(sst(1.36, 1.44, q.z))))      # away from the body
            o = (o - tn * o.dot(tn)).normalized(); return q, tn, o, tn.cross(o)
        end = next(L[i] for i in range(60) if path[i].z < 1.192)
        per = 0.076; n = 5; steps = int(end / per * 8)
        for s in range(3):
            rings = []
            for k in range(steps + 1):
                d = end * k / steps; q, tn, o, sd = at(d); ph = 2 * math.pi * (d / per + s / 3) * 1.0
                size = 1.0 - 0.24 * d / end; pinch = 1 - 0.45 * float(sst(end - 0.022, end, d)); size *= pinch
                c = q + sd * 0.0100 * size * math.sin(ph) + o * 0.0052 * size * math.sin(2 * ph)
                # the strand's own way (it slants across the plait)
                e = 0.004; f = lambda x: at(x)[0] + sd * 0.0100 * size * math.sin(2 * math.pi * (x / per + s / 3)) + o * 0.0052 * size * math.sin(4 * math.pi * (x / per + s / 3))
                t = (f(min(d + e, end)) - f(max(d - e, 0))).normalized(); a1 = (o - t * o.dot(t)).normalized(); a2 = t.cross(a1)
                fat = size * (0.0104 + 0.0015 * math.cos(2 * ph)); ring = []
                for j in range(n):
                    b = 2 * math.pi * j / n; ring.append(P.add(c + a1 * math.cos(b) * fat * 0.86 + a2 * math.sin(b) * fat, huv(0.5 - 0.5 * math.cos(b), 0.5 + 0.5 * math.sin(2 * ph))))
                rings.append((ring, c))
            for (a, ca), (b, cb) in zip(rings, rings[1:]):
                for j in range(n): P.face((a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]), away=(ca + cb) / 2)
        # the tie: two turns of a black band
        q, tn, o, sd = at(end); rr = []
        for dz, r in ((-0.006, 0.0085), (-0.0045, 0.0118), (-0.001, 0.0118), (0.001, 0.0118), (0.0045, 0.0118), (0.006, 0.0085)):
            rr.append([tie.add(q + tn * dz + (o * math.cos(b) + sd * math.sin(b)) * r, (0, 0)) for b in [2 * math.pi * j / 8 for j in range(8)]])
        for a, b in zip(rr, rr[1:]):
            for j in range(8): tie.face((a[j], a[(j + 1) % 8], b[(j + 1) % 8], b[j]), away=q)
        # the tuft: locks that spread a little and come to soft points
        for j, (side, out, ln, wd) in enumerate(((0.0, 0.30, 0.074, 0.0078), (-0.75, 0.10, 0.066, 0.0066), (0.75, 0.12, 0.069, 0.0066), (-0.38, -0.25, 0.076, 0.0070), (0.40, -0.22, 0.078, 0.0070))):
            rings = []; m = 5
            for k in range(m + 1):
                u = k / m; d = end + 0.003 + ln * u; b = q + tn * (0.003 + ln * u); p_, t_, o_, s_ = at(min(d, L[-1] - 1e-4)); b = p_ + tn * max(0.0, d - L[-1])
                spread = 0.0048 + 0.0088 * math.sin(math.pi * 0.62 * u) ; c = b + s_ * side * spread + o_ * out * spread + s_ * 0.002 * math.sin(u * 5 + j)
                r = wd * (0.72 + 0.5 * math.sin(math.pi * min(1, u * 1.1))) * (1 - u ** 2.6 * 0.94)
                rings.append(([P.add(c + (o_ * math.cos(b_) * 0.75 + s_ * math.sin(b_)) * r, huv(0.5 - 0.5 * math.cos(b_), 0.75 - 0.5 * u)) for b_ in [2 * math.pi * i / 5 for i in range(5)]], c))
            for (a, ca), (b, cb) in zip(rings, rings[1:]):
                for i in range(5): P.face((a[i], a[(i + 1) % 5], b[(i + 1) % 5], b[i]), away=(ca + cb) / 2)
    return P, tie

# ---- the picture
TAN = (1.0, 1.0, 1.0)      # her skin, against the palette's: the palette's skin5 is her own tone now, hands and neck too
def paint(skin, n=1024):
    rng = np.random.default_rng(11)
    def noise(w, h, cx, cy):
        a = rng.random((h // cy + 3, w // cx + 3)); y, x = np.mgrid[0:h, 0:w]; fx, fy = x / cx, y / cy
        i, j = fx.astype(int), fy.astype(int); fx, fy = fx - i, fy - j; fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        return (a[j, i] * (1 - fx) + a[j, i + 1] * fx) * (1 - fy) + (a[j + 1, i] * (1 - fx) + a[j + 1, i + 1] * fx) * fy
    hh = int(n * K.HEAD_V)
    uu, vv = np.meshgrid((np.arange(n) + 0.5) / n, (np.arange(hh) + 0.5) / n)
    th = K.th_of(uu); t = K.T_MAX * (1 - vv / K.HEAD_V)
    x, y, z = K.outline(t, th); ax = np.abs(x); f = sst(0.05, 0.45, np.cos(th))
    skin = np.array(skin, float) * TAN; col = np.empty((hh, n, 3)); col[:] = skin
    def mix(to, k): k = np.clip(k, 0, 1)[..., None]; col[:] = col + (np.array(to) - col) * k
    # (every shade is a warmer, redder skin, never a grey one)
    deep, pink, lit = skin * (0.78, 0.60, 0.50), skin * (1.06, 0.74, 0.68), np.minimum(skin * (1.11, 1.13, 1.12), 0.95)
    G = lambda cx, cz, rx, rz: g(ax, cx, rx) * g(z, cz, rz) * f
    # light and shade on the big planes
    mix(lit, 0.40 * G(0.0, 0.044, 0.050, 0.018)); mix(lit, 0.40 * G(0.0, -0.008, 0.0050, 0.026)); mix(lit, 0.40 * G(0.0, -0.0410, 0.0066, 0.0066))
    mix(lit, 0.34 * G(0.050, -0.021, 0.017, 0.009)); mix(lit, 0.26 * G(0.0, -0.121, 0.014, 0.008))
    mix(deep, 0.34 * sst(0.074, 0.106, ax) * f * sst(-0.13, -0.05, z)); mix(deep, 0.90 * sst(11.5, 12.9, t) * (0.45 + 0.55 * sst(-0.5, 0.8, np.cos(th))))
    # her colour: a soft flush low on the cheeks, a touch on the tip of the nose
    mix(pink, 0.50 * G(0.054, -0.050, 0.026, 0.020)); mix(pink, 0.30 * G(0.0, -0.043, 0.013, 0.010)); mix(pink, 0.22 * G(0.0, -0.120, 0.018, 0.010))
    # the eyes: soft sockets, the crease over the lids
    mix(deep, 0.42 * G(0.0265, 0.009, 0.0095, 0.010)); mix(deep, 0.34 * G(K.EX, 0.0112, 0.023, 0.0040)); mix(deep, 0.30 * G(K.EX - 0.002, -0.0120, 0.018, 0.0036))
    mix(deep * 0.72, 0.60 * np.exp(-((z - crease(ax)) / 0.0010) ** 2) * g(ax, K.EX + 0.001, 0.0165) * f)
    # the nose: warm and light: a narrow bridge, the wings, the nostrils
    mix(deep, 0.20 * G(0.0112, -0.014, 0.0034, 0.020)); mix(deep, 0.24 * G(0.0214, -0.0490, 0.0024, 0.0046))
    mix(np.minimum(skin * (1.34, 1.10, 0.98), 0.98), 0.95 * G(0.0, -0.0555, 0.0200, 0.0070))      # (warm light from below, under the tip)
    mix(deep * (0.62, 0.45, 0.42), 0.66 * G(0.0078, -0.0562, 0.0034, 0.0014))
    fold = 0.0235 + 0.66 * np.clip(-0.050 - z, 0, 0.05)
    mix(deep, 0.30 * np.exp(-((ax - fold) / 0.0042) ** 2) * sst(-0.078, -0.064, z) * sst(-0.046, -0.054, z) * f)
    # the brows: soft dark-brown hairs that lean outward, thicker toward the nose, thin at the tail
    bz, bh = brow_at(ax); d_ = (z - bz) / bh; hr = 0.6 * noise(n, hh, 2, 14) + 0.4 * noise(n, hh, 5, 9)
    lean = np.clip(np.arange(n)[None, :] + np.rint(np.clip(d_, -2, 2) * 5 * np.sign(x)).astype(int), 0, n - 1); hr = np.take_along_axis(hr, lean, 1)
    soft = np.exp(-np.abs(d_) ** 2.6 * 0.95) * sst(0.0088, 0.0195, ax) * sst(0.0715, 0.0600, ax) * f
    mix((0.060, 0.032, 0.020), 0.92 * soft * (0.80 + 0.30 * hr))
    # freckles over the nose and the upper cheeks, a small mole on her left cheek
    r2 = np.random.default_rng(5)
    for i in range(80):
        px, pz = r2.normal(0, 0.034), -0.024 + r2.normal(0, 0.0105); mix(deep * (0.90, 0.80, 0.72), r2.uniform(0.20, 0.46) * np.exp(-((x - px) ** 2 + (z - pz) ** 2) / r2.uniform(0.0006, 0.0011) ** 2) * f)
    mix(deep * 0.45, 0.80 * np.exp(-((x - 0.0565) ** 2 + (z + 0.0585) ** 2) / 0.0011 ** 2) * f)
    # the mouth: rose lips a little deeper than her skin, soft at their edge, a warm line between them that tucks in at the corners
    up, c_, low = smile(ax); q = ax / K.MOUTH_W; lip = skin * (0.92, 0.58, 0.62); e = 0.0010
    mix(deep, 0.24 * G(0.0, -0.0695, 0.0030, 0.0045)); mix(deep, 0.40 * G(0.0, -0.1055, 0.015, 0.0034))
    inside = sst(1.02, 0.90, q) * f
    mix(lip * 0.93, 0.88 * sst(-e, e, up - z) * sst(-e, e, z - c_) * inside)
    mix(lip * 1.03, 0.88 * sst(-e, e, c_ - z) * sst(-e, e, z - low) * inside)
    mix(lit, 0.26 * np.exp(-((z - (c_ * 0.52 + low * 0.48)) / 0.0015) ** 2) * g(ax, 0.0, 0.013) * f)
    mix(lip * (0.50, 0.36, 0.36), 0.85 * np.exp(-((z - c_) / 0.00075) ** 2) * sst(1.06, 0.90, q) * f)
    mix(deep * 0.80, 0.30 * g(ax, K.MOUTH_W + 0.0012, 0.0034) * g(z, K.MOUTH_Z + 0.0096, 0.0032) * f)
    out = np.empty((n, n, 3)); out[:] = (0.080, 0.042, 0.026); out[:hh] = col
    # ---- the patches
    def patch(p):
        u0, v0, w = p[:3]; h = p[3] if len(p) > 3 else w
        a, b, c, d = int((u0 - 0.004) * n), int((u0 + w + 0.004) * n), int((v0 - 0.004) * n), int((v0 + h + 0.004) * n)
        U, V_ = np.meshgrid(((np.arange(a, b) + 0.5) / n - u0) / w, ((np.arange(c, d) + 0.5) / n - v0) / h)
        return (slice(c, d), slice(a, b)), U, V_
    def em(to, k): k = np.clip(k, 0, 1)[..., None]; e_[:] = e_ + (np.array(to) - e_) * k
    # an eye: warm brown, lighter low down where the light goes through it, a dark ring, two catchlights
    s, U, V_ = patch(K.EYE_P); X, Z = (U - 0.5) * 0.046, (V_ - 0.5) * 0.046; r = np.hypot(X, Z - 0.0006)
    e_ = np.empty(U.shape + (3,)); e_[:] = (0.70, 0.665, 0.635); em((0.62, 0.36, 0.31), 0.35 * sst(0.012, 0.020, np.abs(X)))
    a_ = np.arctan2(Z, X); IR = 0.0109
    em((0.100, 0.046, 0.020), sst(IR + 0.0004, IR - 0.0004, r))
    em((0.290, 0.140, 0.052), 0.85 * sst(IR * 0.92, IR * 0.50, r) * (0.62 + 0.38 * np.sin(a_ * 17 + 2 * np.sin(a_ * 5))) * (0.55 + 0.45 * sst(0.004, -0.006, Z)))
    em((0.022, 0.010, 0.006), 0.85 * np.exp(-((r - IR * 0.96) / 0.0010) ** 2)); em((0.006, 0.005, 0.005), sst(0.0046, 0.0040, r))
    em((0.10, 0.06, 0.05), 0.60 * sst(0.0035, 0.0100, Z)); em((0.97, 0.97, 0.97), sst(0.0019, 0.0012, np.hypot(X - 0.0030, Z - 0.0034))); em((0.75, 0.70, 0.66), 0.7 * sst(0.0012, 0.0006, np.hypot(X + 0.0036, Z + 0.0040)))
    out[s] = e_
    # the hair: near-black, a soft brown sheen along the ridge of a strand, fine hairs along it
    s, U, V_ = patch(STRANDS); hs = noise(U.shape[1], U.shape[0], 5, 90); fine = noise(U.shape[1], U.shape[0], 2, 60); U, V_ = np.clip(U, 0, 1), np.clip(V_, 0, 1)
    k = (1 - U) ** 1.15 * (0.42 + 0.58 * V_) * (0.62 + 0.50 * hs + 0.26 * fine)
    out[s] = np.array((0.0085, 0.0062, 0.0055)) + np.array((0.030, 0.0215, 0.0185)) * np.clip(k, 0, 1.2)[..., None]
    # the knit: white wool, shaded between the ribs, its stitches just showing
    s, U, V_ = patch(KNIT); st = 0.5 + 0.5 * np.sin(2 * math.pi * (V_ * 9 + 0.8 * U))
    k = np.clip(1 - 0.42 * sst(0.25, 1.0, U) - 0.05 * st * (1 - U), 0, 1); out[s] = np.array((0.83, 0.83, 0.81)) * np.stack((k, k, np.clip(k * 1.015, 0, 1)), -1)
    return out
