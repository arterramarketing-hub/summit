# Breanna's head, sculpted after her photo (References/Characters/Breanna, never committed) and built the way Val's is:
# this is valhead.py with her own outline, features and picture: grey-green eyes close under thick, straight dark brows, a
# long straight nose, high cheeks, near-black curls.
#
# build() and paint() are what MakeHero.py's own_head() asks for. dress() makes what she wears on her head and her long
# hair: a soft ribbed beanie with a deep turned cuff, the white goggles with the pink strap and the rainbow mirror (worn, and pushed up on
# the beanie as the game's "GogglesUp" shape), and loose dark ringlets from under it all.
#
# Measures are in head units like Val's, unless they are called world (metres, the rider standing at rest).

import math, random
import bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import valhead

K = valhead.variant("breanna")
g, sst, HEAD_V = K.g, K.sst, K.HEAD_V
K.EX, K.EZ, K.ER = EX, EZ, ER = 0.0415, 0.002, 0.0205
K.EW, K.EUP, K.ELOW = 0.0207, 0.0094, 0.0066
K.MOUTH_Z, K.MOUTH_W = MOUTH_Z, MOUTH_W = -0.0750, 0.0285
K.BROW = BROW = [(0.0120, 0.0168, 0.0032), (0.0200, 0.0196, 0.0048), (0.0320, 0.0226, 0.0049), (0.0450, 0.0238, 0.0040), (0.0570, 0.0218, 0.0028), (0.0675, 0.0170, 0.0013)]
K.HAIR_P = (0.32, 0.87, 0.50, 0.12)
EYE_P, EAR_P, HAIR_P, LENS_P = K.EYE_P, K.EAR_P, K.HAIR_P, (0.845, 0.87, 0.145, 0.12)

# a slim oval: full, high cheeks drawn in to a small rounded chin, on a slender neck
K.ROWS = [
    (0.1200, 0.1200, 0.1200, 0.0330, 0.0360, 0.0400), (0.1060, 0.1060, 0.1060, 0.0630, 0.0650, 0.0750),
    (0.0840, 0.0840, 0.0840, 0.0815, 0.0845, 0.0965), (0.0600, 0.0600, 0.0600, 0.0905, 0.0945, 0.1060),
    (0.0360, 0.0360, 0.0340, 0.0922, 0.0980, 0.1095), (0.0120, 0.0120, 0.0060, 0.0920, 0.0975, 0.1080),
    (-0.0140, -0.0140, -0.0220, 0.0902, 0.0965, 0.1015), (-0.0380, -0.0380, -0.0500, 0.0868, 0.0970, 0.0915),
    (-0.0620, -0.0580, -0.0760, 0.0800, 0.0975, 0.0800), (-0.0840, -0.0760, -0.0980, 0.0690, 0.0965, 0.0700),
    (-0.1050, -0.0930, -0.1140, 0.0575, 0.0945, 0.0640), (-0.1220, -0.1080, -0.1270, 0.0515, 0.0860, 0.0615),
    (-0.1330, -0.1210, -0.1380, 0.0490, 0.0670, 0.0605), (-0.1410, -0.1340, -0.1490, 0.0490, 0.0540, 0.0605),
    (-0.1540, -0.1500, -0.1600, 0.0495, 0.0490, 0.0615), (-0.1750, -0.1720, -0.1760, 0.0510, 0.0490, 0.0640),
    (-0.2020, -0.2020, -0.2020, 0.0580, 0.0550, 0.0720)]

NOSE = 1.17                                    # how much longer than Val's plan of it her nose is
def sculpt(x, z):
    ax = np.abs(x)
    zn = np.where(z < 0, z / NOSE, z)
    d = 0.0028 * g(ax, 0.034, 0.030) * g(z, 0.026, 0.010)                      # the brow's ridge, level and low over the eyes
    d = d - 0.0074 * g(ax, EX - 0.003, 0.0215) * g(z, EZ + 0.001, 0.0150)      # the sockets
    d = d - 0.0008 * g(ax, 0.0, 0.014) * g(z, 0.014, 0.011)                    # the root of the nose
    # the nose: long and straight from a high root, a bridge you can see, a rounded tip that doesn't lift, neat wings
    k = sst(0.026, -0.030, zn)
    d = d + 0.0190 * k ** 1.05 * sst(-0.0450, -0.0362, zn) * np.exp(-(ax / (0.0070 + 0.0042 * k)) ** 2.2)
    d = d + 0.0010 * g(ax, 0.0, 0.0065) * g(z, -0.0090, 0.0080)
    d = d + 0.0030 * g(ax, 0.0, 0.0085) * g(zn, -0.0318, 0.0070)
    d = d + 0.0066 * g(ax, 0.0120, 0.0056) * g(zn, -0.0352, 0.0062)
    d = d - 0.0013 * g(ax, 0.0200, 0.0045) * g(zn, -0.036, 0.009)
    # the cheeks: high and full
    d = d + 0.0050 * g(ax, 0.050, 0.024) * g(z, -0.030, 0.024)
    d = d - 0.0014 * g(ax, 0.058, 0.015) * g(z, -0.066, 0.016)                 # (and leaner under them)
    d = d - 0.0007 * g(ax, 0.031 + 0.25 * np.clip(-0.050 - z, 0, 0.03), 0.0050) * g(z, -0.057, 0.014)
    # the mouth: full lips, the upper with its bow, the lower rounder, a dip and a small chin under them
    d = d + 0.0040 * np.exp(-(ax / 0.030) ** 2.4) * g(z, -0.0745, 0.0150)
    d = d - 0.0010 * g(ax, 0.0, 0.0032) * g(z, -0.0600, 0.0055)                # the groove under the nose
    d = d + 0.0036 * np.exp(-(ax / 0.0215) ** 2.4) * g(z, -0.0695, 0.0046) * (1 - 0.25 * g(ax, 0.0, 0.0030))
    d = d + 0.0052 * np.exp(-(ax / 0.0185) ** 2.4) * g(z, -0.0815, 0.0056)
    d = d - 0.0032 * np.exp(-(ax / MOUTH_W) ** 4) * g(z, MOUTH_Z + 5.4 * ax ** 2, 0.0019)
    d = d - 0.0020 * g(ax, 0.0, 0.022) * g(z, -0.0945, 0.0050)
    d = d + 0.0066 * g(ax, 0.0, 0.019) * g(z, -0.1110, 0.0110)
    return d
