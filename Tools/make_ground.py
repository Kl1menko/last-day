"""Packs ten photo-scanned materials from Poly Haven (CC0) into two sheets for Assets/Shaders/Ground.shader.

python3 -I Tools/make_ground.py <folder> [more folders]
Every folder holds <name>_Diffuse.jpg, <name>_nor_gl.jpg, <name>_arm.jpg or the same without the name in a folder <name>.
Ground_Color: colour. Ground_Surface: R, G normal, B occlusion. Five columns, two rows; Unity cuts them into arrays.
Prints the mean brightness (linear), which the shader needs.
"""
import site
import sys
from pathlib import Path

sys.path.append(site.getusersitepackages())
import numpy as np
from PIL import Image

LAYERS = "leafy_grass farm_furrows brown_mud_leaves_01 dirt_floor rocky_trail rock_face_03 sparse_grass withered_grass aerial_grass_rock cliff_side".split()
SIZE, COLUMNS = 1024, 5
OUT = Path("Assets/Textures/Ground")


def load(layer, kind):
    path = next(p for folder in sys.argv[1:] for p in (Path(folder) / f"{layer}_{kind}.jpg", Path(folder) / layer / f"{kind}.jpg") if p.exists())
    image = np.asarray(Image.open(path).convert("RGB"), np.float32)
    if layer == "farm_furrows":
        # The scan has bare strips at both ends of the furrows: take the middle and fade its end into its beginning.
        left, width, fade = 430, 1000, 180
        part = image[:, left : left + width].copy()
        mix = np.linspace(0, 1, fade, dtype=np.float32)[None, :, None]
        part[:, :fade] = part[:, :fade] * mix + image[:, left + width : left + width + fade] * (1 - mix)
        image = part
    return np.asarray(Image.fromarray(image.astype(np.uint8)).resize((SIZE, SIZE), Image.LANCZOS), np.float32)


color, surface = (np.zeros((SIZE * 2, SIZE * COLUMNS, 3), np.uint8) for _ in range(2))
for i, layer in enumerate(LAYERS):
    place = (slice(i // COLUMNS * SIZE, (i // COLUMNS + 1) * SIZE), slice(i % COLUMNS * SIZE, (i % COLUMNS + 1) * SIZE))
    diffuse, normal, arm = (load(layer, kind) for kind in ("Diffuse", "nor_gl", "arm"))
    color[place] = diffuse
    surface[place] = np.dstack([normal[..., 0], normal[..., 1], arm[..., 0]])
    mean = ((diffuse / 255) ** 2.2).mean((0, 1))
    print(i, layer, round(float(mean @ [0.2126, 0.7152, 0.0722]), 3))
OUT.mkdir(parents=True, exist_ok=True)
Image.fromarray(color).save(OUT / "Ground_Color.jpg", quality=93, subsampling=0)
Image.fromarray(surface).save(OUT / "Ground_Surface.jpg", quality=93, subsampling=0)
