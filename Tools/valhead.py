# Val's head, sculpted after his photos (References/Characters/Valentino, never committed). MakeHero.py builds it into
# Buddy.fbx in place of the ringed head the other riders share.
#
# One skin from the crown to the base of the neck: a grid of columns round the head and rows down it. Every row is a
# rounded outline (its width, how far it stands out in front and behind), and the features are pushed out of or into it
# (sculpt): the brow, the sockets, the nose and its wings, the cheeks, the lips, the chin. The grid is its own uv, so the
# picture painted on it (paint) wraps right round: the fade at the sides and the nape is painted where the hair is cut
# short. The eyes are balls in the sockets with real lids over them; the ears, eyes and hair have their own patches along
# the top of the picture.
#
# Measures are in head units (MakeHero's HV: x to his left, y to the back, z up, the eyes' height about 0), read off the
# two portraits: the eyes 0.098 apart, the mouth 0.076 wide, the face 0.22 across at the cheeks and as good as round.

import math, random
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

EX, EZ, ER = 0.0440, 0.003, 0.0212           # an eye: how far out, how high, the ball's radius
EW, EUP, ELOW = 0.0215, 0.0058, 0.0070       # the opening: half its width, and how far the lids stand above and below
MOUTH_Z, MOUTH_W = -0.0850, 0.0380
BROW = [(0.0150, 0.0225, 0.0050), (0.0230, 0.0240, 0.0070), (0.034, 0.0258, 0.0074), (0.047, 0.0266, 0.0064), (0.060, 0.0246, 0.0046), (0.0720, 0.0200, 0.0018)]
HEAD_V = 0.84                                 # the picture's lower part is the skin; above it the patches
EYE_P, EAR_P, HAIR_P = (0.01, 0.87, 0.12), (0.15, 0.87, 0.12), (0.32, 0.87, 0.66, 0.12)   # u, v, size (width, height)

# the outline, row by row: height at the front, the side and the back; half width; depth in front and behind
ROWS = [
    (0.1200, 0.1200, 0.1200, 0.0330, 0.0360, 0.0400), (0.1060, 0.1060, 0.1060, 0.0637, 0.0660, 0.0760),
    (0.0840, 0.0840, 0.0840, 0.0840, 0.0860, 0.0980), (0.0600, 0.0600, 0.0600, 0.0940, 0.0965, 0.1080),
    (0.0360, 0.0360, 0.0340, 0.0959, 0.1005, 0.1120), (0.0120, 0.0120, 0.0060, 0.0972, 0.1000, 0.1110),
    (-0.0140, -0.0140, -0.0220, 0.0967, 0.1010, 0.1050), (-0.0400, -0.0400, -0.0500, 0.0944, 0.1025, 0.0960),
    (-0.0660, -0.0640, -0.0760, 0.0877, 0.1035, 0.0870), (-0.0900, -0.0850, -0.0980, 0.0805, 0.1030, 0.0810),
    (-0.1120, -0.1030, -0.1140, 0.0732, 0.1025, 0.0780), (-0.1310, -0.1180, -0.1270, 0.0668, 0.0955, 0.0770),
    (-0.1440, -0.1310, -0.1380, 0.0689, 0.0760, 0.0780), (-0.1510, -0.1430, -0.1490, 0.0706, 0.0610, 0.0790),
    (-0.1610, -0.1560, -0.1600, 0.0725, 0.0545, 0.0810), (-0.1780, -0.1750, -0.1760, 0.0735, 0.0545, 0.0840),
    (-0.2020, -0.2020, -0.2020, 0.0780, 0.0600, 0.0890)]

