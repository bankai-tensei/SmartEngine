// Models for tools/verify.ps1: textures, mirrored parts and a skinned mesh without the kit.
import * as THREE from 'three';
import { Parts, clip, texture, textured } from 'smartengine/kit';
const letterF = ['....','.##.','.#..','.##.','.#..','.#..'];
export default {
  textured_box() {
    const map = texture(4, 6, (x, y) => (letterF[y][x] === '#' ? 0xff3355 : y === 0 ? 0x2255ff : 0xffffff));
    return new Parts().add(new THREE.BoxGeometry(1, 1.5, 1), 0xffffff, { at: [0, 0.75, 0], material: textured(map) }).build('body');
  },
  mirrored() {
    const p = new Parts();
    for (const s of [-1, 1]) p.add(new THREE.ConeGeometry(0.2, 1, 5).translate(0.4, 0.5, 0), s < 0 ? 0xff8800 : 0x0088ff, { scale: [s, 1, 1], flat: true });
    return p.build('horns');
  },
  plain_three() { // no kit at all: skinned mesh, standard materials
    const g = new THREE.CylinderGeometry(0.15, 0.2, 2, 12, 8).translate(0, 1, 0), pos = g.attributes.position, idx = [], w = [];
    for (let i = 0; i < pos.count; i++) { const t = Math.min(0.999, pos.getY(i) / 2) * 2, b = Math.floor(t); idx.push(b, b + 1, 0, 0); w.push(1 - (t - b), t - b, 0, 0); }
    g.setAttribute('skinIndex', new THREE.Uint16BufferAttribute(idx, 4)); g.setAttribute('skinWeight', new THREE.Float32BufferAttribute(w, 4));
    const bones = [0, 1, 1].map((y, i) => { const b = new THREE.Bone(); b.name = `bone${i}`; b.position.y = y; return b; }); bones[0].add(bones[1]); bones[1].add(bones[2]);
    const mesh = new THREE.SkinnedMesh(g, new THREE.MeshStandardMaterial({ color: 0x44cc88 })); mesh.name = 'arm'; mesh.add(bones[0]); mesh.bind(new THREE.Skeleton(bones));
    const root = new THREE.Group(); root.add(mesh);
    return [root, [clip(root, 'bend', 1, (t) => ({ bone1: { r: [0, 0, Math.sin(t * Math.PI) * 1.2] } }))]];
  },
};
