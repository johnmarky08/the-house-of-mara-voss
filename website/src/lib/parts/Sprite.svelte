<script>
	import { art } from '#lib/art.js';
	/** A cut-out drawing, `size` times its own pixels. */
	let { name, alt = '', size = 2, class: cls = '', lazy = true } = $props();
	const a = $derived(art(name));
</script>

<img class="{cls} {a.px ? 'px' : ''}" src={a.src} {alt} width={Math.round(a.w * size)} height={Math.round(a.h * size)} loading={lazy ? 'lazy' : 'eager'} decoding="async" draggable="false" />
