"""Kit UI v3: mengganti kotak navy kit v2 dengan seni paket E:\\WHITE.

- wn_button (+hover/pressed/disabled): pelat runcing heroicui el_19_02
  (isi cokelat gelap, rim perunggu); varian hover/pressed/disabled
  diwarnai ulang dari pelat yang sama.
- wn_panel, wn_tooltip: bingkai perunggu berpaku heroicui el_23_02 di atas
  isi gelap hangat (bukan navy).
- wn_slot: bingkai batu fantasygui slot_04 dengan isi gelap.
- wn_chip, wn_rim: versi kit v2 dari fantasygui (button_10_bg/button_09_frame).
- wn_plate(_lit), wn_banner: strip fantasygui text_bg_01 diwarnai gelap/amber;
  wn_banner_red: text_bg_04. wn_divider: heroicui el_21. wn_arrow_*: fantasygui
  button_07. Jurnal: kertas fantasygui bg_01, pita penanda banner_01_01.
Semua bentuk dari paket (permintaan 22 Okt: bukan aset buatan sendiri);
isi gelap panel/slot hanya warna latar di balik bingkai paket.

File ditimpa di tempat (GUID tetap); border 9-slice diatur
MedievalUIInstaller.BuildTheme (bridge build-ui-theme). Kit v2 lama
disalin ke Source~/kit_v2_backup sebelum ditimpa.
"""
import os, shutil, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
SPRITES = os.path.join(HERE, '..', 'Sprites')
WHITE = sys.argv[1] if len(sys.argv) > 1 else 'E:/WHITE/UI'
HEROIC = os.path.join(WHITE, 'heroicui', 'Heroic_UI_png')
FANTASY = os.path.join(WHITE, 'fantasygui', 'fantasy_gui_png')

NAMES = ['wn_button', 'wn_button_hover', 'wn_button_pressed', 'wn_button_disabled',
         'wn_panel', 'wn_tooltip', 'wn_slot', 'wn_chip', 'wn_rim', 'wn_banner', 'wn_banner_red',
         'wn_divider', 'wn_arrow_left', 'wn_arrow_right', 'wn_arrow_up', 'wn_arrow_down']


def load(path):
    return Image.open(path).convert('RGBA')


def scaled(img, height):
    w = round(img.width * height / img.height)
    return img.resize((w, height), Image.LANCZOS)


def rgba(img):
    return np.asarray(img, np.float32)


def save(arr, name):
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), 'RGBA').save(os.path.join(SPRITES, name + '.png'))


def lum(a):
    return a[..., 0] * 0.3 + a[..., 1] * 0.59 + a[..., 2] * 0.11


# -------------------
# Tombol: pelat runcing
# -------------------
def buttons():
    plate = rgba(scaled(load(os.path.join(HEROIC, 'el_19_02.png')), 64))
    alpha = plate[..., 3]
    # Isi pelat gelap (lum < 60), sisanya rim perunggu.
    inner = ((lum(plate) < 60) & (alpha > 200)).astype(np.float32)
    inner = np.asarray(Image.fromarray((inner * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8)), np.float32) / 255
    h, w = alpha.shape
    xs = np.linspace(0, 1, w)[None, :].repeat(h, 0)
    ys = np.linspace(0, 1, h)[:, None].repeat(w, 1)

    def recolor(fill, rim_gain):
        out = plate.copy()
        rim = 1 - inner
        for c in range(3):
            out[..., c] = plate[..., c] * rim_gain * rim + fill[..., c] * inner
        return out

    # Normal: cokelat gelap dengan kilau tipis di atas.
    base = np.stack([30 + 14 * (1 - ys), 25 + 11 * (1 - ys), 20 + 8 * (1 - ys)], -1)
    save(recolor(base, 1.0), 'wn_button')

    # Hover: amber hangat memudar ke kanan, rim lebih terang.
    glow = np.clip(1.15 - xs * 1.1, 0.15, 1) * (0.75 + 0.25 * (1 - ys))
    hover = np.stack([40 + 130 * glow, 32 + 95 * glow, 22 + 45 * glow], -1)
    save(recolor(hover, 1.25), 'wn_button_hover')

    # Pressed: isi lebih gelap, rim keemasan.
    pressed = np.stack([22 + 8 * ys, 18 + 6 * ys, 14 + 4 * ys], -1)
    out = recolor(pressed, 1.0)
    rim = 1 - inner
    out[..., 0] = out[..., 0] * (1 - rim) + np.clip(plate[..., 0] * 1.1 + 8, 0, 255) * rim
    out[..., 1] = out[..., 1] * (1 - rim) + np.clip(plate[..., 1] * 1.04 + 4, 0, 255) * rim
    out[..., 2] = out[..., 2] * (1 - rim) + plate[..., 2] * 0.9 * rim
    save(out, 'wn_button_pressed')

    # Disabled: abu-abu, sedikit transparan.
    gray = lum(recolor(base, 0.75))[..., None].repeat(3, -1)
    disabled = np.concatenate([gray, (alpha * 0.85)[..., None]], -1)
    save(disabled, 'wn_button_disabled')
    return w, h


