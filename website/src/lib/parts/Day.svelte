<script>
	import { art, url } from '#lib/art.js';
	import { calm, animate } from '#lib/motion.js';
	import { play } from '#lib/sound.svelte.js';
	import { weather } from '#lib/weather.js';

	/** One day at the house. The clock turns it; at night the pointer is a flashlight. */
	let { children } = $props();
	const times = [
		{ id: 'morn', name: '7:42', clock: 7.7, sky: '#b3d9e9', air: 'dust', say: '“Fetch me at four!” says Ida, with her mouth full.' },
		{ id: 'four', name: '4:00', clock: 16, sky: '#cbd5cd', air: 'leaves', say: 'She is waiting by the apples.' },
		{ id: 'late', name: '4:47', clock: 16.783, sky: '#ba6582', air: 'leaves', say: 'The swing is still moving.' },
		{ id: 'night', name: 'Night', clock: 26, sky: '#384e7b', air: 'rain', say: 'Every night, Mara comes back to this house.' }
	];
	const still = art('t-four');
	let at = $state(1);
	let touched = false;
	function go(i) {
		touched = true;
		at = i;
		play(i === 3 ? 'light' : 'page', 0.5);
	}

	const load = (src) => new Promise((ok, no) => { const im = new Image(); im.onload = () => ok(im); im.onerror = no; im.src = src; });
	const layer = (w, h) => Object.assign(document.createElement('canvas'), { width: w, height: h });

	function face(ctx, clock) {
		const line = (a, len, col, thick) => { for (let i = 0; i <= len; i++) ctx.fillStyle = col, ctx.fillRect(Math.round(13 + Math.sin(a) * i - thick / 2 + 0.5), Math.round(13 - Math.cos(a) * i - thick / 2 + 0.5), thick, thick); };
		ctx.clearRect(0, 0, 27, 27);
		for (let y = 0; y < 27; y++) for (let x = 0; x < 27; x++) {
			const d = Math.hypot(x - 13, y - 13);
			if (d > 13.4) continue;
			ctx.fillStyle = d > 12.4 ? '#120c0c' : d > 9.8 ? (x + y < 26 ? '#a05a2b' : '#6a3619') : d > 9 ? '#120c0c' : '#f4ead2';
			ctx.fillRect(x, y, 1, 1);
		}
		for (let i = 0; i < 12; i++) { ctx.fillStyle = i % 3 ? '#a8977a' : '#2b1a18'; ctx.fillRect(Math.round(13 + Math.sin(i * Math.PI / 6) * 7.6), Math.round(13 - Math.cos(i * Math.PI / 6) * 7.6), 1, 1); }
		line((clock / 12) * Math.PI * 2, 4, '#2b1a18', 2);
		line(clock * Math.PI * 2, 6, '#c2303a', 1);
	}

	function run(canvas) {
		const scene = canvas.parentElement, dial = scene.querySelector('.dial').getContext('2d');
		face(dial, times[1].clock);
		if (calm()) return;
		let gone = false, stop = () => {};
		const ctx = canvas.getContext('2d', { alpha: false });
		const pictures = {}, ask = (id) => (pictures[id] ??= load(url(`t-${id}`)).then((im) => (pictures[id] = im)).catch(() => delete pictures[id]));
		Promise.all([ask('four'), load(url('s-ida'))]).then(([, ida]) => {
			if (gone) return;
			// Each light of day has its own Ida, and its own rope
			const ropes = { morn: ['#8d6a48', '#4b3626'], four: ['#a9744a', '#4a2c1a'], late: ['#8e4a46', '#3b1a22'], night: ['#3c4768', '#161d33'] };
			let w = 0, h = 0, ox = 0, oy = 0, px = 1, now = 1, was = 1, mix = 1, clock = times[1].clock, drift = 9, visible = true;
			const sky = weather([0, 1, 2].map((i) => url(`s-leaf-${i}`)));
			const R = 34, beam = layer(R * 2, R * 2), b = beam.getContext('2d'), spot = layer(R * 2, R * 2), c = spot.getContext('2d'), torch = { x: 190, y: 190, tx: 190, ty: 190, held: false, glow: 0 };
			const data = b.createImageData(R * 2, R * 2), bayer = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];
			for (let y = 0; y < R * 2; y++) for (let x = 0; x < R * 2; x++) data.data[(y * R * 2 + x) * 4 + 3] = (1 - Math.hypot(x - R + 0.5, y - R + 0.5) / R) * 2 > (bayer[(y % 4) * 4 + (x % 4)] + 0.5) / 16 ? 150 : 0;
			b.putImageData(data, 0, 0);

			const size = () => {
				const pic = scene.querySelector('.still');
				px = pic.clientWidth / 384;
				w = canvas.width = Math.ceil(scene.clientWidth / px) + 2;
				h = canvas.height = Math.ceil(scene.clientHeight / px);
				ox = Math.round(pic.offsetLeft / px);
				oy = h - 320;
				canvas.style.width = `${w * px}px`;
				canvas.style.height = `${h * px}px`;
				canvas.style.left = `${pic.offsetLeft - ox * px}px`;
				sky.set(times[now].air, w, h, times[now].air === 'dust' ? 0.5 : 1);
			};
			size();
			const ro = new ResizeObserver(size);
			ro.observe(scene);
			const io = new IntersectionObserver(([e]) => (visible = e.isIntersecting));
			io.observe(scene);
			const point = (e) => {
				const r = canvas.getBoundingClientRect();
				if (e.clientY > r.bottom) return away();
				torch.tx = ((e.clientX - r.left) / r.width) * w - ox;
				torch.ty = ((e.clientY - r.top) / r.height) * h - oy;
				// A new touch lights up where the finger is, not where the last one was.
				if (torch.glow <= 0) { torch.x = torch.tx; torch.y = torch.ty; }
				torch.held = true;
			};
			const away = () => (torch.held = false);
			// The menu lies over the house, so the light listens to the whole window.
			const lift = (e) => e.pointerType !== 'mouse' && away();
			const off = new AbortController(), on = { passive: true, signal: off.signal };
			addEventListener('pointermove', point, on);
			addEventListener('pointerdown', point, on);
			addEventListener('pointerup', lift, on);
			addEventListener('pointercancel', lift, on);
			document.documentElement.addEventListener('pointerleave', away, on);
			addEventListener('blur', away, on);
			const turn = setInterval(() => { if (!touched && visible && !document.hidden) at = (at + 1) % 4; }, 8000);

			const veils = [], veil = (color) => {
				const v = layer(640, 40), g = v.getContext('2d');
				g.fillStyle = color;
				for (let y = 0; y < 40; y++) for (let x = 0; x < 640; x++) if (1 - y / 40 > (bayer[(y % 4) * 4 + (x % 4)] + 0.5) / 16) g.fillRect(x, y, 1, 1);
				return v;
			};
			const backdrop = (i) => {
				const im = pictures[times[i].id];
				ctx.fillStyle = times[i].sky;
				ctx.fillRect(0, 0, w, h);
				if (!(im instanceof Image)) return;
				ctx.drawImage(im, ox, oy);
				if (oy > 0) ctx.drawImage((veils[i] ??= veil(times[i].sky)), 0, oy);
			};
			const swing = (i, t) => {
				const [light, shade] = ropes[times[i].id], wide = [0.03, 0.15, 0.2, 0.05][i], a = Math.sin(t * (i === 2 ? 2.5 : 1.9)) * wide;
				const dx = Math.sin(a) * 66, dy = (Math.cos(a) - 1) * 66, X = ox + 99, Y = oy + 232;
				for (const [top, x] of [[172, 0], [156, 24]])
					for (let y = top; y < 232; y++) {
						const k = (y - top) / (232 - top), rx = Math.round(X + x + dx * k), ry = Math.round(oy + y + dy * k);
						ctx.fillStyle = light; ctx.fillRect(rx, ry, 1, 1);
						ctx.fillStyle = shade; ctx.fillRect(rx + 1, ry, 1, 1);
					}
				const sx = Math.round(X + dx), sy = Math.round(Y + dy);
				if (i === 1) ctx.drawImage(ida, sx - 4, sy - 35);
				else { ctx.fillStyle = shade; ctx.fillRect(sx - 4, sy, 34, 4); ctx.fillStyle = light; ctx.fillRect(sx - 3, sy, 32, 2); }
			};
			const end = animate(canvas, 24, (dt, t) => {
				if (at !== now && pictures[times[at].id] instanceof Image) { was = now; now = at; mix = 0; sky.set(times[now].air, w, h, times[now].air === 'dust' ? 0.5 : 1); }
				else if (at !== now) ask(times[at].id);
				if ((drift -= dt) < 0) { drift = 1e9; times.forEach((x) => ask(x.id)); }
				if (mix < 1) {
					mix = Math.min(1, mix + dt * 1.1);
					backdrop(was); swing(was, t);
					ctx.globalAlpha = Math.round(mix * 7) / 7;
				}
				backdrop(now);
				swing(now, t);
				ctx.globalAlpha = 1;
				// Nobody holding it, no light.
				torch.glow = Math.max(0, Math.min(1, torch.glow + dt * (torch.held ? 7 : -5)));
				if (now === 3 && torch.glow > 0 && pictures.four instanceof Image) {
					const k = Math.min(1, dt * 14);
					torch.x += (torch.tx - torch.x) * k; torch.y += (torch.ty - torch.y) * k;
					const bx = Math.round(torch.x) - R, by = Math.round(torch.y) - R;
					c.globalCompositeOperation = 'copy'; c.drawImage(beam, 0, 0);
					c.globalCompositeOperation = 'source-in'; c.fillStyle = times[1].sky; c.fillRect(0, 0, R * 2, R * 2);
					c.globalCompositeOperation = 'source-atop'; c.drawImage(pictures.four, -bx, -by);
					ctx.globalAlpha = mix * Math.ceil(torch.glow * 4) / 4; ctx.drawImage(spot, ox + bx, oy + by); ctx.globalAlpha = 1;
				}
				sky.draw(ctx, dt, t);
				const want = times[now].clock;
				if (Math.abs(clock - want) > 0.004) { clock += (want - clock) * Math.min(1, dt * 3.4); face(dial, clock); }
			});
			canvas.classList.add('on');
			stop = () => { end(); ro.disconnect(); io.disconnect(); clearInterval(turn); off.abort(); };
		}).catch(() => {});
		return () => { gone = true; stop(); };
	}
