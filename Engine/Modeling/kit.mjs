// Modelling kit on top of Three.js, imported as 'smartengine/kit'. See: smart guide models
import * as THREE from 'three';
import { mergeGeometries, mergeVertices } from 'three/addons/utils/BufferGeometryUtils.js';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

/** Reads a file below assets/data: take sizes from the data the rules use, and collision and looks stay together. */
export const data = (path) => JSON.parse(readFileSync(join(process.env.SMART_DATA, path), 'utf8'));

/** Seeded random numbers, so that rebuilding gives the same files. */
export function random(seed) {
  return () => {
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** Smooth value in -1..1 that depends only on the position: shared corners stay together. */
export const wobble = (x, y, z) =>
  (Math.sin(x * 2.3 + y * 1.1 + 0.7) + Math.sin(y * 2.9 - z * 1.7 + 2.1) + Math.sin(z * 2.1 + x * 1.3 + 4.2)) / 3;

export const color = (hex) => new THREE.Color(hex);
export const mix = (a, b, t) => color(a).lerp(color(b), Math.min(1, Math.max(0, t)));

export const matte = new THREE.MeshStandardMaterial({ name: 'matte', vertexColors: true, roughness: 0.85, metalness: 0 });
export const glossy = new THREE.MeshStandardMaterial({ name: 'glossy', vertexColors: true, roughness: 0.3, metalness: 0 });
export const gold = new THREE.MeshStandardMaterial({ name: 'gold', color: 0xffc02e, roughness: 0.28, metalness: 0.75, emissive: 0xc06a00, emissiveIntensity: 0.35 });
export const glow = (hex, strength = 2) =>
  new THREE.MeshStandardMaterial({ name: 'glow', color: hex, roughness: 0.4, emissive: hex, emissiveIntensity: strength });

/** A real surface: the game puts its textures on by this name (Surfaces in the view). The paint of a part tints it.
 *  pieces: every part shows another place of the texture, as boards cut from different trees do. */
export const surface = (name, roughness = 0.8, { pieces = false } = {}) => {
  const material = (surfaces[name] ??= new THREE.MeshStandardMaterial({ name, vertexColors: true, roughness, metalness: 0 }));
  if (pieces) material.userData.pieces = true;
  return material;
};
const surfaces = {};

/** A material for the anime look (ToonLook in the view). map: a texture. Its lines have no gaps at sharp edges: the model
 *  carries a second set of normals for them, in UV2. */
export const toon = (name, { map } = {}) => {
  const material = (surfaces[name] ??= new THREE.MeshStandardMaterial({ name, vertexColors: true, roughness: 0.8, metalness: 0, ...(map && { map }) }));
  material.userData.lines = true;
  return material;
};

/** Pixel texture. paint(x, y) => colour (or [colour, alpha]), y counting down from the top. */
export function texture(width, height, paint, { smooth = false } = {}) {
  const pixels = new Uint8Array(width * height * 4);
  for (let y = 0; y < height; y++)
    for (let x = 0; x < width; x++) {
      const [c, alpha = 1] = [paint(x, y)].flat(), hex = color(c).getHex(), i = ((height - 1 - y) * width + x) * 4;
      pixels.set([hex >> 16, (hex >> 8) & 255, hex & 255, Math.round(alpha * 255)], i);
    }
  const t = new THREE.DataTexture(pixels, width, height);
  t.colorSpace = THREE.SRGBColorSpace;
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.magFilter = smooth ? THREE.LinearFilter : THREE.NearestFilter;
  t.minFilter = smooth ? THREE.LinearMipmapLinearFilter : THREE.NearestMipmapLinearFilter;
  t.needsUpdate = true;
  return t;
}

/** Material showing a texture; the paint of a part tints it. */
export const textured = (map, options = {}) =>
  new THREE.MeshStandardMaterial({ name: 'textured', map, vertexColors: true, roughness: 0.85, metalness: 0, ...options });

// Geometry shorthands. Sizes in metres, centred on the origin.
export const box = (width, height, depth, radius = 0.05, segments = 2) =>
  new RoundedBoxGeometry(width, height, depth, segments, Math.min(radius, width / 2.01, height / 2.01, depth / 2.01));
export const ball = (radius, around = 24, rows = 16) => new THREE.SphereGeometry(radius, around, rows);
export const rod = (top, bottom, height, around = 12) => new THREE.CylinderGeometry(top, bottom, height, around);
/** Turns a profile of [distance from the axis, y] points, bottom to top, around the Y axis. */
export const lathe = (points, around = 32) => new THREE.LatheGeometry(points.map((p) => new THREE.Vector2(...p)), around);
/** Extra points on a smooth curve through [x, y] points, e.g. for lathe. */
export const smooth = (points, count = 24) =>
  new THREE.SplineCurve(points.map((p) => new THREE.Vector2(...p))).getPoints(count).map((p) => [Math.max(0, p.x), p.y]);

/** Collects coloured geometry and merges it into one mesh per material. */
export class Parts {
  constructor() { this.byMaterial = new Map(); }

  /**
   * paint: colour, or (position, normal) => colour. at/turn/scale place the part. flat: faceted shading.
   */
  add(geometry, paint = 0xffffff, { at = [0, 0, 0], turn = [0, 0, 0], scale = 1, flat = false, material = matte } = {}) {
    let g = geometry.clone();
    const keep = ['position', 'normal', ...(material.map ? ['uv'] : [])];
    for (const name of Object.keys(g.attributes)) if (!keep.includes(name)) g.deleteAttribute(name);
    const s = Array.isArray(scale) ? scale : [scale, scale, scale];
    g.applyMatrix4(new THREE.Matrix4().compose(new THREE.Vector3(...at),
      new THREE.Quaternion().setFromEuler(new THREE.Euler(...turn)), new THREE.Vector3(...s)));
    if (g.index) g = g.toNonIndexed();
    if (s[0] * s[1] * s[2] < 0) flipWinding(g); // mirrored parts would be inside out
    if (flat) g.computeVertexNormals();
    const p = g.attributes.position, n = g.attributes.normal, list = this.byMaterial.get(material) ?? [];
    // The alpha of the vertex colours carries the number of the part to the shader; the surfaces are opaque.
    const size = material.userData.pieces ? 4 : 3, piece = ((list.length * 0.618034) % 1) * 0.9 + 0.05, colors = new Float32Array(p.count * size);
    const pos = new THREE.Vector3(), nor = new THREE.Vector3();
    const fixed = typeof paint === 'function' ? null : color(paint);
    for (let i = 0; i < p.count; i++) {
      pos.fromBufferAttribute(p, i);
      nor.fromBufferAttribute(n, i);
      (fixed ?? paint(pos, nor)).toArray(colors, i * size);
      if (size === 4) colors[i * 4 + 3] = piece;
    }
    g.setAttribute('color', new THREE.BufferAttribute(colors, size));
    list.push(g);
    this.byMaterial.set(material, list);
    return this;
  }

  /** One node holding everything added so far. */
  build(name, at = [0, 0, 0]) {
    const node = new THREE.Group();
    node.name = name;
    node.position.set(...at);
    for (const [material, list] of this.byMaterial) {
      const g = mergeVertices(mergeGeometries(list));
      if (!material.vertexColors) g.deleteAttribute('color');
      if (material.userData.lines) addLineNormals(g);
      const mesh = new THREE.Mesh(g, material);
      mesh.name = `${name}_${material.name}`;
      node.add(mesh);
    }
    return node;
  }
}

/** Mean normal of all corners at the same place, as two numbers (octahedron) + 8. */
function addLineNormals(g) {
  const p = g.attributes.position, n = g.attributes.normal, sums = new Map(), uv = new Float32Array(p.count * 2);
  const key = (i) => `${Math.round(p.getX(i) * 1e5)},${Math.round(p.getY(i) * 1e5)},${Math.round(p.getZ(i) * 1e5)}`;
  for (let i = 0; i < p.count; i++) {
    const sum = sums.get(key(i)) ?? [0, 0, 0];
    [n.getX(i), n.getY(i), n.getZ(i)].forEach((v, k) => { sum[k] += v; });
    sums.set(key(i), sum);
  }
  for (let i = 0; i < p.count; i++) {
    let [x, y, z] = sums.get(key(i));
    const l = Math.abs(x) + Math.abs(y) + Math.abs(z);
    if (l < 1e-6) [x, y, z] = [n.getX(i), n.getY(i), n.getZ(i)];
    else [x, y, z] = [x / l, y / l, z / l];
    if (z < 0) [x, y] = [(1 - Math.abs(y)) * (x < 0 ? -1 : 1), (1 - Math.abs(x)) * (y < 0 ? -1 : 1)];
    uv.set([x + 8, y + 8], i * 2);
  }
  g.setAttribute('uv1', new THREE.BufferAttribute(uv, 2));
}

function flipWinding(geometry) {
  for (const { array, itemSize } of Object.values(geometry.attributes))
    for (let i = 0; i < array.length; i += itemSize * 3)
      for (let k = 0; k < itemSize; k++) [array[i + k], array[i + itemSize + k]] = [array[i + itemSize + k], array[i + k]];
}

/** Points of a rounded rectangle around the origin, counter-clockwise seen from above. */
export function outline(width, depth, radius, count) {
  const w = width / 2 - radius, d = depth / 2 - radius;
  const corners = [[w, d, 0], [-w, d, 1], [-w, -d, 2], [w, -d, 3]];
  const points = [], lengths = [];
  for (const [cx, cz, q] of corners)
    for (let i = 0; i <= 8; i++) {
      const a = (q + i / 8) * Math.PI / 2;
      points.push([cx + Math.cos(a) * radius, cz + Math.sin(a) * radius]);
    }
  points.push(points[0]);
  let total = 0;
  for (let i = 1; i < points.length; i++) lengths.push(total += Math.hypot(points[i][0] - points[i - 1][0], points[i][1] - points[i - 1][1]));
  const result = [];
  for (let k = 0, i = 0; k < count; k++) {
    const target = (k / count) * total;
    while (lengths[i] < target) i++;
    const start = i ? lengths[i - 1] : 0, t = (target - start) / (lengths[i] - start || 1);
    result.push([points[i][0] + (points[i + 1][0] - points[i][0]) * t, points[i][1] + (points[i + 1][1] - points[i][1]) * t]);
  }
  return result;
}

/** Skin over rings (top to bottom), each an array of [x, y, z] of the same length; closed at both ends. */
export function loft(rings) {
  const n = rings[0].length, position = [], index = [];
  for (const ring of rings) for (const p of ring) position.push(...p);
  for (let r = 0; r + 1 < rings.length; r++)
    for (let i = 0; i < n; i++) {
      const a = r * n + i, b = r * n + (i + 1) % n;
      index.push(a, b, a + n, b, b + n, a + n);
    }
  for (const [r, down] of [[0, false], [rings.length - 1, true]]) {
    const c = position.length / 3, ring = rings[r];
    position.push(...[0, 1, 2].map((k) => ring.reduce((s, p) => s + p[k], 0) / n));
    for (let i = 0; i < n; i++) {
      const a = r * n + i, b = r * n + (i + 1) % n;
      index.push(...(down ? [c, a, b] : [c, b, a]));
    }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(position, 3));
  g.setIndex(index);
  g.computeVertexNormals();
  return g;
}

/**
 * A lock of hair, a ribbon, a leaf: a flat, tapered strip along a smooth curve through points, with a ridge along its outer side.
 * width(t), thick(t): numbers or functions of 0 (root) .. 1 (tip). out: direction of the outer side at the root, or (point) => direction.
 */
export function strand(points, { width, thick, out = [0, 0, 1], steps = 14 }) {
  const of = (v, t) => (typeof v === 'function' ? v(t) : v), vec = (p) => new THREE.Vector3(...p);
  const curve = new THREE.CatmullRomCurve3(points.map(vec), false, 'centripetal'), rings = [];
  for (let i = 0; i <= steps; i++) {
    const t = i / steps, at = curve.getPoint(t), way = curve.getTangent(t), up = vec(typeof out === 'function' ? out(at) : out);
    const n = up.addScaledVector(way, -up.dot(way)).normalize(), side = n.clone().cross(way), w = Math.max(5e-4, of(width, t)) / 2, h = Math.max(3e-4, of(thick, t));
    rings.push([[1, 0], [0.55, 0.62], [0, 1], [-0.55, 0.62], [-1, 0], [0, -0.35]].map(([x, y]) => at.clone().addScaledVector(side, x * w).addScaledVector(n, y * h).toArray()));
  }
  return loft(rings);
}

/** Round lump with a wobbly surface. */
export function blob(radius, detail, amount, seed = 0) {
  const g = mergeVertices(new THREE.IcosahedronGeometry(radius, detail).deleteAttribute('uv').deleteAttribute('normal'));
  const p = g.attributes.position;
  for (let i = 0; i < p.count; i++) {
    const s = 1 + amount * wobble(p.getX(i) / radius * 1.7 + seed, p.getY(i) / radius * 1.7, p.getZ(i) / radius * 1.7 - seed);
    p.setXYZ(i, p.getX(i) * s, p.getY(i) * s, p.getZ(i) * s);
  }
  g.computeVertexNormals();
  return g;
}

/**
 * Animation from a pose function. pose(t in 0..1) returns, per node name, offsets from the rest pose:
 * p = position offset, r = rotation (Euler), s = scale factor.
 */
export function clip(root, name, seconds, pose, frames = 24) {
  const tracks = [], nodes = Object.keys(pose(0));
  const times = Array.from({ length: frames + 1 }, (_, i) => (i / frames) * seconds);
  const poses = times.map((t) => pose(t / seconds));
  for (const n of nodes) {
    const rest = root.getObjectByName(n);
    if (!rest) throw new Error(`${name}: no node ${n}`);
    const p = [], q = [], s = [];
    for (const all of poses) {
      const { p: dp = [0, 0, 0], r = [0, 0, 0], s: ds = [1, 1, 1] } = all[n];
      p.push(rest.position.x + dp[0], rest.position.y + dp[1], rest.position.z + dp[2]);
      new THREE.Quaternion().setFromEuler(new THREE.Euler(...r)).toArray(q, q.length);
      s.push(...ds);
    }
    tracks.push(new THREE.VectorKeyframeTrack(`${n}.position`, times, p),
      new THREE.QuaternionKeyframeTrack(`${n}.quaternion`, times, q),
      new THREE.VectorKeyframeTrack(`${n}.scale`, times, s));
  }
  return new THREE.AnimationClip(name, seconds, tracks);
}
