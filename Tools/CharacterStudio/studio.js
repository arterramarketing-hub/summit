'use strict';
// Vertigo character studio. Draws the characters exported from the game (StudioExport.cs), lets parts be tapped, reshaped,
// recoloured, kept or commented on, and saves it all for Claude to build into the Blender models.
const $ = s => document.querySelector(s), el = (t, p = {}, ...k) => { const e = Object.assign(document.createElement(t), p); e.append(...k); return e; };
const WHO = [['val', 'Val'], ['breanna', 'Breanna'], ['paul', 'Paul'], ['alyssa', 'Alyssa'], ['nicholas', 'Nicholas'], ['rider', 'Rider (him)'], ['riderf', 'Rider (her)']];
const NAME = Object.fromEntries(WHO);

// where the eyes are on each (metres, as exported), and how far below them the nose, moustache, mouth and chin sit
const FACE = {
  val: { r: [-.0315, 1.577, .171], l: [.0635, 1.584, .141], w: .112, nose: -.05, tache: -.084, mouth: -.104, chin: -.148 },
  breanna: { r: [-.0367, 1.5821, .1560], l: [.0462, 1.5889, .1262], w: .094, nose: -.04, tache: -.074, mouth: -.082, chin: -.13 },
  paul: { r: [-.0465, 1.5855, .1537], l: [.0357, 1.5924, .1227], w: .1044, nose: -.0475, tache: -.082, mouth: -.1, chin: -.16 },
  alyssa: { r: [-.0517, 1.4751, .1229], l: [.0242, 1.4774, .1114], w: .0943, nose: -.0414, tache: -.0735, mouth: -.0846, chin: -.1287 },
  nicholas: { r: [-.0512, 1.5794, .1588], l: [.0239, 1.5867, .1289], w: .0952, nose: -.0417, tache: -.0792, mouth: -.09, chin: -.1473 },
};

// parts: name, sliders (key, label, what less and more mean), camera
const S = (k, label, less, more) => ({ k, label, less, more });
const PARTS = {
  face: { n: 'Cheeks and jaw', v: 'Face', s: [S('faceW', 'Face width', 'thinner', 'wider'), S('jawW', 'Jaw width', 'narrower', 'wider'), S('cheek', 'Cheeks', 'flatter', 'fuller'), S('faceL', 'Face length', 'shorter', 'longer'), S('chin', 'Chin', 'further back', 'further out'), S('headS', 'Whole head', 'smaller', 'bigger')] },
  brows: { n: 'Forehead and brows', v: 'Face', s: [S('browH', 'Brow height', 'lower', 'higher'), S('browS', 'Brow size', 'smaller', 'bigger'), S('headS', 'Whole head', 'smaller', 'bigger')] },
  eyes: { n: 'Eyes', v: 'Face', s: [S('eyeS', 'Eye size', 'smaller', 'bigger'), S('eyeGap', 'Spacing', 'closer together', 'further apart'), S('eyeH', 'Height', 'lower', 'higher')] },
  nose: { n: 'Nose', v: 'Face', s: [S('noseS', 'Nose size', 'smaller', 'bigger'), S('noseW', 'Width', 'narrower', 'wider'), S('noseO', 'Sticks out', 'less', 'more'), S('noseH', 'Height', 'lower', 'higher')] },
  tache: { n: 'Moustache', v: 'Face', s: [S('tacheS', 'Moustache size', 'smaller', 'bigger'), S('tacheH', 'Height', 'lower', 'higher')] },
  mouth: { n: 'Mouth', v: 'Face', s: [S('mouthW', 'Mouth width', 'narrower', 'wider'), S('mouthF', 'Lips', 'thinner', 'fuller'), S('mouthH', 'Height', 'lower', 'higher'), S('smile', 'Smile', 'less', 'more')] },
  ears: { n: 'Ears', v: 'Face', s: [S('earS', 'Ear size', 'smaller', 'bigger'), S('earO', 'Stick out', 'less', 'more')] },
  jewel: { n: 'Earrings', v: 'Face', s: [S('jewelS', 'Size', 'smaller', 'bigger')] },
  chain: { n: 'Chain', v: 'Face', s: [S('chainS', 'Size', 'smaller', 'bigger')] },
  neck: { n: 'Neck', v: 'Face', s: [S('neckW', 'Neck', 'thinner', 'thicker')] },
  hair: { n: 'Hair', v: 'Face', s: [S('hairV', 'Volume', 'less', 'more'), S('hairH', 'Height', 'flatter', 'taller')] },
  fade: { n: 'Faded sides', v: 'Side', s: [] },
  beanie: { n: 'Beanie', v: 'Face', s: [S('hatS', 'Size', 'smaller', 'bigger'), S('hatH', 'Sits', 'lower', 'higher')] },
  helmet: { n: 'Helmet', v: 'Face', s: [S('hatS', 'Size', 'smaller', 'bigger'), S('hatH', 'Sits', 'lower', 'higher')] },
  goggles: { n: 'Goggles', v: 'Face', s: [S('gogS', 'Size', 'smaller', 'bigger'), S('gogH', 'Sit', 'lower', 'higher')] },
  gaiter: { n: 'Neck warmer', v: 'Face', s: [S('gaiterS', 'Size', 'slimmer', 'chunkier')] },
  collar: { n: 'Collar', v: 'Face', s: [S('collarS', 'Size', 'smaller', 'bigger')] },
  top: { n: 'Jacket', v: 'Front', s: [S('puff', 'Puffiness', 'slimmer', 'puffier'), S('belly', 'Body width', 'slimmer', 'wider'), S('shoulder', 'Shoulders', 'narrower', 'broader'), S('sleeve', 'Sleeves', 'slimmer', 'baggier'), S('tall', 'Overall height', 'shorter', 'taller')] },
  cream: { n: 'Cream half and pocket', v: 'Front', s: [S('belly', 'Body width', 'slimmer', 'wider'), S('puff', 'Puffiness', 'slimmer', 'puffier')] },
  logo: { n: 'Mountain logo', v: 'Chest', s: [S('logoS', 'Logo size', 'smaller', 'bigger'), S('logoH', 'Height', 'lower', 'higher')] },
  pack: { n: 'Backpack', v: 'Back', s: [S('packS', 'Size', 'smaller', 'bigger')] },
  hands: { n: 'Hands', v: 'Hands', s: [S('handS', 'Hand size', 'smaller', 'bigger'), S('handW', 'Fingers', 'thinner', 'chunkier')] },
  nails: { n: 'Nails', v: 'Hands', s: [] },
  legs: { n: 'Trousers', v: 'Front', s: [S('legW', 'Legs', 'slimmer', 'baggier'), S('legL', 'Leg length', 'shorter', 'longer')] },
  feet: { n: 'Shoes', v: 'Feet', s: [S('footS', 'Size', 'smaller', 'bigger')] },
};
const RENAME = {
  val: { top: 'Sweater', legs: 'Pyjama trousers', feet: 'Sneakers', jewel: 'Ear studs' }, breanna: { top: 'Fleece', feet: 'Slipper boots' },
  paul: { feet: 'Ski boots', collar: 'Turtleneck' }, alyssa: { top: 'Hoodie', feet: 'Slipper boots', hands: 'Gloves', hair: 'Hair and plaits' },
  nicholas: { feet: 'Snowboard boots' },
  rider: { hands: 'Gloves', feet: 'Boots' }, riderf: { hands: 'Gloves', feet: 'Boots' },
};
// the sculpted heads come in loose pieces: which part a piece is, by how many triangles it has (what's left is the head itself)
const HEAD = {
  val: { ears: [210], hair: [352, 100, 36], brows: [40], eyes: [140, 126, 20] },
  breanna: { ears: [50], goggles: [238], hair: [780, 276, 171, 156, 147, 76], brows: [40], eyes: [140, 126, 20] },
  paul: { ears: [210], hair: [308, 60, 30, 24], brows: [40], eyes: [140, 126, 20] },
  alyssa: { hair: [480, 440, 72, 50], beanie: [2000], eyes: [196, 112] },
  nicholas: { ears: [210], hair: [104, 96, 80, 72], beanie: [1160], brows: [64], eyes: [168, 126, 24] },
};
const CHIPS = ['Bigger', 'Smaller', 'Funnier', 'More like the real person', 'Simpler', 'More detail', 'Different style'];
// the game palette's places (Tools/MakeHero.py PAL): which part each colour belongs to, and what to call it
const CELL = {
  0: ['neck', 'Skin', 1], 1: ['helmet', 'Shell'], 2: ['goggles', 'Frame'], 3: ['goggles', 'Lens'], 4: ['hands', 'Glove'], 5: ['hands', 'Cuff'], 6: ['feet', 'Boot'], 7: ['feet', 'Sole'], 8: ['feet', 'Strap'],
  11: ['helmet', 'Vents'], 16: ['pack', 'Pack'], 17: ['pack', 'Sides'], 18: ['pack', 'Accent'], 19: ['top', 'Trim'], 20: ['top', 'Zip'], 21: ['gaiter', 'Fabric'], 22: ['gaiter', 'Band'], 23: ['helmet', 'Strap'],
  24: ['hands', 'Skin', 1], 27: ['feet', 'Shoe'], 28: ['feet', 'Trim'], 29: ['eyes', 'Pupil'], 30: ['chain', 'Metal'], 31: ['top', 'Stitching'], 32: ['eyes', 'White'], 34: ['mouth', 'Lips'], 35: ['hands', 'Skin', 1], 36: ['hair', 'Hair'], 37: ['eyes', 'Iris'],
  38: ['mouth', 'Lips'], 41: ['feet', 'Boot'], 42: ['feet', 'Sole'], 43: ['logo', 'Mountain'], 44: ['hands', 'Skin', 1], 45: ['hair', 'Hair'], 46: ['beanie', 'Knit'], 47: ['feet', 'Boot'], 48: ['feet', 'Buckles'], 49: ['beanie', 'Knit'],
  26: ['goggles', 'Lens'], 39: ['hands', 'Skin', 1], 54: ['goggles', 'Lens'], 50: ['goggles', 'Frame'], 51: ['goggles', 'Lens'], 52: ['goggles', 'Strap'], 55: ['neck', 'Skin', 1], 56: ['beanie', 'Knit'], 57: ['goggles', 'Lens'], 58: ['mouth', 'Lips'], 59: ['collar', 'Lining'],
};
function cellPart(id, mesh, c, y) {
  if (mesh === 'HeroHead') {
    if (c === 8) return ['goggles', 'Strap'];
    if (c === 20) return ['jewel', 'Stud'];
    if (c === 30) return id === 'val' ? ['chain', 'Metal'] : ['jewel', 'Metal'];
    if (c === 24 || c === 35 || c === 39 || c === 44) return ['neck', 'Skin', 1];
    if (c === 59 && FACE[id]) return ['goggles', 'Foam'];
  }
  if (mesh === 'HeroHands' && (c === 38 || (c === 35 && id !== 'breanna'))) return ['nails', 'Nails'];
  if (mesh === 'HeroGear' && FACE[id] && id !== 'val' && [2, 8, 10, 28, 46, 50].includes(c)) return y < .45 ? ['feet', 'Trim'] : ['top', c === 46 || c === 50 ? 'Zip' : 'Piping'];
  if (mesh === 'HeroGear') { if (c === 24) return ['neck', 'Skin', 1]; if (c === 29) return ['top', 'Snaps']; if (c === 32) return ['logo', 'Lettering']; }
  return CELL[c] || ['top', 'Trim'];
}
const SUB = { Jacket: ['top', 'Fabric'], FleeceBlue: ['top', 'Fabric'], Pants: ['legs', 'Fabric'], PantsPrint: ['legs', 'Print'], Knit: ['collar', 'Knit'], Hoodie: ['collar', 'Hood'] };

