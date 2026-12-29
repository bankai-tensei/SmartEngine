// Every model of the game: smart models. See: smart guide models
// Platforms and props take their size from assets/data/pieces.json, the same file the rules use for collision.
import * as THREE from 'three';
import { Parts, ball, blob, box, clip, color, data, glossy, glow, gold, lathe, loft, mix, outline, random, rod, wobble } from 'smartengine/kit';

const pieces = Object.fromEntries(data('pieces.json').map((p) => [p.id, p]));
const size = (id) => pieces[id].size;

const { sin, cos, PI, abs, max, min } = Math;
const TAU = PI * 2;

const GRASS = 0x7ccb3f, GRASS_LIGHT = 0xa8e05a, GRASS_DARK = 0x4a9a35, DIRT = 0xa8714a, DIRT_DARK = 0x74492f;
const ROCK = 0x9a93a3, ROCK_DARK = 0x5d566b, WOOD = 0xc98d53, WOOD_DARK = 0x8f5a33;

function star(outer, inner, depth) {
  const s = new THREE.Shape();
  for (let i = 0; i < 10; i++) {
    const r = i % 2 ? inner : outer, a = (i / 10) * TAU + PI / 2;
    s[i ? 'lineTo' : 'moveTo'](cos(a) * r, sin(a) * r);
  }
  s.closePath();
  const bevel = outer * 0.12;
  const g = new THREE.ExtrudeGeometry(s, { depth, bevelEnabled: true, bevelThickness: bevel, bevelSize: bevel, bevelSegments: 3 });
  g.center();
  return g;
}

// ---------------------------------------------------------------- ground

function tuft(parts, x, y, z, rnd, scale = 1) {
  for (let i = 0; i < 5; i++) {
    const a = rnd() * TAU, h = (0.16 + rnd() * 0.16) * scale;
    parts.add(new THREE.ConeGeometry(0.028 * scale, h, 4), (p) => mix(GRASS_DARK, GRASS_LIGHT, (p.y - y) / h),
      { at: [x + cos(a) * 0.06 * scale, y + h / 2 - 0.02, z + sin(a) * 0.06 * scale], turn: [sin(a) * 0.35, 0, -cos(a) * 0.35] });
  }
}

function flower(parts, x, y, z, rnd, petals) {
  const h = 0.2 + rnd() * 0.12;
  parts.add(rod(0.012, 0.016, h, 5), GRASS_DARK, { at: [x, y + h / 2, z] });
  for (let i = 0; i < 5; i++) {
    const a = (i / 5) * TAU;
    parts.add(ball(0.045, 8, 6), petals, { at: [x + cos(a) * 0.055, y + h, z + sin(a) * 0.055], scale: [1, 0.45, 1] });
  }
  parts.add(ball(0.035, 8, 6), 0xffd84a, { at: [x, y + h + 0.015, z] });
}

