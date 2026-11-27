"""Pieces for the baking screen's spiral notebook, cut from the editor's recipe.png (screen "굽기 (레시피 노트)").

- recipe_notebook.png: the notebook with its baked-in start button painted over with plain page,
  so each step can put its own button where it needs one
- recipe_tab_on.png / recipe_tab_off.png: the white (current step) and yellow side tabs

Run:  uv run --no-project --with pillow --with numpy python -I make_recipe_art.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

EDITOR = Path(__file__).resolve().parents[1]
SPRITES = EDITOR / "assets" / "sprites"

notebook = Image.open(SPRITES / "recipe.png").convert("RGBA")

# Side tabs: the first (white) and second (yellow) tab, from where they stick out past the page edge.
notebook.crop((583, 84, 709, 155)).save(SPRITES / "recipe_tab_on.png")
notebook.crop((583, 154, 709, 225)).save(SPRITES / "recipe_tab_off.png")

# Cover the start button with the plain page just above it, fading the edges into the page.
BUTTON, FEATHER = (312, 478, 572, 568), 10
w, h = BUTTON[2] - BUTTON[0], BUTTON[3] - BUTTON[1]
patch = notebook.crop((BUTTON[0], BUTTON[1] - h - 8, BUTTON[2], BUTTON[1] - 8))
ramp_x = np.clip(np.minimum(np.arange(w), w - 1 - np.arange(w)) / FEATHER, 0, 1)
ramp_y = np.clip(np.minimum(np.arange(h), h - 1 - np.arange(h)) / FEATHER, 0, 1)
mask = Image.fromarray((np.outer(ramp_y, ramp_x) * 255).astype(np.uint8))
clean = notebook.copy()
clean.paste(patch, BUTTON[:2], mask)
clean.save(SPRITES / "recipe_notebook.png")
print("ok")