# -------------------
# Panel dan tooltip: bingkai perunggu berpaku
# -------------------
def framed(source, scale, name, inset):
    frame = load(source)
    frame = frame.resize((round(frame.width * scale), round(frame.height * scale)), Image.LANCZOS)
    w, h = frame.size
    rng = np.random.default_rng(5)
    ys = np.linspace(0, 1, h)[:, None].repeat(w, 1)
    noise = np.asarray(Image.fromarray((rng.random((h // 4 + 1, w // 4 + 1)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255 - 0.5
    fill = np.zeros((h, w, 4), np.float32)
    fill[..., 0] = 32 - 14 * ys + noise * 5
    fill[..., 1] = 27 - 12 * ys + noise * 4
    fill[..., 2] = 22 - 10 * ys + noise * 3
    mask = Image.new('L', (w, h), 0)
    ImageDraw.Draw(mask).rectangle((inset, inset, w - 1 - inset, h - 1 - inset), fill=255)
    fill[..., 3] = np.asarray(mask, np.float32) * 0.93
    under = Image.fromarray(np.clip(fill, 0, 255).astype(np.uint8), 'RGBA')
    under.alpha_composite(frame)
    under.save(os.path.join(SPRITES, name + '.png'))
    return w, h


# -------------------
# Slot: bingkai batu
# -------------------
def slot():
    frame = load(os.path.join(FANTASY, 'slot_04.png')).resize((112, 113), Image.LANCZOS)
    w, h = frame.size
    under = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(under).rectangle((3, 3, w - 4, h - 4), fill=(24, 20, 17, 235))
    under.alpha_composite(frame)
    under.save(os.path.join(SPRITES, 'wn_slot.png'))
    return w, h


# -------------------
# Chip dan rim: kembali ke versi kit v2 dari fantasygui (button_10_bg / button_09_frame)
# -------------------
def chips():
    backup = os.path.join(HERE, 'kit_v2_backup')
    for name in ('wn_chip', 'wn_rim'):
        shutil.copy2(os.path.join(backup, name + '.png'), os.path.join(SPRITES, name + '.png'))


# -------------------
# Pita (kartu HP battle, baris jurnal, banner): strip fantasygui text_bg_01/04
# -------------------
def strip(source, size, dark, light, curve=1.5):
    """Strip paket diwarnai ulang: bagian terang (tepi sobek) -> light, sisanya -> dark."""
    img = rgba(load(os.path.join(FANTASY, source)).resize(size, Image.LANCZOS))
    t = np.clip((lum(img) - 150) / 90, 0, 1) ** curve
    out = img.copy()
    for c in range(3):
        out[..., c] = dark[c] + (light[c] - dark[c]) * t
    return out


def plates():
    save(strip('text_bg_01.png', (360, 80), (30, 25, 20), (150, 116, 68)), 'wn_plate')
    save(strip('text_bg_01.png', (360, 80), (96, 70, 36), (226, 184, 112), 1.0), 'wn_plate_lit')


def banners():
    save(strip('text_bg_01.png', (640, 84), (24, 20, 16), (168, 132, 78)), 'wn_banner')
    red = rgba(load(os.path.join(FANTASY, 'text_bg_04.png')).resize((640, 84), Image.LANCZOS))
    red[..., :3] *= 0.72
    save(red, 'wn_banner_red')


# -------------------
# Garis pemisah: heroicui el_21; panah: fantasygui button_07
# -------------------
def divider():
    line = load(os.path.join(HEROIC, 'el_21.png')).resize((320, 8), Image.LANCZOS)
    canvas = Image.new('RGBA', (320, 12), (0, 0, 0, 0))
    canvas.alpha_composite(line, (0, 2))
    canvas.save(os.path.join(SPRITES, 'wn_divider.png'))


def arrows():
    tri = load(os.path.join(FANTASY, 'button_07.png'))
    tri = tri.resize((round(tri.width * 56 / tri.height), 56), Image.LANCZOS)
    left = Image.new('RGBA', (72, 72), (0, 0, 0, 0))
    left.alpha_composite(tri, ((72 - tri.width) // 2, 8))
    left.save(os.path.join(SPRITES, 'wn_arrow_left.png'))
    left.transpose(Image.FLIP_LEFT_RIGHT).save(os.path.join(SPRITES, 'wn_arrow_right.png'))
    left.rotate(-90).save(os.path.join(SPRITES, 'wn_arrow_up.png'))
    left.rotate(90).save(os.path.join(SPRITES, 'wn_arrow_down.png'))


# -------------------
# Jurnal: kertas fantasygui bg_01, pita penanda fantasygui banner_01_01
# -------------------
def journal():
    resources = os.path.join(HERE, '..', '..', '..', 'Resources', 'UI')
    shutil.copy2(os.path.join(FANTASY, 'bg_01.png'), os.path.join(resources, 'Journal_Page.png'))
    ribbon = load(os.path.join(FANTASY, 'banner_01_01.png'))
    ribbon.resize((ribbon.width // 2, ribbon.height // 2), Image.LANCZOS).save(os.path.join(resources, 'Journal_Ribbon.png'))


def main():
    backup = os.path.join(HERE, 'kit_v2_backup')
    os.makedirs(backup, exist_ok=True)
    for name in NAMES:
        if not os.path.exists(os.path.join(backup, name + '.png')):
            shutil.copy2(os.path.join(SPRITES, name + '.png'), backup)
    print('button', buttons())
    print('panel', framed(os.path.join(HEROIC, 'el_23_02.png'), 0.62, 'wn_panel', 6))
    print('tooltip', framed(os.path.join(HEROIC, 'el_23_02.png'), 0.4, 'wn_tooltip', 4))
    print('slot', slot())
    chips()
    plates()
    banners()
    divider()
    arrows()
    journal()
    print('chip/rim, plate, banner, divider, arrows, journal: dari paket')


if __name__ == '__main__':
    main()
