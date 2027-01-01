<script>
	import { reveal } from '#lib/motion.js';
	import { play } from '#lib/sound.svelte.js';
	import Seo from '#lib/parts/Seo.svelte';
	import Img from '#lib/parts/Img.svelte';
	import Say from '#lib/parts/Say.svelte';
	import Weather from '#lib/parts/Weather.svelte';
	import Sprite from '#lib/parts/Sprite.svelte';
	import plan from '#lib/rooms.json';
	import { url } from '#lib/art.js';

	// The words are the game's own.
	const things = [
		{ name: 'Drawing', x: 156, y: 204, w: 124, h: 108, looks: [['A big number 8, a house and a sun. Whoever drew it had just learned how to write numbers.'], ['“The 8 is still there.”'], ['“This is a real drawing. It has been on my wall for twelve years.”']] },
		{ name: 'Note', x: 144, y: 392, w: 104, h: 112, looks: [['“It\'s my own handwriting. I wrote it to remind myself.”'], ['Was the second line always there? You are not sure.'], ['“The real note only said ‘Back by 3.’”', '“I added ‘Don\'t forget Ida’ later. After it was too late.”']] },
		{ name: 'Clock', x: 512, y: 80, w: 128, h: 138, looks: [['“7:42. In here, it\'s always 7:42.”', 'Ida, with her mouth full of toast: “Fetch me at four! Don\'t be boring about it!”'], ['“7:42. That\'s when I left the house that day. I had plenty of time.”']] },
		{ name: 'Calendar', x: 518, y: 262, w: 122, h: 190, looks: [['October 14th has a red circle around it. Nothing is written next to it.', '“I circled it so I wouldn\'t forget. And then I forgot.”'], ['“October 14th. That was the day.”']] },
		{ name: 'Window', x: 866, y: 222, w: 430, h: 330, looks: [['“The garden is quiet.”', '“The swing is moving a little. It\'s as if someone just got off it.”'], ['“Something is wrong. The light doesn\'t match the time on the clock.”'], ['“The swing isn\'t there any more. Someone took it down.”', '“Nobody looks after the garden now.”']] },
		{ name: 'Toast', x: 800, y: 528, w: 130, h: 84, looks: [['“The butter is still melting. Someone took a small bite.”', '“She was here just a moment ago.”'], ['There is no bite in the toast. Nobody has eaten here.'], ['“It doesn\'t matter. It\'s only toast.”']] },
		{ name: 'Right Cup', x: 900, y: 462, w: 104, h: 96, looks: [['Someone\'s cup. Wasn\'t it full a moment ago?'], ['Just an empty cup.', 'It was never hot. Nobody has used it for years.'], ['The table is only set for one person. It has been like that for a long time.']] }
	];
	let seen = $state(things.map(() => 0));
	let said = $state([{ text: 'This is the first room of the game. Look at anything you like. Then look at it again.' }]);
	const first = $derived(seen.filter((n) => n > 0).length);
	const all = $derived(seen.every((n, i) => n >= things[i].looks.length));

	function look(i) {
		const t = things[i];
		const n = Math.min(seen[i], t.looks.length - 1);
		said = t.looks[n].map((text) => ({ text }));
		if (seen[i] < t.looks.length) seen[i]++;
		play('page', 0.45, 1 + n * 0.08);
		if (all) setTimeout(() => (said = [{ text: 'You have seen all of it, even the parts the house was hiding. There are six more rooms.' }]), 4200);
	}

	const rooms = [
		['bedroom', 'The Bedroom', 'You wake up here. You should be too tall for this bed.', 'dust'],
		['ida-room', 'Ida\'s Room', 'Seven jars on the window sill, and every one has a name.', 'dust'],
		['hallway', 'The Hallway', 'The photographs say something, if you hear them in the right order.', 'dust'],
		['mara-room', 'Mara\'s Room', 'Everything in here keeps moving. One thing doesn\'t.', 'dust'],
		['kitchen', 'The Kitchen', 'Two cups, still warm. It is 7:42. It is always 7:42.', 'dust'],
		['last-room', 'The Last Room', 'Six empty frames and one door.', 'dust'],
		['sitting-room', 'The Sitting Room', 'Two chairs by the fire. Somebody always took the green one.', 'dust'],
		['vent', 'The Vent', 'The way down, when you can\'t remember where the door is.', 'dust'],
		['basement', 'The Basement', 'Where the family kept what it couldn\'t look at.', 'dust']
	];
	const outside = [
		['garden', 'The Garden', 'Apples, a swing, a gate, and a road.', 'leaves'],
		['maze', 'The Hedge Maze', 'Hedges don\'t have echoes. So what was that?', 'fireflies'],
		['apartment', 'The Apartment', 'This one is real.', 'dust']
	];
	let room = $state.raw(rooms[4]);
	const visit = (r) => { if (room === r) return; room = r; play(r[0] === 'vent' ? 'click' : 'door', 0.35); };
	const walls = url('openhouse');
	// Where a room is in the big picture, and the same piece of the picture, lit
	const spot = ([id]) => { const r = plan[id]; return `left:${r.x}%;top:${r.y}%;width:${r.w}%;height:${r.h}%;background:url(${walls}) ${(r.x / (100 - r.w)) * 100}% ${(r.y / (100 - r.h)) * 100}% / ${10000 / r.w}% ${10000 / r.h}%`; };