// ------------------------------------------------------------------ small maths
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const unit = a => { const l = Math.hypot(...a) || 1; return a.map(x => x / l); }, clamp = (x, a, b) => Math.min(b, Math.max(a, x)), sm = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };
const lin = c => c <= .04045 ? c / 12.92 : Math.pow((c + .055) / 1.055, 2.4), hex = c => '#' + c.slice(0, 3).map(x => Math.round(clamp(x, 0, 1) * 255).toString(16).padStart(2, '0')).join(''), unhex = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16) / 255);
const mul = (a, b) => { const o = new Float32Array(16); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) { let s = 0; for (let k = 0; k < 4; k++) s += a[k * 4 + r] * b[c * 4 + k]; o[c * 4 + r] = s; } return o; };
const look = (e, t) => { const z = unit(sub(e, t)), x = unit(cross([0, 1, 0], z)), y = cross(z, x); return new Float32Array([x[0], y[0], z[0], 0, x[1], y[1], z[1], 0, x[2], y[2], z[2], 0, -dot(x, e), -dot(y, e), -dot(z, e), 1]); };
const persp = (f, a, n, r) => { const t = 1 / Math.tan(f / 2); return new Float32Array([t / a, 0, 0, 0, 0, t, 0, 0, 0, 0, (r + n) / (n - r), -1, 0, 0, 2 * r * n / (n - r), 0]); };
const ortho = (s, n, f) => new Float32Array([1 / s, 0, 0, 0, 0, 1 / s, 0, 0, 0, 0, -2 / (f - n), 0, 0, 0, -(f + n) / (f - n), 1]);

