# Nicholas's head, sculpted after his photos (References/Characters/Nicholas, never committed), on Val's
# (Tools/valhead.py: what every number means is told there). What is his own: a long oval with full cheeks, a soft jaw and a
# round chin, thick straight brows right over narrow hazel-brown eyes that both lids cut, a round nose, a closed smile
# with folds from the nose, a light moustache and chin stubble, and near-black hair in loose flat clumps. MakeHero.py builds it into Nicholas.fbx.
#
# He wears a beanie (knitted here, painted on his picture), so only the hair that comes out from under it is built: the
# curls on his forehead, at the temples and down the nape. HAT = False (MakeHero's --hatless) builds him bare-headed
# instead, with the whole head of curls; nothing in the game shows that yet.
#
# Read off face_front_2026: against the space between his eyes the face is 2.25 wide at the cheeks, the nose ends
# 0.62 below the eyes, the mouth 1.05. (The chin is built a little shorter than the photos' 1.87.)

import math, random
import numpy as np
from mathutils import Vector
import valhead
K = valhead.variant("nicholas")
sst, g = K.sst, K.g
HAT = True

EX, EZ = K.EX, K.EZ = 0.0388, 0.002
K.ER = 0.0208
K.EW, K.EUP, K.ELOW = 0.0176, 0.0034, 0.0036
MOUTH_Z, MOUTH_W = K.MOUTH_Z, K.MOUTH_W = -0.0800, 0.0395
K.BROW = [(0.0125, 0.0132, 0.0036), (0.0205, 0.0140, 0.0052), (0.0310, 0.0147, 0.0060), (0.0430, 0.0149, 0.0054), (0.0560, 0.0143, 0.0040), (0.0690, 0.0108, 0.0018)]
K.HAIR_P = (0.32, 0.87, 0.32, 0.12)
KNIT_P = (0.67, 0.87, 0.32, 0.12)

K.ROWS = [
    (0.1200, 0.1200, 0.1200, 0.0330, 0.0360, 0.0400), (0.1060, 0.1060, 0.1060, 0.0620, 0.0650, 0.0760),
    (0.0840, 0.0840, 0.0840, 0.0815, 0.0850, 0.0980), (0.0600, 0.0600, 0.0600, 0.0905, 0.0950, 0.1080),
    (0.0360, 0.0360, 0.0340, 0.0926, 0.0985, 0.1120), (0.0120, 0.0120, 0.0060, 0.0930, 0.0980, 0.1100),
    (-0.0140, -0.0140, -0.0220, 0.0922, 0.0985, 0.1030), (-0.0400, -0.0390, -0.0500, 0.0896, 0.0985, 0.0930),
    (-0.0640, -0.0610, -0.0760, 0.0862, 0.0980, 0.0830), (-0.0860, -0.0790, -0.0960, 0.0800, 0.0965, 0.0755),
    (-0.1060, -0.0950, -0.1110, 0.0712, 0.0935, 0.0710), (-0.1240, -0.1110, -0.1230, 0.0640, 0.0870, 0.0690),
    (-0.1390, -0.1250, -0.1350, 0.0634, 0.0720, 0.0690), (-0.1480, -0.1390, -0.1470, 0.0628, 0.0570, 0.0700),
    (-0.1600, -0.1540, -0.1590, 0.0628, 0.0500, 0.0720), (-0.1800, -0.1750, -0.1760, 0.0645, 0.0495, 0.0760),
    (-0.2040, -0.2040, -0.2040, 0.0710, 0.0560, 0.0850)]
K.T_MAX = len(K.ROWS) - 1.0

def outline(t, th):
    """The plain head, as Val's, but rounder in section toward the chin: no corners to his jaw."""
    zf, zs, zb, w, df, db = np.moveaxis(K.curve(t), -1, 0); s, c = np.sin(th), np.cos(th)
    p = 2.25 - 0.27 * sst(6.5, 10.5, np.asarray(t, float))
    sx, cy = np.sign(s) * np.abs(s) ** (2 / p), np.sign(c) * np.abs(c) ** (2 / p)
    return w * sx, np.where(c >= 0, -df * cy, -db * cy) + 0.006, np.where(c >= 0, zs + (zf - zs) * c * c, zs + (zb - zs) * c * c)
K.outline = outline

def rise(x):
    """How far the mouth's line has climbed at x: a closed gentle smile, a touch higher at his left corner."""
    return 0.0068 * np.clip(np.abs(x) / MOUTH_W, 0, 1.25) ** 2.8 * (1 + 0.20 * np.tanh(np.asarray(x) / 0.02))
def fold_at(z): return 0.0250 + 0.52 * np.clip(-0.0385 - z, 0, 0.045)      # the smile's fold: from the nose's wing out round the mouth's corner

def sculpt(x, z):
    ax = np.abs(x); left = 1 + 0.18 * np.tanh(np.asarray(x) / 0.02)
    d = 0.0050 * g(ax, 0.036, 0.034) * g(z, 0.0215, 0.0100)               # the brow: low and straight, right over the eyes
    d = d - 0.0080 * g(ax, EX - 0.004, 0.0210) * g(z, EZ + 0.001, 0.0130)    # the sockets
    d = d + 0.0030 * g(ax, EX + 0.005, 0.0170) * g(z, EZ + 0.0095, 0.0048)   # the fold of skin that hangs over the lid
    d = d + 0.0019 * g(ax, EX - 0.001, 0.0150) * g(z, EZ - 0.0125, 0.0045)   # the soft bag his smile pushes up
    d = d - 0.0016 * g(ax, 0.0, 0.017) * g(z, 0.014, 0.012)                # the root of the nose, barely dipped
    # the nose: a soft wide bridge, a full round tip, rounded wings
    k = sst(0.030, -0.034, z)
    d = d + 0.0168 * k * sst(-0.0525, -0.0370, z - 0.10 * ax) * np.exp(-(ax / (0.0106 + 0.0040 * k)) ** 2)
    d = d + 0.0092 * np.exp(-(ax / 0.0125) ** 2.2 - (np.abs(z + 0.0366) / 0.0108) ** 2.5)
    d = d + 0.0078 * np.exp(-((ax - 0.0168) / 0.0060) ** 2 - ((z + 0.0372) / 0.0066) ** 2)
    # the cheeks: full, pushed up by the smile
    d = d + 0.0074 * g(ax, 0.051, 0.021) * g(z, -0.033, 0.019)
    d = d + 0.0016 * g(ax, 0.058, 0.018) * g(z, -0.066, 0.020)
    # the fold from the wing round the mouth's corner: a soft roll of cheek beside a shallow furrow
    fz = sst(-0.080, -0.060, z) * sst(-0.036, -0.046, z)
    d = d - 0.0021 * left * np.exp(-((ax - fold_at(z)) / 0.0048) ** 2) * fz + 0.0036 * left * np.exp(-((ax - fold_at(z) - 0.0110) / 0.0085) ** 2) * fz
    # the mouth, bent into the smile, its corners tucked in; a round chin
    q = z - rise(x)
    d = d + 0.0034 * np.exp(-(ax / 0.031) ** 2.2) * g(q, MOUTH_Z + 0.0080, 0.0085) + 0.0046 * np.exp(-(ax / 0.027) ** 2.4) * g(q, MOUTH_Z - 0.0066, 0.0062)
    d = d - 0.0032 * np.exp(-(ax / (MOUTH_W + 0.001)) ** 6) * g(q, MOUTH_Z, 0.0021) - 0.0022 * g(ax, MOUTH_W + 0.0015, 0.0048) * g(q, MOUTH_Z, 0.0055)
    d = d - 0.0024 * g(ax, 0.0, 0.026) * g(z, -0.0985, 0.0065)
    d = d + 0.0070 * g(ax, 0.0, 0.030) * g(z, -0.1190, 0.0135)
    return d
