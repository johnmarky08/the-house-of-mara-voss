import { defineConfig } from 'vite';
import { sveltekit } from '@sveltejs/kit/vite';
import adapter from '@sveltejs/adapter-static';
import { SITE_URL } from './src/lib/site.js';

export default defineConfig({
	build: {
		// Pictures and sounds stay separate files, so a page only loads its own.
		assetsInlineLimit: (file) => file.endsWith('.png') && !file.includes('cursor-')
	},
	plugins: [
		sveltekit({
			adapter: adapter({ pages: 'build', assets: 'build' }),
			paths: { origin: SITE_URL, relative: false },
			// Small enough to go inside each page, so nothing waits for a stylesheet.
			inlineStyleThreshold: 40000,
			// Scripts are allowed by their fingerprint only. Headers that a page cannot
			// set for itself (framing, referrer and so on) are in static/_headers.
			csp: {
				mode: 'hash',
				directives: {
					'default-src': ['self'],
					'script-src': ['self'],
					'style-src': ['self', 'unsafe-inline'],
					'img-src': ['self', 'data:'],
					'font-src': ['self'],
					'media-src': ['self'],
					'connect-src': ['self'],
					'frame-src': ['https://www.youtube-nocookie.com'],
					'object-src': ['none'],
					'base-uri': ['none'],
					'form-action': ['none']
				}
			}
		})
	]
});
