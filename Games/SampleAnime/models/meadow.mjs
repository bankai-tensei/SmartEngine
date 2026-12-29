// Grass, flowers, trees and rocks of the hill.
import * as THREE from 'three';
import { Parts, blob, color, mix, random, strand, surface, toon, wobble } from 'smartengine/kit';

const V = (x, y, z) => new THREE.Vector3(x, y, z);
const step = (a, b, x) => { const t = Math.min(1, Math.max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); };

function mesh(name, material, { p, n, c, uv, i }) {
  const g = new THREE.BufferGeometry();
  for (const [key, list, size] of [['position', p, 3], ['normal', n, 3], ['color', c, 3], ['uv', uv, 2]]) g.setAttribute(key, new THREE.Float32BufferAttribute(list, size));
  g.setIndex(i);
  const m = new THREE.Mesh(g, material);
  m.name = name;
  return m;
}
const skin = () => ({ p: [], n: [], c: [], uv: [], i: [] });
function point(s, p, n, c, u = 0, v = 0) {
  s.p.push(p.x, p.y, p.z); s.n.push(n.x, n.y, n.z); s.c.push(c.r, c.g, c.b); s.uv.push(u, v);
  return s.p.length / 3 - 1;
}

/** Broad blades with a bright tip. Their normals point up: the meadow is one surface, not a thousand sheets. */
function blades(s, seed, { count, height, width, spread, lean, joints = 3, root = 0x64a03e, tip = 0xb4d65a }) {
  const rnd = random(seed), up = V(0, 1, 0);
  for (let b = 0; b < count; b++) {
    const a = rnd() * 6.283, r = Math.sqrt(rnd()) * spread, h = height * (0.6 + 0.5 * rnd()), l = lean * (0.4 + rnd()) * h, turn = a + (rnd() - 0.5) * 2;
    const at = V(Math.cos(a) * r, -0.02, Math.sin(a) * r), way = V(Math.cos(turn), 0, Math.sin(turn)), side = V(-way.z, 0, way.x), start = s.p.length / 3, light = 0.94 + 0.12 * rnd();
    for (let j = 0; j <= joints; j++) {
      const t = j / joints, w = width * (1 - t ** 1.6), c = at.clone().addScaledVector(way, l * t * t).add(V(0, h * t * (1 - 0.2 * lean * t), 0)), tone = mix(root, tip, t ** 1.2).multiplyScalar(light);
      if (j === joints) point(s, c, up, tone);
      else for (const k of [-1, 1]) point(s, c.clone().addScaledVector(side, k * w / 2), up, tone);
    }
    for (let j = 0; j < joints; j++) { const i = start + j * 2; s.i.push(i, i + 1, i + 2); if (j < joints - 1) s.i.push(i + 1, i + 3, i + 2); }
  }
}
const grass = (seed, o) => { const s = skin(); blades(s, seed, { count: 16, height: 0.24, width: 0.021, spread: 0.17, lean: 0.8, ...o }); return mesh('blades', surface('grass'), s); };

function flowers(seed, petal, heart, count = 5) {
  const s = skin(), rnd = random(seed), up = V(0, 1, 0);
  blades(s, seed, { count: 8, height: 0.20, width: 0.018, spread: 0.13, lean: 0.8 });
  for (let k = 0; k < count; k++) {
    const at = V((rnd() - 0.5) * 0.34, 0.20 + rnd() * 0.13, (rnd() - 0.5) * 0.34), tilt = V((rnd() - 0.5) * 0.7, 1, (rnd() - 0.5) * 0.7).normalize(), x = V(1, 0, 0).cross(tilt).normalize(), y = tilt.clone().cross(x);
    const a = [V(at.x * 0.5 - 0.003, 0, at.z * 0.5), V(at.x * 0.5 + 0.003, 0, at.z * 0.5), at.clone().addScaledVector(tilt, -0.002)].map((p) => point(s, p, up, color(0x6fa544)));
    s.i.push(...a);
    const c = point(s, at.clone().addScaledVector(tilt, 0.006), up, color(heart));
    for (let q = 0; q < 5; q++) {
      const [l, m, r] = [-0.52, 0, 0.52].map((d) => { const w = q / 5 * 6.283 + d; return x.clone().multiplyScalar(Math.cos(w)).addScaledVector(y, Math.sin(w)); });
      const ring = [[l, 0.008, heart], [r, 0.008, heart], [l, 0.027, petal], [r, 0.027, petal], [m, 0.033, petal]].map(([d, len, hex]) => point(s, at.clone().addScaledVector(d, len).addScaledVector(tilt, 0.004 + len * 0.2), up, color(hex)));
      s.i.push(c, ring[0], ring[1], ring[0], ring[2], ring[1], ring[1], ring[2], ring[3], ring[2], ring[4], ring[3]);
    }
  }
  return mesh('flowers', surface('petal'), s);
}

