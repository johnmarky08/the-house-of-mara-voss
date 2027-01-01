<script>
	import { onMount } from 'svelte';
	import { PAGES, REPO_URL, SITE_NAME, FIRST_YEAR } from '#lib/site.js';
	import Sprite from './Sprite.svelte';
	// The page is built once, so the browser corrects the year later on.
	let year = $state(new Date().getFullYear());
	onMount(() => (year = new Date().getFullYear()));
</script>

<footer>
	<div class="hedge" aria-hidden="true"></div>
	<div class="in wrap">
		<div class="lamp" aria-hidden="true"><Sprite name="s-lamp-post-lit" size={0.8} /><span class="moth"></span><span class="moth two"></span></div>
		<div class="star stack">
			<h2>Open Source, Lights On</h2>
			<p>The whole game is on GitHub: the code, the rooms and the art. Look inside, learn from it, or build a house of your own.</p>
			<div class="row">
				<a class="btn" href={REPO_URL} target="_blank" rel="noopener">Star It on GitHub</a>
				<a class="btn dark" href="{REPO_URL}/issues" target="_blank" rel="noopener">Report a Problem</a>
			</div>
		</div>
		<nav aria-label="Footer">{#each PAGES as p (p.path)}<a href={p.path}>{p.name}</a>{/each}</nav>
		<p class="copy">&copy; {FIRST_YEAR}{year > FIRST_YEAR ? `–${year}` : ''} {SITE_NAME}</p>
	</div>
</footer>

<style>
	footer { position: relative; background: linear-gradient(#0a120dd9, #070b09f5), url('../art/s-hedge.webp') 50% 0 / 768px auto; margin-top: clamp(3rem, 8vw, 6rem); }
	.hedge { position: absolute; inset: -22px 0 auto; height: 24px; background: url('../art/s-hedge.webp') 50% 0 / 768px auto; filter: brightness(0.35); clip-path: polygon(0 40%, 4% 12%, 9% 45%, 15% 8%, 22% 42%, 28% 15%, 35% 48%, 42% 6%, 49% 38%, 55% 12%, 62% 46%, 69% 10%, 76% 44%, 82% 14%, 89% 40%, 95% 8%, 100% 38%, 100% 100%, 0 100%); }
	.in { display: grid; grid-template-columns: auto 1fr auto; gap: 2rem clamp(1.5rem, 5vw, 4rem); padding-block: 3.5rem 1.75rem; align-items: center; }
	.lamp { position: relative; align-self: end; margin-bottom: -2rem; }
	.lamp::before { content: ''; position: absolute; left: 50%; top: 24px; width: 340px; height: 340px; max-width: 86vw; transform: translate(-50%, -50%); background: radial-gradient(#f5d58a55, #f5d58a1a 35%, transparent 68%); animation: breathe 3.4s steps(5) infinite alternate; }
	@keyframes breathe { to { opacity: 0.65; } }
	.moth { position: absolute; left: 50%; top: 22px; width: 14px; height: 7px; background: url('../art/s-moth-0.webp') 50% / contain no-repeat; animation: circle 5s linear infinite, flap 0.18s steps(1) infinite; offset-path: ellipse(24px 20px at 0 0); offset-rotate: 0deg; }
	.moth.two { animation-duration: 7.5s, 0.22s; animation-direction: reverse; offset-path: ellipse(18px 30px at 4px 4px); }
	@keyframes circle { to { offset-distance: 100%; } }
	@keyframes flap { 50% { background-image: url('../art/s-moth-1.webp'); } }
	footer { overflow-x: clip; }
	nav { display: grid; gap: 0.1rem; }
	nav a { font: 400 1rem/1 var(--pixel); color: var(--dim); text-decoration: none; padding: 0.55rem 0; }
	nav a:hover { color: var(--lamp); }
	.copy { grid-column: 1 / -1; font-size: 1rem; color: var(--dim); border-top: 3px solid #ffffff14; padding-top: 1.1rem; }
	@media (max-width: 48rem) {
		.in { grid-template-columns: auto 1fr; gap: 1.5rem; }
		nav { grid-column: 1 / -1; display: flex; flex-wrap: wrap; column-gap: 1.3rem; }
		.lamp { margin-bottom: 0; align-self: start; }
		.lamp :global(img) { width: 36px; height: auto; }
		.star .btn { width: 100%; }
	}
</style>