K.sculpt = sculpt

def rows_and_columns():
    """Val's grid, closer where her lips are, and wide apart where the beanie and the hair cover it."""
    zs = [0.036, 0.027, 0.019, 0.012, 0.005, -0.003, -0.011, -0.018, -0.0245, -0.0305, -0.0360, -0.0412, -0.0462, -0.0512, -0.0565, -0.0625, -0.0675, -0.0712, -0.0744,
          -0.0768, -0.0800, -0.0845, -0.0905, -0.0970, -0.1050, -0.1140, -0.1225]
    fine = np.linspace(0, len(K.ROWS) - 1, 4000); fz = K.curve(fine)[:, 0]
    at_z = lambda z: float(fine[np.argmin(np.abs(fz[:3300] - z))])
    half = [0.0, 2.0, 4.0, 6.2, 8.6, 11.2, 14.2, 17.4, 20.8, 24.4, 28.4, 33.0, 38.4, 45.0, 53.0, 63.0, 76.0, 94.0, 118.0, 148.0, 180.0]
    return [0.0, 2.0, 3.0] + [at_z(z) for z in zs] + [11.7, 12.5, 13.3, 14.6, 16.0], [math.radians(a) for a in [-a for a in half[:0:-1]] + half]
K.rows_and_columns = rows_and_columns

def hair_uv(tone, across, along):
    """On the hair's patch: each lock has a strip of it (tone, 0 to 1), its strands running down (along: 0 the root)."""
    u0, v0, w, h = HAIR_P
    return (u0 + w * (0.02 + 0.90 * tone + 0.06 * across), v0 + h * (0.97 - 0.94 * along))

def close_hair(H, P):
    """Her hair is long and dress() makes it. This is only a dark cap on the skull, so no skin shows under the beanie's
    edge at the temples and the nape."""
    n = 20; rows = []
    for f, lift in ((0.0, 0.0012), (0.35, 0.0030), (1.0, 0.0030)):
        row = []
        for i in range(n):
            deg = 56 + (360 - 112) * i / (n - 1); a = math.radians(deg); d = Vector((math.sin(a), -math.cos(a), 0))
            low = float(np.interp(abs(deg - 180), [0, 60, 92, 110, 124], [-0.112, -0.090, -0.050, -0.012, 0.018]))
            z = low + (0.052 - low) * f; hit = H.tree.ray_cast(Vector((0, 0.008, z)) + d * 0.4, -d)[0]
            row.append(P.add(hit + d * lift, hair_uv(0.03, 0.5, 0.02)))
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for i in range(n - 1): P.face((a[i], a[i + 1], b[i + 1], b[i]), away=Vector((0, 0.008, -0.03)))

def ear(H, sx, P):
    """An ear, simply: hers are always under her hair and the beanie, close to her head."""
    n, (u0, v0, k0) = 10, EAR_P; rings = []; out = Vector((sx, 0, 0))
    for k, lift in ((1.0, -0.003), (0.97, 0.0030), (0.70, 0.0018)):
        ring = []
        for i in range(n):
            a = 2 * math.pi * i / n; y, z = 0.012 + 0.0175 * k * math.cos(a), -0.017 + 0.029 * k * math.sin(a)
            ring.append(P.add((H.side(sx, y, z).x + sx * lift, y, z), (u0 + k0 * (0.5 + 0.45 * k * math.cos(a)), v0 + k0 * (0.5 + 0.45 * k * math.sin(a)))))
        rings.append(ring)
    mid = P.add((H.side(sx, 0.012, -0.017).x + sx * 0.0006, 0.012, -0.017), (u0 + k0 / 2, v0 + k0 / 2))
    for a, b in zip(rings, rings[1:]):
        for i in range(n): P.face((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]), out=out + Vector((0, math.cos(2 * math.pi * i / n), math.sin(2 * math.pi * i / n))) * 0.6)
    for i in range(n): P.face((rings[-1][i], rings[-1][(i + 1) % n], mid), out=out)

HEAD = None
# asked for in the character studio (see valhead.asked): where her or his head stands on the page, and the sliders
K.SCALE, K.LEAN, K.EYES = 1.07, math.radians(10.7), (0.0109, -0.0824)
K.WIDE, K.NOSE, K.TACHE, K.MOUTH, K.CHIN = 0.094, -0.034, -0.074, -0.082, -0.13
K.ASKED = dict(eyeS=0.10, eyeGap=-0.05)

def build():
    global HEAD
    HEAD = H = K.Head(); shapes = {}
    lids, eyes, ears, curls, brow = [K.Part() for _ in range(5)]
    for sx in (1, -1):
        K.eye(H, sx, lids, eyes, shapes)
        ear(H, sx, ears)
    shapes["Blink"] = [(p, q + Vector((0, -0.0004, -0.0007))) for p, q in shapes["Blink"]]       # (shut tight: no white left at the corners)
    close_hair(H, curls); K.brows(H, brow, shapes)
    return K.finish({"Head": H, "Lids": lids, "Eyes": eyes, "Ears": ears, "HairCurls": curls, "BrowHair": brow}, shapes)

