// Plants and stones. Leaves are cards with a picture of a twig; everything else is geometry.
import * as THREE from 'three';
import { mergeVertices } from 'three/addons/utils/BufferGeometryUtils.js';
import { Parts, blob, color, loft, mix, random, rod, surface, wobble } from 'smartengine/kit';

const smoothstep = (a, b, x) => { const t = Math.min(1, Math.max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
const V = (x, y, z) => new THREE.Vector3(x, y, z);
const bark = surface('bark'), twigs = surface('branch'), limb = () => color(0x5e5146), leaf = surface('leaf'), needle = surface('needle'), blade = surface('grass'), stone = surface('stone');

/** Collects triangles with colour, normal and uv. */
class Skin {
  constructor() { this.p = []; this.n = []; this.c = []; this.uv = []; this.i = []; }
  point(p, n, c, u = 0, v = 0) {
    this.p.push(p.x, p.y, p.z); this.n.push(n.x, n.y, n.z); this.c.push(c.r, c.g, c.b); this.uv.push(u, v);
    return this.p.length / 3 - 1;
  }
  mesh(name, material) {
    const g = new THREE.BufferGeometry();
    for (const [key, list, size] of [['position', this.p, 3], ['normal', this.n, 3], ['color', this.c, 3], ['uv', this.uv, 2]]) g.setAttribute(key, new THREE.Float32BufferAttribute(list, size));
    g.setIndex(this.i);
    const mesh = new THREE.Mesh(g, material);
    mesh.name = name;
    return mesh;
  }
  tube(path, radii, sides, paint) {
    const start = this.p.length / 3;
    path.forEach((at, k) => {
      const way = path[Math.min(k + 1, path.length - 1)].clone().sub(path[Math.max(k - 1, 0)]).normalize();
      const a = Math.abs(way.y) < 0.9 ? V(0, 1, 0) : V(1, 0, 0), s = a.clone().cross(way).normalize(), t = way.clone().cross(s);
      for (let i = 0; i <= sides; i++) {
        const w = i / sides * Math.PI * 2, n = s.clone().multiplyScalar(Math.cos(w)).addScaledVector(t, Math.sin(w));
        this.point(at.clone().addScaledVector(n, radii[k]), n, paint(at, k));
      }
    });
    for (let k = 0; k + 1 < path.length; k++) for (let i = 0; i < sides; i++) {
      const a = start + k * (sides + 1) + i, b = a + sides + 1;
      this.i.push(a, a + 1, b, a + 1, b + 1, b);
    }
  }
  /** A card that bends down at its rim. */
  card(at, normal, up, size, light, crown) {
    const s = up.clone().cross(normal).normalize(), t = normal.clone().cross(s).normalize(), ids = [];
    for (let j = 0; j < 3; j++) for (let i = 0; i < 3; i++) {
      const x = i - 1, y = j - 1, p = at.clone().addScaledVector(s, x * size / 2).addScaledVector(t, y * size / 2).addScaledVector(normal, -0.13 * size * (x * x + y * y));
      ids.push(this.point(p, p.clone().sub(crown).normalize().multiplyScalar(0.75).addScaledVector(normal, 0.25).add(V(0, 0.15, 0)).normalize(), light, i / 2, 1 - j / 2));
    }
    for (const [a, b, c, d] of [[0, 1, 3, 4], [1, 2, 4, 5], [3, 4, 6, 7], [4, 5, 7, 8]]) this.i.push(ids[a], ids[b], ids[c], ids[b], ids[d], ids[c]);
  }
}

function broadleaf(seed, { height = 7, spread = 3.2, clusters = 230, size = 1.15, simple = false } = {}) {
  const rnd = random(seed), wood = new Skin(), thin = new Skin(), leaves = new Skin(), tips = [];
  const crown = V(0, height * 0.6, 0), grey = color(0xffffff);
  const grow = (from, way, length, radius, depth) => {
    const steps = depth === 0 ? 7 : 4, path = [from.clone()], radii = [radius * (depth === 0 ? 1.5 : 1)], d = way.clone();
    for (let i = 1; i <= steps; i++) {
      d.add(V(rnd() - 0.5, depth === 0 ? 0.1 : 0.22, rnd() - 0.5).multiplyScalar(depth === 0 ? 0.16 : 0.42)).normalize();
      path.push(path[i - 1].clone().addScaledVector(d, length / steps));
      radii.push(radius * (1 - 0.62 * i / steps));
    }
    if (simple || depth === 0) wood.tube(path, radii, simple ? 4 : 10, () => grey);
    else thin.tube(path, radii, depth === 1 ? 6 : 4, limb);
    if (depth === (simple ? 1 : 3)) { tips.push(path[steps]); return; }
    const kids = depth === 0 ? 8 : 4;
    for (let k = 0; k < kids; k++) {
      const t = depth === 0 ? 0.38 + 0.62 * k / (kids - 1) : 0.4 + 0.6 * k / (kids - 1), i = Math.min(steps, Math.round(t * steps));
      const around = k * 2.4 + rnd(), out = V(Math.cos(around), 0.35 + 0.6 * (depth === 0 ? t : rnd()), Math.sin(around)).normalize();
      grow(path[i], depth === 0 ? out : out.multiplyScalar(0.9).add(d).normalize(), length * (depth === 0 ? spread / height * (1.15 - 0.5 * t) : 0.62), radii[i] * 0.62, depth + 1);
    }
  };
  grow(V(0, -0.15, 0), V(0, 1, 0), height * 0.78, height * 0.026, 0);
  // The crown is a heap of rounded clumps, each lit from above, with dark gaps between them.
  const clumps = Array.from({ length: simple ? 9 : 13 }, (_, k) => {
    const y = k === 0 ? 0.95 : -0.75 + 1.6 * ((k * 0.618) % 1), a = k * 2.4 + rnd() * 0.8, r = Math.sqrt(Math.max(0.02, 1 - y * y)) * (0.62 + 0.2 * rnd());
    return { at: V(Math.cos(a) * r * spread, height * 0.64 + y * height * 0.25, Math.sin(a) * r * spread), size: spread * (0.34 + 0.2 * rnd()) };
  });
  for (let k = 0; k < clusters; k++) {
    let at, centre = crown, normal, light;
    if (!simple && k % 5 === 0) { // loose twigs at the ends of the branches
      at = tips[Math.floor(rnd() * tips.length)].clone().add(V(rnd() - 0.5, rnd() - 0.5, rnd() - 0.5).multiplyScalar(0.6));
      normal = at.clone().sub(crown).normalize();
      light = 0.55;
    } else for (let tries = 0; tries < 6; tries++) {
      const clump = clumps[k % clumps.length], a = rnd() * 6.283, y = 1 - 1.55 * rnd() ** 1.15, r = Math.sqrt(Math.max(0, 1 - y * y));
      normal = V(Math.cos(a) * r, y, Math.sin(a) * r);
      at = clump.at.clone().addScaledVector(normal, clump.size * (0.82 + 0.26 * rnd()));
      centre = clump.at.clone().lerp(crown, 0.3);
      light = (0.58 + 0.42 * smoothstep(-0.55, 0.75, y)) * (0.74 + 0.26 * Math.min(1, Math.max(0, (at.y / height - 0.35) / 0.5)));
      if (!clumps.some((c) => c !== clump && at.distanceTo(c.at) < c.size * 0.85)) break;
    }
    normal = normal.clone().add(V(rnd() - 0.5, 0.35 + rnd() * 0.5, rnd() - 0.5).multiplyScalar(0.9)).normalize();
    leaves.card(at, normal, V(rnd() - 0.5, rnd() - 0.5, rnd() - 0.5).normalize(), size * (0.8 + rnd() * 0.5), color(0xffffff).multiplyScalar(light), centre);
  }
  const root = new THREE.Group();
  root.add(wood.mesh('wood', bark), leaves.mesh('leaves', leaf));
  if (!simple) root.add(thin.mesh('branches', twigs));
  return root;
}

function pine(seed, height = 8) {
  const rnd = random(seed), wood = new Skin(), leaves = new Skin(), white = color(0xffffff), path = [], radii = [];
  const lean = rnd() * 6.283;
  for (let i = 0; i <= 10; i++) {
    const t = i / 10, bend = Math.sin(t * 2.6) * 0.9 + 0.25 * Math.sin(t * 7 + seed);
    path.push(V(Math.cos(lean) * bend, -0.15 + t * height, Math.sin(lean) * bend));
    radii.push(0.21 * (1 - 0.85 * t));
  }
  const thin = new Skin();
  wood.tube(path, radii, 9, () => white);
  for (let k = 0; k < 17; k++) {
    const t = 0.38 + 0.62 * k / 16, from = path[Math.min(10, Math.round(t * 10))], a = k * 2.4 + rnd(), len = (1.15 - t) * 3.9 + 0.5;
    const branch = [0, 0.33, 0.66, 1].map((s) => from.clone().add(V(Math.cos(a) * len * s, len * (0.12 * s + 0.16 * Math.sin(s * 3)), Math.sin(a) * len * s)));
    thin.tube(branch, [0.075, 0.05, 0.032, 0.012].map((r) => r * (1.4 - t)), 5, limb);
    for (let c = 0; c < 30; c++) { // clouds of tufts that point upwards
      const s = 0.4 + 0.65 * rnd(), side = (rnd() - 0.5) * len * 0.75;
      const at = from.clone().add(V(Math.cos(a) * len * s - Math.sin(a) * side, len * 0.24 * s + 0.04 + rnd() * 0.2, Math.sin(a) * len * s + Math.cos(a) * side));
      const n = V((rnd() - 0.5) * 1.5, 1, (rnd() - 0.5) * 1.5).normalize();
      leaves.card(at, n, V(rnd() - 0.5, 0.3, rnd() - 0.5).normalize(), 0.6 + rnd() * 0.35, color(0xffffff).multiplyScalar(0.6 + 0.3 * rnd() + 0.1 * s), at.clone().add(V(0, -0.8, 0)));
    }
  }
  const root = new THREE.Group();
  root.add(wood.mesh('wood', bark), thin.mesh('branches', twigs), leaves.mesh('needles', needle));
  return root;
}

function bush(seed) {
  const rnd = random(seed), leaves = new Skin(), crown = V(0, 0.1, 0);
  for (let k = 0; k < 46; k++) {
    const a = rnd() * 6.283, y = rnd(), r = Math.sqrt(1 - y * y * 0.85) * (0.6 + 0.4 * rnd());
    const at = V(Math.cos(a) * r * 0.75, 0.1 + y * 0.75, Math.sin(a) * r * 0.75), n = at.clone().sub(crown).normalize().add(V(0, 0.35, 0)).normalize();
    leaves.card(at, n, V(rnd() - 0.5, rnd(), rnd() - 0.5).normalize(), 0.62 + rnd() * 0.25, color(0xffffff).multiplyScalar(0.45 + 0.55 * y), crown);
  }
  return leaves.mesh('leaves', leaf);
}

/** Tapered, bending blades from one root. */
function tuft(seed, { count, height, width, spread, lean, tones, joints = 3 }) {
  const rnd = random(seed), skin = new Skin();
  for (let b = 0; b < count; b++) {
    const a = rnd() * 6.283, r = Math.sqrt(rnd()) * spread, h = height * (0.55 + 0.6 * rnd()), l = lean * (0.3 + rnd()) * h, tone = mix(tones[0], tones[1], rnd());
    const root = V(Math.cos(a) * r, -0.02, Math.sin(a) * r), turn = a + (rnd() - 0.5) * 2.2, way = V(Math.cos(turn), 0, Math.sin(turn)), side = V(-way.z, 0, way.x), start = skin.p.length / 3;
    for (let j = 0; j <= joints; j++) {
      const t = j / joints, w = width * (1 - t * t) * (0.8 + 0.2 * Math.sin(t * 3)), c = root.clone().addScaledVector(way, l * t * t).add(V(0, h * t * (1 - 0.18 * lean * t), 0));
      // Normals mostly up: a meadow is lit like the ground it stands on.
      const n = V(0, 1, 0).addScaledVector(way, -0.35), light = tone.clone().multiplyScalar(0.38 + 0.62 * t);
      if (j === joints) skin.point(c, n.clone().normalize(), light);
      else for (const s of [-1, 1]) skin.point(c.clone().addScaledVector(side, s * w / 2), n.clone().addScaledVector(side, s * 0.35).normalize(), light);
    }
    for (let j = 0; j < joints; j++) {
      const i = start + j * 2;
      if (j === joints - 1) skin.i.push(i, i + 1, i + 2); else skin.i.push(i, i + 1, i + 2, i + 1, i + 3, i + 2);
    }
  }
  return skin;
}
const grass = (seed, options) => tuft(seed, { count: 26, height: 0.2, width: 0.0065, spread: 0.13, lean: 0.7, tones: [0x5d7a2a, 0xa3b45a], ...options }).mesh('blades', blade);

function flowers(seed) {
  const rnd = random(seed), skin = tuft(seed, { count: 16, height: 0.24, width: 0.007, spread: 0.12, lean: 0.5, tones: [0x55752c, 0x86a044] });
  for (let k = 0; k < 6; k++) {
    const at = V((rnd() - 0.5) * 0.3, 0.22 + rnd() * 0.12, (rnd() - 0.5) * 0.3), up = V((rnd() - 0.5) * 0.6, 1, (rnd() - 0.5) * 0.6).normalize();
    skin.tube([V(at.x * 0.4, 0, at.z * 0.4), at], [0.0022, 0.0016], 3, () => color(0x6f8c3a));
    const s = V(1, 0, 0).cross(up).normalize(), t = up.clone().cross(s);
    for (let p = 0; p < 11; p++) {
      const a = p / 11 * 6.283, way = s.clone().multiplyScalar(Math.cos(a)).addScaledVector(t, Math.sin(a)), side = up.clone().cross(way), n = up.clone().addScaledVector(way, 0.2).normalize();
      const i = [[0.004, 0.0015], [0.004, -0.0015], [0.014, 0.0035], [0.014, -0.0035], [0.02, 0]].map(([r, w]) => skin.point(at.clone().addScaledVector(way, r).addScaledVector(side, w).addScaledVector(up, r * 0.12), n, color(0xf7f5ee)));
      skin.i.push(i[0], i[1], i[2], i[1], i[3], i[2], i[2], i[3], i[4]);
    }
    const c = skin.point(at.clone().addScaledVector(up, 0.005), up, color(0xf2b81c)), ring = Array.from({ length: 7 }, (_, q) => skin.point(at.clone().addScaledVector(s, Math.cos(q / 6 * 6.283) * 0.0055).addScaledVector(t, Math.sin(q / 6 * 6.283) * 0.0055), up, color(0xe09a10)));
    for (let q = 0; q < 6; q++) skin.i.push(c, ring[q], ring[q + 1]);
  }
  return skin.mesh('flowers', blade);
}

function sunflower(seed) {
  const rnd = random(seed), skin = new Skin(), h = 1.45 + rnd() * 0.5, nod = 0.35 + rnd() * 0.35, green = [0x55752f, 0x86a548];
  const path = Array.from({ length: 9 }, (_, i) => { const t = i / 8; return V(0.03 * Math.sin(t * 5 + seed), t * h, -0.16 * Math.pow(t, 5)); });
  skin.tube(path, path.map((_, i) => 0.017 - i * 0.0009), 7, (p) => mix(0x7d9a45, 0x93ab58, p.y / h));
  // Heart-shaped leaves on stalks.
  for (let k = 0; k < 11; k++) {
    const t = 0.14 + 0.72 * k / 10, a = k * 2.4 + rnd() * 0.5, size = 0.30 * (1 - 0.45 * t) * (0.8 + rnd() * 0.4), from = path[Math.round(t * 8)];
    const way = V(Math.cos(a), 0.28, Math.sin(a)).normalize(), side = V(-Math.sin(a), 0, Math.cos(a)), base = from.clone().addScaledVector(way, 0.11), tone = mix(green[0], green[1], rnd());
    skin.tube([from, base], [0.006, 0.0045], 4, () => color(0x8aa552));
    const rows = 7, ids = [];
    for (let j = 0; j <= rows; j++) {
      const s = j / rows, w = size * 0.52 * Math.pow(Math.sin(Math.PI * Math.min(1, 0.16 + s * 0.84)), 0.75), droop = V(0, -size * 0.75 * s * s, 0);
      for (let i = -2; i <= 2; i++) {
        const e = i / 2, wave = 0.018 * Math.sin(s * 14 + i * 2) * Math.abs(e), p = base.clone().addScaledVector(way, size * s).addScaledVector(side, e * w).add(droop).add(V(0, 0.05 * Math.abs(e) * w / size + wave, 0));
        ids.push(skin.point(p, V(way.x * 0.4 * s, 1, way.z * 0.4 * s).addScaledVector(side, -e * 0.35).normalize(), tone.clone().multiplyScalar(i === 0 ? 1.3 : 0.85 + 0.15 * s)));
      }
    }
    for (let j = 0; j < rows; j++) for (let i = 0; i < 4; i++) { const q = j * 5 + i; skin.i.push(ids[q], ids[q + 5], ids[q + 1], ids[q + 1], ids[q + 5], ids[q + 6]); }
  }
  // Head: faces -Z and a little up.
  const at = path[8].clone(), face = V(0, 0.55 - nod, -1).normalize(), s = V(1, 0, 0), t = face.clone().cross(s).normalize(), R = 0.082;
  const place = (r, a, lift) => at.clone().addScaledVector(s, Math.cos(a) * r).addScaledVector(t, Math.sin(a) * r).addScaledVector(face, lift);
  for (const [layer, count] of [[0, 21], [1, 17]]) for (let k = 0; k < count; k++) { // petals
    const a = (k + layer * 0.5) / count * 6.283 + (rnd() - 0.5) * 0.12, len = 0.085 + rnd() * 0.025, w = 0.019, up = (layer ? 0.012 : 0.004) + rnd() * 0.012, tone = mix(0xffb200, 0xffd22e, rnd());
    const out = s.clone().multiplyScalar(Math.cos(a)).addScaledVector(t, Math.sin(a)), across = face.clone().cross(out), ids = [];
    for (let j = 0; j <= 4; j++) {
      const q = j / 4, c = place(R * 0.9 + len * q, a, up + 0.03 * Math.sin(q * 2.6) - 0.03 * q * q * layer), ww = w * Math.sin(Math.PI * (0.18 + 0.8 * q));
      for (const e of [-1, 1]) ids.push(skin.point(c.clone().addScaledVector(across, e * ww), face.clone().addScaledVector(across, e * 0.4).addScaledVector(out, 0.2).normalize(), tone.clone().multiplyScalar(0.8 + 0.2 * q)));
    }
    for (let j = 0; j < 4; j++) skin.i.push(ids[j * 2], ids[j * 2 + 1], ids[j * 2 + 2], ids[j * 2 + 1], ids[j * 2 + 3], ids[j * 2 + 2]);
  }
  const rings = 9, sides = 26, disc = [];
  for (let j = 0; j <= rings; j++) for (let i = 0; i < sides; i++) { // seeds
    const r = R * j / rings, bump = (i + j) % 2 ? 0.0035 : 0, a = (i + j * 0.5) / sides * 6.283;
    disc.push(skin.point(place(r, a, 0.016 + 0.012 * Math.cos(j / rings * 1.5) + bump), face.clone().addScaledVector(place(r, a, 0).sub(at), 4).normalize(), j < 3 ? mix(0x6b6a2a, 0x57401c, rnd()) : j < 6 ? mix(0x3a2412, 0x4d3018, rnd()) : mix(0x8a5a18, 0xb27a1e, rnd())));
  }
  for (let j = 0; j < rings; j++) for (let i = 0; i < sides; i++) { const a = disc[j * sides + i], b = disc[j * sides + (i + 1) % sides], c = disc[(j + 1) * sides + i], d = disc[(j + 1) * sides + (i + 1) % sides]; skin.i.push(a, c, b, b, c, d); }
  const back = skin.point(place(0, 0, -0.035), face.clone().negate(), color(0x7d9a45)), rim = Array.from({ length: 17 }, (_, i) => skin.point(place(R * 1.08, -i / 16 * 6.283, 0.004), face.clone().negate(), color(0x6d8a3a)));
  for (let i = 0; i < 16; i++) skin.i.push(back, rim[i], rim[i + 1]);
  return skin.mesh('sunflower', surface('petal'));
}

/** Broken by planes, then worn: rounded edges, pits and cracks, dark and damp where it stands in the sand. */
function rock(seed, size, tones, cuts = 9) {
  const rnd = random(seed), g = mergeVertices(new THREE.IcosahedronGeometry(1, 11).deleteAttribute('uv').deleteAttribute('normal')), p = g.attributes.position;
  const planes = Array.from({ length: cuts }, () => [V(rnd() - 0.5, rnd() - 0.5, rnd() - 0.5).normalize(), 0.6 + rnd() * 0.28]);
  const v = V(0, 0, 0), stretch = [1, 0.6 + rnd() * 0.22, 0.75 + rnd() * 0.3], n3 = (q, f, o) => wobble(q.x * f + o + 0.7 * wobble(q.y * f, q.z * f, o), q.y * f + 0.7 * wobble(q.z * f, o, q.x * f), q.z * f - o);
  const pit = new Float32Array(p.count);
  for (let i = 0; i < p.count; i++) {
    v.fromBufferAttribute(p, i).normalize();
    const rough = v.clone();
    for (const [n, d] of planes) { const over = v.dot(n) - d; if (over > -0.09) v.addScaledVector(n, -(over + 0.09) * (over > 0.09 ? 1 - 0.09 / (over + 0.09) : (over + 0.09) / 0.36)); } // soft cut
    const crack = Math.max(0, 1 - Math.abs(n3(rough, 2.1, seed)) * 9), bumps = 0.045 * n3(rough, 3.1, seed + 3) + 0.022 * n3(rough, 7.3, seed + 5) + 0.011 * n3(rough, 15, seed + 8);
    pit[i] = crack * 0.6 + Math.max(0, -bumps * 9);
    v.multiplyScalar(1 + bumps - 0.035 * crack);
    p.setXYZ(i, v.x * size * stretch[0], v.y * size * stretch[1], v.z * size * stretch[2]);
  }
  g.computeVertexNormals();
  const c = new Float32Array(p.count * 3);
  for (let i = 0; i < p.count; i++) {
    const y = p.getY(i) / (size * stretch[1]), tone = mix(tones[0], tones[1], 0.5 + 0.5 * n3(v.fromBufferAttribute(p, i).divideScalar(size), 1.6, seed));
    tone.multiplyScalar((1 - 0.4 * Math.min(1, pit[i])) * (0.55 + 0.45 * smoothstep(-0.55, 0.05, y))).toArray(c, i * 3);
  }
  g.setAttribute('color', new THREE.BufferAttribute(c, 3));
  const mesh = new THREE.Mesh(g, stone);
  mesh.name = 'stone';
  return mesh;
}

/** Small stone with few triangles, for the bed of the track. */
function chip(seed, tones) {
  const rnd = random(seed), g = new THREE.DodecahedronGeometry(1, 0), p = g.attributes.position, moved = new Map(), v = V(0, 0, 0);
  for (let i = 0; i < p.count; i++) {
    v.fromBufferAttribute(p, i);
    const key = v.toArray().map((c) => c.toFixed(3)).join();
    if (!moved.has(key)) moved.set(key, v.clone().multiplyScalar(0.72 + rnd() * 0.5).multiply(V(1, 0.7, 0.85)));
    p.setXYZ(i, ...moved.get(key).toArray());
  }
  g.computeVertexNormals();
  const tone = mix(tones[0], tones[1], rnd());
  return new Parts().add(g, () => tone.clone().multiplyScalar(0.9 + rnd() * 0.2), { material: surface('pebble') }).build('chip');
}

/** Four concrete legs: breaks the waves. */
function tetrapod() {
  const parts = new Parts(), dirs = [[0, 1, 0], ...[0, 1, 2].map((k) => [Math.cos(k * 2.0944) * 0.943, -0.333, Math.sin(k * 2.0944) * 0.943])];
  for (const d of dirs) {
    const q = new THREE.Quaternion().setFromUnitVectors(V(0, 1, 0), V(...d)), e = new THREE.Euler().setFromQuaternion(q), r = [0.40, 0.385, 0.29, 0.255, 0.21, 0], y = [-0.1, 0.1, 0.8, 1.0, 1.05, 1.05];
    parts.add(new THREE.LatheGeometry(y.map((h, i) => new THREE.Vector2(r[i], h)), 20), (p) => mix(0x8f8b80, 0xffffff, 0.5 + p.y * 0.55 + 0.25 * wobble(p.x * 2, p.y * 2, p.z * 2)), { turn: [e.x, e.y, e.z], material: surface('concrete') });
  }
  return parts.build('body');
}

export default {
  tree_a: () => broadleaf(3, { clusters: 400, size: 1.0 }), tree_b: () => broadleaf(8, { height: 8.6, spread: 3.7, clusters: 470, size: 1.08 }),
  tree_far_a: () => broadleaf(5, { clusters: 84, size: 1.75, simple: true }), tree_far_b: () => broadleaf(9, { height: 9, spread: 3.4, clusters: 88, size: 1.9, simple: true }),
  pine: () => pine(4), bush: () => bush(2),
  grass_a: () => grass(1), grass_b: () => grass(2, { count: 22, height: 0.3, tones: [0x66802f, 0xb9b56a] }), grass_far: () => grass(3, { count: 12, height: 0.26, width: 0.02, spread: 0.3, joints: 2 }),
  weed: () => tuft(4, { count: 14, height: 0.42, width: 0.016, spread: 0.07, lean: 1.0, tones: [0x4f7026, 0x8fa84c], joints: 5 }).mesh('blades', blade),
  flowers: () => flowers(7), sunflower_a: () => sunflower(1), sunflower_b: () => sunflower(6),
  chip_a: () => chip(1, [0x8c877d, 0xb5afa4]), chip_b: () => chip(5, [0x77736c, 0x9c968c]), chip_c: () => chip(9, [0x9a7f66, 0xb39a80]),
  rock_a: () => rock(3, 0.8, [0x85838a, 0xbcbac0]), rock_b: () => rock(11, 0.6, [0x75747b, 0xaeacb2]), tetrapod,
};
