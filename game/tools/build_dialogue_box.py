#!/usr/bin/env python3
"""Draw the dialogue box: a walnut frame like the ones in the hallway.

Writes assets/images/ui/dialogue_box.png, dialogue_name_plate.png and
dialogue_arrow.png. Blocks are 3 pixels, like the rest of the art. Needs
Pillow.

The first two are nine-patches: Dialogue.cs keeps the corners as they are and
repeats the edges, so nothing is ever stretched. CORNER and PLATE_CORNER are
the sizes it uses, in blocks.
"""
import random
from pathlib import Path
from PIL import Image

BLOCK = 3
CORNER, EDGE = 14, 36
PLATE_CORNER, PLATE_EDGE = 5, 12
OUT = Path(__file__).resolve().parent.parent / "assets/images/ui"

INK = (18, 12, 12, 255)
# Outside to inside: outline, lit edge, wood, groove, outline, pale slip.
WOOD_LIT = [INK, (142, 78, 36, 255), (106, 54, 25, 255), (50, 25, 14, 255), INK, (134, 112, 84, 255)]
WOOD_SHADE = [INK, (66, 33, 17, 255), (92, 46, 21, 255), (50, 25, 14, 255), INK, (96, 78, 58, 255)]
GROOVES = (0, 3, 4, 5)
PAPER, PAPER_EDGE = (27, 21, 24, 255), (20, 15, 18, 255)
BRASS = {"lit": (232, 190, 104, 255), "face": (186, 138, 62, 255),
         "low": (158, 112, 48, 255), "shade": (104, 70, 30, 255)}


def shift(colour, amount):
    return tuple(max(0, min(255, c + amount)) for c in colour[:3]) + (255,)


def grain(length, lanes, seed):
    """Short darker and lighter streaks that run along the wood and join up
    at the ends, so the piece can repeat."""
    rng = random.Random(seed)
    rows = [[0] * length for _ in range(lanes)]
    for lane in range(lanes):
        for _ in range(length // 9):
            start, run = rng.randrange(length), rng.randint(3, 8)
            tone = rng.choice((-13, -9, 9))
            for i in range(run):
                rows[lane][(start + i) % length] = tone
    return rows


def frame():
    size = CORNER * 2 + EDGE
    img = Image.new("RGBA", (size, size), PAPER)
    wood = len(WOOD_LIT)
    streaks = [grain(EDGE, wood, seed) for seed in (3, 8, 21, 34)]  # top, left, bottom, right
    for y in range(size):
        for x in range(size):
            sides = [(y, 0, x), (x, 1, y), (size - 1 - y, 2, x), (size - 1 - x, 3, y)]
            depth, side, along = min(sides, key=lambda s: s[0])
            if depth == wood:
                img.putpixel((x, y), PAPER_EDGE)
            if depth >= wood:
                continue
            colour = (WOOD_LIT if side < 2 else WOOD_SHADE)[depth]
            if depth not in GROOVES:
                colour = shift(colour, streaks[side][depth][(along - CORNER) % EDGE])
            img.putpixel((x, y), colour)
    # The corners are mitred, with a dark seam, and lose their sharp point.
    for i in range(1, wood - 2):
        for x, y in ((i, i), (size - 1 - i, i), (i, size - 1 - i), (size - 1 - i, size - 1 - i)):
            img.putpixel((x, y), shift(WOOD_LIT[3], 6))
    for x, y in ((0, 0), (size - 1, 0), (0, size - 1), (size - 1, size - 1)):
        img.putpixel((x, y), (0, 0, 0, 0))
        img.putpixel((min(max(x, 1), size - 2), min(max(y, 1), size - 2)), INK)
    return img


def plate():
    """The brass name plate under a hallway picture, with a pin at each end."""
    w, h = PLATE_CORNER * 2 + PLATE_EDGE, 12
    img = Image.new("RGBA", (w, h), BRASS["face"])
    for y in range(h):
        for x in range(w):
            if x in (0, w - 1) or y in (0, h - 1):
                img.putpixel((x, y), INK)
            elif y == 1 or x == 1:
                img.putpixel((x, y), BRASS["lit"])
            elif y == h - 2 or x == w - 2:
                img.putpixel((x, y), BRASS["shade"])
            elif y >= h - 4:
                img.putpixel((x, y), BRASS["low"])
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        img.putpixel((x, y), (0, 0, 0, 0))
    for x in (3, w - 4):
        img.putpixel((x, h // 2 - 1), BRASS["shade"])
        img.putpixel((x, h // 2), INK)
    return img


def arrow():
    rows = ["1111111", "1222221", "1122211", "0112110", "0011100", "0001000"]
    img = Image.new("RGBA", (7, 6), (0, 0, 0, 0))
    for y, row in enumerate(rows):
        for x, bit in enumerate(row):
            if bit != "0":
                img.putpixel((x, y), INK if bit == "1" else BRASS["lit"])
    return img


def main():
    for name, img in (("dialogue_box", frame()), ("dialogue_name_plate", plate()), ("dialogue_arrow", arrow())):
        big = img.resize((img.width * BLOCK, img.height * BLOCK), Image.NEAREST)
        big.save(OUT / f"{name}.png")
        print(name, big.size)


if __name__ == "__main__":
    main()
