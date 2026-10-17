"""White Nights UI kit: pixel-art 9-slice sprites in the style of Pixelart_Medieval_UI_Pack
(gold bevel frames), recoloured for the night/lantern theme (deep navy interiors).
Drawn at native texel size; Unity shows them at 3x (pixelsPerUnitMultiplier 1/3)."""
import os
import sys
from PIL import Image

out = sys.argv[1]
os.makedirs(out, exist_ok=True)

T = (0, 0, 0, 0)
INK = (12, 10, 20, 255)
GOLD_DK = (120, 72, 20, 255)
GOLD = (204, 146, 46, 255)
GOLD_LT = (255, 212, 108, 255)
GOLD_HI = (255, 240, 184, 255)
NAVY = (22, 28, 48, 255)
NAVY_BAND = (30, 38, 64, 255)
NAVY_HI = (44, 56, 90, 255)
SLOT = (13, 17, 30, 255)
BRONZE_DK = (58, 40, 20, 255)
BRONZE_LT = (122, 86, 46, 255)


def canvas(w, h, fill=T):
    return Image.new('RGBA', (w, h), fill)


def ring(im, inset, top_left, bottom_right=None):
    """One-pixel ring at the given inset; top/left and bottom/right colours for bevels."""
    bottom_right = bottom_right or top_left
    w, h = im.size
    x0, y0, x1, y1 = inset, inset, w - 1 - inset, h - 1 - inset
    for x in range(x0, x1 + 1):
        im.putpixel((x, y0), top_left)
        im.putpixel((x, y1), bottom_right)
    for y in range(y0, y1 + 1):
        im.putpixel((x0, y), top_left)
        im.putpixel((x1, y), bottom_right)


def fill(im, inset, color, rows=None):
    w, h = im.size
    for y in range(inset, h - inset):
        c = color(y) if callable(color) else color
        for x in range(inset, w - inset):
            im.putpixel((x, y), c)


def round_corners(im, radius=1):
    w, h = im.size
    for (cx, cy) in [(0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)]:
        im.putpixel((cx, cy), T)
        if radius > 1:
            dx = 1 if cx == 0 else -1
            dy = 1 if cy == 0 else -1
            im.putpixel((cx + dx, cy), T)
            im.putpixel((cx, cy + dy), T)


def save(name, im):
    im.save(os.path.join(out, name + '.png'))


# Window panel (24x24, border 8): ink, gold bevel, ink, navy band, navy fill, corner rivets.
panel = canvas(24, 24)
fill(panel, 0, NAVY)
ring(panel, 0, INK)
ring(panel, 1, GOLD_LT, GOLD_DK)
ring(panel, 2, GOLD, GOLD)
ring(panel, 3, GOLD_DK, GOLD_LT)
ring(panel, 4, INK)
ring(panel, 5, NAVY_HI, NAVY_BAND)
ring(panel, 6, NAVY_BAND, NAVY)
for (x, y) in [(2, 2), (21, 2), (2, 21), (21, 21)]:
    panel.putpixel((x, y), GOLD_HI)
round_corners(panel)
save('wn_panel', panel)

# Inset slot / content box (12x12, border 4).
slot = canvas(12, 12)
fill(slot, 0, SLOT)
ring(slot, 0, INK)
ring(slot, 1, BRONZE_DK, BRONZE_LT)
ring(slot, 2, (8, 10, 18, 255), SLOT)
round_corners(slot)
save('wn_slot', slot)


# Buttons (16x16, border 5): gold rim, navy two-tone body; hover/pressed/disabled.
def button(name, rim_tl, rim_br, hi, top, bottom):
    b = canvas(16, 16)
    fill(b, 0, lambda y: top if y < 8 else bottom)
    ring(b, 0, INK)
    ring(b, 1, rim_tl, rim_br)
    ring(b, 2, INK)
    if hi is not None:
        for x in range(3, 13):
            b.putpixel((x, 3), hi)
    round_corners(b)
    save(name, b)


button('wn_button', GOLD_LT, GOLD_DK, (78, 96, 150, 255), (46, 58, 96, 255), (34, 43, 74, 255))
button('wn_button_hover', GOLD_HI, GOLD, (110, 130, 190, 255), (60, 76, 124, 255), (46, 58, 98, 255))
button('wn_button_pressed', GOLD_DK, GOLD, None, (24, 30, 52, 255), (24, 30, 52, 255))
button('wn_button_disabled', (96, 88, 76, 255), (64, 58, 50, 255), (62, 62, 70, 255), (42, 42, 50, 255), (36, 36, 42, 255))

