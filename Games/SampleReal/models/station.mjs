// The station and what stands around it. Sizes come from data/station.json, which the rules use as well.
import * as THREE from 'three';
import { Parts, box, clip, color, data, lathe, mix, random, rod, smooth, surface, wobble } from 'smartengine/kit';

const { solids } = data('station.json');
const [concrete, plaster, paint, rust, steel, stone, glass, lamp] = ['concrete', 'plaster', 'paint', 'rust', 'steel', 'stone', 'glass', 'lamp'].map((n) => surface(n));
const cut = (name) => ({ x: surface(`${name}_x`, 0.8, { pieces: true }), y: surface(`${name}_y`, 0.8, { pieces: true }), z: surface(`${name}_z`, 0.8, { pieces: true }) });
const seat = surface('seat_z', 0.6, { pieces: true }); // polished by many years of trousers
const wood = cut('wood'), board = cut('board'); // the dark frame, and the lighter boards inside
const rnd = random(12);
/** Old timber: every board a little different, darker towards the ground. */
const timber = (tone = 0xffffff, dark = 0) => { const k = 0.78 + rnd() * 0.34; return (p) => color(tone).multiplyScalar(k * (1 - dark * Math.max(0, 1 - p.y))); };
const plain = (hex) => () => color(hex);

/** Metre-wide slabs with worn edges and dark joints, the coping stones, the yellow line of raised dots. 8 m long. */
function platform() {
  const parts = new Parts(), L = 8, top = 0, depth = 4.3;
  const grey = (p) => color(0xffffff).multiplyScalar((p.y < -0.12 ? 0.72 : 0.97) + 0.05 * wobble(p.x, p.y * 2, p.z));
  parts.add(box(L, 1.3, 0.35, 0.01), grey, { at: [0, top - 0.84, 0.3], material: concrete });
  for (let i = 0; i < 9; i++) { // coping: hangs over the wall a little
    const w = L / 9;
    parts.add(box(w - 0.012, 0.17, 0.62, 0.018, 3), plain(mix(0xe6e1d6, 0xffffff, rnd())), { at: [-L / 2 + w * (i + 0.5), top - 0.085, 0.31], material: concrete });
  }
  parts.add(box(L, 0.1, depth - 0.6, 0.004), plain(0x4a4640), { at: [0, top - 0.075, 0.62 + (depth - 0.62) / 2], material: concrete }); // seen in the joints
  for (let i = 0; i < 4; i++) for (let k = 0; k < 2; k++) {
    const d = k ? 1.6 : 1.72;
    parts.add(box(1.985, 0.1, d - 0.014, 0.012, 2), plain(mix(0xdedad0, 0xfffdf8, rnd())), { at: [-3 + i * 2, top - 0.052 + rnd() * 0.004, (k ? 2.68 : 1.0) + d / 2], material: concrete });
  }
  for (let i = 0; i < Math.round(L / 0.3); i++) {
    const w = L / Math.round(L / 0.3), x = -L / 2 + w * (i + 0.5), tone = mix(0xd9a21c, 0xeebc3e, rnd());
    parts.add(box(w - 0.006, 0.05, 0.297, 0.004, 1), plain(tone), { at: [x, top - 0.021, 0.815], material: concrete });
    for (let a = 0; a < 5; a++) for (let b = 0; b < 5; b++)
      parts.add(rod(0.0085, 0.0125, 0.006, 8), plain(tone.clone().multiplyScalar(1.08)), { at: [x + (a - 2) * 0.057, top + 0.0065, 0.815 + (b - 2) * 0.057], material: concrete });
  }
  return parts.build('platform');
}

