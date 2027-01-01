<script>
	import { reveal } from '#lib/motion.js';
	import { play } from '#lib/sound.svelte.js';
	import Seo from '#lib/parts/Seo.svelte';
	import Img from '#lib/parts/Img.svelte';
	import Weather from '#lib/parts/Weather.svelte';

	const file = '/player-guide.pdf';
	const safe = [['Starting the Game', 5], ['Saving and Loading', 6], ['Controls in the House', 8], ['Memory: Your Health Bar', 9], ['The Four Powers', 11], ['Every Item and Its Use', 13], ['Controls in the Maze', 35]];
	const answers = [['Room 1: The Kitchen', 15], ['Room 2: The Sitting Room', 17], ['Room 3: Ida\'s Room', 19], ['Room 4: The Hallway', 20], ['Room 5: Mara\'s Room', 24], ['How to Pick a Lock', 27], ['The Broken Bridge', 33], ['Map of the Maze', 34], ['The Last Room', 42], ['I Am Stuck!', 45]];
	const spoilers = [['All Five Endings', 47], ['What Really Happened', 54], ['Who Everyone Is', 55]];
	let open = $state(false);
</script>

<Seo title="Player Guide" description="The free 58-page Player Guide: a full walkthrough, every puzzle answer, a map of the hedge maze and all five endings. Read it online or download the PDF." path="/guide" image="guide" />

<section class="scene table">
	<div class="back"><Img name="map" eager fill pos="50% 60%" /><Weather kind="dust" /></div>
	<div class="wrap desk">
	<div class="book" class:open>
		<button onclick={() => { open = !open; play('page'); }} aria-label={open ? 'Close the guide' : 'Open the guide'} aria-expanded={open}>
			<span class="page p3"><Img name="g-controls" eager sizes="20rem" /></span>
			<span class="page p2"><Img name="g-items" eager sizes="20rem" /></span>
			<span class="page p1"><Img name="g-screen" eager sizes="20rem" /></span>
			<span class="page front"><Img name="g-cover" eager sizes="20rem" /></span>
		</button>
	</div>
	<div class="stack words">
		<h1>The Player Guide</h1>
		<p class="lead">Fifty-eight pages, made to look like the game. Every room, every answer, a map of the maze, and all five endings.</p>
		<p class="mind"><b>Mind the Spoilers.</b> The room pages give away the puzzles. The endings and the full story come after a warning page, near the back.</p>
		<div class="row">
			<a class="btn" href={file} target="_blank" rel="noopener">Read It Online</a>
			<a class="btn dark" href={file} download="The House of Mara Voss - Player Guide.pdf">Download the PDF (8 MB)</a>
		</div>
	</div>
	</div>
</section>

<section class="band wrap">
	<h2 {@attach reveal}>Jump to a Page</h2>
	<div class="shelves">
		{#each [['No Spoilers', 'Safe to read before you play.', safe, 'safe'], ['Puzzle Answers', 'Open one only when you need it.', answers, 'ans'], ['The Whole Truth', 'For when you have finished.', spoilers, 'end']] as [name, note, list, kind], i (name)}
			<div class={kind} {@attach (n) => reveal(n, i * 110)}>
				<h3>{name}</h3>
				<p class="small">{note}</p>
				<ul>{#each list as [t, p] (p)}<li><a href="{file}#page={p}" target="_blank" rel="noopener"><span>{t}</span><b>{p}</b></a></li>{/each}</ul>
			</div>
		{/each}
	</div>
</section>

<style>
	.desk { display: grid; grid-template-columns: minmax(0, 0.9fr) 1.1fr; gap: clamp(2rem, 7vw, 6rem); align-items: center; }
	.table { --side: linear-gradient(270deg, #0b0f17f7 18%, #0b0f17d1 46%, #0b0f1733 82%); }
	.book { perspective: 1400px; justify-self: center; width: min(76%, 21rem); }
	.book button { position: relative; display: block; width: 100%; transform-style: preserve-3d; transform: rotateY(-17deg) rotateX(5deg); transition: transform 0.6s; }
	.book button:hover { transform: rotateY(-9deg) rotateX(3deg); }
	.page { display: block; box-shadow: 0 0 0 3px #120c0c, 14px 18px 0 #0005; transition: transform 0.7s cubic-bezier(0.4, 0, 0.2, 1); transform-origin: 0 50%; }
	.p1, .p2, .p3 { position: absolute; inset: 0; }
	.p3 { transform: translateZ(-16px) translateX(9px); } .p2 { transform: translateZ(-10px) translateX(6px); } .p1 { transform: translateZ(-5px) translateX(3px); }
	.front { position: relative; transform-origin: 0 50%; }
	.open button { transform: rotateY(-4deg); }
	.open .front { transform: translateX(-46%) rotate(-9deg); }
	.open .p1 { transform: translateX(-16%) rotate(-3deg); }
	.open .p2 { transform: translateX(14%) rotate(3.5deg); }
	.open .p3 { transform: translateX(42%) rotate(10deg); }
	.mind { padding: 0.9rem 1.15rem; background: #3b1620; box-shadow: inset 6px 0 0 var(--boots); }
	.mind b { color: #ffb9a8; }
	.words .row { padding-top: 0.5rem; }
	@media (max-width: 54rem) { .table .back { filter: brightness(0.5); } .desk { grid-template-columns: 1fr; } .book { width: min(56vw, 16rem); margin-block: 1rem; } .desk .btn { width: 100%; } }

	.shelves { display: grid; grid-template-columns: repeat(3, 1fr); gap: 2.4rem clamp(1.5rem, 4vw, 3.2rem); margin-top: 2.2rem; align-items: start; }
	.shelves ul { margin-top: 0.9rem; border-top: 3px solid #6a3619; }
	.shelves a { display: flex; justify-content: space-between; gap: 1rem; align-items: center; color: var(--cream); text-decoration: none; padding: 0.6rem 0.2rem; border-bottom: 1px solid #ffffff1c; line-height: 1.2; transition: padding 0.15s steps(3); }
	.shelves a:hover { color: var(--lamp); padding-left: 0.7rem; }
	.shelves b { font: 400 1rem/1 var(--pixel); color: var(--coat); }
	.end h3 { color: #ffb9a8; } .end ul { border-color: #7d2733; } .end b { color: #ff8f86; }
	.safe h3 { color: #b6dba0; } .safe ul { border-color: #4f7a46; } .safe b { color: #a5d08d; }
	@media (max-width: 54rem) { .shelves { grid-template-columns: 1fr; } }
</style>