def sst(a, b, v):
    t = np.clip((v - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)

def curve(t):
    """The outline's numbers at t rows down (0 .. len-1), eased through the rows (Catmull-Rom)."""
    R = np.array(ROWS); n = len(R)
    t = np.clip(np.asarray(t, float), 0, n - 1 - 1e-9); i = t.astype(int); f = (t - i)[..., None]
    p = lambda k: R[np.clip(i + k, 0, n - 1)]
    return 0.5 * (2 * p(0) + (p(1) - p(-1)) * f + (2 * p(-1) - 5 * p(0) + 4 * p(1) - p(2)) * f * f + (3 * p(0) - p(-1) - 3 * p(1) + p(2)) * f ** 3)

def outline(t, th):
    """The plain head: t rows down, th round it (0 the front, + his left)."""
    zf, zs, zb, w, df, db = np.moveaxis(curve(t), -1, 0)
    s, c = np.sin(th), np.cos(th)
    p = 2.25
    sx, cy = np.sign(s) * np.abs(s) ** (2 / p), np.sign(c) * np.abs(c) ** (2 / p)
    x = w * sx
    y = np.where(c >= 0, -df * cy, -db * cy) + 0.006
    z = np.where(c >= 0, zs + (zf - zs) * c * c, zs + (zb - zs) * c * c)
    return x, y, z

def g(v, c, r): return np.exp(-((v - c) / r) ** 2)

def sculpt(x, z):
    """How far the face stands out (toward the front) at a place on it."""
    ax = np.abs(x)
    d = 0.0040 * g(ax, 0.040, 0.034) * g(z, 0.031, 0.011)                 # the brow
    d = d - 0.0085 * g(ax, EX - 0.004, 0.022) * g(z, EZ + 0.001, 0.0150)     # the sockets
    d = d - 0.0030 * g(ax, 0.0, 0.016) * g(z, 0.017, 0.010)                # the root of the nose
    # the nose: a straight bridge growing to a rounded tip, with its wings; it ends quickly underneath
    k = sst(0.027, -0.034, z)
    tall = 0.0225 * k ** 1.15 * sst(-0.0505, -0.0395, z)
    wide = 0.0088 + 0.0062 * k
    d = d + tall * np.exp(-(ax / wide) ** 2.3)
    d = d + 0.0028 * g(ax, 0.0, 0.0105) * g(z, -0.034, 0.0085)              # the ball of the tip
    d = d + 0.0098 * g(ax, 0.0165, 0.0072) * g(z, -0.0390, 0.0078)          # the wings
    d = d - 0.0022 * g(ax, 0.0265, 0.0050) * g(z, -0.040, 0.010)           # the crease round them
    # the cheeks: full, high and carried low toward the jaw
    d = d + 0.0052 * g(ax, 0.055, 0.024) * g(z, -0.034, 0.024)
    d = d + 0.0014 * g(ax, 0.055, 0.026) * g(z, -0.086, 0.024)
    d = d - 0.0016 * g(ax, 0.039 + 0.25 * np.clip(-0.055 - z, 0, 0.03), 0.0045) * g(z, -0.066, 0.016)     # the fold from nose to mouth
    # the mouth: the lip under the moustache, the line, the fuller lower lip, the dip and the chin
    m = np.exp(-(ax / 0.031) ** 2.6)
    d = d + 0.0052 * m * g(z, -0.0745, 0.0105) + 0.0060 * np.exp(-(ax / 0.024) ** 2.6) * g(z, -0.0915, 0.0062)
    d = d - 0.0034 * np.exp(-(ax / MOUTH_W) ** 4) * g(z, MOUTH_Z, 0.0020)
    d = d - 0.0030 * g(ax, 0.0, 0.026) * g(z, -0.1045, 0.0055)
    d = d + 0.0085 * g(ax, 0.0, 0.028) * g(z, -0.1230, 0.0125)
    return d

def surface(t, th):
    x, y, z = outline(t, th)
    front = sst(0.12, 0.62, np.cos(th)) * (np.asarray(t) < 13.2)
    return x, y - sculpt(x, z) * front, z

def rows_and_columns():
    """Where the grid's lines run: close together over the face's features, wide apart under the hair."""
    zs = [0.036, 0.029, 0.021, 0.013, 0.005, -0.003, -0.011, -0.019, -0.0265, -0.0330, -0.0385, -0.0435, -0.0485, -0.0545, -0.0620, -0.0700, -0.0765, -0.0815, -0.0852,
          -0.0882, -0.0915, -0.0970, -0.1035, -0.1110, -0.1200, -0.1300, -0.1385]
    fine = np.linspace(0, len(ROWS) - 1, 4000); fz = curve(fine)[:, 0]
    at = lambda z: float(fine[np.argmin(np.abs(fz[:3400] - z))])
    ts = [0.0, 1.0, 2.0, 3.0] + [at(z) for z in zs] + [12.6, 13.2, 14.0, 15.0, 16.0]
    half = [0.0, 2.4, 4.8, 7.2, 9.6, 12.2, 15.2, 18.6, 22.0, 25.6, 29.4, 33.4, 38.0, 43.0, 49.0, 56.0, 64.0, 74.0, 86.0, 100.0, 116.0, 134.0, 156.0, 180.0]
    return ts, [math.radians(a) for a in [-a for a in half[:0:-1]] + half]

T_MAX = len(ROWS) - 1.0
def u_of(th): return 0.5 + 0.5 * np.sign(th) * (np.abs(th) / math.pi) ** 0.62     # (more of the picture for the face than for the back)
def th_of(u): v = 2 * np.asarray(u) - 1; return np.sign(v) * np.abs(v) ** (1 / 0.62) * math.pi
def v_of(t): return HEAD_V * (1 - np.asarray(t) / T_MAX)

class Head:
    def __init__(self):
        self.ts, self.ths = rows_and_columns()
        self.M = M = len(self.ths) - 1              # (the last column is the first: the seam, at the back)
        self.v, self.f, self.fuv = [], [], []
        for t in self.ts:
            for th in self.ths[:M]:
                self.v.append(Vector([float(q) for q in surface(t, th)]))
        for r in range(len(self.ts) - 1):
            for c in range(M):
                c1 = (c + 1) % M
                self.f.append((r * M + c, (r + 1) * M + c, (r + 1) * M + c1, r * M + c1))
                a, b = float(u_of(self.ths[c])), float(u_of(self.ths[c + 1]))
                top, low = float(v_of(self.ts[r])), float(v_of(self.ts[r + 1]))
                self.fuv.append(((a, top), (a, low), (b, low), (b, top)))
        self.v.append(Vector((0.0, 0.006, 0.124)))
        for c in range(M):
            self.f.append((c, (c + 1) % M, len(self.v) - 1)); self.fuv.append(((0.5, HEAD_V),) * 3)
        self.tree = BVHTree.FromPolygons(self.v, self.f)
        # where on the picture a point of the face is
        self.kd = KDTree(161 * 241); self.kuv = []
        for i, t in enumerate(np.linspace(2.0, 14.0, 241)):
            th = np.linspace(-1.9, 1.9, 161); x, y, z = surface(np.full(161, t), th); u = u_of(th); v = float(v_of(t))
            for k in range(161): self.kd.insert((float(x[k]), 0.0, float(z[k])), len(self.kuv)); self.kuv.append((float(u[k]), v))
        self.kd.balance()
    def uv(self, x, z): return self.kuv[self.kd.find((x, 0.0, z))[1]]
    def on(self, x, z, lift=0.0):
        hit, nm = self.tree.ray_cast(Vector((x, -0.4, z)), Vector((0, 1, 0)))[:2]
        if nm.y > 0: nm = -nm
        return hit + nm * lift
    def side(self, sx, y, z):
        return self.tree.ray_cast(Vector((sx * 0.4, y, z)), Vector((-sx, 0, 0)))[0]

class Part:
    """Vertices, faces turned to look outward, and a uv for each corner."""
    def __init__(self): self.v, self.f, self.fuv, self.uv = [], [], [], []
    def add(self, p, uv): self.v.append(Vector(p)); self.uv.append(uv); return len(self.v) - 1
    def face(self, ix, away=None, out=None):
        ix = list(ix); a, b, c = [self.v[i] for i in ix[:3]]
        n = (b - a).cross(c - a)
        d = out if out is not None else sum((self.v[i] for i in ix), Vector()) / len(ix) - away
        if n.dot(d) < 0: ix.reverse()
        self.f.append(tuple(ix)); self.fuv.append(tuple(self.uv[i] for i in ix))

FRONT = Vector((0, -1, 0))

def eye(H, sx, skin, balls, shapes):
    """An eyeball and its lids. The lids lie on the ball where it stands proud and run out into the face around it."""
    cx = sx * EX
    cy = H.on(cx, EZ).y - 0.0032 + ER                # how far the ball stands out of the socket
    C = Vector((cx, cy, EZ))
    def on_ball(x, z, lift):
        rr = (ER + lift) ** 2 - (x - cx) ** 2 - (z - EZ) ** 2
        return cy - math.sqrt(rr) if rr > 0 else 9.0
    f0, n = len(balls.f), 14
    u0, v0, k0 = EYE_P
    def puv(x, z): return (u0 + k0 * (0.5 + (x - cx) * sx / 0.046), v0 + k0 * (0.5 + (z - EZ) / 0.046))
    rings = []
    for a in (0.20, 0.42, 0.66, 0.92, 1.12):
        r = ER * math.sin(a)
        rings.append([balls.add((cx + r * math.cos(b), cy - ER * math.cos(a), EZ + r * math.sin(b)), puv(cx + r * math.cos(b), EZ + r * math.sin(b)))
                      for b in [2 * math.pi * i / n for i in range(n)]])
    mid = balls.add((cx, cy - ER, EZ), puv(cx, EZ))
    for i in range(n): balls.face((rings[0][i], rings[0][(i + 1) % n], mid), out=FRONT)
    for a, b in zip(rings, rings[1:]):
        for i in range(n): balls.face((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]), out=FRONT)
    # the opening: an almond, its outer corner a hair lower (his lids are heavy there)
    m = 11
    def edge(u, up):
        arch = max(0.0, 1 - abs(u) ** 2.3)
        tilt = -0.0012 * u
        return EZ + tilt + (EUP * arch if up else -ELOW * arch) - (0.0011 * max(0.0, u) * arch if up else 0.0)
    def put(P, x, z, lift, sink, uv):
        y = min(H.on(x, z).y + sink, on_ball(x, z, lift))
        return P.add((x, y, z), uv)
    def move(P, ix, x, z, lift, sink):
        y = min(H.on(x, z).y + sink, on_ball(x, z, lift))
        shapes.setdefault("Blink", []).append((P.v[ix].copy(), Vector((x, y, z))))
    dark = (HAIR_P[0] + 0.01, HAIR_P[1] + 0.006)
    up, low, lash = [], [], []
    for i in range(m):
        u = -1 + 2 * i / (m - 1); x = cx + sx * u * EW
        z1, z0 = edge(u, True), edge(u, False)
        reach = 0.0095 * (0.45 + 0.55 * max(0.0, 1 - u * u))
        col = []
        for k, (dz, lift, sink) in enumerate(((0.0, 0.0008, 0.0006), (0.0004, 0.0019, 0.0003), (0.42 * reach, 0.0019, 0.0002), (0.72 * reach, 0.0010, 0.0004), (reach, -0.0020, 0.0012))):
            ix = put(skin, x, z1 + dz, lift, sink, H.uv(x, z1 + dz)); col.append(ix)
            if k < 4:
                down = (z1 - z0 - 0.0006) * (1.0, 1.0, 0.72, 0.36)[k]
                move(skin, ix, x, z1 + dz - down, max(lift, 0.0014), sink)
        up.append(col)
        low.append([put(skin, x, z0 + dz, lift, sink, H.uv(x, z0 + dz)) for dz, lift, sink in ((0.0, 0.0006, 0.0006), (-0.0005, 0.0014, 0.0003), (-0.0030, 0.0010, 0.0004), (-0.0062, -0.0020, 0.0012))])
        # the lash line, along the upper lid's edge
        x = cx + sx * u * EW * 0.90; th = 0.0001 + 0.0013 * max(0.0, 1 - u * u) ** 0.5
        l_ = []
        for dz, lift in ((0.0008, 0.0021), (-th, 0.0022)):
            ix = put(balls, x, z1 + dz, lift, -0.0010, dark); l_.append(ix)
            move(balls, ix, x, z0 + 0.0006 + dz, 0.0024, -0.0010)
        lash.append(l_)
    for S, P in ((up, skin), (low, skin), (lash, balls)):
        for a, b in zip(S, S[1:]):
            for k in range(len(a) - 1): P.face((a[k], a[k + 1], b[k + 1], b[k]), out=FRONT)