// ------------------------------------------------------------------ a character
async function loadChar(id, v) {
  const [j, buf] = await Promise.all([fetch(`/data/${id}.json?${v}`).then(r => { if (!r.ok) throw Error('missing'); return r.json(); }), fetch(`/data/${id}.bin?${v}`).then(r => r.arrayBuffer())]);
  const ch = { id, bones: Object.fromEntries(j.bones.map((b, i) => [b.name, { i, at: b.at }])), parts: [], swatches: {}, draws: [] };
  const nv = j.meshes.reduce((s, m) => s + m.verts, 0); let ni = 0; j.meshes.forEach(m => m.subs.forEach(s => ni += s.count));
  ch.nv = nv; ch.ni = ni;
  const P = ch.P = new Float32Array(nv * 3), N = new Float32Array(nv * 3), U = new Float32Array(nv * 2), W = new Float32Array(nv * 4), J = new Uint8Array(nv * 4);
  ch.idx = new Uint32Array(ni); ch.vpart = new Uint8Array(nv); ch.tpart = new Uint8Array(ni / 3); ch.tsw = new Uint8Array(ni / 3); ch.skin = new Uint8Array(ni / 3);
  const f = FACE[id]; if (f) { const X = unit(sub(f.l, f.r)), Z = unit(cross(X, [0, 1, 0])), Y = cross(Z, X); ch.fr = { ...f, o: f.r.map((a, i) => (a + f.l[i]) / 2), X, Y, Z, eye: Math.hypot(...sub(f.l, f.r)) / 2 }; }
  const partOf = p => { let i = ch.parts.indexOf(p); if (i < 0) { i = ch.parts.length; ch.parts.push(p); } return i; }, sws = []; ch.sws = sws;
  const swatch = (part, label, color, extra) => { const key = part + '/' + label; let i = sws.findIndex(s => s.key === key); if (i < 0) { i = sws.length; sws.push({ key, part, label, color, ...extra }); } return i; };
  let vo = 0, io = 0; const dv = new DataView(buf);
  for (const m of j.meshes) {
    for (let i = 0; i < m.verts; i++) {
      const o = m.offset + i * 52, k = vo + i;
      for (let a = 0; a < 3; a++) { P[k * 3 + a] = dv.getFloat32(o + a * 4, true); N[k * 3 + a] = dv.getFloat32(o + 12 + a * 4, true); }
      U[k * 2] = dv.getFloat32(o + 24, true); U[k * 2 + 1] = dv.getFloat32(o + 28, true);
      for (let a = 0; a < 4; a++) { W[k * 4 + a] = dv.getFloat32(o + 32 + a * 4, true); J[k * 4 + a] = dv.getUint8(o + 48 + a); }
    }
    for (const s of m.subs) {
      const T = new Uint32Array(buf, s.offset, s.count);
      const comp = s.name === 'FaceSkin' ? pieces(T, P, vo) : null;
      ch.draws.push({ first: io, count: s.count, tex: s.tex });
      for (let t = 0; t < s.count; t += 3) {
        const a = T[t] + vo, b = T[t + 1] + vo, c = T[t + 2] + vo; let part, sw;
        if (s.gear) {
          const cell = Math.floor((U[a * 2 + 1] + U[b * 2 + 1] + U[c * 2 + 1]) / 3 * 8) * 8 + Math.floor((U[a * 2] + U[b * 2] + U[c * 2]) / 3 * 8), d = cellPart(id, m.name, cell, P[a * 3 + 1]), pc = j.palette[cell] || [1, 1, 1, .2];
          part = d[0]; let lb = d[1]; if (part === 'hair' && !HEAD[id]) { const [x, y, z] = local(ch.fr, ...[0, 1, 2].map(k => (P[a * 3 + k] + P[b * 3 + k] + P[c * 3 + k]) / 3)); if (z > -.05 && Math.abs(x) < .068) { if (y > .01 && y < .05) { part = 'brows'; lb = 'Brows'; } else if (y > -.02 && y <= .01) { part = 'eyes'; lb = 'Lashes'; } else if (id === 'paul' && Math.abs(x) < .04 && y > -.1 && y <= -.02) { part = 'tache'; lb = 'Moustache'; } } }
          sw = swatch(part, lb, pc, { smooth: pc[3], fuzz: 0, skin: !!d[2] });
        } else if (comp) {
          part = facePiece(ch, comp[t / 3], P, a, b, c); ch.skin[io / 3] = comp[t / 3] > 2500 ? 1 : 0; sw = swatch('face', 'Skin', [1, 1, 1], { smooth: s.smooth, fuzz: 0, tex: 1, skin: true });
          if (part === 'hair' || part === 'fade') sw = swatch('hair', 'Hair', [1, 1, 1], { smooth: .1, fuzz: 0, tex: 1 });
          if (part === 'beanie') sw = swatch('beanie', 'Knit', [1, 1, 1], { smooth: .05, fuzz: 0, tex: 1 });
          if (part === 'goggles') sw = swatch('goggles', 'Mirror', [1, 1, 1], { smooth: .85, fuzz: 0, tex: 1 });
        } else {
          const d = SUB[s.name] || (s.name === 'FleeceWhite' ? (id === 'val' ? ['cream', 'Fabric'] : ['top', 'Fabric']) : ['top', 'Fabric']);
          part = d[0]; sw = swatch(part, d[1], s.color, { smooth: s.smooth, fuzz: s.fuzz, tex: s.tex ? 1 : 0 });
        }
        const pi = partOf(part); ch.idx[io] = a; ch.idx[io + 1] = b; ch.idx[io + 2] = c; ch.vpart[a] = ch.vpart[b] = ch.vpart[c] = pi; ch.tpart[io / 3] = pi; ch.tsw[io / 3] = sw; io += 3;
      }
    }
    vo += m.verts;
  }
  if (ch.fr) ['face', 'brows', 'eyes', 'nose', 'mouth'].forEach(partOf);
  // how much each group of bones holds each point
  const names = Object.keys(ch.bones), grp = re => { const on = new Uint8Array(256); names.forEach(n => { if (re.test(n)) on[ch.bones[n].i] = 1; }); const o = new Float32Array(nv); for (let i = 0; i < nv * 4; i++) if (on[J[i]]) o[i >> 2] += W[i]; return o; };
  ch.g = { head: grp(/^(Head|Hood)$/), neck: grp(/^Neck$/), torso: grp(/^(Hips|Spine|Chest|UpperChest|Backpack)$/), sh: grp(/Shoulder$/) };
  for (const s of ['Left', 'Right']) { ch.g[s + 'arm'] = grp(new RegExp('^' + s + '(UpperArm|LowerArm|ForearmTwist)$')); ch.g[s + 'hand'] = grp(new RegExp('^' + s + '(Hand|Index|Thumb)')); ch.g[s + 'fing'] = grp(new RegExp('^' + s + '(Index|Thumb)')); ch.g[s + 'leg'] = grp(new RegExp('^' + s + '(UpperLeg|LowerLeg)$')); ch.g[s + 'foot'] = grp(new RegExp('^' + s + '(Foot|Toes)$')); }
  // the middle of each part, for scaling it
  ch.mid = ch.parts.map((_, k) => { const lo = [9, 9, 9], hi = [-9, -9, -9]; for (let i = 0; i < nv; i++) if (ch.vpart[i] === k) for (let a = 0; a < 3; a++) { lo[a] = Math.min(lo[a], P[i * 3 + a]); hi[a] = Math.max(hi[a], P[i * 3 + a]); } return { c: lo.map((x, a) => (x + hi[a]) / 2), lo, hi }; });
  ch.N = N; ch.U = U; ch.D = new Float32Array(P);
  const order = Object.keys(PARTS); ch.shown = [...ch.parts].sort((a, b) => order.indexOf(a) - order.indexOf(b));
  if (id === 'rider' || id === 'riderf') ch.shown = ch.shown.filter(p => p !== 'neck');
  gpu(ch); return ch;
}
// the face mesh comes in loose pieces (ears, eyelids, each curl): which piece each triangle is in, and how big it is
function pieces(T, P, vo) {
  const at = new Map(), w = new Map(), par = [];
  const id = v => { let k = w.get(v); if (k === undefined) { const o = (v + vo) * 3, s = P[o].toFixed(5) + ',' + P[o + 1].toFixed(5) + ',' + P[o + 2].toFixed(5); k = at.get(s); if (k === undefined) { k = par.length; par.push(k); at.set(s, k); } w.set(v, k); } return k; };
  const find = a => { while (par[a] !== a) a = par[a] = par[par[a]]; return a; };
  for (let t = 0; t < T.length; t += 3) { const a = find(id(T[t])); par[find(id(T[t + 1]))] = a; par[find(id(T[t + 2]))] = a; }
  const n = new Map(), r = []; for (let t = 0; t < T.length; t += 3) { const a = find(id(T[t])); r.push(a); n.set(a, (n.get(a) || 0) + 1); }
  return r.map(a => n.get(a));
}
function local(fr, x, y, z) { const d = [x - fr.o[0], y - fr.o[1], z - fr.o[2]]; return [dot(d, fr.X), dot(d, fr.Y), dot(d, fr.Z)]; }
function region(ch, x, y, z) {
  const fr = ch.fr, [a, b, c] = local(fr, x, y, z), k = fr.w / .078, A = Math.abs(a);
  if (c < -.05 * k && b < fr.chin + .05) return 'neck';
  if (b < fr.chin - .012) return 'neck';
  if (ch.id === 'val' && c < -.07 * k && b > -.06) return 'fade';
  if (Math.abs(A - fr.eye) < .026 && Math.abs(b) < .015) return 'eyes';
  if (A < .017 * k && b > fr.nose - .014 * k && b < -.008) return 'nose';
  if ((ch.id === 'val' || ch.id === 'paul' || ch.id === 'nicholas') && A < .034 * k && Math.abs(b - fr.tache) < .0085 * k) return 'tache';
  if (A < .032 * k && Math.abs(b - fr.mouth) < .011 * k) return 'mouth';
  return b > .012 ? 'brows' : 'face';
}
function facePiece(ch, size, P, a, b, c) {
  const m = k => (P[a * 3 + k] + P[b * 3 + k] + P[c * 3 + k]) / 3, H = HEAD[ch.id];
  if (size === 48 && ch.id === 'alyssa') return local(ch.fr, m(0), m(1), m(2))[1] < .03 ? 'eyes' : 'hair';
  if (size < 2500) for (const p in H) if (H[p].includes(size)) return p;
; return region(ch, m(0), m(1), m(2));
}

