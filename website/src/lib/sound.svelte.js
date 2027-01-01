// Nothing here is downloaded until the visitor turns the sound on.
const files = import.meta.glob('./sound/*.mp3', { eager: true, query: '?url', import: 'default' });

export const sound = $state({ on: false });

let ctx, master, bed;
let hushed = false;
const buffers = new Map();
const loops = new Map();
let wanted = [];

function load(name) {
	if (!buffers.has(name))
		buffers.set(name, fetch(files[`./sound/${name}.mp3`]).then((r) => r.arrayBuffer()).then((b) => ctx.decodeAudioData(b)));
	return buffers.get(name);
}

async function settle() {
	for (const [name, loop] of loops) {
		if (sound.on && wanted.some((w) => w[0] === name)) continue;
		loops.delete(name);
		if (!loop.playing) continue; // still downloading
		loop.gain.gain.linearRampToValueAtTime(0, ctx.currentTime + 1);
		loop.source.stop(ctx.currentTime + 1.1);
	}
	if (!sound.on) return;
	for (const [name, volume] of wanted) {
		if (loops.has(name)) continue;
		const gain = ctx.createGain();
		const source = ctx.createBufferSource();
		loops.set(name, { gain, source });
		try {
			source.buffer = await load(name);
		} catch {
			loops.delete(name);
			continue;
		}
		if (loops.get(name)?.source !== source) continue;
		source.loop = true;
		// MP3 keeps a breath of silence at both ends
		source.loopStart = 0.06;
		source.loopEnd = source.buffer.duration - 0.06;
		gain.gain.setValueAtTime(0, ctx.currentTime);
		gain.gain.linearRampToValueAtTime(volume, ctx.currentTime + 1.8);
		source.connect(gain).connect(bed);
		source.start(0, 0.06);
		loops.get(name).playing = true;
	}
}

export function toggleSound() {
	sound.on = !sound.on;
	if (sound.on && !ctx) {
		ctx = new AudioContext();
		master = ctx.createGain();
		master.gain.value = 0.8;
		master.connect(ctx.destination);
		// Music and weather have a tap of their own, so the trailer can turn it off
		bed = ctx.createGain();
		bed.gain.value = hushed ? 0 : 1;
		bed.connect(master);
		document.addEventListener('visibilitychange', () => (document.hidden ? ctx.suspend() : sound.on && ctx.resume()));
	}
	if (sound.on) ctx.resume();
	settle();
	if (sound.on) play('light', 0.5);
}

/** Quiets the music and weather while something else is playing, then brings them back. */
export function hush(quiet) {
	if (hushed === quiet) return;
	hushed = quiet;
	if (!ctx) return;
	const now = ctx.currentTime;
	bed.gain.cancelScheduledValues(now);
	bed.gain.setValueAtTime(bed.gain.value, now);
	bed.gain.linearRampToValueAtTime(quiet ? 0 : 1, now + (quiet ? 0.4 : 1.5));
}

/** Which loops this page wants, as [name, volume]. */
export function setScene(list) {
	wanted = list;
	if (ctx) settle();
}

export async function play(name, volume = 0.5, rate = 1) {
	if (!sound.on || !ctx) return;
	try {
		const buffer = await load(name);
		const source = ctx.createBufferSource();
		const gain = ctx.createGain();
		source.buffer = buffer;
		source.playbackRate.value = rate;
		gain.gain.value = volume;
		source.connect(gain).connect(master);
		source.start();
	} catch {
		/* a missing sound is not worth a broken page */
	}
}
