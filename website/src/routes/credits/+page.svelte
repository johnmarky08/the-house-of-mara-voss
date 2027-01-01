<script>
	import { TEAM, REPO_URL, SITE_NAME, SITE_URL } from '#lib/site.js';
	import { reveal } from '#lib/motion.js';
	import { url } from '#lib/art.js';
	import Seo from '#lib/parts/Seo.svelte';
	import Img from '#lib/parts/Img.svelte';

	const tools = [
		['Claude', 'by Anthropic', 'Programming, writing and design, for the game and this website', 'https://www.anthropic.com/claude'],
		['Arena AI', '', 'Artwork for the game', 'https://arena.ai'],
		['ElevenLabs', '', 'Voice lines in the trailer', 'https://elevenlabs.io'],
		['FLUX.2', 'by Black Forest Labs', 'Scenes and backgrounds', 'https://bfl.ai'],
		['PixelLab', '', 'Pixel art details and repairs', 'https://www.pixellab.ai'],
		['OpenAI', '', 'Artwork for the game', 'https://openai.com']
	];
	const json = { '@context': 'https://schema.org', '@type': 'AboutPage', name: `Credits | ${SITE_NAME}`, url: `${SITE_URL}/credits`, mainEntity: { '@type': 'Organization', name: SITE_NAME, url: SITE_URL, member: TEAM.map((t) => ({ '@type': 'Person', name: t.name, url: `https://github.com/${t.user}` })) } };
</script>

<Seo title="Credits" description="The House of Mara Voss was made by John Marky Natividad, Joshua Bartolome, Nico Gabriel Domingo and Carlos James Alanano." path="/credits" image="credits" {json} />

