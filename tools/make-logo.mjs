// Makes the pictures of the engine's logo in Engine/Logo from the letters of the splash (Engine/Runtime/SplashLetters.cs):
//   node tools/make-logo.mjs
// The PNGs are drawn by Edge without a window. splash.mp4 and png/splash-title.png are not made here.
import { execFile } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { promisify } from 'node:util';

const root = fileURLToPath(new URL('..', import.meta.url)), out = join(root, 'Engine/Logo');
const letters = {};
const source = readFileSync(join(root, 'Engine/Runtime/SplashLetters.cs'), 'utf8');
for (const [, name, width, loops] of source.matchAll(/new\('(\w)', ([\d.]+)f?, \[(.*?)\]\)/g)) {
  letters[name] = {
    width: +width,
    loops: [...loops.matchAll(/L\((.*?)\)/g)].map(([, list]) => {
      const v = list.split(',').map(parseFloat);
      return Array.from({ length: v.length / 2 }, (_, i) => [v[i * 2], v[i * 2 + 1]]);
    }),
  };
}
if (Object.keys(letters).length !== 9) throw new Error('SplashLetters.cs was not understood.');

// In units of the letters (10 high): between letters, between rows, depth of the solid, margin, bevel.
const space = 1.3, rowGap = 2.6, depth = [0.5, 1.05], margin = 5, bevel = 0.34, scale = 20;
const num = (v) => String(+(v * scale).toFixed(2));
const path = (p) => 'M' + p.map(([x, y]) => `${num(x)} ${num(y)}`).join('L') + 'Z';

/** Every letter of the rows with its loops moved to their place. */
function place(rows) {
  return rows.flatMap((text, row) => {
    let x = 0;
    return [...text].flatMap((name) => {
      const at = x, g = letters[name];
      x += (g?.width ?? 3) + space;
      return g ? [{ name, right: at + g.width, bottom: row * (10 + rowGap) + 10, loops: g.loops.map((l) => l.map(([a, b]) => [a + at, b + row * (10 + rowGap)])) }] : [];
    });
  });
}

function svg(placed, body, extra = [0, 0]) {
  const w = Math.max(...placed.map((l) => l.right)) + extra[0] + 2 * margin, h = Math.max(...placed.map((l) => l.bottom)) + extra[1] + 2 * margin;
  return { w, h, text: `<svg xmlns="http://www.w3.org/2000/svg" viewBox="${num(-margin)} ${num(-margin)} ${num(w)} ${num(h)}" role="img" aria-label="Smart Engine"><title>Smart Engine</title>${body}</svg>\n` };
}

function flat(rows, ink, cursor) {
  const placed = place(rows);
  const fill = (color, wanted) => `<path fill="${color}" fill-rule="evenodd" d="${placed.filter((l) => (l.name === 'I') === wanted).flatMap((l) => l.loops.map(path)).join('')}"/>`;
  return svg(placed, fill(ink, false) + fill(cursor, true));
}

// Colours measured in the last picture of the splash.
const white = { face: '#F0F3FC', light: '#FFFFFF', right: '#9CA9C4', down: '#BAC4D9', wall: '#4C525E', wall2: '#5B616D' };
const blue = { face: '#3D7EFF', light: '#5C94FF', right: '#3568FF', down: '#3568FF', wall: '#1F49B8', wall2: '#2857D2' };

function solid(rows) {
  const placed = place(rows), walls = {}, bevels = {}, faces = {}, outline = [];
  const add = (to, color, d) => (to[color] ??= []).push(d);
  for (const { name, loops } of placed) {
    const color = name === 'I' ? blue : white;
    loops.forEach((loop, k) => {
      const n = loop.length, next = (i) => (i + 1) % n;
      const area = loop.reduce((sum, [x, y], i) => sum + x * loop[next(i)][1] - loop[next(i)][0] * y, 0);
      const sign = Math.sign(area) * (k ? -1 : 1);
      const normals = loop.map(([x, y], i) => {
        const [u, v] = [loop[next(i)][0] - x, loop[next(i)][1] - y], length = Math.hypot(u, v);
        return [(v * sign) / length, (-u * sign) / length];
      });
      const inner = loop.map(([x, y], i) => {
        const a = normals[(i + n - 1) % n], b = normals[i], d = bevel / (1 + a[0] * b[0] + a[1] * b[1]);
        return [x - (a[0] + b[0]) * d, y - (a[1] + b[1]) * d];
      });
      add(faces, color.face, path(inner));
      normals.forEach(([nx, ny], i) => {
        const a = loop[i], b = loop[next(i)];
        if (nx * depth[0] + ny * depth[1] > 1e-6) {
          const wall = path([a, b, [b[0] + depth[0], b[1] + depth[1]], [a[0] + depth[0], a[1] + depth[1]]]);
          add(walls, ny > Math.abs(nx) * 0.35 ? color.wall : color.wall2, wall);
          outline.push(wall);
        }
        const side = ny > 0.7 ? 'down' : nx > 0.3 ? 'right' : ny > 0.3 ? 'down' : 'light';
        add(bevels, color[side], path([a, b, inner[next(i)], inner[i]]));
      });
      outline.push(path(loop));
    });
  }
  const layer = (parts, seam) => Object.entries(parts).map(([color, d]) => `<path fill="${color}"${seam ? ` stroke="${color}" stroke-width="${seam}"` : ' fill-rule="evenodd"'} d="${d.join('')}"/>`).join('');
  // The dark line around everything keeps the white faces visible on white.
  return svg(placed, `<path fill="none" stroke="${white.wall}" stroke-width="6" stroke-linejoin="bevel" d="${outline.join('')}"/>` + layer(walls, 0.6) + layer(bevels, 0.4) + layer(faces), depth);
}

const two = ['SMART', 'ENGINE'], one = ['SMART ENGINE'], ink = '#262B35';
const pictures = {
  'smart-engine': solid(two),
  'smart-engine-flat': flat(two, ink, blue.face), 'smart-engine-flat-on-dark': flat(two, '#FFFFFF', blue.face),
  'smart-engine-line': flat(one, ink, blue.face), 'smart-engine-line-on-dark': flat(one, '#FFFFFF', blue.face),
  'smart-engine-black': flat(two, '#000000', '#000000'), 'smart-engine-white': flat(two, '#FFFFFF', '#FFFFFF'),
};

const edge = join(process.env['ProgramFiles(x86)'], 'Microsoft/Edge/Application/msedge.exe'), temp = mkdtempSync(join(tmpdir(), 'smart-logo-'));
try {
  for (const [name, { w, h, text }] of Object.entries(pictures)) {
    writeFileSync(join(out, `${name}.svg`), text);
    const page = join(temp, `${name}.html`);
    writeFileSync(page, `<style>body{margin:0}svg{display:block;width:2400px}</style>${text}`);
    await promisify(execFile)(edge, ['--headless=new', '--disable-gpu', '--hide-scrollbars', `--user-data-dir=${join(temp, 'profile')}`, '--default-background-color=00000000',
      `--window-size=2400,${Math.ceil((2400 * h) / w)}`, `--screenshot=${join(out, 'png', `${name}.png`)}`, pathToFileURL(page).href]);
    console.log(name);
  }
} finally {
  rmSync(temp, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}
