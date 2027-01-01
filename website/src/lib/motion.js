export const calm = () => matchMedia('(prefers-reduced-motion: reduce)').matches;

let watcher;
/** Shows an element the first time it is scrolled to. CSS decides how. */
export function reveal(node, delay = 0) {
	node.dataset.rv ??= '';
	if (delay) node.style.setProperty('--rv', `${delay}ms`);
	watcher ??= new IntersectionObserver(
		(entries) => {
			for (const e of entries)
				if (e.isIntersecting || e.boundingClientRect.top < 0) {
					e.target.classList.add('seen');
					watcher.unobserve(e.target);
				}
		},
		{ rootMargin: '0px 0px -8% 0px' }
	);
	watcher.observe(node);
	return { destroy: () => watcher.unobserve(node) };
}

/** Calls draw(dt, t) about `fps` times a second, only while the node is on screen. */
export function animate(node, fps, draw) {
	let frame = 0, last = 0, visible = false;
	const step = 1000 / fps;
	const tick = (now) => {
		frame = requestAnimationFrame(tick);
		if (now - last < step - 2) return;
		const dt = Math.min(0.1, (now - last) / 1000);
		last = now;
		draw(dt, now / 1000);
	};
	const update = () => {
		cancelAnimationFrame(frame);
		if (visible && !document.hidden) frame = requestAnimationFrame(tick);
	};
	const io = new IntersectionObserver(([e]) => { visible = e.isIntersecting; update(); });
	io.observe(node);
	document.addEventListener('visibilitychange', update);
	return () => {
		cancelAnimationFrame(frame);
		io.disconnect();
		document.removeEventListener('visibilitychange', update);
	};
}
