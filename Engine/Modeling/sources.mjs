// What build.mjs and build-textures.mjs have in common: they read the files of a game that make something, by name.
import { registerHooks } from 'node:module';
import { pathToFileURL } from 'node:url';

/** Lets the files import by names that need no node_modules. find(name) returns a URL, or undefined for other names. */
export const provide = (find) => registerHooks({ resolve: (name, context, next) => next(find(name) ?? name, context) });

/** Reports a mistake with its place in the game's file. The program goes on, and ends with exit code 1. */
export function fail(where, error) {
  process.exitCode = 1;
  const at = error.stack?.split('\n').find((l) => l.includes('file:///') && !l.includes('/three/'))?.trim();
  console.log(`error: ${where}: ${error.message}${at ? ` (${at})` : ''}`);
}

/**
 * The functions of all files, by name. A file without a default export is a helper of others.
 * what: for messages, e.g. 'model'; returns: what a function has to return; names: the allowed ones, in words: rule.
 */
export async function load(files, { what, returns, names, rule }) {
  const found = new Map();
  for (const file of files) {
    try {
      const { default: list = {} } = await import(pathToFileURL(file).href);
      for (const [name, make] of Object.entries(list)) {
        if (typeof make !== 'function') throw new Error(`'${name}' must be a function that returns ${returns}`);
        if (!names.test(name)) throw new Error(`'${name}' is no usable name: ${rule} only`);
        if (found.has(name)) throw new Error(`${what} '${name}' is defined twice`);
        found.set(name, make);
      }
    } catch (error) {
      fail(file, error);
    }
  }
  return found;
}