/** Floating island: grass cap that hangs over the edge, soil, and a rock tip below the collision box. */
function island(id, seed, tip) {
  const [w, h, d] = size(id), rnd = random(seed), count = Math.round((w + d) * 5), parts = new Parts();
  const base = outline(w, d, min(w, d) * 0.16, count);
  const ring = (inset, y, rough) => base.map(([x, z]) => {
    const l = Math.hypot(x, z), k = max(0.02, 1 - inset / l), n = wobble(x * 1.1 + seed, y * 1.4, z * 1.1);
    return [x * k + (x / l) * n * rough, y + n * rough * 0.35, z * k + (z / l) * n * rough];
  });

  // The rim is level and keeps the outline of the collision box.
  const drip = base.map((_, i) => -0.36 - 0.14 * (sin(i * 0.9 + seed) + sin(i * 0.37 + seed * 2)) * 0.6);
  const lower = ring(-0.02, 0, 0).map(([x, , z], i) => [x, drip[i], z]);
  parts.add(loft([ring(0.35, 0, 0), ring(0.1, -0.015, 0), ring(0.0, -0.1, 0), lower, ring(0.25, -0.35, 0)]),
    (p, n) => {
      const patch = wobble(p.x * 0.9, seed, p.z * 0.9) * 0.5 + 0.5;
      return n.y > 0.7 ? mix(GRASS, GRASS_LIGHT, patch * 0.7) : mix(GRASS_DARK, GRASS, 1 + p.y * 1.6);
    });
  const layers = [[0.12, -0.2, 0.02], [0.14, -h * 0.62, 0.12], [0.3, -h, 0.2]];
  for (let i = 1; i <= 4; i++) {
    const t = i / 4;
    layers.push([min(w, d) * (0.06 + 0.4 * t * t) + 0.25, -h - tip * t, 0.35 * (1 - t * 0.6)]);
  }
  parts.add(loft(layers.map((l) => ring(...l))), (p) => {
    const soil = mix(DIRT, DIRT_DARK, -p.y / h), stone = mix(ROCK, ROCK_DARK, (-p.y - h) / tip + wobble(p.x, p.y, p.z) * 0.2);
    return -p.y < h * 0.95 ? soil : stone;
  }, { flat: true });

  const place = (margin) => [(rnd() - 0.5) * (w - margin), (rnd() - 0.5) * (d - margin)];
  for (let i = 0; i < w * d * 0.32; i++) { const [x, z] = place(0.7); tuft(parts, x, 0, z, rnd, 0.9 + rnd() * 0.5); }
  for (let i = 0; i < w * d * 0.12; i++) { const [x, z] = place(0.9); flower(parts, x, 0, z, rnd, [0xffffff, 0xff9ec4, 0xffe27a, 0xb9a5ff][Math.floor(rnd() * 4)]); }
  for (let i = 0; i < w * 0.7; i++) { const [x, z] = place(0.9); parts.add(blob(0.09 + rnd() * 0.08, 1, 0.3, i), ROCK, { at: [x, 0.02, z], scale: [1, 0.6, 1], flat: true }); }
  return parts.build('body');
}

function pillar() {
  const [w, h, d] = size('pillar'), parts = new Parts(), n = 40;
  const ring = (grow, y, rough = 0) => outline(w, d, 0.45, n).map(([x, z]) => {
    const k = 1 + grow + wobble(x * 2, y * 1.8, z * 2) * rough;
    return [x * k, y, z * k];
  });
  parts.add(loft([ring(-0.12, 0), ring(-0.03, -0.02), ring(0, -0.1), ring(0.01, -0.26), ring(-0.15, -0.3)]),
    (p, nor) => (nor.y > 0.7 ? mix(GRASS, GRASS_LIGHT, 0.4) : mix(GRASS_DARK, GRASS, 1 + p.y * 2.5)));
  // Stacked stone drums, darker towards the bottom and in the joints.
  const drums = 4, dh = (h - 0.2) / drums;
  for (let i = 0; i < drums; i++) {
    const top = -0.2 - i * dh, g = (i % 2 ? -0.1 : -0.05) - i * 0.015;
    parts.add(loft([ring(g - 0.06, top - 0.02), ring(g, top - 0.1, 0.03), ring(g, top - dh + 0.1, 0.03), ring(g - 0.06, top - dh + 0.02)]),
      (p) => mix(mix(0xc9c0cf, ROCK, i / drums), ROCK_DARK, max(0, abs((top - p.y) / dh - 0.5) * 2 - 0.8) * 2 + i * 0.1), { flat: true });
  }
  parts.add(loft([ring(-0.2, -h), ring(-0.45, -h - 0.7, 0.08), ring(-0.9, -h - 1.5, 0.08)]), (p) => mix(ROCK, ROCK_DARK, (-p.y - h) / 1), { flat: true });
  const rnd = random(5);
  for (let i = 0; i < 3; i++) tuft(parts, (rnd() - 0.5) * 1.4, 0, (rnd() - 0.5) * 1.4, rnd);
  return parts.build('body');
}

