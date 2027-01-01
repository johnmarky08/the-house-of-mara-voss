// The guide lives once, at the top of the repository. Every build takes the newest one.
import { copyFileSync } from 'node:fs';
const from = new URL('../../Player Guide.pdf', import.meta.url);
copyFileSync(from, new URL('../static/player-guide.pdf', import.meta.url));
console.log('Player Guide copied.');