/** Rails, sleepers and their fastenings. 12 m along X, origin at the top of the bed. */
function track() {
  const parts = new Parts(), L = 12, gauge = 1.067;
  const shape = new THREE.Shape([[-0.062, 0], [0.062, 0], [0.062, 0.011], [0.012, 0.026], [0.009, 0.036], [0.009, 0.108], [0.032, 0.118], [0.032, 0.146], [0.024, 0.153], [-0.024, 0.153], [-0.032, 0.146], [-0.032, 0.118], [-0.009, 0.108], [-0.009, 0.036], [-0.012, 0.026], [-0.062, 0.011]].map((p) => new THREE.Vector2(...p)));
  for (const s of [-1, 1]) {
    const z = s * (gauge / 2 + 0.032);
    const g = new THREE.ExtrudeGeometry(shape, { depth: L - 0.008, bevelEnabled: false, steps: 1 }).translate(0, 0, -(L - 0.008) / 2).rotateY(Math.PI / 2);
    parts.add(g, plain(0xffffff), { at: [0, 0.06, z], material: rust });
    parts.add(box(L - 0.006, 0.004, 0.05, 0.001, 1), plain(0xffffff), { at: [0, 0.2135, z], material: steel }); // polished by the wheels
    for (const e of [-1, 1]) parts.add(box(0.3, 0.085, 0.022, 0.004, 1), plain(0xb0a59c), { at: [e * (L / 2 - 0.15), 0.128, z + 0.02], material: rust });
  }
  for (let i = 0; i < 20; i++) {
    const x = -L / 2 + (i + 0.5) * L / 20 + (rnd() - 0.5) * 0.03, tone = mix(0x4d4037, 0x7b6a5b, rnd());
    parts.add(box(0.22, 0.16, 2.1, 0.012, 2), (p) => tone.clone().multiplyScalar(0.85 + 0.2 * wobble(p.x * 9, 0, p.z * 3)), { at: [x, -0.022, (rnd() - 0.5) * 0.05], turn: [0, (rnd() - 0.5) * 0.02, 0], material: wood.z });
    for (const s of [-1, 1]) {
      const z = s * (gauge / 2 + 0.032);
      parts.add(box(0.17, 0.012, 0.3, 0.003, 1), plain(0xcfc4bb), { at: [x, 0.062, z], material: rust });
      for (const e of [-1, 1]) parts.add(box(0.03, 0.035, 0.05, 0.006, 1), plain(0xa89c92), { at: [x + e * 0.05, 0.085, z + e * 0.078], material: rust });
    }
  }
  return parts.build('track');
}

