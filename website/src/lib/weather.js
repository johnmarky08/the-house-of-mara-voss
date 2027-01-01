// Rain, leaves, dust, sparks and fireflies, drawn one pixel at a time.
const R = Math.random;
const kinds = {
	rain: [1 / 260, () => ({ vx: -14, vy: 190 + R() * 70, l: 4 + ((R() * 3) | 0) })],
	dust: [1 / 1500, () => ({ vx: R() * 5 - 2, vy: -1 - R() * 2, p: R() * 7 })],
	leaves: [1 / 3600, () => ({ vx: -9 - R() * 14, vy: 9 + R() * 10, p: R() * 7, i: (R() * 3) | 0 })],
	embers: [1 / 1400, () => ({ vx: R() * 4 - 2, vy: -9 - R() * 14, p: R() * 7 })],
	fireflies: [1 / 2200, () => ({ vx: 0, vy: 0, p: R() * 99, s: 4 + R() * 7 })]
};

export function weather(leafFiles) {
	let kind, w, h, bits = [], leaves = [];
	return {
		set(k, width, height, amount = 1) {
			[kind, w, h] = [k, width, height];
			const [per, make] = kinds[k];
			bits = Array.from({ length: Math.min(140, Math.ceil(w * h * per * amount)) }, () => ({ x: R() * w, y: R() * h, ...make() }));
			if (k === 'leaves' && !leaves.length) leaves = leafFiles.map((src) => Object.assign(new Image(), { src }));
		},
		draw(ctx, dt, t) {
			for (const b of bits) {
				b.x += b.vx * dt + (kind === 'leaves' ? Math.sin(t * 2 + b.p) * 14 * dt : 0);
				b.y += b.vy * dt;
				if (kind === 'fireflies') {
					const x = (b.x + Math.sin((t / b.s) * 3 + b.p) * 14) | 0, y = (b.y + Math.cos((t / b.s) * 2 + b.p) * 8) | 0, g = Math.max(0, Math.sin(t * 1.4 + b.p));
					ctx.fillStyle = `rgba(240,214,120,${g * 0.9})`;
					ctx.fillRect(x, y, 1, 1);
					ctx.fillStyle = `rgba(240,214,120,${g * 0.18})`;
					ctx.fillRect(x - 1, y - 1, 3, 3);
					continue;
				}
				if (b.y > h + 6) { b.y = -6; b.x = R() * (w + 20); }
				if (b.y < -7) { b.y = h; b.x = R() * w; }
				if (b.x < -14) b.x = w + 4;
				if (kind === 'rain') {
					ctx.fillStyle = 'rgba(165,188,220,.34)';
					ctx.fillRect(b.x | 0, b.y | 0, 1, b.l);
				} else if (kind === 'leaves') {
					const im = leaves[b.i];
					if (im.complete && im.width) ctx.drawImage(im, b.x | 0, b.y | 0, Math.max(3, im.width * 0.5 * Math.abs(Math.cos(t * 2 + b.p))) | 0, (im.height * 0.5) | 0);
				} else {
					const a = 0.25 + 0.3 * Math.sin(t + b.p);
					ctx.fillStyle = kind === 'embers' ? `rgba(246,150,60,${a + 0.2})` : `rgba(255,236,196,${Math.max(0, a)})`;
					ctx.fillRect(b.x | 0, b.y | 0, 1, 1);
				}
			}
		}
	};
}
