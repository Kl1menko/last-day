"""Composes branches from scanned leaves, twigs and bark of Poly Haven (CC0) into one sheet for the trees.

python3 -I Tools/make_foliage.py <folder with the scans> <where to write Foliage.png>
Sheet 2048x2048: four branches of 1024x896 growing upwards (broad leaves, small leaves | spruce, pine),
below them four strips of bark 512x256 with the trunk lying along them (poplar, birch, spruce, pine).
"""
import math
import random
import site
import sys

sys.path.append(site.getusersitepackages())
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SOURCE, TARGET = sys.argv[1] + "/", sys.argv[2]
W, H = 1024, 896
dice = random.Random(11)
# Leaves on the scan: middle, half length, half width, turn in degrees; for a sheet 700 pixels wide.
LEAVES = [(80, 67, 40, 26, 20), (72, 163, 50, 30, -18), (92, 255, 49, 28, -10), (83, 348, 40, 24, -5), (80, 450, 50, 29, -20), (103, 542, 52, 29, -12), (91, 634, 37, 24, -5),
          (206, 222, 35, 24, 20), (222, 319, 52, 30, 5), (235, 405, 51, 31, -3), (238, 562, 50, 28, 0), (247, 650, 48, 30, -5), (437, 228, 39, 25, 15), (437, 330, 41, 26, 3)]


def scan(name):
    color = np.asarray(Image.open(f"{SOURCE}{name}_diff_2k.jpg").convert("RGB"), np.float32)
    alpha = np.asarray(Image.open(f"{SOURCE}{name}_alpha_2k.png"), np.float32)
    alpha = alpha[..., 0] if alpha.ndim == 3 else alpha
    # Relief of the scan goes into the colour: slopes a little darker. The trees are too small for a normal map.
    facing = np.asarray(Image.open(f"{SOURCE}{name}_nor_gl_2k.jpg").convert("RGB"), np.float32)[..., 2:3] / 255 * 2 - 1
    color = color * (0.62 + 0.38 * np.clip(facing, 0, 1))
    return Image.fromarray(np.dstack([color, alpha / alpha.max() * 255]).clip(0, 255).astype(np.uint8), "RGBA")


def cut_leaf(sheet, x, y, a, b, turn):
    k = sheet.width / 700
    box = sheet.crop([int(v * k) for v in (x - 62, y - 62, x + 62, y + 62)]).rotate(turn, Image.BICUBIC)
    mask = Image.new("L", box.size); m = ImageDraw.Draw(mask); c = box.width / 2
    m.polygon([(c + math.cos(t) * a * k, c + math.sin(t) * b * k * (1 - 0.12 * math.cos(t))) for t in (i * math.pi / 24 for i in range(48))], fill=255)
    box.putalpha(Image.fromarray(np.minimum(np.asarray(mask), np.asarray(box)[..., 3])))
    # The stalk is on the right: turn it down and cut close.
    return box.crop((int(c - a * k), int(c - b * k * 1.1), int(c + a * k), int(c + b * k * 1.1))).rotate(-90, expand=True, resample=Image.BICUBIC)


def toned(image, light, tint=(1, 1, 1)):
    pixels = np.asarray(image, np.float32).copy()
    pixels[..., :3] *= np.array(tint) * light
    return Image.fromarray(pixels.clip(0, 255).astype(np.uint8), "RGBA")


def plant(canvas, piece, x, y, angle, length):
    """Puts a piece so that the middle of its lower edge stands at x, y and it points along the angle (90 is up)."""
    piece = piece.resize((max(2, int(piece.width * length / piece.height)), int(length)), Image.LANCZOS)
    big = Image.new("RGBA", (piece.width, piece.height * 2)); big.paste(piece, (0, 0))
    big = big.rotate(angle - 90, expand=True, resample=Image.BICUBIC)
    overlay(canvas, big, int(x - big.width / 2), int(y - big.height / 2))


def overlay(canvas, piece, x, y):
    left, top = max(0, -x), max(0, -y)
    right, bottom = min(piece.width, canvas.width - x), min(piece.height, canvas.height - y)
    if right > left and bottom > top: canvas.alpha_composite(piece.crop((left, top, right, bottom)), (x + left, y + top))


def twigs(count, spread, reach):
    """Thin branches from the foot of the picture: points from foot to end with their angle."""
    lines = []
    for i in range(count):
        t = i / (count - 1); side = -1 if i % 2 else 1
        y = H * (0.95 - 0.50 * t); angle = 90 + side * spread * (1 - 0.55 * t) * dice.uniform(0.75, 1.15)
        length = reach * (0.62 + 0.38 * math.sin(math.pi * min(1, t + 0.25))) * dice.uniform(0.85, 1.1)
        lines.append((W / 2 + dice.uniform(-6, 6), y, angle, length))
    lines.append((W / 2, H * 0.97, 90, H * 0.72))
    return lines


def broadleaf(leaves, lines, step, size, tint):
    canvas = Image.new("RGBA", (W, H)); wood = ImageDraw.Draw(canvas); places = []
    for x, y, angle, length in lines:
        a = math.radians(angle); ex, ey = x + math.cos(a) * length, y - math.sin(a) * length
        wood.line([(x, y), (ex, ey)], fill=(74, 58, 42, 255), width=5)
        for i in range(int(length / step)):
            t = (i + 0.7) * step / length
            if t > 0.18: places.append((x + (ex - x) * t, y + (ey - y) * t, angle + (-1 if i % 2 else 1) * dice.uniform(25, 85)))
        places.append((ex, ey, angle))
    dice.shuffle(places)
    for i, (x, y, angle) in enumerate(places):
        # Leaves laid later lie higher and catch more light.
        light = 0.62 + 0.55 * i / len(places)
        plant(canvas, toned(dice.choice(leaves), light * dice.uniform(0.88, 1.1), tint), x, y, angle, size * dice.uniform(0.75, 1.15))
    return canvas