// ------------------------------------------------------------------ the sliders, on the points
const FACEPARTS = new Set(['face', 'brows', 'eyes', 'nose', 'tache', 'mouth', 'ears', 'jewel', 'neck', 'hair', 'fade']);
function reshape(ch, sl) {
  const { P, D, nv, g, vpart, parts, bones: B, fr } = ch, v = (k, less = 1) => { const x = (sl[k] || 0) / 100; return x < 0 ? x * less : x; }, any = Object.values(sl).some(x => x);
  if (!any) { D.set(P); return; }
  const mid = p => ch.mid[parts.indexOf(p)], hd = B.Head.at, hip = B.Hips.at, isFace = parts.map(p => FACEPARTS.has(p));
  const G = (x, y, z, r) => Math.exp(-(x * x + y * y + z * z) / (r * r)), seg = (p, a, b) => { const d = sub(b, a), t = clamp(dot(sub(p, a), d) / dot(d, d), 0, 1); return [a[0] + d[0] * t, a[1] + d[1] * t, a[2] + d[2] * t]; };
  const earMid = {}; if (fr && mid('ears')) for (const s of [-1, 1]) { let n = 0; const c = [0, 0, 0], e = parts.indexOf('ears'); for (let i = 0; i < nv; i++) if (vpart[i] === e && Math.sign(local(fr, P[i * 3], P[i * 3 + 1], P[i * 3 + 2])[0]) === s) { n++; for (let a = 0; a < 3; a++) c[a] += P[i * 3 + a]; } earMid[s] = local(fr, ...c.map(x => x / n)); }
  const lift = v('legL') * .2 * hip[1], grow = 1 + v('tall') * .15;
  for (let i = 0; i < nv; i++) {
    let p = [P[i * 3], P[i * 3 + 1], P[i * 3 + 2]]; const n = [ch.N[i * 3], ch.N[i * 3 + 1], ch.N[i * 3 + 2]], part = parts[vpart[i]];
    const zoom = (c, k) => { p = [c[0] + (p[0] - c[0]) * k, c[1] + (p[1] - c[1]) * k, c[2] + (p[2] - c[2]) * k]; };
    const h = g.head[i] + g.neck[i];
    if (fr && isFace[vpart[i]] && h > .2) {
      let [a, b, c] = local(fr, ...p); const k = fr.w / .078, s = a < 0 ? -1 : 1, a0 = a, b0 = b, c0 = c, front = sm(-.09 * k, .0, c), low = sm(fr.chin - .05, fr.chin, b);
      if (part !== 'neck') {
        a *= 1 + v('faceW') * .24 * low; if (part !== 'hair') a *= 1 + v('jawW') * .34 * low * (1 - sm(fr.mouth, .0, b));
        const ck = G(Math.abs(a0) - .62 * fr.w, b0 + .045 * k, (c0 + .03 * k) * .7, .04 * k) * v('cheek') * .022 * k; a += s * ck; c += ck * .6;
        if (b0 < 0 && part !== 'hair') b += b0 * .32 * v('faceL') * low;
        const ch2 = G(a0 * .8, b0 - fr.chin - .012, 0, .03 * k) * front * v('chin') * .026; c += ch2;
      }
      const at = (x, y, r) => part === 'hair' || part === 'fade' ? 0 : G(a0 - x, b0 - y, c0 < -.045 * k ? .2 : 0, r);
      const eg = at(s * fr.eye, 0, .027), es = v('eyeS') * .55 * eg; a += (a0 - s * fr.eye) * es + s * v('eyeGap') * .014 * eg; b += b0 * es + v('eyeH') * .016 * eg;
      const bg = Math.exp(-(((b0 - .026) / .016) ** 2)) * (Math.abs(a0) < .8 * fr.w && c0 > -.05 * k && part !== 'hair' ? 1 : 0); b += v('browH') * .014 * bg + (b0 - .026) * v('browS') * .6 * bg;
      const ny = fr.nose + .006, ng = at(0, ny, .026 * k) * (part === 'nose' ? 1 : .8), ns = v('noseS') * .5 * ng; a += a0 * (ns + v('noseW') * .6 * ng); b += (b0 - ny) * ns + v('noseH') * .014 * ng; c += Math.max(0, c0 + .012) * ns + v('noseO') * .024 * ng;
      const tg = Math.exp(-((a0 / (.045 * k)) ** 2) - (((b0 - fr.tache) / (.011 * k)) ** 2)) * (c0 > -.05 * k ? 1 : 0); a += a0 * v('tacheS') * .4 * tg; b += (b0 - fr.tache) * v('tacheS') * .7 * tg + v('tacheH') * .01 * tg;
      const mg = Math.exp(-((a0 / (.045 * k)) ** 2) - (((b0 - fr.mouth) / (.014 * k)) ** 2)) * (c0 > -.05 * k ? 1 : 0); a += a0 * v('mouthW') * .5 * mg; b += (b0 - fr.mouth) * v('mouthF') * .7 * mg + v('mouthH') * .012 * mg + v('smile') * 34 * a0 * a0 / k * mg * Math.exp(-Math.abs(a0) / .06);
      if (part === 'ears' || part === 'jewel') { const e = earMid[s]; if (e) { const q = 1 + v('earS') * .6, o = 1 + v('jewelS') * .8; if (part === 'ears') { a = e[0] + (a - e[0]) * q; b = e[1] + (b - e[1]) * q; c = e[2] + (c - e[2]) * q; } else if (mid('jewel')) { const jl = local(fr, mid('jewel').c[0], mid('jewel').c[1], mid('jewel').c[2]); b = jl[1] + (b - jl[1]) * o; } a += s * v('earO') * .009; } }
      if (part === 'hair') { const hc = [0, .03 * k, -.09 * k], q = 1 + v('hairV') * (v('hairV') < 0 ? .07 : .3) * (c0 > .0 && b0 < .03 ? .3 : 1) * (ch.id === 'val' ? 1 : 1 - sm(-.03, .02, b0)); a = hc[0] + (a - hc[0]) * q; b = hc[1] + (b - hc[1]) * q; c = hc[2] + (c - hc[2]) * q; if (b0 > .03 && ch.id === 'val') b += (b0 - .03) * v('hairH') * (v('hairH') < 0 ? .16 : .6); }
      if (part === 'neck') { const nc = local(fr, ...B.Neck.at), w = 1 + v('neckW') * .2 * sm(fr.chin + .03, fr.chin - .03, b0); a = nc[0] + (a - nc[0]) * w; c = nc[2] + (c - nc[2]) * w; }
      p = [0, 1, 2].map(q => fr.o[q] + fr.X[q] * a + fr.Y[q] * b + fr.Z[q] * c);
    }
    const hat = part === 'goggles' && FACE[ch.id] && parts.includes('beanie') ? 'beanie' : part;   // (goggles pushed up on a beanie go with it)
    if (hat === 'beanie' || hat === 'helmet') { const m = mid(hat); zoom([m.c[0], m.lo[1], m.c[2]], 1 + v('hatS', .3) * .3); p[1] += v('hatH') * .05; }
    if (part === 'goggles') { zoom([mid(part).c[0], mid(part).c[1], hd[2] + .03], 1 + v('gogS', .35) * .25); p[1] += v('gogH') * .025; }
    if (part === 'gaiter' || part === 'chain' || part === 'collar') { const m = mid(part).c, q = 1 + v(part + 'S', .4) * (part === 'collar' ? .16 : .35); p[0] = m[0] + (p[0] - m[0]) * q; p[2] = m[2] + (p[2] - m[2]) * q; if (part === 'collar') p[1] = mid(part).lo[1] + (p[1] - mid(part).lo[1]) * q; }
    if (h > .02) { const q = 1 + v('headS') * .35 * Math.min(1, g.head[i]); zoom([hd[0], hd[1] - .02, hd[2]], q); }
    const cloth = part === 'top' || part === 'cream' || part === 'logo' || part === 'pack', t = g.torso[i] + g.sh[i];
    if (cloth) { const pf = v('puff', .28) * .035; for (let a = 0; a < 3; a++) p[a] += n[a] * (part === 'top' || part === 'cream' ? pf : 0); if (part === 'logo') p[2] += pf; }
    if (t > .01) { const w = 1 + v('belly') * .3 * t * (1 - .75 * sm(1.15, 1.42, P[i * 3 + 1])) * (part === 'legs' ? sm(.75, .98, P[i * 3 + 1]) : 1); p[0] = hip[0] + (p[0] - hip[0]) * w; p[2] = hip[2] + (p[2] - hip[2]) * w; }
    for (const side of ['Left', 'Right']) {
      const sg = side === 'Left' ? 1 : -1, arm = g[side + 'arm'][i], hand = g[side + 'hand'][i], leg = g[side + 'leg'][i], foot = g[side + 'foot'][i];
      if (arm + hand + leg + foot < .01) continue;
      if (arm > .01 && part === 'top') { const c1 = P[i * 3 + 1] > B[side + 'LowerArm'].at[1] ? seg(p, B[side + 'UpperArm'].at, B[side + 'LowerArm'].at) : seg(p, B[side + 'LowerArm'].at, B[side + 'Hand'].at), q = v('sleeve') * .45 * arm; for (let a = 0; a < 3; a++) p[a] += (p[a] - c1[a]) * q; }
      p[0] += sg * (arm + hand) * v('belly') * .03;
      if (hand > .01 && (part === 'hands' || part === 'nails')) { const w = B[side + 'Hand'].at, q = 1 + v('handS', .6) * .5 * hand; const fk = v('handW') * .006 * g[side + 'fing'][i]; for (let a = 0; a < 3; a++) p[a] += n[a] * fk; zoom(w, q); }
      if (leg > .01 && part === 'legs') { const y = P[i * 3 + 1], c1 = y > B[side + 'LowerLeg'].at[1] ? seg(p, B[side + 'UpperLeg'].at, B[side + 'LowerLeg'].at) : seg(p, B[side + 'LowerLeg'].at, B[side + 'Foot'].at), q = v('legW', .6) * .4 * leg; p[0] += (p[0] - c1[0]) * q; p[2] += (p[2] - c1[2]) * q; }
      if (foot > .01 && part === 'feet') { const f = B[side + 'Foot'].at; zoom([f[0], 0, f[2]], 1 + v('footS', .6) * .45 * foot); }
    }
    const arms = g.Leftarm[i] + g.Lefthand[i] - g.Rightarm[i] - g.Righthand[i]; p[0] += v('shoulder') * .045 * (arms + (cloth ? clamp((P[i * 3] - hip[0]) / .16, -1, 1) * t * sm(1.1, 1.3, P[i * 3 + 1]) : 0));
    if (part === 'logo') { const m = mid('logo').c, q = 1 + v('logoS') * .7; p[0] = m[0] + (p[0] - m[0]) * q; p[1] = m[1] + (p[1] - m[1]) * q + v('logoH') * .06; p[2] += Math.max(0, v('logoS')) * .008; }
    if (part === 'pack') { const m = mid('pack'); zoom([m.c[0], m.c[1], m.hi[2] - .2], 1 + v('packS') * .4); }
    if (lift) { const L = g.Leftleg[i] + g.Rightleg[i] + g.Leftfoot[i] + g.Rightfoot[i], y = P[i * 3 + 1]; p[1] += (1 - L) * lift + L * lift * clamp((y - .1) / (hip[1] - .1), 0, 1); }
    D[i * 3] = p[0] * grow; D[i * 3 + 1] = p[1] * grow; D[i * 3 + 2] = p[2] * grow;
  }
}

