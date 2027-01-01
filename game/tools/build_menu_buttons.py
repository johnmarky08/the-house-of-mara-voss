#!/usr/bin/env python3
"""Draw the main menu's words: assets/images/ui/main_menu_words.png.

Left column: resting. Right column: hovered, with a key. One row per button,
in the order below. Blocks are 3 pixels, like the rest of the art. Needs
Pillow. The regions printed at the end are the ones in main_menu.tscn.
"""
from pathlib import Path
from PIL import Image

WORDS = ["CONTINUE", "START GAME", "THE STORY", "HOW TO PLAY", "SETTINGS", "ABOUT", "EXIT", "LOAD GAME"]
BLOCK, ROW, COLUMN, MARGIN = 3, 12, 80, 2
FONT = {
    "A": "01110 10001 10001 11111 10001 10001 10001", "B": "11110 10001 10001 11110 10001 10001 11110",
    "C": "01111 10000 10000 10000 10000 10000 01111", "E": "11111 10000 10000 11110 10000 10000 11111",
    "D": "11110 10001 10001 10001 10001 10001 11110",
    "G": "01111 10000 10000 10011 10001 10001 01111", "H": "10001 10001 10001 11111 10001 10001 10001",
    "I": "111 010 010 010 010 010 111", "L": "10000 10000 10000 10000 10000 10000 11111",
    "M": "10001 11011 10101 10101 10001 10001 10001", "N": "10001 11001 10101 10101 10011 10001 10001",
    "O": "01110 10001 10001 10001 10001 10001 01110", "P": "11110 10001 10001 11110 10000 10000 10000",
    "R": "11110 10001 10001 11110 10100 10010 10001", "S": "01111 10000 10000 01110 00001 00001 11110",
    "T": "11111 00100 00100 00100 00100 00100 00100", "U": "10001 10001 10001 10001 10001 10001 01110",
    "W": "10001 10001 10001 10101 10101 11011 10001", "X": "10001 10001 01010 00100 01010 10001 10001",
    "Y": "10001 10001 01010 00100 00100 00100 00100", " ": "000 000 000 000 000 000 000",
}
KEY = "0111000000000 1100100000000 1000111111111 1000111111111 1100100001010 0111000001010 0000000000010"
OUTLINE = (18, 14, 20, 255)
REST = [(238, 226, 200, 255), (206, 190, 160, 255)]
HOVER = [(255, 226, 140, 255), (226, 172, 82, 255)]


def draw(sheet, glyph, x, y, colours):
    rows = glyph.split()
    for j, row in enumerate(rows):
        for i, bit in enumerate(row):
            if bit == "1":
                sheet.putpixel((x + i, y + j), colours[0] if j < 4 else colours[1])
    return len(rows[0])


def outline(sheet):
    source = sheet.copy()
    for y in range(sheet.height):
        for x in range(sheet.width):
            if source.getpixel((x, y))[3]:
                continue
            near = [(x + dx, y + dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)]
            if any(0 <= a < sheet.width and 0 <= b < sheet.height and source.getpixel((a, b))[3] for a, b in near):
                sheet.putpixel((x, y), OUTLINE)


def main():
    sheet = Image.new("RGBA", (COLUMN * 2 + 16, ROW * len(WORDS)), (0, 0, 0, 0))
    for r, word in enumerate(WORDS):
        y = r * ROW + MARGIN
        for column, colours in ((0, REST), (COLUMN, HOVER)):
            x = column + 1
            if column:
                x += draw(sheet, KEY, x, y, colours) + 3
            for letter in word:
                x += draw(sheet, FONT[letter], x, y, colours) + 1
            print(word, "hover" if column else "rest",
                  (column * BLOCK, r * ROW * BLOCK, (x - column) * BLOCK, ROW * BLOCK))
    outline(sheet)
    out = Path(__file__).resolve().parent.parent / "assets/images/ui/main_menu_words.png"
    sheet.resize((sheet.width * BLOCK, sheet.height * BLOCK), Image.NEAREST).save(out)


if __name__ == "__main__":
    main()
