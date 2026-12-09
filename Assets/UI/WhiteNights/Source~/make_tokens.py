# Token lentera (Spark, Flame, Blaze) berbentuk api dari ikon Wenrexa Minimalism (E:\WHITE):
# Spark = kepala api Torch, Flame = Fire 2, Blaze = Fire 1. Isi gradasi (inti krem, ujung
# oranye/merah), inti panas, dan cahaya lembut di sekelilingnya. Versi "empty" = siluet redup.
# Pip meter Glow = nyala lilin emas (Drop Water, lubang kilaunya ditutup).
from PIL import Image, ImageChops, ImageDraw, ImageFilter
MIN = 'E:/WHITE/UI/Wenrexa Big UI Minimalism KIT MMORPG/Additional Content/'
OUT = 'D:/A Tale from Far Away/Assets/UI/WhiteNights/Sprites/'
WORK, SIZE = 256, 64

def silhouette(name, crop_flame=False):
    im = Image.open(MIN + 'Wenrexa ' + name + '.png').convert('RGBA')
    alpha = im.getchannel('A')
    if crop_flame:
        # Torch: kepala api di atas; dipotong di baris tersempit antara api dan mangkuknya.
        w, h = alpha.size
        rows = [sum(alpha.getpixel((x, y)) for x in range(w)) for y in range(h)]
        top = next(y for y in range(h) if rows[y] > 0)
        gap = min(range(top + 8, int(h * 0.75)), key=rows.__getitem__)
        alpha = alpha.crop((0, top, w, gap))
    return alpha.crop(alpha.getbbox())

def fill_holes(mask):
    # Bagian dalam yang tidak terhubung ke tepi gambar ikut diisi penuh.
    pad = Image.new('L', (mask.width + 2, mask.height + 2), 0)
    pad.paste(mask.point(lambda a: 255 if a >= 128 else 0), (1, 1))
    ImageDraw.floodfill(pad, (0, 0), 128)
    inside = pad.crop((1, 1, mask.width + 1, mask.height + 1)).point(lambda v: 255 if v != 128 else 0)
    return ImageChops.lighter(mask, inside)

def place(mask, height):
    # Siluet diperbesar ke tinggi tertentu, berdiri di dasar kanvas kerja (ruang untuk cahaya).
    w = max(1, round(mask.width * height / mask.height))
    big = mask.resize((w, height), Image.LANCZOS)
    canvas = Image.new('L', (WORK, WORK), 0)
    canvas.paste(big, ((WORK - w) // 2, WORK - 30 - height))
    return canvas

def gradient(mask, stops):
    # stops: (t, rgb) dengan t=0 ujung atas api, t=1 dasar.
    left, top, right, bottom = mask.getbbox()
    im = Image.new('RGB', (WORK, WORK))
    for y in range(WORK):
        t = min(1.0, max(0.0, (y - top) / max(1, bottom - top)))
        for (t0, c0), (t1, c1) in zip(stops, stops[1:]):
            if t0 <= t <= t1:
                k = (t - t0) / max(1e-6, t1 - t0)
                color = tuple(int(c0[i] + (c1[i] - c0[i]) * k) for i in range(3))
                break
        im.paste(color, (0, y, WORK, y + 1))
    return im

def layer(color, alpha):
    im = Image.new('RGBA', (WORK, WORK), color + (0,))
    im.putalpha(alpha)
    return im

def scale_alpha(mask, k):
    return mask.point(lambda a: min(255, int(a * k)))

def token(mask, stops, glow, glow_alpha, glow_blur, core):
    out = Image.new('RGBA', (WORK, WORK))
    # Cahaya: siluet dilebarkan lalu dikaburkan.
    halo = mask.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(glow_blur))
    out.alpha_composite(layer(glow, scale_alpha(halo, glow_alpha)))
    # Garis gelap tipis supaya bentuk terbaca di atas slot gelap.
    edge = mask.filter(ImageFilter.MaxFilter(7))
    out.alpha_composite(layer((70, 24, 12), scale_alpha(edge, 0.55)))
    body = gradient(mask, stops).convert('RGBA')
    body.putalpha(mask)
    out.alpha_composite(body)
    # Inti panas: siluet dikikis, dikaburkan, paling kuat di bagian bawah.
    inner = mask.filter(ImageFilter.MinFilter(15)).filter(ImageFilter.GaussianBlur(7))
    left, top, right, bottom = mask.getbbox()
    ramp = Image.new('L', (WORK, WORK))
    for y in range(WORK):
        t = min(1.0, max(0.0, (y - top) / max(1, bottom - top)))
        ramp.paste(int(255 * t ** 1.4), (0, y, WORK, y + 1))
    out.alpha_composite(layer(core, scale_alpha(ImageChops.multiply(inner, ramp), 0.9)))
    return out.resize((SIZE, SIZE), Image.LANCZOS)

def empty(mask):
    out = Image.new('RGBA', (WORK, WORK))
    ring = mask.filter(ImageFilter.MaxFilter(9))
    out.alpha_composite(layer((140, 132, 132), scale_alpha(ring, 0.7)))
    out.alpha_composite(layer((52, 50, 60), scale_alpha(mask, 0.94)))
    return out.resize((SIZE, SIZE), Image.LANCZOS)

def save(im, name):
    im.save(OUT + name + '.png'); print(name, im.size)

spark = place(silhouette('Torch', crop_flame=True), 150)
flame = place(silhouette('Fire 2'), 192)
blaze = place(silhouette('Fire 1'), 196)
glow = place(fill_holes(silhouette('Drop Water or Blood')), 192)

save(token(spark, [(0, (255, 226, 150)), (0.6, (255, 240, 190)), (1, (255, 250, 228))],
           (255, 226, 150), 0.75, 16, (255, 255, 240)), 'wn_token_spark')
save(token(flame, [(0, (226, 78, 36)), (0.45, (246, 140, 50)), (1, (255, 214, 120))],
           (255, 150, 60), 0.7, 18, (255, 246, 200)), 'wn_token_flame')
save(token(blaze, [(0, (186, 40, 44)), (0.4, (234, 92, 44)), (0.8, (250, 170, 70)), (1, (255, 222, 140))],
           (255, 110, 60), 0.95, 18, (255, 240, 190)), 'wn_token_blaze')
save(token(glow, [(0, (238, 168, 58)), (0.5, (255, 210, 104)), (1, (255, 244, 204))],
           (255, 204, 96), 0.7, 16, (255, 252, 232)), 'wn_token_glow')
save(empty(glow), 'wn_token_glow_empty')
save(empty(flame), 'wn_token_flame_empty')