// ------------------------------------------------------------------ drawing
const cv = $('#gl'), gl = cv.getContext('webgl2', { antialias: true, preserveDrawingBuffer: true });
const VS = `#version 300 es
in vec3 p,n;in vec2 u;in vec3 c;in vec4 m;uniform mat4 V,L;out vec3 P,N,C;out vec2 U;out vec4 M,Q;void main(){P=p;N=n;C=c;U=u;M=m;Q=L*vec4(p,1.);gl_Position=V*vec4(p,1.);}`;
const FS = `#version 300 es
precision highp float;precision highp sampler2DShadow;in vec3 P,N,C;in vec2 U;in vec4 M,Q;uniform sampler2D T;uniform sampler2DShadow S;uniform vec3 E;uniform float tex,sel,hov,pulse,floorOn;uniform vec4 b1,b2;out vec4 o;
float sh(vec3 n){vec3 q=Q.xyz*.5+.5;q.z-=.0022;float s=0.;for(int x=-2;x<=2;x++)for(int y=-2;y<=2;y++)s+=texture(S,vec3(q.xy+vec2(x,y)*.00085,q.z));return s/25.;}
vec3 aces(vec3 x){return clamp((x*(2.51*x+.03))/(x*(2.43*x+.59)+.14),0.,1.);}
void main(){vec3 n=normalize(N),v=normalize(E-P),l=normalize(vec3(.55,.95,.75)),a=C;if(!gl_FrontFacing)n=-n;
if(floorOn>.5){float d=length(P.xz);float s=sh(vec3(0,1,0));float k=.5+.5*s;vec3 g=vec3(.745,.812,.862);vec3 b=mix(vec3(.80,.86,.90),g,smoothstep(.0,2.6,d));b=mix(b,vec3(.737,.808,.859),smoothstep(1.2,3.2,d));o=vec4(b*mix(vec3(.62,.72,.84),vec3(1.),mix(k*2.-1.,1.,smoothstep(1.4,2.6,d))),1.);return;}
if(tex>.5)a*=pow(texture(T,U).rgb,vec3(2.2));
float ndl=dot(n,l),w=max(0.,(ndl+.22)/1.22),s=mix(1.,sh(n),smoothstep(-.05,.2,ndl)),f=pow(1.-max(0.,dot(n,v)),3.);
vec3 sky=mix(vec3(.40,.42,.46),vec3(.66,.76,.90),n.y*.5+.5);vec3 r=a*(sky*.82+vec3(1.28,1.17,1.02)*w*mix(.35,1.,s));
float g=M.x,e=exp2(2.+g*8.);vec3 h=normalize(l+v);r+=vec3(1.)*pow(max(0.,dot(n,h)),e)*g*g*.75*s;r+=mix(vec3(.55,.66,.78),vec3(.9),.3)*f*(.05+g*.42);
r+=a*M.y*f*1.1+M.y*f*.05;
float gl=max(b1.w>0.?1.-smoothstep(.6,1.,length(P-b1.xyz)/b1.w):0.,b2.w>0.?1.-smoothstep(.6,1.,length(P-b2.xyz)/b2.w):0.);r=mix(r,vec3(1.,.36,.12),gl*pulse*.6);
float me=M.z;if(abs(me-sel)<.5)r=mix(r,vec3(1.,.36,.12),pulse*.55+f*.35);else if(abs(me-hov)<.5)r+=vec3(.05,.07,.09)+f*.25;
r=aces(r*.70);o=vec4(pow(r,vec3(1./2.2)),1.);}`;
const DS = `#version 300 es
in vec3 p;uniform mat4 L;void main(){gl_Position=L*vec4(p,1.);}`, DF = `#version 300 es
precision mediump float;void main(){}`;
function prog(a, b) { const p = gl.createProgram(); [[gl.VERTEX_SHADER, a], [gl.FRAGMENT_SHADER, b]].forEach(([t, s]) => { const h = gl.createShader(t); gl.shaderSource(h, s); gl.compileShader(h); if (!gl.getShaderParameter(h, gl.COMPILE_STATUS)) throw Error(gl.getShaderInfoLog(h)); gl.attachShader(p, h); }); ['p', 'n', 'u', 'c', 'm'].forEach((n, i) => gl.bindAttribLocation(p, i, n)); gl.linkProgram(p); p.u = new Proxy({}, { get: (t, k) => t[k] ??= gl.getUniformLocation(p, k) }); return p; }
const main = prog(VS, FS), dep = prog(DS, DF), SM = 2048;
const smT = gl.createTexture(), smF = gl.createFramebuffer(); gl.bindTexture(gl.TEXTURE_2D, smT); gl.texStorage2D(gl.TEXTURE_2D, 1, gl.DEPTH_COMPONENT24, SM, SM);
[[gl.TEXTURE_COMPARE_MODE, gl.COMPARE_REF_TO_TEXTURE], [gl.TEXTURE_MIN_FILTER, gl.LINEAR], [gl.TEXTURE_MAG_FILTER, gl.LINEAR], [gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE], [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE]].forEach(([k, v]) => gl.texParameteri(gl.TEXTURE_2D, k, v));
gl.bindFramebuffer(gl.FRAMEBUFFER, smF); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, smT, 0); gl.drawBuffers([gl.NONE]); gl.bindFramebuffer(gl.FRAMEBUFFER, null);
const buf = (i, n, d, use = gl.STATIC_DRAW) => { const b = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, b); gl.bufferData(gl.ARRAY_BUFFER, d, use); gl.enableVertexAttribArray(i); gl.vertexAttribPointer(i, n, gl.FLOAT, false, 0, 0); return b; };
const floorV = gl.createVertexArray(); gl.bindVertexArray(floorV); buf(0, 3, new Float32Array([-9, 0, -9, -9, 0, 9, 9, 0, 9, -9, 0, -9, 9, 0, 9, 9, 0, -9])); gl.vertexAttrib3f(1, 0, 1, 0); gl.bindVertexArray(null);
const texs = {};
function texture(name, v) { return texs[name] ??= new Promise(ok => { const im = new Image(); im.onload = () => { const t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t); gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, true); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, im); gl.generateMipmap(gl.TEXTURE_2D); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR); ok(t); }; im.onerror = () => ok(null); im.src = `/data/${name}.png?${v}`; }); }
function gpu(ch) {
  const n = ch.ni, N = new Float32Array(n * 3), U = new Float32Array(n * 2), M = new Float32Array(n * 4);
  for (let i = 0; i < n; i++) { const k = ch.idx[i], s = ch.sws[ch.tsw[(i / 3) | 0]]; for (let a = 0; a < 3; a++) N[i * 3 + a] = ch.N[k * 3 + a]; U[i * 2] = ch.U[k * 2]; U[i * 2 + 1] = ch.U[k * 2 + 1]; M[i * 4] = s.smooth; M[i * 4 + 1] = s.fuzz; M[i * 4 + 2] = ch.tpart[(i / 3) | 0]; }
  ch.X = new Float32Array(n * 3); ch.C = new Float32Array(n * 3); ch.vao = gl.createVertexArray(); gl.bindVertexArray(ch.vao);
  ch.bp = buf(0, 3, ch.X, gl.DYNAMIC_DRAW); buf(1, 3, N); buf(2, 2, U); ch.bc = buf(3, 3, ch.C, gl.DYNAMIC_DRAW); buf(4, 4, M); gl.bindVertexArray(null);
}
function upload(ch, st) {
  reshape(ch, st.sl || {}); const { X, D, idx, C, tsw, sws } = ch, tone = (st.sl.skin || 0) / 100, ht = (st.sl.hairT || 0) / 100;
  for (let i = 0; i < idx.length; i++) { const k = idx[i] * 3; X[i * 3] = D[k]; X[i * 3 + 1] = D[k + 1]; X[i * 3 + 2] = D[k + 2]; }
  const cols = sws.map(s => { let c = (st.col && st.col[s.key] ? unhex(st.col[s.key]) : s.color).slice(0, 3).map(lin); const t = s.skin ? tone : s.part === 'hair' ? ht : 0; return t ? c.map((x, a) => x * Math.pow(t > 0 ? 1.9 : 3.2, t) * (s.skin && t < 0 ? 1 - [0, .06, .1][a] * t : 1)) : c; });
  for (let i = 0; i < idx.length; i++) { const c = cols[tsw[(i / 3) | 0]]; C[i * 3] = c[0]; C[i * 3 + 1] = c[1]; C[i * 3 + 2] = c[2]; }
  gl.bindBuffer(gl.ARRAY_BUFFER, ch.bp); gl.bufferSubData(gl.ARRAY_BUFFER, 0, X); gl.bindBuffer(gl.ARRAY_BUFFER, ch.bc); gl.bufferSubData(gl.ARRAY_BUFFER, 0, C);
}
const cam = { yaw: .45, pitch: .06, dist: 4.3, t: [0, .9, 0] }; let goal = null, hov = -1, hovP = -1, pulse = 0, dirty = true, VP;
const eye = () => { const c = Math.cos(cam.pitch); return [cam.t[0] + Math.sin(cam.yaw) * c * cam.dist, cam.t[1] + Math.sin(cam.pitch) * cam.dist, cam.t[2] + Math.cos(cam.yaw) * c * cam.dist]; };
function draw(w = cv.width, h = cv.height) {
  if (!cur) return; const LM = mul(ortho(1.25, .1, 8), look([.55 * 3, .95 * 3 + .9, .75 * 3], [0, .9, 0]));
  gl.enable(gl.DEPTH_TEST); gl.bindFramebuffer(gl.FRAMEBUFFER, smF); gl.viewport(0, 0, SM, SM); gl.clear(gl.DEPTH_BUFFER_BIT); gl.useProgram(dep); gl.uniformMatrix4fv(dep.u.L, false, LM); gl.bindVertexArray(cur.vao); gl.drawArrays(gl.TRIANGLES, 0, cur.ni);
  gl.bindFramebuffer(gl.FRAMEBUFFER, null); gl.viewport(0, 0, w, h); gl.clearColor(.737, .808, .859, 1); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
  const e = eye(); VP = mul(persp(.46, w / h, .05, 30), look(e, cam.t)); gl.useProgram(main); gl.uniformMatrix4fv(main.u.V, false, VP); gl.uniformMatrix4fv(main.u.L, false, LM); gl.uniform3fv(main.u.E, e);
  gl.activeTexture(gl.TEXTURE1); gl.bindTexture(gl.TEXTURE_2D, smT); gl.uniform1i(main.u.S, 1); gl.activeTexture(gl.TEXTURE0); gl.uniform1i(main.u.T, 0); gl.uniform1f(main.u.pulse, pulse);
  const ball = pulse > .001 && cur.fr && spots(part); gl.uniform4fv(main.u.b1, ball ? ball[0] : [0, 0, 0, 0]); gl.uniform4fv(main.u.b2, ball && ball[1] ? ball[1] : [0, 0, 0, 0]);
  gl.uniform1f(main.u.sel, pulse > .001 && part && !ball ? cur.parts.indexOf(part) : -9); gl.uniform1f(main.u.hov, hov);
  gl.uniform1f(main.u.floorOn, 1); gl.uniform1f(main.u.tex, 0); gl.bindTexture(gl.TEXTURE_2D, null); gl.bindVertexArray(floorV); gl.drawArrays(gl.TRIANGLES, 0, 6); gl.uniform1f(main.u.floorOn, 0);
  gl.bindVertexArray(cur.vao); for (const d of cur.draws) { gl.uniform1f(main.u.tex, d.t ? 1 : 0); gl.bindTexture(gl.TEXTURE_2D, d.t || null); gl.drawArrays(gl.TRIANGLES, d.first, d.count); }
}
function spots(p) { const f = cur.fr, k = f.w / .078, at = (a, b, c, r) => [0, 1, 2].map(q => f.o[q] + f.X[q] * a + f.Y[q] * b + f.Z[q] * c).concat(r); return { eyes: [at(f.eye, 0, 0, .03), at(-f.eye, 0, 0, .03)], brows: [at(f.eye, .028, 0, .03), at(-f.eye, .028, 0, .03)], nose: [at(0, f.nose + .008, .01, .03 * k)], tache: [at(0, f.tache, 0, .032 * k)], mouth: [at(0, f.mouth, 0, .033 * k)] }[p]; }
const still = matchMedia('(prefers-reduced-motion:reduce)').matches; let last = 0;
function frame(now) {
  requestAnimationFrame(frame); const dt = Math.min(.05, (now - last) / 1000); last = now; const r = Math.min(2, devicePixelRatio || 1), w = Math.round(cv.clientWidth * r), h = Math.round(cv.clientHeight * r);
  if (w && h && (cv.width !== w || cv.height !== h)) { cv.width = w; cv.height = h; dirty = true; }
  if (goal) { const k = still ? 1 : 1 - Math.exp(-dt * 9); let far = 0; for (const n of ['yaw', 'pitch', 'dist']) { cam[n] += (goal[n] - cam[n]) * k; far += Math.abs(goal[n] - cam[n]); } for (let a = 0; a < 3; a++) { cam.t[a] += (goal.t[a] - cam.t[a]) * k; far += Math.abs(goal.t[a] - cam.t[a]); } if (far < .002) goal = null; dirty = true; }
  if (pulse > 0) { pulse = Math.max(0, pulse - dt * 1.3); dirty = true; }
  if (dirty) { dirty = false; draw(); placePins(); }
}

