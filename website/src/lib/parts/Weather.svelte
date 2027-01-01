<script>
	import { calm, animate } from '#lib/motion.js';
	import { url } from '#lib/art.js';
	import { weather } from '#lib/weather.js';
	/** A light, low-resolution layer over a picture: 'rain', 'dust', 'leaves', 'embers' or 'fireflies'. */
	let { kind = 'dust', amount = 1, scale = 4 } = $props();
	function run(canvas) {
		if (calm()) return;
		const ctx = canvas.getContext('2d');
		const sky = weather([0, 1, 2].map((i) => url(`s-leaf-${i}`)));
		let w = 0, h = 0;
		const size = () => {
			w = canvas.width = Math.ceil(canvas.clientWidth / scale);
			h = canvas.height = Math.ceil(canvas.clientHeight / scale);
			sky.set(kind, w, h, amount);
		};
		const ro = new ResizeObserver(size);
		ro.observe(canvas);
		const stop = animate(canvas, 24, (dt, t) => { ctx.clearRect(0, 0, w, h); sky.draw(ctx, dt, t); });
		return () => { stop(); ro.disconnect(); };
	}
</script>

<canvas class="px" {@attach run} aria-hidden="true"></canvas>

<style>
	canvas { position: absolute; inset: 0; width: 100%; height: 100%; pointer-events: none; }
</style>