def conifer(pieces, lines, step, size, tint, open_angle):
    canvas = Image.new("RGBA", (W, H)); wood = ImageDraw.Draw(canvas); places = []
    for x, y, angle, length in lines:
        a = math.radians(angle); ex, ey = x + math.cos(a) * length, y - math.sin(a) * length
        wood.line([(x, y), (ex, ey)], fill=(70, 52, 38, 255), width=8)
        for i in range(int(length / step)):
            t = i * step / length
            places.append((x + (ex - x) * t, y + (ey - y) * t, angle + (-1 if i % 2 else 1) * dice.uniform(*open_angle), 1 - 0.45 * t))
        places.append((ex - math.cos(a) * size * 0.6, ey + math.sin(a) * size * 0.6, angle, 1))
    for i, (x, y, angle, k) in enumerate(places):
        plant(canvas, toned(dice.choice(pieces), dice.uniform(0.75, 1.25), tint), x, y, angle, size * k * dice.uniform(0.85, 1.15))
    return canvas


def bleed(sheet):
    """Fills the empty pixels with the colour of their neighbours, or the leaves get dark rims far away."""
    pixels = np.asarray(sheet, np.float32); alpha = pixels[..., 3:] / 255
    color, weight = pixels[..., :3] * alpha, alpha.copy()
    filled, known = pixels[..., :3].copy(), alpha > 0.5
    for radius in (2, 6, 18, 60):
        blur = lambda a: np.asarray(Image.fromarray(a.clip(0, 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(radius)), np.float32)
        c, w = blur(color), blur(np.repeat(weight * 255, 3, 2)) / 255
        fill = c / np.maximum(w, 1e-3); take = (~known) & (w[..., :1] > 0.02)
        filled = np.where(take, fill, filled); known = known | take
    return Image.fromarray(np.dstack([filled.clip(0, 255), pixels[..., 3]]).astype(np.uint8), "RGBA")


def bark(name, tint):
    image = Image.open(f"{SOURCE}{name}_diff_1k.jpg").convert("RGB")
    return toned(image.crop((0, 0, 1024, 512)).rotate(0).resize((512, 256), Image.LANCZOS).convert("RGBA"), 1, tint)


def birch_bark():
    image = Image.new("RGB", (512, 256), (196, 192, 182)); d = ImageDraw.Draw(image)
    for _ in range(420):
        x, y, long = dice.uniform(0, 512), dice.uniform(0, 256), dice.uniform(5, 46)
        shade = dice.choice(((60, 54, 50), (120, 113, 105), (150, 142, 132), (214, 211, 203)))
        d.line([(x, y), (x + dice.uniform(-2, 2), y + long)], fill=shade, width=dice.choice((1, 1, 2, 3)))
    for _ in range(9):
        x, y = dice.uniform(60, 500), dice.uniform(20, 230); d.ellipse([x - 9, y - 16, x + 9, y + 16], fill=(42, 38, 36))
    d.rectangle([0, 0, 40, 256], fill=(66, 58, 52))
    return image.filter(ImageFilter.GaussianBlur(0.8)).convert("RGBA")


leaf_sheet, fir, pine = scan("tree_small_02_leaves"), scan("fir_tree_01_twig"), scan("pine_tree_01_twig")
leaves = [cut_leaf(leaf_sheet, *leaf) for leaf in LEAVES]
k = 2048 / 700
part = lambda sheet, *box: sheet.crop([int(v * k) for v in box])
sprigs = [part(fir, 212, 276, 452, 546), part(fir, 455, 25, 660, 262), part(fir, 440, 312, 668, 582), part(fir, 130, 28, 300, 220)]
tuft = part(pine, 22, 22, 158, 312)
# The scan has scraps of other pieces around the twig: keep only its outline.
outline = Image.new("L", tuft.size); ImageDraw.Draw(outline).polygon([(x * k, y * k) for x, y in ((2, 25), (40, 4), (100, 4), (133, 30), (128, 110), (104, 190), (88, 235), (84, 289), (66, 289), (64, 235), (30, 200), (2, 130))], fill=255)
tuft.putalpha(Image.fromarray(np.minimum(np.asarray(outline), np.asarray(tuft)[..., 3])))
sheet = Image.new("RGBA", (2048, 2048))
for i, branch in enumerate((
        broadleaf(leaves, twigs(11, 48, 430), 27, 104, (1.02, 1.0, 0.72)),
        broadleaf(leaves, twigs(13, 62, 470), 22, 74, (1.22, 1.12, 0.74)),
        conifer(sprigs, twigs(13, 62, 470), 46, 190, (0.92, 1.0, 0.86), (35, 60)),
        conifer([tuft], twigs(9, 58, 440), 60, 240, (0.95, 1.08, 0.80), (15, 50)))):
    sheet.paste(branch, (i % 2 * W, i // 2 * H))
sheet = bleed(sheet)
for i, strip in enumerate((bark("bark_willow", (1.25, 1.4, 1.5)), birch_bark(), bark("pine_bark", (0.8, 0.78, 0.76)), bark("pine_bark", (1.0, 0.86, 0.74)))): sheet.paste(strip, (i * 512, H * 2))
sheet.save(TARGET)
alpha = np.asarray(sheet)[..., 3]
print("cover", [round(float((alpha[i // 2 * H:(i // 2 + 1) * H, i % 2 * W:(i % 2 + 1) * W] > 110).mean()), 2) for i in range(4)])