// ------------------------------------------------------------------ what's asked for
let state = {}, cur = null, id = 'val', part = null, tap = null, undo = [], versions = {}, seenReply = '', sent = {}, loadNo = 0; const chars = {};
const st = (i = id) => state[i] ??= { sl: {}, col: {}, verdict: {}, notes: [] };
const pname = (p, i = id) => (RENAME[i] || {})[p] || PARTS[p].n;
let saveT; function saved() { clearTimeout(saveT); saveT = setTimeout(() => fetch('/state', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ state, sent, seenReply }) }).catch(() => { }), 300); }
function remember() { undo.push(JSON.stringify({ id, s: st() })); if (undo.length > 80) undo.shift(); $('#undo').disabled = false; }
function changed(full = true) { upload(cur, st()); dirty = true; saved(); if (full) { panel(); } list(); who(); }
const words = (s, v) => `${s.label}: ${Math.abs(v)}% ${v < 0 ? s.less : s.more}`;
const EXTRA = { skin: S('skin', 'Skin tone', 'darker', 'lighter'), hairT: S('hairT', 'Hair colour', 'darker', 'lighter') };
function items(i) {
  const s = state[i], o = []; if (!s) return o; const done = new Set();
  for (const [p, d] of Object.entries(PARTS)) for (const k of d.s) if (s.sl[k.k] && !done.has(k.k) && (!chars[i] || chars[i].parts.includes(p))) { done.add(k.k); o.push({ part: p, text: words(k, s.sl[k.k]), del: () => delete s.sl[k.k] }); }
  for (const k in EXTRA) if (s.sl[k]) o.push({ part: k === 'skin' ? 'face' : 'hair', text: words(EXTRA[k], s.sl[k]), del: () => delete s.sl[k] });
  for (const k in s.col) { const [p, l] = k.split('/'); o.push({ part: p, text: `${l} colour: ${s.col[k]}`, del: () => delete s.col[k] }); }
  s.notes.forEach((n, x) => o.push({ part: n.part, text: `“${n.text}”`, pin: x + 1, note: n, del: () => s.notes.splice(s.notes.indexOf(n), 1) }));
  for (const p in s.verdict) if (s.verdict[p] === 'keep') o.push({ part: p, text: 'Keep as it is', keep: 1, del: () => delete s.verdict[p] }); else if (!o.some(x => x.part === p)) o.push({ part: p, text: 'Change this', del: () => delete s.verdict[p] });
  return o;
}
function who() { $('#who').replaceChildren(...WHO.map(([i, n]) => { const c = items(i).length, b = el('button', { onclick: () => open(i) }, n); b.setAttribute('aria-pressed', i === id); if (c) b.append(el('i', {}, String(c))); return b; })); $('#send').disabled = !drafted() && !WHO.some(([i]) => items(i).length); }
function slider(s) {
  const v = st().sl[s.k] || 0, r = el('input', { type: 'range', min: -100, max: 100, step: 5, value: v, ariaLabel: `${s.label}, left ${s.less}, right ${s.more}` }), out = el('output', {}, v ? (v > 0 ? '+' : '') + v : '0'), row = el('div', { className: 'sl' + (v ? ' on' : ''), title: `Left: ${s.less}. Right: ${s.more}. Double-click to reset.` }, el('span', {}, s.label), el('div', { className: 'tr' }, r, el('div', { className: 'ends', ariaHidden: 'true' }, el('span', {}, s.less), el('span', {}, s.more))), out);
  let held = false; const set = x => { if (Math.abs(x) < 5) x = 0; if (!held) { remember(); held = true; } if (x) { st().sl[s.k] = x; if (part && st().verdict[part] !== 'change') { st().verdict[part] = 'change'; marks(); } } else delete st().sl[s.k]; r.value = x; out.textContent = (x > 0 ? '+' : '') + x; row.classList.toggle('on', !!x); changed(false); };
  r.oninput = () => set(+r.value); r.onchange = () => held = false; r.ondblclick = () => { set(0); held = false; }; return row;
}
const drafts = {}, drafted = () => Object.values(drafts).some(t => t.trim());
function flush() { for (const p in drafts) { const t = drafts[p].trim().replace(/[,.\s]+$/, m => m.includes('.') ? '.' : ''); delete drafts[p]; if (!t || !cur) continue; remember(); const at = tap && tap.part === p ? tap : home(p); st().notes.push({ part: p, text: t, tri: at.tri, bary: at.bary }); st().verdict[p] = 'change'; } }
function marks() { document.querySelectorAll('.verdict button').forEach(b => b.setAttribute('aria-pressed', st().verdict[part] === b.dataset.v)); }
function panel() {
  const box = $('#panel');
  if (!part) {
    box.replaceChildren(el('h2', {}, NAME[id]), el('p', { className: 'lead' }, 'Tap a part of the character, or choose one here. Then drag its sliders, or say what you want in your own words.'),
      el('div', { className: 'parts' }, ...cur.shown.map(p => el('button', { className: st().verdict[p] || '', onclick: () => pick(p, true) }, pname(p))))); return;
  }
  const v = el('div', { className: 'verdict' }, ...[['k', 'keep', 'Keep it'], ['c', 'change', 'Change it']].map(([c, k, t]) => { const b = el('button', { className: c, onclick: () => { remember(); if (st().verdict[part] === k) delete st().verdict[part]; else st().verdict[part] = k; changed(); } }, t); b.dataset.v = k; return b; }));
  const sl = PARTS[part].s.filter(k => k.k !== 'hairH' || id === 'val').map(slider), sws = cur.sws.filter(s => s.part === part && !s.skin && !s.tex);
  if (cur.sws.some(s => s.skin && (s.part === part || (s.part === 'face' && FACEPARTS.has(part) && part !== 'hair' && part !== 'fade' && part !== 'jewel')))) sl.push(slider(EXTRA.skin)); if (part === 'hair' || part === 'fade') sl.push(slider(EXTRA.hairT));
  const cols = sws.map(s => { const i = el('input', { type: 'color', value: st().col[s.key] || hex(s.color) }); let held = false; i.oninput = () => { if (!held) { remember(); held = true; } st().col[s.key] = i.value; st().verdict[part] = 'change'; marks(); changed(false); }; i.onchange = () => held = false; return el('label', {}, i, s.label); });
  const ta = el('textarea', { placeholder: 'For example: “Make this rounder and a bit cheekier”' }); ta.setAttribute('aria-label', 'Note about ' + pname(part));
  const here = part; ta.value = drafts[here] || ''; ta.oninput = () => { drafts[here] = ta.value; who(); };
  const add = () => { if (!ta.value.trim()) { ta.focus(); return; } flush(); changed(); };
  ta.onkeydown = e => { if (e.key === 'Enter' && (e.metaKey || e.ctrlKey)) add(); };
  box.replaceChildren(el('button', { className: 'link', onclick: () => { flush(); part = null; changed(); } }, '‹ All parts'), el('h2', {}, pname(part)), v, ...(sl.length ? [el('h3', {}, 'Shape'), ...sl] : []), ...(cols.length ? [el('h3', {}, 'Colour'), el('div', { className: 'cols' }, ...cols)] : []), el('h3', {}, 'Tell Claude'),
    el('div', { className: 'chips' }, ...CHIPS.filter(c => FACE[id] || !c.includes('real')).map(c => el('button', { onclick: () => { ta.value = (ta.value.trim() ? ta.value.trim().replace(/,$/, '') + ', ' + c.toLowerCase() : c) + ', '; ta.oninput(); ta.focus(); } }, c))), ta, el('div', { className: 'row' }, el('button', { className: 'main', onclick: add }, 'Add note')));
  marks();
}
function list() {
  const o = items(id), box = $('#list'); if (!o.length) { box.replaceChildren(el('h3', { style: 'margin-top:0' }, `Your notes on ${NAME[id]}`), el('p', { className: 'lead' }, 'Nothing yet.')); return; }
  box.replaceChildren(el('h3', { style: 'margin-top:0' }, `Your notes on ${NAME[id]}`), el('ul', {}, ...o.map(x => el('li', {}, el('button', { onclick: () => pick(x.part, true) }, el('b', {}, (x.pin ? x.pin + '. ' : '') + pname(x.part) + ' '), x.text), Object.assign(el('button', { className: 'x', onclick: () => { remember(); x.del(); if (!items(id).some(y => y.part === x.part && !y.keep) || (st().verdict[x.part] === 'change' && !items(id).some(y => y.part === x.part && y.text !== 'Change this'))) if (st().verdict[x.part] === 'change') delete st().verdict[x.part]; changed(); } }, '×'), { ariaLabel: 'Remove' })))));
}
function pick(p, move) { if (!cur.parts.includes(p)) return; if (p !== part && drafted()) { flush(); part = p; changed(); } part = p; pulse = 1; dirty = true; if (move) { tap = null; view(PARTS[p].v, true); } $('#hint').hidden = true; panel(); $('aside').scrollTop = 0; }
// the point of a part nearest you, for a note on a part chosen from the list
function home(p) { const k = cur.parts.indexOf(p), e = eye(); let best = 1e9, tri = 0; for (let t = 0; t < cur.tpart.length; t++) if (cur.tpart[t] === k) { const i = cur.idx[t * 3] * 3, d = Math.hypot(cur.D[i] - e[0], cur.D[i + 1] - e[1], cur.D[i + 2] - e[2]); if (d < best) { best = d; tri = t; } } return { part: p, tri, bary: [1 / 3, 1 / 3, 1 / 3] }; }
function onBody(tri, b) { const o = [0, 0, 0]; for (let k = 0; k < 3; k++) { const i = cur.idx[tri * 3 + k] * 3; for (let a = 0; a < 3; a++) o[a] += cur.D[i + a] * b[k]; } return o; }
function placePins() {
  const box = $('#pins'), n = st().notes; while (box.children.length > n.length) box.lastChild.remove(); while (box.children.length < n.length) box.append(el('button'));
  n.forEach((x, i) => { const b = box.children[i]; if (x.tri * 3 >= cur.ni) { b.hidden = true; return; } const p = onBody(x.tri, x.bary), c = [0, 1, 3].map(r => VP[r] * p[0] + VP[4 + r] * p[1] + VP[8 + r] * p[2] + VP[12 + r]), k = cur.idx[x.tri * 3] * 3; b.textContent = i + 1; b.title = x.text; b.ariaLabel = `Note ${i + 1}: ${x.text}`; b.onclick = () => pick(x.part); b.style.left = (c[0] / c[2] * .5 + .5) * cv.clientWidth + 'px'; b.style.top = (.5 - c[1] / c[2] * .5) * cv.clientHeight + 'px'; b.className = dot([cur.N[k], cur.N[k + 1], cur.N[k + 2]], sub(eye(), p)) < 0 ? 'away' : ''; });
}
function view(v, keepYaw) {
  const H = cur.bones.Head.at, h = cur.bones.LeftHand.at, asp = cv.clientWidth / Math.max(1, cv.clientHeight), fit = Math.max(1, .62 / asp), tall = Math.max(fit, .853 * cv.clientHeight / Math.max(60, cv.clientHeight - 110)), y = cam.yaw - Math.round((cam.yaw - .3) / (2 * Math.PI)) * 2 * Math.PI, near = keepYaw && Math.abs(y) < 1.3; cam.yaw = y; const f = cur.fr ? Math.atan2(cur.fr.Z[0], cur.fr.Z[2]) : 0;
  const g = { Front: [0, .05, 4.7 * tall, [0, .82, 0]], Side: [Math.PI / 2, .03, 4.7 * tall, [0, .82, 0]], Back: [Math.PI, .05, 4.7 * tall, [0, .82, 0]], Face: [f, .02, 1.12 * fit, [H[0], H[1] + .12, H[2]]], Chest: [.12, .05, 1.5 * fit, [0, 1.25, 0]], Hands: [.95, .12, .95 * fit, [h[0], h[1] - .06, h[2]]], Feet: [.55, .35, 1.5 * fit, [0, .12, .06]] }[v];
  goal = { yaw: near && v !== 'Hands' && v !== 'Back' ? (v === 'Face' ? clamp(cam.yaw, f - .7, f + .7) : cam.yaw) : g[0], pitch: g[1], dist: g[2], t: g[3] }; dirty = true;
}
$('#views').append(...['Front', 'Side', 'Back', 'Face', 'Hands', 'Feet'].map(v => el('button', { onclick: () => view(v) }, v)));