def ear(H, sx, P):
    """An ear: its rim rolled over, a groove inside it, the inner ridge, the hollow, the lobe."""
    n = 14; y0, z0 = 0.012, -0.017
    lean = 0.20
    def outline_(a, k):       # a: 0 the back, 90 the top; the lobe narrower than the top
        s, c = math.sin(a), math.cos(a)
        w = 0.0195 * (1.0 + 0.20 * s) * (1.0 if c > 0 else 0.86)
        yy, zz = w * c * k, 0.0315 * s * k
        return y0 + yy + zz * lean, z0 + zz
    rings = []
    u0, v0, k0 = EAR_P
    for k, lift in ((1.0, -0.004), (1.03, 0.010), (0.97, 0.0150), (0.84, 0.0135), (0.74, 0.0085), (0.60, 0.0112), (0.42, 0.0060), (0.22, 0.0015)):
        ring = []
        for i in range(n):
            a = 2 * math.pi * i / n
            back = 0.5 + 0.5 * math.cos(a)
            lobe = max(0.0, -math.sin(a)) ** 3
            y, z = outline_(a, k)
            ks = lift if lift <= 0 else lift * (0.42 + 0.78 * back)
            if 0.2 < k < 0.9: ks = ks * (1 - lobe) + 0.0080 * lobe           # the lobe is plain
            h = H.side(sx, y, z)
            ring.append(P.add((h.x + sx * ks, y, z), (u0 + k0 * (0.5 + 0.45 * k * math.cos(a)), v0 + k0 * (0.5 + 0.45 * k * math.sin(a)))))
        rings.append(ring)
    h = H.side(sx, y0, z0)
    mid = P.add((h.x + sx * 0.001, y0, z0), (u0 + k0 / 2, v0 + k0 / 2))
    out = Vector((sx, 0, 0)); c = Vector((h.x - sx * 0.01, y0, z0))
    for j, (a, b) in enumerate(zip(rings, rings[1:])):
        for i in range(n): P.face((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]), away=c) if j < 2 else P.face((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]), out=out)
    for i in range(n): P.face((rings[-1][i], rings[-1][(i + 1) % n], mid), out=out)
    y, z = outline_(math.radians(-88), 0.86)
    return Vector((H.side(sx, y, z).x + sx * 0.0075, y, z))        # where his stud goes

