<script>
	import { SITE_URL, SITE_NAME, TEAM, YOUTUBE_ID, DOWNLOAD_URL } from '#lib/site.js';
	import { reveal } from '#lib/motion.js';
	import { play } from '#lib/sound.svelte.js';
	import Seo from '#lib/parts/Seo.svelte';
	import Day from '#lib/parts/Day.svelte';
	import Trailer from '#lib/parts/Trailer.svelte';
	import Sprite from '#lib/parts/Sprite.svelte';
	import Img from '#lib/parts/Img.svelte';
	import Weather from '#lib/parts/Weather.svelte';
	import Say from '#lib/parts/Say.svelte';

	let again = $state(false);

	const pieces = [
		['i-brass-key', 'The Brass Key', 'Every morning started here.'],
		['i-photograph', 'The Photograph', 'Someone asleep in a chair.'],
		['i-preserved-names-jar', 'The Preserved Names', 'A jar with a name on it.'],
		['i-hallway-sentence-frame', 'The Hallway Sentence', 'Something Mum said, years later.'],
		['i-unsent-apology-letter', 'The Unsent Apology', 'One for every October.'],
		['i-last-afternoon-apple', 'The Last Afternoon', 'One bite, and then the road.']
	];

	const json = {
		'@context': 'https://schema.org', '@type': 'VideoGame', name: SITE_NAME, url: SITE_URL, image: `${SITE_URL}/og/home.jpg`,
		description: 'A story mystery game about a house that remembers things kindly, and one afternoon it will not talk about.',
		genre: ['Mystery', 'Adventure', 'Puzzle'], gamePlatform: 'PC', operatingSystem: 'Windows 10 or newer', applicationCategory: 'Game', inLanguage: 'en', playMode: 'SinglePlayer',
		offers: { '@type': 'Offer', price: '0', priceCurrency: 'USD', availability: DOWNLOAD_URL ? 'https://schema.org/InStock' : 'https://schema.org/PreOrder' },
		author: TEAM.map((t) => ({ '@type': 'Person', name: t.name, url: `https://github.com/${t.user}` })),
		...(YOUTUBE_ID ? { trailer: { '@type': 'VideoObject', name: `${SITE_NAME}, trailer`, embedUrl: `https://www.youtube-nocookie.com/embed/${YOUTUBE_ID}`, thumbnailUrl: `${SITE_URL}/og/home.jpg`, description: 'The trailer.', uploadDate: '2027-01-01' } } : {})
	};
</script>

<Seo title="The House of Mara Voss: A Story Mystery Game" description="Every night, Mara Voss dreams of the house she grew up in. Look closely, open its locks, and put one October afternoon back together. Free for Windows." path="/" {json} />

<Day>
	<h1><Sprite name="s-title-words" size={3} alt="The House of Mara Voss" lazy={false} class="logo" /></h1>
	<div class="row go"><a class="btn" href="/download">Get the Game</a><a class="btn dark" href="#trailer">Watch the Trailer</a></div>
</Day>

<section class="scene letters" aria-label="The story so far">
	<div class="back"><Img name="desk-night" fill pos="30% 60%" /><Weather kind="dust" /></div>
	<div class="wrap">
		<div class="card stack" {@attach reveal}>
			<h2>Twelve Letters, One First Line</h2>
			<p>Every October, Mara writes to her sister. She has never sent a letter, and she has never got past the first line.</p>
			<Say lines={[
				{ who: 'Mara', text: 'I should have been there at four.' },
				{ text: 'Mara Voss is thirty-four years old. She has not slept well in months.' },
				{ text: 'Every night, she dreams of the house in Eldfen where she grew up. In the dream, it is always warm.' },
				{ text: 'But something is wrong. The house is empty. It has been empty for twelve years.' },
				{ text: 'You are the part of Mara that wants to know the truth. Don\'t let the house hide it from you.' }
			]} />
		</div>
	</div>
</section>

<section class="band wrap" id="trailer" aria-label="Trailer"><div {@attach reveal}><Trailer /></div></section>

<section class="band wrap twice">
	<div class="stack" {@attach reveal}>
		<h2>Look at It Twice</h2>
		<p class="lead">The first time, Mara sees what she wants to see: two cups, still hot, and toast with one bite gone.</p>
		<p>Look again. There are no monsters in this house, and nothing jumps out. There is only what it would rather you didn't notice.</p>
		<button class="btn" aria-pressed={again} onclick={() => { again = !again; play(again ? 'denied' : 'light', 0.45); }}>{again ? 'Remember It Warm' : 'Look Again'}</button>
	</div>
	<div class="wood view" {@attach (n) => reveal(n, 120)}>
		<Img name="kitchen" sizes="(max-width: 56rem) 100vw, 44rem" alt="A warm kitchen with two steaming cups" />
		<div class="truth" class:again><Img name="truth-kitchen" fill alt="The same kitchen, cold and abandoned, with one dry cup" /></div>
		<Weather kind="dust" />
	</div>
</section>

