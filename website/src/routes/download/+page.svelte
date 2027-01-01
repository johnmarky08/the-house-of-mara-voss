<script>
	import { DOWNLOAD_URL, DOWNLOAD_SIZE, GAME_VERSION, REPO_URL } from '#lib/site.js';
	import { reveal } from '#lib/motion.js';
	import { play } from '#lib/sound.svelte.js';
	import Seo from '#lib/parts/Seo.svelte';
	import Img from '#lib/parts/Img.svelte';
	import Weather from '#lib/parts/Weather.svelte';
	import Sprite from '#lib/parts/Sprite.svelte';
	let turned = $state(false);
	const go = () => { turned = true; play('unlock'); setTimeout(() => (turned = false), 2400); };
	const steps = [
		['Download the Zip', 'It comes from the game\'s GitHub page.'],
		['Unzip All of It', 'Right-click the file and choose Extract All. Don\'t play from inside the zip.'],
		['Keep the Folder Together', 'The game needs the folder beside it whose name starts with “data”.'],
		['Open TheHouseOfMaraVoss.exe', 'There is nothing to install.']
	];
	const needs = [['System', 'Windows 10 or 11, 64-bit'], ['Graphics', 'A card with DirectX 12 or Vulkan'], ['Memory', '4 GB or more'], ['Space', 'About 250 MB'], ['You will also need', 'A mouse and a keyboard'], ['Nice to have', 'Headphones, and a quiet hour']];
</script>

<Seo title="Download" description="Download The House of Mara Voss for Windows. It is free, it has no installer, and the source code is on GitHub." path="/download" image="download" />

<section class="hall">
	<Img name="mat" eager fill pos="50% 90%" />
	<Weather kind="dust" amount={1.4} />
	<div class="plaque frame">
		<div class="in stack">
			<h1>There's a Letter for You</h1>
			<p>Free, for Windows. No installer and no account.</p>
			<div class="key" class:turned aria-hidden="true"><Sprite name="i-brass-key" size={0.8} lazy={false} /></div>
			{#if DOWNLOAD_URL}
				<a class="btn" href={DOWNLOAD_URL} onclick={go}>Download{DOWNLOAD_SIZE ? ` (${DOWNLOAD_SIZE})` : ''}</a>
				<p class="small">Version {GAME_VERSION}</p>
			{:else}
				<span class="btn" role="link" aria-disabled="true">Coming Soon</span>
				<p class="small">The download isn't out yet. You can <a href={REPO_URL} target="_blank" rel="noopener">follow the project on GitHub</a> until then.</p>
			{/if}
		</div>
	</div>
</section>

<section class="band wrap two">
	<div>
		<h2 {@attach reveal}>How to Start</h2>
		<ol>{#each steps as [t, d], i (t)}<li {@attach (n) => reveal(n, i * 90)}><b class="plate">{i + 1}</b><div><h3>{t}</h3><p>{d}</p></div></li>{/each}</ol>
	</div>
	<div {@attach (n) => reveal(n, 120)}>
		<h2>Your Computer</h2>
		<dl>{#each needs as [k, v] (k)}<div><dt>{k}</dt><dd>{v}</dd></div>{/each}</dl>
	</div>
</section>

<section class="wrap notes">
	<div class="stack" {@attach reveal}>
		<h3>If Windows Shows a Blue Warning</h3>
		<p>Windows warns about games from small teams that it hasn't seen before. Choose <b>More info</b>, then <b>Run anyway</b>. Only do this if you downloaded the game from the link on this page.</p>
	</div>
	<div class="stack" {@attach (n) => reveal(n, 90)}>
		<h3>Before You Go In</h3>
		<p>This game is about grief, guilt, and losing someone in your family. There are no monsters and no jump scares. If flashing or shaking bothers you, turn on <b>Less Motion and Flashing</b> in the Settings first.</p>
	</div>
	<div class="stack" {@attach (n) => reveal(n, 180)}>
		<h3>Want to Build It Yourself?</h3>
		<p>You need the .NET version of Godot 4.8. The steps are in the <a href="{REPO_URL}#run-it" target="_blank" rel="noopener">README on GitHub</a>.</p>
	</div>
</section>

<style>
	.hall { position: relative; min-height: 100svh; display: grid; place-items: center; padding: calc(var(--bar) + 1.5rem) var(--gap) 3rem; overflow: hidden; isolation: isolate; }
	.hall::after { content: ''; position: absolute; inset: 0; z-index: -0; background: radial-gradient(#0000 30%, #0f141d99 85%), linear-gradient(#0000 75%, var(--night)); pointer-events: none; }
	.plaque { position: relative; z-index: 1; width: min(100%, 34rem); text-align: center; }
	.plaque .in { margin: -12px -14px; }
	.plaque h1 { font-size: clamp(2.1rem, 1.5rem + 2.8vw, 3.3rem); }
	.key { display: grid; place-items: center; height: 5.2rem; }
	.key :global(img) { transform-origin: 50% 50%; animation: float 2.8s steps(8) infinite alternate; }
	.key.turned :global(img) { animation: turn 1.1s steps(9) forwards; }
	@keyframes float { from { transform: translateY(5px); } to { transform: translateY(-5px); } }
	@keyframes turn { 35% { transform: translateX(26px); } 100% { transform: translateX(26px) rotateX(180deg); } }

	.two { display: grid; grid-template-columns: 1.1fr 1fr; gap: clamp(2.5rem, 6vw, 5rem); align-items: start; }
	ol { margin-top: 1.8rem; display: grid; gap: 1.5rem; }
	li { display: grid; grid-template-columns: 3.2rem minmax(0, 1fr); gap: 1rem; }
	li > b { display: grid; place-items: center; width: 3.2rem; height: 3.2rem; font-size: 1.5rem; padding: 0; }
	li > div { min-width: 0; overflow-wrap: anywhere; }
	li p { color: var(--dim); line-height: 1.35; }
	dl { margin-top: 1.8rem; border-top: 3px solid #6a3619; }
	dl div { display: grid; grid-template-columns: 11rem 1fr; gap: 1rem; padding: 0.75rem 0; border-bottom: 1px solid #ffffff1c; line-height: 1.3; }
	dt { color: var(--dim); }
	.notes { display: grid; grid-template-columns: repeat(3, 1fr); gap: 2.4rem clamp(1.5rem, 4vw, 3.2rem); padding-bottom: clamp(3rem, 7vw, 5rem); }
	.notes b { color: #f7dfae; }
	@media (max-width: 56rem) { .two, .notes { grid-template-columns: minmax(0, 1fr); } }
	@media (max-width: 30rem) { dl div { grid-template-columns: 1fr; gap: 0.1rem; } }
</style>