K.sculpt = sculpt

def rows_and_columns():
    zs = [0.036, 0.029, 0.022, 0.015, 0.0085, 0.002, -0.0045, -0.011, -0.018, -0.0245, -0.0300, -0.0345, -0.0385, -0.0425, -0.0465, -0.0510, -0.0570, -0.0630, -0.0680, -0.0720,
          -0.0755, -0.0785, -0.0815, -0.0855, -0.0910, -0.0980, -0.1060, -0.1150, -0.1250, -0.1340]
    fine = np.linspace(0, len(K.ROWS) - 1, 4000); fz = K.curve(fine)[:, 0]
    at = lambda z: float(fine[np.argmin(np.abs(fz[:3400] - z))])
    half = [0.0, 2.4, 4.8, 7.2, 9.6, 12.2, 15.2, 18.6, 22.0, 25.6, 29.4, 33.4, 38.0, 43.0, 49.0, 56.0, 64.0, 74.0, 87.0, 104.0, 124.0, 150.0, 180.0]
    ts = [0.0, 1.0, 2.0, 3.0] + [at(z) for z in zs] + [12.5, 13.1, 14.0, 15.0, 16.0]
    return ts, [math.radians(a) for a in [-a for a in half[:0:-1]] + half]
K.rows_and_columns = rows_and_columns

# ---- the eyes: narrow and smiling. The upper lid is nearly straight and cuts the iris, a fold of skin hangs over it, and
# the lower lid is pushed up to cup it. (Val's eye, its lids shaped anew.)
def eye(H, sx, skin, balls, shapes):
    ER, EW, EUP, ELOW, FRONT = K.ER, K.EW, K.EUP, K.ELOW, K.FRONT
    cx = sx * EX; cy = H.on(cx, EZ).y - 0.0030 + ER
    def on_ball(x, z, lift):
        rr = (ER + lift) ** 2 - (x - cx) ** 2 - (z - EZ) ** 2
        return cy - math.sqrt(rr) if rr > 0 else 9.0
    n = 14; u0, v0, k0 = K.EYE_P
    def puv(x, z): return (u0 + k0 * (0.5 + (x - cx) * sx / 0.046), v0 + k0 * (0.5 + (z - EZ) / 0.046))
    rings = []
    for a in (0.20, 0.42, 0.66, 0.92, 1.12):
        r = ER * math.sin(a)
        rings.append([balls.add((cx + r * math.cos(b), cy - ER * math.cos(a), EZ + r * math.sin(b)), puv(cx + r * math.cos(b), EZ + r * math.sin(b))) for b in [2 * math.pi * i / n for i in range(n)]])
    mid = balls.add((cx, cy - ER, EZ), puv(cx, EZ))
    for i in range(n): balls.face((rings[0][i], rings[0][(i + 1) % n], mid), out=FRONT)
    for a, b in zip(rings, rings[1:]):
        for i in range(n): balls.face((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]), out=FRONT)
    m = 13
    def edge(u, up):
        tilt = -0.0009 * u
        if up: return EZ + tilt + EUP * max(0.0, 1 - abs(u) ** 3.0) - 0.0008 * max(0.0, u) * (1 - u * u)
        return EZ + tilt - ELOW * max(0.0, 1 - abs(u) ** 2.4) + 0.0007 * max(0.0, u) * (1 - u * u)
    def at(x, z, lift, sink): return Vector((x, min(H.on(x, z).y + sink, on_ball(x, z, lift)), z))
    dark = (K.HAIR_P[0] + 0.01, K.HAIR_P[1] + 0.006); up, low, lash = [], [], []; blink = shapes.setdefault("Blink", [])
    for i in range(m):
        u = -1 + 2 * i / (m - 1); x = cx + sx * u * EW; z1, z0 = edge(u, True), edge(u, False); e = max(0.0, 1 - u * u); col = []
        # (up from the edge: how far, how far off the ball, how far off the face, how much of the way it goes in a blink)
        for dz, lift, sink, go in ((0.0, 0.0008, 0.0006, 1.0), (0.0004, 0.0018, 0.0003, 1.0), (0.0006 + 0.0021 * e, 0.0015, 0.0002, 0.86), (0.0010 + 0.0036 * e, 0.0028, -0.0008 * e, 0.22), (0.0016 + 0.0078 * (0.35 + 0.65 * e), -0.0020, 0.0010, 0.0)):
            ix = skin.add(at(x, z1 + dz, lift, sink), H.uv(x, z1 + dz)); col.append(ix)
            if go: blink.append((skin.v[ix].copy(), at(x, z1 + dz - (z1 - z0 - 0.0006) * go, max(lift, 0.0014), sink)))
        up.append(col)
        low.append([skin.add(at(x, z0 + dz, lift, sink), H.uv(x, z0 + dz)) for dz, lift, sink in ((0.0, 0.0006, 0.0006), (-0.0005, 0.0015, 0.0003), (-0.0030, 0.0012, 0.0002), (-0.0064, -0.0020, 0.0010))])
        x = cx + sx * u * EW * 0.93; th = 0.0001 + 0.0010 * e ** 0.5; l_ = []
        for dz, lift in ((0.0007, 0.0020), (-th, 0.0021)):
            ix = balls.add(at(x, z1 + dz, lift, -0.0010), dark); l_.append(ix); blink.append((balls.v[ix].copy(), at(x, z0 + 0.0006 + dz, 0.0024, -0.0010)))
        lash.append(l_)
    for S, P in ((up, skin), (low, skin), (lash, balls)):
        for a, b in zip(S, S[1:]):
            for k in range(len(a) - 1): P.face((a[k], a[k + 1], b[k + 1], b[k]), out=FRONT)
