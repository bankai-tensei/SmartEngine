// Surfaces of the seaside station. Build and look at them with: smart textures
import { clamp, lerp, step, blend, random, noise, fbm, cells, cracks, field, surface, twig } from 'smartengine/paint';

const N = 1024;

/** Long furrows: noise that is stretched along v. */
const ridges = (u, v) => [0, Math.abs(fbm(u, v, 16, 4, 3, 3)) * 1.6 + Math.abs(fbm(u, v, 34, 3, 9, 8)) * 0.5];

export default {
  concrete() { // 2.4 m
    const crack = field(N, (u, v) => cracks(u, v, 2, 11) * 0.8);
    const pit = field(N, (u, v) => { const [d, , id] = cells(u, v, 210, 3); return id > 0.86 ? 1 - step(0.1, 0.36 * id, d) : 0; });
    const h = field(N, (u, v, x, y) => 0.0014 * fbm(u, v, 5, 4) + 0.0007 * noise(u, v, 160) + 0.0005 * noise(u, v, 340, 340, 5) - 0.0011 * pit[y * N + x] - 0.003 * crack[y * N + x]);
    return surface({ metres: 2.4, height: h, shade: (u, v, i, hh, cav) => {
      const big = fbm(u, v, 3, 5, 3, 40), stain = step(0.05, 0.5, fbm(u, v, 4, 6, 4, 77)), [, , id] = cells(u, v, 130, 8);
      let c = blend([0.60, 0.585, 0.55], [0.71, 0.695, 0.655], 0.5 + big);
      c = blend(c, [0.47, 0.455, 0.42], stain * 0.45);
      c = blend(c, id > 0.5 ? [0.76, 0.74, 0.70] : [0.44, 0.43, 0.41], 0.16 * step(0.55, 1, Math.abs(id * 2 - 1)));
      c = blend(c, [0.25, 0.235, 0.21], clamp(crack[i] * 0.6 + pit[i] * 0.3));
      const k = 1 + cav * 0.07 + 0.05 * noise(u, v, 300, 300, 4);
      return { c: c.map((x) => x * k), r: clamp(0.86 - 0.1 * stain + 0.06 * cav) };
    } });
  },
  wood() { // 1.2 m, grain along v. Sun-bleached cedar
    const ring = field(N, (u, v) => {
      const w = u * 26 + 1.5 * fbm(u, v, 4, 3, 1, 2) + 0.35 * fbm(u, v, 14, 3, 2, 6), f = w - Math.floor(w);
      return f < 0.8 ? step(0, 0.8, f) : 1 - step(0.8, 1, f);
    });
    // u must close seamlessly: 26 rings fit exactly.
    const fibre = field(N, (u, v) => fbm(u, v, 128, 3, 3, 9));
    const split = field(N, (u, v) => { const s = noise(u, v, 34, 2, 14); return (1 - step(0, 0.035, Math.abs(s))) * step(0.1, 0.5, noise(u, v, 9, 4, 15)); });
    const h = field(N, (u, v, x, y) => { const i = y * N + x; return 0.0011 * ring[i] + 0.0007 * fibre[i] - 0.003 * split[i]; });
    return surface({ metres: 1.2, height: h, shade: (u, v, i, hh, cav) => {
      const grey = step(-0.4, 0.5, fbm(u, v, 6, 4, 2, 33));
      let c = blend(blend([0.68, 0.545, 0.40], [0.54, 0.41, 0.29], ring[i]), blend([0.68, 0.645, 0.59], [0.56, 0.52, 0.47], ring[i]), 0.35 + 0.55 * grey);
      c = blend(c, [0.16, 0.13, 0.1], split[i] * 0.8);
      const k = 1 + 0.13 * fibre[i] + 0.08 * cav;
      return { c: c.map((x) => x * k), r: clamp(0.84 + 0.08 * fibre[i]) };
    }, radius: 5 });
  },
  coat() { // 2 m: paint that is looked after: a little dust and rain, no chips
    const h = field(N, (u, v) => 0.0003 * fbm(u, v, 40, 3) + 0.0014 * fbm(u, v, 3, 2));
    return surface({ metres: 2, height: h, shade: (u, v) => {
      const streak = step(0.05, 0.7, fbm(u, v, 48, 3, 2, 12)) * 0.5 + step(0, 0.6, fbm(u, v, 5, 4, 3, 13)) * 0.5;
      return { c: blend([0.95, 0.95, 0.945], [0.82, 0.805, 0.77], streak * 0.6), r: lerp(0.30, 0.52, streak) };
    } });
  },
  rust() { // 1 m
    const h = field(N, (u, v) => 0.0011 * fbm(u, v, 12, 6) + 0.0005 * noise(u, v, 220));
    return surface({ metres: 1, height: h, shade: (u, v, i, hh, cav) => {
      const t = 0.5 + fbm(u, v, 6, 6, 6, 5) * 1.1, k = 1 + 0.15 * cav;
      return { c: blend([0.27, 0.165, 0.115], [0.50, 0.315, 0.205], t).map((x) => x * k), r: 0.88 };
    } });
  },
  bark() { // 1 m, ridges along v
    const h = field(N, (u, v) => { const [a, b] = ridges(u, v); return 0.02 * step(0, 0.5, b - a) + 0.008 * fbm(u, v, 24, 4, 6); });
    return surface({ metres: 1, height: h, shade: (u, v, i, hh, cav) => ({
      c: blend([0.2, 0.16, 0.125], blend([0.47, 0.41, 0.34], [0.5, 0.49, 0.42], 0.5 + fbm(u, v, 3, 4)), step(0.15, 0.8, hh)).map((x) => x * (1 + 0.1 * cav)), r: 0.93,
    }), ao: 1.4 });
  },
  leaves: () => twig({ seed: 6, twigs: 6, side: 7, count: 600, length: [0.045, 0.08], width: 0.44, stem: 0.003, colors: [[0.19, 0.29, 0.09], [0.38, 0.48, 0.17]], reach: 0.45 }),
  needles: () => twig({ seed: 7, twigs: 5, side: 4, count: 1500, gather: 1, fan: 0.75, length: [0.10, 0.19], width: 0.034, stem: 0.003, colors: [[0.17, 0.27, 0.11], [0.36, 0.45, 0.20]], reach: 0.36 }),
};
