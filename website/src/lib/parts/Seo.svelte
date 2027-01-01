<script>
	import { SITE_URL, SITE_NAME } from '#lib/site.js';
	let { title, description, path, image = 'home', type = 'website', json = null, hidden = false } = $props();
	const full = $derived(path === '/' ? title : `${title} | ${SITE_NAME}`);
	const link = $derived(SITE_URL + path);
	const thumb = $derived(`${SITE_URL}/og/${image}.jpg`);
	const script = $derived(json && `<script type="application/ld+json">${JSON.stringify(json).replaceAll('<', '\\u003c')}</` + 'script>');
</script>

<svelte:head>
	<title>{full}</title>
	<meta name="description" content={description} />
	<link rel="canonical" href={link} />
	<meta name="robots" content={hidden ? 'noindex' : 'index, follow, max-image-preview:large'} />
	<meta property="og:type" content={type} />
	<meta property="og:site_name" content={SITE_NAME} />
	<meta property="og:title" content={full} />
	<meta property="og:description" content={description} />
	<meta property="og:url" content={link} />
	<meta property="og:image" content={thumb} />
	<meta property="og:image:width" content="1200" />
	<meta property="og:image:height" content="630" />
	<meta property="og:image:alt" content={full} />
	<meta property="og:locale" content="en_US" />
	<meta name="twitter:card" content="summary_large_image" />
	<meta name="twitter:title" content={full} />
	<meta name="twitter:description" content={description} />
	<meta name="twitter:image" content={thumb} />
	{#if script}{@html script}{/if}
</svelte:head>