/** Round clumps of leaves, each lit like one ball: light on top, a clear border, shade below. */
function crown(s, seed, clumps, cards, size) {
  const rnd = random(seed);
  clumps.forEach(({ at, r }, k) => {
    for (let c = 0; c < cards; c++) {
      const y = 1 - 2 * (c + 0.5) / cards, a = c * 2.39996 + k, w = Math.sqrt(1 - y * y), out = V(Math.cos(a) * w, y, Math.sin(a) * w), p = at.clone().addScaledVector(out, r * (0.80 + 0.24 * rnd()));
      if (clumps.some((o) => o.at !== at && p.distanceTo(o.at) < o.r * 0.72)) continue;
      const face = out.clone().add(V(rnd() - 0.5, rnd() - 0.5, rnd() - 0.5).multiplyScalar(1.1)).normalize(), x = V(rnd() - 0.5, rnd() - 0.5, rnd() - 0.5).cross(face).normalize(), z = face.clone().cross(x), wide = size * (0.8 + 0.5 * rnd()) / 2;
      const tone = mix(0x5fae4e, 0xb9dc55, step(-0.8, 0.9, y * 0.6 + (at.y - clumps[0].at.y) / 3 * 0.4 + (rnd() - 0.5) * 0.25));
      const n = p.clone().sub(at).normalize(), id = [[-1, -1], [1, -1], [1, 1], [-1, 1]].map(([u, v]) => point(s, p.clone().addScaledVector(x, u * wide).addScaledVector(z, v * wide), n, tone, u / 2 + 0.5, v / 2 + 0.5));
      s.i.push(id[0], id[1], id[2], id[0], id[2], id[3]);
    }
  });
}

function tree(seed, { height = 6, wide = 2.6, clumps = 11, cards = 150 } = {}) {
  const rnd = random(seed), wood = new Parts(), s = skin(), lean = rnd() * 6.283, top = V(Math.cos(lean) * 0.5, height * 0.56, Math.sin(lean) * 0.5);
  const bark = (p, n) => mix(0x6d4a3a, 0x9c7355, 0.5 + 0.5 * wobble(p.x * 9, p.y * 1.5, p.z * 9));
  const tube = (a, b, c, r0, r1) => {
    const curve = new THREE.QuadraticBezierCurve3(a, b, c), g = new THREE.TubeGeometry(curve, 10, 1, 9), p = g.attributes.position, uv = g.attributes.uv;
    for (let i = 0; i < p.count; i++) { const t = uv.getX(i), o = curve.getPointAt(t), r = r0 + (r1 - r0) * t ** 0.7, q = V(p.getX(i), p.getY(i), p.getZ(i)).sub(o).multiplyScalar(r).add(o); p.setXYZ(i, q.x, q.y, q.z); }
    wood.add(g, bark, { material: toon('bark') });
  };
  tube(V(0, -0.3, 0), V(-top.x * 0.8, height * 0.3, -top.z * 0.8), top, 0.30, 0.13);
  const balls = [{ at: V(top.x, height * 0.74, top.z), r: wide * 0.58 }];
  for (let k = 0; k < clumps; k++) {
    const a = k * 2.4 + rnd() * 0.5, h = 0.50 + 0.52 * ((k * 0.618) % 1), out = wide * (0.22 + 0.62 * Math.sqrt(Math.max(0, 1 - ((h - 0.62) / 0.42) ** 2))) * (0.85 + 0.3 * rnd());
    const at = V(top.x + Math.cos(a) * out, h * height, top.z + Math.sin(a) * out);
    balls.push({ at, r: wide * (0.27 + 0.13 * rnd()) });
    if (k % 2 === 0) tube(top.clone().multiplyScalar(0.72 + 0.2 * rnd()), top.clone().lerp(at, 0.5).add(V(0, -0.25, 0)), at, 0.085, 0.03);
  }
  for (let k = 0; k < 6; k++) { const a = k * 1.047 + rnd() * 0.4; tube(V(0, 0.45, 0), V(Math.cos(a) * 0.28, 0.12, Math.sin(a) * 0.28), V(Math.cos(a) * 0.75, -0.18, Math.sin(a) * 0.75), 0.17, 0.05); }
  crown(s, seed, balls, cards, wide * 0.30);
  const root = wood.build('wood');
  root.add(mesh('leaves', surface('leaf'), s));
  return root;
}

