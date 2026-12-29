// Seamless textures of real surfaces by code, imported as 'smartengine/paint'. See: smart guide textures

export const clamp = (v, a = 0, b = 1) => (v < a ? a : v > b ? b : v);
export const lerp = (a, b, t) => a + (b - a) * t;
export const step = (a, b, v) => { const t = clamp((v - a) / (b - a)); return t * t * (3 - 2 * t); };
export const blend = (a, b, t) => [lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t)];

export function random(seed) {
  return () => {
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const hash = (x, y, s) => {
  let h = Math.imul(x, 374761393) ^ Math.imul(y, 668265263) ^ Math.imul(s, 1274126177);
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
};
const wrap = (v, n) => ((v % n) + n) % n;

/** Seamless gradient noise, about -1..1. u, v in 0..1 cover the texture; fu, fv = whole number of cells across. */
export function noise(u, v, fu, fv = fu, seed = 0) {
  const x = u * fu, y = v * fv, x0 = Math.floor(x), y0 = Math.floor(y), fx = x - x0, fy = y - y0;
  const g = (ix, iy, dx, dy) => { const a = hash(wrap(ix, fu), wrap(iy, fv), seed) * 6.2831853; return Math.cos(a) * dx + Math.sin(a) * dy; };
  const sx = fx * fx * fx * (fx * (fx * 6 - 15) + 10), sy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
  return 1.5 * lerp(lerp(g(x0, y0, fx, fy), g(x0 + 1, y0, fx - 1, fy), sx), lerp(g(x0, y0 + 1, fx, fy - 1), g(x0 + 1, y0 + 1, fx - 1, fy - 1), sx), sy);
}

export function fbm(u, v, fu, octaves = 5, fv = fu, seed = 0, gain = 0.5) {
  let sum = 0, amp = 1, total = 0;
  for (let i = 0; i < octaves; i++, amp *= gain, fu *= 2, fv *= 2) { sum += amp * noise(u, v, fu, fv, seed + i * 17); total += amp; }
  return sum / total;
}

/** Seamless cells: distance to the nearest and second nearest point (in cells) and the id (0..1) of the nearest. */
export function cells(u, v, f, seed = 0, jitter = 1) {
  const x = u * f, y = v * f, x0 = Math.floor(x), y0 = Math.floor(y);
  let d1 = 9, d2 = 9, id = 0;
  for (let j = -1; j <= 1; j++) for (let i = -1; i <= 1; i++) {
    const cx = wrap(x0 + i, f), cy = wrap(y0 + j, f);
    const px = x0 + i + 0.5 + (hash(cx, cy, seed) - 0.5) * jitter, py = y0 + j + 0.5 + (hash(cx, cy, seed + 1) - 0.5) * jitter;
    const d = Math.hypot(px - x, py - y);
    if (d < d1) { d2 = d1; d1 = d; id = hash(cx, cy, seed + 2); } else if (d < d2) d2 = d;
  }
  return [d1, d2, id];
}

/** Thin wandering cracks, 0..1: the borders of large cells, here and there. */
export function cracks(u, v, f, seed = 0) {
  const wu = u + 0.012 * fbm(u, v, 12, 3, 12, seed), wv = v + 0.012 * fbm(u, v, 12, 3, 12, seed + 5);
  const [a, b] = cells(wu, wv, f, seed);
  return (1 - step(0, 0.013, b - a)) * step(0.05, 0.3, fbm(u, v, 3, 2, 3, seed + 9));
}

/** One number per pixel, n x n: f(u, v, x, y). */
export const field = (n, f) => {
  const a = new Float32Array(n * n);
  for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) a[y * n + x] = f((x + 0.5) / n, (y + 0.5) / n, x, y);
  return a;
};

/** Seamless box blur, three times: close to a Gauss filter. */
export function blur(a, n, r) {
  let from = a, to = new Float32Array(n * n);
  for (let pass = 0; pass < 6; pass++) {
    const along = pass % 2 ? n : 1, across = pass % 2 ? 1 : n;
    for (let j = 0; j < n; j++) {
      let sum = 0;
      for (let i = -r; i <= r; i++) sum += from[j * across + wrap(i, n) * along];
      for (let i = 0; i < n; i++) {
        to[j * across + i * along] = sum / (2 * r + 1);
        sum += from[j * across + wrap(i + r + 1, n) * along] - from[j * across + wrap(i - r, n) * along];
      }
    }
    [from, to] = [to, pass === 0 ? new Float32Array(n * n) : from];
  }
  return from;
}

const byte = (v) => Math.round(clamp(v) * 255);

/**
 * A surface that repeats every `metres`. height(u, v, x, y) is in metres (or a finished field); from it come the
 * normals, the shade in cracks and the preview. shade(u, v, i, h, cavity) => { c: [r, g, b] as seen on screen, r: roughness }
 * with h = height 0..1 and cavity = -1 (in a crack) .. 1 (on an edge). radius: size in pixels of what counts as a crack.
 */
export function surface({ metres, size = 1024, height, shade, ao = 1, radius = 10 }) {
  const n = size, relief = typeof height === 'function' ? field(n, height) : height;
  const soft = blur(relief, n, radius);
  let lo = Infinity, hi = -Infinity, depth = 0;
  for (let i = 0; i < relief.length; i++) {
    lo = Math.min(lo, relief[i]);
    hi = Math.max(hi, relief[i]);
    depth += Math.abs(relief[i] - soft[i]);
  }
  if (!Number.isFinite(hi - lo)) throw new Error('height gives a value that is not a number');
  depth = depth / relief.length * 3 + 1e-9;
  // Only real gaps are dark inside: a rough wall has none, however uneven it looks.
  const shadow = ao * clamp(depth / (radius * metres / n) * 1.2);
  const color = new Uint8Array(n * n * 3), normal = new Uint8Array(n * n * 3), orm = new Uint8Array(n * n * 3);
  const texel = metres / n;
  for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) {
    const i = y * n + x, h = (relief[i] - lo) / (hi - lo + 1e-9), cavity = clamp((relief[i] - soft[i]) / depth, -1, 1);
    const dx = (relief[y * n + wrap(x + 1, n)] - relief[y * n + wrap(x - 1, n)]) / (2 * texel);
    const dy = (relief[wrap(y + 1, n) * n + x] - relief[wrap(y - 1, n) * n + x]) / (2 * texel);
    const l = Math.hypot(dx, dy, 1), { c, r } = shade((x + 0.5) / n, (y + 0.5) / n, i, h, cavity);
    color.set(c.map(byte), i * 3);
    normal.set([byte(0.5 - dx / l / 2), byte(0.5 + dy / l / 2), byte(0.5 + 0.5 / l)], i * 3);
    orm.set([byte(1 + Math.min(0, cavity) * 0.75 * shadow), byte(r), byte(h)], i * 3);
  }
  return { metres, size: n, images: { color: { channels: 3, pixels: color }, normal: { channels: 3, pixels: normal }, orm: { channels: 3, pixels: orm } } };
}