// ------------------------------------------------------------------ touch
function hit(x, y) {
  const r = cv.getBoundingClientRect(), nx = ((x - r.left) / r.width) * 2 - 1, ny = 1 - ((y - r.top) / r.height) * 2, e = eye(), z = unit(sub(e, cam.t)), X = unit(cross([0, 1, 0], z)), Y = cross(z, X), t = Math.tan(.23), a = r.width / r.height, d = unit([0, 1, 2].map(i => X[i] * nx * t * a + Y[i] * ny * t - z[i]));
  let best = 1e9, o = null; const { D, idx } = cur;
  for (let i = 0; i < idx.length; i += 3) {
    const A = idx[i] * 3, B = idx[i + 1] * 3, C = idx[i + 2] * 3, e1x = D[B] - D[A], e1y = D[B + 1] - D[A + 1], e1z = D[B + 2] - D[A + 2], e2x = D[C] - D[A], e2y = D[C + 1] - D[A + 1], e2z = D[C + 2] - D[A + 2];
    const px = d[1] * e2z - d[2] * e2y, py = d[2] * e2x - d[0] * e2z, pz = d[0] * e2y - d[1] * e2x, det = e1x * px + e1y * py + e1z * pz; if (Math.abs(det) < 1e-12) continue; const q = 1 / det, tx = e[0] - D[A], ty = e[1] - D[A + 1], tz = e[2] - D[A + 2], u = (tx * px + ty * py + tz * pz) * q; if (u < 0 || u > 1) continue;
    const qx = ty * e1z - tz * e1y, qy = tz * e1x - tx * e1z, qz = tx * e1y - ty * e1x, v = (d[0] * qx + d[1] * qy + d[2] * qz) * q; if (v < 0 || u + v > 1) continue; const k = (e2x * qx + e2y * qy + e2z * qz) * q; if (k > .01 && k < best) { best = k; o = { tri: i / 3, bary: [1 - u - v, u, v], part: cur.parts[cur.tpart[i / 3]] }; }
  }
  if (o && cur.skin[o.tri] && o.part !== 'ears' && o.part !== 'hair') { const p = [0, 0, 0]; for (let k = 0; k < 3; k++) for (let a = 0; a < 3; a++) p[a] += cur.P[idx[o.tri * 3 + k] * 3 + a] * o.bary[k]; o.part = region(cur, ...p); }
  // the logo is thin lines: anywhere in its patch is the logo
  if (o && o.part === 'top' && cur.parts.includes('logo')) { const k = cur.parts.indexOf('logo'), lo = [9, 9, 9], hi = [-9, -9, -9]; for (let t = 0; t < cur.tpart.length; t++) if (cur.tpart[t] === k) for (let a = 0; a < 3; a++) { const w = D[idx[t * 3] * 3 + a]; lo[a] = Math.min(lo[a], w); hi[a] = Math.max(hi[a], w); } if (onBody(o.tri, o.bary).every((w, a) => w > lo[a] - .015 && w < hi[a] + .015)) o.part = 'logo'; }
  if (o && !cur.shown.includes(o.part)) o.part = cur.fr ? 'face' : 'helmet'; return o;
}
const ptr = new Map(); let moved = 0, gap = 0;
cv.onpointerdown = e => { cv.setPointerCapture(e.pointerId); ptr.set(e.pointerId, [e.clientX, e.clientY]); moved = ptr.size > 1 ? 99 : 0; goal = null; cv.classList.add('drag'); };
cv.onpointermove = e => {
  const p = ptr.get(e.pointerId); if (!p) { if (e.pointerType === 'mouse' && cur) { const h = hit(e.clientX, e.clientY), k = h ? cur.parts.indexOf(h.part) : -1; if (k !== hovP) { hovP = hov = k; if (h && cur.skin[h.tri]) hov = -1 - k; dirty = true; cv.classList.toggle('over', k >= 0); cv.title = h ? pname(h.part) : ''; } } return; }
  const dx = e.clientX - p[0], dy = e.clientY - p[1]; moved += Math.abs(dx) + Math.abs(dy); ptr.set(e.pointerId, [e.clientX, e.clientY]);
  if (ptr.size === 2) { const [a, b] = [...ptr.values()], g = Math.hypot(a[0] - b[0], a[1] - b[1]); if (gap) zoomBy(gap / g); gap = g; return; }
  if (e.shiftKey || e.buttons === 2) { cam.t[1] = clamp(cam.t[1] + dy * cam.dist * .0006, 0, 1.8); } else { cam.yaw -= dx * .009; cam.pitch = clamp(cam.pitch + dy * .006, -.25, 1.2); } dirty = true;
};
cv.onpointerup = cv.onpointercancel = e => { const was = ptr.has(e.pointerId); ptr.delete(e.pointerId); gap = 0; cv.classList.remove('drag'); if (was && moved < 6 && e.type === 'pointerup') { const h = hit(e.clientX, e.clientY); if (h) { tap = h; pick(h.part); const v = PARTS[h.part].v; if (!/Front|Side|Back/.test(v)) { view(v, true); if (cam.dist < goal.dist * 1.6) goal = null; } } } };
cv.oncontextmenu = e => e.preventDefault(); const zoomBy = k => { goal = null; cam.dist = clamp(cam.dist * k, .45, 7); dirty = true; };
cv.addEventListener('wheel', e => { e.preventDefault(); zoomBy(Math.exp(e.deltaY * .0016)); }, { passive: false });
cv.onkeydown = e => { const k = { ArrowLeft: () => cam.yaw -= .15, ArrowRight: () => cam.yaw += .15, ArrowUp: () => zoomBy(.9), ArrowDown: () => zoomBy(1.1) }[e.key]; if (k) { k(); dirty = true; e.preventDefault(); } };
const orig = $('#orig'), bare = on => { if (cur) { upload(cur, on ? { sl: {}, col: {} } : st()); dirty = true; } }; orig.onpointerdown = e => { orig.setPointerCapture(e.pointerId); bare(true); }; orig.onpointerup = orig.onpointercancel = () => bare(false); orig.onkeydown = e => { if (e.key === ' ' && !e.repeat) bare(true); }; orig.onkeyup = orig.onblur = () => bare(false);
$('#undo').onclick = () => { const u = undo.pop(); if (!u) return; const o = JSON.parse(u); state[o.id] = o.s; $('#undo').disabled = !undo.length; if (o.id !== id) open(o.id); else changed(); };
addEventListener('keydown', e => { if ((e.metaKey || e.ctrlKey) && e.key === 'z' && !/TEXTAREA/.test(e.target.tagName)) { e.preventDefault(); $('#undo').click(); } });

