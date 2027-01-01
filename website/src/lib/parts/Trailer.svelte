<script>
	import { YOUTUBE_ID } from '#lib/site.js';
	import { play, hush } from '#lib/sound.svelte.js';
	import Img from './Img.svelte';
	import Weather from './Weather.svelte';
	// YouTube is only contacted after the visitor presses play.
	let playing = $state(false);
	const youtube = 'https://www.youtube-nocookie.com';

	// The player reports what it is doing, if it is asked to. This needs no script from YouTube.
	const PLAYING = 1, LOADING = 3;
	function listen(frame) {
		let started = false;
		const ask = () => frame.contentWindow?.postMessage('{"event":"listening","id":"trailer","channel":"widget"}', youtube);
		const hear = (e) => {
			if (e.origin !== youtube || e.source !== frame.contentWindow) return;
			let state;
			try { state = JSON.parse(e.data).info?.playerState; } catch { return; }
			if (typeof state !== 'number') return;
			if (state === PLAYING) started = true;
			if (state === PLAYING || state === LOADING) hush(true);
			else if (started) hush(false);
		};
		addEventListener('message', hear);
		frame.addEventListener('load', ask);
		// Some phones wait for a second tap before they play. Don't stay silent for that.
		const waited = setTimeout(() => started || hush(false), 8000);
		hush(true);
		return () => { removeEventListener('message', hear); clearTimeout(waited); hush(false); };
	}
</script>

<div class="frame set">
	<div class="in screen">
		{#if playing}
			<iframe {@attach listen} src="{youtube}/embed/{YOUTUBE_ID}?autoplay=1&rel=0&enablejsapi=1" title="The House of Mara Voss, trailer" allow="autoplay; encrypted-media; fullscreen; picture-in-picture" allowfullscreen referrerpolicy="strict-origin-when-cross-origin"></iframe>
		{:else}
			<Img name="lost" fill />
			<Weather kind="fireflies" />
			<div class="over">
				{#if YOUTUBE_ID}<button class="btn" onclick={() => { playing = true; play('unlock'); }}>Play the Trailer</button>
				{:else}<p class="soon">Trailer Coming Soon</p>{/if}
			</div>
		{/if}
	</div>
</div>

<style>
	.screen { position: relative; aspect-ratio: 16 / 9; overflow: hidden; background: #000; }
	iframe { position: absolute; inset: 0; width: 100%; height: 100%; border: 0; }
	.over { position: absolute; inset: 0; display: grid; place-items: center; background: radial-gradient(#0000 30%, #000a); }
	.soon { font: 400 clamp(1.1rem, 3.4vw, 1.9rem)/1.2 var(--pixel); color: #fff0c9; background: #120c0cd9; padding: 0.9em 1.3em; border: 3px solid var(--brass); text-align: center; }
	@media (max-width: 40rem) { .set { --u: 1.714px; border-width: 24px; border-image-width: 24px; } .set .in { margin: -9px; } }
</style>