function bush(seed) {
  const s = skin(), rnd = random(seed);
  crown(s, seed, Array.from({ length: 5 }, (_, k) => ({ at: V(k ? (rnd() - 0.5) * 1.1 : 0, k ? 0.28 : 0.40, k ? (rnd() - 0.5) * 1.1 : 0), r: k ? 0.36 + rnd() * 0.14 : 0.5 })), 60, 0.42);
  return mesh('leaves', surface('leaf'), s);
}

/** Rock with broad planes: the ball is cut flat from many sides. */
function rock(seed, tall = 1) {
  const rnd = random(seed), g = blob(1, 5, 0.10, seed * 3), p = g.attributes.position;
  const cuts = Array.from({ length: 15 }, () => { const y = rnd() * 1.5 - 0.5, a = rnd() * 6.283, w = Math.sqrt(Math.max(0.05, 1 - y * y)); return [V(Math.cos(a) * w, y, Math.sin(a) * w).normalize(), 0.62 + 0.24 * rnd()]; });
  const v = V(0, 0, 0);
  for (let i = 0; i < p.count; i++) {
    v.fromBufferAttribute(p, i);
    for (const [n, d] of cuts) { const over = v.dot(n) - d; if (over > 0) v.addScaledVector(n, -over * 0.93); }
    p.setXYZ(i, v.x, v.y * tall, v.z);
  }
  g.computeVertexNormals();
  return new Parts().add(g, (q, n) => mix(mix(0x8f8789, 0xc7bcb2, step(-0.4, 0.6, wobble(q.x * 2.2, q.y * 4, q.z * 2.2) + 0.5 * n.y)), 0x9fc25a, step(0.72, 0.86, n.y + 0.15 * wobble(q.x * 7, 0, q.z * 7))), { material: toon('rock') }).build('rock');
}

export default {
  grass_a: () => grass(1), grass_b: () => grass(2, { height: 0.34, count: 13, tip: 0xc6de68 }), grass_far: () => grass(3, { count: 9, height: 0.30, width: 0.05, spread: 0.34, joints: 2 }),
  flowers_white: () => flowers(4, 0xffffff, 0xffd257), flowers_blue: () => flowers(5, 0x8fb7ff, 0xf6f3ff), flowers_yellow: () => flowers(6, 0xffd84f, 0xff9f3a, 6),
  tree_a: () => tree(11), tree_b: () => tree(24, { height: 5.2, wide: 2.9, clumps: 12 }), tree_far: () => tree(7, { clumps: 6, cards: 46 }), bush: () => bush(3),
  rock_a: () => rock(2), rock_b: () => rock(5, 0.7), rock_c: () => rock(9, 1.6),
};