<section class="band shelf-band">
	<div class="wrap">
		<div class="head" {@attach reveal}>
			<h2>Six Pieces of One Day</h2>
			<p class="lead">Each room is hiding one. Find them, put them in order, and decide what Mara does with them. It can end five ways.</p>
		</div>
		<ul class="shelf">
			{#each pieces as [img, name, line], i (img)}
				<li {@attach (n) => reveal(n, i * 90)}><span class="thing"><Sprite name={img} size={0.62} /></span><h3>{name}</h3><p class="small">{line}</p></li>
			{/each}
		</ul>
	</div>
</section>

<section class="band wrap inside">
	<a class="cut" href="/house" {@attach reveal} data-rv="left"><Sprite name="openhouse" size={3} alt="The house with its front taken off, showing every room" /></a>
	<div class="stack" {@attach (n) => reveal(n, 120)}>
		<h2>Every Room Has a Lock</h2>
		<p class="lead">Dad was a locksmith. He put locks on everything, for the pleasure of watching you get past them.</p>
		<p>Read a room to find a number. Listen to ten photographs in the right order. Hold a lockpick very, very still.</p>
		<div class="row"><a class="btn" href="/house">Open the House</a><a class="btn dark" href="/how-to-play">How to Play</a></div>
	</div>
</section>

<section class="scene last">
	<div class="back"><Img name="rooftop" fill pos="84% 90%" /></div>
	<div class="wrap"><div class="card stack" {@attach reveal}>
		<h2>One Window Is Still Lit</h2>
		<p class="lead">It's free, it's for Windows, and it takes an evening. Bring headphones.</p>
		<a class="btn" href="/download">Get the Game</a>
	</div></div>
</section>

<style>
	h1 { line-height: 0; }
	h1 :global(.logo) { width: min(100%, 62svh, 603px); height: auto; margin-inline: auto; filter: drop-shadow(0 6px 0 #0007); }
	.go { justify-content: center; margin-top: clamp(0.9rem, 2.4svh, 1.6rem); }
	@media (max-width: 22rem) { .go { gap: 0.5rem; } .go .btn { min-height: 2.9rem; padding-block: 0; font-size: 1.1rem; } }
	@media (max-height: 32rem) and (orientation: landscape) { .go .dark { display: none; } .go { margin-top: 0.5rem; } }

	.letters { --side: linear-gradient(270deg, #0b0f17eb, #0b0f17b3 40%, #0b0f1700 72%); }
	.letters .wrap { display: grid; justify-items: end; }
	.letters .card { max-width: 37rem; }
	.letters .card :global(.say) { margin-top: 3.2rem; }
	.last { --foot: #0f141d59; padding-bottom: 6rem; }
	.card { max-width: 32rem; }
	@media (max-width: 48rem) { .last { align-items: end; } .last .card { text-shadow: 0 2px 0 #0b0f17, 0 0 14px #0b0f17; } }

	#trailer { padding-block: 3rem; }

	.twice { display: grid; grid-template-columns: 1fr 1.35fr; gap: clamp(1.8rem, 5vw, 4rem); align-items: center; }
	.view { position: relative; overflow: hidden; }
	.truth { position: absolute; inset: 0; clip-path: circle(0 at 52% 72%); transition: clip-path 1s steps(14); }
	.truth.again { clip-path: circle(115% at 52% 72%); }
	@media (max-width: 56rem) { .twice { grid-template-columns: 1fr; } }

	.head { max-width: 42rem; margin-bottom: 2.5rem; }
	.head .lead { margin-top: 0.7rem; }
	.shelf-band { background: linear-gradient(#0000, #2a170d55 30%, #2a170d55 70%, #0000); }
	.shelf { display: grid; grid-template-columns: repeat(6, 1fr); gap: 0 1.1rem; }
	.shelf li { text-align: center; }
	.thing { display: grid; place-items: end center; height: 9.5rem; padding-bottom: 4px; border-bottom: 15px solid #5a2f17; border-image: linear-gradient(#a05a2b 0 3px, #6a3619 3px 11px, #2c150b 11px) 15 / 0 0 15px; margin-inline: -0.56rem; margin-bottom: 1rem; }
	.thing :global(img) { max-height: 8.6rem; width: auto; max-width: 84%; object-fit: contain; filter: drop-shadow(0 4px 0 #0006); transition: transform 0.3s cubic-bezier(0.3, 1.9, 0.5, 1); transform-origin: 50% 100%; }
	.shelf li:hover .thing :global(img) { transform: translateY(-9px) rotate(-4deg); }
	.shelf h3 { font-size: 1.3rem; }
	@media (max-width: 56rem) { .shelf { grid-template-columns: repeat(3, 1fr); row-gap: 1.6rem; } }
	@media (max-width: 30rem) { .shelf { grid-template-columns: repeat(2, 1fr); } .shelf h3 { font-size: 1.2rem; } }

	.inside { display: grid; grid-template-columns: 1fr 1fr; gap: clamp(1.5rem, 6vw, 5rem); align-items: center; }
	.cut { display: block; transition: filter 0.2s; }
	.cut :global(img) { width: 100%; height: auto; mask: linear-gradient(#000 78%, #0000 98%); }
	.cut:hover { filter: brightness(1.15); }
	@media (max-width: 52rem) { .inside { grid-template-columns: 1fr; } .cut { max-width: 26rem; margin-inline: auto; } }
</style>