/** Wooden waiting room with a tiled roof. Origin: middle of its floor. */
function station() {
  const parts = new Parts(), W = 6.4, D = 4.4, H = 2.7, SILL = 0.92, HEAD = 2.02;
  const walls = [
    { at: [0, -D / 2 + 0.08], turn: 0, length: W, holes: [{ from: -1, to: 1, low: 0, high: 2.12, door: true }, { from: -2.75, to: -1.45, low: SILL, high: HEAD }, { from: 1.45, to: 2.75, low: SILL, high: HEAD }] },
    { at: [0, D / 2 - 0.08], turn: Math.PI, length: W, holes: [{ from: -1, to: 1, low: 0, high: 2.12, door: true }, { from: -2.75, to: -1.45, low: SILL, high: HEAD }, { from: 1.45, to: 2.75, low: SILL, high: HEAD }] },
    { at: [-W / 2 + 0.08, 0], turn: Math.PI / 2, length: D - 0.16, holes: [{ from: -0.95, to: 0.95, low: SILL, high: HEAD }] },
    { at: [W / 2 - 0.08, 0], turn: -Math.PI / 2, length: D - 0.16, holes: [{ from: -0.95, to: 0.95, low: SILL, high: HEAD }] },
  ];
  parts.add(box(6.8, 0.16, 4.7, 0.015), (p) => color(0xffffff).multiplyScalar(0.86 + 0.06 * wobble(p.x, 0, p.z)), { at: [0, -0.078, 0.05], material: surface('floor') });
  parts.add(box(6.72, 0.9, 4.6, 0.01), plain(0xa9a59b), { at: [0, -0.6, 0.05], material: concrete });
  for (const wall of walls) {
    const cos = Math.cos(wall.turn), sin = Math.sin(wall.turn), across = Math.abs(sin) > 0.5 ? wood.z : wood.x;
    /** x along the wall, y up, z = outwards negative. */
    const put = (geometry, paintIt, [x, y, z], material, tilt = 0) => parts.add(tilt ? geometry.clone().rotateX(tilt) : geometry, paintIt, { at: [wall.at[0] + x * cos + z * sin, y, wall.at[1] - x * sin + z * cos], turn: [0, wall.turn, 0], material });
    const strip = (low, high) => { // pieces of a row that no hole interrupts
      let pieces = [[-wall.length / 2, wall.length / 2]];
      for (const h of wall.holes) if (h.low < high - 1e-3 && h.high > low + 1e-3) pieces = pieces.flatMap(([a, b]) => [[a, Math.min(b, h.from)], [Math.max(a, h.to), b]].filter(([c, d]) => d - c > 0.02));
      return pieces;
    };
    for (let y = 0.03; y < SILL - 0.04; y += 0.148) for (const [a, b] of strip(y, y + 0.148)) { // lapped boards outside
      let from = a;
      while (b - from > 0.03) { const to = b - from < 2.6 ? b : from + 1.3 + rnd() * 0.9; put(box(to - from - 0.004, 0.172, 0.018, 0.003, 1), timber(0xf0e4d4, 0.28), [(from + to) / 2, y + 0.074, -0.072], across, 0.075); from = to; }
    }
    for (const [low, high] of [[0, SILL], [SILL, HEAD], [HEAD, 2.12], [2.12, H]]) for (const [a, b] of strip(low, high))
      put(box(b - a, high - low, 0.07, 0.002, 1), low === 0 ? plain(0xb3a595) : plain(0xffffff), [(a + b) / 2, (low + high) / 2, 0], low === 0 ? across : plaster);
    for (let y = 0.05; y < SILL - 0.05; y += 0.2) for (const [a, b] of strip(y, y + 0.2)) put(box(b - a, 0.194, 0.016, 0.003, 1), timber(0xf7e6d0), [(a + b) / 2, y + 0.1, 0.044], across === wood.x ? board.x : board.z);
    const posts = new Set([-wall.length / 2 + 0.06, wall.length / 2 - 0.06, ...wall.holes.flatMap((h) => [h.from - 0.05, h.to + 0.05])]);
    for (const x of posts) put(box(0.11, H, 0.13, 0.008), timber(0xc4ad95, 0.2), [x, H / 2, 0], wood.y);
    for (const [y, h] of [[SILL - 0.01, 0.07], [2.17, 0.1], [H - 0.08, 0.17]]) for (const [a, b] of strip(y - 0.02, y + 0.02)) put(box(b - a, h, 0.15, 0.006), timber(0xc4ad95), [(a + b) / 2, y, 0], across);
    for (const h of wall.holes) {
      const w = h.to - h.from, mid = (h.from + h.to) / 2;
      if (h.door) { // two doors, slid open to the sides
        for (const s of [-1, 1]) {
          const x = s * (w / 2 + 0.36), z = 0.1;
          for (const [px, pw] of [[-0.42, 0.07], [0.42, 0.07]]) put(box(pw, 2.05, 0.035, 0.004), timber(0xd2b897), [x + px, 1.05, z], wood.y);
          for (const [py, ph] of [[0.12, 0.2], [0.85, 0.07], [1.45, 0.03], [2.03, 0.08]]) put(box(0.78, ph, 0.03, 0.004), timber(0xd2b897), [x, py, z], across);
          put(box(0.78, 0.6, 0.012, 0.002), timber(0xdcc4a4), [x, 0.52, z], wood.y);
          put(box(0.78, 1.1, 0.005, 0.001, 1), plain(0xffffff), [x, 1.45, z], glass);
        }
        put(box(w, 0.05, 0.2, 0.004), timber(0xb59d84), [mid, 0.012, 0.03], across);
        continue;
      }
      put(box(w + 0.16, 0.045, 0.24, 0.006), timber(0xcab296), [mid, h.low + 0.03, -0.02], across);
      for (const s of [-1, 1]) { // two sliding sashes
        const x = mid + s * w / 4, z = s * 0.018, ww = w / 2 + 0.03, hh = h.high - h.low - 0.06, y = h.low + 0.05 + hh / 2;
        for (const e of [-1, 1]) { put(box(0.045, hh, 0.03, 0.004), timber(0xd2b897), [x + e * (ww / 2 - 0.022), y, z], wood.y); put(box(ww, 0.05, 0.03, 0.004), timber(0xd2b897), [x, y + e * (hh / 2 - 0.025), z], across); }
        put(box(0.018, hh, 0.02, 0.003), timber(0xd2b897), [x, y, z], wood.y);
        for (const e of [-1, 1]) put(box(ww, 0.018, 0.02, 0.003), timber(0xd2b897), [x, y + e * hh / 6, z], across);
        put(box(ww - 0.05, hh - 0.06, 0.004, 0.001, 1), plain(0xffffff), [x, y, z], glass);
      }
    }
  }
  // Roof: ridge along X, wide eaves over the platform.
  const slope = 0.47, ridge = H + 0.12 + (D / 2) * slope, ends = 0.55, eaves = { '-1': 1.45, 1: 0.85 }, half = W / 2 + ends;
  for (const s of [-1, 1]) {
    const run = D / 2 + eaves[s], length = run * Math.hypot(1, slope), angle = Math.atan(slope) * s, mid = [0, ridge - run / 2 * slope, s * run / 2];
    parts.add(box(half * 2 + 0.05, 0.035, length + 0.09, 0.003), timber(0xd6c0a6), { at: [mid[0], mid[1] - 0.012, mid[2]], turn: [angle, 0, 0], material: wood.x });
    for (let x = -half + 0.08; x <= half; x += 0.44) parts.add(box(0.055, 0.075, length - 0.06, 0.005, 1), timber(0xc4ad95), { at: [x, mid[1] - 0.085, mid[2]], turn: [angle, 0, 0], material: wood.z });
    const eave = [0, ridge - run * slope - 0.03, s * run];
    parts.add(box(half * 2, 0.13, 0.028, 0.004), timber(0xbda58c), { at: eave, material: wood.x });
    parts.add(tiles(half * 2 - 0.02, length + 0.07, s), (p, n) => { const c = Math.floor(p.x / 0.265) * 7.3 + Math.floor(p.z / 0.21) * 3.1; return mix(0x565c61, 0x858b8e, 0.5 + 0.5 * Math.sin(c * 12.9)); }, { at: [0, ridge + 0.035, 0], turn: [angle, 0, 0], material: surface('roof') });
    for (const e of [-1, 1]) parts.add(box(0.035, 0.2, length + 0.06, 0.004), timber(0xbda58c), { at: [e * half, mid[1] - 0.005, mid[2]], turn: [angle, 0, 0], material: wood.z });
    if (s < 0) for (const x of [-half + 0.5, 0, half - 0.5]) { // brackets under the front eaves
      parts.add(box(0.09, 0.09, 1.25, 0.008), timber(0xc4ad95), { at: [x, H - 0.12, -D / 2 - 0.55], material: wood.z });
      parts.add(box(0.08, 0.08, 1.15, 0.008), timber(0xc4ad95), { at: [x, H - 0.52, -D / 2 - 0.42], turn: [0.79, 0, 0], material: wood.z });
    }
  }
  parts.add(box(half * 2 + 0.02, 0.11, 0.11, 0.008), timber(0xc4ad95), { at: [0, H - 0.05, -D / 2 - 1.08], material: wood.x });
  for (const s of [-1, 1]) for (let k = 0; k < 9; k++) { // gables, planked upright
    const w = D / 9, z = -D / 2 + w * (k + 0.5), h = Math.max(0.05, (D / 2 - Math.abs(z)) * slope + 0.08);
    parts.add(box(0.03, h, w - 0.004, 0.003, 1), timber(0xdccab4), { at: [s * (W / 2 - 0.05), H + h / 2 - 0.02, z], material: wood.y });
  }
  const tone = (p) => mix(0x4e5458, 0x70767a, 0.5 + 0.5 * wobble(p.x * 3, p.y * 9, p.z));
  for (let k = 0; k < 3; k++) parts.add(box(half * 2 + 0.05, 0.036, 0.25 - k * 0.035, 0.01), tone, { at: [0, ridge + 0.075 + k * 0.04, 0], material: surface('roof') });
  for (let x = -half + 0.13; x < half; x += 0.262) parts.add(rod(0.078, 0.082, 0.27, 14), tone, { at: [x, ridge + 0.19, 0], turn: [0, 0, Math.PI / 2], material: surface('roof') });
  for (const s of [-1, 1]) parts.add(lathe([[0, 0], [0.15, 0], [0.16, 0.03], [0.1, 0.06], [0.09, 0.05], [0, 0.07]], 24), tone, { at: [s * (half + 0.03), ridge + 0.16, 0], turn: [0, 0, -s * Math.PI / 2], material: surface('roof') });
  // Inside: ceiling, benches, notice boards.
  for (let k = 0; k < 14; k++) parts.add(box(W - 0.2, 0.02, (D - 0.2) / 14 - 0.005, 0.004, 1), timber(0xf5e4cc), { at: [0, H - 0.03, -(D - 0.2) / 2 + (k + 0.5) * (D - 0.2) / 14], material: board.x });
  for (let x = -2.4; x < 2.5; x += 0.8) parts.add(box(0.045, 0.04, D - 0.2, 0.005, 1), timber(0xc4ad95), { at: [x, H - 0.055, 0], material: wood.z });
  for (const s of [-1, 1]) {
    for (let k = 0; k < 4; k++) parts.add(box(0.1, 0.032, 3.2, 0.008), timber(0xd2ab7c), { at: [s * (W / 2 - 0.22 - k * 0.107), 0.425, 0], material: seat });
    for (const z of [-1.45, 0, 1.45]) parts.add(box(0.42, 0.41, 0.06, 0.006), timber(0xcdb394), { at: [s * (W / 2 - 0.38), 0.205, z], material: board.y });
    parts.add(box(0.025, 0.1, 3.2, 0.006), timber(0xd2ab7c), { at: [s * (W / 2 - 0.17), 0.72, 0], material: seat });
  }
  // Name board over the door, timetable board, a clock.
  parts.add(box(1.7, 0.42, 0.045, 0.01), timber(0xd9c3a4), { at: [0, 2.42, -D / 2 - 0.02], material: wood.x });
  parts.add(box(1.02, 1.32, 0.04, 0.006), plain(0x8b7259), { at: [-2.1, 1.45, -D / 2 - 0.05], material: wood.y });
  parts.add(box(0.94, 1.24, 0.03, 0.004), plain(0xf4f2ea), { at: [-2.1, 1.45, -D / 2 - 0.062], material: paint });
  parts.add(rod(0.2, 0.2, 0.06, 40), plain(0x3b4246), { at: [2.1, 2.42, -D / 2 - 0.05], turn: [Math.PI / 2, 0, 0], material: paint });
  parts.add(rod(0.18, 0.18, 0.062, 40), plain(0xfbfaf4), { at: [2.1, 2.42, -D / 2 - 0.053], turn: [Math.PI / 2, 0, 0], material: paint });
  for (let h = 0; h < 12; h++) parts.add(box(0.008, h % 3 ? 0.02 : 0.034, 0.003, 0.001, 1), plain(0x22262a), { at: [2.1 + Math.sin(h / 12 * 6.283) * 0.155, 2.42 + Math.cos(h / 12 * 6.283) * 0.155, -D / 2 - 0.085], turn: [0, 0, -h / 12 * 6.283], material: paint });
  for (const [a, l, w] of [[-0.95, 0.09, 0.013], [2.7, 0.135, 0.009]]) parts.add(box(w, l, 0.003, 0.001, 1), plain(0x15181b), { at: [2.1 + Math.sin(a) * l / 2, 2.42 + Math.cos(a) * l / 2, -D / 2 - 0.088], turn: [0, 0, -a], material: paint });
  return parts.build('station');
}

