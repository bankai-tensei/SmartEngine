// One Three.js object -> bytes of a .glb, plus checks for mistakes that are hard to see in code.
import * as THREE from 'three';
import { GLTFExporter } from 'three/addons/exporters/GLTFExporter.js';
import { png } from './png.mjs';

// ---- The few browser classes GLTFExporter needs.

globalThis.FileReader ??= class {
  readAsArrayBuffer(blob) {
    blob.arrayBuffer().then((r) => { this.result = r; this.onloadend(); });
  }
};

globalThis.ImageData ??= class {
  constructor(data, width, height) { Object.assign(this, { data, width, height }); }
};

/** Only holds pixels: enough for DataTexture. */
globalThis.OffscreenCanvas ??= class {
  constructor(width, height) { Object.assign(this, { width, height }); }

  getContext() {
    return {
      translate() {}, scale() {}, // browsers ignore both for putImageData as well
      putImageData: (image) => { this.pixels = image.data; },
      drawImage() { throw new Error('only textures made from pixels work here: use texture() of smartengine/kit or THREE.DataTexture'); },
      getImageData() { throw new Error('this combination of textures cannot be converted: put roughness (green) and metalness (blue) into one texture'); },
    };
  }

  async convertToBlob() {
    return new Blob([png(this.width, this.height, 4, this.pixels)], { type: 'image/png' });
  }
};

// ----

/** make() returns an Object3D or [Object3D, clips]. */
export async function convert(name, make) {
  const made = await make();
  const [node, clips = []] = Array.isArray(made) ? made : [made];
  if (!node?.isObject3D) throw new Error('must return an Object3D (or [Object3D, clips])');
  const root = new THREE.Group();
  root.name = name;
  node.updateMatrix();
  const onlyHoldsParts = node.isGroup && !node.name && node.matrix.equals(new THREE.Matrix4());
  root.add(...(onlyHoldsParts ? [...node.children] : [node]));
  root.updateMatrixWorld(true);

  let triangles = 0;
  root.traverse((o) => {
    if (!o.isMesh) return;
    const { position } = o.geometry.attributes;
    if (!position?.count) throw new Error(`mesh '${o.name}' has no vertices`);
    if (position.array.some((v) => !Number.isFinite(v))) throw new Error(`mesh '${o.name}' has a position that is not a number`);
    triangles += (o.geometry.index ?? position).count / 3 * (o.isInstancedMesh ? o.count : 1);
    const wrong = insideOut(o.geometry, o.matrixWorld.determinant() < 0);
    if (wrong) console.warn(`${name}: ${wrong} closed part(s) of mesh '${o.name}' are inside out (invisible from outside): reverse the winding`);
  });
  if (!triangles) throw new Error('has no meshes');
  for (const clip of clips)
    for (const track of clip.tracks) {
      const { nodeName } = THREE.PropertyBinding.parseTrackName(track.name);
      if (!THREE.PropertyBinding.findNode(root, nodeName)) throw new Error(`clip '${clip.name}' moves '${nodeName}', which does not exist`);
    }

  const box = new THREE.Box3().setFromObject(root, true);
  const bytes = Buffer.from(await new GLTFExporter().parseAsync(root, { binary: true, animations: clips }));
  return { bytes, triangles, min: box.min.toArray(), max: box.max.toArray(), clips: clips.map((c) => c.name) };
}

/** Number of closed parts whose triangles face inwards. Parts are found by welding equal positions; open ones
 * (planes, cloth) have no inside and are left alone. */
function insideOut(geometry, mirrored) {
  const p = geometry.attributes.position, index = geometry.index, ids = new Map(), parent = [];
  const vertex = (i) => {
    const key = `${Math.round(p.getX(i) * 1e5)},${Math.round(p.getY(i) * 1e5)},${Math.round(p.getZ(i) * 1e5)}`;
    if (!ids.has(key)) { ids.set(key, parent.length); parent.push(parent.length); }
    return ids.get(key);
  };
  const find = (i) => { while (parent[i] !== i) i = parent[i] = parent[parent[i]]; return i; };
  const faces = [], edges = new Map(), count = (index ?? p).count;
  for (let i = 0; i < count; i += 3) {
    const corner = [0, 1, 2].map((k) => (index ? index.getX(i + k) : i + k)), id = corner.map(vertex);
    if (id[0] === id[1] || id[1] === id[2] || id[2] === id[0]) continue; // collapsed, e.g. at the pole of a sphere
    faces.push([corner, id[0]]);
    for (let k = 0; k < 3; k++) {
      const a = id[k], b = id[(k + 1) % 3], key = a < b ? `${a},${b}` : `${b},${a}`;
      edges.set(key, (edges.get(key) ?? 0) + 1);
      parent[find(a)] = find(b);
    }
  }
  const open = new Set();
  for (const [key, n] of edges) if (n !== 2) open.add(find(+key.split(',')[0]));
  const volume = new Map(), [a, b, c] = [0, 1, 2].map(() => new THREE.Vector3());
  for (const [corner, id] of faces) {
    const part = find(id);
    if (open.has(part)) continue;
    a.fromBufferAttribute(p, corner[0]);
    b.fromBufferAttribute(p, corner[1]);
    c.fromBufferAttribute(p, corner[2]);
    volume.set(part, (volume.get(part) ?? 0) + a.dot(b.cross(c)));
  }
  return [...volume.values()].filter((v) => (mirrored ? -v : v) < -1e-9).length;
}