K.eye = eye

def brows(H, P, shapes):
    """His brows: a low relief wearing the face's own picture, so their edges are the painted hairs' and not a bar's. In the
    game's Brows shape they slide up, and the skin under them stretches after them over the ones painted on the face."""
    B = np.array(K.BROW); xs = [0.0105, 0.0150, 0.0210, 0.0290, 0.0380, 0.0470, 0.0570, 0.0660, 0.0725]; mv = shapes.setdefault("Brows", [])
    for sx in (1, -1):
        cols = []
        for i, x in enumerate(xs):
            z, h = float(np.interp(x, B[:, 0], B[:, 1])), float(np.interp(x, B[:, 0], B[:, 2])); end = 0.35 if i in (0, len(xs) - 1) else 1.0; col = []
            for dz, l, go in ((-1.15 * h - 0.0012, -0.0006, 0), (-1.05 * h, 0.0002, 1), (-0.35 * h, 0.0015 * end, 1), (0.40 * h, 0.0014 * end, 1), (1.15 * h + 0.0006, -0.0006, 1)):
                px, pz = sx * x, z + dz; ix = P.add(H.on(px, pz, l), H.uv(px, pz)); col.append(ix)
                if go: mv.append((P.v[ix].copy(), H.on(px, pz + 0.0062 - 0.0005 * i, max(l, 0.0008))))
                else: mv.append((P.v[ix].copy(), H.on(px, pz, 0.0006)))
            cols.append(col)
        for a, b in zip(cols, cols[1:]):
            for k in range(4): P.face((a[k], a[k + 1], b[k + 1], b[k]), out=K.FRONT)
K.brows = brows

# ---- the beanie: a close charcoal knit, its hem over the top of the forehead, down over the ears and round the nape
BEANIE = dict(rx=0.1105, ryf=0.1070, ryb=0.1230, crown=[(0.066, 0.985), (0.092, 0.935), (0.116, 0.845), (0.137, 0.710), (0.153, 0.520), (0.163, 0.270)])
def hem(th):
    """The height of its edge, th round the head from the front."""
    a = abs(math.degrees(math.remainder(th, 2 * math.pi)))
    return float(np.interp(a, [0, 18, 34, 48, 62, 76, 92, 115, 145, 180], [0.0660, 0.0645, 0.0560, 0.0360, 0.0060, -0.0290, -0.0480, -0.0510, -0.0580, -0.0620]))
def beanie_at(th, z, k=1.0):
    s, c = math.sin(th), -math.cos(th)
    return Vector((BEANIE["rx"] * k * s, 0.012 + (BEANIE["ryf"] if c < 0 else BEANIE["ryb"]) * k * c, z))
def beanie(P):
    n = 40; u0, v0, uw, vh = KNIT_P; crown = BEANIE["crown"]; rows = []
    for dz, k in ((0.010, 0.925), (0.001, 0.950), (0.000, 0.995), (0.007, 1.022), (0.021, 1.020), (0.0245, 0.998), (0.030, 1.004)):
        rows.append([(hem(2 * math.pi * i / n) + dz, k) for i in range(n)])
    for f in (0.35, 0.72): rows.append([(hem(2 * math.pi * i / n) * (1 - f) + 0.030 * (1 - f) + 0.066 * f, 1.002 + 0.006 * math.sin(3 * 2 * math.pi * i / n + 9 * f)) for i in range(n)])
    rows += [[(max(z, hem(2 * math.pi * i / n) + 0.031), k * (1 + 0.009 * math.sin(5 * 2 * math.pi * i / n + 40 * z))) for i in range(n)] for z, k in crown]
    ix = [[P.add(beanie_at(2 * math.pi * i / n, z, k), (0, 0)) for i, (z, k) in enumerate(row)] for row in rows]
    top = P.add((0, 0.012, crown[-1][0] + 0.002), (0, 0))
    def put(f, uv, away=None, out=None):
        a, b, c = [P.v[i] for i in f[:3]]; nm = (b - a).cross(c - a); d = out if out is not None else sum((P.v[i] for i in f), Vector()) / len(f) - away
        if nm.dot(d) < 0: f, uv = f[::-1], uv[::-1]
        P.f.append(tuple(f)); P.fuv.append(tuple((u0 + uw * (0.01 + 0.98 * a_), v0 + vh * (0.02 + 0.96 * b_)) for a_, b_ in uv))
    # the knit's picture goes round it five times; each step up the hat takes the next band of it, there and back
    per = n // 5; mid = Vector((0, 0.012, 0.03))
    for r, (A, B) in enumerate(zip(ix, ix[1:])):
        lo, hi = ((0.0, 0.12), (0.0, 0.12), (0.0, 0.16), (0.16, 0.40), (0.40, 0.44), (0.44, 0.50), (0.50, 0.75), (0.75, 1.0))[r] if r < 8 else ((1.0, 0.70), (0.70, 0.95), (0.95, 0.72), (0.72, 0.92), (0.92, 0.75), (0.75, 0.9), (0.9, 0.8))[r - 8]
        for i in range(n):
            j = (i + 1) % n; a = (i % per) / per; b = a + 1 / per
            c = sum((P.v[q] for q in (A[i], A[j], B[j], B[i])), Vector()) / 4
            put([A[i], A[j], B[j], B[i]], [(a, lo), (b, lo), (b, hi), (a, hi)], out=Vector((0, 0, -1)) if r < 2 else Vector((c.x, c.y - 0.012, max(0.0, c.z - 0.07))))
    for i in range(n): put([ix[-1][i], ix[-1][(i + 1) % n], top], [((i % per) / per, 0.8), ((i % per + 1) / per, 0.8), ((i % per + 0.5) / per, 0.85)], out=Vector((0, 0, 1)))

