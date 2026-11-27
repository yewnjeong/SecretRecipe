"""Pieces for the scrolling 연습 작업대 list, cut from the editor's practice notebook art.

- practice_blank.png: the notebook with its three baked-in tapes painted over with plain paper,
  so the game can draw a scrolling list of tapes on top
- practice_tape.png: one tape strip, background removed
- scroll_track.png / scroll_thumb.png: rounded scroll bar pieces (2x art for nine-slicing),
  coloured after the scroll bar reference the list was designed with

Run:  uv run --no-project --with pillow --with numpy python -I make_practice_art.py
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

EDITOR = Path(__file__).resolve().parents[1]
SPRITES = EDITOR / "assets" / "sprites"

notebook = Image.open(SPRITES / "practice.png").convert("RGBA")

# One tape strip (the first row), with the paper around it made transparent.
TAPE_BOX = (84, 112, 336, 179)
tape = np.array(notebook.crop(TAPE_BOX)).astype(int)
warmth = tape[..., 0] - tape[..., 2]  # tape and its outline are far more orange than the paper
mask = Image.fromarray(((warmth > 92) * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(.6))
tape_img = Image.fromarray(tape.astype(np.uint8), "RGBA")
tape_img.putalpha(mask)
tape_img = tape_img.crop(tape_img.getbbox())
tape_img.save(SPRITES / "practice_tape.png")

# Paint the tape rows over with a blank stretch of the same page, feathered at the seams.
blank = notebook.copy()
PATCH_X, TOP, BOTTOM, FEATHER = (66, 352), 96, 330, 18
source = notebook.crop((PATCH_X[0], 330, PATCH_X[1], 478))  # plain paper below the tapes
y = TOP
while True:
    h = min(source.height, BOTTOM - y)
    piece = source.crop((0, 0, source.width, h))
    # Fade every edge so neither the patch outline nor the overlap between pieces shows.
    ramp_x = np.clip(np.minimum(np.arange(piece.width), piece.width - 1 - np.arange(piece.width)) / FEATHER, 0, 1)
    ramp_y = np.clip(np.minimum(np.arange(h), h - 1 - np.arange(h)) / FEATHER, 0, 1)
    feather = Image.fromarray((np.outer(ramp_y, ramp_x) * 255).astype(np.uint8))
    blank.paste(piece, (PATCH_X[0], y), feather)
    if y + h >= BOTTOM:
        break
    y += h - 2 * FEATHER  # the next piece starts inside this one's faded edge
blank.save(SPRITES / "practice_blank.png")


def pill(color, size=(24, 48)):
    img = Image.new("RGBA", size, (0, 0, 0, 0))
    ImageDraw.Draw(img).rounded_rectangle((0, 0, size[0] - 1, size[1] - 1), radius=size[0] // 2, fill=color)
    return img


pill((222, 194, 158, 255)).save(SPRITES / "scroll_track.png")
pill((168, 125, 92, 255)).save(SPRITES / "scroll_thumb.png")
print("tape", tape_img.size)