/** Wavy clay tiles of one side of the roof, from the ridge (z = 0) down; rows overlap like steps. */
function tiles(width, length, side) {
  const across = Math.round(width / 0.265), rows = Math.round(length / 0.21), n = 10, position = [], index = [];
  for (let r = 0; r < rows; r++) for (const [t, lift] of [[0, 0.004], [0.985, 0.034], [1, 0.03], [1, 0.0]]) {
    for (let i = 0; i <= across * n; i++) {
      const u = i / n, w = u - Math.floor(u), wave = w < 0.68 ? -0.022 * Math.sin(w / 0.68 * Math.PI) : 0.034 * Math.sin((w - 0.68) / 0.32 * Math.PI);
      position.push(-width / 2 + u * width / across, lift + wave, side * (r + t) * length / rows);
    }
  }
  const cols = across * n + 1;
  for (let j = 0; j + 1 < rows * 4; j++) for (let i = 0; i + 1 < cols; i++) {
    const a = j * cols + i, b = a + cols;
    index.push(...(side > 0 ? [a, b, a + 1, a + 1, b, b + 1] : [a, a + 1, b, a + 1, b + 1, b]));
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(position, 3));
  g.setIndex(index);
  const soft = g.toNonIndexed(); // the lower edge of each tile stays sharp
  soft.computeVertexNormals();
  return smoothAcross(soft);
}