# Neutral chip (tinted per use: turn order chips, Glow pips, intent chips) (12x12, border 4).
chip = canvas(12, 12)
fill(chip, 0, lambda y: (236, 236, 242, 255) if y < 6 else (200, 200, 212, 255))
ring(chip, 0, INK)
ring(chip, 1, (255, 255, 255, 255), (160, 160, 176, 255))
round_corners(chip, 2)
save('wn_chip', chip)

# Highlight rim (turn / target indicator), transparent centre (12x12, border 5).
rim = canvas(12, 12)
ring(rim, 0, INK)
ring(rim, 1, GOLD_HI, GOLD_LT)
ring(rim, 2, GOLD_LT, GOLD)
ring(rim, 3, (255, 212, 108, 90))
round_corners(rim)
save('wn_rim', rim)

# Bar back (10x8, border 3) and bar fill (tinted, Filled image).
bar = canvas(10, 8)
fill(bar, 0, (8, 10, 18, 255))
ring(bar, 0, INK)
ring(bar, 1, (24, 20, 30, 255), (40, 34, 46, 255))
save('wn_bar_back', bar)

bar_fill = canvas(8, 6)
for y in range(6):
    c = (255, 255, 255, 255) if y == 0 else (230, 230, 230, 255) if y < 4 else (176, 176, 176, 255)
    for x in range(8):
        bar_fill.putpixel((x, y), c)
save('wn_bar_fill', bar_fill)

# Divider (24x5, border left/right 6): gold line with diamond ends.
div = canvas(24, 5)
for x in range(4, 20):
    div.putpixel((x, 1), INK)
    div.putpixel((x, 2), GOLD_LT)
    div.putpixel((x, 3), GOLD_DK)
for cx in (2, 21):
    for (dx, dy, c) in [(0, 0, GOLD_HI), (-1, 0, GOLD), (1, 0, GOLD), (0, -1, GOLD), (0, 1, GOLD_DK)]:
        div.putpixel((cx + dx, 2 + dy), c)
save('wn_divider', div)

# Tooltip / parchment box (12x12, border 4) for descriptions and dialogue.
parch = canvas(12, 12)
fill(parch, 0, (38, 32, 30, 240))
ring(parch, 0, INK)
ring(parch, 1, GOLD_DK, (74, 50, 22, 255))
ring(parch, 2, (52, 44, 40, 240))
round_corners(parch)
save('wn_tooltip', parch)


# 16x16 icons not in the pack: lantern (Brighten) and hourglass (End Turn).
PAL = {'.': T, 'K': INK, 'D': GOLD_DK, 'G': GOLD, 'L': GOLD_LT, 'H': GOLD_HI,
       'Y': (255, 226, 120, 255), 'O': (255, 150, 50, 255), 'W': (255, 252, 230, 255),
       'n': (40, 44, 64, 255), 's': (190, 210, 230, 255)}


def icon(name, rows):
    assert len(rows) == 16 and all(len(r) == 16 for r in rows), name
    im = canvas(16, 16)
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            im.putpixel((x, y), PAL[ch])
    save(name, im)


icon('wn_icon_lantern', [
    '......KKKK......',
    '.....KDLLDK.....',
    '.....K....K.....',
    '....KKKKKKKK....',
    '...KDGLLLLGDK...',
    '...KKKKKKKKKK...',
    '...KGnnYYnnGK...',
    '...KGnYWWYnGK...',
    '...KGYOWWOYGK...',
    '...KGYOOOOYGK...',
    '...KGnYOOYnGK...',
    '...KGnnYYnnGK...',
    '...KKKKKKKKKK...',
    '...KDGLLLLGDK...',
    '....KKKKKKKK....',
    '................',
])

icon('wn_icon_hourglass', [
    '................',
    '...KKKKKKKKKK...',
    '...KDGLLLLGDK...',
    '....KssssssK....',
    '....KYYYYYYK....',
    '.....KYYYYK.....',
    '......KYYK......',
    '.......KK.......',
    '......KsYK......',
    '.....KssYsK.....',
    '....KssYYYsK....',
    '....KYYYYYYK....',
    '...KDGLLLLGDK...',
    '...KKKKKKKKKK...',
    '................',
    '................',
])

print('kit written to', out)