# ---- his goggles: a big frameless mirror lens, bowed both ways and cut out over the nose, on a thin black frame; the
# strap runs round outside the beanie. MakeHero lays them in palette swatches and makes the shape that pushes them up.
GOGGLES = dict(rx=0.0960, ryf=0.0960, ryb=0.1080, zc=0.0080, tilt=-30.0, strap_on_hat=True)
def goggles():
    """[(swatch, points, faces)] in head units, worn over the eyes."""
    zc, A0 = GOGGLES["zc"], 1.12
    def at(a, extra, z):
        s, c = math.sin(a), math.cos(a); r = GOGGLES["ryf"] if c >= 0 else GOGGLES["ryb"]
        return Vector((s * (GOGGLES["rx"] + extra), 0.012 - c * (r + extra), z))
    m, q = 20, 7
    def edge(t, grow=0.0):
        """The outline at t in [-1, 1] across: its foot and its top (from zc)."""
        e = max(0.0, 1 - abs(t) ** 3.4) ** (1 / 2.3); a = t * A0
        notch = 0.0185 * math.exp(-abs(a / 0.20) ** 2.5)
        return -(0.0420 + grow) * e + notch * e - 0.001, (0.0490 + grow) * e + 0.002
    out = []
    ts = [(0.55 * math.sin(math.pi / 2 * u) + 0.45 * u) * 0.985 for u in [-1 + 2 * i / m for i in range(m + 1)]]
    # the lens
    v, f = [], []
    for t in ts:
        lo, hi = edge(t)
        for j in range(q):
            w = -1 + 2 * j / (q - 1); bow = 0.0165 * (1 - abs(w) ** 2.4) * (1 - 0.75 * abs(t) ** 5)
            v.append(at(t * A0, 0.0178 + bow, zc + (lo + hi) / 2 + (hi - lo) / 2 * w))
    for i in range(m):
        for j in range(q - 1): f.append((i * q + j, (i + 1) * q + j, (i + 1) * q + j + 1, i * q + j + 1))
    out.append(("lens6", v, f))
    # the frame: from the foam on the face out to a lip round the lens
    loop = [(t, 0) for t in ts] + [(t, 1) for t in ts[::-1]]; v, f = [], []; n = len(loop)
    for t, up in loop:
        for grow, extra in ((0.0010, 0.0010), (0.0040, 0.0100), (0.0036, 0.0188), (-0.0014, 0.0205)):
            v.append(at(t * (A0 + 1.2 * grow * 8 * abs(t) ** 6), extra, zc + edge(t, grow)[up]))
    for i in range(n):
        for j in range(3): a, b = i * 4 + j, ((i + 1) % n) * 4 + j; f.append((a, a + 1, b + 1, b))
    out.append(("frame", v, f))
    # the strap: wide, over the knit, from behind one side of the frame round to the other
    v, f = [], []; m2 = 22
    for i in range(m2 + 1):
        a = A0 * 0.97 + (2 * math.pi - 2 * A0 * 0.97) * i / m2; b = beanie_at(a, 0, 1.026); c = at(a, 0.012, 0)
        k = float(sst(0.0, 0.10, min(i, m2 - i) / m2)); p = c.lerp(b, k); d = Vector((p.x, p.y - 0.012, 0)).normalized()
        for off, dz in ((-0.0040, -0.0150), (0.0034, -0.0130), (0.0034, 0.0130), (-0.0040, 0.0150)): v.append(Vector((p.x, p.y, zc + dz)) + d * off)
    for i in range(m2):
        for j in range(3): a, b = i * 4 + j, (i + 1) * 4 + j; f.append((a, b, b + 1, a + 1))
    out.append(("strap", v, f))
    def outward(col, v, f):        # every face turned to look out of the thing it is on (the frame's: out from its middle)
        c = sum((v[i] for i in f), Vector()) / len(f); a = math.atan2(c.x, 0.012 - c.y)
        o = at(a * 0.9, 0.006, zc) if col == "frame" else Vector((0, 0.012, zc))
        return f if (v[f[1]] - v[f[0]]).cross(v[f[2]] - v[f[0]]).dot(c - o) > 0 else f[::-1]
    return [(col, v, [outward(col, v, q_) for q_ in f]) for col, v, f in out]