function bridge() {
  const [w, h, d] = size('bridge'), parts = new Parts(), rnd = random(11), planks = 10, step = d / planks;
  for (let i = 0; i < planks; i++) {
    const shade = rnd();
    parts.add(box(w - 0.1 + rnd() * 0.1, 0.16, step * 0.88, 0.05), (p) => mix(mix(WOOD, WOOD_DARK, shade * 0.6), 0xe3b27a, wobble(p.x * 6, i, p.z) * 0.4),
      { at: [(rnd() - 0.5) * 0.06, -0.08, -d / 2 + step * (i + 0.5)], turn: [0, (rnd() - 0.5) * 0.05, 0] });
  }
  for (const s of [-1, 1]) {
    parts.add(box(0.2, h - 0.17, d, 0.06), WOOD_DARK, { at: [s * (w / 2 - 0.35), -0.16 - (h - 0.17) / 2, 0] });
    const x = s * (w / 2 - 0.08);
    for (const z of [-1, 0, 1]) {
      parts.add(rod(0.07, 0.08, 1, 10), WOOD_DARK, { at: [x, 0.35, z * (d / 2 - 0.15)] });
      parts.add(ball(0.1, 12, 8), 0xe8c07d, { at: [x, 0.88, z * (d / 2 - 0.15)] });
    }
    for (const half of [-1, 1]) {
      const a = half * 0.05 * d, b = half * (d / 2 - 0.15);
      const rope = new THREE.CatmullRomCurve3([0, 0.25, 0.5, 0.75, 1].map((t) => new THREE.Vector3(x, 0.74 - sin(t * PI) * 0.22, (t * b) + (1 - t) * 0 * a)));
      parts.add(new THREE.TubeGeometry(rope, 16, 0.028, 6), 0xf0dcae);
    }
  }
  return parts.build('body');
}

function lift() {
  const [w, h, d] = size('lift'), parts = new Parts();
  parts.add(box(w, h * 0.7, d, 0.12, 3), (p) => mix(0x7d86a8, 0xb9c3e0, (p.y + h) / h), { at: [0, -h * 0.35 - 0.001, 0] });
  parts.add(box(w * 0.8, 0.04, d * 0.8, 0.02), 0xe9eefc, { at: [0, 0, 0] });
  for (const [x, z] of [[1, 1], [1, -1], [-1, 1], [-1, -1]])
    parts.add(rod(0.09, 0.09, 0.05, 6), 0x59618a, { at: [x * w * 0.44, 0, z * d * 0.44] });
  parts.add(rod(w * 0.36, w * 0.2, h * 0.5, 24), 0x59618a, { at: [0, -h * 0.75, 0] });
  // Glowing seam and engine.
  const light = glow(0x18c8ff, 1.1);
  for (const s of [-1, 1]) {
    parts.add(box(w * 0.7, 0.07, 0.04, 0.02), 0, { at: [0, -h * 0.35, s * d / 2], material: light });
    parts.add(box(0.04, 0.07, d * 0.7, 0.02), 0, { at: [s * w / 2, -h * 0.35, 0], material: light });
  }
  parts.add(new THREE.TorusGeometry(0.42, 0.07, 10, 28), 0, { at: [0, -0.02 + 0.02, 0], turn: [PI / 2, 0, 0], scale: [1, 1, 0.35], material: light });
  parts.add(new THREE.OctahedronGeometry(0.34), 0, { at: [0, -h - 0.22, 0], scale: [1, 1.3, 1], flat: true, material: light });
  return parts.build('body');
}

// ---------------------------------------------------------------- props (origin at the bottom)

function mushroom() {
  const [w, h] = size('mushroom'), r = w / 2, stem = new Parts(), cap = new Parts();
  stem.add(lathe([[0, 0], [r * 0.5, 0], [r * 0.42, 0.15], [r * 0.34, h * 0.45], [r * 0.4, h * 0.62], [0, h * 0.62]]), (p) => mix(0xe8d2b0, 0xfff6e2, p.y / 0.5));
  const profile = [[0, 0.12], [r * 0.55, 0.05], [r * 0.95, 0], [r * 1.04, 0.09], [r * 0.98, 0.24], [r * 0.78, 0.42], [r * 0.45, 0.53], [0, 0.56]];
  const curve = new THREE.SplineCurve(profile.map((p) => new THREE.Vector2(...p)));
  cap.add(lathe(curve.getPoints(28).map((p) => [max(0, p.x), p.y]), 40), (p, n) => (n.y < -0.2 ? color(0xf7dcc0) : mix(0xd8263a, 0xff5a55, p.y / 0.5)), { material: glossy });
  for (const [a, k, s] of [[0.3, 0.62, 0.2], [1.6, 0.7, 0.17], [2.8, 0.6, 0.21], [4.0, 0.72, 0.16], [5.2, 0.63, 0.19], [0, 0, 0.24]]) {
    // Spots lie on the cap: find its height at this distance from the middle.
    const x = k * r, hit = curve.getPoints(200).filter((q) => q.y > 0.1 && q.x >= x).at(-1) ?? new THREE.Vector2(0, 0.56);
    cap.add(ball(s, 16, 10), 0xfff8ee, { at: [cos(a) * x, hit.y - 0.01, sin(a) * x], turn: [sin(a) * k * 0.9, 0, -cos(a) * k * 0.9], scale: [1, 0.22, 1], material: glossy });
  }
  const root = new THREE.Group();
  root.add(stem.build('stem'), cap.build('cap', [0, h - 0.56, 0]));
  return root;
}

