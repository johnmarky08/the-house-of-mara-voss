<script>
	import { onMount, tick } from 'svelte';
	import { SITE_NAME, SITE_URL, TEAM } from '#lib/site.js';
	import { chapters, otherEndings, minutes } from '#lib/novel/read.js';
	import { reveal, calm } from '#lib/motion.js';
	import { play } from '#lib/sound.svelte.js';
	import Seo from '#lib/parts/Seo.svelte';
	import Opening from '#lib/parts/Opening.svelte';
	import Img from '#lib/parts/Img.svelte';
	import Weather from '#lib/parts/Weather.svelte';

	let open = $state(false);
	let opening = $state(false);
	let goal;
	let progress = $state(0);
	let here = $state(-1);
	let size = $state(1);
	let bookmark = $state(null);
	let ending = $state(null);
	let heads = [];

	const keep = (k, v) => { try { localStorage.setItem(k, v); } catch { /* private mode */ } };
	const kept = (k) => { try { return localStorage.getItem(k); } catch { return null; } };

	onMount(() => {
		size = Math.min(1.35, Math.max(0.9, Number(kept('mara-size')) || 1));
		const mark = chapters.findIndex((c) => c.id === kept('mara-chapter'));
		if (mark > 0) bookmark = mark;
		const id = location.hash.slice(1);
		if (chapters.some((c) => c.id === id)) begin(id);
		let frame = 0;
		const look = () => {
			frame = 0;
			if (!open) return;
			const book = document.getElementById('book').getBoundingClientRect();
			progress = Math.min(1, Math.max(0, (innerHeight * 0.4 - book.top) / book.height));
			let now = -1;
			heads.forEach((h, i) => { if (h && h.closest('article').getBoundingClientRect().top < innerHeight * 0.4) now = i; });
			if (now !== here) {
				here = now;
				if (now >= 0) keep('mara-chapter', chapters[now].id);
			}
		};
		const onscroll = () => (frame ||= requestAnimationFrame(look));
		addEventListener('scroll', onscroll, { passive: true });
		return () => { removeEventListener('scroll', onscroll); cancelAnimationFrame(frame); };
	});

	/** From a button the book opens first; from a link the page is simply there. */
	function read(id) {
		if (calm()) { play('page'); return begin(id); }
		goal = id;
		opening = true;
	}
	async function begin(id) {
		open = true;
		await tick();
		document.getElementById(id ?? 'book').scrollIntoView({ behavior: 'instant' });
	}
	function resize(by) {
		size = Math.min(1.35, Math.max(0.9, +(size + by).toFixed(2)));
		keep('mara-size', size);
	}
	async function choose(e) {
		ending = ending === e.id ? null : e.id;
		play(ending ? 'door' : 'click', 0.5);
		if (!ending) return;
		await tick();
		document.getElementById('ending')?.scrollIntoView({ block: 'start' });
	}
	const chosen = $derived(otherEndings.find((e) => e.id === ending));
	const json = { '@context': 'https://schema.org', '@type': 'ShortStory', name: SITE_NAME, url: `${SITE_URL}/story`, inLanguage: 'en', genre: 'Mystery', image: `${SITE_URL}/og/story.jpg`, author: TEAM.map((t) => ({ '@type': 'Person', name: t.name })), isPartOf: { '@type': 'VideoGame', name: SITE_NAME, url: SITE_URL } };
</script>

<Seo title="The Full Story" description="The whole story of Mara and Ida, told as a short novel, with all five endings. Full of spoilers: play the game first if you can." path="/story" image="story" type="article" {json} />

