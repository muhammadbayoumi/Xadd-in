// Builds the window's page into three files: its script and its style sheet from the sources, and the document beside
// them. The three files are committed, so nothing that shows the page, and no build of the add-in, needs this build.
// They are built in batches: a task on the page changes the sources alone and leaves the folder page as it is, so that two
// tasks do not meet there. Its tests build the page by themselves. A pull request of its own brings the three files up to the
// sources after a few merges, before Excel is refreshed with a new page, and before a release, where the test
// The_committed_page_is_what_its_sources_build_where_it_ships fails otherwise. main.js and main.css are never merged by hand:
// run npm ci --ignore-scripts when the lock file changed, then npm run build, and commit what it wrote.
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