/**
 * A twig with leaves on a transparent ground, for the cards of trees and bushes. length: [shortest, longest] leaf and
 * side: number of smaller twigs on each twig; gather: 1 = the leaves sit in tufts at the tips, like needles of a pine;
 * fan: how far leaves point away from their twig, in radians.
 * reach: length of the twigs, as parts of the picture; width: of a leaf, as a part of its length; colors: [dark, light].
 * depth: how much darker the leaves underneath are; stem: 0 = no twigs to be seen.
 */
export function twig({ size = 1024, twigs = 6, count, length, width, colors, reach, stem = 0.004, side = 0, gather = 0, fan = 0.7, depth = 0.45, seed = 1 }) {
  const N = size, rnd = random(seed);
  const color = new Float32Array(N * N * 3), alpha = new Float32Array(N * N), normal = new Float32Array(N * N * 3);
  for (let i = 0; i < N * N; i++) normal[i * 3 + 2] = 1;
  const draw = (cx, cy, a, len, tint) => {
    const w = tint ? len * width : stem, tilt = (rnd() - 0.5) * 0.9, ca = Math.cos(a), sa = Math.sin(a), R = Math.ceil(len * N);
    const x0 = Math.floor(cx * N), y0 = Math.floor(cy * N);
    for (let y = y0 - R; y <= y0 + R; y++) for (let x = x0 - R; x <= x0 + R; x++) {
      if (x < 0 || y < 0 || x >= N || y >= N) continue;
      const dx = (x + 0.5) / N - cx, dy = (y + 0.5) / N - cy, t = (dx * ca + dy * sa) / len, s = -dx * sa + dy * ca;
      if (t < 0 || t > 1) continue;
      const half = tint ? w * 0.5 * Math.pow(Math.sin(Math.PI * Math.pow(t, 0.8)), 0.8) : w * (1 - 0.6 * t);
      const cover = clamp((half - Math.abs(s)) * N + 0.5);
      if (cover <= 0) continue;
      const i = y * N + x, side = s / (half + 1e-6);
      const vein = !tint || width < 0.1 ? 0 : (1 - step(0, 0.09, Math.abs(side))) * 0.8
        + (1 - step(0, 0.25, Math.abs(((t * 7 - Math.abs(side) * 1.6) % 1 + 1) % 1 - 0.5))) * 0.22;
      const c = blend(tint ?? [0.23, 0.18, 0.12], [0.55, 0.64, 0.32], vein * 0.6).map((v) => v * (1 + side * 0.14 * Math.sign(tilt) - 0.12 * (1 - t)));
      for (let k = 0; k < 3; k++) color[i * 3 + k] = lerp(color[i * 3 + k], c[k], alpha[i] > 0 ? cover : 1);
      alpha[i] = Math.max(alpha[i], cover);
      const nx = -sa * (side * 0.35 + tilt), ny = ca * (side * 0.35 + tilt), l = Math.hypot(nx, ny, 1);
      normal.set([nx / l, ny / l, 1 / l], i * 3);
    }
  };
  const stems = Array.from({ length: twigs }, (_, i) => [i / twigs * 6.283 + rnd() * 0.5, reach * (0.75 + 0.25 * rnd())]);
  const all = stems.map(([a, l]) => [0.5, 0.5, a, l]);
  for (const [a, l] of stems) for (let k = 0; k < side; k++) { // twigs of the twigs, shorter towards the tip
    const t = 0.06 + 0.88 * (k + rnd() * 0.6) / side, turn = (k % 2 ? 1 : -1) * (0.5 + rnd() * 0.5);
    all.push([0.5 + Math.cos(a) * l * t, 0.5 + Math.sin(a) * l * t, a + turn, l * (0.62 - 0.38 * t) * (0.7 + 0.5 * rnd())]);
  }
  if (stem > 0) for (const [x, y, a, l] of all) draw(x, y, a, l, null);
  const longest = all.reduce((sum, twig) => sum + twig[3], 0);
  for (let k = 0; k < count; k++) {
    let pick = rnd() * longest, n = 0; // long twigs carry more leaves
    while (n < all.length - 1 && (pick -= all[n][3]) > 0) n++;
    const [x, y, a, l] = all[n], along = Math.sqrt(0.02 + 0.98 * rnd()), t = lerp(along, 0.94 + 0.06 * along, gather), turn = (rnd() < 0.5 ? -1 : 1) * (fan * 0.5 + rnd() * fan);
    const light = 1 - depth + depth * k / count; // later leaves lie on top
    draw(x + Math.cos(a) * l * t, y + Math.sin(a) * l * t, a + (gather > 0 ? turn * 2 * rnd() : turn), lerp(length[0], length[1], rnd()), blend(colors[0], colors[1], rnd()).map((v) => v * light));
  }
  // Colour bleeds outwards, so that the smaller mipmaps get no dark rim.
  const w = blur(alpha, N, 24), spread = [0, 1, 2].map((k) => blur(field(N, (u, v, x, y) => color[(y * N + x) * 3 + k] * alpha[y * N + x]), N, 24));
  const px = new Uint8Array(N * N * 4), nm = new Uint8Array(N * N * 3);
  for (let i = 0; i < N * N; i++) {
    for (let k = 0; k < 3; k++) px[i * 4 + k] = byte(alpha[i] > 0 ? color[i * 3 + k] : w[i] > 1e-4 ? spread[k][i] / w[i] : lerp(colors[0][k], colors[1][k], 0.5));
    px[i * 4 + 3] = byte(alpha[i]);
    nm.set([0.5 + normal[i * 3] / 2, 0.5 - normal[i * 3 + 1] / 2, 0.5 + normal[i * 3 + 2] / 2].map(byte), i * 3);
  }
  return { metres: 1, size: N, images: { color: { channels: 4, pixels: px }, normal: { channels: 3, pixels: nm } } };
}