# ---- the hair
K.DOME = DOME = Vector((0, 0.010, 0.036))
def lerp_(a, b, k): return a + (b - a) * k
def hair(H, P):
    rnd = random.Random(5); u0, v0, uw, vh = K.HAIR_P; ray, angles = K.ray, K.angles
    def on(az, z, lift):
        """On the skin at a height, az degrees round from the front (+ his left)."""
        a = math.radians(az); d = Vector((math.sin(a), -math.cos(a), 0)); o = Vector((0, 0.006, z))
        hit = H.tree.ray_cast(o + d * 0.4, -d)[0]
        return (hit if hit else o + d * 0.09) + d * lift
    def lock(path, w, n=4, tone=None, flat=0.30, mid=None):
        """A lock: a broad flat ribbon of hair, a little rounded, tapering to a point; its strands are painted along it."""
        m = len(path) - 1; band = rnd.randrange(8) if tone is None else int(tone * 7.99); rows = []
        for k, q in enumerate(path):
            t = (path[min(k + 1, m)] - path[max(k - 1, 0)]).normalized(); nr = q - (mid or Vector((0, 0.006, q.z)))
            nr = (nr - t * nr.dot(t)); nr = nr.normalized() if nr.length > 1e-6 else Vector((0, 0, 1)); sd = t.cross(nr); u = k / m
            wk = w * (0.72 + 0.28 * math.sin(math.pi * min(1.0, u * 1.15))) * max(0.03, 1 - u ** 2.8)
            rows.append([P.add(q + sd * wk * a_ + nr * wk * flat * h_, (u0 + uw * (band + 0.5 + 0.46 * a_) / 8, v0 + vh * (0.05 + 0.90 * u)))
                         for a_, h_ in ((-1.0, -0.45), (-0.45, 0.75), (0.45, 0.75), (1.0, -0.45))])
        for k, (a, b) in enumerate(zip(rows, rows[1:])):
            c = (path[k] + path[k + 1]) / 2
            for i in range(4): P.face((a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i]), away=c)
    def swept(a0, z0, a1, z1, hook, w, lift, wave=0.0, m=10, bow=0.55):
        """A lock from (a0, z0) down and across to (a1, z1), its end flicking up by hook."""
        path = []; ph = rnd.uniform(0, 6.28); low = z1 - hook
        for k in range(m + 1):
            u = k / m; b0, b1, b2, b3 = (1 - u) ** 3, 3 * u * (1 - u) ** 2, 3 * u * u * (1 - u), u ** 3
            a_ = b0 * a0 + b1 * (a0 + (a1 - a0) * 0.06) + b2 * (a0 + (a1 - a0) * bow) + b3 * a1; z_ = b0 * z0 + b1 * lerp_(z0, low, 0.62) + b2 * (low - hook * 0.4) + b3 * z1
            path.append(on(a_ + wave * math.sin(ph + 5.0 * u) * u, z_, 0.0016 + lift * math.sin(math.pi * min(1.0, 0.12 + 0.75 * u))))
        lock(path, w)
    def loop(a0, a1, low, R, turn, w, lift, m=13, bend=5.0):
        """A loose curl of the fringe: out from under the hat at a0, an easy S across the forehead to a1, then round in a hook R
        degrees wide through turn half circles (turn < 0: back the other way), narrowing to its point."""
        sg = 1 if turn > 0 else -1; turn = abs(turn); h = R * 0.00165; path = []; brk = 0.55
        for k in range(m + 1):
            u = k / m
            if u < brk:
                q = u / brk; a_ = lerp_(a0, a1, q * q * (3 - 2 * q)) - sg * bend * math.sin(math.pi * q) * (1 - 0.3 * q); z_ = lerp_(top, low + h, q ** 0.9)
            else:
                q = (u - brk) / (1 - brk); b = q * math.pi * turn; r_ = 1 - 0.45 * q; a_ = a1 + sg * R * (1 - r_ * math.cos(b)); z_ = low + h - h * r_ * math.sin(b)
            path.append(on(a_, z_, 0.0016 + lift * math.sin(math.pi * min(1.0, 0.10 + 0.8 * u)) + 0.0012 * u))
        lock(path, w)
    top = 0.076 if HAT else 0.094
    # the fringe: broad loose curls in clumps, thrown over toward his left, lying on each other; forehead shows between them
    for a0, a1, low, R, turn, w in ((-52, -47, 0.0180, 6.0, 1.0, 0.0084), (-45, -35, 0.0330, 7.5, 1.1, 0.0096), (-34, -21, 0.0400, 8.0, 0.7, 0.0098), (-20, -7, 0.0340, 9.5, 0.9, 0.0102),
                                    (-6, 8, 0.0375, 9.0, 0.8, 0.0106), (8, 20, 0.0275, 9.0, 1.3, 0.0110), (22, 32, 0.0300, 8.5, -1.1, 0.0102), (32, 41, 0.0200, 8.0, 1.2, 0.0100), (45, 49, 0.0150, 6.5, 1.0, 0.0086)):
        loop(a0, a1, low, R, turn, w, 0.0024)
    # the narrower ones on top, going their own way, and the loose ends
    for a0, a1, low, R, turn, w in ((-49, -40, 0.0270, 6.5, 0.9, 0.0066), (-39, -27, 0.0265, 8.0, 0.8, 0.0070), (-26, -13, 0.0330, 7.5, 1.1, 0.0072), (-13, 1, 0.0255, 9.0, 0.8, 0.0074), (14, 27, 0.0215, 9.0, 0.9, 0.0076),
                                    (27, 37, 0.0185, 7.0, 1.1, 0.0070), (-19, -22, 0.0265, 5.0, -0.8, 0.0034), (1, 5, 0.0250, 5.0, 0.9, 0.0036), (20, 17, 0.0190, 5.0, -0.8, 0.0034)):
        loop(a0, a1, low, R, turn, w, 0.0058, m=12, bend=4.0)
    # the temples, in front of the ears
    for sx in (1, -1):
        for a0, a1, z1, hook, w in ((53, 59, -0.0010, 0.012, 0.0074), (60, 67, -0.0170, 0.014, 0.0072), (69, 72, -0.0320, 0.008, 0.0062)):
            swept(sx * a0, 0.056, sx * a1, z1 + rnd.uniform(-0.004, 0.004), hook, w, 0.0034, 3.0, m=10)
    # the nape, a little longer and cut by nobody lately: every lock its own length
    for i, (dz, w) in enumerate(((0.012, 0.0074), (0.000, 0.0090), (0.009, 0.0082), (-0.008, 0.0100), (0.004, 0.0088), (-0.012, 0.0104), (0.006, 0.0084), (-0.004, 0.0098), (0.010, 0.0086), (-0.007, 0.0096), (0.002, 0.0086), (0.013, 0.0074))):
        az = 125 + 110 * i / 11; e = abs(az - 180) / 55
        swept(az, -0.038, az + rnd.uniform(-9, 9) * (1 - 0.6 * e), -0.098 + dz + 0.012 * e * e, rnd.uniform(0.002, 0.012), w, (0.0040 + 0.0040 * (i % 2)) * (1 - 0.7 * e), 5.0 * (1 - e), m=9)
    if not HAT: whole_head(H, P, lock, rnd)

