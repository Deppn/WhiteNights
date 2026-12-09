# Kit UI White Nights v2 dari paket fantasygui + Wenrexa Minimalism (E:\WHITE).
import os
from PIL import Image, ImageDraw, ImageFilter, ImageOps, ImageChops
FG = 'E:/WHITE/UI/fantasygui/fantasy_gui_png/'
MIN = 'E:/WHITE/UI/Wenrexa Big UI Minimalism KIT MMORPG/Additional Content/'
OUT = 'D:/A Tale from Far Away/Assets/UI/WhiteNights/Sprites/'
def fg(n): return Image.open(FG + n + '.png').convert('RGBA')
def vgrad(w, h, top, bottom):
    im = Image.new('RGBA', (w, h))
    for y in range(h):
        t = y / max(1, h - 1)
        im.paste(tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(4)), (0, y, w, y + 1))
    return im
def rounded_mask(w, h, r, inset=0):
    m = Image.new('L', (w, h), 0)
    ImageDraw.Draw(m).rounded_rectangle((inset, inset, w - 1 - inset, h - 1 - inset), r, fill=255)
    return m
def tint(im, color, alpha=1.0):
    # Warnai gambar terang/garis (luminance dipakai sebagai kekuatan warna).
    g = ImageOps.grayscale(im)
    out = Image.new('RGBA', im.size, color + (0,))
    lum = g.point(lambda v: min(255, int(v * 1.15)))
    rgb = Image.merge('RGB', [lum.point(lambda v, c=c: int(c * v / 255)) for c in color])
    out = rgb.convert('RGBA')
    out.putalpha(im.getchannel('A').point(lambda a: int(a * alpha)))
    return out