<section class="gallery">
	<div class="wrap">
		<div class="top stack"><h1>Made by Four People</h1><p class="lead">Each picture on this wall leads to its owner's GitHub.</p></div>
		<ul class="team">
			{#each TEAM as t, i (t.user)}
				<li {@attach (n) => reveal(n, i * 130)} data-rv="hang">
					<a href="https://github.com/{t.user}" target="_blank" rel="noopener">
						<span class="portrait">
							<span class="room"><Img name="bg-{t.photo}" fill eager sizes="18rem" /></span>
							<img class="who" src={url(`cut-${t.photo}`)} alt="Portrait of {t.name}" width="454" height="454" decoding="async" />
						</span>
						<span class="plate">{t.name}</span>
						<span class="user">@{t.user}</span>
					</a>
				</li>
			{/each}
		</ul>
	</div>
</section>

<section class="band wrap two">
	<div class="stack" {@attach reveal}>
		<h2>AI-Assisted Production</h2>
		<p>This project was made with the help of generative AI. Our team set the direction, chose what to keep, and reviewed the result.</p>
		<ul class="tools">{#each tools as [n, by, d, l] (n)}<li><span><a href={l} target="_blank" rel="noopener">{n}</a>{#if by}&nbsp;{by}{/if}</span><span>{d}</span></li>{/each}</ul>
	</div>
	<div class="stack" {@attach (n) => reveal(n, 120)}>
		<h2>Take It Apart</h2>
		<p>The game is open source. You can read how every room works, change it, and build it yourself. The code is under the MIT License. You can share and remix the story, art and sound too, as long as you credit us and don't sell it.</p>
		<p>If it stayed with you, a star helps other people find it.</p>
		<a class="btn" href={REPO_URL} target="_blank" rel="noopener">Star It on GitHub</a>
	</div>
</section>

<style>
	/* A papered wall, a rail, and boards below it */
	.gallery { position: relative; padding: calc(var(--bar) + clamp(2rem, 5vw, 4rem)) 0 clamp(4rem, 8vw, 6.5rem); isolation: isolate; overflow: hidden; }
	.gallery::before { content: ''; position: absolute; inset: 0; z-index: -2; image-rendering: pixelated; background: linear-gradient(#a05a2b 0 3px, #6a3619 3px 12px, #2c150b 12px 15px) 0 calc(100% - 9rem) / 100% 15px no-repeat, url('#lib/art/wall-boards.png') 50% 100% / 120px 9rem repeat-x, url('#lib/art/wall-paper.png') 50% 0 / 96px; }
	/* light from above, and dark corners */
	.gallery::after { content: ''; position: absolute; inset: 0; z-index: -1; background: radial-gradient(70rem 30rem at 50% 42%, #ffc46a2e, #0000 70%), radial-gradient(110% 95% at 50% 40%, #0b0f1700 35%, #0b0f17d9), linear-gradient(#0b0f17cc, #0b0f1700 30%, #0b0f1700 80%, var(--night)); }
	.top { text-align: center; max-width: 42rem; margin: 0 auto clamp(3rem, 6vw, 4.2rem); text-shadow: 0 2px 0 #0b0f17; }
	.top .lead { color: var(--cream); }
	.team { display: grid; grid-template-columns: repeat(4, 1fr); gap: 2.8rem clamp(1rem, 2.6vw, 2.2rem); }
	.team li { text-align: center; position: relative; min-width: 0; }
	.team li::before { content: ''; position: absolute; left: 50%; top: -33px; width: 9px; height: 9px; margin-left: -4px; background: var(--brass); box-shadow: inset -3px -3px 0 #684a1e, 0 0 0 3px var(--ink); z-index: 1; }
	.team a { display: block; text-decoration: none; transform-origin: 50% -28px; position: relative; }
	/* the string it hangs from */
	.team a::before { content: ''; position: absolute; left: 50%; top: -28px; width: 46%; height: 30px; transform: translateX(-50%); background: linear-gradient(to top left, #0000 calc(50% - 2px), #b98e4a calc(50% - 1.5px) calc(50% + 1.5px), #0000 calc(50% + 2px)) 0 0 / 50% 100% no-repeat, linear-gradient(to top right, #0000 calc(50% - 2px), #b98e4a calc(50% - 1.5px) calc(50% + 1.5px), #0000 calc(50% + 2px)) 100% 0 / 50% 100% no-repeat; }
	.portrait { display: block; position: relative; overflow: hidden; border: 15px solid; border-color: #8a4a22 #5d2f16 #4a240f #7a4020; box-shadow: 0 0 0 3px var(--ink), inset 0 0 0 3px var(--ink), 0 18px 0 -6px #0007; aspect-ratio: 1; }
	.room { position: absolute; inset: -4%; transition: transform 0.4s steps(6); }
	.who { position: absolute; left: 2%; bottom: -3px; width: 96%; height: auto; transition: transform 0.35s steps(6); transform-origin: 50% 100%; }
	.portrait::after { content: ''; position: absolute; inset: 0; box-shadow: inset 0 0 0 3px var(--ink), inset 0 9px 0 #0004; }
	.team a:hover .who { transform: scale(1.05); }
	.team a:hover .room { transform: translateX(2.5%); }
	.team a:hover { animation: sway 1.7s ease-in-out; }
	@keyframes sway { 20% { transform: rotate(2.4deg); } 50% { transform: rotate(-1.6deg); } 75% { transform: rotate(0.7deg); } }
	.plate { position: relative; margin-top: -9px; line-height: 1.15; max-width: 100%; }
	.user { display: block; margin-top: 0.5rem; color: var(--cream); overflow-wrap: anywhere; text-shadow: 0 2px 0 #0b0f17; }
	.team a:hover .user { color: var(--lamp); text-decoration: underline; }
	@media (max-width: 62rem) { .team { grid-template-columns: repeat(2, 1fr); max-width: 38rem; margin-inline: auto; } }
	@media (max-width: 30rem) { .portrait { border-width: 9px; } .plate { padding-inline: 0; font-size: 0.9rem; } .top h1 { font-size: 2.3rem; } }

	.two { display: grid; grid-template-columns: 1fr 1fr; gap: clamp(2.5rem, 7vw, 6rem); align-items: start; }
	.tools { border-top: 3px solid #6a3619; }
	.tools li { padding: 0.7rem 0; border-bottom: 1px solid #ffffff1c; line-height: 1.3; display: grid; }
	.tools li > span:last-child { color: var(--dim); }
	@media (max-width: 52rem) { .two { grid-template-columns: 1fr; } }
</style>