# ---- the hair: short at the sides (a fade, painted on the skin), long wavy locks on top combed forward off the crown,
# breaking into loose curls on the forehead
DOME = Vector((0, 0.010, 0.036))
def dome(d):
    """How far the top of the hair is from DOME in a direction."""
    p = 2.35
    k = (abs(d.x) / 0.1075) ** p + (abs(d.y) / (0.1125 if d.y < 0 else 0.1150)) ** p + (abs(d.z) / (0.1090 if d.z > 0 else 0.090)) ** p
    return k ** (-1 / p)
def hair_edge(az):
    """The lowest the locks come (degrees up from DOME), round the head: over the forehead, down the temples to the
    tops of the ears, over them and round the back."""
    return float(np.interp(abs(az), [0, 30, 46, 60, 74, 92, 112, 145, 180], [22, 21, 17, 4, -9, -7, -4, -10, -13]))
def ray(az, el):
    a, e = math.radians(az), math.radians(el)
    return Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
def angles(d):
    d = d.normalized(); return math.degrees(math.atan2(d.x, -d.y)), math.degrees(math.asin(max(-1, min(1, d.z))))

def hair(H, P):
    rnd = random.Random(21)
    u0, v0, uw, vh = HAIR_P
    def on(d, lift=0.0):
        """On the hair in a direction: close to the skin at its edge, full higher up."""
        d = d.normalized(); az, el = angles(d)
        hit = H.tree.ray_cast(DOME + d * 0.4, -d)[0]
        skin = (hit - DOME).length if hit else dome(d)
        k = min(1.0, max(0.0, (el - hair_edge(az)) / (15 if abs(az) < 50 else 32))); k = k * k * (3 - 2 * k)
        return DOME + d * (skin + 0.0015 + (max(dome(d), skin + 0.006) - skin - 0.0015) * k + lift)
    # the mass under the locks, dark
    n = 32; azs = [-180 + 360 * i / n for i in range(n)]; rings = []
    for f, lift in ((1.03, -0.006), (0.96, -0.0025), (0.80, -0.0035), (0.58, -0.0035), (0.36, -0.0035), (0.16, -0.0035)):
        rings.append([P.add(on(ray(az, hair_edge(az) + (90 - hair_edge(az)) * (1 - f)), lift), (u0 + 0.02, v0 + vh * 0.12)) for az in azs])
    top = P.add(on(Vector((0, 0, 1)), -0.0035), (u0 + 0.02, v0 + vh * 0.12))
    for a, b in zip(rings, rings[1:]):
        for i in range(n): P.face((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]), away=DOME)
    for i in range(n): P.face((rings[-1][i], rings[-1][(i + 1) % n], top), away=DOME)
    def lock(dirs, w, lifts, closed=False, tone=None):
        """A lock through directions on the head: a ridge down its middle, its edges sunk among the others, to a point."""
        m = len(dirs) - 1; path = [on(d, l) for d, l in zip(dirs, lifts)]
        shade = rnd.uniform(0.05, 0.95) if tone is None else tone; rows = []
        for k, q in enumerate(path):
            t = (path[min(k + 1, m)] - path[max(k - 1, 0)]).normalized()
            nr = q - DOME; nr = (nr - t * nr.dot(t)).normalized(); sd = t.cross(nr); u = k / m
            wk = w * (0.45 + 0.55 * math.sin(math.pi * min(1.0, 0.18 + u * 0.62))) * (1 - 0.93 * max(0.0, (u - 0.62) / 0.38) ** 1.6)
            row = []
            for a_, h_, v_ in ((-1.0, -0.55, 0.10), (-0.42, 0.42, 0.62), (0.38, 0.50, 0.92), (1.0, -0.55, 0.14)) + (((0.0, -0.75, 0.05),) if closed else ()):
                row.append(P.add(q + sd * wk * a_ + nr * wk * h_, (u0 + uw * (0.05 + 0.90 * shade) + 0.012 * a_, v0 + vh * min(0.97, max(0.03, v_ * (0.80 + 0.25 * u))))))
            rows.append(row)
        for k, (a, b) in enumerate(zip(rows, rows[1:])):
            c = (path[k] + path[k + 1]) / 2; nr = c - DOME; j = len(a)
            for i in range(j if closed else 3):
                i1 = (i + 1) % j
                if closed: P.face((a[i], a[i1], b[i1], b[i]), away=c - nr.normalized() * w * 0.15)
                else: P.face((a[i], a[i1], b[i1], b[i]), out=nr)
    # which way it is combed at a place: out from the crown (a little back of the top), bent forward over the top
    crown = Vector((0.12, 0.42, 0.90)).normalized()
    def flow(d):
        az, el = angles(d); t = d - crown
        t = t - d * t.dot(d); t = t.normalized() if t.length > 1e-4 else Vector((0, -1, 0))
        swirl = d.cross(t)
        t = t + swirl * 0.45 + Vector((0.55, -1, 0)) * 0.60 * max(0.0, d.z)
        t = t - d * t.dot(d); return t.normalized()
    N = 178; gold = math.pi * (3 - math.sqrt(5)); roots = []
    for i in range(N):
        z = 1 - (i + 0.5) / N * 1.30; r = math.sqrt(max(0.0, 1 - z * z)); a = i * gold
        roots.append(Vector((r * math.cos(a), r * math.sin(a), z)))
    for d in roots:
        az, el = angles(d); room = el - hair_edge(az)
        if room < 5: continue
        near = min(1.0, room / 30); length = rnd.uniform(0.34, 0.50) * (0.45 + 0.55 * near)
        amp, beat, ph = rnd.uniform(0.070, 0.125) * (0.35 + 0.65 * near), rnd.uniform(5.0, 7.5), rnd.uniform(0, 6.28)
        dirs, lifts, q, m = [], [], d.copy(), 6
        for k in range(m + 1):
            u = k / m; t = flow(q); sd = q.cross(t)
            dirs.append((q + sd * amp * math.sin(ph + beat * u) * (0.35 + 0.65 * u)).normalized())
            lifts.append((-0.003 + rnd.uniform(0.0035, 0.0065) * math.sin(math.pi * min(1.0, 0.1 + u * 0.75))) * (0.3 + 0.7 * near))
            step = (q + t * length / m).normalized(); a2, e2 = angles(step)
            if e2 > hair_edge(a2) + 1.0: q = step
            else: q = (q + sd * length / m * 0.7).normalized()          # (at the edge it turns along it)
        lock(dirs, rnd.uniform(0.0092, 0.0128) * (0.55 + 0.45 * near), lifts)
    # the fringe: loose curls over the hairline, uneven, longer toward his left: each comes down and hooks round
    # (each: where it leaves the hair, how low its loop hangs, how big the loop, how far round, which way)
    for az, low, R, hook, sg in ((-47, 13, 4.2, 0.9, 1), (-37, 16, 5.0, 1.0, 1), (-24, 17, 4.6, 0.8, -1), (-19, 12, 5.6, 1.35, 1), (-7, 15, 4.4, 0.85, 1), (3, 9, 6.6, 1.15, -1), (5, 13, 4.8, 0.9, 1),
                                 (15, 6, 6.6, 1.45, 1), (24, 11, 4.6, 0.9, -1), (31, 5.0, 6.0, 1.05, -1), (36, 9.0, 5.0, 1.3, 1), (48, 5, 4.6, 1.0, 1), (56, 2, 3.4, 0.9, 1)):
        dirs, lifts, m = [], [], 10; top_ = low + 2 * R + 9
        for k in range(m + 1):
            u = k / m
            if u < 0.30: a_, e_ = az - sg * R * 0.5 * math.sin(u / 0.30 * math.pi), top_ + (low + R - top_) * u / 0.30
            else:
                b = (u - 0.30) / 0.70 * math.pi * hook; r_ = R * (1 - 0.25 * (u - 0.30) / 0.70); a_, e_ = az + sg * (R - r_ * math.cos(b)), low + R - r_ * math.sin(b)
            d = ray(a_, e_); hit = H.tree.ray_cast(DOME + d * 0.4, -d)[0]; stand = (hit - DOME).length
            out = (on(d) - DOME).length                          # off the hair it lies on the forehead, a little proud of it
            dirs.append(d); lifts.append(max(0.0030 if u < 0.30 else 0.0045 + 0.0030 * u, stand + 0.0030 + 0.0030 * u - out))
        lock(dirs, rnd.uniform(0.0056, 0.0070), lifts, closed=True)

