import { defineConfig } from 'astro/config';

// Served from https://runlumi.app/windows/ by a Worker that claims only /windows
// paths, so the root runlumi.app site keeps its own Worker. Canonicals, sitemap
// entries and llms.txt links are all built from `site` + `base`.
export default defineConfig({
  site: 'https://runlumi.app',
  base: '/windows',
  output: 'static',
  // Build into dist/windows so the Worker's asset root mirrors the URL path.
  outDir: './dist/windows',
  trailingSlash: 'always',
  build: {
    format: 'directory',
    inlineStylesheets: 'always',
  },
});