function crate() {
  const [w] = size('crate'), parts = new Parts(), t = 0.13, rnd = random(3);
  parts.add(box(w - 0.12, w - 0.12, w - 0.12, 0.02, 1), WOOD_DARK, { at: [0, w / 2, 0] });
  for (const [axis, sign] of [[0, 1], [0, -1], [1, 1], [2, 1], [2, -1]]) {
    const turn = axis === 0 ? [0, sign * PI / 2, 0] : axis === 1 ? [-PI / 2, 0, 0] : [0, sign > 0 ? 0 : PI, 0];
    const q = new THREE.Quaternion().setFromEuler(new THREE.Euler(...turn));
    const put = (g, paint, x, y, z, roll = 0) => {
      const m = g.clone().rotateZ(roll).translate(x, y, z).applyQuaternion(q);
      parts.add(m, paint, { at: [0, w / 2, 0] });
    };
    for (let i = 0; i < 4; i++) put(box((w - 0.2) / 4 - 0.02, w - 0.2, 0.05, 0.015, 1), mix(WOOD, 0xe0ab70, rnd()), -(w - 0.2) / 2 + (i + 0.5) * (w - 0.2) / 4, 0, w / 2 - 0.05);
    for (const s of [-1, 1]) {
      put(box(w, t, 0.08, 0.03), 0xb57842, 0, s * (w / 2 - t / 2), w / 2 - 0.04);
      put(box(t, w, 0.08, 0.03), 0xb57842, s * (w / 2 - t / 2), 0, w / 2 - 0.041);
    }
    put(box(w * 1.12, t * 0.9, 0.05, 0.02), 0xb57842, 0, 0, w / 2 - 0.035, PI / 4);
  }
  return parts.build('body');
}

function rock() {
  const [w, h, d] = size('rock'), parts = new Parts();
  parts.add(blob(0.5, 2, 0.22, 3), (p, n) => mix(ROCK_DARK, n.y > 0.55 ? 0xc3bdca : ROCK, 0.35 + p.y / h), { at: [0, h * 0.42, 0], scale: [w * 1.02, h * 1.15, d * 1.02], flat: true });
  parts.add(blob(0.25, 1, 0.25, 8), ROCK, { at: [w * 0.42, 0.12, d * 0.36], flat: true });
  parts.add(blob(0.3, 2, 0.2, 1), GRASS, { at: [-w * 0.12, h * 0.9, 0], scale: [1.5, 0.35, 1.2], flat: true });
  return parts.build('body');
}

