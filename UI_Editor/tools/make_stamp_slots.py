"""Draw the walk-stamp card pieces: an empty slot and the inked stamp that lands in it.

- stamp_slot.png : brown dashed ink circle on transparent, a faint paw print inside
- stamp_mark.png : orange-red rubber-stamp paw in a ring, with worn, uneven ink

Writes both to assets/sprites and copies them to Unity's Resources/BakeUI.

Run:  python -I make_stamp_slots.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

EDITOR = Path(__file__).resolve().parents[1]
SPRITES = EDITOR / "assets" / "sprites"
BAKE_UI = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI"
N, SS = 256, 4
INK = (139, 90, 53)
RED = (214, 82, 48)

ys, xs = (np.mgrid[0:N * SS, 0:N * SS].astype(np.float32) / SS) - N / 2


def rot(x, y, deg):
    a = np.radians(deg)
    return x * np.cos(a) - y * np.sin(a), x * np.sin(a) + y * np.cos(a)


def ellipse(x, y, cx, cy, rx, ry, deg=0.0):
    u, v = rot(x - cx, y - cy, -deg)
    return (u / rx) ** 2 + (v / ry) ** 2 <= 1


def paw(x, y, s):
    """Paw print centred a little below the middle, s = overall size."""
    m = ellipse(x, y, 0, 0.22 * s, 0.34 * s, 0.27 * s)
    m |= ellipse(x, y, -0.2 * s, 0.32 * s, 0.17 * s, 0.15 * s) | ellipse(x, y, 0.2 * s, 0.32 * s, 0.17 * s, 0.15 * s)
    for cx, cy, d in [(-0.4, -0.12, -25), (-0.15, -0.36, -8), (0.15, -0.36, 8), (0.4, -0.12, 25)]:
        m |= ellipse(x, y, cx * s, cy * s, 0.12 * s, 0.155 * s, d)
    return m


def box(a, r, axis):
    pad = [(0, 0), (0, 0)]
    pad[axis] = (r + 1, r)
    c = np.cumsum(np.pad(a, pad, mode="edge"), axis=axis)
    return (np.take(c, np.arange(2 * r + 1, c.shape[axis]), axis=axis) - np.take(c, np.arange(0, c.shape[axis] - 2 * r - 1), axis=axis)) / (2 * r + 1)


def blur(a, r):
    for _ in range(3):
        a = box(box(a, r, 0), r, 1)
    return a


def save(alpha, colour, name):
    img = np.zeros((N * SS, N * SS, 4), np.float32)
    img[..., :3] = colour
    img[..., 3] = np.clip(alpha, 0, 1) * 255
    out = Image.fromarray(img.astype(np.uint8), "RGBA").resize((N, N), Image.LANCZOS)
    out.save(SPRITES / name, optimize=True)
    out.save(BAKE_UI / name, optimize=True)
    print("wrote", name, out.size)


r = np.sqrt(xs ** 2 + ys ** 2)
ang = np.arctan2(ys, xs)

# empty slot: dashed ring (rounded dashes) + faint paw
R, LINE = 104, 6.5
ring = np.abs(r - R) <= LINE / 2
dashes = 26
phase = (ang / (2 * np.pi) * dashes) % 1.0
slot = (ring & (phase < 0.6)).astype(np.float32) * 0.85
slot = np.maximum(slot, paw(xs, ys, 120).astype(np.float32) * 0.16)
save(slot, INK, "stamp_slot.png")

# inked stamp: double ring + paw, slightly tilted, with uneven pressure and worn speckles
rng = np.random.default_rng(3)
x2, y2 = rot(xs, ys, -12)
r2 = np.sqrt(x2 ** 2 + y2 ** 2)
shape = (np.abs(r2 - 100) <= 7) | (np.abs(r2 - 84) <= 2.6) | paw(x2, y2, 128)
press = 0.82 + 0.18 * np.clip(blur(rng.normal(0, 1, shape.shape).astype(np.float32), 40) * 6, -1, 1)
speckle = blur(rng.random(shape.shape).astype(np.float32), 3)
worn = speckle > np.quantile(speckle, 0.13)
edge = blur(shape.astype(np.float32), 3)              # ink spreads a hair at the edges
mark = np.clip(edge * 1.6 - 0.3, 0, 1) * worn * press
save(mark, RED, "stamp_mark.png")
