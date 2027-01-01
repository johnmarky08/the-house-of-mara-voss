<script>
	import { calm } from '#lib/motion.js';
	import { play } from '#lib/sound.svelte.js';
	import { url } from '#lib/art.js';
	/** The game's talking box. `lines` is a list of { who, text }; clicking goes on. */
	let { lines, hint = 'Click to Go On' } = $props();
	let at = $state(0);
	let shown = $state(0);
	let started = $state(false);
	const line = $derived(lines[Math.min(at, lines.length - 1)]);
	const full = $derived(shown >= line.text.length);

	$effect(() => { lines; at = 0; });
	$effect(() => {
		const text = line.text;
		if (!started) return;
		if (calm()) { shown = text.length; return; }
		shown = 0;
		const id = setInterval(() => {
			shown = Math.min(text.length, shown + 1);
			if (shown >= text.length) clearInterval(id);
		}, 24);
		return () => clearInterval(id);
	});
	const begin = (node) => {
		const io = new IntersectionObserver(([e]) => { if (e.isIntersecting) { started = true; io.disconnect(); } }, { threshold: 0.4 });
		io.observe(node);
		return () => io.disconnect();
	};
	function next() {
		if (!full) return (shown = line.text.length);
		play('click', 0.35);
		if (lines.length > 1) at = (at + 1) % lines.length;
	}
</script>

<button class="say frame" onclick={next} {@attach begin} aria-live="polite">
	{#if line.who}<span class="plate">{line.who}</span>{/if}
	<span class="in">
		<span class="text"><span class="sr">{line.text}</span><span aria-hidden="true">{#if started}{line.text.slice(0, shown)}<span class="rest">{line.text.slice(shown)}</span>{:else}{line.text}{/if}</span></span>
		<span class="hint" class:ready={full && lines.length > 1}>{hint} <img class="px" src={url('f-arrow')} alt="" width="21" height="18" /></span>
	</span>
</button>

<style>
	.say { display: block; width: 100%; text-align: center; position: relative; }
	.say > .plate { position: absolute; left: -14px; top: -64px; }
	.in { display: grid; gap: 0.35rem; margin: -18px -8px -20px; }
	.text { font-size: 1.12em; line-height: 1.35; display: grid; place-content: center; min-height: 2.7em; text-wrap: balance; }
	.rest { opacity: 0; }
	.hint { font: 400 0.95rem/1 var(--pixel); color: #c9a76b; justify-self: end; display: flex; gap: 0.7em; align-items: center; opacity: 0; }
	.hint.ready { opacity: 1; }
	.hint img { animation: nod 0.9s steps(2) infinite; }
	@keyframes nod { 50% { transform: translateY(3px); } }
	@media (scripting: none) { .hint { display: none; } }
	@media (max-width: 40rem) { .in { margin-inline: -20px; } }
</style>
