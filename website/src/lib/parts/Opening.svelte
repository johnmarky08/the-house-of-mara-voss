<script>
	import { url, art } from '#lib/art.js';
	import { play } from '#lib/sound.svelte.js';
	/** A book that opens and pulls the reader in. `turn` runs behind it, `done` at the end. */
	let { turn, done } = $props();
	const words = art('s-title-words');
	const pages = [0, 1, 2, 3];
	const leaves = Array.from({ length: 16 }, (_, i) => ({ x: Math.cos(i * 2.4) * (24 + (i % 5) * 9), y: -18 - ((i * 37) % 50), r: (i * 97) % 540 - 270, d: 620 + ((i * 53) % 420), k: i % 3 }));
	let over = false;
	const end = () => { if (over) return; over = true; turn(); done(); };
	function run() {
		const at = [[420, () => play('door', 0.35)], ...pages.map((i) => [820 + i * 150, () => play('page', 0.45, 0.9 + i * 0.07)]), [1650, () => over || turn()], [2350, () => over || (over = true, done())]].map(([ms, f]) => setTimeout(f, ms));
		return () => at.forEach(clearTimeout);
	}
</script>

<button class="open" {@attach run} onclick={end} aria-label="Skip the opening book">
	<span class="stage">
		<span class="book">
			<span class="back"></span>
			<span class="block paper right"></span>
			{#each pages as i (i)}<span class="leaf" style:--i={i}><span class="paper right"></span><span class="paper left"></span></span>{/each}
			<span class="leaf cover"><span class="front"><img class="px" src={words.src} alt="" width={words.w} height={words.h} /><i></i></span><span class="inside"></span></span>
		</span>
		{#each leaves as l, i (i)}<img class="bit px" src={url(`s-leaf-${l.k}`)} alt="" style="--x:{l.x}vmin;--y:{l.y}vmin;--r:{l.r}deg;--d:{l.d}ms" />{/each}
	</span>
</button>

<style>
	.open { position: fixed; inset: 0; z-index: 80; overflow: hidden; touch-action: none; background: radial-gradient(#33202a, #0b0f17 70%); animation: dark 0.35s steps(6) both, leave 0.55s 1.8s steps(10) forwards; }
	@keyframes dark { from { opacity: 0; } }
	@keyframes leave { to { opacity: 0; } }
	.stage { --w: min(42vw, 21rem, 52svh); position: absolute; inset: 0; display: grid; place-items: center; perspective: 1500px; animation: closer 0.9s 1.45s cubic-bezier(0.6, 0, 0.9, 0.5) forwards; }
	@keyframes closer { to { transform: scale(4.5); } }
	/* Shut, the book is half as wide, so it slides over as it opens. */
	.book { position: relative; width: calc(var(--w) * 2); height: calc(var(--w) * 1.34); transform-style: preserve-3d; animation: rise 0.45s cubic-bezier(0.2, 1.3, 0.4, 1) both, across 0.65s 0.5s cubic-bezier(0.5, 0, 0.2, 1) forwards; }
	@keyframes rise { from { transform: translate(-25%, 70vh) rotate(-14deg); } to { transform: translate(-25%, 0) rotate(-2deg); } }
	@keyframes across { from { transform: translate(-25%, 0) rotate(-2deg); } to { transform: none; } }
	.book span { position: absolute; inset: 0; }
	.back { left: 50% !important; inset: -9px -9px -9px 50% !important; background: #5b1837; box-shadow: 0 0 0 3px #120c0c, 0 24px 60px #000a; }
	.leaf, .block { left: 50% !important; }
	.leaf { transform-origin: 0 50%; transform-style: preserve-3d; transform: translateZ(calc((5 - var(--i)) * 1px)); animation: flip 0.6s calc(0.78s + var(--i) * 0.15s) cubic-bezier(0.45, 0, 0.3, 1) forwards; }
	@keyframes flip { to { transform: rotateY(-180deg) translateZ(calc((5 - var(--i)) * 1px)); } }
	.cover { --i: -2; animation-duration: 0.75s; animation-delay: 0.48s; }
	.leaf > span { backface-visibility: hidden; }
	.left, .inside { transform: rotateY(180deg); }
	/* lines of writing, in the same big pixels as everything else */
	.paper { background: linear-gradient(90deg, #a58a5d55, #0000 12%), repeating-linear-gradient(90deg, #0000 0 27px, #efe3c6 27px 33px, #0000 33px 78px, #efe3c6 78px 84px), repeating-linear-gradient(#8b7558 0 3px, #efe3c6 3px 15px) 50% 50% / 76% 76% no-repeat, #efe3c6; box-shadow: inset 0 0 0 3px #cdb98e; }
	.left { background: linear-gradient(270deg, #a58a5d55, #0000 12%), repeating-linear-gradient(90deg, #0000 0 39px, #efe3c6 39px 45px, #0000 45px 66px, #efe3c6 66px 72px), repeating-linear-gradient(#8b7558 0 3px, #efe3c6 3px 15px) 50% 50% / 76% 76% no-repeat, #efe3c6; }
	.cover > span { inset: -9px -9px -9px 0; background: #5b1837; box-shadow: 0 0 0 3px #120c0c, inset 9px 0 0 #3d0f25, inset 0 3px 0 #83305a; }
	.cover > .inside { background: #6a3619; box-shadow: 0 0 0 3px #120c0c; }
	.front { display: grid; align-content: center; justify-items: center; gap: 12%; }
	.front::after { content: ''; position: absolute; inset: 15px 15px 15px 24px; border: 3px solid var(--brass); }
	.front img { width: 74%; height: auto; margin-left: 9px; }
	/* one lit window */
	.front i { width: 33px; height: 39px; margin-left: 9px; background: linear-gradient(#3d0f25 0 0) 50% / 3px 100% no-repeat, linear-gradient(#3d0f25 0 0) 50% / 100% 3px no-repeat, #ffd98c; box-shadow: 0 0 0 3px #3d0f25, 0 0 0 6px var(--brass), 0 0 34px 6px #ffc86a88; }
	.bit { position: absolute; left: 50%; top: 50%; width: 27px; height: auto; opacity: 0; animation: blow 1.25s var(--d) cubic-bezier(0.15, 0.7, 0.4, 1) forwards; }
	@keyframes blow { 0% { opacity: 0; transform: translate(-50%, 0); } 12% { opacity: 1; } 100% { opacity: 1; transform: translate(calc(-50% + var(--x)), var(--y)) rotate(var(--r)); } }
</style>
