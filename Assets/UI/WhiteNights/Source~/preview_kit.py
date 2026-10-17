"""Mock 9-slice rendering of the kit at 3x to judge the look before importing into Unity."""
import os
import sys
from PIL import Image, ImageDraw, ImageFont

kit = sys.argv[1]
out = sys.argv[2]
fonts = sys.argv[3]
S = 3


def load(name):
    return Image.open(os.path.join(kit, name + '.png')).convert('RGBA')


def nine(im, border, w, h):
    """9-slice im (borders l,t,r,b in texels) to w x h canvas pixels at scale S."""
    l, t, r, b = border
    W, H = im.size
    res = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    xs = [0, l, W - r, W]
    ys = [0, t, H - b, H]
    dxs = [0, l * S, w - r * S, w]
    dys = [0, t * S, h - b * S, h]
    for i in range(3):
        for j in range(3):
            src = im.crop((xs[i], ys[j], xs[i + 1], ys[j + 1]))
            dw, dh = dxs[i + 1] - dxs[i], dys[j + 1] - dys[j]
            if dw > 0 and dh > 0 and src.size[0] > 0 and src.size[1] > 0:
                res.paste(src.resize((dw, dh), Image.NEAREST), (dxs[i], dys[j]))
    return res


def tint(im, rgb):
    r, g, b = rgb
    px = im.load()
    res = im.copy()
    rp = res.load()
    for y in range(im.size[1]):
        for x in range(im.size[0]):
            pr, pg, pb, pa = px[x, y]
            rp[x, y] = (pr * r // 255, pg * g // 255, pb * b // 255, pa)
    return res


bg = Image.new('RGBA', (1500, 820), (60, 70, 66, 255))
d = ImageDraw.Draw(bg)
head = ImageFont.truetype(os.path.join(fonts, 'vinque.ttf'), 40)
body = ImageFont.truetype(os.path.join(fonts, 'Roboto', 'Roboto-Medium.ttf'), 24)
small = ImageFont.truetype(os.path.join(fonts, 'Roboto', 'Roboto-Medium.ttf'), 19)

p = nine(load('wn_panel'), (8, 8, 8, 8), 560, 400)
bg.alpha_composite(p, (30, 30))
d.text((60, 52), 'Lantern Satchel', font=head, fill=(255, 212, 108))
bg.alpha_composite(nine(load('wn_divider'), (6, 0, 6, 0), 480, 15), (70, 104))
for i, (label, cost, state) in enumerate([('Heavy Strike', '1 Glow', 'wn_button'), ('Double Edge', '2 Glow', 'wn_button_hover'),
                                           ('Night Watch', '1 Glow', 'wn_button_pressed'), ('Finishing Blow', '4 Glow', 'wn_button_disabled')]):
    y = 132 + i * 66
    bg.alpha_composite(nine(load(state), (5, 5, 5, 5), 500, 58), (60, y))
    color = (150, 146, 140) if 'disabled' in state else (244, 230, 196)
    d.text((84, y + 15), label, font=body, fill=color)
    d.text((470, y + 18), cost, font=small, fill=(255, 212, 108) if 'disabled' not in state else (120, 116, 110))

slot = nine(load('wn_slot'), (4, 4, 4, 4), 420, 150)
bg.alpha_composite(slot, (620, 30))
d.text((640, 46), 'Heavy Strike', font=body, fill=(255, 212, 108))
d.text((640, 80), '2.2x ATK to one enemy.  (1 Glow)', font=small, fill=(244, 230, 196))

tip = nine(load('wn_tooltip'), (4, 4, 4, 4), 420, 110)
bg.alpha_composite(tip, (620, 200))
d.text((640, 214), 'Wren', font=body, fill=(255, 212, 108))
d.text((640, 250), 'Malam belum berakhir.', font=small, fill=(244, 230, 196))

# party HUD slot with bars
hud = nine(load('wn_panel'), (8, 8, 8, 8), 330, 96)
bg.alpha_composite(hud, (620, 330))
d.text((650, 346), 'Wren  Lv 6', font=body, fill=(244, 230, 196))
back = nine(load('wn_bar_back'), (3, 3, 3, 3), 270, 24)
bg.alpha_composite(back, (650, 384))
fillim = load('wn_bar_fill').resize((170, 12), Image.NEAREST)
bg.alpha_composite(tint(fillim, (110, 220, 140)), (656, 390))
rim = nine(load('wn_rim'), (5, 5, 5, 5), 346, 112)
bg.alpha_composite(rim, (612, 322))

# chips
for i, (name, col, tcol) in enumerate([('Ivo', (90, 116, 200), (244, 236, 214)), ('Lajackal', (190, 70, 64), (255, 236, 226)),
                                        ('Wren', (255, 205, 96), (30, 22, 10)), ('Corin', (80, 80, 92), (170, 170, 170))]):
    c = tint(nine(load('wn_chip'), (4, 4, 4, 4), 140, 48), col)
    bg.alpha_composite(c, (1080 + (i % 2) * 160, 40 + (i // 2) * 64))
    d.text((1100 + (i % 2) * 160, 50 + (i // 2) * 64), name, font=small, fill=tcol)

# pips
for i in range(6):
    col = (255, 205, 96) if i < 4 else (40, 44, 64)
    bg.alpha_composite(tint(nine(load('wn_chip'), (4, 4, 4, 4), 36, 28), col), (1080 + i * 42, 190))

# icons
for i, n in enumerate(['wn_icon_lantern', 'wn_icon_hourglass']):
    bg.alpha_composite(load(n).resize((48, 48), Image.NEAREST), (1080 + i * 70, 250))

# command buttons with icons
for i, (label, icon) in enumerate([('Attack', None), ('Brighten', 'wn_icon_lantern'), ('End Turn', 'wn_icon_hourglass')]):
    y = 470 + i * 72
    bg.alpha_composite(nine(load('wn_button'), (5, 5, 5, 5), 300, 62), (1080, y))
    if icon:
        bg.alpha_composite(load(icon).resize((48, 48), Image.NEAREST), (1094, y + 7))
    d.text((1156, y + 15), label, font=body, fill=(244, 230, 196))

bg.save(out)
print(out)
