<script>
	import { onMount } from 'svelte';
	import { reveal } from '#lib/motion.js';
	import { play } from '#lib/sound.svelte.js';
	import Seo from '#lib/parts/Seo.svelte';
	import Img from '#lib/parts/Img.svelte';
	import Sprite from '#lib/parts/Sprite.svelte';
	import Weather from '#lib/parts/Weather.svelte';

	const house = [
		['Click', 'Look at something, use it, or move the talk on', []],
		['Space', 'Next line', ['Space', 'Enter']],
		['Ctrl', 'Hold to skip talking', ['ControlLeft', 'ControlRight']],
		['Tab', 'Hold to ring your goal', []],
		['H', 'A hint. Press again for a clearer one', ['KeyH']],
		['B', 'Mara\'s bag', ['KeyB', 'KeyI']],
		['J', 'The journal', ['KeyJ', 'KeyM']],
		['Q', 'Go back a room', ['KeyQ', 'Backspace']],
		['W', 'Hold to walk a hallway or crawl the vent', ['KeyW']],
		['A', 'Hold, and move the mouse, to pick a lock', ['KeyA']],
		['L', 'Flashlight on or off', ['KeyL']],
		['Esc', 'Pause, save and load', ['Escape']]
	];
	const maze = [
		['W', 'Walk forward', ['KeyW']], ['S', 'Walk back', ['KeyS']], ['A', 'Step left', ['KeyA']], ['D', 'Step right', ['KeyD']],
		['←', 'Turn left', ['ArrowLeft']], ['→', 'Turn right', ['ArrowRight']], ['↑', 'Look up', ['ArrowUp']], ['↓', 'Look down', ['ArrowDown']],
		['Shift', 'Run', ['ShiftLeft', 'ShiftRight']], ['C', 'Crouch', ['KeyC']], ['Caps', 'Hold to look behind you', ['CapsLock']], ['Mouse', 'Aim the flashlight', []]
	];
	let inMaze = $state(false);
	const keys = $derived(inMaze ? maze : house);
	let down = $state('');
	let board;
	let boardSeen = false;
	onMount(() => {
		const io = new IntersectionObserver(([e]) => (boardSeen = e.isIntersecting));
		io.observe(board);
		const press = (e) => {
			if (!boardSeen || e.repeat || e.altKey || e.metaKey) return;
			if (keys.some((k) => k[2].includes(e.code))) { down = e.code; play('click', 0.4); }
		};
		const lift = () => (down = '');
		addEventListener('keydown', press);
		addEventListener('keyup', lift);
		return () => { io.disconnect(); removeEventListener('keydown', press); removeEventListener('keyup', lift); };
	});

	// Memory: clicking on nothing wears it down
	let memory = $state(24);
	// Twelve places, four across and three down, each a little off its line. They break in this order.
	const cracks = [[38, 47, 0, 12], [87, 20, 1, 80], [13, 79, 2, 200], [63, 82, 0, 300], [14, 21, 1, 150], [62, 15, 2, 40], [88, 76, 0, 230], [37, 84, 1, 270], [64, 49, 2, 110], [37, 17, 0, 340], [12, 51, 1, 20], [88, 48, 2, 170]];
	const shapes = [
		'M20 20 15 17 13 11 7 8 5 2M13 11 8 13M20 20l5-3 2-6 6-3 2-6M27 11l6 3M20 20l6 3 2 6 7 2 3 5M28 29l-3 5M20 20l-2 6-6 3-1 7M12 29l-7-2',
		'M20 20l-2-7 3-5-2-6M21 8l6-3M20 20l7-1 4 4 7-1M31 23l2 7M20 20l-7 3-3 6-7 2M10 29l2 7M20 20l2 7-2 5 3 6',
		'M20 20l-6-4-1-6-6-4M14 16l-8 1-4 4M20 20l2-8 6-3 1-6M28 9l7 2M20 20l7 4 6-1 4 4M27 24l1 7 5 5M20 20l-4 6 2 6-5 6'
	];
	const broken = $derived((24 - memory) / 2);
	const state = $derived(memory > 19 ? 'Intact' : memory > 13 ? 'Strained' : memory > 6 ? 'Fractured' : memory > 0 ? 'Shattered' : 'Gone');
	function miss() {
		if (memory <= 0) return;
		memory -= 2;
		play(memory ? 'denied' : 'giggle', 0.35);
	}

	// Echo: say the words in order
	const words = ['Look', 'at', 'it', 'one', 'more', 'time'];
	const order = [3, 0, 5, 1, 4, 2];
	let heard = $state(0);
	function hear(i) {
		if (i === heard) { heard++; play('chime', 0.5, 0.9 + i * 0.1); if (heard === words.length) setTimeout(() => play('unlock'), 350); }
		else if (i > heard) play('chime', 0.25, 0.6);
	}
	let anchored = $state(false);

	// Trace: join the places in order
	const spots = [[14, 72], [38, 30], [63, 64], [87, 26]];
	let traced = $state([]);
	function trace(i) {
		if (traced.length === 4) return (traced = []);
		if (i === traced.length) { traced = [...traced, i]; play('chime', 0.45, 1 + i * 0.12); }
		else { traced = []; play('denied', 0.3); }
	}
	let freed = $state(false);
	// Where each moth keeps to, and where it goes: in pixels of the jar, from the middle of its mouth
	const moths = [[-15, 42, -62, -34, 2.3], [12, 38, 34, -46, 1.9], [-4, 54, -26, -58, 2.7], [17, 56, 78, -28, 2.1], [-18, 60, 6, -70, 2.5]];
