"""Cut the walk-stamp game pieces out of the 산책도장 panel (assets/sprites/stamp.png) so the game
can use the layout editor's art and still show a random arrow sequence.

- stamp_note_panel.png       : the panel as-is (the editor's "산책 도장" image layer)
- stamp_note_key_green.png   : a green key with its arrow painted out
- stamp_note_key_orange.png  : the orange (current) key with its arrow painted out
- stamp_note_arrow_green.png : the green key's arrow alone, pointing up, on a key-sized canvas
- stamp_note_arrow_orange.png: the orange key's arrow alone, pointing up, on a key-sized canvas

The panel's keys sit at x = KEY_LEFTS, y = KEY_TOP (panel px, 70x71). Pieces are cropped with
MARGIN px around the key so they fully cover the baked keys when drawn on top.

Writes everything to Unity's Resources/BakeUI.

Run:  uv run --no-project --with opencv-python-headless python -I make_stamp_keys.py
"""
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

EDITOR = Path(__file__).resolve().parents[1]
PANEL = EDITOR / "assets" / "sprites" / "stamp.png"
BAKE_UI = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI"
KEY_LEFTS, KEY_TOP, KEY_W, KEY_H, MARGIN = (104, 207, 310, 412, 515), 397, 70, 71, 3

panel = Image.open(PANEL).convert("RGBA")
panel.save(BAKE_UI / "stamp_note_panel.png", optimize=True)


def key_crop(index):
    x, y = KEY_LEFTS[index] - MARGIN, KEY_TOP - MARGIN
    return np.array(panel.crop((x, y, x + KEY_W + MARGIN * 2, y + KEY_H + MARGIN * 2)))


def arrow_mask(key):
    """Arrow = clearly darker than the key face, inside the face (away from the outline)."""
    rgb = key[..., :3].astype(np.float32)
    lum = rgb.mean(axis=2)
    h, w = lum.shape
    inner = np.zeros_like(lum, bool)
    inner[MARGIN + 9:h - MARGIN - 9, MARGIN + 9:w - MARGIN - 9] = True
    face = np.median(lum[inner])
    mask = (inner & (lum < face - 28)).astype(np.uint8)
    # close gaps inside the arrow (its lighter fill) and grow a little over the soft edge
    mask = cv2.morphologyEx(mask, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    # only the arrow itself: the biggest blob, filled in, grown over its light embossed rim
    contours, _ = cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    filled = np.zeros_like(mask)
    cv2.drawContours(filled, [max(contours, key=cv2.contourArea)], -1, 1, cv2.FILLED)
    return cv2.dilate(filled, np.ones((5, 5), np.uint8)) & inner.astype(np.uint8)


def split(index, rotate, name):
    key = key_crop(index)
    mask = arrow_mask(key)
    bgr = cv2.cvtColor(key[..., :3], cv2.COLOR_RGB2BGR)
    blank = cv2.cvtColor(cv2.inpaint(bgr, mask * 255, 6, cv2.INPAINT_TELEA), cv2.COLOR_BGR2RGB)
    # keep the face's grain: add back a bit of noise borrowed from the untouched face
    rng = np.random.default_rng(index)
    grain = rng.normal(0, 3.5, blank.shape)
    blank = np.where(mask[..., None] > 0, np.clip(blank + grain, 0, 255), blank).astype(np.uint8)
    Image.fromarray(np.dstack([blank, key[..., 3]]), "RGBA").save(BAKE_UI / f"stamp_note_key_{name}.png", optimize=True)

    soft = cv2.GaussianBlur(mask.astype(np.float32), (3, 3), 0)
    arrow = np.dstack([key[..., :3], (np.clip(soft * 1.4, 0, 1) * 255).astype(np.uint8)])
    Image.fromarray(arrow, "RGBA").rotate(rotate).save(BAKE_UI / f"stamp_note_arrow_{name}.png", optimize=True)
    print("wrote", name, key.shape[1], "x", key.shape[0])


split(0, 0, "green")      # first key points up
split(2, 180, "orange")   # orange key points down; turn it up
