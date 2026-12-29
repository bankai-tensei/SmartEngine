// One-car diesel train. 16 m long, front towards -Z, the platform on its right (+X). Origin: middle, top of the rails.
import * as THREE from 'three';
import { Parts, box, color, lathe, mix, rod, smooth, surface } from 'smartengine/kit';

const [paint, steel, rust, glass, lamp, plastic] = ['bodywork', 'steel', 'rust', 'glass', 'lamp', 'plastic'].map((n) => surface(n));
const L = 16, W = 2.72, FLOOR = 1.02, SKIRT = 0.78, BELT = 1.72, EAVE = 3.02, HALF = W / 2;
const CREAM = 0xf3ead2, BLUE = 0x356f8c, plain = (c) => () => color(c);
const DOORS = [-5.35, 5.35], DOOR = { width: 1.0, high: 2.88 };

const rounded = (x0, y0, x1, y1, r, path = new THREE.Path()) => {
  path.moveTo(x0 + r, y0); path.lineTo(x1 - r, y0); path.quadraticCurveTo(x1, y0, x1, y0 + r); path.lineTo(x1, y1 - r); path.quadraticCurveTo(x1, y1, x1 - r, y1);
  path.lineTo(x0 + r, y1); path.quadraticCurveTo(x0, y1, x0, y1 - r); path.lineTo(x0, y0 + r); path.quadraticCurveTo(x0, y0, x0 + r, y0);
  return path;
};
const sheet = (shape, thick = 0.05) => new THREE.ExtrudeGeometry(shape, { depth: thick, bevelEnabled: true, bevelSize: 0.006, bevelThickness: 0.006, bevelSegments: 2, curveSegments: 6 });

