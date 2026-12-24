# Paul's head, sculpted after his photos (References/Characters/Paul, never committed). MakeHero.py builds it into
# Paul.fbx and PaulB.fbx. It starts from Val's (valhead.py: how a head is put together is written there) and changes
# what is his: a longer face on a broad, square jaw, a straight nose with a round tip, heavy-lidded brown eyes set
# close under thick, level brows, a short, patchy moustache that runs down past the corners of his mouth as stubble, the tuft under his lip and
# the stubble along his jaw, and dark brown hair swept back off his forehead and left long at the nape, where it shows
# under his beanie.
#
# Read off the portraits, with the eyes 0.083 apart: the mouth 0.093 below them, the chin 0.150, the face 0.19 across.

import math, random
import numpy as np
from mathutils import Vector
import valhead

K = valhead.variant("paul")
sst, g = K.sst, K.g
FACE = None                                   # the head as built: MakeHero lays his neck warmer on it

EX, EZ = 0.0415, 0.0060
K.EX, K.EZ, K.ER = EX, EZ, 0.0222
K.EW, K.EUP, K.ELOW = 0.0240, 0.0055, 0.0065
MOUTH_Z, MOUTH_W = -0.0870, 0.0350
K.MOUTH_Z, K.MOUTH_W = MOUTH_Z, MOUTH_W
K.BROW = [(0.0120, 0.0252, 0.0044), (0.0215, 0.0266, 0.0070), (0.0330, 0.0284, 0.0074), (0.0460, 0.0296, 0.0062), (0.0600, 0.0282, 0.0044), (0.0730, 0.0232, 0.0018)]

K.ROWS = [
    (0.1200, 0.1200, 0.1200, 0.0330, 0.0360, 0.0400), (0.1060, 0.1060, 0.1060, 0.0630, 0.0650, 0.0750),
    (0.0840, 0.0840, 0.0840, 0.0825, 0.0850, 0.0970), (0.0600, 0.0600, 0.0600, 0.0920, 0.0955, 0.1070),
    (0.0360, 0.0360, 0.0340, 0.0975, 0.0995, 0.1110), (0.0120, 0.0120, 0.0060, 0.0992, 0.0985, 0.1100),
    (-0.0140, -0.0140, -0.0220, 0.0996, 0.0995, 0.1040), (-0.0400, -0.0400, -0.0500, 0.0993, 0.1010, 0.0945),
    (-0.0670, -0.0650, -0.0760, 0.0966, 0.1020, 0.0850), (-0.0920, -0.0870, -0.0980, 0.0914, 0.1012, 0.0780),
    (-0.1160, -0.1070, -0.1140, 0.0830, 0.0990, 0.0740), (-0.1360, -0.1230, -0.1270, 0.0705, 0.0910, 0.0720),
    (-0.1490, -0.1360, -0.1380, 0.0625, 0.0730, 0.0720), (-0.1550, -0.1470, -0.1490, 0.0625, 0.0580, 0.0730),
    (-0.1640, -0.1590, -0.1600, 0.0640, 0.0520, 0.0750), (-0.1800, -0.1770, -0.1760, 0.0670, 0.0525, 0.0790),
    (-0.2020, -0.2020, -0.2020, 0.0730, 0.0590, 0.0850)]

def sculpt(x, z):
    ax = np.abs(x)
    d = 0.0050 * g(ax, 0.036, 0.032) * g(z, 0.031, 0.011)                    # the brow, level and strong
    d = d - 0.0090 * g(ax, EX - 0.004, 0.0215) * g(z, EZ + 0.001, 0.0150)     # the sockets
    d = d - 0.0022 * g(ax, 0.0, 0.015) * g(z, 0.020, 0.009)                   # the root of the nose
    # the nose: straight from the brow, long, to a round tip
    k = sst(0.028, -0.036, z)
    tall = 0.0240 * k ** 1.05 * sst(-0.0545, -0.0430, z)
    d = d + tall * np.exp(-(ax / (0.0100 + 0.0084 * k)) ** 2.3)
    d = d + 0.0036 * g(ax, 0.0, 0.0145) * g(z, -0.0370, 0.0100)               # the ball of the tip
    d = d + 0.0118 * g(ax, 0.0200, 0.0076) * g(z, -0.0425, 0.0080)            # the wings
    d = d - 0.0020 * g(ax, 0.0315, 0.0050) * g(z, -0.0435, 0.010)
    # the cheeks: broad, flatter than Val's, then the corner of the jaw
    d = d + 0.0036 * g(ax, 0.054, 0.024) * g(z, -0.030, 0.022)
    d = d + 0.0010 * g(ax, 0.056, 0.024) * g(z, -0.090, 0.024)
    d = d - 0.0012 * g(ax, 0.040 + 0.25 * np.clip(-0.058 - z, 0, 0.03), 0.0045) * g(z, -0.068, 0.014)
    # the mouth: the lip under the moustache, a full lower lip, the dip and a square chin
    m = np.exp(-(ax / 0.032) ** 2.6)
    z = z - smile(x)
    d = d + 0.0034 * m * g(z, -0.0750, 0.0110) + 0.0080 * np.exp(-(ax / 0.0245) ** 2.6) * g(z, -0.0948, 0.0070)
    d = d - 0.0034 * np.exp(-(ax / MOUTH_W) ** 4) * g(z, MOUTH_Z, 0.0020)
    d = d - 0.0036 * g(ax, 0.0, 0.024) * g(z, -0.1085, 0.0055)
    d = d + 0.0080 * np.exp(-(ax / 0.030) ** 2.8) * g(z, -0.1285, 0.0130)
    return d
K.sculpt = sculpt

def rows_and_columns():
    zs = [0.038, 0.031, 0.023, 0.015, 0.007, -0.001, -0.009, -0.018, -0.0265, -0.0340, -0.0405, -0.0460, -0.0515, -0.0575, -0.0645, -0.0720, -0.0785, -0.0835, -0.0872,
          -0.0905, -0.0945, -0.1000, -0.1065, -0.1145, -0.1240, -0.1340, -0.1430]
    fine = np.linspace(0, len(K.ROWS) - 1, 4000); fz = K.curve(fine)[:, 0]
    at = lambda z: float(fine[np.argmin(np.abs(fz[:3400] - z))])
    ts = [0.0, 1.0, 2.0, 3.0] + [at(z) for z in zs] + [12.6, 13.2, 14.0, 15.0, 16.0]
    half = [0.0, 2.4, 4.8, 7.2, 9.6, 12.2, 15.2, 18.6, 22.0, 25.6, 29.4, 33.4, 38.0, 43.0, 49.0, 56.0, 64.0, 74.0, 86.0, 100.0, 116.0, 134.0, 156.0, 180.0]
    return ts, [math.radians(a) for a in [-a for a in half[:0:-1]] + half]
K.rows_and_columns = rows_and_columns

val_ear = K.ear
def ear(H, sx, P):
    """Val's ear, a little lower on the head."""
    class Down:
        side = staticmethod(lambda s, y, z: H.side(s, y, z - 0.009) + Vector((0, 0, 0.009)))
    n = len(P.v); at = val_ear(Down, sx, P)
    for i in range(n, len(P.v)): P.v[i] = P.v[i] - Vector((0, 0, 0.009))
    return at - Vector((0, 0, 0.009))