</script>

<Seo title="The House" description="Look around the kitchen like you would in the game, then light up its rooms one by one: Ida's room, the hallway, the basement, the hedge maze and more." path="/house" image="house" />

<section class="open">
	<div class="wrap inside">
		<div class="side">
			<h1>Light the Rooms</h1>
			<div class="wood view">{#key room}<div class="swap"><Img name={room[0]} eager sizes="(max-width: 60rem) 100vw, 38rem" alt={room[1]} /><Weather kind={room[3]} /></div>{/key}</div>
			<div class="label" aria-live="polite"><span class="plate">{room[1]}</span><p>{room[2]}</p></div>
			<div class="out"><span class="small">Outside:</span>{#each outside as r (r[0])}<button class:on={room === r} aria-pressed={room === r} onclick={() => visit(r)} aria-label={r[1]}><span class="the">The </span>{r[1].slice(4)}</button>{/each}</div>
		</div>
		<div class="house">
			<Sprite name="openhouse" size={3} lazy={false} alt="The house with its front taken off" />
			{#each rooms as r (r[0])}<button class="look" class:on={room === r} aria-pressed={room === r} aria-label={r[1]} style={spot(r)} onclick={() => visit(r)}></button>{/each}
		</div>
	</div>
</section>

<section class="band wrap">
	<div class="top" {@attach reveal}>
		<h2>Now Look Closer</h2>
		<p class="count" aria-live="polite"><b>{first}/7</b> Things Looked At</p>
	</div>
	<div class="table" class:all>
		<Img name="kitchen" fill sizes="(max-width: 72rem) 100vw, 72rem" alt="A sunny kitchen with a green refrigerator, a clock, a calendar, and a table set for two" />
		{#each [[619, 430], [900, 412]] as [x, y] (x)}<span class="steam" style:--x={x / 11.52} style:--y={y / 6.48} aria-hidden="true"></span>{/each}
		<Weather kind="dust" />
		{#each things as t, i (t.name)}
			<button class="look spot" class:done={seen[i] >= t.looks.length} style:--x={t.x / 11.52} style:--y={t.y / 6.48} style:--w={t.w / 11.52} style:--h={t.h / 6.48} onclick={() => look(i)}>
				<span>{t.name}{seen[i] && seen[i] < t.looks.length ? ' (Look Again)' : ''}</span>
			</button>
		{/each}
	</div>
	<div class="talk slim"><Say lines={said} hint="Click" /></div>
</section>

<style>
	.open { padding-top: calc(var(--bar) + clamp(1.2rem, 3vw, 2.4rem)); background: linear-gradient(#1b2740, #2a2b41 45%, #2b1f1a 78%, var(--night)); }
	.inside { display: grid; grid-template-columns: 1.25fr 1fr; gap: clamp(1.5rem, 4vw, 3.5rem); align-items: center; }
	.side h1 { margin-bottom: 1.3rem; }
	.view { overflow: hidden; background: #000; }
	.swap { position: relative; animation: light 0.5s steps(5); }
	@keyframes light { from { filter: brightness(0.05); } 40% { filter: brightness(0.9); } 55% { filter: brightness(0.25); } }
	.label { text-align: center; margin-top: -8px; position: relative; }
	.label .plate { font-size: 1.15rem; }
	.label p { margin-top: 0.5rem; line-height: 1.3; min-height: 2.6em; }
	.out { display: flex; align-items: center; gap: 0.5rem; justify-content: center; margin-top: 0.7rem; }
	.out button { font: 400 1rem/1 var(--pixel); padding: 0 0.9rem; min-height: 2.75rem; white-space: nowrap; border: 3px solid #6a3619; background: #120c0cb3; color: var(--dim); }
	.the { white-space: pre; }
	/* One row on a phone, too: smaller, and without the "The" */
	@media (max-width: 34rem) { .out { gap: 0.3rem; } .out button { padding: 0 0.5rem; font-size: 0.9rem; } .the { display: none; } }
	@media (max-width: 24.5rem) { .out { gap: 0.25rem; } .out button { padding: 0 0.3rem; font-size: 0.85rem; } }
	@media (max-width: 21.5rem) { .out .small { display: none; } }
	@media (max-width: 18.5rem) { .out button { padding: 0 0.1rem; } }
	.out button:hover, .out .on { border-color: var(--lamp); color: #fff0c9; }
	.house { position: relative; justify-self: center; width: 100%; max-width: min(36rem, 92svh * 320 / 372); }
	.house :global(img) { width: 100%; height: auto; filter: brightness(0.62) saturate(0.75); }
	.house button { position: absolute; image-rendering: pixelated; opacity: 0; transition: opacity 0.25s steps(3); }
	.house button:hover, .house button:focus-visible { opacity: 0.8; }
	.house .on { opacity: 1; box-shadow: 0 0 0 3px var(--lamp), 0 0 34px 4px #ffc86a66; z-index: 1; }
	@media (max-width: 60rem) { .inside { grid-template-columns: minmax(0, 1fr); gap: 1.2rem; } .side { width: min(100%, 38rem); margin-inline: auto; } .side h1 { text-align: center; margin-bottom: 0.9rem; } .house { max-width: 30rem; } }

	.top { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: 0.4rem 1.5rem; margin-bottom: 1rem; }
	.count { font: 400 1.05rem/1 var(--pixel); color: var(--dim); }
	.count b { color: var(--lamp); font-weight: 400; }
	.table { position: relative; aspect-ratio: 16 / 9; overflow: hidden; border: 9px solid; border-color: #8a4a22 #5d2f16 #4a240f #7a4020; box-shadow: 0 0 0 3px var(--ink), inset 0 0 0 3px var(--ink); }
	.spot { position: absolute; left: calc((var(--x) - var(--w) / 2) * 1%); top: calc((var(--y) - var(--h) / 2) * 1%); width: calc(var(--w) * 1%); height: calc(var(--h) * 1%); border: 3px solid transparent; transition: border-color 0.12s; }
	.spot span { position: absolute; left: 50%; bottom: calc(100% + 5px); transform: translateX(-50%); font-size: 1.1rem; line-height: 1; padding: 0.35em 0.7em; background: #0e0b0ce6; border: 1px solid #c7a87573; color: #f5ead0; white-space: nowrap; opacity: 0; pointer-events: none; }
	.spot:nth-of-type(3) span, .spot:nth-of-type(5) span { bottom: auto; top: 6px; }
	.spot:hover, .spot:focus-visible { border-color: #ffd98ce0; outline: none; }
	.spot:hover span, .spot:focus-visible span { opacity: 1; }
	.spot.done { opacity: 0.55; }
	/* On a touch screen, a small light shows what can be touched. */
	@media (hover: none) { .spot::before { content: ''; position: absolute; inset: -11px; } .spot::after { content: ''; position: absolute; left: 50%; top: 50%; width: 9px; height: 9px; margin: -4px; background: #ffe6a8; box-shadow: 0 0 0 3px #120c0c88, 0 0 12px 4px #ffe6a877; animation: wink 1.6s steps(3) infinite alternate; } .spot.done::after { display: none; } }
	@keyframes wink { to { opacity: 0.35; } }
	.steam { position: absolute; left: calc(var(--x) * 1%); top: calc(var(--y) * 1%); width: 4.2%; aspect-ratio: 1 / 2; transform: translate(-50%, -88%); background: url('#lib/art/s-steam-0.webp') 50% / contain no-repeat; image-rendering: pixelated; opacity: 0.55; animation: curl 1.2s steps(1) infinite; }
	@keyframes curl { 33% { background-image: url('#lib/art/s-steam-1.webp'); } 66% { background-image: url('#lib/art/s-steam-2.webp'); } }
	.all .steam { display: none; }
	.talk { margin-top: 1.1rem; }
</style>
