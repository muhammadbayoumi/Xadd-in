// Builds the window's page into three files: its script and its style sheet from the sources, and the document beside
// them. The three files are committed, so nothing that shows the page, and no build of the add-in, needs this build.
// main.js and main.css are never merged by hand. Whoever brings main in settles the sources alone, runs
// npm ci --ignore-scripts when the lock file changed, runs npm run build, and commits what it wrote over the conflict. This holds
// also when Git merges the two files without a conflict. The test The_committed_page_is_what_its_sources_build fails otherwise.
import { build } from 'esbuild';
import { copyFile } from 'node:fs/promises';
import { join, resolve } from 'node:path';
import { icons } from './icons.mjs';

const app = import.meta.dirname;
// The folder of the committed files, or the folder given as the first argument.
const page = resolve(process.argv[2] ?? join(app, '..', 'page'));

await build({
  // With the folder of the sources as the working folder, and the entry point relative to it, the bytes are the same from
  // whatever folder the build is started in.
  absWorkingDir: app,
  entryPoints: ['src/main.tsx'],
  outdir: page,
  bundle: true,
  minify: true,
  format: 'esm',
  target: 'es2022',
  logLevel: 'warning',
  plugins: [icons],
  // Written out, though a minifying build sets it by itself: so that React's developer version is not built in if the
  // minifying is ever turned off.
  define: { 'process.env.NODE_ENV': '"production"' },
});

await copyFile(join(app, 'src', 'index.html'), join(page, 'index.html'));
