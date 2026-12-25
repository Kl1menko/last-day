"""Draws the dirt and the starburst of the camera lens into Assets/Textures. Needs numpy and Pillow.

Run from the project folder: python3 Tools/make_lens.py
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

OUT = Path("Assets/Textures")
rng = np.random.default_rng(34)


def save(name, picture):
    Image.fromarray((np.clip(picture, 0, 1) * 255).astype(np.uint8)).save(OUT / name)


def dirt(width=1024, height=576):
    y, x = np.mgrid[0:height, 0:width]
    picture = np.zeros((height, width))

    def spot(size, light, rim):
        cx, cy = rng.uniform(0, width), rng.uniform(0, height)
        away = np.hypot(x - cx, (y - cy) * rng.uniform(0.85, 1.15)) / size
        edge = np.clip((1 - away) * size / 2.5, 0, 1)
        return light * edge * (1 - rim + rim * np.clip(away, 0, 1) ** 4)

    for _ in range(46):
        picture += spot(rng.uniform(14, 52), rng.uniform(0.04, 0.16), 0.55)
    for _ in range(420):
        picture += spot(rng.uniform(1.2, 5), rng.uniform(0.1, 0.5), 0)
    # Wiped smears and thin scratches.
    grain = Image.fromarray((rng.random((height, width)) * 255).astype(np.uint8)).resize((width * 5, height)).filter(ImageFilter.GaussianBlur(5)).crop((0, 0, width, height))
    smear = np.asarray(grain, float) / 255
    picture += np.clip((smear - smear.mean()) / smear.std() * 0.035, 0, 1)
    for _ in range(26):
        cx, cy, turn = rng.uniform(0, width), rng.uniform(0, height), rng.uniform(0, np.pi)
        along = (x - cx) * np.cos(turn) + (y - cy) * np.sin(turn)
        across = -(x - cx) * np.sin(turn) + (y - cy) * np.cos(turn) + along ** 2 * rng.uniform(-0.0012, 0.0012)
        picture += rng.uniform(0.08, 0.25) * np.exp(-across ** 2) * np.exp(-(along / rng.uniform(20, 90)) ** 4)
    tint = np.array([1.0, 0.97, 0.92])
    save("LensDirt.png", picture[..., None] * tint)


def starburst(size=512):
    y, x = np.mgrid[0:size, 0:size] / (size - 1) * 2 - 1
    away, turn = np.hypot(x, y), np.arctan2(y, x)
    picture = np.zeros((size, size))
    for i in range(14):
        # Seven blades of the iris make fourteen rays.
        angle = i * np.pi / 7 + 0.2
        side = np.abs(np.angle(np.exp(1j * (turn - angle)))) * away
        length = rng.uniform(0.55, 1)
        picture += np.exp(-(side / 0.007) ** 1.3) * np.clip(1 - away / length, 0, 1) ** 1.8 * 0.8
    for _ in range(110):
        angle, length = rng.uniform(-np.pi, np.pi), rng.uniform(0.2, 0.6)
        side = np.abs(np.angle(np.exp(1j * (turn - angle)))) * away
        picture += np.exp(-(side / 0.004) ** 1.3) * np.clip(1 - away / length, 0, 1) ** 2 * 0.18
    save("Starburst.png", np.repeat(picture[..., None], 3, 2))


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    dirt()
    starburst()