def frame_from_bar(w, h, color=None, alpha=1.0, c=14):
    # Bingkai garis tipis scale_01_04 (653x81): sudut dipotong, sisi direntangkan.
    src = fg('scale_01_04')
    c = min(c, h // 2 - 1, w // 2 - 1)
    out = Image.new('RGBA', (w, h))
    sw, sh = src.size
    pieces = [((0, 0, c, c), (0, 0)), ((sw - c, 0, sw, c), (w - c, 0)), ((0, sh - c, c, sh), (0, h - c)), ((sw - c, sh - c, sw, sh), (w - c, h - c))]
    for box, at in pieces: out.alpha_composite(src.crop(box), at)
    out.alpha_composite(src.crop((c, 0, sw - c, c)).resize((w - 2 * c, c)), (c, 0))
    out.alpha_composite(src.crop((c, sh - c, sw - c, sh)).resize((w - 2 * c, c)), (c, h - c))
    out.alpha_composite(src.crop((0, c, c, sh - c)).resize((c, h - 2 * c)), (0, c))
    out.alpha_composite(src.crop((sw - c, c, sw, sh - c)).resize((c, h - 2 * c)), (w - c, c))
    if color: out = tint(out, color, alpha)
    elif alpha < 1: out.putalpha(out.getchannel('A').point(lambda a: int(a * alpha)))
    return out
def panel(w, h, top, bottom, line, line_alpha, inner_alpha, radius=6):
    im = Image.new('RGBA', (w, h))
    fill = vgrad(w, h, top, bottom)
    im.paste(fill, (0, 0), rounded_mask(w, h, radius, 2))
    im.alpha_composite(frame_from_bar(w, h, line, line_alpha))
    if inner_alpha > 0:
        im.alpha_composite(frame_from_bar(w - 12, h - 12, line, inner_alpha), (6, 6))
    return im

def fade_line(w, thick, color, edge=0.18, alpha=1.0):
    im = Image.new('RGBA', (w, thick))
    d = ImageDraw.Draw(im)
    for x in range(w):
        t = min(x, w - 1 - x) / (w * edge)
        a = int(255 * alpha * min(1.0, t))
        d.line((x, 0, x, thick - 1), fill=color + (a,))
    return im
def hglow(w, h, color, a_left, a_right):
    im = Image.new('RGBA', (w, h))
    d = ImageDraw.Draw(im)
    for x in range(w):
        t = x / max(1, w - 1)
        d.line((x, 0, x, h - 1), fill=color + (int(a_left + (a_right - a_left) * t),))
    return im
def diamond(size, color):
    src = fg('frame_01_01').resize((size, size), Image.LANCZOS)
    return tint(src, color, 1.0)

def save(im, name):
    im.save(OUT + name + '.png'); print(name, im.size)

GOLD = (236, 210, 150); SILVER = (214, 210, 198); DIM = (150, 146, 136)
# Jendela / panel utama: navy-arang, garis perak tipis + garis dalam samar.
save(panel(160, 160, (24, 26, 38, 236), (12, 13, 20, 242), (204, 196, 178), 0.62, 0.0), 'wn_panel')
save(panel(120, 120, (38, 36, 44, 245), (22, 22, 28, 248), SILVER, 0.8, 0.0), 'wn_tooltip')
# Tombol perintah.
save(panel(200, 56, (34, 37, 52, 220), (19, 21, 30, 225), (204, 196, 178), 0.42, 0.0, 5), 'wn_button')
hover = panel(200, 56, (44, 42, 46, 238), (26, 25, 30, 240), GOLD, 1.0, 0.0, 5)
hover.alpha_composite(hglow(196, 52, (240, 205, 130), 120, 0), (2, 2))
hover.alpha_composite(frame_from_bar(200, 56, GOLD, 1.0))
save(hover, 'wn_button_hover')
save(panel(200, 56, (16, 17, 23, 240), (24, 24, 30, 240), GOLD, 0.9, 0.0, 5), 'wn_button_pressed')
save(panel(200, 56, (24, 25, 31, 170), (18, 19, 24, 170), DIM, 0.3, 0.0, 5), 'wn_button_disabled')
# Slot ikon (bingkai ganda slot_03).
slot = Image.new('RGBA', (64, 64)); slot.paste(vgrad(64, 64, (20, 21, 30, 220), (10, 11, 16, 230)), (0, 0), rounded_mask(64, 64, 4, 3))
slot.alpha_composite(tint(fg('slot_03').resize((64, 64)), SILVER, 0.9)); save(slot, 'wn_slot')
# Chip urutan giliran (putih, diwarnai kode) dan bingkainya.
chip = ImageOps.grayscale(fg('button_10_bg')).point(lambda v: min(255, 150 + v)).convert('RGBA')
chip.putalpha(fg('button_10_bg').getchannel('A')); save(chip.resize((48, 48), Image.LANCZOS), 'wn_chip')
save(tint(fg('button_09_frame'), (245, 238, 220), 1.0).resize((48, 48), Image.LANCZOS), 'wn_rim')
# Bar HP: lintasan gelap berbingkai, isi mengkilap (diwarnai kode).
back = Image.new('RGBA', (220, 26)); back.paste(vgrad(220, 26, (8, 8, 12, 235), (20, 20, 26, 235)), (0, 0), rounded_mask(220, 26, 6, 2))
back.alpha_composite(frame_from_bar(220, 26, SILVER, 0.75)); save(back, 'wn_bar_back')
fill = ImageOps.grayscale(fg('scale_01_06')).point(lambda v: min(255, 90 + int(v * 1.1))).convert('RGBA')
fill.putalpha(fg('scale_01_06').getchannel('A')); save(fill.resize((96, 14), Image.LANCZOS), 'wn_bar_fill')
# Garis pemisah emas yang memudar di ujung.
div = Image.new('RGBA', (320, 12)); div.alpha_composite(fade_line(320, 2, GOLD, 0.3), (0, 5)); save(div, 'wn_divider')
# Banner giliran: pita gelap, garis emas atas-bawah, ujung memudar.
def banner(line_color, glow_color):
    w, h = 640, 84
    im = Image.new('RGBA', (w, h))
    d = ImageDraw.Draw(im)
    for x in range(w):
        t = min(1.0, min(x, w - 1 - x) / 150.0)
        d.line((x, 12, x, h - 13), fill=(14, 16, 26, int(228 * t)))
    glow = Image.new('RGBA', (w, h - 24))
    gd = ImageDraw.Draw(glow)
    for x in range(w):
        t = 1.0 - abs(x - w / 2) / (w / 2)
        gd.line((x, 0, x, h - 25), fill=glow_color + (int(46 * t * t),))
    im.alpha_composite(glow, (0, 12))
    line = fade_line(w, 2, line_color, 0.28)
    im.alpha_composite(line, (0, 10)); im.alpha_composite(line, (0, h - 12))
    gem = diamond(18, line_color)
    im.alpha_composite(gem, ((w - 18) // 2, 2)); im.alpha_composite(gem, ((w - 18) // 2, h - 20))
    return im
save(banner(GOLD, (240, 214, 160)), 'wn_banner')
save(banner((214, 120, 104), (220, 110, 96)), 'wn_banner_red')
# Ikon perintah putih (Wenrexa) diwarnai emas lembut.
icons = {'attack': 'Sword', 'skill': 'Battle magic', 'defend': 'Shield', 'brighten': 'Torch', 'install': 'Necklace',
         'endturn': 'Reload', 'flee': 'Shoes', 'speed': 'Lightning', 'quest': 'Notepad', 'inventory': 'Cargo Bag',
         'heal': 'Healing magic', 'back': 'Minus', 'star': 'Star 1'}
for key, name in icons.items():
    src = Image.open(MIN + 'Wenrexa ' + name + '.png').convert('RGBA')
    canvas = Image.new('RGBA', (72, 72)); src.thumbnail((64, 64), Image.LANCZOS)
    canvas.alpha_composite(src, ((72 - src.width) // 2, (72 - src.height) // 2))
    save(tint(canvas, (240, 222, 178), 1.0), 'wn_icon2_' + key)

# Panah/kursor emas (satu bentuk, empat arah) untuk Back, target, giliran, dan QTE.
def triangle(size=72, direction='right'):
    big = size * 4
    im = Image.new('RGBA', (big, big))
    d = ImageDraw.Draw(im)
    pad = big * 0.16
    pts = [(pad, pad), (big - pad, big / 2), (pad, big - pad)]
    grad = vgrad(big, big, (255, 236, 186, 255), (196, 150, 82, 255))
    mask = Image.new('L', (big, big), 0)
    ImageDraw.Draw(mask).polygon(pts, fill=255)
    im.paste(grad, (0, 0), mask)
    d.line(pts + [pts[0]], fill=(92, 64, 30, 255), width=int(big * 0.035), joint='curve')
    im = im.resize((size, size), Image.LANCZOS)
    return im.rotate({'right': 0, 'down': -90, 'left': 180, 'up': 90}[direction], resample=Image.BICUBIC)
for direction in ('right', 'down', 'left', 'up'):
    save(triangle(72, direction), 'wn_arrow_' + direction)
back = fg('button_07_frame'); back.thumbnail((60, 60), Image.LANCZOS)
canvas = Image.new('RGBA', (72, 72)); canvas.alpha_composite(back, ((72 - back.width) // 2, (72 - back.height) // 2))
save(tint(canvas, (240, 222, 178), 1.0), 'wn_icon2_back')