// ------------------------------------------------------------------ photos (from this computer only)
let ph = 0, phN = 0; const showPhoto = () => $('#photos img').src = `/photos/${id}/${ph}`;
async function photos() { const i = id; phN = FACE[id] ? await fetch('/photos/' + i).then(r => r.json()).catch(() => 0) : 0; if (i !== id) return; ph = 0; $('#photo').hidden = !phN; if (!phN) $('#photos').hidden = true; else if (!$('#photos').hidden) showPhoto(); }
addEventListener('keydown', e => { if (e.key === 'Escape') $('#photos').hidden = true; });
$('#photo').onclick = () => { const f = $('#photos'); f.hidden = !f.hidden; if (!f.hidden) showPhoto(); }; $('#pclose').onclick = () => $('#photos').hidden = true; $('#pnext').onclick = () => { ph = (ph + 1) % phN; showPhoto(); }; $('#pprev').onclick = () => { ph = (ph + phN - 1) % phN; showPhoto(); };

// ------------------------------------------------------------------ opening, sending, answers
async function open(i, again) {
  if (drafted()) { flush(); saved(); } const no = ++loadNo; id = i; part = null; tap = null; hov = -1; who(); photos();
  try {
    if (!chars[i]) { $('#load').hidden = false; $('#load').textContent = `Loading ${NAME[i]}…`; const c = await loadChar(i, versions[i] || 0); await Promise.all(c.draws.map(async d => { d.t = d.tex ? await texture(d.tex, versions[i] || 0) : null; })); chars[i] = c; }
  } catch (e) { if (no === loadNo) { $('#load').hidden = false; $('#load').textContent = `${NAME[i]} could not be loaded. Tell Claude in the chat.`; } console.error(e); return; }
  if (no !== loadNo) return; cur = chars[i]; $('#load').hidden = true; $('#hname').textContent = NAME[i]; upload(cur, st()); panel(); list(); who(); if (!again) view('Front', true); dirty = true;
}
const wait = ms => new Promise(r => setTimeout(r, ms));
$('#send').onclick = async () => {
  if (drafted()) { flush(); changed(); }
  const b = $('#send'), was = id, sum = [], pics = {}, keep = { ...cam, t: [...cam.t] }; b.disabled = true; b.textContent = 'Sending…';
  try {
    const all = WHO.filter(([i]) => items(i).length); pulse = 0; hov = -1; goal = null; draw(); pics.view = cv.toDataURL('image/png');
    for (const [i, n] of all) {
      if (i !== id) await open(i, true); sum.push(`${n}:`); items(i).forEach(x => sum.push(`  ${pname(x.part, i)}: ${x.text}`));
      for (const v of ['Front', 'Face']) { view(v); Object.assign(cam, goal, { t: [...goal.t] }); goal = null; draw(); pics[`${i}_${v.toLowerCase()}`] = cv.toDataURL('image/png'); }
    }
    if (id !== was) await open(was, true); Object.assign(cam, keep); dirty = true;
    const r = await fetch('/send', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ state, summary: sum, pictures: pics }) }); if (!r.ok) throw Error(r.status);
    sent = JSON.parse(JSON.stringify(state)); sent.waiting = true; saved(); poll(); b.textContent = 'Sent to Claude'; await wait(2500);
  } catch (e) { console.error(e); b.textContent = 'Could not send. Try again'; await wait(2500); }
  b.textContent = 'Send to Claude'; who();
};
// what was sent is in the model now: take that away, and leave anything done since
function settle(i) {
  const s = state[i], o = sent[i] || s; for (const k in o.sl) { const d = Math.round((s.sl[k] || 0) - o.sl[k]); if (d) s.sl[k] = Math.max(-100, Math.min(100, d)); else delete s.sl[k]; }
  for (const k in o.col) if (s.col[k] === o.col[k]) delete s.col[k];
  const had = o.notes.map(n => n.part + n.text); s.notes = s.notes.filter(n => !had.includes(n.part + n.text));
  const left = new Set(items(i).filter(x => !x.keep && x.text !== 'Change this').map(x => x.part)); for (const p in s.verdict) if (s.verdict[p] === 'change' && o.verdict[p] === 'change' && !left.has(p)) delete s.verdict[p];
  delete sent[i];
}
async function poll() {
  try {
    const s = await fetch('/status').then(r => r.json()), re = s.reply;
    if (sent.waiting && (!re || re.id === seenReply)) { $('#reply').hidden = false; $('#reply').textContent = 'Sent. Claude will answer here.'; }
    else if (re) { $('#reply').hidden = false; $('#reply').textContent = 'Claude: ' + re.text; if (re.id !== seenReply) { seenReply = re.id; delete sent.waiting; for (const i of re.applied || []) { if (state[i]) settle(i); } undo = []; $('#undo').disabled = true; saved(); if (cur) changed(); } }
    for (const i in s.models) { if (versions[i] && versions[i] !== s.models[i] && chars[i]) { delete chars[i]; for (const k in texs) delete texs[k]; versions[i] = s.models[i]; if (i === id) await open(i, true); } versions[i] = s.models[i]; }
  } catch (e) { }
}
(async () => {
  const d = await fetch('/state').then(r => r.json()).catch(() => ({})); state = d.state || {}; sent = d.sent || {}; seenReply = d.seenReply || ''; await poll();
  requestAnimationFrame(frame); await open('val'); setInterval(poll, 4000);
})();