/** Averages normals that are nearly alike at the same point; keeps hard edges. */
function smoothAcross(g) {
  const p = g.attributes.position, n = g.attributes.normal, at = new Map();
  for (let i = 0; i < p.count; i++) { const key = `${p.getX(i).toFixed(4)},${p.getY(i).toFixed(4)},${p.getZ(i).toFixed(4)}`; (at.get(key) ?? at.set(key, []).get(key)).push(i); }
  const old = Array.from({ length: n.count }, (_, i) => new THREE.Vector3().fromBufferAttribute(n, i)), sum = new THREE.Vector3();
  for (const list of at.values()) for (const i of list) { sum.set(0, 0, 0); for (const k of list) if (old[k].dot(old[i]) > 0.75) sum.add(old[k]); sum.normalize(); n.setXYZ(i, sum.x, sum.y, sum.z); }
  return g;
}

/** Drinks machine. Front towards -Z. */
function vending() {
  const parts = new Parts(), W = 1.06, H = 1.83, D = 0.7, front = -D / 2, body = 0xf4f5f3, blue = 0x2f6fae;
  parts.add(box(W, H - 0.08, D - 0.06, 0.018, 3), plain(body), { at: [0, H / 2 + 0.04, 0.03], material: paint });
  parts.add(box(W - 0.06, 0.09, D - 0.12, 0.004), plain(0x2a2d30), { at: [0, 0.045, 0.02], material: paint });
  const y0 = 0.86, y1 = 1.72, w = W - 0.12; // window
  for (const s of [-1, 1]) parts.add(box(0.055, y1 - y0 + 0.1, 0.075, 0.01), plain(blue), { at: [s * (w / 2 + 0.018), (y0 + y1) / 2, front + 0.03], material: paint });
  for (const [y, h] of [[y1 + 0.035, 0.1], [y0 - 0.025, 0.06]]) parts.add(box(W - 0.03, h, 0.075, 0.01), plain(blue), { at: [0, y, front + 0.03], material: paint });
  parts.add(box(w, y1 - y0, 0.006, 0.001, 1), plain(0xf2f6f8), { at: [0, (y0 + y1) / 2, front + 0.0635], material: lamp });
  const cans = [0xc8262b, 0x1d6b3a, 0xe8a514, 0x2a57a5, 0xf0ede4, 0x6b3a1f, 0x7fb241, 0xd96a1e, 0x16181c, 0xb8d7e8];
  for (let row = 0; row < 3; row++) {
    const y = y0 + 0.055 + row * 0.275;
    parts.add(box(w, 0.014, 0.05, 0.002, 1), plain(0xd9dde0), { at: [0, y - 0.03, front + 0.042], material: paint });
    for (let i = 0; i < 10; i++) {
      const x = -w / 2 + (i + 0.5) * w / 10, bottle = row > 0 && (i + row) % 3 !== 0, h = bottle ? 0.2 : 0.122, r = bottle ? 0.03 : 0.0315, tone = color(cans[(i * 3 + row * 5) % 10]);
      const profile = bottle ? smooth([[0.0285, 0], [r, 0.02], [r, 0.12], [0.027, 0.145], [0.0135, 0.178], [0.0135, 0.2]], 16) : [[0.026, 0], [r, 0.007], [r, 0.108], [0.0265, 0.122]];
      parts.add(lathe([[0, 0], ...profile, [0, h]], 18), (p) => { const t = (p.y - y + 0.022) / h; return bottle ? (t > 0.9 ? color(0xf6f6f4) : t > 0.28 && t < 0.62 ? tone : mix(0xcfe0dc, 0xb98d4a, i % 2)) : t < 0.05 || t > 0.93 ? color(0xc3c7ca) : Math.abs(t - 0.55) < 0.12 ? color(0xffffff) : tone; }, { at: [x, y - 0.022, front + 0.036], material: surface('can') });
      parts.add(box(0.045, 0.02, 0.012, 0.004, 1), plain(0x34b06a), { at: [x, y - 0.052, front + 0.008], material: lamp });
      parts.add(box(0.05, 0.016, 0.004, 0.001, 1), plain(0xffffff), { at: [x, y - 0.03, front + 0.013], material: paint });
    }
  }
  parts.add(box(w, y1 - y0, 0.004, 0.001, 1), plain(0xffffff), { at: [0, (y0 + y1) / 2, front - 0.004], material: glass });
  parts.add(box(W - 0.012, 0.74, 0.03, 0.012), plain(0xeef0ee), { at: [0, 0.45, front + 0.02], material: paint });
  parts.add(box(0.62, 0.2, 0.02, 0.008), plain(0x33373b), { at: [-0.1, 0.24, front - 0.001], material: paint });
  parts.add(box(0.6, 0.17, 0.012, 0.006), plain(0x565c61), { at: [-0.1, 0.245, front - 0.012], turn: [0.08, 0, 0], material: glass });
  parts.add(box(0.2, 0.3, 0.018, 0.006), plain(0xb9bec2), { at: [0.36, 0.6, front + 0.0], material: steel });
  parts.add(box(0.05, 0.006, 0.006, 0.001, 1), plain(0x101214), { at: [0.33, 0.69, front - 0.01], material: paint });
  parts.add(box(0.11, 0.045, 0.006, 0.002, 1), plain(0x18301f), { at: [0.36, 0.64, front - 0.009], material: lamp });
  parts.add(rod(0.012, 0.012, 0.012, 14), plain(0x9aa0a5), { at: [0.42, 0.56, front - 0.012], turn: [Math.PI / 2, 0, 0], material: steel });
  return parts.build('vending');
}