function train() {
  const parts = new Parts(), root = new THREE.Group();
  const windows = Array.from({ length: 6 }, (_, i) => [-4.35 + i * 1.47, -4.35 + i * 1.47 + 1.3]).map(([a, b]) => [a + 0.05, b + 0.05]);
  for (const side of [-1, 1]) {
    // Sides: drawn in (z, y), then stood up. Doors only towards the platform; the other side has windows there.
    const cut = side > 0 ? DOORS.map((z) => [z - DOOR.width / 2, z + DOOR.width / 2]) : [], edges = [-L / 2 + 0.28, ...cut.flat(), L / 2 - 0.28];
    const stand = (g) => g.rotateY(-Math.PI / 2).translate(side * HALF + (side > 0 ? 0 : 0.05), 0, 0);
    for (let k = 0; k < edges.length; k += 2) {
      const [a, b] = [edges[k], edges[k + 1]];
      parts.add(stand(sheet(new THREE.Shape(rounded(a, SKIRT, b, BELT, 0.012).getPoints(3)))), (p) => color(p.y > 1.63 && p.y < 1.68 ? CREAM : BLUE), { material: paint });
      const upper = new THREE.Shape(rounded(a, BELT + 0.012, b, EAVE, 0.012).getPoints(3));
      for (const [c, d] of [...windows, ...(side < 0 ? [[-6.9, -5.9], [5.9, 6.9]] : [[-7.3, -6.35], [6.35, 7.3]])]) if (c > a && d < b) upper.holes.push(rounded(c, 1.86, d, 2.68, 0.09));
      parts.add(stand(sheet(upper)), plain(CREAM), { material: paint });
    }
    for (const z of cut.length ? DOORS : []) parts.add(box(0.05, EAVE - DOOR.high, DOOR.width, 0.004), plain(CREAM), { at: [side * (HALF - 0.028), (EAVE + DOOR.high) / 2, z], material: paint });
    for (const [c, d] of [...windows, ...(side < 0 ? [[-6.9, -5.9], [5.9, 6.9]] : [[-7.3, -6.35], [6.35, 7.3]])]) {
      parts.add(box(0.008, 0.86, d - c + 0.04, 0.002, 1), plain(0xffffff), { at: [side * (HALF - 0.045), 2.27, (c + d) / 2], material: glass });
      parts.add(box(0.03, 0.03, d - c, 0.004), plain(0xb7bcbd), { at: [side * (HALF - 0.04), 2.4, (c + d) / 2], material: steel });
      const frame = new THREE.Shape(rounded(c - 0.03, 1.83, d + 0.03, 2.71, 0.11).getPoints(6)); frame.holes.push(rounded(c, 1.86, d, 2.68, 0.09));
      parts.add(stand(new THREE.ExtrudeGeometry(frame, { depth: 0.012, bevelEnabled: false, curveSegments: 6 })), plain(0x2b2f31), { at: [side > 0 ? 0.008 : -0.05 - 0.01, 0, 0], material: plastic });
    }
  }
  for (const end of [-1, 1]) { // faces: rounded corners, two windscreens and a gangway door
    const outer = (y0, y1) => { const s = new THREE.Shape(); s.moveTo(-HALF + 0.02, y0); s.lineTo(HALF - 0.02, y0); s.lineTo(HALF - 0.02, y1); s.lineTo(-HALF + 0.02, y1); return s; };
    const bent = (g) => { // the face curves back at its sides
      const p = g.attributes.position;
      for (let i = 0; i < p.count; i++) { const x = Math.abs(p.getX(i)) / HALF; p.setZ(i, p.getZ(i) - 0.30 * Math.pow(x, 5) - (p.getY(i) > 2 ? (p.getY(i) - 2) * 0.10 : 0)); }
      g.computeVertexNormals(); return g;
    };
    const fine = (shape, thick = 0.05) => { // enough points to bend
      const flat = new THREE.ShapeGeometry(shape, 8), dense = subdivide(flat, 3); const a = bent(dense.clone().translate(0, 0, thick)), b = bent(dense.clone()); return [a, b];
    };
    const stand = (g) => { const c = g.clone(); if (end < 0) c.rotateY(Math.PI); return c.translate(0, 0, end * (L / 2 - 0.05)); };
    const lower = outer(SKIRT, BELT), upper = outer(BELT, EAVE + 0.1);
    for (const s of [-1, 1]) upper.holes.push(rounded(s > 0 ? 0.42 : -1.14, 1.92, s > 0 ? 1.14 : -0.42, 2.72, 0.08));
    upper.holes.push(rounded(-0.27, 1.98, 0.27, 2.68, 0.06));
    for (const g of [fine(lower)[0]]) parts.add(stand(g), (p) => color(p.y > 1.63 && p.y < 1.68 ? CREAM : BLUE), { material: paint });
    for (const g of [fine(upper)[0]]) parts.add(stand(g), plain(CREAM), { material: paint });
    parts.add(stand(bent(subdivide(new THREE.ShapeGeometry(outer(1.88, 2.76)), 5)).translate(0, 0, 0.02)), plain(0xffffff), { material: glass });
    const z = (t) => end * (L / 2 + t);
    for (const s of [-1, 1]) {
      parts.add(box(0.025, 2.1, 0.03, 0.006), plain(0x3a3f41), { at: [s * 0.33, 1.95, z(0.0)], material: plastic });
      parts.add(rod(0.115, 0.115, 0.05, 32), plain(0xc9cdce), { at: [s * 0.86, 1.28, z(-0.02)], turn: [Math.PI / 2, 0, 0], material: steel });
      parts.add(rod(0.095, 0.095, 0.056, 32), plain(end < 0 ? 0xfff6dc : 0x8f1510), { at: [s * 0.86, 1.28, z(-0.02)], turn: [Math.PI / 2, 0, 0], material: end < 0 ? lamp : plastic });
      parts.add(box(0.02, 0.5, 0.02, 0.004), plain(0x1b1d1e), { at: [s * 0.75, 2.15, z(-0.045)], turn: [0, 0, s * 0.5], material: plastic });
      parts.add(box(0.03, 0.03, 0.06, 0.01), plain(0xd2d6d6), { at: [s * 1.12, 1.5, z(-0.09)], material: steel });
    }
    parts.add(box(0.95, 0.2, 0.05, 0.01), plain(0x14171a), { at: [0, 2.93, z(-0.1)], material: plastic });
    parts.add(box(2.1, 0.32, 0.05, 0.02), plain(0x55595a), { at: [0, 0.46, z(-0.16)], material: paint }); // snow plough
    parts.add(box(0.24, 0.26, 0.5, 0.04), plain(0x3b3d3e), { at: [0, 0.86, z(0.12)], material: rust }); // coupler
    for (const x of [-0.45, 0.45]) parts.add(rod(0.025, 0.025, 0.35, 10), plain(0x202223), { at: [x, 0.74, z(0.02)], turn: [0.5 * end, 0, 0], material: plastic });
  }
  // Roof: one curved sheet with ribs, two coolers and vents.
  const arc = Array.from({ length: 25 }, (_, i) => { const a = i / 24 * 2 - 1; return new THREE.Vector2(a * (HALF + 0.03), EAVE + 0.42 * Math.pow(1 - Math.pow(Math.abs(a), 2.7), 0.62)); });
  const roof = (z0, z1, lift) => { const s = new THREE.Shape([...arc.map((p) => new THREE.Vector2(p.x, p.y + lift)), new THREE.Vector2(HALF, EAVE - 0.02), new THREE.Vector2(-HALF, EAVE - 0.02)]); return new THREE.ExtrudeGeometry(s, { depth: z1 - z0, bevelEnabled: false }).translate(0, 0, z0); };
  const dusty = (p) => mix(0x9da3a3, 0x7f8584, 0.5 + 0.5 * Math.sin(p.z * 3 + p.x * 5));
  parts.add(roof(-L / 2 + 0.12, L / 2 - 0.12, 0), dusty, { material: paint });
  for (let z = -7.2; z <= 7.2; z += 1.2) parts.add(roof(z, z + 0.05, 0.012), dusty, { material: paint });
  for (const z of [-3, 3]) { parts.add(box(1.5, 0.26, 2.0, 0.06, 4), plain(0xc3c8c7), { at: [0, EAVE + 0.5, z], material: paint }); for (let k = 0; k < 9; k++) parts.add(box(0.012, 0.1, 0.12, 0.003, 1), plain(0x3b4041), { at: [0.752, EAVE + 0.5, z - 0.7 + k * 0.175], material: plastic }); }
  // Inside.
  parts.add(box(W - 0.1, 0.08, L - 0.3, 0.004), plain(0x8f958f), { at: [0, FLOOR - 0.04, 0], material: plastic });
  parts.add(box(W - 0.12, 0.03, L - 0.3, 0.004), plain(0xf5f4ec), { at: [0, EAVE - 0.05, 0], material: plastic });
  const lining = (x, a, b) => parts.add(box(0.05, 0.86, b - a, 0.004), plain(0xe7e2cf), { at: [x * (HALF - 0.09), FLOOR + 0.42, (a + b) / 2], material: plastic });
  lining(-1, -L / 2 + 0.25, L / 2 - 0.25);
  const half = DOOR.width / 2 + 0.02; // open at the doors
  lining(1, -L / 2 + 0.25, DOORS[0] - half); lining(1, DOORS[0] + half, DOORS[1] - half); lining(1, DOORS[1] + half, L / 2 - 0.25);
  for (let i = 0; i < 6; i++) for (const s of [-1, 1]) {
    const z = -3.65 + i * 1.47, x = s * 0.83, cloth = plain(0x2e5f8c);
    for (const e of [-1, 1]) { parts.add(box(0.86, 0.13, 0.44, 0.05, 3), cloth, { at: [x, FLOOR + 0.4, z + e * 0.42], material: surface('cloth') }); parts.add(box(0.86, 0.72, 0.1, 0.045, 3), cloth, { at: [x, FLOOR + 0.78, z + e * 0.67], turn: [e * 0.1, 0, 0], material: surface('cloth') }); }
    parts.add(box(0.7, 0.3, 0.9, 0.02), plain(0xb9b6a6), { at: [x, FLOOR + 0.16, z], material: plastic });
  }
  for (const s of [-1, 1]) parts.add(rod(0.014, 0.014, L - 4, 10), plain(0xd5d9da), { at: [s * 0.7, 2.75, 0], turn: [Math.PI / 2, 0, 0], material: steel });
  for (const z of [-6.7, 6.7]) parts.add(box(W - 0.15, 1.95, 0.04, 0.004), plain(0xe7e2cf), { at: [0, FLOOR + 0.98, z], scale: [0.35, 1, 1], material: plastic });
  // Under the floor.
  parts.add(box(2.3, 0.14, L - 0.8, 0.01), plain(0x4a4d4e), { at: [0, 0.86, 0], material: paint });
  for (const [x, z, w, h, d, c] of [[0.75, -1.9, 0.8, 0.44, 1.7, 0x5b5f60], [-0.75, -1.4, 0.8, 0.4, 2.2, 0x4d5152], [0.8, 0.5, 0.7, 0.42, 1.4, 0x6a6e6e], [-0.8, 1.2, 0.7, 0.46, 1.2, 0x565a5b], [0.8, 2.1, 0.65, 0.36, 0.9, 0x4a4e4f]]) parts.add(box(w, h, d, 0.03, 3), plain(c), { at: [x, 0.6, z], material: paint });
  parts.add(rod(0.2, 0.2, 1.4, 24), plain(0x5f6364), { at: [-0.7, 0.58, 2.9], turn: [Math.PI / 2, 0, 0], material: paint });
  for (const z of [-5.35, 5.35]) {
    for (const x of [-1, 1]) {
      parts.add(box(0.12, 0.17, 2.5, 0.03), plain(0x8d8078), { at: [x * 0.83, 0.5, z], material: rust });
      for (const e of [-1, 1]) {
        const wheel = lathe([[0, -0.065], [0.4, -0.065], [0.41, -0.02], [0.43, 0.03], [0.46, 0.04], [0.46, 0.065], [0, 0.065]], 40);
        parts.add(wheel, (p) => color(0xb7a89c), { at: [x * 0.565, 0.43, z + e * 0.95], turn: [0, 0, x * Math.PI / 2], material: rust });
        parts.add(rod(0.1, 0.12, 0.16, 20), plain(0x9a8d83), { at: [x * 0.87, 0.43, z + e * 0.95], turn: [0, 0, Math.PI / 2], material: rust });
        parts.add(rod(0.075, 0.075, 0.24, 14), plain(0x6d625a), { at: [x * 0.83, 0.68, z + e * 0.3], material: rust });
      }
      parts.add(box(0.3, 0.03, 0.9, 0.006), plain(0xa9a59b), { at: [x * 1.18, 0.5, z], material: rust });
    }
    for (const e of [-1, 1]) parts.add(rod(0.07, 0.07, 1.2, 14), plain(0x7a6e66), { at: [0, 0.43, z + e * 0.95], turn: [0, 0, Math.PI / 2], material: rust });
    parts.add(box(1.6, 0.16, 0.5, 0.03), plain(0x7d726a), { at: [0, 0.56, z], material: rust });
  }
  root.add(parts.build('car'));
  DOORS.forEach((z, i) => { // sliding doors, moved by the view
    const door = new Parts(), w = DOOR.width + 0.06, h = DOOR.high - FLOOR + 0.04;
    const s = new THREE.Shape(rounded(-w / 2, 0, w / 2, h, 0.01).getPoints(3)); s.holes.push(rounded(-0.33, 0.86, 0.33, 1.66, 0.08));
    door.add(sheet(s, 0.03).rotateY(-Math.PI / 2), (p) => color(p.y < BELT - FLOOR - 0.05 ? BLUE : CREAM), { material: paint });
    door.add(box(0.006, 0.84, 0.7, 0.001, 1), plain(0xffffff), { at: [-0.015, 1.26, 0], material: glass });
    door.add(box(0.03, 0.12, 0.03, 0.005), plain(0xd2d6d6), { at: [0.02, 0.95, w / 2 - 0.12], material: steel });
    root.add(door.build(i ? 'door_back' : 'door_front', [HALF - 0.075, FLOOR - 0.02, z]));
  });
  return root;
}