K.ear = ear

val_brows = K.brows
def brows(H, P, shapes):
    """Val's raised brows, but slimmer and brown: the painted strokes run out past them all round."""
    was = K.BROW; K.BROW = [(x, z, h * k) for (x, z, h), k in zip(was, (0.55, 0.80, 0.84, 0.78, 0.62, 0.45))]
    val_brows(H, P, shapes); K.BROW = was
    P.fuv = [tuple((u, K.HAIR_P[1] + K.HAIR_P[3] * 0.90) for u, v in f) for f in P.fuv]
K.brows = brows

val_eye = K.eye
def eye(H, sx, skin, balls, shapes):
    """Val's eye; closed, its lids lie on the face all along, also where the socket climbs to the nose."""
    n = len(shapes.get("Blink", [])); val_eye(H, sx, skin, balls, shapes); b = shapes["Blink"]
    for i in range(n, len(b)):
        p, q = b[i]; b[i] = (p, Vector((q.x, min(q.y, H.on(q.x, q.z).y - 0.0005), q.z)))
K.eye = eye

def smile(x):
    """The trace of a half smile: how much higher the mouth is towards its corner on his left."""
    return 0.0030 * sst(0.010, 0.036, x)

# ---- the hair: swept back off the forehead and over the crown, close at the sides, long at the back, where it comes
# down behind the ears to the nape. It all lies inside his beanie (and the summit kit's helmet).
DOME = Vector((0, 0.010, 0.036))
def dome(d):
    p = 2.3
    k = (abs(d.x) / 0.1000) ** p + (abs(d.y) / (0.1090 if d.y < 0 else 0.1115)) ** p + (abs(d.z) / (0.1050 if d.z > 0 else 0.140)) ** p
    return k ** (-1 / p)
def hair_edge(az):
    return float(np.interp(abs(az), [0, 24, 42, 56, 68, 80, 96, 106, 113, 120, 135, 180], [27, 26, 19, 14, 4, 0, 4, 0, -14, -34, -42, -45]))

def inside(p):
    """Hair under the beanie stays under it, however the lock lies."""
    x, y = p.x, p.y - 0.012; ry = HAT["ryf"] if y < 0 else HAT["ryb"]; k = math.hypot(x / HAT["rx"], y / ry)
    fz, sz, bz = HAT["edge"]; c = abs(y) / max(1e-6, math.hypot(x, y)); edge = sz + ((fz if y < 0 else bz) - sz) * c ** 1.15
    lim = 0.915 + 0.2 * (1 - float(sst(edge - 0.022, edge + 0.002, p.z)))
    return p if k <= lim else Vector((x * lim / k, y * lim / k + 0.012, p.z))

def hair(H, P):
    rnd = random.Random(4)
    u0, v0, uw, vh = K.HAIR_P
    ray, angles = K.ray, K.angles
    def on(d, lift=0.0):
        d = d.normalized(); az, el = angles(d)
        hit = H.tree.ray_cast(DOME + d * 0.4, -d)[0]
        skin = (hit - DOME).length if hit else dome(d)
        k = min(1.0, max(0.0, (el - hair_edge(az)) / (14 if abs(az) < 60 else 26))); k = k * k * (3 - 2 * k)
        return DOME + d * (skin + 0.0014 + (max(min(dome(d), skin + 0.026), skin + 0.005) - skin - 0.0014) * k + lift)
    n = 28; azs = [-180 + 360 * i / n for i in range(n)]; rings = []
    for f, lift in ((1.03, -0.006), (0.96, -0.0020), (0.80, -0.0030), (0.58, -0.0030), (0.34, -0.0030), (0.14, -0.0030)):
        rings.append([P.add(on(ray(az, hair_edge(az) + (90 - hair_edge(az)) * (1 - f)), lift), (u0 + 0.02, v0 + vh * 0.14)) for az in azs])
    top = P.add(on(Vector((0, 0, 1)), -0.0030), (u0 + 0.02, v0 + vh * 0.14))
    for a, b in zip(rings, rings[1:]):
        for i in range(n): P.face((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]), away=DOME)
    for i in range(n): P.face((rings[-1][i], rings[-1][(i + 1) % n], top), away=DOME)
    def lock(path, w, closed=False, tone=None, blunt=0.0, root=1.0):
        m = len(path) - 1; shade = rnd.uniform(0.05, 0.95) if tone is None else tone; rows = []
        for k, q in enumerate(path):
            t = (path[min(k + 1, m)] - path[max(k - 1, 0)]).normalized()
            nr = q - DOME; nr = (nr - t * nr.dot(t)).normalized(); sd = t.cross(nr); u = k / m
            wk = w * (0.50 + 0.50 * math.sin(math.pi * min(1.0, 0.15 + u * 0.60))) * (1 - (0.93 - blunt) * max(0.0, (u - 0.66) / 0.34) ** 1.7) * (root + (1 - root) * min(1.0, u / 0.4))
            rows.append([P.add(inside(q + sd * wk * a_ + nr * wk * h_), (u0 + uw * (0.05 + 0.90 * shade) + 0.012 * a_, v0 + vh * min(0.97, max(0.03, v_ * (0.84 + 0.18 * u)))))
                         for a_, h_, v_ in ((-1.0, -0.42, 0.12), (-0.38, 0.34, 0.66), (0.40, 0.40, 0.92), (1.0, -0.42, 0.16)) + (((0.0, -0.62, 0.06),) if closed else ())])
        for k, (a, b) in enumerate(zip(rows, rows[1:])):
            c = (path[k] + path[k + 1]) / 2; nr = c - DOME; j = len(a)
            for i in range(j if closed else 3):
                i1 = (i + 1) % j
                if closed: P.face((a[i], a[i1], b[i1], b[i]), away=c - nr.normalized() * w * 0.12)
                else: P.face((a[i], a[i1], b[i1], b[i]), out=nr)
    # on top and at the sides: combed back from the forehead, falling away to each side of the crown
    def flow(d):
        t = Vector((0.55 * d.x + 0.10, 1.0, 0.0)) if d.z > 0.30 else Vector((0.0, 1.0, -0.55 if d.y > -0.2 else -0.25))
        if d.y > 0.45: t = Vector((0.25 * d.x, 0.35, -1.0))
        t = t - d * t.dot(d); return t.normalized()
    N = 74; gold = math.pi * (3 - math.sqrt(5))
    for i in range(N):
        z = 1 - (i + 0.5) / N * 1.28; r = math.sqrt(max(0.0, 1 - z * z)); d = Vector((r * math.cos(i * gold), r * math.sin(i * gold), z))
        az, el = angles(d); room = el - hair_edge(az)
        if room < 3: continue
        near = min(1.0, room / 26); length = rnd.uniform(0.48, 0.66) * (0.55 + 0.45 * near); path, q, m = [], d.copy(), 4
        amp, ph = rnd.uniform(0.02, 0.05), rnd.uniform(0, 6.28)
        for k in range(m + 1):
            u = k / m; t = flow(q); sd = q.cross(t)
            path.append(on((q + sd * amp * math.sin(ph + 4.0 * u)).normalized(), (-0.0025 + rnd.uniform(0.0022, 0.0040) * math.sin(math.pi * min(1.0, 0.1 + u * 0.75))) * (0.35 + 0.65 * near)))
            step = (q + t * length / m).normalized(); a2, e2 = angles(step)
            q = step if e2 > hair_edge(a2) + 1.0 else (q + sd * length / m * 0.5).normalized()
        lock(path, rnd.uniform(0.0150, 0.0190) * (0.62 + 0.38 * near))
    # the front: locks that rise off the hairline and roll back over the top
    for az in (-46, -38, -31, -24, -17, -10, -3, 4, 11, 18, 25, 32, 39, 47):
        e0 = hair_edge(az) + rnd.uniform(-2.5, 2.0); path = []; up = rnd.uniform(0.0055, 0.0085)
        for k in range(6):
            u = k / 5; path.append(on(ray(az * (1 - 0.45 * u) + 20 * u, e0 + 46 * u), -0.0012 + up * math.sin(math.pi * min(1.0, 0.75 * u))))
        lock(path, rnd.uniform(0.0125, 0.0155), root=0.22)
    # the back: long locks from behind the ears round the nape, each to its own length, the ends turned a little out
    for i, az in enumerate((114, 122, 131, 141, 151, 162, 174, 186, 198, 209, 219, 229, 238, 246)):
        low = -44 - (8 if 125 < az < 235 else 3 if 110 < az < 250 else -4) + rnd.uniform(-4, 4); path = []; bend = rnd.uniform(-5, 5)
        for k in range(7):
            u = k / 6; e = -4 + (low + 4) * u; a = math.radians(az + bend * u * u); e_ = math.radians(e)
            d = Vector((math.sin(a) * math.cos(e_), -math.cos(a) * math.cos(e_), math.sin(e_)))
            hit = H.tree.ray_cast(DOME + d * 0.4, -d)[0]; r = (hit - DOME).length
            path.append(DOME + d * (r + 0.0012 + 0.0085 * sst(0.0, 0.6, u) + (0.0050 * (u - 0.7) / 0.3 if u > 0.7 else 0.0)))
        lock(path, rnd.uniform(0.0125, 0.0155), closed=True, blunt=0.15)
