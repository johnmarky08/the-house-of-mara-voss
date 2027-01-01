<script>
	import { page } from '$app/state';
	import Lost from '#lib/parts/Lost.svelte';
</script>

{#if page.status === 404}<Lost />{:else}<Lost title="Something Broke" text="It wasn't you. Try again in a moment." />{/if}