{#snippet text(blocks)}
	{#each blocks as b, i (i)}
		{#if b.kind === 'pause'}<hr />
		{:else if b.kind === 'letter'}<blockquote><p>{#each b.parts as x, j (j)}{x.em ?? x.t}{/each}</p></blockquote>
		{:else}<p>{#each b.parts as x, j (j)}{#if x.em}<em>{x.em}</em>{:else}{x.t}{/if}{/each}</p>{/if}
	{/each}
{/snippet}

{#if opening}<Opening turn={() => begin(goal)} done={() => (opening = false)} />{/if}

<section class="cover" class:read={open}>
	<Img name="orchard" eager fill pos="50% 72%" />
	<Weather kind="leaves" />
	<div class="warn frame">
		<div class="in stack">
			<span class="plate">Spoiler Warning</span>
			<h1>This Is the Whole Story</h1>
			<p>Everything is here: what happened to Ida, what the house is hiding, and all five endings. If you haven't played yet, it is better to find out with Mara.</p>
			<div class="row">
				<button class="btn" onclick={() => read()}>Read It Anyway</button>
				<a class="btn dark" href="/download">Play First</a>
			</div>
			{#if bookmark}<button class="resume" onclick={() => read(chapters[bookmark].id)}>Go on from “{chapters[bookmark].title}”</button>{/if}
			<p class="small">A short novel in {chapters.length} chapters. About {minutes} minutes.</p>
		</div>
	</div>
</section>

<div class="book" class:shut={!open} id="book" style:--size={size}>
	<div class="bar" style:--p={progress}>
		<span class="now">{here >= 0 ? chapters[here].title : 'The House of Mara Voss'}</span>
		<span class="tools"><button onclick={() => resize(-0.1)} aria-label="Smaller text">A-</button><button onclick={() => resize(0.1)} aria-label="Larger text">A+</button></span>
	</div>

	<nav class="slim list" aria-label="Chapters">
		<h2>The House of Mara Voss</h2>
		<ol>
			{#each chapters as c, i (c.id)}<li><a href="#{c.id}"><b>{i + 1}</b><span>{c.title}</span></a></li>{/each}
		</ol>
	</nav>

	{#each chapters as c, i (c.id)}
		<article id={c.id}>
			<header class="wrap" {@attach reveal}>
				<figure>
					<Img name={c.art} sizes="(max-width: 72rem) 100vw, 72rem" fill />
					<Weather kind={c.weather} amount={0.8} />
				</figure>
				<div class="head">
					<span class="plate">{i + 1}</span>
					<h2 bind:this={heads[i]}>{c.title}</h2>
					<p class="small">{c.caption}</p>
				</div>
			</header>
			<div class="slim prose">{@render text(c.body)}</div>
		</article>
	{/each}

	<section class="wrap doors" id="what-if">
		<div class="intro stack" {@attach reveal}>
			<h2>What If</h2>
			<p class="lead">That is the ending where Mara wakes up. There are four other ways the night could have gone. Each one begins in the last room. Choose a door.</p>
		</div>
		<ul>
			{#each otherEndings as e, i (e.id)}
				<li {@attach (n) => reveal(n, i * 100)}>
					<button class:open={ending === e.id} aria-expanded={ending === e.id} aria-controls="ending" onclick={() => choose(e)}>
						<span class="door"><span class="behind"><Img name={e.art} fill sizes="18rem" /></span><span class="leaf"><i></i></span></span>
						<strong>{e.title}</strong><span class="small">{e.caption}</span>
					</button>
				</li>
			{/each}
		</ul>
	</section>

	<div id="ending" aria-live="polite">
		{#if chosen}
			{#key chosen.id}
				<article class="alt">
					<header class="wrap">
						<figure><Img name={chosen.art} fill /><Weather kind={chosen.weather} /></figure>
						<div class="head"><h2>{chosen.title}</h2><p class="small">{chosen.caption}</p></div>
					</header>
					<div class="slim prose">{@render text(chosen.body)}</div>
					<p class="slim back"><a href="#what-if">Choose another door</a></p>
				</article>
			{/key}
		{/if}
	</div>

	<section class="slim fin stack">
		<p class="lead">In the game, which of these happens is up to you.</p>
		<a class="btn" href="/download">Download the Game</a>
	</section>
</div>

<style>
	.cover { position: relative; min-height: 100svh; display: grid; place-items: center; padding: calc(var(--bar) + 2.5rem) var(--gap) 3rem; overflow: hidden; isolation: isolate; }
	.cover::after { content: ''; position: absolute; inset: 0; z-index: 0; background: linear-gradient(#0f141d66, #0f141d33 50%, var(--foot, var(--night))); pointer-events: none; }
	.cover:not(.read) { --foot: #0f141d59; }
	.warn { position: relative; z-index: 1; width: min(100%, 41rem); text-align: center; }
	.warn .in { margin: -12px -10px -14px; }
	.warn .plate { margin-top: -3.7rem; }
	.warn h1 { font-size: clamp(2rem, 1.4rem + 2.6vw, 3.1rem); }
	.warn .row { justify-content: center; padding-top: 0.3rem; }
	.resume { color: var(--lamp); text-decoration: underline; text-underline-offset: 0.2em; padding: 0.5rem; }
	@media (scripting: enabled) { .shut { display: none; } }

	.bar { position: sticky; top: var(--bar); z-index: 20; display: flex; align-items: center; gap: 1rem; padding: 0.1rem var(--gap); background: #0b0f17f2; font: 400 1rem/1 var(--pixel); color: var(--dim); }
	.bar::after { content: ''; position: absolute; left: 0; right: 0; bottom: -3px; height: 3px; background: var(--lamp); transform: scaleX(var(--p)); transform-origin: 0 50%; }
	.now { flex: 1; min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
	.tools { display: flex; }
	.tools button { min-width: 44px; height: 40px; font: 400 1.05rem/1 var(--pixel); }
	.tools button:hover { color: var(--lamp); }
	@media (scripting: none) { .bar { display: none; } }

	.list { padding-block: clamp(3rem, 8vw, 5.5rem) 1rem; }
	.list ol { columns: 2; column-gap: 2.5rem; margin-top: 1.8rem; }
	.list li { break-inside: avoid; }
	.list a { display: grid; grid-template-columns: 2.1rem 1fr; align-items: baseline; text-decoration: none; color: var(--cream); padding: 0.4rem 0; line-height: 1.25; }
	.list a:hover { color: var(--lamp); }
	.list b { font: 400 1rem/1 var(--pixel); color: var(--coat); }
	@media (max-width: 38rem) { .list ol { columns: 1; } }

	article { padding-top: clamp(4rem, 10vw, 7.5rem); scroll-margin-top: 1.5rem; }
	header { position: relative; }
	figure { position: relative; width: min(100%, 64rem); aspect-ratio: 9 / 5; margin-inline: auto; overflow: hidden; mask: linear-gradient(#000 88%, #0000), linear-gradient(90deg, #0000, #000 8% 92%, #0000); mask-composite: intersect; }
	.head { position: relative; margin-top: clamp(-1.4rem, -2vw, -0.6rem); text-align: center; text-shadow: 0 2px 0 var(--night), 0 0 22px var(--night), 0 0 40px var(--night); }
	.head .plate { min-width: 3.4rem; font-size: 1.25rem; margin-bottom: 0.7rem; text-shadow: none; }
	.head h2 { font-size: clamp(2.3rem, 1.5rem + 4vw, 4.2rem); }
	.head .small { margin-top: 0.6rem; }

	.prose { font-size: calc(var(--size) * clamp(1.28rem, 1.18rem + 0.35vw, 1.5rem)); line-height: 1.58; font-weight: 500; padding-top: 2.2rem; color: #f0e5cf; }
	.prose :global(p + p) { text-indent: 1.5em; }
	.prose :global(em) { font-style: normal; color: #f3cf85; }
	.prose > :global(p:first-child::first-letter) { font-size: 4.1em; line-height: 0.72; float: left; padding: 0.1em 0.09em 0 0; color: var(--lamp); font-weight: 700; }
	hr { border: 0; height: 9px; margin: 2.4rem auto; width: 69px; background: conic-gradient(from 45deg, var(--brass) 25%, #0000 0 50%, var(--brass) 0 75%, #0000 0) 0 0 / 30px 9px; opacity: 0.8; }
	blockquote { margin: 1.5rem 0; padding: 1.1rem 1.4rem; background: #efe3c6; color: #2d2017; font-size: 1.04em; box-shadow: 6px 6px 0 #0006; transform: rotate(-0.5deg); }
	blockquote + :global(p) { text-indent: 0; }

	.doors { padding-top: clamp(5rem, 12vw, 9rem); }
	.intro { max-width: 40rem; margin: 0 auto 2.6rem; text-align: center; }
	.doors ul { display: grid; grid-template-columns: repeat(4, 1fr); gap: 1.6rem clamp(1rem, 2.6vw, 2rem); }
	.doors button { display: grid; gap: 0.35rem; width: 100%; text-align: center; justify-items: center; align-content: start; }
	.doors strong { font-size: 1.15em; color: #f7dfae; line-height: 1.15; margin-top: 0.6rem; }
	.door { position: relative; display: block; width: 100%; max-width: 15rem; aspect-ratio: 10 / 17; border: 9px solid; border-color: #6a3619 #3b1d0e #2c150b #5a2f17; border-bottom-width: 4px; perspective: 700px; background: #000; }
	.behind { position: absolute; inset: 0; overflow: hidden; }
	.leaf { position: absolute; inset: 0; transform-origin: 0 50%; transition: transform 0.7s cubic-bezier(0.5, 0, 0.2, 1); background:
		linear-gradient(#0000 7%, #00000055 7% 7.8%, #0000 7.8% 45%, #ffffff14 45% 45.8%, #0000 0) 50% / 66% 100% no-repeat,
		linear-gradient(#0000 52%, #00000055 52% 52.8%, #0000 52.8% 92%, #ffffff14 92% 92.8%, #0000 0) 50% / 66% 100% no-repeat,
		repeating-linear-gradient(90deg, #5d3018 0 9px, #552b15 9px 15px, #62341b 15px 24px); }
	.leaf i { position: absolute; right: 9%; top: 48%; width: 13px; height: 13px; background: var(--brass); box-shadow: inset -4px -4px 0 #684a1e, inset 3px 3px 0 var(--lamp); }
	.doors button:hover .leaf { transform: rotateY(-24deg); }
	.doors button.open .leaf { transform: rotateY(-78deg); }
	@media (max-width: 52rem) { .doors ul { grid-template-columns: repeat(2, 1fr); } .door { max-width: 11rem; aspect-ratio: 10 / 15; } }

	.alt { animation: in 0.6s steps(6); }
	@keyframes in { from { opacity: 0; } }
	.back { padding-top: 1.6rem; }
	.fin { text-align: center; padding-block: clamp(4rem, 9vw, 7rem) clamp(4rem, 9vw, 7rem); }
</style>