</script>

<section class="day" class:dark-out={at === 3} style:--sky={times[at].sky} aria-label="The house">
	<img class="still px" src={still.src} alt="The house of Mara Voss, with an apple tree, a swing, and a road leading away" width="384" height="320" fetchpriority="high" decoding="async" />
	<canvas class="live px" {@attach run} aria-hidden="true"></canvas>
	<div class="shade" aria-hidden="true"></div>
	<div class="words">{@render children()}</div>
	<div class="time">
		<canvas class="dial px" width="27" height="27" aria-hidden="true"></canvas>
		<div>
			<p aria-live="polite">{times[at].say}</p>
			<div class="tabs" role="group" aria-label="Time of day">{#each times as t, i (t.id)}<button class="plate" class:on={at === i} aria-pressed={at === i} onclick={() => go(i)}>{t.name}</button>{/each}</div>
		</div>
	</div>
</section>

<style>
	/* --px is one pixel of the picture. On a phone the swing and the house stay in view. */
	.day { --px: max(100vw / 384, min(100vw / 196, 100svh / 250)); --left: min(0px, 50vw - var(--px) * 168); position: relative; height: 100svh; min-height: 32rem; overflow: hidden; background: var(--sky); isolation: isolate; }
	@media (min-aspect-ratio: 13 / 10) { .day { --left: calc(50vw - var(--px) * 192); } }
	.still { position: absolute; left: var(--left); bottom: 0; width: calc(var(--px) * 384); max-width: none; mask: linear-gradient(#0000, #000 12%); }
	.live { position: absolute; bottom: 0; max-width: none; opacity: 0; }
	.live:global(.on) { opacity: 1; }
	.shade { position: absolute; inset: auto 0 0; height: 15rem; background: linear-gradient(#0f141d00, #0f141dcc 70%, var(--night)); pointer-events: none; }
	.words { position: absolute; right: max(var(--gap), 50vw - 46rem); top: calc(var(--bar) + 2.5svh); width: min(46vw, 39rem); text-align: center; }
	.time { position: absolute; left: 50%; bottom: max(1.2rem, 2.4svh); transform: translateX(-50%); display: flex; align-items: center; gap: 1.1rem; width: max-content; max-width: calc(100% - 2 * var(--gap)); }
	.dial { flex: none; width: 81px; height: 81px; }
	.time p { line-height: 1.2; margin-bottom: 0.45rem; text-shadow: 0 2px 0 #0b0f17, 0 0 12px #0b0f17; }
	.tabs { display: flex; gap: 0.3rem; }
	.tabs button { min-height: 2.75rem; white-space: nowrap; filter: brightness(0.72) saturate(0.8); transition: filter 0.15s, transform 0.12s steps(2); }
	.tabs button:hover { filter: none; }
	.tabs .on { filter: brightness(1.12); transform: translateY(-3px); }
	@media (max-aspect-ratio: 13 / 10) {
		.words { right: 0; left: 0; width: auto; padding-inline: var(--gap); top: calc(var(--bar) + 1svh); }
	}
	@media (max-width: 30rem) { .time { gap: 0.7rem; } .dial { width: 54px; height: 54px; } .tabs { gap: 0.2rem; } .tabs button { padding-inline: 0; font-size: 0.9rem; } .tabs button::before { --rivet: linear-gradient(#0000 0 0); } .time p { min-height: 2.4em; display: flex; align-items: end; } }
	@media (max-width: 22rem) { .dial { display: none; } .tabs { justify-content: center; } .time p { min-height: 0; justify-content: center; } }
	@media (max-width: 19rem) { .tabs { gap: 0.15rem; } .tabs button { padding-inline: 0; font-size: 0.85rem; } }
	@media (max-height: 32rem) and (orientation: landscape) { .day { min-height: 19rem; } .words { top: 3.4rem; width: 40vw; right: var(--gap); } .time { left: var(--gap); transform: none; } .dial { width: 54px; height: 54px; } .time p { font-size: 1.05rem; } }
</style>
