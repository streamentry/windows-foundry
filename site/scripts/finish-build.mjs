// The asset Worker resolves a missing path to the nearest 404.html walking up
// from the request; put one at the root too so /windows itself is covered.
import { copyFileSync } from 'node:fs';

copyFileSync(new URL('../dist/windows/404.html', import.meta.url), new URL('../dist/404.html', import.meta.url));
console.log('finish-build: 404 page placed');