function tree() {
  const [w, h] = size('tree'), trunk = new Parts(), crown = new Parts(), n = 14;
  const ring = (r, y, dx = 0) => Array.from({ length: n }, (_, i) => {
    const a = (i / n) * TAU, k = r * (1 + 0.12 * sin(a * 3 + y));
    return [cos(a) * k + dx, y, sin(a) * k];
  });
  trunk.add(loft([ring(w * 0.2, h * 0.8, 0.08), ring(w * 0.27, h * 0.5, 0.05), ring(w * 0.36, h * 0.18), ring(w * 0.62, 0)]), (p) => mix(0x6d4530, 0xa87650, p.y / 1.6), { flat: true });
  for (const [x, y, z, r, s] of [[0, 2.5, 0, 1.15, 1], [0.75, 2.15, 0.35, 0.75, 2], [-0.7, 2.2, 0.3, 0.8, 3], [0.1, 2.2, -0.75, 0.75, 4], [0.05, 3.35, 0.05, 0.8, 5]])
    crown.add(blob(r, 3, 0.16, s), (p, nor) => mix(0x2f8a45, 0x9adf5b, 0.25 + (p.y - 1.6) / 3.2 + nor.y * 0.22), { at: [x, y, z], scale: [1, 0.86, 1], flat: true });
  for (const [a, y, r] of [[0.4, 2.3, 1.2], [2.2, 2.7, 1.12], [3.9, 2.1, 1.15], [5.2, 2.9, 1.05]])
    crown.add(ball(0.13, 14, 10), 0xff5a4a, { at: [cos(a) * r, y, sin(a) * r], material: glossy });
  const root = new THREE.Group();
  root.add(trunk.build('trunk'), crown.build('crown'));
  return [root, [clip(root, 'sway', 4, (t) => ({ crown: { r: [sin(t * TAU) * 0.018, 0, cos(t * TAU) * 0.022] } }))]];
}

// ---------------------------------------------------------------- things to touch

function coin() {
  const parts = new Parts();
  parts.add(lathe([[0, -0.03], [0.27, -0.03], [0.29, -0.075], [0.35, -0.075], [0.37, -0.04], [0.37, 0.04], [0.35, 0.075], [0.29, 0.075], [0.27, 0.03], [0, 0.03]], 40), 0, { turn: [PI / 2, 0, 0], material: gold });
  parts.add(star(0.18, 0.085, 0.1), 0, { material: gold });
  return parts.build('body');
}

function goal() {
  const ring = new Parts(), top = new Parts();
  ring.add(lathe([[0, 0], [1.15, 0], [1.1, 0.07], [0.95, 0.09], [0, 0.09]], 48), (p) => mix(0xb9c3e0, 0xf4f0ff, p.y / 0.09));
  ring.add(new THREE.TorusGeometry(0.85, 0.05, 10, 56), 0, { at: [0, 0.09, 0], turn: [PI / 2, 0, 0], material: glow(0xffb515, 1.2) });
  top.add(star(0.62, 0.3, 0.2), 0, { material: gold });
  const root = new THREE.Group();
  root.add(ring.build('ring'), top.build('star', [0, 2, 0]));
  return [root, [clip(root, 'spin', 4, (t) => ({ star: { p: [0, sin(t * TAU) * 0.12, 0], r: [0, t * TAU, 0] } }))]];
}

function checkpoint() {
  const pole = new Parts(), flag = new Parts();
  pole.add(lathe([[0, 0], [0.24, 0], [0.24, 0.07], [0.1, 0.14], [0, 0.14]], 20), ROCK);
  pole.add(rod(0.035, 0.045, 1.9, 10), 0xf3ead8, { at: [0, 1, 0] });
  pole.add(ball(0.08, 14, 10), 0, { at: [0, 1.98, 0], material: gold });
  const shape = new THREE.PlaneGeometry(0.85, 0.55, 14, 6).translate(0.425, 0, 0), p = shape.attributes.position;
  for (let i = 0; i < p.count; i++) p.setXYZ(i, p.getX(i), p.getY(i) * (1 - p.getX(i) * 0.55), sin(p.getX(i) * 7) * 0.06 * p.getX(i) * 1.4);
  shape.computeVertexNormals();
  const back = shape.clone();
  back.index.array.reverse();
  back.computeVertexNormals();
  for (const g of [shape, back]) flag.add(g, (q) => mix(0xff5a4a, 0xffa23f, q.x), { at: [0.03, 0, 0] });
  const root = new THREE.Group();
  root.add(pole.build('pole'), flag.build('flag', [0, 1.6, 0]));
  return [root, [clip(root, 'wave', 1.6, (t) => ({ flag: { r: [0, sin(t * TAU) * 0.22, sin(t * TAU * 2) * 0.03] } }))]];
}

function cloud() {
  const parts = new Parts();
  for (const [x, y, z, r] of [[0, 0, 0, 1.5], [1.6, -0.2, 0.2, 1.1], [-1.7, -0.25, 0, 1.15], [0.7, 0.7, -0.2, 1], [-0.8, 0.5, 0.3, 0.95], [2.7, -0.5, 0, 0.65], [-2.8, -0.55, 0.1, 0.6]])
    parts.add(blob(r, 3, 0.06, r), (p) => mix(0xc9d8f5, 0xffffff, 0.45 + p.y * 0.4), { at: [x, y, z], scale: [1, 0.72, 0.9] });
  return parts.build('body');
}

