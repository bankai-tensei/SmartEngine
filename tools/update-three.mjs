// Copies the parts of Three.js that are useful for making models into Engine/Modeling/three:
//   npm pack three@<version>, unpack it, then: node tools/update-three.mjs <the unpacked package folder>
import { copyFileSync, mkdirSync, readFileSync, readdirSync, rmSync, statSync } from 'node:fs';
import { dirname, join, normalize, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const from = normalize(process.argv[2]), to = fileURLToPath(new URL('../Engine/Modeling/three/', import.meta.url));
const wanted = ['animation', 'curves', 'geometries', 'math', 'modifiers', 'utils', 'exporters/GLTFExporter.js',
  'loaders/FontLoader.js', 'loaders/OBJLoader.js', 'loaders/PLYLoader.js', 'loaders/STLLoader.js'];

const list = (path) => (statSync(path).isDirectory() ? readdirSync(path).flatMap((f) => list(join(path, f))) : [path]);
/** A file with everything it imports, or null if it needs the WebGPU build, which is not shipped. */
function withImports(file, seen = new Set()) {
  if (seen.has(file)) return seen;
  seen.add(file);
  for (const [, name] of readFileSync(file, 'utf8').matchAll(/^\s*(?:import|export)\s(?:[^;'"]*?from\s*)?['"]([^'"]+)['"]/gm)) {
    if (name === 'three') continue;
    if (!name.startsWith('.') || !withImports(normalize(join(dirname(file), name)), seen)) return null;
  }
  return seen;
}
const files = new Set(['LICENSE', 'package.json', 'build/three.module.js', 'build/three.core.js'].map((f) => join(from, f)));
for (const file of wanted.flatMap((w) => list(join(from, 'examples/jsm', w)))) withImports(file)?.forEach((f) => files.add(f));

rmSync(to, { recursive: true, force: true });
let bytes = 0;
for (const file of files) {
  const target = join(to, relative(from, file));
  mkdirSync(dirname(target), { recursive: true });
  copyFileSync(file, target);
  bytes += statSync(file).size;
}
console.log(`${files.size} files, ${Math.round(bytes / 1024)} KB`);
