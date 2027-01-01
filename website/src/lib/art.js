import manifest from './art/manifest.json';
const files = import.meta.glob('./art/*.webp', { eager: true, query: '?url', import: 'default' });
export const url = (name) => files[`./art/${name}.webp`];

/** One picture: its size, addresses and a first rough look. */
export function art(name) {
	const info = manifest[name];
	if (!info) throw new Error(`There is no picture called "${name}"`);
	return { ...info, src: url(name), small: url(`${name}@s`) };
}
