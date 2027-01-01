<script>
	import { page } from '$app/state';
	import { PAGES } from '#lib/site.js';
	import { sound, toggleSound, play } from '#lib/sound.svelte.js';
	import Sprite from './Sprite.svelte';

	let open = $state(false);
	let solid = $state(false);
	let burger = $state();
	const here = $derived(page.url.pathname.replace(/\/$/, '') || '/');
	$effect(() => { here; open = false; });
	$effect(() => { document.documentElement.style.overflow = open ? 'hidden' : ''; });
	const keys = (e) => {
		if (open && e.key === 'Escape') { open = false; burger.focus(); }
	};
</script>

<svelte:window onscroll={() => (solid = scrollY > 24)} onkeydown={keys} />

<header class:solid={solid || open} class:bare={here === '/' && !solid && !open}>
	<a class="home" href="/" aria-label="The House of Mara Voss, home"><Sprite name="s-title-words" size={0.72} lazy={false} /></a>
	<nav id="menu" class:open aria-label="Main">
		{#each PAGES as p, i (p.path)}
			<a href={p.path} style:--i={i} aria-current={here === p.path ? 'page' : undefined} onmouseenter={() => play('hover', 0.35)} onclick={() => { open = false; play('click', 0.4); }}><i aria-hidden="true">{'\ue000'}</i>{p.name}</a>
		{/each}
	</nav>
	<button class="sound" class:on={sound.on} aria-pressed={sound.on} onclick={toggleSound} title={sound.on ? 'Turn the Sound Off' : 'Turn the Sound On'}>
		<span class="sr">Sound</span>
		<svg viewBox="0 0 16 16" width="32" height="32" shape-rendering="crispEdges" aria-hidden="true">
			<path fill="currentColor" d="M2 6h2V5h1V4h1V3h1v10H6v-1H5v-1H4v-1H2z" />
			{#if sound.on}<path fill="currentColor" d="M9 6h1v4H9zM11 4h1v1h1v6h-1v1h-1v-1h1V5h-1z" />
			{:else}<path fill="currentColor" d="M9 6h1v1h1v1h1V7h1V6h1v1h-1v1h-1v1h1v1h1v1h-1v-1h-1V9h-1v1h-1v1H9v-1h1V9h1V8h-1V7H9z" />{/if}
		</svg>
	</button>
	<button class="burger" class:open bind:this={burger} aria-label={open ? 'Close' : 'Menu'} aria-expanded={open} aria-controls="menu" onclick={() => { open = !open; play(open ? 'page' : 'click', 0.4); }}><span>Menu</span><span>Close</span></button>
</header>

<style>
	header { position: fixed; inset: 0 0 auto; z-index: 60; height: var(--bar); display: flex; align-items: center; gap: 0.5rem; padding-inline: max(var(--gap), env(safe-area-inset-left)) max(var(--gap), env(safe-area-inset-right)); transition: background 0.25s; text-shadow: 2px 0 0 #0b0f17, -2px 0 0 #0b0f17, 0 -2px 0 #0b0f17, 0 2px 0 #0b0f17, 0 4px 0 #0b0f17; }
	header::before { content: ''; position: absolute; inset: 0 0 -1.5rem; z-index: -1; background: linear-gradient(#0b0f17cc, #0b0f1700); pointer-events: none; }
	header.solid { background: #0b0f17f2; box-shadow: 0 3px 0 #05070b, 0 6px 0 #6a361966; }
	header.solid::before { display: none; }
	.home { flex: none; margin-right: auto; transition: opacity 0.25s; }
	.home :global(img) { width: auto; height: 42px; }
	.bare .home:not(:focus-visible) { opacity: 0; }
	nav { display: flex; }
	nav a { font: 400 1.05rem/1 var(--pixel); color: var(--cream); text-decoration: none; padding: 0.9rem 0.65rem; position: relative; white-space: nowrap; }
	nav i { font-style: normal; color: var(--lamp); position: absolute; left: 50%; bottom: -0.05rem; font-size: 0.8rem; transform: translate(-50%, 6px); opacity: 0; transition: opacity 0.15s, transform 0.15s steps(3); }
	nav a:hover, nav a[aria-current] { color: var(--lamp); }
	nav a:hover i, nav a[aria-current] i { opacity: 1; transform: translate(-50%, 0); }
	button { font: 400 1.05rem/1 var(--pixel); color: var(--cream); min-width: 44px; height: 44px; display: grid; place-items: center; }
	button:hover { color: var(--lamp); }
	.sound.on { color: var(--lamp); filter: drop-shadow(0 0 7px #e8be68aa); }
	.burger { display: none; padding-inline: 0.5rem; overflow: hidden; }
	.burger span { grid-area: 1 / 1; transition: transform 0.26s steps(6), opacity 0.26s steps(6); }
	.burger span:last-child, .burger.open span:first-child { opacity: 0; transform: translateY(28px); }
	.burger.open span:first-child { transform: translateY(-28px); }
	.burger.open span:last-child { opacity: 1; transform: none; }

	/* On a phone it becomes the game's main menu. */
	@media (max-width: 64rem) {
		.burger { display: grid; }
		.burger, .sound, .home { z-index: 2; }
		nav { position: fixed; inset: 0; flex-direction: column; justify-content: safe center; gap: 0.15rem; overflow-y: auto; overscroll-behavior: contain; padding: calc(var(--bar) + 0.5rem) clamp(1.5rem, 12vw, 6rem) 1.5rem; visibility: hidden; clip-path: inset(0 0 100%); transition: clip-path 0.3s 0.16s steps(12), visibility 0s 0.46s; background: linear-gradient(90deg, #0b0f17 20%, #0b0f17d9 75%, #0b0f17b3), url('../art/t-night.webp') 40% 100% / cover #0b0f17; }
		nav.open { visibility: visible; clip-path: inset(0); transition: clip-path 0.36s steps(14), visibility 0s; }
		/* The night comes down like a blind, with a walnut bar along its edge. */
		nav::before { content: ''; position: fixed; z-index: 1; inset: -15px 0 auto; height: 15px; background: linear-gradient(#120c0c 0 3px, #a05a2b 3px 6px, #6a3619 6px 12px, #120c0c 12px); transition: transform 0.3s 0.16s steps(12); pointer-events: none; }
		nav.open::before { transform: translateY(calc(100vh + 15px)); transition: transform 0.36s steps(14); }
		nav a { font-size: clamp(1.35rem, 5.6vmin, 1.9rem); padding: clamp(0.45rem, 1.6vh, 0.9rem) 0 clamp(0.45rem, 1.6vh, 0.9rem) 2.6rem; opacity: 0; transform: translateX(-42px); transition: opacity 0.14s steps(3), transform 0.14s steps(4), color 0.15s; transition-delay: calc((6 - var(--i)) * 18ms), calc((6 - var(--i)) * 18ms), 0s; }
		/* The names step in one after another, and leave in the other order. */
		.open a { opacity: 1; transform: none; transition: opacity 0.2s steps(4), transform 0.3s cubic-bezier(0.2, 1.5, 0.4, 1), color 0.15s; transition-delay: calc(0.12s + var(--i) * 50ms), calc(0.12s + var(--i) * 50ms), 0s; }
		nav i { left: 0; bottom: auto; top: 50%; font-size: 0.85em; transform: translate(-8px, -50%); }
		nav a:hover i, nav a[aria-current] i { transform: translate(0, -50%); }
	}
	@media (prefers-reduced-motion: reduce) { nav, nav a, nav::before { transition-delay: 0s !important; } }
	@media (max-width: 22rem) { .home :global(img) { height: 34px; } }
</style>
