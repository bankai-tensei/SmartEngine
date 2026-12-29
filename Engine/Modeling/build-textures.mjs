// Turns textures/*.mjs of a game into images. Started by `smart textures` and `smart verify`:
//   node build-textures.mjs '{"sources": [files], "names": [names], "out": dir, "previews": dir, "data": dir}'
// Each texture becomes <name>_color.webp, <name>_normal.webp, <name>_orm.webp (shade, roughness, height) and
// <name>.json. No names: only list what there is. Prints one JSON line per texture; every other line is a problem.
import { mkdirSync, writeFileSync } from 'node:fs';
import { spawn, spawnSync } from 'node:child_process';
import { availableParallelism } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { png } from './png.mjs';
import { fail, load, provide } from './sources.mjs';

const config = JSON.parse(process.argv[2]);
process.env.SMART_DATA = config.data;
provide((name) => name === 'smartengine/paint' ? new URL('paint.mjs', import.meta.url).href : undefined);

const textures = await load(config.sources, { what: 'texture', returns: 'surface(...) or twig(...)', names: /^[A-Za-z0-9-]+$/, rule: 'letters, digits and -' });

if (process.exitCode) { /* reported above */ }
else if (!config.names) for (const name of textures.keys()) console.log(JSON.stringify({ name }));
else if (config.names.length === 1) build(config.names[0]);
else {
  // One process per texture: each keeps a core busy for seconds.
  const queue = [...config.names];
  await Promise.all(Array.from({ length: Math.min(6, availableParallelism()) }, async () => {
    for (let name; (name = queue.shift());) {
      const args = [fileURLToPath(import.meta.url), JSON.stringify({ ...config, names: [name] })];
      if (await new Promise((done) => spawn(process.execPath, args, { stdio: 'inherit' }).on('exit', done))) process.exitCode = 1;
    }
  }));
}

function build(name) {
  try {
    const made = textures.get(name)();
    if (!made?.images?.color) throw new Error('must return surface(...) or twig(...)');
    mkdirSync(config.out, { recursive: true });
    mkdirSync(config.previews, { recursive: true });
    for (const [kind, { channels, pixels }] of Object.entries(made.images)) {
      const file = join(config.out, `${name}_${kind}.webp`), image = png(made.size, made.size, channels, pixels, 3);
      ffmpeg(['-f', 'png_pipe', '-i', '-', '-c:v', 'libwebp', '-quality', kind === 'normal' ? '92' : '88', file], image);
    }
    writeFileSync(join(config.out, `${name}.json`), `${JSON.stringify({ metres: made.metres })}\n`);
    writeFileSync(join(config.previews, `${name}.png`), preview(made));
    console.log(JSON.stringify({ name, metres: made.metres, size: made.size, kinds: Object.keys(made.images) }));
  } catch (error) {
    fail(name, error);
  }
}

function ffmpeg(args, input) {
  const { status, stderr, error } = spawnSync('ffmpeg', ['-y', '-loglevel', 'error', ...args], { input, maxBuffer: 1 << 28 });
  if (status !== 0) throw new Error(`ffmpeg: ${error?.message ?? stderr}`);
}

/** Two by two repeats in slanting light: shows seams and patterns that repeat too clearly. */
function preview({ size, images: { color, normal } }) {
  const n = 512, k = size * 2 / n, out = new Uint8Array(n * n * 3);
  for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) {
    const i = (Math.floor(y * k) % size) * size + (Math.floor(x * k) % size), a = color.channels === 4 ? color.pixels[i * 4 + 3] / 255 : 1;
    const [nx, ny, nz] = [0, 1, 2].map((c) => normal.pixels[i * 3 + c] / 127.5 - 1);
    const light = 0.45 + 0.75 * Math.max(0, -0.55 * nx + 0.45 * ny + 0.7 * nz);
    for (let c = 0; c < 3; c++) out[(y * n + x) * 3 + c] = Math.min(255, (color.pixels[i * color.channels + c] * light) * a + [130, 165, 200][c] * (1 - a));
  }
  return png(n, n, 3, out, 3);
}