K.hair = hair

def paint(skin, n=1024):
    rng = np.random.default_rng(11)
    def noise(w, h, cx, cy):
        a = rng.random((h // cy + 3, w // cx + 3)); y, x = np.mgrid[0:h, 0:w]; fx, fy = x / cx, y / cy
        i, j = fx.astype(int), fy.astype(int); fx, fy = fx - i, fy - j; fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        return (a[j, i] * (1 - fx) + a[j, i + 1] * fx) * (1 - fy) + (a[j + 1, i] * (1 - fx) + a[j + 1, i + 1] * fx) * fy
    hh = int(n * K.HEAD_V)
    uu, vv = np.meshgrid((np.arange(n) + 0.5) / n, (np.arange(hh) + 0.5) / n)
    th = K.th_of(uu); t = K.T_MAX * (1 - vv / K.HEAD_V)
    x, y, z = K.surface(t, th); ax = np.abs(x); f = sst(0.05, 0.45, np.cos(th))
    skin = np.array(skin, float)
    col = np.empty((hh, n, 3)); col[:] = skin
    def mix(to, k): k = np.clip(k, 0, 1)[..., None]; col[:] = col + (np.array(to) - col) * k
    deep, pink, lit = skin * (0.58, 0.45, 0.40), skin * (1.02, 0.66, 0.60), np.minimum(skin * (1.16, 1.20, 1.20), 0.95)
    G = lambda cx, cz, rx, rz: g(ax, cx, rx) * g(z, cz, rz) * f
    # the planes: light on the forehead, the bridge and tip of the nose, the cheekbones and the chin; the sides turn away
    mix(lit, 0.36 * G(0.0, 0.056, 0.060, 0.020)); mix(lit, 0.42 * G(0.0, -0.004, 0.0058, 0.026)); mix(lit, 0.60 * G(0.0, -0.0345, 0.0080, 0.0070)); mix(lit, 0.22 * G(0.0195, -0.0405, 0.0040, 0.0040))
    mix(lit, 0.26 * G(0.056, -0.018, 0.020, 0.012)); mix(lit, 0.16 * G(0.0, -0.128, 0.018, 0.010))
    mix(deep, 0.30 * sst(0.078, 0.110, ax) * f * sst(-0.13, -0.05, z))
    mix(deep, 0.90 * sst(11.6, 13.0, t) * (0.45 + 0.55 * sst(-0.5, 0.8, np.cos(th))))
    # his colour: the nose and the cheeks beside it, a cold day's
    mix(pink, 0.46 * G(0.056, -0.032, 0.034, 0.028)); mix(pink, 0.75 * G(0.0, -0.034, 0.024, 0.015))
    # the eyes: deep under the brows, the crease, the shade beneath
    mix(deep, 0.60 * G(0.026, 0.014, 0.013, 0.012)); mix(deep, 0.46 * G(EX, 0.0200, 0.028, 0.0055)); mix(deep, 0.52 * G(EX - 0.003, -0.0095, 0.021, 0.0058)); mix(lit, 0.16 * G(EX, -0.0190, 0.018, 0.0040))
    crease = EZ + 0.0112 - 9.0 * (ax - EX) ** 2
    mix(deep * 0.75, 0.70 * np.exp(-((z - crease) / 0.0015) ** 2) * g(ax, EX, 0.019) * f)
    # the nose
    mix(deep, 0.30 * G(0.0180, -0.014, 0.0060, 0.025)); mix(deep * 0.9, 0.72 * np.exp(-((np.hypot(ax - 0.0195, (z + 0.0430) * 0.95) - 0.0092) / 0.0021) ** 2) * sst(0.0170, 0.0240, ax + 0.30 * (z + 0.0430)) * f); mix(deep, 0.34 * G(0.0128, -0.0400, 0.0026, 0.0060))
    mix(deep * (0.30, 0.22, 0.22), 0.95 * G(0.0112, -0.0512, 0.0056, 0.0024)); mix(deep, 0.62 * G(0.0, -0.0532, 0.0165, 0.0028))
    fold = 0.0285 + 0.50 * np.clip(-0.047 - z, 0, 0.05)
    mix(deep, 0.22 * np.exp(-((ax - fold) / 0.0036) ** 2) * sst(-0.080, -0.066, z) * sst(-0.044, -0.054, z) * f)
    # the stubble: over the lip, on the chin and along the jaw to the ears, thickest under the jaw, thinning up the cheeks
    fine, streak, blot = noise(n, hh, 2, 2), noise(n, hh, 2, 9), noise(n, hh, 40, 40)
    down = noise(n, hh, 2, 6)
    hairs = (0.060, 0.034, 0.022)
    line_ = -0.103 + 0.95 * np.clip(ax - 0.030, 0, 0.060) ** 1.12                # how far up the cheek it comes
    bd = sst(line_ + 0.022, line_ - 0.020, z) * sst(0.0, 0.028, ax)
    bd = np.maximum(bd, sst(-0.108, -0.128, z)) * sst(14.2, 13.0, t) * sst(-0.35, 0.10, np.cos(th))
    mix((0.17, 0.098, 0.072), 0.62 * bd)
    mix(hairs, 0.76 * bd * (0.22 + 0.78 * sst(line_ - 0.004, line_ - 0.040, z)) * (0.45 + 0.55 * sst(0.25, 0.75, 0.6 * noise(n, hh, 1, 2) + 0.4 * down)))
    # the lips
    q = ax / MOUTH_W; line = MOUTH_Z + smile(x) + 0.0030 * q ** 2 - 0.0008 * q ** 6
    inside = np.clip(1 - q ** 2.4, 0, 1)
    lip = skin * (0.80, 0.50, 0.48)
    up = line + 0.0072 * inside ** 0.7 - 0.0012 * g(ax, 0.0, 0.0035)
    dn = line - 0.0136 * np.clip(1 - (ax / 0.0295) ** 2.2, 0, 1) ** 0.7
    mix(lip * 0.84, 0.88 * sst(0.0, 0.0012, up - z) * sst(-0.0004, 0.0004, z - line) * (inside > 0) * f)
    mix(skin * (0.93, 0.66, 0.62), 0.86 * sst(0.0, 0.0018, z - dn) * sst(-0.0004, 0.0004, line - z) * (inside > 0) * f)
    mix(lit, 0.24 * G(0.0, -0.0945, 0.013, 0.0024))
    mix((0.10, 0.035, 0.030), 0.88 * np.exp(-((z - line) / 0.00115) ** 2) * np.clip(1 - (q / 1.05) ** 8, 0, 1) * f)
    mix(deep, 0.42 * g(ax, MOUTH_W + 0.001, 0.0042) * g(z, MOUTH_Z + 0.001 + smile(x), 0.0042) * f); mix(deep, 0.30 * g(x, MOUTH_W + 0.0065, 0.0028) * g(z, MOUTH_Z + 0.006, 0.0075) * f); mix(deep, 0.46 * G(0.0, -0.1080, 0.018, 0.0036))
    # the brows, in strokes that run outward
    brown = (0.058, 0.034, 0.023)
    bx = np.array(K.BROW); bz, bh = np.interp(ax, bx[:, 0], bx[:, 1]), np.interp(ax, bx[:, 0], bx[:, 2])
    mix(brown, 0.94 * np.exp(-(np.abs(z - bz) / (bh * 1.12)) ** 2.4) * sst(0.0085, 0.0150, ax) * sst(0.0750, 0.0680, ax) * (0.55 + 0.65 * streak) * f)
    # the moustache: short strokes that fan outward, skin showing between them; thin under the nose, its ends running down
    # past the corners of the mouth as stubble into the beard on his chin, and the tuft under the lip
    yy, xx = np.mgrid[0:hh, 0:n]
    fan = lambda a, k: a[yy, np.clip((xx + np.where(x < 0, -k, k) * (yy - (z.shape[0] * 0.5))).astype(int), 0, n - 1)]
    st = 0.55 * fan(noise(n, hh, 1, 7), 0.45) + 0.45 * fan(noise(n, hh, 2, 6), 0.75); st = 0.85 * st + 0.15 * noise(n, hh, 14, 9)
    bare = 1 - 0.9 * sst(0.0010, -0.0006, z - up) * sst(-0.0012, 0.0004, z - dn) * (inside > 0)              # (no hair on the lips)
    ink = (0.050, 0.029, 0.020)
    def strokes(k, most):
        """k: how thick the hair stands (0 to 1). A little shade on the skin, then the hairs themselves."""
        k = np.clip(k, 0, 1) * f * bare
        mix((0.15, 0.087, 0.063), 0.62 * k); mix(ink, most * k ** 0.5 * sst(0.74 - 0.52 * k, 1.04 - 0.52 * k, st + 0.14))
    zs_ = z - 0.7 * smile(x); r = ax / 0.0440
    mz = -0.0698 - 0.0150 * r ** 2.2; mh = 0.0088 - 0.0026 * r ** 2
    mo = np.exp(-(np.abs(zs_ - mz) / np.maximum(mh, 0.0030)) ** 2.2) * sst(0.0480, 0.0360, ax) * sst(-0.0545, -0.0630, z) * (1 - 0.50 * g(ax, 0.0, 0.0065))
    strokes(0.92 * mo, 0.90)
    side = 0.0415 - 0.30 * np.clip(-0.086 - z, 0, 0.05)
    strokes(0.50 * np.exp(-((ax - side) / 0.0085) ** 2) * sst(-0.076, -0.086, zs_) * sst(-0.136, -0.120, z), 0.52)
    strokes(1.0 * np.exp(-(ax / (0.0100 + 0.45 * np.clip(-0.104 - z, 0, 0.03))) ** 2.4) * sst(-0.0995, -0.1050, z) * (1 - 0.35 * g(z, -0.1145, 0.0035)) * sst(-0.140, -0.122, z), 0.88)
    strokes(0.55 * sst(0.040, 0.026, ax) * sst(-0.112, -0.124, z), 0.50)
    mix(deep * 0.6, 0.55 * np.exp(-(((x + 0.074) / 0.0012) ** 2 + ((z + 0.026) / 0.0012) ** 2)))      # the mole on his right cheek
    # the hair's root: the sides down into short sideburns, and behind the ears to the nape
    az_ = np.degrees(np.abs(np.arctan2(np.sin(th), np.cos(th))))
    start = np.interp(az_, [0, 46, 58, 68, 75, 86, 92, 104, 110, 122, 180], [0.080, 0.064, 0.034, 0.004, -0.030, -0.032, 0.002, 0.002, -0.050, -0.098, -0.100]) + 0.008 * (blot - 0.5)
    fd = sst(0.0, 0.020, z - start)
    fd = np.maximum(fd, sst(0.074, 0.086, z + 0.004 * (blot - 0.5)))
    mix(brown, np.clip(fd * (0.74 + 0.40 * fine), 0, 0.97))
    out = np.empty((n, n, 3)); out[:] = np.array(brown) * 0.5; out[:hh] = col
    def patch(p):
        u0, v0, w = p[:3]; h = p[3] if len(p) > 3 else w
        a, b, c, d = int((u0 - 0.004) * n), int((u0 + w + 0.004) * n), int((v0 - 0.004) * n), int((v0 + h + 0.004) * n)
        U, V_ = np.meshgrid(((np.arange(a, b) + 0.5) / n - u0) / w, ((np.arange(c, d) + 0.5) / n - v0) / h)
        return (slice(c, d), slice(a, b)), U, V_
    # an eye: a warm brown, lighter inside its ring
    s, U, V_ = patch(K.EYE_P); X, Z = (U - 0.5) * 0.046, (V_ - 0.5) * 0.046; r = np.hypot(X, Z - 0.0002)
    e = np.empty(U.shape + (3,)); e[:] = (0.56, 0.51, 0.47)
    def em(to, k): k = np.clip(k, 0, 1)[..., None]; e[:] = e + (np.array(to) - e) * k
    em((0.62, 0.36, 0.31), 0.45 * sst(0.012, 0.020, np.abs(X)))
    a_ = np.arctan2(Z, X); IR = 0.0104
    em((0.092, 0.036, 0.013), sst(IR + 0.0004, IR - 0.0004, r)); em((0.225, 0.088, 0.028), 0.85 * sst(IR * 0.90, IR * 0.55, r) * (0.65 + 0.35 * np.sin(a_ * 19 + 2 * np.sin(a_ * 5))))
    em((0.030, 0.018, 0.012), 0.85 * np.exp(-((r - IR * 0.96) / 0.0009) ** 2)); em((0.006, 0.006, 0.007), sst(0.0043, 0.0037, r))
    em((0.06, 0.035, 0.03), 0.62 * sst(-0.0010, 0.0062, Z)); em((0.95, 0.95, 0.95), 0.85 * sst(0.0014, 0.0009, np.hypot(X - 0.0030, Z - 0.0022)))
    out[s] = e
    s, U, V_ = patch(K.EAR_P); X, Z = (U - 0.5) / 0.45, (V_ - 0.5) / 0.45; r = np.hypot(X, Z)
    e = np.empty(U.shape + (3,)); e[:] = skin * (1.0, 0.80, 0.76)
    em(deep, 0.65 * np.exp(-((r - 0.74) / 0.075) ** 2) * sst(-0.75, -0.35, Z)); em(deep * 0.62, 0.62 * sst(0.44, 0.10, r)); em(lit, 0.20 * np.exp(-((r - 0.96) / 0.06) ** 2))
    out[s] = e
    # the hair: dark brown, warmer where it turns to the light
    s, U, V_ = patch(K.HAIR_P)
    lock = noise(U.shape[1], U.shape[0], 34, 400); strand = noise(U.shape[1], U.shape[0], 3, 60)
    k = np.clip(V_, 0, 1) ** 1.25
    e = np.array((0.009, 0.0052, 0.0036)) * (1 - k)[..., None] + np.array((0.078, 0.044, 0.028)) * k[..., None]
    out[s] = e * (0.72 + 0.56 * lock)[..., None] * (0.78 + 0.44 * strand)[..., None]
    return out

# asked for in the character studio (see valhead.asked): where her or his head stands on the page, and the sliders
K.SCALE, K.LEAN, K.EYES = 1.08, math.radians(9.7), (0.0077, -0.0871)
K.WIDE, K.NOSE, K.TACHE, K.MOUTH, K.CHIN = 0.107, -0.0475, -0.082, -0.1, -0.16
K.ASKED = dict(faceW=-0.10, jawW=-0.05, cheek=-0.40, chin=0.05)

def build():
    global FACE
    parts, shapes, _ = K.build()              # (no studs)
    FACE = parts["Head"]
    return parts, shapes, []

# ---------------------------------------------------------------------------------------------------- what he wears
# His beanie, goggles, neck warmer, the front of his jacket and his ski boots. M is MakeHero's own names (Cage, XTRA,
# swatch_uv, V, lerp, sm); the pieces are made at their final size (not subdivided), so each says how many faces it has.
HAT = dict(rx=0.1165, ryf=0.1110, ryb=0.1270, edge=(0.0450, -0.0200, -0.0520), top=0.207)

def ringed(C, rows, w, uv):
    """Rings of points (each from the lowest up, round to his left) as a skin that faces out."""
    out = [[C.add(p, w, uv) for p in r] for r in rows]
    for a, b in zip(out, out[1:]): C.bridge(a, b)
    return out

def ribs(rings):
    """The creases between the ribs: every other column's edges."""
    return {frozenset((a[i], b[i])) for a, b in zip(rings, rings[1:]) for i in range(0, len(a), 2)}

def hat(M, HV, hd):
    """The tall ribbed beanie: a deep turned-up cuff and a soft crown gathered at the top. Every other column stands
    out, so the ribs are really there. Returns what MakeHero's GogglesUp needs to know."""
    C = M.Cage("Beanie", "Gear"); M.XTRA.append((C, "HeroHead")); uv = M.swatch_uv("beanie")
    n = 76; fz, sz, bz = HAT["edge"]; rows = []
    def edge(th):
        c = math.cos(th); return M.lerp(sz, fz if c >= 0 else bz, abs(c) ** 1.15)
    def at(th, k, z, rib, s=0.0):
        x, y = math.sin(th), -math.cos(th)
        return HV(x * (HAT["rx"] * k + rib) + 0.006 * s * s, 0.012 + y * ((HAT["ryf"] if y < 0 else HAT["ryb"]) * k + rib) + 0.020 * s * s, z)
    ths = [2 * math.pi * i / n for i in range(n)]
    for dz, k, rib in ((0.012, 0.915, 0.0), (0.001, 0.955, 0.0006), (0.000, 0.995, 0.0016), (0.009, 1.020, 0.0024), (0.040, 1.024, 0.0024), (0.066, 1.012, 0.0024), (0.073, 0.985, 0.0014), (0.071, 0.950, 0.0006)):
        rows.append([at(th, k, edge(th) + dz, rib if i % 2 else -rib * 0.7) for i, th in enumerate(ths)])
    for s, h, k in ((0.15, 0.20, 0.965), (0.40, 0.48, 0.930), (0.62, 0.72, 0.840), (0.80, 0.88, 0.680), (0.93, 0.975, 0.430), (1.0, 1.0, 0.170)):
        rib = 0.0020 * (1 - 0.6 * s); row = []
        for i, th in enumerate(ths):
            z0 = edge(th) + 0.071; fold = 1 + 0.060 * s ** 3 * math.cos(5 * th + 0.6)
            row.append(at(th, k * fold, z0 + (HAT["top"] - z0) * h - 0.006 * s ** 4 * (1 - math.cos(5 * th + 0.6)) * 0.5, rib if i % 2 else -rib * 0.7, s))
        rows.append(row)
    rings = ringed(C, rows, hd, uv)
    C.sharp = ribs(rings)
    C.cap(rings[-1], HV(0.006, 0.032, HAT["top"] - 0.003), hd, uv)
    o = 1.03
    return dict(rx=HAT["rx"] * o, ryf=HAT["ryf"] * o, ryb=HAT["ryb"] * o, crown=[(0.118, 1.03), (0.140, 0.985), (0.170, 0.87), (0.190, 0.70), (0.205, 0.40)])

def goggles(M, HV, hd, HC, HS, beanie):
    """His goggles, over the eyes as modelled: a big black frame cut away over the nose, an amber lens, a wide strap
    round the outside of the beanie. Returns MakeHero's GOGGLES."""
    cols = ("frame", "lens4", "strap"); fr, le, st = [M.swatch_uv(c) for c in cols]
    zc, rx, ryf, ryb = 0.010, beanie["rx"] + 0.0005, 0.1130, beanie["ryb"] + 0.0005
    def at(a, dz, off): return HV(math.sin(a) * (rx + off), 0.012 - math.cos(a) * ((ryf if math.cos(a) >= 0 else ryb) + off), zc + dz)
    n = 40
    def outline(k, grow=0.0):
        """Round the goggles' edge, k of its size (1 the outside)."""
        pts = []
        for i in range(n):
            t = 2 * math.pi * i / n; t -= 0.42 * math.cos(t); c, s = math.cos(t), math.sin(t)      # (closer together over the nose)
            a = 1.04 * k * math.copysign(abs(c) ** 0.80, c); dz = (0.054 * k + grow) * math.copysign(abs(s) ** 0.80, s) * (1 - 0.10 * abs(c) ** 3)
            if s < 0: dz += 0.041 * k * math.exp(-(abs(a) / 0.225) ** 3.2) - 0.004 * math.exp(-((abs(a) - 0.52) / 0.25) ** 2)
            pts.append((a, dz))
        return pts
    C = M.Cage("Goggles", "Gear"); C.recalc = True; M.XTRA.append((C, "HeroHead"))
    def ring(k, off, uv, grow=0.0): return [C.add(at(a, dz, off), hd, uv) for a, dz in outline(k, grow)]
    foam = ring(0.90, -0.012, st); foam2 = ring(0.94, 0.004, st)                                             # against the face
    C.bridge(foam, foam2)
    b0, b1, b2, b3, b4 = ring(0.94, 0.003, fr), ring(1.0, 0.007, fr), ring(1.0, 0.016, fr), ring(0.945, 0.0225, fr), ring(0.86, 0.0215, fr)
    for a, b in ((b0, b1), (b1, b2), (b2, b3), (b3, b4)): C.bridge(a, b)
    l0, l1, l2 = ring(0.875, 0.0185, le), ring(0.80, 0.0245, le), ring(0.42, 0.0270, le)
    for a, b in ((l0, l1), (l1, l2)): C.bridge(a, b)
    C.cap(l2, at(0.0, 0.006, 0.0275), hd, le)
    # the strap, from inside the frame's ends round the back
    S = M.Cage("Strap", "Gear"); S.recalc = True; M.XTRA.append((S, "HeroHead")); secs = []
    a0, m = 0.94, 22
    for i in range(m + 1):
        a = a0 + (2 * math.pi - 2 * a0) * i / m; e = min(i, m - i); hh = 0.0215 if e > 1 else 0.026; o = 0.0045 if e > 0 else 0.009
        secs.append([S.add(at(a, dz, off), hd, st) for dz, off in ((-hh, o - 0.004), (-hh * 0.92, o), (hh * 0.92, o), (hh, o - 0.004))])
    for a, b in zip(secs, secs[1:]):
        for k in range(3): S.face(a[k], a[k + 1], b[k + 1], b[k])
    return dict(cols=cols, zc=zc, HC=HC.copy(), HS=HS, beanie=beanie, rx=rx, ryf=ryf, ryb=ryb)

def neck_warmer(M, th, u):
    """His ribbed neck warmer pulled down: where a point of it is (th round it from the front, u from its foot to its
    top edge). It hugs the jaw, the edge running from under the ears down to under the chin, with a fold round it."""
    c, s = math.cos(th), math.sin(th); fr = 0.5 + 0.5 * c
    top = M.lerp(1.512, 1.4545, fr ** 1.7); z = M.lerp(1.392, top, u)
    side, front, back = 0.0905, 0.0960, 0.0850
    fold = 0.0085 * math.exp(-((u - 0.40) / 0.13) ** 2) + 0.0060 * math.exp(-((u - 0.86) / 0.15) ** 2) - 0.0035 * math.exp(-((u - 0.64) / 0.07) ** 2)
    pinch = M.lerp(0.99, 0.925, M.sm(0.1, 0.65, u)) if c < 0 else M.lerp(0.86, 0.94, M.sm(0.0, 0.3, u))
    lean = -0.010 * u * max(0.0, c)
    return M.V(s * (side * pinch + fold), 0.012 - c * ((front if c > 0 else back) * pinch + fold) + lean, z)

WARM = (0.0, 0.16, 0.30, 0.42, 0.54, 0.64, 0.76, 0.90, 0.985, 1.0)
def warmer(M, HV, hd, worn, n=60):
    """The neck warmer as a mesh. worn False: down round the neck (his puffer's: part of the jacket's mesh, knit). True:
    pulled up over the mouth and nose (his hoodie's, in the gear), and MaskDown takes it down to the same place."""
    C = M.Cage("Balaclava" if worn else "Turtleneck", "Gear" if worn else "Knit"); M.XTRA.append((C, "HeroGear" if worn else "HeroBody"))
    uv = M.swatch_uv("balaclava" if worn else "spare"); rows = []
    def face_at(th, z):
        lo = max(z, -0.192)                 # (the neck ends there)
        hit = FACE.tree.ray_cast(Vector((math.sin(th) * 0.4, 0.006 - math.cos(th) * 0.4, lo)), Vector((-math.sin(th), math.cos(th), 0)))[0]
        return Vector((hit.x, hit.y, z))
    for j, u in enumerate(WARM + ((0.975,) if not worn else (0.985,))):
        row = []; last = j == len(WARM)
        for i in range(n):
            th = 2 * math.pi * i / n; out = Vector((math.sin(th), -math.cos(th), 0)); rib = (0.0016 if i % 2 else -0.0010) * M.lerp(0.35, 1.0, M.sm(0.30, 0.55, u)) * (0.4 if j >= len(WARM) - 1 else 1.0)
            down = neck_warmer(M, th, u) + out * (rib - (0.005 if last else 0.0))
            q, c = down, math.cos(th)
            if worn:
                # over the face: a centimetre off the skin, tented from the nose to the chin, its edge over the nose and down under the ears
                ztop = M.lerp(-0.0185, -0.070, M.sm(math.radians(38), math.radians(86), math.acos(max(-1.0, min(1.0, c))))); zl = M.lerp(-0.205, ztop, u); zz = zl
                r = max((face_at(th, zz + dz) - Vector((0, 0.006, zz + dz))).length for dz in (-0.02, -0.01, 0.0, 0.01, 0.02) if zz + dz < 0.0 or dz <= 0)
                r = min(r, 0.128) if zl > -0.13 else (face_at(th, zl) - Vector((0, 0.006, zl))).length + 0.006
                q = HV(*(Vector((0, 0.006, zl)) + out * (r + 0.0065 + rib - (0.004 if last else 0.0))))
                M.GEAR_SHAPES.setdefault("MaskDown", []).append((q.copy(), down))
            z = down.z
            if worn: w = {"UpperChest": 0.2, "Neck": 0.5, "Head": 0.3} if q.z < 1.412 else hd      # (all of it that lies on the face turns with the face)
            else: w = {"UpperChest": 0.6, "Neck": 0.4} if u < 0.1 else {"Neck": 0.75, "UpperChest": 0.25} if u < 0.35 else {"Neck": 0.75, "Head": 0.25} if u < 0.6 else {"Neck": 0.4, "Head": 0.6}
            row.append(C.add(q, w, uv))
        rows.append(row)
    for a, b in zip(rows, rows[1:]): C.bridge(a, b)
    C.sharp = ribs(rows)

# ---- the jacket's open front. How far each edge stands from the middle, by height; the shirt lies behind it
GAP = [(0.80, 0.070), (0.86, 0.067), (0.94, 0.060), (1.02, 0.054), (1.11, 0.051), (1.20, 0.053), (1.285, 0.058), (1.37, 0.064), (1.425, 0.066), (1.48, 0.074)]
def gap(z): return float(np.interp(z, [q[0] for q in GAP], [q[1] for q in GAP]))

def open_front(J, rings, names, N, weight, V):
    """Open the jacket down the front: column 0 of each ring becomes its left edge, a new vertex its right one, and
    each edge turns in and runs back inside to the next column. Returns the right edges, by ring."""
    right = {}
    for nm in names:
        R = rings[nm]; p, q1, q2 = J.v[R[0]].copy(), J.v[R[1]].copy(), J.v[R[2]].copy(); x = gap(p.z)
        if q1.x < x + 0.028:      # (at the collar the next column stands inside the opening: spread them round to the side)
            q1 = (Vector((x, p.y, p.z)) + q2) / 2; d = Vector((q1.x, q1.y - 0.015, 0)); r = (math.hypot(q2.x, q2.y - 0.015) + abs(p.y - 0.015)) / 2
            q1 = Vector((d.normalized().x * r, 0.015 + d.normalized().y * r, q1.z))
            J.v[R[1]] = q1; J.v[R[N - 1]] = Vector((-q1.x, q1.y, q1.z))
        y = p.y + (q1.y - p.y) * (x / max(q1.x, 1e-6)) ** 2 - (-0.010 if "fold" in nm else 0.004)
        J.v[R[0]] = Vector((x, y, p.z)); right[nm] = J.add(Vector((-x, y, p.z)), weight[nm])
    inner = {}
    body = [nm for nm in names if "fold" not in nm]
    for nm in body:
        R = rings[nm]
        for sx, e, c in ((1, R[0], R[1]), (-1, right[nm], R[N - 1])):
            a, b = J.v[e], J.v[c]
            inner[nm, sx] = (J.add(a + Vector((sx * 0.004, 0.015, 0)), weight[nm]), J.add(b + Vector((-sx * 0.006, 0.020, 0)), weight[nm]))
    for lo, hi in zip(body, body[1:]):
        for sx in (1, -1):
            e0, e1 = (rings[lo][0], rings[hi][0]) if sx > 0 else (right[lo], right[hi]); (a0, b0), (a1, b1) = inner[lo, sx], inner[hi, sx]
            for f in ((e0, a0, a1, e1), (a0, b0, b1, a1)): J.face(*(f[::-1] if sx > 0 else f))
    return right

def quilt(ob, seams, puff, tuck):
    """The puffer's baffles: between the stitched rows (heights) the shell swells out, at them it is drawn in."""
    me = ob.data; arm = {v.index for v in ob.vertex_groups if "Arm" in v.name or "Twist" in v.name or "Hand" in v.name}
    moved, sleeve, near = [], set(), {}
    for v in me.vertices:
        z = v.co.z; aw = sum(x.weight for x in v.groups if x.group in arm)
        if aw > 0.9 and abs(v.co.x) > 0.265: sleeve.add(v.index)
        if z < seams[0] - 0.01 or z > seams[-1] + 0.01 or aw > 0.5: continue
        for k, q in enumerate(seams[1:]):
            if abs(q - z) < 0.012 and aw < 0.05: near[v.index] = k
        i = max([j for j in range(len(seams) - 1) if seams[j] <= z] or [0]); u = min(1.0, max(0.0, (z - seams[i]) / (seams[i + 1] - seams[i])))
        k = abs(math.sin(math.pi * u)) ** 0.7
        if v.co.y < 0.02 and v.normal.y > 0.2 and abs(v.co.x) < gap(z) + 0.09: k, back = 0.0, -1.0      # (the facing inside the opening keeps behind it)
        else: back = 1.0
        n = back * Vector((v.normal.x * (0.0 if v.co.y < 0 and abs(v.co.x) < gap(z) + 0.014 else 1.0), v.normal.y, 0))
        moved.append((v, n * ((-tuck + (tuck + puff) * k) * (1 - aw))))
    for v, d in moved: v.co += d
    # the stitched rows are creases, on the sleeves wherever the cloth dips between two baffles
    import bmesh
    bm = bmesh.new(); bm.from_mesh(me); bm.normal_update()
    for e in bm.edges:
        a, b = e.verts
        if len(e.link_faces) != 2: continue
        if a.index in near and near.get(b.index) == near[a.index]: e.smooth = False
        elif a.index in sleeve and b.index in sleeve:
            along = Vector((math.copysign(0.62, a.co.x), 0, -0.78)); d = (b.co - a.co).normalized()
            if abs(d.dot(along)) < 0.45 and e.calc_face_angle_signed(0.0) < -0.14: e.smooth = False
    bm.to_mesh(me); bm.free(); me.update()

def edge_x(JS, z, sx):
    """How far from the middle the jacket's open edge is at a height, on the finished jacket."""
    x = 0.020
    while x < 0.11:
        q, _ = JS.cast(Vector((sx * x, -0.7, z)), Vector((0, 1, 0)), 0.0)
        if q is not None and q.y < -0.02: return x
        x += 0.001
    return gap(z)

def shirt(M, tree_front, mat, wide=0.0):
    """What shows in the open front: a sweatshirt from the neck to below the jacket's hem, just inside the jacket."""
    C = M.Cage("Shirt", mat); M.XTRA.append((C, "HeroBody")); rows = []
    zs = [0.862, 0.856, 0.868, 0.90, 0.97, 1.04, 1.11, 1.18, 1.25, 1.31, 1.36, 1.395, 1.418]
    for j, z in enumerate(zs):
        row = []; half = gap(z) + 0.048 if z < 1.33 else M.lerp(gap(1.33) + 0.048, 0.098, M.sm(1.33, 1.42, z))
        for i in range(11):
            x = half * (-1 + 2 * i / 10)
            y, w = tree_front(x, z)
            if j == 0: y += 0.012
            if z < 0.95: y += 0.004 * math.sin(x * 70 + z * 9)                      # it hangs in soft folds
            row.append(C.add(Vector((x, y, z)), w))
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for i in range(10): C.face(a[i], a[i + 1], b[i + 1], b[i])
    # the neckband
    if not wide: return                       # (his puffer's neck warmer covers it)
    r = 0.0055 + wide; n = 24; band = []
    for i in range(n):
        th = 2 * math.pi * i / n; c, s = math.cos(th), math.sin(th)
        o = Vector((s, -c, 0)); mid = Vector((s * (0.099 + wide), 0.014 - c * (0.100 + wide), M.lerp(1.432, 1.412, 0.5 + 0.5 * c)))
        band.append([C.add(mid + o * r * math.cos(b) + Vector((0, 0, 1.5 * r * math.sin(b))), {"UpperChest": 0.8, "Neck": 0.2}) for b in (math.radians(q) for q in (-90, -20, 45, 110, 180))])
    for i in range(n):
        a, b = band[i], band[(i + 1) % n]
        for k in range(4): C.face(a[k], b[k], b[k + 1], a[k + 1])

def boots(M, s, x, ft, ts, ll, fw):
    """A ski boot: a thick sole with a heel and toe lug, a dark blue shell, a high cuff that laps over it at the ankle, and four
    metal buckles closed across the front on the outside."""
    V, lerp = M.V, M.lerp
    B = M.Cage("Boot" + ft, "Gear"); B.recalc = True; M.XTRA.append((B, "HeroGear"))
    def tube(secs, n, uv, p=2.4, ends=True):
        """secs: (centre, half length along a, half along b, a, b, weights)."""
        rows = []
        for c, ra, rb, a, b, w in secs:
            rows.append([B.add(c + a * ra * M.superellipse(t, p)[0] + b * rb * M.superellipse(t, p)[1], w, M.swatch_uv(uv)) for t in (2 * math.pi * (i + 0.5) / n for i in range(n))])
        for a_, b_ in zip(rows, rows[1:]): B.bridge(a_, b_)
        if ends: B.cap(rows[0][::-1], secs[0][0], secs[0][5], M.swatch_uv(uv)); B.cap(rows[-1], secs[-1][0], secs[-1][5], M.swatch_uv(uv))
    X, Y, Z = V(1, 0, 0), V(0, -1, 0), V(0, 0, 1); cx = x + 0.004 * s
    def leg(z): k = M.sm(0.11, 0.20, z); return {ft: 1 - k, ll: k} if 0 < k < 1 else {ll: 1} if k >= 1 else {ft: 1}
    # the shell's foot
    tube([(V(cx, y, (h0 + h1) / 2), (h1 - h0) / 2, w_, Z, X, fw(y)) for y, w_, h0, h1 in
          ((0.104, 0.040, 0.034, 0.110), (0.090, 0.060, 0.030, 0.150), (0.050, 0.070, 0.028, 0.176), (0.000, 0.074, 0.028, 0.172), (-0.050, 0.074, 0.028, 0.148),
           (-0.100, 0.073, 0.028, 0.122), (-0.150, 0.069, 0.030, 0.104), (-0.195, 0.060, 0.032, 0.092), (-0.228, 0.044, 0.034, 0.080), (-0.240, 0.026, 0.040, 0.068))], 14, "skiboot", 2.9)
    # the sole: heel and toe lugs, squared off
    for ys in (((0.112, 0.036), (0.106, 0.050), (0.040, 0.060), (0.020, 0.056)), ((-0.020, 0.058), (-0.060, 0.066), (-0.160, 0.062), (-0.222, 0.046), (-0.262, 0.034), (-0.268, 0.028))):
        tube([(V(cx, y, 0.018), 0.018, w_, Z, X, fw(y)) for y, w_ in ys], 8, "sole", 5.0)
    # the cuff, wider than the shell where it laps over it, leaning a little forward
    ring = lambda z, r1, r2, lean: (V(x, 0.026 - lean, z), r1, r2, Y, X, leg(z))
    tube([ring(0.112, 0.070, 0.066, 0.0), ring(0.118, 0.0795, 0.0755, 0.0), ring(0.165, 0.0800, 0.0750, 0.003), ring(0.225, 0.0790, 0.0740, 0.007), ring(0.285, 0.0800, 0.0750, 0.011),
          ring(0.292, 0.0760, 0.0710, 0.011)], 16, "skiboot", 2.3)
    # the liner's top, and a yellow tab at the back of it
    tube([ring(0.288, 0.0700, 0.0650, 0.011), ring(0.312, 0.0720, 0.0670, 0.012), ring(0.318, 0.0660, 0.0610, 0.012)], 12, "sneakergrey", 2.2)
    # the buckles: a strap across the front, its lever on the outside
    def buckle(path, w):
        """path: (point, outward) from the inside round to the outside."""
        for part, col, wd, up in ((path[:-2], "strap", 0.0062, 0.0032), (path[-4:], "bstrap", 0.0085, 0.0085)):
            rows = []
            for i, (q, o) in enumerate(part):
                t = (part[min(i + 1, len(part) - 1)][0] - part[max(i - 1, 0)][0]).normalized(); e = t.cross(o).normalized()
                rows.append([B.add(q + e * a_ * wd + o * h_, w, M.swatch_uv(col)) for a_, h_ in ((-1, -0.004), (-0.80, up), (0.80, up), (1, -0.004))])
            for a_, b_ in zip(rows, rows[1:]):
                for k in range(3): B.face(a_[k], a_[k + 1], b_[k + 1], b_[k])
            B.face(*rows[0]); B.face(*rows[-1][::-1])
    for z, r1, r2, lean in ((0.222, 0.0792, 0.0742, 0.007), (0.172, 0.0800, 0.0750, 0.0035)):
        path = []
        for a in [math.radians(q) for q in (-52, -26, 0, 26, 50, 72, 92, 104)]:
            u, v = M.superellipse(a, 2.3); q = V(x + s * v * r2, 0.026 - lean - u * r1, z + 0.006 * math.cos(a)); path.append((q, V(s * v, -u, 0).normalized()))
        buckle(path, leg(z))
    for y, w_, h in ((-0.050, 0.074, 0.148), (-0.112, 0.072, 0.117)):
        path = []; zc, hh = (0.028 + h) / 2, (h - 0.028) / 2
        for a in [math.radians(q) for q in (-48, -24, 0, 24, 46, 62, 76, 86)]:
            u, v = M.superellipse(a, 2.9); q = V(cx + s * v * w_, y - 0.004 * math.cos(a), zc + u * hh); path.append((q, V(s * v / w_, 0, u / hh).normalized()))
        buckle(path, fw(y))

TORSO = []                                    # the jacket's rings (MakeHero's table), for the shirt to lie inside it
def shirt_at(M):
    rows = [r for r in TORSO if "fold" not in r[0] and r[0] not in ("d", "e")]
    def at(x, z):
        i = 0
        while i < len(rows) - 2 and z > rows[i + 1][1][0]: i += 1
        lo, hi = rows[i], rows[i + 1]; k = min(1.0, max(0.0, (z - lo[1][0]) / (hi[1][0] - lo[1][0])))
        rx, ryf, cy, p = [lo[j] + (hi[j] - lo[j]) * k for j in (2, 3, 5, 6)]
        y = cy - ryf * max(0.0, 1 - min(1.0, abs(x) / rx) ** p) ** (1 / p) + 0.022
        up = M.sm(1.345, 1.418, z)
        if up > 0: y = M.lerp(y, 0.014 - 0.100 * math.sqrt(max(0.0, 1 - (x / 0.103) ** 2)), up)
        w = {}
        for r, s in ((lo, 1 - k), (hi, k)):
            for b, v in r[-1].items(): w[b] = w.get(b, 0.0) + v * s
        return y, {b: v for b, v in w.items() if v > 0}
    return at

def drawstrings(M):
    """The hoodie's two cords, hanging from its neck over the front."""
    at = shirt_at(M); C = M.Cage("Cords", "Gear"); C.recalc = True; M.XTRA.append((C, "HeroGear")); uv = M.swatch_uv("sneakergrey")
    for sx, end in ((1, 1.205), (-1, 1.175)):
        rows = []
        for i in range(8):
            u = i / 7; z = M.lerp(1.424, end, u); x = sx * (0.034 + 0.006 * math.sin(3 * u)); y, w = at(x, z)
            r = 0.0036 if i < 7 else 0.0046
            rows.append([C.add(Vector((x + r * math.cos(b), y - 0.007 - (0.012 if i == 0 else 0.0) + r * math.sin(b), z)), w, uv) for b in (0.5, 2.1, 3.7, 5.3)])
        for a, b in zip(rows, rows[1:]): C.bridge(a, b)
        C.face(*rows[0]); C.face(*rows[-1][::-1])