</script>

<Seo title="How to Play" description="Controls for the house and the maze, how Mara's memory works, and her four powers: Echo, Anchor, Trace and Release. Try each one right on the page." path="/how-to-play" image="how-to-play" />

<section class="scene top">
	<div class="back"><Img name="tools" eager fill pos="60% 60%" /><Weather kind="dust" /></div>
	<div class="wrap"><div class="stack words">
		<h1>How to Play</h1>
		<p class="lead">You need a mouse, a keyboard, and some patience. Look at everything. Then look at it again.</p>
		<div class="row"><a class="btn" href="#keys">See the Keys</a><a class="btn dark" href="#powers">Try the Powers</a></div>
	</div></div>
</section>

<section class="wrap band keys" id="keys" bind:this={board}>
	<div class="bar">
		<h2>Keys</h2>
		<div class="tabs" role="group" aria-label="Where you are">
			<button class:on={!inMaze} aria-pressed={!inMaze} onclick={() => { inMaze = false; play('click'); }}>In the House</button>
			<button class:on={inMaze} aria-pressed={inMaze} onclick={() => { inMaze = true; play('click'); }}>In the Maze</button>
		</div>
	</div>
	{#key inMaze}
		<ul>
			{#each keys as [cap, what, codes], i (cap)}
				<li style:--i={i} class:down={codes.includes(down)}><kbd>{cap}</kbd><span>{what}</span></li>
			{/each}
		</ul>
	{/key}
	<p class="small try">These are live. Press one.</p>
</section>

<section class="band wrap memory">
	<div class="stack" {@attach reveal}>
		<h2>Don't Wear It Out</h2>
		<p>This is Mara's memory of a place, and it isn't strong. Clicking on nothing wears it down. So does asking the same thing again when she has no more to say.</p>
		<p>If it runs out, it isn't over. You gather up the pieces and go back a little way. Finish a room, and some of her memory comes back.</p>
		<div class="meter" role="meter" aria-label="Memory" aria-valuemin="0" aria-valuemax="24" aria-valuenow={memory}><span>Memory: {state}</span><i><b style:width="{(memory / 24) * 100}%"></b></i></div>
	</div>
	<div class="fragile" class:gone={memory <= 0} {@attach (n) => reveal(n, 120)}>
		<button class="glass look" onclick={miss} aria-label="An empty wall. Clicking it costs memory." style:--hurt={1 - memory / 24}>
			<Img name="sitting-room" fill sizes="(max-width: 56rem) 100vw, 36rem" />
			{#each cracks.slice(0, broken) as [x, y, s, a], i (i)}<svg class="crack" style:left="{x}%" style:top="{y}%" style:--a="{a}deg" viewBox="0 0 40 40" aria-hidden="true"><path d={shapes[s]} /><path d={shapes[s]} /></svg>{/each}
		</button>
		{#if memory <= 0}<div class="again"><button class="btn" onclick={() => { memory = 24; play('unlock'); }}>Gather the Pieces</button></div>{/if}
	</div>
</section>

<section class="band wrap" id="powers">
	<div class="intro stack" {@attach reveal}>
		<h2>Four Ways of Remembering</h2>
		<p class="lead">Mara learns them one at a time. The game tells you when you need one. Try them here.</p>
	</div>
	<div class="powers">
		<article {@attach reveal}>
			<header><kbd>E</kbd><h3>Echo</h3></header>
			<div class="toy echo" class:won={heard === 6}>
				{#each order as i (i)}<button onclick={() => hear(i)} onpointerenter={(e) => e.pointerType === 'mouse' && hear(i)} class:on={i < heard}>{words[i]}</button>{/each}
				<p aria-live="polite">{heard ? words.slice(0, heard).join(' ') + (heard === 6 ? '.' : '…') : 'Six words, out of order.'}</p>
			</div>
			<p>Hear things in the right order.</p>
			{#if heard === 6}<button class="redo" onclick={() => (heard = 0)}>Again</button>{/if}
		</article>
		<article {@attach (n) => reveal(n, 100)}>
			<header><kbd>G</kbd><h3>Anchor</h3></header>
			<div class="toy anchor" class:still={anchored}>
				<div class="a"><Img name="mara-room" fill sizes="20rem" pos="42% 60%" /></div><div class="b"><Img name="mara-room-dark" fill sizes="20rem" pos="42% 60%" /></div>
				<button onclick={() => { anchored = !anchored; play(anchored ? 'light' : 'click'); }}>{anchored ? 'Let Go' : 'Hold the Lamp'}</button>
			</div>
			<p>Find the one true thing, and everything else holds still.</p>
		</article>
		<article {@attach reveal}>
			<header><kbd>T</kbd><h3>Trace</h3></header>
			<div class="toy trace">
				<Img name="bedroom" fill sizes="20rem" />
				<svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true"><polyline points={traced.map((i) => spots[i].join(',')).join(' ')} fill="none" stroke="#ffd98c" stroke-width="3" vector-effect="non-scaling-stroke" /></svg>
				{#each spots as [x, y], i (i)}<button style:left="{x}%" style:top="{y}%" class:on={traced.includes(i)} onclick={() => trace(i)} aria-label="Place {i + 1}">{i + 1}</button>{/each}
			</div>
			<p>Follow what happened, one place after another.</p>
		</article>
		<article {@attach (n) => reveal(n, 100)}>
			<header><kbd>R</kbd><h3>Release</h3></header>
			<div class="toy release" class:free={freed}>
				<button onclick={() => { freed = !freed; play(freed ? 'door' : 'click', 0.5); }} aria-label={freed ? 'Close the jar' : 'Open the jar'}>
					<!-- back of the glass, the moths, then the front of the glass over them -->
					<span class="behind"></span>
					{#each moths as [x, y, out, up, t], i (i)}<span class="moth" style="--x:{x};--y:{y};--out:{out};--up:{up};--t:{t}s;--w:{i * 0.16}s"><i></i></span>{/each}
					<Sprite name="s-jar-body" size={1.5} class="front" /><Sprite name="s-jar-lid" size={1.5} class="lid" />
				</button>
			</div>
			<p>Say the true thing, and let it go.</p>
		</article>
	</div>
</section>

<section class="band slim end stack">
	<h2>Stuck?</h2>
	<p>Press H in the game. If that isn't enough, the Player Guide has every answer and a map of the maze.</p>
	<div class="row"><a class="btn" href="/guide">Open the Player Guide</a><a class="btn dark" href="/download">Download the Game</a></div>
</section>

<style>
	kbd { display: inline-grid; place-items: center; min-width: 3.1rem; height: 3rem; padding: 0 0.7rem 3px; font: 400 1.15rem/1 var(--pixel); color: #2a1a10; background: #e9d9b6; box-shadow: inset 0 -6px 0 #b79b6c, inset 3px 3px 0 #fff6dc, 0 0 0 3px #120c0c; }
	.top { min-height: min(44rem, 88svh); --side: linear-gradient(90deg, #0b0f17f5 12%, #0b0f17c9 38%, #0b0f1700 66%); }
	.words { max-width: 30rem; }
	.words .lead { color: var(--cream); }

	.bar { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 1rem; margin-bottom: 1.8rem; }
	.tabs { display: flex; border: 3px solid #6a3619; }
	.tabs button { font: 400 1.05rem/1 var(--pixel); padding: 0.85rem 1rem; color: var(--dim); }
	.tabs .on { background: #6a3619; color: #fff0c9; }
	.keys ul { display: grid; grid-template-columns: repeat(3, 1fr); gap: 0.9rem 2rem; }
	.keys li { display: grid; grid-template-columns: 5.4rem 1fr; align-items: center; gap: 0.9rem; line-height: 1.25; }
	.keys kbd { justify-self: end; }
	.down kbd { transform: translateY(4px); box-shadow: inset 0 -2px 0 #b79b6c, inset 3px 3px 0 #fff6dc, 0 0 0 3px #120c0c, 0 0 24px 4px #ffd98c88; background: #ffe9b0; }
	.down span { color: var(--lamp); }
	@media (prefers-reduced-motion: no-preference) { .keys li { animation: pop 0.3s steps(4) calc(var(--i) * 28ms) backwards; } }
	@keyframes pop { from { opacity: 0; transform: translateY(10px); } }
	.try { margin-top: 1.5rem; }
	@media (hover: none) { .try { display: none; } }
	@media (max-width: 60rem) { .keys ul { grid-template-columns: repeat(2, 1fr); } }
	@media (max-width: 38rem) { .keys ul { grid-template-columns: 1fr; gap: 0.75rem; } .keys li { grid-template-columns: 5rem 1fr; } .tabs { width: 100%; } .tabs button { flex: 1; padding-inline: 0.4rem; } }

	.memory { display: grid; grid-template-columns: 1fr 1.15fr; gap: clamp(1.8rem, 5vw, 4rem); align-items: center; }
	.meter span { font: 400 1.05rem/1 var(--pixel); color: var(--dim); }
	.meter i { display: block; height: 15px; margin-top: 0.55rem; background: #241a16; box-shadow: 0 0 0 3px #120c0c, 0 0 0 6px #6a3619; }
	.meter b { display: block; height: 100%; background: linear-gradient(#f3d38d 50%, #cf9f4e 50%); transition: width 0.25s steps(4); }
	.meter { padding: 0.5rem 6px 0; }
	.fragile { position: relative; border: 9px solid; border-color: #8a4a22 #5d2f16 #4a240f #7a4020; box-shadow: 0 0 0 3px var(--ink); }
	.glass { display: block; position: relative; width: 100%; aspect-ratio: 16 / 10; overflow: hidden; filter: saturate(calc(1 - var(--hurt))) brightness(calc(1 - var(--hurt) * 0.5)); transition: filter 0.3s; }
	.crack { position: absolute; width: 25%; rotate: var(--a); translate: -50% -50%; overflow: visible; pointer-events: none; animation: crack 0.28s cubic-bezier(0.2, 2.2, 0.4, 1); }
	.crack path { fill: none; stroke: #f4f7ff; stroke-width: 1.1; shape-rendering: crispEdges; }
	.crack path:first-child { stroke: #0b0f17; stroke-width: 2.6; opacity: 0.55; }
	@keyframes crack { from { scale: 0; filter: brightness(3); } }
	.gone .glass { animation: fall 0.6s steps(6) forwards; }
	@keyframes fall { to { opacity: 0.15; } }
	.again { position: absolute; inset: 0; display: grid; place-items: center; }
	@media (max-width: 56rem) { .memory { grid-template-columns: 1fr; } }

	.intro { max-width: 40rem; margin-bottom: 2.6rem; }
	.powers { display: grid; grid-template-columns: repeat(2, 1fr); gap: 3rem clamp(1.5rem, 5vw, 4rem); }
	.powers header { display: flex; align-items: center; gap: 1rem; margin-bottom: 1rem; }
	.powers h3 { font-size: 2rem; }
	.toy { position: relative; aspect-ratio: 16 / 9; background: #0a0d14; overflow: hidden; margin-bottom: 0.8rem; box-shadow: 0 0 0 3px #120c0c, 0 0 0 6px #6a3619; }
	.echo { display: grid; grid-template-columns: repeat(3, 1fr); gap: 3%; padding: 5%; grid-template-rows: 1fr 1fr auto; }
	.echo button { border: 6px solid #6a3619; background: #2b3329; color: #e9dfc2; font-weight: 700; font-size: clamp(1rem, 2.4vw, 1.4rem); line-height: 1; transition: background 0.15s; }
	.echo button:hover { background: #3d4839; }
	.echo .on { border-color: var(--brass); background: #6b5426; color: #fff3cf; }
	.echo p { grid-column: 1 / -1; text-align: center; line-height: 1.2; min-height: 1.2em; }
	.won p { color: var(--lamp); }
	.redo { color: var(--lamp); text-decoration: underline; padding: 0.4rem 0; }
	.a, .b { position: absolute; inset: 0; }
	.a { animation: slide 2.3s steps(9) infinite alternate; }
	.b { opacity: 0.5; animation: slide 1.7s steps(7) infinite alternate-reverse; }
	@keyframes slide { from { transform: translate(-4%, 1.5%) scale(1.1); } to { transform: translate(4%, -1.5%) scale(1.1); } }
	.still .a, .still .b { animation: none; transition: opacity 0.3s; }
	.still .b { opacity: 0; }
	.anchor button, .release button { position: absolute; }
	.anchor button { left: 50%; bottom: 8%; transform: translateX(-50%); white-space: nowrap; font: 400 1.05rem/1 var(--pixel); padding: 0.9rem 1.1rem; background: #120c0ce6; border: 3px solid var(--lamp); color: #fff0c9; }
	.trace svg { position: absolute; inset: 0; width: 100%; height: 100%; }
	.trace polyline { filter: drop-shadow(0 0 4px #ffcf70); }
	.trace button { position: absolute; width: 46px; height: 46px; margin: -23px; font: 400 1.1rem/1 var(--pixel); color: #fff3cf; background: #120c0ccc; border: 3px solid #ffd98c88; }
	.trace .on { background: var(--lamp); color: #24130a; border-color: #fff0c9; }
	.release { background: radial-gradient(#2a3a55, #0a0d14 70%); }
	/* --u is one pixel of the jar */
	.release { --u: min(0.30vw, 1.5px); }
	@media (max-width: 48rem) { .release { --u: min(0.34vw, 1.5px); } }
	.release button { left: 50%; bottom: 5%; width: calc(var(--u) * 72); height: calc(var(--u) * 110); margin-left: calc(var(--u) * -36); }
	.release button :global(img) { position: absolute; max-width: none; height: auto; }
	.release button :global(.front) { inset: 0; width: 100%; }
	.release button :global(.lid) { left: calc(var(--u) * 2); top: calc(var(--u) * -6); width: calc(var(--u) * 68); transition: transform 0.45s steps(7); transform-origin: 90% 90%; filter: brightness(1.35); }
	.free button :global(.lid) { transform: translate(calc(var(--u) * 46), calc(var(--u) * 96)) rotate(74deg); }
	.behind { position: absolute; inset: 18% 4% 2%; background: linear-gradient(90deg, #6fb39a33, #0b151b99 35%, #0b151bb3 70%, #3f7a6944); clip-path: polygon(14% 0, 86% 0, 100% 14%, 100% 88%, 84% 100%, 16% 100%, 0 88%, 0 14%); }
	.moth { position: absolute; left: 50%; top: 0; transform: translate(calc(var(--x) * var(--u)), calc(var(--y) * var(--u))); }
	.moth i { display: block; width: calc(var(--u) * 14); height: calc(var(--u) * 7); margin: calc(var(--u) * -3.5) 0 0 calc(var(--u) * -7); background: url('#lib/art/s-moth-0.webp') 50% / contain no-repeat; image-rendering: pixelated; animation: flap 0.22s steps(1) infinite, hover var(--t) steps(12) infinite alternate; filter: brightness(0.82) saturate(0.7) hue-rotate(28deg); transition: filter 0.3s 0.5s; }
	.free .moth { animation: leave 2s var(--w) cubic-bezier(0.45, 0, 0.5, 1) forwards; }
	.free .moth i { filter: none; }
	/* they bump about inside, and only leave through the neck */
	@keyframes hover { 0% { translate: calc(var(--u) * -5) calc(var(--u) * 3); } 30% { translate: calc(var(--u) * 4) calc(var(--u) * -5); } 65% { translate: calc(var(--u) * -3) calc(var(--u) * -3); } 100% { translate: calc(var(--u) * 5) calc(var(--u) * 5); } }
	@keyframes leave { 30% { transform: translate(calc(var(--x) * var(--u) * 0.2), calc(var(--u) * 20)); opacity: 1; } 45% { transform: translate(0, calc(var(--u) * -6)); opacity: 1; } 85% { opacity: 1; } 100% { transform: translate(calc(var(--out) * var(--u)), calc(var(--up) * var(--u))); opacity: 0; } }
	@keyframes flap { 50% { background-image: url('#lib/art/s-moth-1.webp'); } }
	@media (max-width: 48rem) { .powers { grid-template-columns: 1fr; } }
	.end { text-align: center; }
	.end .row { justify-content: center; padding-top: 0.6rem; }
</style>
