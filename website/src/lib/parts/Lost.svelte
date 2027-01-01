<script>
	import Seo from './Seo.svelte';
	import Img from './Img.svelte';
	import Weather from './Weather.svelte';
	let { title = "This Room Isn't Here", text = 'You took a turn the house doesn\'t remember. Follow the light back.' } = $props();
</script>

<Seo {title} description="This page could not be found." path="/404" hidden />

<section class="scene lost">
	<div class="back"><Img name="lost" eager fill pos="22% 60%" /><Weather kind="fireflies" /></div>
	<div class="wrap"><div class="card stack">
		<h1>{title}</h1>
		<p class="lead">{text}</p>
		<div class="row"><a class="btn" href="/">Go Home</a><a class="btn dark" href="/house">Open the House</a></div>
	</div></div>
</section>

<style>
	.lost { --foot: #0f141d59; min-height: 100svh; --side: linear-gradient(270deg, #0b0f17e6, #0b0f1799 38%, #0b0f1700 62%); }
	.wrap { display: grid; justify-items: end; }
	.card { width: min(100%, 30rem); }
	@media (max-width: 48rem) { .lost { align-items: end; } .card { text-shadow: 0 2px 0 #0b0f17, 0 0 14px #0b0f17; } }
</style>
