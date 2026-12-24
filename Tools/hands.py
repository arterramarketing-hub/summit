# Everyone's hands (MakeHero.py): a palm that narrows to the wrist, four separate fingers of their own lengths with
# knuckles, a thumb growing out of its mound, nails; and the same hand in a glove. Built to its final shape (it isn't
# smoothed again), so a hand costs no more triangles than the old mitten did.
#
# The skeleton moves the four fingers together (its "Index" chain) and the thumb by itself, so every clip and grip works
# as it did: each finger bends at the same three places, and what tells them apart (how long, how spread, how far each
# hangs curled at rest) is in their shape.

import math
from mathutils import Vector

FWD = Vector((0, -1, 0))

# finger by finger, from the thumb's side: how far across the palm, how thick, how long past the knuckle, how curled at rest
FINGERS = ((0.0345, 0.0112, 0.084, 0.7), (0.0120, 0.0117, 0.094, 0.9), (-0.0110, 0.0112, 0.087, 1.15), (-0.0325, 0.0096, 0.068, 1.45))

def build(new_cage, swatch_uv, s, sd, points, skin, nail=None, glove=False, trim=None, wide=1.0, long=1.0):
    """One hand. new_cage(name, recalc) gives a cage to fill; points = (wrist, first knuckles, the forearm's direction)."""
    wr, kn, f = points
    a = (FWD - f * FWD.dot(f)).normalized()              # across the palm, toward the thumb
    p = f.cross(a).normalized()
    if p.x * s > 0: p = -p                               # out of the palm (toward the body, the arm hanging)
    H, TW = {sd + "Hand": 1}, {sd + "ForearmTwist": 0.5, sd + "Hand": 0.5}
    I = [sd + "Index" + n for n in ("Proximal", "Intermediate", "Distal")]
    T = [sd + "Thumb" + n for n in ("Proximal", "Intermediate", "Distal")]
    C = new_cage("Hand" + sd, True)
    uv = swatch_uv(skin)
    more = 0.0062 if glove else 0.0
    def tube(secs, n, flat=1.0, p_=2.0, across=None):
        """A closed tube through (centre, half width, half depth, weights); its last ring rounds off to a point."""
        rings = []
        for i, (c, w, d, wt) in enumerate(secs):
            t = (secs[min(i + 1, len(secs) - 1)][0] - secs[max(i - 1, 0)][0]).normalized()
            u = (across or a); u = (u - t * u.dot(t)).normalized(); v = t.cross(u)
            ring = []
            for k in range(n):
                th = 2 * math.pi * (k + 0.5) / n; cs, sn = math.cos(th), math.sin(th)
                ring.append(C.add(c + u * w * math.copysign(abs(cs) ** (2 / p_), cs) + v * d * math.copysign(abs(sn) ** (2 / p_), sn), wt, uv))
            rings.append(ring)
        for r0, r1 in zip(rings, rings[1:]): C.bridge(r0, r1)
        C.cap(rings[0][::-1], secs[0][0], secs[0][3], uv)
        t = (secs[-1][0] - secs[-2][0]).normalized()
        C.cap(rings[-1], secs[-1][0] + t * min(secs[-1][1], secs[-1][2]) * 0.55, secs[-1][3], uv)
        return rings
    # the palm: narrow at the wrist, widest under the knuckles, thinner toward the fingers
    G_ = 1.17 if glove else 1.0
    def at(d, side=0.0, out=0.0): return wr + f * d * long + a * side * wide * G_ + p * out
    tube([(at(-0.030), 0.0290 * wide + more, 0.0235 * wide + more, TW), (at(0.002), 0.0300 * wide + more, 0.0220 * wide + more, H),
          (at(0.022, 0.001), 0.0365 * wide * G_ + more, 0.0205 + more, H), (at(0.050, 0.0015), 0.0430 * wide * G_ + more, 0.0195 + more, H),
          (at(0.078, 0.001), 0.0455 * wide * G_ + more, 0.0170 + more, H), (at(0.097, 0.001), 0.0435 * wide * G_ + more, 0.0125 + more, H)], 14, p_=2.5)
    # the fingers: each from inside the palm; a knuckle standing up on the back where it starts, a little thicker at each joint
    tips = []
    for side, r, ln, hang in FINGERS:
        r = r * (0.92 + 0.08 * wide) * (wide ** 0.6) + more * 0.62
        ln = ln * long + (0.007 if glove else 0.0)
        spread = side * 0.16
        def on(d):       # along the finger, past the knuckle: it fans out a little, and hangs a little curled
            q = max(0.0, d) / 0.09
            return kn + f * d + a * ((side + spread * q) * wide * G_) + p * (0.0125 * hang * q * q - 0.0022 * (1 - min(1.0, q * 2)))
        half = lambda i: {I[i]: 0.5, I[i + 1]: 0.5}
        secs = [(on(-0.016), r * 0.95, r * 0.95, H), (on(0.001), r * 1.10, r * 1.14, {sd + "Hand": 0.55, I[0]: 0.45}), (on(0.018), r * 1.03, r * 1.02, {I[0]: 1}),
                (on(0.034), r * 1.00, r * 1.00, {I[0]: 0.85, I[1]: 0.15}), (on(0.041), r * 1.05, r * 1.05, half(0)), (on(0.049), r * 0.98, r * 0.97, {I[0]: 0.12, I[1]: 0.88})]
        if ln > 0.080: secs += [(on(0.069), r * 0.98, r * 0.97, half(1))]
        secs += [(on(ln - 0.010), r * 0.90, r * 0.86, {I[2]: 1}), (on(ln - 0.0025), r * 0.62, r * 0.58, {I[2]: 1})]
        tube(secs, 8)
        tips.append((on(ln - 0.0185), on(ln - 0.0035), r * 0.92, a, -p, {I[2]: 1}))
    # the thumb: out of its mound on the palm, two joints, a broad flat end
    tb = wr + f * 0.025 + FWD * 0.035
    td = (f * 0.45 + FWD * 0.75 + Vector((0, 0, -0.35))).normalized()
    tq = (f - td * f.dot(td)).normalized()                # across the thumb
    tr = (0.0138 + more * 0.8) * (0.85 + 0.15 * wide)
    lt = 0.5 + 0.5 * long
    def th(d, out=0.0): return tb + td * d * lt + p * out
    tube([(at(0.004, 0.012, 0.006), 0.0125 + more, 0.0135 + more, H), (at(0.026, 0.020, 0.0070), 0.0205 + more, 0.0175 + more, H),
          (th(0.004, 0.0035), 0.0185 + more, 0.0165 + more, {sd + "Hand": 0.55, T[0]: 0.45}), (th(0.022, 0.0010), tr * 1.04, tr, {T[0]: 1}),
          (th(0.035), tr * 1.08, tr * 1.02, {T[0]: 0.5, T[1]: 0.5}), (th(0.047), tr * 0.98, tr * 0.92, {T[1]: 1}), (th(0.060), tr * 1.06, tr * 0.92, {T[1]: 0.5, T[2]: 0.5}),
          (th(0.073), tr * 0.92, tr * 0.76, {T[2]: 1}), (th(0.081), tr * 0.62, tr * 0.52, {T[2]: 1})], 8, across=tq)
    back = td.cross(tq).normalized()
    if back.dot(p) > 0: back = -back
    tips.append((th(0.0655), th(0.0800), tr * 1.0, tq, back, {T[2]: 1}))
    if nail and not glove:
        # the nails: a small curved plate on the back of each end
        N = new_cage("Nails" + sd, False); nuv = swatch_uv(nail)
        for q0, q1, r, ac, bk, wt in tips:
            t = (q1 - q0).normalized(); up = (bk - t * bk.dot(t)).normalized(); rows = []
            for k, (w, h) in enumerate(((0.50, 0.99), (0.66, 0.985), (0.60, 0.88), (0.36, 0.66))):
                c = q0.lerp(q1, k / 3)
                rows.append([N.add(c + ac * r * w * x + up * (r * h * math.sqrt(max(0.0, 1 - (w * x) ** 2)) + 0.0007), wt, nuv) for x in (-1, 0, 1)])
            for r0, r1 in zip(rows, rows[1:]):
                for k in range(2):
                    fc = [r0[k], r0[k + 1], r1[k + 1], r1[k]]; v0, v1, v2 = [N.v[i] for i in fc[:3]]
                    if (v1 - v0).cross(v2 - v0).dot(up) < 0: fc.reverse()
                    N.face(*fc)
    if glove and trim:
        # a guard over the knuckles, in the cuff's colour
        N = new_cage("Guard" + sd, False); nuv = swatch_uv(trim); rows = []
        for d, lift, wt in ((0.052, 0.0002, H), (0.060, 0.0050, H), (0.082, 0.0062, H), (0.094, 0.0052, H), (0.101, 0.0006, H)):
            row = []
            for x in (-0.92, -0.80, -0.40, 0.0, 0.40, 0.80, 0.92):
                bump = 0.0012 * math.cos(x * 4 * math.pi) if abs(x) < 0.9 else -0.0040
                w = 0.0440 * wide * G_ + more + 0.0006; h = (0.0195 - 0.0035 * max(0.0, (d - 0.05) / 0.05) + more) * (1 - abs(x) ** 2.6) ** (1 / 2.6)
                row.append(N.add(at(d, 0.001) + a * w * x - p * (h + lift + bump), wt, nuv))
            rows.append(row)
        for r0, r1 in zip(rows, rows[1:]):
            for k in range(6):
                fc = [r0[k], r0[k + 1], r1[k + 1], r1[k]]; v0, v1, v2 = [N.v[i] for i in fc[:3]]
                if (v1 - v0).cross(v2 - v0).dot(p) > 0: fc.reverse()
                N.face(*fc)