/** Four plastic seats on a steel frame. */
function bench() {
  const parts = new Parts();
  for (let i = 0; i < 4; i++) {
    const x = -0.9 + i * 0.6, nx = 16, ny = 26, p = [], idx = [];
    for (const side of [0, 1]) for (let j = 0; j <= ny; j++) for (let k = 0; k <= nx; k++) { // a shell: front and back side
      const u = k / nx * 2 - 1, t = j / ny, seat = Math.min(1, t / 0.52), back = Math.max(0, (t - 0.52) / 0.48), w = 0.25 * (1 - 0.18 * back ** 3) * Math.min(1, 0.86 + 1.4 * Math.min(t, 1 - t));
      const bowl = 0.045 * (1 - u * u), curve = Math.max(0, 1 - Math.abs(t - 0.52) / 0.16) ** 2 * 0.035;
      const y = 0.43 + 0.02 * (1 - seat) - 0.035 * Math.max(0, 1 - seat * 5) ** 2 + back * 0.42 - bowl * (1 - back) + curve - side * 0.006 * (1 - back), z = -0.235 + seat * 0.4 + back * 0.12 + bowl * back * 0.9 - curve + side * 0.006 * back;
      p.push(u * w, y, z);
    }
    const c = nx + 1, m = c * (ny + 1);
    for (let j = 0; j < ny; j++) for (let k = 0; k < nx; k++) { const a = j * c + k, b = a + c; idx.push(a, b, a + 1, a + 1, b, b + 1, m + a, m + a + 1, m + b, m + a + 1, m + b + 1, m + b); }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setIndex(idx); g.computeVertexNormals();
    const faded = 0.92 + rnd() * 0.12;
    parts.add(g, (q) => mix(0x3f87a8, 0x5e9fb8, Math.max(0, (q.y - 0.7) * 1.8)).multiplyScalar(faded), { at: [x, 0, 0], material: surface('plastic') });
  }
  for (const s of [-1, 1]) {
    parts.add(box(0.04, 0.04, 0.5, 0.004), plain(0xe8e6e0), { at: [s * 0.8, 0.02, 0], material: paint });
    parts.add(box(0.04, 0.36, 0.04, 0.004), plain(0xe8e6e0), { at: [s * 0.8, 0.2, 0], material: paint });
  }
  parts.add(box(2.3, 0.04, 0.05, 0.004), plain(0xe8e6e0), { at: [0, 0.372, -0.06], material: paint });
  parts.add(box(2.3, 0.04, 0.05, 0.004), plain(0xe8e6e0), { at: [0, 0.372, 0.08], material: paint });
  return parts.build('bench');
}

