// Turns the Three.js models of a game into .glb files. Started by `smart models` and `smart verify`:
//   node build.mjs '{"sources": [files], "out": dir, "data": dir}'
// Prints one JSON line per model; every other line is a warning or an error.
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fail, load, provide } from './sources.mjs';

const config = JSON.parse(process.argv[2]);
process.env.SMART_DATA = config.data;

// Model files need no node_modules: these names lead to the Three.js and the kit next to this file.
const three = new URL('three/', import.meta.url).href;
provide((name) => {
  if (name === 'smartengine/kit') return new URL('kit.mjs', import.meta.url).href;
  if (name === 'three') return `${three}build/three.module.js`;
  if (name.startsWith('three/addons/')) return `${three}examples/jsm/${name.slice(13)}`;
  if (name.startsWith('three/')) return three + name.slice(6);
});

for (const level of ['warn', 'error']) console[level] = (...args) => console.log(`${level === 'warn' ? 'warning' : 'error'}: ${args.join(' ')}`);

const { convert } = await import('./convert.mjs');
mkdirSync(config.out, { recursive: true });
const models = await load(config.sources, { what: 'model', returns: 'a model', names: /^[A-Za-z0-9_-]+$/, rule: 'letters, digits, - and _' });
for (const [name, make] of models) {
  try {
    const { bytes, ...info } = await convert(name, make);
    const path = join(config.out, `${name}.glb`);
    // Unchanged files keep their time stamp, so Godot does not import them again.
    if (!existsSync(path) || !readFileSync(path).equals(bytes)) writeFileSync(path, bytes);
    console.log(JSON.stringify({ name, bytes: bytes.length, ...info }));
  } catch (error) {
    fail(name, error);
  }
}
