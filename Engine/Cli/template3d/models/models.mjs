// The game's 3D models. After a change: dotnet smart models, then look at out/models/*.png.
// How to write them: dotnet smart guide models
import * as THREE from 'three';
import { Parts, ball, clip, glossy, gold, lathe, mix, rod, smooth } from 'smartengine/kit';

const { sin, cos, max, PI } = Math, TAU = PI * 2;

/** Origin between the feet, looking along -Z, 1.4 m high like the collision box. Hands and feet float: no joints needed. */
function hero() {
  const shine = { material: glossy }, CREAM = 0xfff4e0, TEAL = 0x23b5a0, DEEP = 0x14776f, DARK = 0x2b2440, CORAL = 0xff7a59;
  const body = new Parts()
    .add(lathe(smooth([[0, -0.3], [0.24, -0.26], [0.31, -0.02], [0.27, 0.2], [0.17, 0.34], [0, 0.36]])), (p) => mix(DEEP, TEAL, 0.4 + p.y * 1.6), shine)
    .add(ball(0.2, 28, 18), CREAM, { at: [0, -0.02, -0.15], scale: [0.95, 1.05, 0.72], ...shine })
    .build('body', [0, 0.5, 0]);
  const head = new Parts()
    .add(ball(0.31, 36, 24), (p) => mix(TEAL, CREAM, 0.25 - p.y * 0.5 - p.z * 1.6), { scale: [1.05, 0.95, 1], ...shine });
  for (const s of [-1, 1]) {
    head.add(ball(0.052, 18, 14), DARK, { at: [s * 0.12, 0.02, -0.29], scale: [0.85, 1.4, 0.5], ...shine });
    head.add(ball(0.017, 10, 8), 0xffffff, { at: [s * 0.12 - 0.015, 0.05, -0.32], ...shine });
    head.add(ball(0.045, 14, 10), 0xffa48c, { at: [s * 0.2, -0.07, -0.235], scale: [1, 0.6, 0.4] });
    head.add(new THREE.ConeGeometry(0.1, 0.22, 20), (p) => mix(TEAL, CORAL, (p.y - 0.28) * 7), { at: [s * 0.18, 0.31, 0], turn: [0, 0, -s * 0.4], ...shine });
  }
  const hand = (name, x) => new Parts().add(ball(0.09, 20, 14), CREAM, shine).build(name, [x, 0.5, 0]);
  const foot = (name, x) => new Parts().add(ball(0.13, 20, 14), CORAL, { at: [0, 0.08, -0.03], scale: [0.85, 0.7, 1.25], ...shine }).build(name, [x, 0, 0]);

  body.add(head.build('head', [0, 0.57, 0]));
  const root = new THREE.Group();
  root.add(body, hand('handL', -0.4), hand('handR', 0.4), foot('footL', -0.14), foot('footR', 0.14));
  return [root, [
    clip(root, 'idle', 2, (t) => {
      const b = sin(t * TAU);
      return { body: { p: [0, b * 0.012, 0], s: [1 - b * 0.012, 1 + b * 0.02, 1 - b * 0.012] }, head: { r: [0, sin(t * TAU + 1) * 0.08, 0] },
        handL: { p: [0, b * 0.025, 0] }, handR: { p: [0, b * 0.025, 0] }, footL: {}, footR: {} };
    }),
    clip(root, 'run', 0.5, (t) => {
      const a = t * TAU;
      // Each foot circles: pushes back on the ground, swings forward through the air.
      const step = (q) => ({ p: [0, max(0, sin(q)) * 0.2, -cos(q) * 0.28], r: [-max(0, -cos(q)) * 0.8, 0, 0] });
      return { body: { p: [0, 0.03 + Math.abs(sin(a)) * 0.05, 0], r: [-0.22, -cos(a) * 0.14, 0] }, head: { r: [0.16, cos(a) * 0.1, 0] },
        handL: { p: [0.04, 0.05, cos(a) * 0.28] }, handR: { p: [-0.04, 0.05, -cos(a) * 0.28] }, footL: step(a), footR: step(a + PI) };
    }),
    clip(root, 'jump', 0.35, (t) => {
      const k = Math.min(1, t * 2.5), stretch = 1 + sin(t * PI) * 0.12;
      return { body: { p: [0, 0.03 * k, 0], s: [2 - stretch, stretch, 2 - stretch] }, head: { r: [0.15 * k, 0, 0] },
        handL: { p: [-0.02, 0.36 * k, -0.06 * k] }, handR: { p: [0.02, 0.36 * k, -0.06 * k] },
        footL: { p: [0, 0.12 * k, -0.14 * k], r: [0.3 * k, 0, 0] }, footR: { p: [0, 0, 0.14 * k], r: [-0.7 * k, 0, 0] } };
    }),
  ]];
}

/** Origin in the middle. */
function coin() {
  const upright = { turn: [PI / 2, 0, 0], material: gold };
  return new Parts()
    .add(lathe([[0, -0.03], [0.24, -0.03], [0.27, -0.07], [0.33, -0.07], [0.35, -0.04], [0.35, 0.04], [0.33, 0.07], [0.27, 0.07], [0.24, 0.03], [0, 0.03]], 40), 0, upright)
    .add(rod(0.13, 0.13, 0.1, 4), 0, upright)
    .build('body');
}

export default { hero, coin };