// ---------------------------------------------------------------- characters (looking along -Z)

function slime() {
  const body = new Parts(), r = 0.48;
  const curve = new THREE.SplineCurve([[0, 0], [r * 0.85, 0], [r * 1.05, 0.12], [r * 0.95, 0.36], [r * 0.62, 0.6], [r * 0.22, 0.72], [0, 0.75]].map((p) => new THREE.Vector2(...p)));
  body.add(lathe(curve.getPoints(28).map((p) => [max(0, p.x), p.y]), 36), (p) => mix(0x6a35c9, 0xc48bff, p.y / 0.7), { material: glossy });
  for (const s of [-1, 1]) {
    body.add(ball(0.115), 0xffffff, { at: [s * 0.17, 0.4, -0.38], scale: [1, 1.2, 0.6], material: glossy });
    body.add(ball(0.06), 0x1d1430, { at: [s * 0.155, 0.39, -0.445], scale: [1, 1.25, 0.5], material: glossy });
    body.add(ball(0.02, 8, 6), 0xffffff, { at: [s * 0.155 - 0.02, 0.425, -0.475], material: glossy });
    body.add(box(0.2, 0.05, 0.05, 0.02), 0x43208a, { at: [s * 0.16, 0.535, -0.345], turn: [0.5, s * 0.35, s * 0.4] });
    body.add(new THREE.ConeGeometry(0.07, 0.2, 12), 0xffd9a0, { at: [s * 0.22, 0.68, 0.02], turn: [0, 0, -s * 0.5] });
  }
  body.add(new THREE.TorusGeometry(0.07, 0.016, 8, 16, PI), 0x2a1450, { at: [0, 0.22, -0.49], turn: [0.1, 0, 0] });
  const root = new THREE.Group();
  root.add(body.build('body'));
  const walk = clip(root, 'walk', 0.7, (t) => {
    const s = sin(t * TAU);
    return { body: { p: [0, max(0, s) * 0.07, 0], s: [1 - s * 0.09, 1 + s * 0.13, 1 - s * 0.09], r: [0, 0, sin(t * PI * 2 + 1) * 0.05] } };
  });
  return [root, [walk]];
}