/** Splits every triangle into four, n times. */
function subdivide(g, n) {
  let p = Array.from((g.index ? g.toNonIndexed() : g).attributes.position.array);
  for (; n > 0; n--) {
    const q = [], mid = (a, b) => [0, 1, 2].map((k) => (p[a + k] + p[b + k]) / 2), at = (a) => [p[a], p[a + 1], p[a + 2]];
    for (let i = 0; i < p.length; i += 9) { const [a, b, c] = [i, i + 3, i + 6], ab = mid(a, b), bc = mid(b, c), ca = mid(c, a); q.push(...at(a), ...ab, ...ca, ...ab, ...at(b), ...bc, ...ca, ...bc, ...at(c), ...ab, ...bc, ...ca); }
    p = q;
  }
  const out = new THREE.BufferGeometry();
  out.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); // smooth normals need shared corners
  const ids = new Map(), points = [], index = [];
  for (let i = 0; i < p.length; i += 3) { const key = `${p[i].toFixed(5)},${p[i + 1].toFixed(5)},${p[i + 2].toFixed(5)}`; if (!ids.has(key)) { ids.set(key, points.length / 3); points.push(p[i], p[i + 1], p[i + 2]); } index.push(ids.get(key)); }
  out.setAttribute('position', new THREE.Float32BufferAttribute(points, 3)); out.setIndex(index); out.computeVertexNormals();
  return out;
}

export default { train };