def whole_head(H, P, lock, rnd):
    """The rest of his hair, bare-headed: big loose curls tumbling every way off the crown, full at the top and over the ears."""
    u0, v0, uw, vh = K.HAIR_P; ray, angles = K.ray, K.angles
    def far(d):
        p = 2.3; k = (abs(d.x) / 0.1140) ** p + (abs(d.y) / (0.1200 if d.y < 0 else 0.1200)) ** p + (abs(d.z) / (0.1180 if d.z > 0 else 0.092)) ** p
        return k ** (-1 / p)
    def edge(az): return float(np.interp(abs(az), [0, 32, 48, 62, 76, 92, 112, 145, 180], [30, 27, 16, 2, -10, -9, -14, -30, -34]))
    def on(d, lift=0.0):
        d = d.normalized(); az, el = angles(d); hit = H.tree.ray_cast(DOME + d * 0.4, -d)[0]; skin = (hit - DOME).length if hit else 0.09
        k = float(sst(0, 1, (el - edge(az)) / (12 if abs(az) < 50 else 24)))
        return DOME + d * (skin + 0.002 + (max(far(d), skin + 0.006) - skin - 0.002) * k + lift)
    n = 32; azs = [-180 + 360 * i / n for i in range(n)]; dark = (u0 + 0.01, v0 + vh * 0.10); rings = []
    for f, lift in ((1.03, -0.006), (0.96, -0.004), (0.80, -0.007), (0.58, -0.008), (0.36, -0.008), (0.16, -0.008)):
        rings.append([P.add(on(ray(az, edge(az) + (90 - edge(az)) * (1 - f)), lift), dark) for az in azs])
    top = P.add(on(Vector((0, 0, 1)), -0.008), dark)
    for a, b in zip(rings, rings[1:]):
        for i in range(n): P.face((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]), away=DOME)
    for i in range(n): P.face((rings[-1][i], rings[-1][(i + 1) % n], top), away=DOME)
    N = 132; gold = math.pi * (3 - math.sqrt(5)); crown = Vector((-0.10, 0.45, 0.88)).normalized()
    for i in range(N):
        z = 1 - (i + 0.5) / N * 1.52; r = math.sqrt(max(0.0, 1 - z * z)); d = Vector((r * math.cos(i * gold), r * math.sin(i * gold), z)); az, el = angles(d); room = el - edge(az)
        if room < 4: continue
        t = d - crown; t = t - d * t.dot(d); t = t.normalized() if t.length > 1e-4 else Vector((0, -1, 0))
        t = (t + Vector((rnd.uniform(-0.8, 0.8), -0.5 * max(0, d.z), rnd.uniform(-0.5, 0.3)))); t = (t - d * t.dot(d)).normalized(); sd = d.cross(t)
        near = min(1.0, room / 28); R = rnd.uniform(0.10, 0.16) * (0.5 + 0.5 * near); sg = rnd.choice((1, -1)); turn = rnd.uniform(1.1, 1.9); L = rnd.uniform(0.16, 0.30) * (0.4 + 0.6 * near); path = []; m = 9
        for k in range(m + 1):
            u = k / m
            if u < 0.35: q = d + t * L * u / 0.35 + sd * sg * -0.35 * R * math.sin(math.pi * u / 0.35)
            else:
                b = (u - 0.35) / 0.65 * math.pi * turn; r_ = R * (1 - 0.35 * (u - 0.35) / 0.65); q = d + t * (L + r_ * math.sin(b)) + sd * sg * (R - r_ * math.cos(b))
            q = q.normalized(); a2, e2 = angles(q)
            if e2 < edge(a2) + 1: q = ray(a2, edge(a2) + 1)
            path.append(on(q, -0.005 + 0.007 * near * math.sin(math.pi * min(1, 0.12 + 0.72 * u)) + (0.006 * u if el > 50 else 0)))
        lock(path, 0.0098 * rnd.uniform(0.85, 1.15), mid=DOME, flat=0.42)
K.hair = hair

_ear = K.ear
def ear(H, sx, P):
    o = len(P.v); at = _ear(H, sx, P)
    for i in range(o, len(P.v)):
        p = P.v[i]; p.y += 0.002; p.z = p.z * 1.06 - 0.002 + (0.009 if HAT else 0.0)
        if HAT: p.x = sx * min(abs(p.x), 0.0985 + 0.12 * max(0.0, abs(p.x) - 0.0985))      # held flat under the beanie
    return at
K.ear = ear

# asked for in the character studio (see valhead.asked): where her or his head stands on the page, and the sliders
K.SCALE, K.LEAN, K.EYES = 1.08, math.radians(10.4), (0.0128, -0.087)
K.WIDE, K.NOSE, K.TACHE, K.MOUTH, K.CHIN = 0.1, -0.041, -0.078, -0.0886, -0.145
K.ASKED = dict(faceW=-0.20, jawW=0.10, cheek=-0.20, faceL=0.05, chin=0.15)

def build():
    parts, shapes, _ = K.build()
    if HAT: parts["Beanie"] = K.Part(); beanie(parts["Beanie"])
    return parts, shapes, []