/** A small robot explorer. Hands and feet float free of the body, so no skinning is needed. */
function hero() {
  const WHITE = 0xf6f3ff, SHELL = 0xdcd8ee, BLUE = 0x3d7dff, NAVY = 0x23306b, RED = 0xff4b4b;
  const shine = { material: glossy };
  const torso = new Parts()
    .add(lathe(new THREE.SplineCurve([[0, -0.2], [0.17, -0.19], [0.235, -0.08], [0.22, 0.08], [0.15, 0.19], [0, 0.21]].map((p) => new THREE.Vector2(...p))).getPoints(24).map((p) => [max(0, p.x), p.y]), 32),
      (p) => (p.y < -0.075 ? color(NAVY) : color(BLUE)), shine)
    .add(new THREE.TorusGeometry(0.228, 0.022, 8, 32), 0xffc83d, { at: [0, -0.075, 0], turn: [PI / 2, 0, 0], ...shine })
    .add(star(0.07, 0.034, 0.02), 0, { at: [0, 0.05, -0.215], material: gold })
    .add(box(0.27, 0.27, 0.15, 0.06, 3), 0xffa53d, { at: [0, 0.02, 0.24], ...shine })
    .add(box(0.2, 0.09, 0.05, 0.02), 0xd97a1c, { at: [0, -0.03, 0.32], ...shine });
  for (const s of [-1, 1]) torso.add(rod(0.035, 0.05, 0.1, 12), NAVY, { at: [s * 0.08, -0.13, 0.27], ...shine });

  const head = new Parts()
    .add(ball(0.33, 40, 28), (p) => mix(SHELL, WHITE, 0.5 + p.y * 2), { scale: [1.08, 0.94, 1], ...shine })
    .add(ball(0.3, 40, 28), 0x141b3d, { at: [0, -0.005, -0.085], scale: [0.93, 0.72, 0.88], ...shine })
    .add(rod(0.012, 0.018, 0.17, 8), NAVY, { at: [0, 0.38, 0.02], ...shine })
    .add(ball(0.05, 16, 12), 0, { at: [0, 0.48, 0.02], material: glow(0xff3030, 1.1) });
  const eye = glow(0x35e0ff, 1.3);
  for (const s of [-1, 1]) {
    head.add(ball(0.055, 16, 12), 0, { at: [s * 0.115, 0.01, -0.335], scale: [0.8, 1.35, 0.45], turn: [0, -s * 0.3, 0], material: eye });
    head.add(rod(0.095, 0.095, 0.07, 24), BLUE, { at: [s * 0.35, 0, 0], turn: [0, 0, PI / 2], ...shine });
    head.add(rod(0.05, 0.05, 0.09, 20), 0xffc83d, { at: [s * 0.35, 0, 0], turn: [0, 0, PI / 2], ...shine });
  }

  const scarf = new Parts().add(new THREE.TorusGeometry(0.185, 0.062, 12, 32), RED, { turn: [PI / 2, 0, 0], scale: [1, 1, 0.9] })
    .add(ball(0.07, 14, 10), 0xe03a3a, { at: [0.1, -0.02, 0.17] });
  const tail = (width, length) => new Parts().add(box(width, 0.035, length, 0.017), (p) => mix(RED, 0xff8a5c, p.z / 0.5), { at: [0, 0, length / 2] });
  const hand = () => new Parts().add(ball(0.095, 20, 14), WHITE, shine).add(new THREE.TorusGeometry(0.07, 0.026, 8, 20), BLUE, { at: [0, 0.06, 0], turn: [PI / 2, 0, 0], ...shine });
  const foot = () => new Parts().add(ball(0.13, 20, 14), RED, { at: [0, 0.07, -0.035], scale: [0.88, 0.72, 1.3], ...shine })
    .add(box(0.21, 0.045, 0.33, 0.022), WHITE, { at: [0, 0.023, -0.035], ...shine }).add(rod(0.07, 0.08, 0.08, 16), NAVY, { at: [0, 0.15, 0.03], ...shine });

  // y of the parts: feet 0, body 0.42, head 0.96, antenna 1.4.
  const root = new THREE.Group(), body = torso.build('torso', [0, 0.42, 0]), neck = scarf.build('scarf', [0, 0.23, 0]);
  const tail1 = tail(0.13, 0.26).build('tail1', [0.1, -0.02, 0.2]), tail2 = tail(0.15, 0.26).build('tail2', [0, 0, 0.25]);
  tail1.add(tail2);
  neck.add(tail1);
  body.add(neck, head.build('head', [0, 0.54, 0]), hand().build('handL', [-0.36, -0.02, 0]), hand().build('handR', [0.36, -0.02, 0]));
  root.add(body, foot().build('footL', [-0.12, 0, 0]), foot().build('footR', [0.12, 0, 0]));

  const cloth = (lift, wave, t) => ({ tail1: { r: [lift + sin(t) * wave, sin(t * 0.5) * wave * 0.6, 0] }, tail2: { r: [lift * 0.3 + sin(t - 1.2) * wave * 1.5, 0, 0] } });
  const clips = [
    clip(root, 'idle', 2.4, (t) => {
      const b = sin(t * TAU);
      return {
        torso: { p: [0, b * 0.012, 0], s: [1 + b * 0.012, 1 + b * 0.02, 1 + b * 0.012] },
        head: { r: [b * 0.03, sin(t * TAU + 1) * 0.08, 0] },
        handL: { p: [0, -0.06 + b * 0.02, 0] }, handR: { p: [0, -0.06 + b * 0.02, 0] },
        footL: {}, footR: {}, ...cloth(0.95, 0.06, t * TAU),
      };
    }),
    clip(root, 'run', 0.5, (t) => {
      const a = t * TAU;
      // Each foot circles: pushes back on the ground, swings forward through the air.
      const step = (q) => ({ p: [0, max(0, sin(q)) * 0.2, -cos(q) * 0.27], r: [-max(0, -cos(q)) * 0.9 + max(0, cos(q)) * 0.35, 0, 0] });
      return {
        torso: { p: [0, 0.02 + abs(sin(a)) * 0.05, 0], r: [-0.24, -sin(a + PI / 2) * 0.16, 0] },
        head: { r: [0.17, sin(a + PI / 2) * 0.12, 0] },
        handL: { p: [0.05, 0.03 + cos(a) * 0.06, cos(a) * 0.25], r: [cos(a) * 0.9, 0, 0] },
        handR: { p: [-0.05, 0.03 - cos(a) * 0.06, -cos(a) * 0.25], r: [-cos(a) * 0.9, 0, 0] },
        footL: step(a), footR: step(a + PI), ...cloth(0.12, 0.22, a * 2),
      };
    }),
    clip(root, 'jump', 0.4, (t) => {
      const k = min(1, t * 2.5), over = 1 + sin(min(1, t * 1.6) * PI) * 0.12;
      return {
        torso: { p: [0, 0.03 * k, 0], r: [-0.12 * k, 0, 0], s: [2 - over, over, 2 - over] }, head: { r: [0.22 * k, 0, 0] },
        handL: { p: [-0.02, 0.36 * k, -0.08 * k] }, handR: { p: [0.02, 0.2 * k, 0.1 * k] },
        footL: { p: [0, 0.12 * k, -0.16 * k], r: [0.35 * k, 0, 0] }, footR: { p: [0, -0.02 * k, 0.17 * k], r: [-0.8 * k, 0, 0] }, ...cloth(1.35, 0.1, t * TAU),
      };
    }),
    clip(root, 'fall', 0.6, (t) => {
      const a = t * TAU;
      return {
        torso: { r: [0.1, 0, sin(a) * 0.04] }, head: { r: [-0.2, 0, 0] },
        handL: { p: [-0.08, 0.32 + sin(a) * 0.05, 0] }, handR: { p: [0.08, 0.32 - sin(a) * 0.05, 0] },
        footL: { p: [-0.02, 0.07 + sin(a) * 0.03, -0.06], r: [0.2, 0, 0] }, footR: { p: [0.02, 0.03 - sin(a) * 0.03, 0.08], r: [-0.4, 0, 0] }, ...cloth(-1.0, 0.18, a),
      };
    }),
    clip(root, 'hurt', 0.4, (t) => {
      const k = sin(min(1, t * 1.5) * PI * 0.5);
      return {
        torso: { r: [0.55 * k, 0, 0] }, head: { r: [0.35 * k, sin(t * TAU * 2) * 0.25, 0] },
        handL: { p: [-0.1 * k, 0.2 * k, -0.22 * k] }, handR: { p: [0.1 * k, 0.2 * k, -0.22 * k] },
        footL: { p: [-0.05, 0.1 * k, -0.25 * k], r: [0.7 * k, 0, 0] }, footR: { p: [0.05, 0.06 * k, -0.2 * k], r: [0.5 * k, 0, 0] }, ...cloth(0.4, 0.3, t * TAU),
      };
    }),
    clip(root, 'cheer', 0.8, (t) => {
      const j = abs(sin(t * TAU)), w = sin(t * TAU * 2) * 0.05;
      return {
        torso: { p: [0, j * 0.12, 0], r: [0.08, 0, sin(t * TAU) * 0.08] }, head: { r: [0.18, 0, -sin(t * TAU) * 0.12] },
        handL: { p: [0.02 + w, 0.62, -0.04] }, handR: { p: [-0.02 + w, 0.62, -0.04] },
        footL: { p: [0, j * 0.1, 0] }, footR: { p: [0, j * 0.1, 0] }, ...cloth(0.6, 0.25, t * TAU * 2),
      };
    }),
  ];
  return [root, clips];
}

// ----------------------------------------------------------------

const models = {
  island_l: () => island('island_l', 1, 3.4), island_m: () => island('island_m', 2, 2.6), island_s: () => island('island_s', 3, 1.7),
  pillar, bridge, lift, mushroom, crate, rock, tree, coin, goal, checkpoint, cloud, slime, hero,
};
const missing = Object.keys(pieces).filter((id) => !models[id]);
if (missing.length) throw new Error(`no model for: ${missing.join(', ')}`);
export default models;
