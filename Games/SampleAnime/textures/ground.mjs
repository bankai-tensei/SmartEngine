// Painted ground: few, clear tones instead of the thousand small ones of a photo.
import { blend, cells, fbm, field, noise, step, surface, twig } from 'smartengine/paint';

/** A value cut into steps with soft borders, like strokes of a wide brush. */
const strokes = (v, n) => { const s = v * n, f = Math.floor(s); return (f + step(0.35, 0.65, s - f)) / n; };

const N = 1024;
export default {
  meadow: () => surface({ metres: 9, height: field(N, (u, v) => 0.01 * fbm(u, v, 10, 3)), shade: (u, v) => {
    const t = strokes(0.5 + 0.9 * fbm(u, v, 5, 4, 5, 3), 4), blades = step(0.25, 0.7, noise(u, v, 90, 60, 5));
    return { c: blend(blend([0.40, 0.62, 0.24], [0.60, 0.76, 0.30], t), [0.68, 0.81, 0.36], 0.35 * blades), r: 0.95 };
  } }),
  path: () => surface({ metres: 5, height: field(N, (u, v) => 0.01 * fbm(u, v, 8, 4)), shade: (u, v) => {
    const t = strokes(0.5 + 0.8 * fbm(u, v, 6, 4, 6, 9), 4), [d, , id] = cells(u, v, 26, 4), stone = id > 0.72 ? 1 - step(0.20, 0.26, d) : 0;
    return { c: blend(blend([0.76, 0.66, 0.47], [0.87, 0.78, 0.58], t), [0.93, 0.87, 0.72], 0.4 * stone), r: 0.95 };
  } }),
  cliff: () => surface({ metres: 12, height: field(N, (u, v) => 0.05 * fbm(u, v, 6, 5)), shade: (u, v) => {
    const t = strokes(0.5 + 0.9 * fbm(u, v, 4, 5, 9, 6), 5);
    return { c: blend([0.55, 0.52, 0.53], [0.78, 0.74, 0.70], t), r: 0.95 };
  } }),
  leafage: () => twig({ seed: 4, size: 512, twigs: 6, side: 3, count: 130, length: [0.13, 0.21], width: 0.66, stem: 0, depth: 0.14, colors: [[0.90, 0.95, 0.88], [1.0, 1.0, 0.98]], reach: 0.40 }),
};