/** Board with the name of the station; the letters are added by the view. */
function name_sign() {
  const parts = new Parts();
  for (const s of [-1, 1]) parts.add(rod(0.032, 0.032, 1.62, 16), plain(0xe9e9e4), { at: [s * 1.0, 0.81, 0], material: paint });
  parts.add(box(2.3, 0.86, 0.05, 0.012, 3), plain(0xfbfaf6), { at: [0, 1.12, 0], material: paint });
  for (const s of [-1, 1]) parts.add(box(2.3, 0.11, 0.004, 0.001, 1), plain(0x2f86a8), { at: [0, 0.86, s * 0.0262], material: paint });
  for (const s of [-1, 1]) parts.add(box(0.11, 0.11, 0.005, 0.001, 1), plain(0xe0552b), { at: [0, 0.86, s * 0.0266], material: paint });
  return parts.build('sign');
}

function fence() { // 4 m of white pickets
  const parts = new Parts();
  for (const x of [-1.95, 0]) parts.add(box(0.1, 1.2, 0.1, 0.008), timber(0xffffff, 0.15), { at: [x, 0.6, 0.03], material: surface('whitewood') });
  for (const y of [0.3, 0.88]) parts.add(box(4, 0.075, 0.035, 0.004), timber(0xffffff), { at: [0, y, 0], material: surface('whitewood_x') });
  for (let i = 0; i < 26; i++) parts.add(box(0.085, 1.06 + rnd() * 0.02, 0.02, 0.004, 1), timber(0xffffff, 0.15), { at: [-1.94 + i * 4 / 26, 0.56, -0.03], turn: [0, 0, (rnd() - 0.5) * 0.02], material: surface('whitewood') });
  return parts.build('fence');
}

function seawall() { // 10 m; the wall itself is 0.6 m thick
  const parts = new Parts(), shape = new THREE.Shape([[-0.34, -3.5], [0.3, -3.5], [0.3, 0.8], [0.34, 0.86], [0.34, 0.95], [-0.36, 0.95], [-0.36, 0.86], [-0.28, 0.78]].map((p) => new THREE.Vector2(...p)));
  const g = new THREE.ExtrudeGeometry(shape, { depth: 9.98, bevelEnabled: false }).translate(0, 0, -4.99).rotateY(Math.PI / 2);
  parts.add(g, (p) => color(0xffffff).multiplyScalar(0.9 + 0.1 * wobble(p.x, p.y, 0) - (p.y < -0.6 ? 0.25 : 0)), { material: concrete });
  return parts.build('wall');
}

function pole() { // 11 m concrete pole with cross-arms and a transformer
  const parts = new Parts(), at = (y) => 0.17 - 0.007 * y;
  parts.add(rod(at(11), at(0), 11.2, 24), plain(0xf2efe8), { at: [0, 5.4, 0], material: concrete });
  for (const y of [9.9, 10.55]) {
    parts.add(box(1.8, 0.075, 0.075, 0.004), plain(0xa9aeb0), { at: [0, y, -0.13], material: paint });
    for (const x of [-0.8, -0.35, 0.8]) parts.add(lathe(smooth([[0, 0], [0.045, 0.005], [0.03, 0.04], [0.055, 0.06], [0.03, 0.09], [0.04, 0.12], [0, 0.14]], 18), 16), plain(0xf5f5f0), { at: [x, y + 0.04, -0.13], material: surface('plastic') });
  }
  parts.add(rod(0.27, 0.27, 0.72, 28), plain(0xb9bfc0), { at: [0.42, 8.6, 0], material: paint });
  parts.add(rod(0.2, 0.28, 0.09, 28), plain(0xb0b6b8), { at: [0.42, 9.0, 0], material: paint });
  for (const [x, z] of [[0.34, -0.12], [0.5, -0.12], [0.42, 0.12]]) parts.add(lathe(smooth([[0, 0], [0.035, 0.01], [0.022, 0.05], [0.038, 0.08], [0.02, 0.13], [0, 0.15]], 14), 12), plain(0x7a4a36), { at: [x, 9.03, z], material: surface('plastic') });
  for (const y of [8.35, 8.85]) parts.add(box(0.5, 0.05, 0.06, 0.004), plain(0x8f9698), { at: [0.12, y, 0], material: paint });
  for (let i = 0; i < 12; i++) parts.add(rod(0.008, 0.008, 0.17, 8), plain(0x8f9698), { at: [(i % 2 ? 1 : -1) * 0.2, 2 + i * 0.45, 0], turn: [0, 0, Math.PI / 2], material: paint });
  return parts.build('pole');
}

