<script>
	import '../app.css';
	import { onMount } from 'svelte';
	import { onNavigate, afterNavigate } from '$app/navigation';
	import { page } from '$app/state';
	import { calm } from '#lib/motion.js';
	import { setScene, play } from '#lib/sound.svelte.js';
	import Nav from '#lib/parts/Nav.svelte';
	import Footer from '#lib/parts/Footer.svelte';
	import body from '#lib/fonts/cormorant.woff2?url';
	import pixel from '#lib/fonts/mara-pixel.woff2?url';

	let { children } = $props();

	// Which sounds each page would like, if the visitor turns them on
	const scenes = {
		'/': [['a-garden', 0.45], ['m-home', 0.5]],
		'/story': [['a-fire', 0.35], ['m-story', 0.5]],
		'/house': [['m-house', 0.55]],
		'/how-to-play': [['m-play', 0.55]],
		'/guide': [['m-guide', 0.55]],
		'/download': [['a-rain', 0.45], ['m-house', 0.35]],
		'/credits': [['m-credits', 0.6]]
	};
	$effect(() => setScene(scenes[page.route.id] ?? [['a-maze', 0.6]]));

	const wait = (ms) => new Promise((done) => setTimeout(done, ms));
	const lids = () => document.getElementById('lids');

	onMount(async () => {
		const first = document.querySelector('img[fetchpriority="high"]');
		await Promise.race([Promise.all([document.fonts.ready, first?.decode().catch(() => {})]), wait(2600)]);
		lids().classList.replace('boot', 'shut');
		requestAnimationFrame(() => requestAnimationFrame(() => lids().classList.remove('shut')));
	});
	// A blink between two pages.
	onNavigate(async (nav) => {
		if (nav.shallow || calm() || nav.from?.url.pathname === nav.to?.url.pathname) return;
		lids().classList.add('shut');
		play('page', 0.5);
		await wait(210);
	});
	afterNavigate(() => {
		if (!lids().classList.contains('boot')) setTimeout(() => lids().classList.remove('shut'), 60);
	});
</script>

<svelte:head>
	<link rel="preload" href={body} as="font" type="font/woff2" crossorigin="anonymous" />
	<link rel="preload" href={pixel} as="font" type="font/woff2" crossorigin="anonymous" />
</svelte:head>

<a class="skip" href="#main">Skip to the Page</a>
<Nav />
<main id="main">{@render children()}</main>
<Footer />

<style>
	.skip { position: fixed; left: 1rem; top: -4rem; z-index: 99; background: var(--lamp); color: #24130a; padding: 0.6rem 1rem; }
	.skip:focus { top: 0.5rem; }
	main { min-height: 70svh; overflow-x: clip; }
</style>
