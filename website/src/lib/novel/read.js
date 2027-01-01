// Turns the plain-text chapters into data. In the text: "# id | title | picture | caption | weather",
// "> " is a letter, "* * *" is a pause, and _these marks_ are italics.
const files = import.meta.glob('./*.txt', { eager: true, query: '?raw', import: 'default' });

const inline = (text) => text.split(/(_[^_]+_)/).filter(Boolean).map((t) => (t.startsWith('_') && t.endsWith('_') ? { em: t.slice(1, -1) } : { t }));
const curly = (s) =>
	s.replace(/(^|[\s(—_])"/g, '$1“').replaceAll('"', '”').replace(/(^|[\s(“—])'/g, '$1‘').replaceAll("'", '’').replaceAll('...', '…');

function read(text) {
	return text.split(/^# /m).slice(1).map((part) => {
		const [head, ...rest] = part.split('\n');
		const [id, title, art, caption, weather] = head.split('|').map((s) => s.trim());
		const body = rest.join('\n').trim().split(/\n\s*\n/).map((p) => {
			if (p === '* * *') return { kind: 'pause' };
			const letter = p.startsWith('> ');
			return { kind: letter ? 'letter' : 'p', parts: inline(curly(letter ? p.slice(2) : p)) };
		});
		return { id, title: curly(title), art, caption: curly(caption), weather, body, words: rest.join(' ').split(/\s+/).length };
	});
}

const all = Object.keys(files).sort().map((k) => read(files[k]));
export const chapters = all.slice(0, 3).flat();
export const otherEndings = all[3];
export const minutes = Math.round(chapters.reduce((n, c) => n + c.words, 0) / 220);
