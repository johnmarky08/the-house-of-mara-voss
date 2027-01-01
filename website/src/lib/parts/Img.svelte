<script>
	import { art } from '#lib/art.js';
	/** A scene. It starts as a few big pixels and sharpens when the file arrives. */
	let { name, alt = '', eager = false, sizes = '100vw', fill = false, pos = '50% 50%', class: cls = '' } = $props();
	const a = $derived(art(name));
	let ready = $state(false);
	const watch = (img) => {
		if (img.complete) ready = true;
		else img.addEventListener('load', () => (ready = true), { once: true });
	};
</script>

<span class="pic {cls}" class:fill class:ready style:--ph={a.ph ? `url(${a.ph})` : null} style:aspect-ratio={fill ? null : `${a.w} / ${a.h}`}>
	<img src={a.src} srcset={a.small ? `${a.small} ${a.w / 2}w, ${a.src} ${a.w}w` : undefined} sizes={a.small ? sizes : undefined} width={a.w} height={a.h} {alt} class:px={a.px} loading={eager ? 'eager' : 'lazy'} fetchpriority={eager ? 'high' : undefined} decoding="async" style:object-position={pos} {@attach watch} />
</span>

<style>
	.pic { display: block; position: relative; overflow: hidden; width: 100%; }
	.pic::before { content: ''; position: absolute; inset: 0; background: var(--ph, none) 50% 50% / cover; image-rendering: pixelated; }
	.fill { position: absolute; inset: 0; height: 100%; }
	img { position: relative; width: 100%; height: 100%; object-fit: cover; }
	@media (scripting: enabled) and (prefers-reduced-motion: no-preference) {
		.pic:not(.ready)::before { animation: wait 1.1s steps(4) infinite alternate; }
		.pic:not(.ready) img { opacity: 0; }
		.ready img { animation: arrive 0.5s steps(1) both; }
	}
	@keyframes wait { to { filter: brightness(1.35); } }
	/* each mask lets a few more pixels through */
	@keyframes arrive {
		0% { mask: url('../art/mask-1.png'); }
		33% { mask: url('../art/mask-2.png'); }
		66% { mask: url('../art/mask-3.png'); }
		100% { mask: none; }
	}
</style>
