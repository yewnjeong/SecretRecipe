"""Cuts the 3D illustration sheets (Figma "게임 UI" page "3D 이미지 · 선택한 버전") into single pictures
and swaps them in for the old drawn art.

Sheets (downloaded to assets/figma_3d/sheets/): 01 breads, 02 ingredients (4x2 each), 03 dough & tools,
04 butter fold & oven (4x3 each), 05 menu icons (4x2, only cut, not used yet).
Every picture is saved trimmed at full size to assets/figma_3d/<sheet>/<name>.png.

Replacements keep the old file's size and aspect (the new picture is fitted inside, centred), so every
rect the game draws them in still fits. Old files go to backups/old_art/ first (only the first time).
The oven dial (clock) is not replaced. Run export_to_unity.py afterwards for the bread pictures.

Run:  uv run --no-project --with pillow --with numpy --with scipy python -I import_figma_3d.py
"""
import shutil
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

EDITOR = Path(__file__).resolve().parents[1]
SHEETS = EDITOR / "assets" / "figma_3d" / "sheets"
CUTS = EDITOR / "assets" / "figma_3d"
BAKE_UI = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI"
BACKUP = EDITOR / "backups" / "old_art"

# Row by row, left to right. Two names in one cell: the cell holds two separate pieces, smallest first.
GRIDS = {
    "01_breads": (4, 2, ["white", "campagne", "baguette", "croissant",
                         "strawberry_croissant", "butter_white", "star", "cake"]),
    "02_ingredients": (4, 2, ["flour", "water", "yeast", "butter", "cream", "salt", "sugar", "oil"]),
    "03_dough_tools": (4, 3, ["twist_dough", "round_dough", "stick_dough", "loaf_tin",
                              "proof", "sprayer", "butter_fold", "filling",
                              "flower_dough", "star_dough", "custard_bowl", "croissant_dough"]),
    "04_fold_oven": (4, 3, ["spiral_dough", "cake_batter", "oven", "plate",
                            ("fold_butter", "fold_dough"), "fold_left", "fold_right", "fold_roll_3",
                            "fold_roll_9", "fold_roll_27", "loaf", "ribbon"]),
    "05_menu_icons": (4, 2, ["wheat_badge", "heart", "bread", "letter", "bread_badge", "paw_badge", "arrow", "hamster"]),
}


def cut_sheet(stem, columns, rows, names):
    img = Image.open(SHEETS / f"{stem}.png").convert("RGBA")
    a = np.array(img)
    solid = a[:, :, 3] > 24
    labels, count = ndimage.label(solid)
    sizes = ndimage.sum(solid, labels, range(1, count + 1))
    boxes = ndimage.find_objects(labels)
    cell_w, cell_h = img.width / columns, img.height / rows
    pieces = {}
    for index, (size, box) in enumerate(zip(sizes, boxes), start=1):
        if size < 400:  # specks
            continue
        cy, cx = ndimage.center_of_mass(labels == index)
        cell = int(cy // cell_h) * columns + int(cx // cell_w)
        pieces.setdefault(cell, []).append((size, box, index))
    out = {}
    for cell, name in enumerate(names):
        found = sorted(pieces.get(cell, []), key=lambda p: p[0])
        # Two names: the smallest piece, then everything else in the cell.
        group_names = name if isinstance(name, tuple) else (name,)
        groups = [found[:1], found[1:]] if isinstance(name, tuple) else [found]
        for piece_name, group in zip(group_names, groups):
            mask = np.isin(labels, [p[2] for p in group])
            ys, xs = np.nonzero(mask)
            y0, y1, x0, x1 = max(ys.min() - 4, 0), ys.max() + 5, max(xs.min() - 4, 0), xs.max() + 5
            piece = a[y0:y1, x0:x1].copy()
            # Keep soft edges near the piece, drop everything that belongs to other pieces or specks.
            near = ndimage.binary_dilation(mask[y0:y1, x0:x1], iterations=3)
            piece[~near] = 0
            cut = Image.fromarray(piece)
            folder = CUTS / stem[3:]
            folder.mkdir(parents=True, exist_ok=True)
            cut.save(folder / f"{piece_name}.png", optimize=True)
            out[piece_name] = cut
    return out


cuts = {}
for stem, (columns, rows, names) in GRIDS.items():
    got = cut_sheet(stem, columns, rows, names)
    print(stem, sorted(got))
    cuts.update(got)


def fitted(picture, size):
    """The picture scaled to fit inside size (aspect kept), centred on a transparent canvas."""
    w, h = size
    k = min(w / picture.width, h / picture.height)
    scaled = picture.resize((max(1, round(picture.width * k)), max(1, round(picture.height * k))), Image.LANCZOS)
    canvas = Image.new("RGBA", size, (0, 0, 0, 0))
    canvas.alpha_composite(scaled, ((w - scaled.width) // 2, (h - scaled.height) // 2))
    return canvas


def replace(path, picture):
    old = Image.open(path)
    BACKUP.mkdir(parents=True, exist_ok=True)
    keep = BACKUP / path.parent.name / path.name
    keep.parent.mkdir(parents=True, exist_ok=True)
    if not keep.exists():
        shutil.copy2(path, keep)
    fitted(picture, old.size).save(path, optimize=True)
    print("replaced", path.relative_to(EDITOR.parent), old.size)


BREADS = ["white", "baguette", "campagne", "croissant", "butter_white", "cake", "strawberry_croissant", "star"]
INGREDIENTS = ["flour", "water", "yeast", "butter", "cream", "salt", "sugar", "oil"]
# Shaping guide art per recipe (BakeUI shape_N), then the star garnish.
SHAPES = ["loaf_tin", "stick_dough", "round_dough", "croissant_dough", "twist_dough", "cake_batter", "spiral_dough", "flower_dough"]

targets = {}
for i, bread in enumerate(BREADS):
    targets[f"result_{i}.png"] = bread
for name in INGREDIENTS:
    targets[f"icon_{name}.png"] = name
for i, shape in enumerate(SHAPES):
    targets[f"shape_{i}.png"] = shape
targets.update({
    "shape_7b.png": "star_dough",
    "tech_1.png": "stick_dough", "tech_2.png": "round_dough", "tech_7.png": "star_dough",
    "tech_3.png": "butter_fold", "tech_5.png": "filling",
    "proof.png": "proof", "sprayer.png": "sprayer", "oven_body.png": "oven", "knead_bowl.png": "plate",
    "fold_butter.png": "fold_butter", "fold_dough.png": "fold_dough",
    "fold_stage_1.png": "fold_left", "fold_stage_2.png": "fold_right",
    "fold_stage_3.png": "fold_roll_3", "fold_stage_4.png": "fold_roll_9", "fold_stage_5.png": "fold_roll_27",
    "item_ribbon.png": "ribbon",
})

for file, cut in targets.items():
    replace(BAKE_UI / file, cuts[cut])
    # The layout editor shows its own copy of the baking art.
    copy = EDITOR / "assets" / "bake" / file
    if copy.exists():
        replace(copy, cuts[cut])

# Bread pictures for 연습 작업대 come from the editor sprites (export_to_unity.py scales them into BakeUI/bread/).
for bread in BREADS:
    replace(EDITOR / "assets" / "sprites" / f"bread_{bread}.png", cuts[bread])
replace(EDITOR / "assets" / "items" / "item_ribbon.png", cuts["ribbon"])