def brows(H, P, shapes):
    """Thick, straight and low, thinning at the outer end; they lift in the game's Brows shape."""
    dark = (HAIR_P[0] + 0.05, HAIR_P[1] + HAIR_P[3] * 0.16)
    for sx in (1, -1):
        path = BROW
        cols = []
        for i, (x, z, h) in enumerate(path):
            x1, z1 = path[min(i + 1, 5)][:2]; x0, z0 = path[max(i - 1, 0)][:2]; ln = math.hypot(x1 - x0, z1 - z0)
            nx, nz = -(z1 - z0) / ln, (x1 - x0) / ln; col = []
            for k, l in ((-0.78, -0.0008), (-0.45, 0.0009), (0.1, 0.0016), (0.5, 0.0009), (0.78, -0.0008)):
                px, pz = sx * (x + nx * h * k), z + nz * h * k
                ix = P.add(H.on(px, pz, l * (0.5 if i in (0, 5) else 1)), (dark[0] + 0.01 * i, dark[1] + 0.012 * max(l, 0) / 0.0024)); col.append(ix)
                shapes.setdefault("Brows", []).append((P.v[ix].copy(), H.on(px, pz + 0.0075 - 0.0008 * i, l)))
            cols.append(col)
        for a, b in zip(cols, cols[1:]):
            for k in range(4): P.face((a[k], a[k + 1], b[k + 1], b[k]), out=FRONT)