function wires() { // one span of 30 m between the poles, hanging a little
  const parts = new Parts();
  for (const [x, y, sag, r] of [[-0.8, 10.7, 0.5, 0.008], [-0.35, 10.7, 0.52, 0.008], [0.8, 10.7, 0.48, 0.008], [-0.8, 10.05, 0.6, 0.009], [0.8, 10.05, 0.58, 0.009], [0.1, 7.6, 0.7, 0.016]]) {
    const curve = new THREE.CatmullRomCurve3(Array.from({ length: 13 }, (_, i) => new THREE.Vector3(-15 + i * 2.5, y - sag * (1 - ((i - 6) / 6) ** 2), -0.13 + x * 0)));
    parts.add(new THREE.TubeGeometry(curve, 24, r, 5), plain(0x1d1f21), { at: [0, 0, x], material: surface('plastic') });
  }
  return parts.build('wires');
}

function mailbox() { // the round red kind
  const parts = new Parts(), red = 0xc22a1e;
  parts.add(lathe(smooth([[0, 0], [0.25, 0], [0.25, 0.1], [0.2, 0.13], [0.195, 0.2]], 24), 40), plain(red), { material: paint });
  parts.add(rod(0.195, 0.195, 0.95, 40), plain(red), { at: [0, 0.65, 0], material: paint });
  parts.add(lathe(smooth([[0.195, 0], [0.235, 0.02], [0.24, 0.06], [0.2, 0.11], [0.1, 0.17], [0.035, 0.19], [0, 0.2]], 40), 40), plain(red), { at: [0, 1.11, 0], material: paint });
  parts.add(box(0.2, 0.05, 0.05, 0.012), plain(0xa82218), { at: [0, 1.02, -0.19], material: paint });
  parts.add(box(0.15, 0.022, 0.05, 0.004), plain(0x16110f), { at: [0, 1.005, -0.196], material: paint });
  parts.add(box(0.17, 0.3, 0.02, 0.004), plain(0xb3271c), { at: [0, 0.42, -0.192], material: paint });
  parts.add(box(0.12, 0.16, 0.012, 0.003), plain(0xf5f2e8), { at: [0, 0.75, -0.194], material: paint });
  return parts.build('mailbox');
}

function crossing() { // planks between and beside the rails, 3.4 m wide
  const parts = new Parts();
  for (const [z, d] of [[0, 0.9], [-0.98, 0.72], [0.98, 0.72]]) for (let i = 0; i < Math.round(d / 0.18); i++) parts.add(box(3.4, 0.09, 0.172, 0.008), timber(0x9d8a78), { at: [0, 0.165, z - d / 2 + 0.09 + i * 0.18], material: wood.x });
  return parts.build('crossing');
}

function crossing_sign() {
  const parts = new Parts();
  for (let i = 0; i < 6; i++) parts.add(rod(0.045, 0.045, 0.5, 18), plain(i % 2 ? 0x17191b : 0xf2b81a), { at: [0, 0.25 + i * 0.5, 0], material: paint });
  for (const s of [-1, 1]) parts.add(box(1.25, 0.15, 0.022, 0.004), (p) => color(Math.abs(p.x + p.y * s) % 0.44 > 0.22 ? 0xf6f3ea : 0xf2b81a), { at: [0, 2.72, -0.055 - 0.012 * s], turn: [0, 0, s * 0.62], material: paint });
  return parts.build('sign');
}

function lamp_post() {
  const parts = new Parts();
  parts.add(rod(0.04, 0.06, 3.6, 18), plain(0xdfe3e2), { at: [0, 1.8, 0], material: paint });
  parts.add(rod(0.09, 0.11, 0.12, 20), plain(0xcfd4d3), { at: [0, 0.06, 0], material: paint });
  parts.add(rod(0.022, 0.022, 0.7, 12), plain(0xdfe3e2), { at: [0, 3.55, -0.3], turn: [1.4, 0, 0], material: paint });
  parts.add(lathe(smooth([[0.03, 0.12], [0.05, 0.1], [0.19, 0.03], [0.2, 0]], 20), 32), plain(0x3f7f78), { at: [0, 3.5, -0.62], material: paint });
  parts.add(new THREE.SphereGeometry(0.07, 20, 14), plain(0xfffdf2), { at: [0, 3.5, -0.62], material: surface('plastic') });
  return parts.build('post');
}

export default { platform, track, station, vending, bench, name_sign, fence, seawall, pole, wires, mailbox, crossing, crossing_sign, lamp_post };