def paint(skin, n=1024):
    """Her picture (as valhead.paint): skin with soft colour, brows in strokes, lips, grey-green eyes, near-black strands, and the mirror of her goggles."""
    rng = np.random.default_rng(11)
    def noise(w, h, cx, cy):
        a = rng.random((h // cy + 3, w // cx + 3)); y, x = np.mgrid[0:h, 0:w]; fx, fy = x / cx, y / cy
        i, j = fx.astype(int), fy.astype(int); fx, fy = fx - i, fy - j; fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        return (a[j, i] * (1 - fx) + a[j, i + 1] * fx) * (1 - fy) + (a[j + 1, i] * (1 - fx) + a[j + 1, i + 1] * fx) * fy
    hh = int(n * HEAD_V)
    uu, vv = np.meshgrid((np.arange(n) + 0.5) / n, (np.arange(hh) + 0.5) / n)
    th = K.th_of(uu); t = K.T_MAX * (1 - vv / HEAD_V)
    x, y, z = K.surface(t, th); ax = np.abs(x); f = sst(0.05, 0.45, np.cos(th))
    skin = np.array(skin, float); col = np.empty((hh, n, 3)); col[:] = skin
    def mix(to, k): k = np.clip(k, 0, 1)[..., None]; col[:] = col + (np.array(to) - col) * k
    deep, pink, lit = skin * (0.66, 0.50, 0.44), skin * (1.02, 0.70, 0.64), np.minimum(skin * (1.14, 1.18, 1.20), 0.95)
    G = lambda cx, cz, rx, rz: g(ax, cx, rx) * g(z, cz, rz) * f
    mix(lit, 0.34 * G(0.0, 0.050, 0.060, 0.022)); mix(lit, 0.46 * G(0.0, -0.006, 0.0046, 0.026)); mix(lit, 0.42 * G(0.0, -0.034, 0.0060, 0.0060))
    mix(lit, 0.30 * G(0.052, -0.020, 0.018, 0.011)); mix(lit, 0.22 * G(0.0, -0.110, 0.015, 0.009))
    mix(deep, 0.24 * sst(0.074, 0.100, ax) * f * sst(-0.12, -0.05, z))
    mix(deep, 0.80 * sst(11.3, 12.6, t) * (0.45 + 0.55 * sst(-0.5, 0.8, np.cos(th))))
    # her colour: warm over the cheeks, a little on the nose and the chin
    mix(pink, 0.36 * G(0.054, -0.036, 0.028, 0.022)); mix(pink, 0.34 * G(0.0, -0.035, 0.014, 0.010)); mix(pink, 0.22 * G(0.0, -0.110, 0.020, 0.012))
    # the eyes: a soft socket, the crease over the lid, her lashes' shade along it
    mix(deep, 0.34 * G(0.026, 0.010, 0.012, 0.012)); mix(deep, 0.30 * G(EX + 0.004, 0.0165, 0.022, 0.0050)); mix(deep, 0.20 * G(EX, -0.0125, 0.018, 0.0040))
    crease = EZ + 0.0146 - 11.0 * (ax - EX) ** 2
    mix(deep * 0.72, 0.60 * np.exp(-((z - crease) / 0.0011) ** 2) * g(ax, EX + 0.002, 0.0165) * f)
    q = (ax - EX) / K.EW; lid = EZ - 0.0012 * q + K.EUP * np.clip(1 - np.abs(q) ** 2.3, 0, 1)
    lash = np.where(q < 1.0, lid + 0.0006, EZ - 0.0008 + (q - 1.0) * 0.0125)              # out past the corner, a small flick
    mix((0.030, 0.016, 0.012), 0.90 * np.exp(-((z - lash) / (0.0014 * sst(1.24, 0.75, q) + 1e-5)) ** 2) * sst(0.78, 0.98, q) * sst(1.24, 1.05, q) * f)        # (the lid itself has none: it would ride down with a blink)
    low = EZ - 0.0012 * q - K.ELOW * np.clip(1 - np.abs(q) ** 2.3, 0, 1)
    mix(deep * 0.55, 0.50 * np.exp(-((z - low + 0.0005) / 0.0008) ** 2) * sst(-0.5, 0.5, q) * (q < 1.0) * f)
    # the nose
    mix(deep, 0.38 * G(0.0125, -0.010, 0.0045, 0.026)); mix(deep, 0.42 * G(0.0190, -0.0355 * NOSE, 0.0030, 0.0074))
    mix(deep * (0.50, 0.38, 0.38), 0.88 * G(0.0068, -0.0418 * NOSE, 0.0034, 0.0018)); mix(deep, 0.42 * G(0.0, -0.0446 * NOSE, 0.0120, 0.0034))
    mix(deep, 0.14 * G(0.0, -0.0605, 0.0026, 0.0050)); mix(lit, 0.16 * G(0.0062, -0.0610, 0.0024, 0.0050))
    mix(deep * (0.45, 0.35, 0.34), 0.60 * g(x, -0.0255, 0.0009) * g(z, -0.0600, 0.0009) * f)     # (the small mole by her mouth)
    # the lips: rosy, the upper a shade deeper with its bow, a light on the lower
    q = ax / MOUTH_W; line = MOUTH_Z + 0.0044 * q ** 2.2 - 0.0006 * g(ax, 0.0, 0.005); inside = np.clip(1 - q ** 2.2, 0, 1)
    lip = skin * (0.78, 0.39, 0.43)
    up = line + 0.0088 * np.clip(1 - q ** 1.7, 0, 1) ** 0.85 - 0.0017 * g(ax, 0.0, 0.0034)
    dn = line - 0.0112 * np.clip(1 - (ax / 0.0262) ** 2.4, 0, 1) ** 0.75
    mix(lip * 0.82, 0.92 * sst(0.0, 0.0011, up - z) * sst(-0.0004, 0.0004, z - line) * (inside > 0) * f)
    mix(lip * 1.02, 0.92 * sst(0.0, 0.0015, z - dn) * sst(-0.0004, 0.0004, line - z) * (inside > 0) * f)
    mix(np.minimum(lip * (1.25, 1.55, 1.50), 0.95), 0.36 * G(0.0, -0.0812, 0.0110, 0.0021)); mix(lit, 0.22 * np.exp(-((z - up - 0.0010) / 0.0009) ** 2) * g(ax, 0.0, 0.012) * f)
    mix((0.13, 0.035, 0.032), 0.80 * np.exp(-((z - line) / 0.0009) ** 2) * np.clip(1 - (q / 1.04) ** 8, 0, 1) * f)
    mix(deep, 0.38 * G(MOUTH_W + 0.0012, MOUTH_Z + 0.0044, 0.0032, 0.0036)); mix(deep, 0.32 * G(0.0, -0.0935, 0.014, 0.0032))
    # the brows: thick, near black, in strokes
    streak, blot = noise(n, hh, 2, 7), noise(n, hh, 40, 40)
    bx = np.array(BROW); bz, bh = np.interp(ax, bx[:, 0], bx[:, 1]), np.interp(ax, bx[:, 0], bx[:, 2])
    mix((0.026, 0.017, 0.013), 0.95 * np.exp(-(np.abs(z - bz) / bh) ** 2.8) * sst(0.0080, 0.0165, ax) * sst(0.0705, 0.0630, ax) * (0.62 + 0.55 * streak) * f)
    # hair where it grows: up under the beanie, at the temples and the nape
    hr = np.maximum(sst(0.060, 0.074, z + 0.004 * (blot - 0.5)), sst(0.50, 0.30, np.cos(th)) * sst(-0.060, -0.030, z + 0.05 * sst(0.0, -0.6, np.cos(th))))
    mix((0.026, 0.017, 0.013), 0.97 * hr)
    out = np.empty((n, n, 3)); out[:] = (0.022, 0.013, 0.009); out[:hh] = col
    # ---- the patches
    def patch(p):
        u0, v0, w = p[:3]; h = p[3] if len(p) > 3 else w
        a, b, c, d = int((u0 - 0.004) * n), int((u0 + w + 0.004) * n), int((v0 - 0.004) * n), int((v0 + h + 0.004) * n)
        U, V_ = np.meshgrid(((np.arange(a, b) + 0.5) / n - u0) / w, ((np.arange(c, d) + 0.5) / n - v0) / h)
        return (slice(c, d), slice(a, b)), U, V_
    s, U, V_ = patch(EYE_P); X, Z = (U - 0.5) * 0.046, (V_ - 0.5) * 0.046; r = np.hypot(X, Z - 0.0006)
    e = np.empty(U.shape + (3,)); e[:] = (0.70, 0.665, 0.63)
    def em(to, k): k = np.clip(k, 0, 1)[..., None]; e[:] = e + (np.array(to) - e) * k
    em((0.64, 0.38, 0.33), 0.38 * sst(0.012, 0.020, np.abs(X)))
    a_ = np.arctan2(Z, X); IR = 0.0100
    em((0.075, 0.088, 0.062), sst(IR + 0.0004, IR - 0.0004, r))
    em((0.250, 0.275, 0.180), 0.85 * sst(IR * 0.90, IR * 0.50, r) * (0.62 + 0.38 * np.sin(a_ * 17 + 2 * np.sin(a_ * 5))) * sst(0.004, -0.007, Z))
    em((0.018, 0.022, 0.018), 0.85 * np.exp(-((r - IR * 0.97) / 0.0009) ** 2)); em((0.20, 0.13, 0.055), 0.55 * np.exp(-((r - 0.0050) / 0.0011) ** 2)); em((0.006, 0.005, 0.005), sst(0.0043, 0.0037, r))
    em((0.10, 0.06, 0.05), 0.50 * sst(0.0025, 0.0105, Z))
    em((0.95, 0.95, 0.95), sst(0.0019, 0.0012, np.hypot(X - 0.0032, Z - 0.0042))); em((0.60, 0.50, 0.42), 0.6 * sst(0.0011, 0.0005, np.hypot(X + 0.0030, Z + 0.0036)))
    out[s] = e
    s, U, V_ = patch(EAR_P); X, Z = (U - 0.5) / 0.45, (V_ - 0.5) / 0.45; r = np.hypot(X, Z)
    e = np.empty(U.shape + (3,)); e[:] = skin * (1.0, 0.84, 0.80)
    em(deep, 0.60 * np.exp(-((r - 0.74) / 0.075) ** 2) * sst(-0.75, -0.35, Z)); em(deep * 0.62, 0.85 * sst(0.44, 0.16, r))
    out[s] = e
    # the hair: strands down each lock, near black at the root, warmer and lighter down its length
    s, U, V_ = patch(HAIR_P); w_, h_ = U.shape[1], U.shape[0]
    lock, strand, fine, wave = noise(w_, h_, 40, 400), noise(w_, h_, 5, 90), noise(w_, h_, 2, 40), noise(w_, h_, 60, 26)
    d = np.clip(1 - V_, 0, 1); k = (0.18 + 0.82 * d ** 0.8)[..., None]
    e = np.array((0.018, 0.0100, 0.0070)) * (1 - k) + np.array((0.060, 0.034, 0.022)) * k
    e = e * (0.70 + 0.60 * lock)[..., None] * (0.55 + 0.90 * strand * (0.6 + 0.8 * fine))[..., None] * (0.80 + 0.40 * wave)[..., None]
    out[s] = e
    # the goggles' mirror: a rainbow round a spot off its middle, firs along the bottom of what it reflects, a soft light
    s, U, V_ = patch(LENS_P); X, Z = (U - 0.5) * 2, (V_ - 0.5) * 2; r = np.hypot((X + 0.10) / 1.06, (Z - 0.12) / 1.10)
    stops = [(0.0, (0.46, 0.16, 0.30)), (0.22, (0.52, 0.26, 0.16)), (0.44, (0.46, 0.44, 0.07)), (0.64, (0.10, 0.36, 0.13)), (0.82, (0.03, 0.22, 0.42)), (0.98, (0.15, 0.07, 0.42)), (1.25, (0.34, 0.04, 0.28))]
    e = np.stack([np.interp(r, [q[0] for q in stops], [q[1][c] for q in stops]) for c in range(3)], -1)
    firs = -0.52 + 0.10 * np.abs(((X * 4.3 + 0.35 * np.sin(5 * X)) % 1.0) * 2 - 1) * (1.6 + np.sin(9 * X + 1)) + 0.05 * np.sin(3 * X + 0.7)
    em(e * 0.28, 0.75 * sst(0.03, -0.03, Z - firs)); em((0.80, 0.86, 0.90), 0.50 * g(X, -0.46, 0.20) * g(Z, 0.52, 0.16))
    out[s] = e
    return out

# ------------------------------------------------------------------------------------------------ what she wears on it
AX = 0.012                                     # the line everything is wound round (y)
def dirn(a): return Vector((math.sin(a), -math.cos(a), 0.0))
def oval(a, rx, ryf, ryb):
    s, c = math.sin(a), math.cos(a); return 1.0 / math.sqrt((s / rx) ** 2 + (c / (ryf if c > 0 else ryb)) ** 2)
def at(a, r, z): return Vector((math.sin(a) * r, AX - math.cos(a) * r, z))
def ease(a, b, v): t = min(1.0, max(0.0, (v - a) / (b - a))); return t * t * (3 - 2 * t)
def catmull(ctrl, m):
    P = [ctrl[0]] + list(ctrl) + [ctrl[-1]]; out = []
    for i in range(m):
        u = i / (m - 1) * (len(ctrl) - 1); j = min(int(u), len(ctrl) - 2); t = u - j; p0, p1, p2, p3 = P[j:j + 4]
        out.append(0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t * t * t))
    return out

# the beanie: its cuff's lower edge (front, side, back), how tall the cuff is, its size, and the knit above it, soft and
# full, falling in on itself in folds at the top
EDGE, CUFF, BRIM = (0.0415, 0.0200, -0.0150), 0.054, (0.1015, 0.1050, 0.1120)
def edge(a):
    c = math.cos(a); return EDGE[1] + (EDGE[0] - EDGE[1]) * c if c >= 0 else EDGE[1] + (EDGE[2] - EDGE[1]) * -c
CROWN = [(0.009, 1.015, 0.0), (0.030, 1.030, 0.15), (0.047, 0.975, 0.4), (0.063, 0.870, 0.7), (0.076, 0.70, 1.0), (0.085, 0.48, 1.0), (0.088, 0.24, 0.8)]
def knit(a):
    """The beanie's outside at an angle, from the edge up: (z, radius, how much of the ribbing), without the ribs."""
    r = oval(a, *BRIM); e = edge(a); out = []; tall = CUFF + 0.010 * max(0.0, -math.cos(a))
    for dz, k in ((0.000, 1.000), (0.006, 1.055), (0.028, 1.080), (tall - 0.008, 1.082), (tall - 0.001, 1.060), (tall, 0.975)): out.append((e + dz, r * k, 1.0))
    base = e + tall
    for dz, k, soft in CROWN:
        lev = 0.0955 + dz * 1.06                       # (level above the cuff, which hangs lower behind)
        z = base + dz + (lev - base - dz) * ease(0.008, 0.050, dz)
        # the slack knit: long soft folds round it, two humps and a dip at the very top
        fold = 0.0030 * math.sin(3 * a + 0.9 + 26 * dz) + 0.0034 * math.sin(5 * a - 1.1 - 40 * dz) + 0.0022 * math.sin(2 * a + 2.0)
        hump = 0.0085 * math.sin(2 * a + 0.5) + 0.0035 * math.sin(3 * a + 2.2)
        out.append((z + hump * soft, r * k + fold * (0.35 + 0.9 * soft), 1.0 - 0.45 * soft))
    return out
def knit_r(a, z):
    """How far the beanie stands out at an angle and a height."""
    t = knit(a); return float(np.interp(z, [q[0] for q in t], [q[1] for q in t]))

def beanie(C, HV, hd, sw):
    """The knit in ribs: each its own rounded strip from the edge to the top, meeting the next in a crease."""
    slack = lambda z: Vector((0.004, 0.012, 0)) * max(0.0, (z - 0.120) / 0.055) ** 1.5       # it leans back and to her left
    n = RIBS; C.recalc = False
    def col(a, sink):
        t = knit(a); t = [(t[0][0] + 0.008, t[0][1] - 0.007, 0.0)] + t           # the edge turned under, against the head
        return [C.add(HV(*(at(a, r - sink * k, z) + slack(z))), hd, sw("beanie2")) for z, r, k in t]
    top = HV(0.006, AX + 0.014, 0.1745)
    for i in range(n):
        a, w = 2 * math.pi * i / n, math.pi / n; cols = [col(a - w, 0.0036), col(a, 0.0), col(a + w, 0.0036)]; mid = C.add(top, hd, sw("beanie2"))
        for p, q in zip(cols, cols[1:]):
            for j in range(len(p) - 1): C.face(p[j], q[j], q[j + 1], p[j + 1])
            C.face(p[-1], q[-1], mid)
RIBS = 38

# the goggles' outline on her face, half of it (degrees round from the front, height): straight along the brow, round at the
# side, down over the cheek and up in an arch over the nose
OUTLINE = [(0, 0.0530), (13, 0.0545), (28, 0.0562), (43, 0.0550), (56, 0.0480), (65, 0.0340), (69, 0.0140), (67, -0.0070), (59, -0.0260), (47, -0.0390),
           (34, -0.0435), (23, -0.0405), (14, -0.0315), (7, -0.0235), (0, -0.0210)]
LENS_Z = 0.0085
def goggles(C, L, HV, hd, sw, shapes):
    half = [Vector((math.radians(a) * 0.115, z, 0)) for a, z in OUTLINE]; loop = half + [Vector((-p.x, p.y, 0)) for p in half[-2:0:-1]]
    fine = catmull(loop[-3:] + loop + loop[:4], 60 * (len(loop) + 6) + 1)[180:-180]; run = [0.0]            # (evenly spaced round it)
    for p, q in zip(fine, fine[1:]): run.append(run[-1] + (q - p).length)
    n = 34; ring = []
    for i in range(n):
        k = int(np.searchsorted(run, run[-1] * i / n)); ring.append((fine[k].x / 0.115, fine[k].y))
    r_worn = lambda a: oval(a, 0.1125, 0.1205, 0.12)
    # pushed up: on the front of the beanie, leaning back with it, just clear of the knit all round
    rise, lean = 0.0900, 0.34
    z_up = lambda z: rise + (z - LENS_Z) * 0.94
    r_cone = lambda a, z: oval(a, *[q * 1.03 for q in BRIM]) - lean * max(0.0, z_up(z) - rise) * max(0.3, math.cos(a))
    clear = max(knit_r(a, z_up(z)) - r_cone(a, z) for a, z in ring) + 0.0085
    def put(worn, up, cell):
        shapes.setdefault("GogglesUp", []).append((HV(*worn), HV(*up))); return C.add(HV(*worn), hd, sw(cell)) if isinstance(cell, str) else L.add(HV(*worn), hd, cell)
    def mirror(a, z): return (LENS_P[0] + LENS_P[2] * (0.5 + 0.47 * a / 1.21), LENS_P[1] + LENS_P[3] * (0.03 + 0.94 * (z + 0.0435) / 0.0997))
    def pt(a, z, out, cell): return put(at(a, r_worn(a) + out, z), at(a, r_cone(a, z) + clear + out, z_up(z) + 0.3 * out), cell)
    def off(i, b):
        """The outline's point i moved b out of its middle, across the outline."""
        (a0, z0), (a, z), (a1, z1) = ring[i - 1], ring[i], ring[(i + 1) % n]
        tx, tz = (a1 - a0) * 0.115, z1 - z0; l = math.hypot(tx, tz); return a - tz / l * b / 0.115, z + tx / l * b
    # the frame: a rounded white rim, deeper than it is wide
    rows = []
    for i in range(n):
        rows.append([pt(*off(i, b), out, "frame2") for b, out in ((-0.0060, 0.0032), (-0.0015, 0.0068), (0.0042, 0.0050), (0.0066, -0.0015), (0.0042, -0.0075), (-0.0045, -0.0075))])
    for i in range(n):
        p, q = rows[i], rows[(i + 1) % n]
        for j in range(6): C.face(p[j], q[j], q[(j + 1) % 6], p[(j + 1) % 6])
    # the lens: one bowed mirror inside it
    prev = None
    for k, out in ((0.965, 0.0022), (0.88, 0.0060), (0.66, 0.0100), (0.34, 0.0123)):
        cur = []; e = ease(0.0, 0.75, 1 - k)                    # (inward it loses the arch over the nose)
        for a, z in ring:
            t = math.atan2((z - LENS_Z) / 0.045, a / 1.2); al, zl = k * (a + (1.2 * math.cos(t) - a) * e), LENS_Z + k * (z - LENS_Z + (0.045 * math.sin(t) - z + LENS_Z) * e); cur.append(pt(al, zl, out, mirror(al, zl)))
        if prev:
            for i in range(n): L.face(prev[i], prev[(i + 1) % n], cur[(i + 1) % n], cur[i])
        prev = cur
    mid = pt(0.0, LENS_Z, 0.0130, mirror(0.0, LENS_Z))
    for i in range(n): L.face(prev[i], prev[(i + 1) % n], mid)
    # the foam between the frame and her face (up on the beanie, into the knit)
    A, B = [], []
    for a, z in ring:
        A.append(pt(a, z, -0.0055, "lining"))
        zi = LENS_Z + (z - LENS_Z) * 0.94; ai = a * 0.96
        hit = HEAD.tree.ray_cast(at(ai, 0.4, zi), -dirn(ai))[0]; r = (hit - at(0, 0, zi)).length if hit else 0.09
        B.append(put(at(ai, min(r - 0.002, r_worn(ai) - 0.006), zi), at(ai, knit_r(ai, z_up(zi)) - 0.004, z_up(zi)), "lining"))
    for i in range(n): C.face(A[i], B[i], B[(i + 1) % n], A[(i + 1) % n])
    # the strap: from the sides of the frame round the back of the beanie
    m, h = 18, 0.0165; prev = None
    for i in range(m + 1):
        a = math.radians(64 + 232 * i / m); u = abs(i / m * 2 - 1); e = max(0.0, (u - 0.86) / 0.14)      # (e: into the frame at its ends)
        zw = 0.0100 - 0.0130 * (1 - u ** 1.8); zu = z_up(0.0100) - 0.066 * (1 - u ** 1.8); sec = []
        for dz, out in ((-h, 0.0008), (-h, 0.0036), (h, 0.0036), (h, 0.0008)):
            on = lambda z: max(knit_r(a, z + q) for q in (-0.004, 0.004)) + 0.0022 + out
            rw = max(on(zw + dz), oval(a, 0.1100, 0.1130, 0.119) + 0.0022 + out); ru = on(zu + dz)
            rw += (r_worn(a) - 0.004 + out - rw) * e; ru += (r_cone(a, 0.010) + clear - 0.004 + out - ru) * e
            sec.append(put(at(a, rw, zw + dz), at(a, ru, zu + dz), "strap2"))
        if prev:
            for j in range(4): C.face(prev[j], sec[j], sec[(j + 1) % 4], prev[(j + 1) % 4])
        prev = sec

def weight(z):
    """Hair hangs from the head and lies on the chest (world height): it stays on her when she turns her head."""
    if z > 1.56: return {"Head": 1.0}
    if z > 1.47: k = (z - 1.47) / 0.09; return {"Head": k, "Neck": 1 - k}
    if z > 1.39: k = (z - 1.39) / 0.08; return {"Neck": k, "UpperChest": 1 - k}
    if z > 1.25: return {"UpperChest": 1.0}
    return {"UpperChest": 0.6, "Chest": 0.4}

def ringlets(C, HV, body):
    """Her hair (world metres): a soft mass from under the beanie round the sides and the back, and over it loose locks that
    wave at the top and wind into ringlets toward their ends, in front of both shoulders and down her back."""
    rnd = random.Random(12)
    HZ, S = HV(0, 0, 0).z, (HV(0, 0, 1) - HV(0, 0, 0)).z
    def clear(p, d):
        """Out of the fleece, by d."""
        if p.z > 1.50: return p
        loc, nm, _i, dist = body.find_nearest(p)
        return loc + nm * d if (p - loc).dot(nm) < 0 or dist < d else p
    # the mass: a sheet with a back to it, so there is hair wherever you look between the locks
    cols, R = 23, 9; A = [math.radians(58 + 244 * i / (cols - 1)) for i in range(cols)]
    def sheet(a, k, inner):
        s = abs(math.degrees(a) - 180)
        low = float(np.interp(s, [0, 40, 70, 95, 122], [1.300, 1.315, 1.390, 1.400, 1.350]))
        top = HV(0, 0, edge(a) + 0.020).z; z = top + (low - top) * k; zh = (z - HZ) / S
        r = oval(a, 0.0965, 0.0965, 0.1050) * S                                # under the beanie's edge and the strap
        r += float(np.interp(zh, [-0.30, -0.22, -0.12, -0.05, 0.0], [0.050, 0.044, 0.018, 0.006, 0.0])) * (1.0 if s < 95 else 0.55)
        q = clear(Vector((math.sin(a) * r, 0.008 - math.cos(a) * r, z)), 0.004 if inner else 0.016)
        if not inner: return q + dirn(a) * 0.0028 * math.sin(a * 23 + 7 * k) * (0.3 + 0.7 * k)
        if z > 1.50:                                                          # never inside her head
            hit = HEAD.tree.ray_cast(at(a, 0.4, zh), -dirn(a))[0]
            if hit: r = max(math.hypot(hit.x, hit.y - AX) * S + 0.0005, r - 0.012); return Vector((math.sin(a) * r, 0.008 - math.cos(a) * r, z))
        return q - Vector((q.x, q.y - 0.012, 0)).normalized() * (0.010 + 0.006 * math.sin(math.pi * k))
    G = {}
    for inner in (0, 1):
        for i, a in enumerate(A):
            for j in range(R):
                q = sheet(a, j / (R - 1), inner)
                G[inner, i, j] = C.add(q, weight(q.z), hair_uv((i * 0.37) % 1.0, 0.5 + 0.5 * (-1) ** i, 0.02 if inner else 0.05 + 0.40 * j / (R - 1)))
    for i in range(cols - 1):
        for j in range(R - 1):
            C.face(G[0, i, j], G[0, i, j + 1], G[0, i + 1, j + 1], G[0, i + 1, j]); C.face(G[1, i, j], G[1, i + 1, j], G[1, i + 1, j + 1], G[1, i, j + 1])
        C.face(G[0, i, R - 1], G[1, i, R - 1], G[1, i + 1, R - 1], G[0, i + 1, R - 1])
    for i in (0, cols - 1):
        for j in range(R - 1): C.face(G[0, i, j], G[1, i, j], G[1, i, j + 1], G[0, i, j + 1])
    def lock(ctrl, r, amp, turns, m, sides=4, stand=0.010):
        """A lock down a line: a flat strand that waves at first, then winds into a full round ringlet that ends in a curl."""
        P = [clear(p, stand) for p in catmull([Vector(p) for p in ctrl], 40)]
        ph, spin, tone = rnd.uniform(0, 2 * math.pi), rnd.choice((1, -1)), rnd.random(); rows, path = [], []
        for i in range(m):
            u = i / (m - 1); x = u * 39; j = min(int(x), 38); c = P[j].lerp(P[j + 1], x - j)
            t = (P[min(j + 3, 39)] - P[max(j - 2, 0)]).normalized(); n1 = Vector((c.x, c.y - 0.01, 0.0)); n1 = (n1 - t * n1.dot(t)).normalized(); n2 = t.cross(n1)
            w = amp * (0.05 + 0.95 * ease(0.16, 0.66, u)) * (1 - 0.25 * ease(0.90, 1.0, u)); an = ph + spin * 2 * math.pi * turns * u ** 1.3
            ro = n1 * math.cos(an) + n2 * math.sin(an); path.append((clear(c + n1 * w * 0.4 + ro * w, 0.003 + 0.5 * r) if u > 0.2 else c + ro * w, ro, u))
        for i, (c, ro, u) in enumerate(path[:-1]):
            t = (path[i + 1][0] - path[max(i - 1, 0)][0]).normalized(); ro = (ro - t * ro.dot(t)).normalized(); wide = t.cross(ro)
            rr = r * (0.35 + 0.65 * ease(0.08, 0.26, u)) * (1 - 0.30 * u) * (1 - 0.60 * ease(0.88, 1.0, u))
            rows.append([C.add(c + (ro * math.cos(b) * 0.62 + wide * math.sin(b)) * rr, weight(c.z), hair_uv(tone, 0.5 + 0.5 * math.sin(b), 0.08 + 0.92 * u))
                         for b in [2 * math.pi * k / sides for k in range(sides)]])
        c = path[-1][0]; tip = C.add(c, weight(c.z), hair_uv(tone, 0.5, 1.0))
        for a, b in zip(rows, rows[1:]):
            for k in range(sides): C.face(a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k])
        for k in range(sides): C.face(rows[-1][k], rows[-1][(k + 1) % sides], tip)
    def root(deg):
        """Where a lock starts: how far round, well up inside the beanie."""
        a = math.radians(deg); return dirn(a), oval(a, 0.0945, 0.0950, 0.1030) * S, HV(0, 0, edge(a) + 0.010).z
    for sx in (1, -1):
        # in front, the body of the hair behind the locks, so it hangs as one thick fall and not as separate ropes
        d, ro, top = root(70); mass = [(sx * d.x * ro, 0.008 + d.y * ro, top, 0.020, 0.004), (sx * (d.x * ro + 0.004), 0.004 + d.y * ro, 1.590, 0.027, 0.009), (sx * 0.108, -0.024, 1.525, 0.030, 0.013),
                                       (sx * 0.114, -0.048, 1.465, 0.034, 0.014), (sx * 0.112, -0.088, 1.410, 0.038, 0.013), (sx * 0.108, -0.122, 1.360, 0.036, 0.012), (sx * 0.106, -0.142, 1.315, 0.026, 0.008), (sx * 0.106, -0.150, 1.285, 0.008, 0.003)]
        prev = None
        for i, (x, y, z, w, th) in enumerate(mass):
            c = Vector((x, y, z)); t = (Vector(mass[min(i + 1, 7)][:3]) - Vector(mass[max(i - 1, 0)][:3])).normalized()
            if z < 1.47: c = clear(c, th + 0.002); nm = body.find_nearest(c)[1]
            else: nm = Vector((x, y - 0.01, 0))
            nm = (nm - t * nm.dot(t)).normalized(); wd = t.cross(nm)
            cur = [C.add(c + nm * math.cos(b) * th + wd * math.sin(b) * w * (1 + 0.10 * math.sin(3 * i + 2 * b)), weight(z), hair_uv(0.2 + 0.1 * (k % 3), 0.5 + 0.5 * math.sin(b), 0.08 + 0.07 * i)) for k, b in enumerate([math.pi * k / 5 for k in range(10)])]
            if prev:
                for k in range(10): C.face(prev[k], prev[(k + 1) % 10], cur[(k + 1) % 10], cur[k])
            else: C.face(*cur)
            prev = cur
        C.face(*prev)
        # over it the locks: from the temple and over the ear, past the jaw, down to her chest
        for k, (deg, xj, xc, ze, th) in enumerate(((58, 0.091, 0.060, 1.275, 0.0165), (64, 0.101, 0.086, 1.232, 0.0185), (72, 0.110, 0.114, 1.245, 0.0190), (82, 0.118, 0.142, 1.270, 0.0185),
                                                   (68, 0.110, 0.074, 1.325, 0.0165), (77, 0.119, 0.130, 1.335, 0.0165))):
            ze += rnd.uniform(-0.010, 0.010) + (0.010 if sx < 0 else -0.012); d, ro, top = root(deg); up = 0.008 if k > 3 else 0.0
            lock([(sx * d.x * ro, 0.008 + d.y * ro, top), (sx * d.x * (ro + 0.002), 0.008 + d.y * (ro + 0.002), 1.594), (sx * (xj + up), d.y * ro - 0.004, 1.520),
                  (sx * (0.5 * (xj + xc) + 0.012 + up), -0.070, 1.445), (sx * (xc + 0.004), -0.115, 1.370), (sx * xc, -0.155, 1.310), (sx * (xc - 0.004), -0.165, ze)],
                 r=th, amp=rnd.uniform(0.0125, 0.0155), turns=rnd.uniform(2.9, 3.5) * (0.8 if k > 3 else 1), m=36, stand=0.013 + 1.5 * up)
        # two open ringlets loose at the edges of it, one by the zip and one out over the shoulder
        for deg, xj, yj, xc, yc, ze in ((60, 0.096, -0.055, 0.050, -0.150, 1.300), (84, 0.128, -0.020, 0.176, -0.118, 1.300)):
            ze += 0.012 * sx; d, ro, top = root(deg)
            lock([(sx * d.x * ro, 0.008 + d.y * ro, top), (sx * d.x * (ro + 0.002), 0.008 + d.y * (ro + 0.002), 1.594), (sx * xj, yj, 1.520), (sx * (0.45 * xj + 0.55 * xc + 0.008), 0.35 * yj + 0.65 * yc, 1.430), (sx * xc, yc, 1.365), (sx * xc, yc - 0.012, ze)],
                 r=0.0125, amp=0.0190, turns=3.0, m=30, sides=3, stand=0.014)
        # over the top of the shoulder and behind it
        for k, (deg, ze) in enumerate(((98, 1.325), (118, 1.285))):
            d, ro, top = root(deg)
            lock([(sx * d.x * ro, 0.008 + d.y * ro, top), (sx * d.x * (ro + 0.013), 0.010 + d.y * (ro + 0.013), 1.560), (sx * d.x * (ro + 0.028), 0.016 + d.y * (ro + 0.024), 1.480),
                  (sx * (0.150 - 0.012 * k), 0.095 + 0.022 * k, 1.405), (sx * (0.156 - 0.018 * k), 0.150, 1.350), (sx * (0.150 - 0.018 * k), 0.165, ze)],
                 r=0.0215, amp=0.0140, turns=rnd.uniform(2.2, 2.7), m=26, sides=3, stand=0.013)
    # down her back
    for k in range(8):
        xb = -0.105 + 0.210 * k / 7; d, ro, top = root(180 - math.degrees(xb / 0.115 * 1.05))
        lock([(d.x * ro, 0.008 + d.y * ro, top), (d.x * (ro + 0.016), 0.010 + d.y * (ro + 0.016), 1.530), (xb * 1.12, 0.148 - 0.4 * abs(xb), 1.455), (xb * 1.18, 0.172 - 0.2 * abs(xb), 1.380),
              (xb * 1.15, 0.180, 1.310), (xb * 1.10, 0.182, 1.250 + 0.02 * (k % 3) - 0.012 * (k % 2))], r=0.0225, amp=0.0140, turns=rnd.uniform(2.3, 3.0), m=26, sides=3, stand=0.017)

def dress(Cage, XTRA, SHAPES, HV, hd, sw, body):
    """Everything over her head, into the cages MakeHero.py finishes. body: her smoothed fleece, as a bmesh."""
    bmesh.ops.recalc_face_normals(body, faces=body.faces); tree = BVHTree.FromBMesh(body)
    lens = Cage("GogglesLens", "FaceSkin"); lens.recalc = True
    for name, mat, make in (("Beanie", "Gear", lambda C: beanie(C, HV, hd, sw)), ("Goggles", "Gear", lambda C: goggles(C, lens, HV, hd, sw, SHAPES)), ("Ringlets", "FaceSkin", lambda C: ringlets(C, HV, tree))):
        C = Cage(name, mat); C.recalc = True; XTRA.append((C, "HeroHead")); make(C)
    XTRA.append((lens, "HeroHead"))