def paint(skin, n=1024):
    """The picture (n x n, linear colours, the first row the bottom). skin: the swatch his hands are painted in."""
    rng = np.random.default_rng(7)
    def noise(w, h, cx, cy):      # soft noise, cells of cx by cy pixels
        a = rng.random((h // cy + 3, w // cx + 3)); y, x = np.mgrid[0:h, 0:w]; fx, fy = x / cx, y / cy
        i, j = fx.astype(int), fy.astype(int); fx, fy = fx - i, fy - j; fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        return (a[j, i] * (1 - fx) + a[j, i + 1] * fx) * (1 - fy) + (a[j + 1, i] * (1 - fx) + a[j + 1, i + 1] * fx) * fy
    hh = int(n * HEAD_V)
    uu, vv = np.meshgrid((np.arange(n) + 0.5) / n, (np.arange(hh) + 0.5) / n)
    th = th_of(uu); t = T_MAX * (1 - vv / HEAD_V)
    x, y, z = surface(t, th); ax = np.abs(x); f = sst(0.05, 0.45, np.cos(th))       # f: how much of the front this is
    skin = np.array(skin, float)
    col = np.empty((hh, n, 3)); col[:] = skin
    def mix(to, k): k = np.clip(k, 0, 1)[..., None]; col[:] = col + (np.array(to) - col) * k
    deep, pink, lit = skin * (0.60, 0.46, 0.42), skin * (1.00, 0.68, 0.62), np.minimum(skin * (1.14, 1.18, 1.18), 0.95)
    G = lambda cx, cz, rx, rz: g(ax, cx, rx) * g(z, cz, rz) * f
    # light and shade on the big planes
    mix(lit, 0.38 * G(0.0, 0.055, 0.060, 0.022)); mix(lit, 0.40 * G(0.0, -0.004, 0.0060, 0.026)); mix(lit, 0.42 * G(0.0, -0.032, 0.0080, 0.0070))
    mix(lit, 0.26 * G(0.058, -0.022, 0.018, 0.012)); mix(lit, 0.20 * G(0.0, -0.124, 0.018, 0.010))
    mix(deep, 0.30 * sst(0.080, 0.112, ax) * f * sst(-0.13, -0.05, z))
    mix(deep, 0.90 * sst(11.4, 12.9, t) * (0.45 + 0.55 * sst(-0.5, 0.8, np.cos(th))))
    # his colour: red over the cheeks, the nose and the ears' side
    mix(pink, 0.62 * G(0.064, -0.036, 0.040, 0.034)); mix(pink, 0.70 * G(0.0, -0.032, 0.020, 0.012)); mix(pink, 0.35 * G(0.0, -0.122, 0.026, 0.014))
    # the eyes: the sockets, the crease over the lids, tired underneath
    mix(deep, 0.55 * G(0.030, 0.012, 0.014, 0.012)); mix(deep, 0.36 * G(EX, 0.0190, 0.026, 0.0052)); mix(deep, 0.46 * G(EX - 0.004, -0.0125, 0.021, 0.0050))
    crease = EZ + 0.0126 - 9.0 * (ax - EX) ** 2
    mix(deep * 0.75, 0.62 * np.exp(-((z - crease) / 0.0013) ** 2) * g(ax, EX, 0.019) * f)
    # the nose: its sides, the wings, the nostrils, the shadow beneath
    mix(deep, 0.46 * G(0.0160, -0.014, 0.0055, 0.024)); mix(deep, 0.55 * G(0.0255, -0.0395, 0.0040, 0.0085))
    mix(deep * (0.45, 0.34, 0.34), 0.92 * G(0.0092, -0.0475, 0.0046, 0.0022)); mix(deep, 0.60 * G(0.0, -0.0508, 0.0170, 0.0040))
    fold = 0.0275 + 0.52 * np.clip(-0.043 - z, 0, 0.05)
    mix(deep, 0.34 * np.exp(-((ax - fold) / 0.0036) ** 2) * sst(-0.082, -0.066, z) * sst(-0.040, -0.050, z) * f)
    # the lips
    q = ax / MOUTH_W; line = MOUTH_Z + 0.0034 * q ** 2 - 0.0012 * q ** 6
    inside = np.clip(1 - q ** 2.4, 0, 1)
    lip = skin * (0.80, 0.46, 0.47)
    up = line + 0.0062 * inside ** 0.7 - 0.0012 * g(ax, 0.0, 0.0035)
    dn = line - 0.0098 * np.clip(1 - (ax / 0.030) ** 2.2, 0, 1) ** 0.7
    mix(lip * 0.86, 0.85 * sst(0.0, 0.0012, up - z) * sst(-0.0004, 0.0004, z - line) * (inside > 0) * f)
    mix(lip * 1.10, 0.85 * sst(0.0, 0.0018, z - dn) * sst(-0.0004, 0.0004, line - z) * (inside > 0) * f)
    mix(lit, 0.26 * G(0.0, -0.0918, 0.014, 0.0022))
    mix((0.10, 0.035, 0.030), 0.88 * np.exp(-((z - line) / 0.00115) ** 2) * np.clip(1 - (q / 1.05) ** 8, 0, 1) * f)
    mix(deep, 0.30 * np.exp(-((ax - (0.040 + 0.9 * np.clip(-0.098 - z, 0, 0.03))) / 0.012) ** 2) * g(z, -0.112, 0.012) * f)
    mix(deep, 0.45 * G(MOUTH_W + 0.001, MOUTH_Z - 0.001, 0.0045, 0.0045)); mix(deep, 0.42 * G(0.0, -0.1035, 0.018, 0.0036))
    # hair on skin, in fine strokes: grain across the face is one or two pixels wide
    fine, streak, blot = noise(n, hh, 2, 2), noise(n, hh, 2, 9), noise(n, hh, 40, 40)
    brown = (0.085, 0.045, 0.028)
    # the brows' own hairs, past the edge of the ridge
    bx = np.array(BROW); bz, bh = np.interp(ax, bx[:, 0], bx[:, 1]), np.interp(ax, bx[:, 0], bx[:, 2])
    mix(brown, 0.93 * np.exp(-(np.abs(z - bz) / (bh * 0.98)) ** 3.2) * sst(0.0110, 0.0165, ax) * sst(0.0765, 0.0700, ax) * (0.55 + 0.65 * streak) * f)
    # the moustache: short, soft, over the whole lip, thinner under the nose and at the ends (never past the mouth)
    mz = -0.0665 - 0.0125 * (ax / 0.043) ** 2; mh = 0.0088 - 0.0044 * (ax / 0.043) ** 2
    mo = np.exp(-(np.abs(z - mz) / np.maximum(mh, 1e-4)) ** 3.0) * sst(0.0465, 0.0300, ax) * (1 - 0.22 * g(ax, 0.0, 0.0035))
    mix((0.080, 0.036, 0.020), 0.93 * mo * (0.74 + 0.42 * streak) * f)
    # the shaved beard: barely a shadow on the chin and the jaw
    bd = np.maximum(G(0.0, -0.122, 0.034, 0.020), 0.8 * sst(-0.060, -0.095, z) * sst(0.045, 0.075, ax) * sst(12.8, 11.6, t))
    mix((0.30, 0.19, 0.15), 0.26 * bd * (0.4 + 0.9 * fine))
    # the fade: nothing by the ears and the nape, short dark hair by the time the curls start
    back = 1 - sst(-0.55, 0.15, np.cos(th))
    start, full = -0.022 - 0.044 * back, 0.022 - 0.030 * back
    fd = sst(0, 1, (z - start) / (full - start)) * sst(0.42, 0.20, np.cos(th))
    fd = np.maximum(fd, sst(0.066, 0.078, z + 0.004 * (blot - 0.5)) )
    mix(brown, np.clip(fd * (0.78 + 0.36 * fine), 0, 0.97))
    out = np.empty((n, n, 3)); out[:] = np.array(brown) * 0.5; out[:hh] = col
    # ---- the patches
    def patch(p, sz=None):
        u0, v0, w = p[:3]; h = p[3] if len(p) > 3 else w
        a, b, c, d = int((u0 - 0.004) * n), int((u0 + w + 0.004) * n), int((v0 - 0.004) * n), int((v0 + h + 0.004) * n)
        U, V_ = np.meshgrid(((np.arange(a, b) + 0.5) / n - u0) / w, ((np.arange(c, d) + 0.5) / n - v0) / h)
        return (slice(c, d), slice(a, b)), U, V_
    # an eye: grey-blue with a dark ring, the lid's shadow over its top, one catchlight
    s, U, V_ = patch(EYE_P); X, Z = (U - 0.5) * 0.046, (V_ - 0.5) * 0.046; r = np.hypot(X, Z - 0.0004)
    e = np.empty(U.shape + (3,)); e[:] = (0.62, 0.575, 0.54)
    def em(to, k): k = np.clip(k, 0, 1)[..., None]; e[:] = e + (np.array(to) - e) * k
    em((0.62, 0.36, 0.31), 0.45 * sst(0.012, 0.020, np.abs(X)))
    a_ = np.arctan2(Z, X); IR = 0.0094
    em((0.125, 0.150, 0.155), sst(IR + 0.0004, IR - 0.0004, r)); em((0.235, 0.265, 0.250), 0.75 * sst(IR * 0.86, IR * 0.55, r) * (0.65 + 0.35 * np.sin(a_ * 19 + 2 * np.sin(a_ * 5))))
    em((0.035, 0.045, 0.055), 0.85 * np.exp(-((r - IR * 0.96) / 0.0009) ** 2)); em((0.006, 0.006, 0.007), sst(0.0040, 0.0034, r))
    em((0.10, 0.07, 0.07), 0.55 * sst(0.0010, 0.0082, Z)); em((0.95, 0.95, 0.95), sst(0.0016, 0.0010, np.hypot(X - 0.0030, Z - 0.0036)))
    out[s] = e
    # an ear: his skin, pinker, the groove and the hollow dark
    s, U, V_ = patch(EAR_P); X, Z = (U - 0.5) / 0.45, (V_ - 0.5) / 0.45; r = np.hypot(X, Z)
    e = np.empty(U.shape + (3,)); e[:] = skin * (1.0, 0.80, 0.76)
    em(deep, 0.65 * np.exp(-((r - 0.74) / 0.075) ** 2) * sst(-0.75, -0.35, Z)); em(deep * 0.62, 0.90 * sst(0.44, 0.16, r)); em(lit, 0.20 * np.exp(-((r - 0.96) / 0.06) ** 2))
    out[s] = e
    # the hair: brown, darker in the depths, lighter where a lock turns to the light, in strands; across it, locks of different browns
    s, U, V_ = patch(HAIR_P)
    lock = noise(U.shape[1], U.shape[0], 34, 400); strand = noise(U.shape[1], U.shape[0], 3, 60)
    k = np.clip(V_, 0, 1) ** 1.25
    e = np.array((0.010, 0.0055, 0.0036)) * (1 - k)[..., None] + np.array((0.092, 0.050, 0.031)) * k[..., None]
    e = e * (0.72 + 0.56 * lock)[..., None] * (0.80 + 0.40 * strand)[..., None]
    out[s] = e
    return out

# ---- what was asked for in the character studio (Tools/CharacterStudio): its sliders, -1 to 1, built in here. The sums
# are studio.js's reshape(), in its own axes (metres from between the eyes: a to the side, b up, c to the front; its head
# leans a little back), so the model comes out as it looked on the page. Rounds add up: put the new numbers on these.
ASKED = dict(faceW=-0.30, jawW=0.25, cheek=0.20, chin=0.10, browH=-0.10, browS=0.05, noseS=-0.10, tacheS=-0.20, tacheH=0.10,
             mouthW=-0.05, mouthF=0.10, mouthH=0.30, smile=0.30, earO=0.05, hairH=0.05)
# Where a head stands on the page: its head units to metres, how far it leans, and the point between the eyes (up, front).
SCALE, LEAN, EYES = 1.13, math.radians(11.8), (0.0148, -0.0890)
WIDE, NOSE, TACHE, MOUTH, CHIN = 0.112, -0.050, -0.084, -0.104, -0.148
def asked(p, part):
    """Where a point of the finished head goes. part: Head, Lids, Eyes, Ears, HairCurls or BrowHair."""
    v = lambda k: ASKED.get(k, 0.0)
    cs, sn = math.cos(LEAN), math.sin(LEAN); up, fr = p[2] * SCALE, -p[1] * SCALE
    a0 = p[0] * SCALE; b0 = cs * up - sn * fr + EYES[0]; c0 = sn * up + cs * fr + EYES[1]
    a, b, c = a0, b0, c0; k = WIDE / 0.078; s = -1 if a < 0 else 1; ax = abs(a0); e = EX * SCALE
    st = lambda lo, hi, x: (lambda t: t * t * (3 - 2 * t))(min(1.0, max(0.0, (x - lo) / (hi - lo))))
    ball = lambda x, y, z, r: math.exp(-(x * x + y * y + z * z) / (r * r))
    hair = part == "HairCurls"; low = st(CHIN - 0.05, CHIN, b0)
    # the neck keeps its shape; the jaw runs into it without a step
    keep = 1.0 if part != "Head" else 1 - (1 - st(CHIN + 0.02, CHIN + 0.08, b0)) * (1 - st(-0.10 * k, -0.02 * k, c0))
    a *= 1 + v("faceW") * 0.24 * low * keep
    if not hair: a *= 1 + v("jawW") * 0.34 * low * keep * (1 - st(MOUTH, 0.0, b0))
    ck = ball(ax - 0.62 * WIDE, b0 + 0.045 * k, (c0 + 0.03 * k) * 0.7, 0.04 * k) * v("cheek") * 0.022 * k
    a += s * ck; c += ck * 0.6
    if b0 < 0 and not hair: b += b0 * 0.32 * v("faceL") * low
    c += ball(a0 * 0.8, b0 - CHIN - 0.012, 0, 0.03 * k) * st(-0.09 * k, 0.0, c0) * v("chin") * 0.026
    if not hair:
        on = lambda x, y, r: ball(a0 - x, b0 - y, 0.2 if c0 < -0.045 * k else 0.0, r); face = c0 > -0.05 * k
        eg = on(s * e, 0, 0.027); es = v("eyeS") * 0.55 * eg
        a += (a0 - s * e) * es + s * v("eyeGap") * 0.014 * eg; b += b0 * es + v("eyeH") * 0.016 * eg
        if face and ax < 0.8 * WIDE:
            bg = math.exp(-((b0 - 0.026) / 0.016) ** 2); b += v("browH") * 0.014 * bg + (b0 - 0.026) * v("browS") * 0.6 * bg
        ny = NOSE + 0.006; ng = on(0, ny, 0.026 * k); ns = v("noseS") * 0.5 * ng
        a += a0 * (ns + v("noseW") * 0.6 * ng); b += (b0 - ny) * ns + v("noseH") * 0.014 * ng
        c += max(0.0, c0 + 0.012) * ns + v("noseO") * 0.024 * ng
        if face:
            side = math.exp(-(a0 / (0.045 * k)) ** 2)
            tg = side * math.exp(-((b0 - TACHE) / (0.011 * k)) ** 2)
            a += a0 * v("tacheS") * 0.4 * tg; b += (b0 - TACHE) * v("tacheS") * 0.7 * tg + v("tacheH") * 0.01 * tg
            mg = side * math.exp(-((b0 - MOUTH) / (0.014 * k)) ** 2)
            a += a0 * v("mouthW") * 0.5 * mg
            b += (b0 - MOUTH) * v("mouthF") * 0.7 * mg + v("mouthH") * 0.012 * mg + v("smile") * 34 * a0 * a0 / k * mg * math.exp(-ax / 0.06)
    if part == "Ears": a += s * v("earO") * 0.009
    if hair and b0 > 0.03: b += (b0 - 0.03) * v("hairH") * (0.16 if v("hairH") < 0 else 0.6)
    b -= EYES[0]; c -= EYES[1]
    return Vector((a / SCALE, -(cs * c - sn * b) / SCALE, (cs * b + sn * c) / SCALE))

def variant(name):
    """This module again, to make somebody else's head from: a fresh copy whose numbers and functions can be replaced
    (K = valhead.variant("paul"); K.ROWS = [...]; K.sculpt = my_sculpt) without touching Val's. The rest works from them."""
    import importlib.util
    m = importlib.util.module_from_spec(importlib.util.spec_from_file_location("valhead_" + name, __file__))
    m.__spec__.loader.exec_module(m); m.ASKED = {}; return m

def build():
    """Everything, in head units: {name: Part or Head}, the shapes, and where the studs go."""
    H = Head(); shapes = {}
    lids, eyes, ears, curls, brow = Part(), Part(), Part(), Part(), Part()
    for sx in (1, -1): eye(H, sx, lids, eyes, shapes)
    studs = [ear(H, sx, ears) for sx in (1, -1)]
    hair(H, curls); brows(H, brow, shapes)
    return finish({"Head": H, "Lids": lids, "Eyes": eyes, "Ears": ears, "HairCurls": curls, "BrowHair": brow}, shapes, studs)

def finish(parts, shapes, studs=()):
    """What was asked for, on every part; what is made over the head afterwards finds it as it is now."""
    if not ASKED: return parts, shapes, list(studs)
    for name, P in parts.items(): P.v = [asked(p, name) for p in P.v]
    H = parts["Head"]; H.tree = BVHTree.FromPolygons(H.v, H.f)
    shapes = {n: [(asked(p, "Lids"), asked(q, "Lids")) for p, q in m] for n, m in shapes.items()}
    return parts, shapes, [asked(p, "Ears") for p in studs]