# ---- the picture
TONE = (1.013, 1.046, 1.057)      # the skin's own colour against the swatch (his hands'), which is the painted cheeks' and jaw's average
def paint(skin, n=1024):
    rng = np.random.default_rng(11); HEAD_V = K.HEAD_V
    def noise(w, h, cx, cy):
        a = rng.random((h // cy + 3, w // cx + 3)); y, x = np.mgrid[0:h, 0:w]; fx, fy = x / cx, y / cy
        i, j = fx.astype(int), fy.astype(int); fx, fy = fx - i, fy - j; fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        return (a[j, i] * (1 - fx) + a[j, i + 1] * fx) * (1 - fy) + (a[j + 1, i] * (1 - fx) + a[j + 1, i + 1] * fx) * fy
    hh = int(n * HEAD_V)
    uu, vv = np.meshgrid((np.arange(n) + 0.5) / n, (np.arange(hh) + 0.5) / n)
    th = K.th_of(uu); t = K.T_MAX * (1 - vv / HEAD_V)
    x, y, z = K.surface(t, th); ax = np.abs(x); f = sst(0.05, 0.45, np.cos(th)); left = 1 + 0.22 * np.tanh(x / 0.02)
    skin = np.array(skin, float) * TONE
    col = np.empty((hh, n, 3)); col[:] = skin
    def mix(to, k): k = np.clip(k, 0, 1)[..., None]; col[:] = col + (np.array(to) - col) * k
    # (every shade is a warmer, redder skin: grey in the picture would read as dirt under the snow's blue light)
    deep, soft, pink, lit = skin * (0.66, 0.46, 0.38), skin * (0.86, 0.68, 0.59), skin * (0.99, 0.74, 0.67), np.minimum(skin * (1.09, 1.12, 1.12), 0.95)
    G = lambda cx, cz, rx, rz: g(ax, cx, rx) * g(z, cz, rz) * f
    # the big planes, softly
    mix(lit, 0.36 * G(0.0, 0.048, 0.058, 0.020)); mix(lit, 0.26 * G(0.0, -0.008, 0.0090, 0.026)); mix(lit, 0.34 * G(0.0, -0.0325, 0.0085, 0.0070))
    mix(lit, 0.30 * G(0.050, -0.022, 0.017, 0.011)); mix(lit, 0.20 * G(0.0, -0.118, 0.022, 0.010))
    mix(soft, 0.34 * sst(0.070, 0.102, ax) * f * sst(-0.13, -0.05, z))
    mix(deep, 0.80 * sst(11.7, 13.0, t) * (0.45 + 0.55 * sst(-0.5, 0.8, np.cos(th))))
    # his colour: fair, warm over the cheeks and the nose
    mix(pink, 0.46 * G(0.054, -0.034, 0.030, 0.024)); mix(pink, 0.50 * G(0.0, -0.034, 0.022, 0.012)); mix(pink, 0.24 * G(0.0, -0.116, 0.028, 0.014))
    # the eyes: warm in the socket, the fold over the lid, the soft bag, and the creases his smile puts at the corners
    e_ = (ax - EX) / K.EW; upper = EZ + K.EUP * np.clip(1 - np.abs(e_) ** 3.0, 0, 1); lower = EZ - K.ELOW * np.clip(1 - np.abs(e_) ** 2.4, 0, 1)
    mix(deep, 0.42 * G(0.0235, 0.0070, 0.0100, 0.0080)); mix(deep, 0.42 * G(EX, 0.0080, 0.024, 0.0042)); mix(soft, 0.52 * G(EX - 0.002, -0.0085, 0.019, 0.0045))
    crease = upper + 0.0021 + 0.0007 * np.clip(e_, -1, 1)
    mix(deep * 0.62, 0.74 * np.exp(-((z - crease) / 0.00095) ** 2) * sst(1.28, 0.85, np.abs(e_)) * f)
    mix(deep * 0.55, 0.40 * np.exp(-((z - lower + 0.0004) / 0.0008) ** 2) * sst(1.10, 0.70, np.abs(e_)) * f)
    bag = lower - 0.0070 + 0.0016 * e_ ** 2
    mix(deep, 0.40 * np.exp(-((z - bag) / 0.0011) ** 2) * sst(1.10, 0.35, np.abs(e_ + 0.10)) * f); mix(lit, 0.24 * np.exp(-((z - bag - 0.0034) / 0.0017) ** 2) * sst(1.05, 0.40, np.abs(e_)) * f)
    for a0, sl, k in ((0.0020, 0.24, 0.20), (-0.0016, -0.04, 0.27), (-0.0054, -0.34, 0.23)):
        mix(deep, k * np.exp(-((z - EZ - a0 - sl * (ax - 0.0600)) / 0.0008) ** 2) * sst(0.0585, 0.0625, ax) * sst(0.0755, 0.0660, ax) * f)
    # the nose: round, so only a breath of shade down its sides, a line round each wing, the nostrils under the tip
    mix(soft, 0.34 * G(0.0190, -0.018, 0.0060, 0.022)); mix(deep, 0.34 * np.exp(-((np.hypot((ax - 0.0168) / 0.0080, (z + 0.0372) / 0.0082) - 1) / 0.16) ** 2) * sst(0.0165, 0.0210, ax) * f)
    mix(pink, 0.60 * G(0.0, -0.0480, 0.0190, 0.0055))
    mix(skin * (0.24, 0.11, 0.085), 0.95 * np.exp(-((ax - 0.0088) / 0.0044) ** 2 - ((z + 0.0466 - 0.24 * (ax - 0.0088)) / 0.0021) ** 2) * f); mix(soft, 0.22 * G(0.0, -0.0515, 0.0150, 0.0030))
    mix(soft, 0.30 * G(0.0, -0.0580, 0.0030, 0.0060))
    mix(deep, 0.60 * left * np.exp(-((ax - fold_at(z)) / 0.0025) ** 2) * sst(-0.080, -0.056, z) * sst(-0.036, -0.045, z) * f)
    mix(soft, 0.42 * left * np.exp(-((ax - fold_at(z) + 0.0020) / 0.0062) ** 2) * sst(-0.086, -0.062, z) * sst(-0.036, -0.050, z) * f)
    # the lips: a pinkish brown, the lower one full, the line between them tucked in at the corners
    q = ax / MOUTH_W; r_ = rise(x); line = MOUTH_Z + r_
    inside = np.clip(1 - q ** 2.6, 0, 1); lip = skin * (0.72, 0.40, 0.37)
    up = line + 0.0070 * inside ** 1.25 - 0.0013 * g(ax, 0.0, 0.0038) + 0.0005 * g(ax, 0.0085, 0.0050); dn = line - 0.0102 * np.clip(1 - (ax / 0.0345) ** 2.4, 0, 1) ** 0.75
    mix(lip * 0.90, 0.84 * sst(-0.0003, 0.0017, up - z) * sst(-0.0004, 0.0004, z - line) * (inside > 0) * f)
    mix(lip * 1.06, 0.84 * sst(-0.0003, 0.0024, z - dn) * sst(-0.0004, 0.0004, line - z) * (inside > 0) * f)
    mix(lit, 0.26 * np.exp(-((z - line + 0.0052) / 0.0018) ** 2) * g(ax, 0.0, 0.0150) * f)
    mix(skin * (0.26, 0.10, 0.085), 0.84 * np.exp(-((z - line) / (0.00115 - 0.00035 * np.clip(q, 0, 1))) ** 2) * np.clip(1 - (q / 1.06) ** 10, 0, 1) * f)
    mix(deep, 0.62 * np.exp(-((ax - MOUTH_W - 0.0016) / 0.0032) ** 2 - ((z - line - 0.0004) / 0.0040) ** 2) * f * left)
    mix(soft, 0.62 * G(0.0, -0.0965, 0.020, 0.0042))
    # hair on skin
    fine, streak, blot = noise(n, hh, 2, 2), noise(n, hh, 2, 6), noise(n, hh, 40, 40)
    dark = (0.040, 0.026, 0.020)
    # the brows: thick and nearly straight, dense in the middle, hair by hair at the edges, thinning out where they drop
    bx = np.array(K.BROW); bz, bh = np.interp(ax, bx[:, 0], bx[:, 1]), np.interp(ax, bx[:, 0], bx[:, 2]); w_ = np.abs(z - bz) / bh
    hairs = noise(n, hh, 3, 5) * 0.55 + noise(n, hh, 2, 3) * 0.45
    ends = sst(0.0070, 0.0220, ax) * sst(0.0745, 0.0560, ax)
    mix((0.105, 0.066, 0.046), 0.62 * np.exp(-w_ ** 2.2) * ends * f)
    mix((0.050, 0.032, 0.024), 0.95 * np.clip(1.35 * np.exp(-(w_ / 0.92) ** 2.4) - 0.62 * (1 - hairs), 0, 1) * ends ** 0.7 * f)
    # the moustache: a few days of it, following the lip: next to nothing under the nose, more over the corners, gone past them
    mz = line + 0.0074 * np.clip(1 - (ax / 0.058) ** 2, 0, 1) + 0.0036 + 0.0012 * sst(0.010, 0.030, ax) - 0.0012 * sst(0.032, 0.050, ax); mh = 0.0030 + 0.0022 * g(ax, 0.0280, 0.0130)
    mo = np.exp(-((z - mz) / mh) ** 2) * (0.30 + 0.70 * g(ax, 0.0290, 0.0135)) * (1 - 0.45 * g(ax, 0.0, 0.0050)) * sst(0.0520, 0.0320, ax)
    mix((0.30, 0.185, 0.130), 0.52 * mo * f); mix((0.120, 0.072, 0.050), 0.80 * mo * sst(0.25, 0.80, 0.55 * streak + 0.45 * fine) * f)
    # the stubble: a small patch under the lip, along the foot of the chin, fading out both ways
    st = 0.95 * G(0.0, -0.1330, 0.026, 0.0095) + 0.22 * G(0.0, -0.1010, 0.008, 0.0045)
    mix((0.28, 0.17, 0.12), 0.34 * st); mix((0.120, 0.072, 0.050), 0.70 * st * sst(0.35, 0.90, 0.5 * fine + 0.5 * streak))
    mix((0.34, 0.22, 0.17), 0.10 * np.maximum(G(0.0, -0.118, 0.040, 0.020), sst(-0.070, -0.095, z) * sst(0.045, 0.070, ax) * sst(12.9, 11.8, t)) * (0.4 + 0.9 * fine))
    # the scalp: short at the sides (a fade over the ear, a sideburn before it), dark above the hairline, and longer down the nape
    cs = np.cos(th); back = 1 - sst(-0.65, -0.05, cs)
    start, full = -0.020 - 0.088 * back, 0.012 - 0.080 * back
    fd = sst(0, 1, (z - start) / (full - start)) * sst(0.40, 0.18, cs)
    fd = np.maximum(fd, sst(0.046, 0.060, z + 0.012 * (blot - 0.5)))
    mix(dark, np.clip(fd * (0.80 + 0.34 * fine), 0, 0.97))
    out = np.empty((n, n, 3)); out[:] = np.array(dark) * 0.5; out[:hh] = col
    def patch(p):
        u0, v0, w = p[:3]; h = p[3] if len(p) > 3 else w
        a, b, c, d = int((u0 - 0.004) * n), int((u0 + w + 0.004) * n), int((v0 - 0.004) * n), int((v0 + h + 0.004) * n)
        U, V_ = np.meshgrid(((np.arange(a, b) + 0.5) / n - u0) / w, ((np.arange(c, d) + 0.5) / n - v0) / h)
        return (slice(c, d), slice(a, b)), U, V_
    def em(to, k): k = np.clip(k, 0, 1)[..., None]; e[:] = e + (np.array(to) - e) * k
    # an eye: hazel, gold round the pupil, a brown ring
    s, U, V_ = patch(K.EYE_P); X, Z = (U - 0.5) * 0.046, (V_ - 0.5) * 0.046; r = np.hypot(X, Z - 0.0002); IR = 0.0092
    e = np.empty(U.shape + (3,)); e[:] = (0.68, 0.635, 0.595)
    em((0.62, 0.36, 0.31), 0.40 * sst(0.012, 0.020, np.abs(X))); a_ = np.arctan2(Z, X)
    em((0.110, 0.058, 0.026), sst(IR + 0.0004, IR - 0.0004, r)); em((0.235, 0.125, 0.050), 0.80 * sst(IR * 0.88, IR * 0.50, r) * (0.65 + 0.35 * np.sin(a_ * 19 + 2 * np.sin(a_ * 5))))
    em((0.150, 0.115, 0.055), 0.25 * sst(0.0, -0.006, Z) * (r < IR * 0.85)); em((0.045, 0.026, 0.014), 0.85 * np.exp(-((r - IR * 0.96) / 0.0009) ** 2)); em((0.006, 0.005, 0.005), sst(0.0037, 0.0031, r))
    em((0.10, 0.06, 0.05), 0.72 * sst(-0.0010, 0.0040, Z)); em((0.42, 0.33, 0.29), 0.42 * sst(0.0085, 0.0150, np.abs(X))); em((0.90, 0.88, 0.86), sst(0.0014, 0.0008, np.hypot(X - 0.0025, Z - 0.0012)))
    out[s] = e
    s, U, V_ = patch(K.EAR_P); X, Z = (U - 0.5) / 0.45, (V_ - 0.5) / 0.45; r = np.hypot(X, Z)
    e = np.empty(U.shape + (3,)); e[:] = skin * (0.98, 0.80, 0.75)
    em(deep, 0.65 * np.exp(-((r - 0.74) / 0.075) ** 2) * sst(-0.75, -0.35, Z)); em(deep * 0.62, 0.90 * sst(0.44, 0.16, r)); em(lit, 0.20 * np.exp(-((r - 0.96) / 0.06) ** 2))
    out[s] = e
    # the hair: eight locks side by side, their strands running along them (up the picture, root to tip): nearly black at the
    # root and in the edges, a brown sheen where they bend to the light, each a little its own
    s, U, V_ = patch(K.HAIR_P); W, H_ = U.shape[1], U.shape[0]; c_ = np.clip(U, 0, 0.9999) * 8; own = np.array([0.90, 1.12, 0.80, 1.22, 0.98, 1.08, 0.86, 1.16])[c_.astype(int)]; c_ = np.abs(c_ % 1 - 0.5) * 2
    strand = 0.55 * noise(W, H_, 2, 90) + 0.45 * noise(W, H_, 4, 50); V1 = np.clip(V_, 0, 1)
    sheen = 0.22 + 0.78 * np.exp(-((V1 - 0.52) / 0.24) ** 2); k = np.clip(sheen * (1 - 0.72 * c_ ** 2.5) * np.clip(2.6 * strand - 0.75, 0.06, 1.7), 0, 1.3) * own * sst(0.0, 0.22, V1 + 0.02)
    out[s] = np.array((0.0050, 0.0036, 0.0030)) + np.array((0.044, 0.026, 0.017)) * k[..., None]
    # the beanie's knit: charcoal wool in fine rows of stitches, flecked
    s, U, V_ = patch(KNIT_P); px, py = np.meshgrid(np.arange(U.shape[1]), np.arange(U.shape[0]))
    rib = np.cos(2 * np.pi * U * 20); stitch = np.cos(2 * np.pi * (V_ * 24 + 0.5 * np.abs(((U * 20) % 1) - 0.5) * 2))
    e = np.empty(U.shape + (3,)); e[:] = (0.066, 0.064, 0.066)
    out[s] = e * (0.95 + 0.16 * rib + 0.10 * stitch)[..., None] * (0.72 + 0.56 * noise(U.shape[1], U.shape[0], 2, 2))[..., None]
    return out
