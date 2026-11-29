"""Title screen, flat style, version A: built from the uploaded flat cut-outs.

Reads assets/title_flat/ref/ (transparent 1672x941 pictures):
- ref_wall_grass.webp   brick wall, grass strip, mailbox on its post, loose items
- ref_logo_items.webp   logo, open mailbox with letters, cake/letters/croissants/crumbs

Writes assets/title_flat/A/:
- bg.png        full-bleed wall + grass (1672x941, the title picture's size)
- logo.png      the logo cut out (hat, sparkles, leaves and swoosh included)
- scene.png     items + mailbox at their spots in the 1672x941 picture
- preview.png   1280x720 like the game: bg + scene + logo + chalk menu

Run:  uv run --no-project --with pillow --with numpy --with opencv-python-headless python -I make_title_flat_a.py
"""
import json
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

EDITOR = Path(__file__).resolve().parents[1]
REF = EDITOR / "assets" / "title_flat" / "ref"
OUT = EDITOR / "assets" / "title_flat" / "A"
UNITY_TITLE = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI" / "title"
W, H = 1672, 941
MORTAR = (236, 206, 170, 255)
GRASS_TOP = 560  # top of the grass blades in the 1672x941 picture


def load(name):
    return Image.open(REF / name).convert("RGBA")


def components(img):
    a = np.array(img)[..., 3] > 40
    k, lab, st, cen = cv2.connectedComponentsWithStats(a.astype(np.uint8), 8)
    return lab, st, cen, k


def keep(img, lab, ids):
    arr = np.array(img).copy()
    arr[..., 3] = np.where(np.isin(lab, ids), arr[..., 3], 0)
    return Image.fromarray(arr)


def build_bg():
    ref = load("ref_wall_grass.webp")
    bg = Image.new("RGBA", (W, H), MORTAR)

    # Wall: the rows that run the full crop width, scaled up, the rest filled with a mirrored copy.
    wall = ref.crop((150, 7, 1110, 412))
    s = 1.62
    wall = wall.resize((round(wall.width * s), round(wall.height * s)), Image.LANCZOS)
    strip = Image.new("RGBA", (wall.width * 2, wall.height))
    strip.alpha_composite(wall, (0, 0))
    strip.alpha_composite(wall.transpose(Image.FLIP_LEFT_RIGHT), (wall.width, 0))
    strip = strip.crop((60, 0, 60 + W, wall.height))
    bg.alpha_composite(strip, (0, -24))
    # one more stretch of wall below, mirrored, so the wall reaches down behind the grass
    bg.alpha_composite(strip.transpose(Image.FLIP_TOP_BOTTOM).crop((0, 0, W, H - strip.height + 24)), (0, strip.height - 24))

    # Grass: only the big grass strip (drops the loose items floating above it).
    lab, st, cen, k = components(ref)
    grass_id = max(range(1, k), key=lambda i: st[i][4] if st[i][1] > 560 else 0)
    x, y, w, h, _ = st[grass_id]
    grass = keep(ref, lab, [grass_id]).crop((x, y, x + w, y + h))
    s = (W + 40) / w
    grass = grass.resize((round(w * s), round(h * s * 1.25)), Image.LANCZOS)
    top = GRASS_TOP
    base = grass.getpixel((grass.width // 2, grass.height - 40))
    bg.paste(Image.new("RGBA", (W, H - top - grass.height + 60), base), (0, top + grass.height - 60))
    bg.alpha_composite(grass, (-20, top))
    return bg


def split_scene():
    ref = load("ref_logo_items.webp")
    lab, st, cen, k = components(ref)
    logo_ids, scene_ids = [], []
    for i in range(1, k):
        x, y, w, h, area = st[i]
        if area < 40:
            continue
        cx, cy = cen[i]
        is_mailbox = cx > 1300 and h > 500
        if not is_mailbox and cy < 600 and 340 < cx < 1230:
            logo_ids.append(i)
        else:
            scene_ids.append(i)
    logo = keep(ref, lab, logo_ids)
    logo = logo.crop(logo.getbbox())
    scene = keep(ref, lab, scene_ids)
    return logo, scene


def paste_fit(canvas, img, box):
    x, y, w, h = box
    s = min(w / img.width, h / img.height)
    im = img.resize((round(img.width * s), round(img.height * s)), Image.LANCZOS)
    canvas.alpha_composite(im, (round(x + (w - im.width) / 2), round(y + (h - im.height) / 2)))


def preview(bg, scene, logo):
    full = bg.copy()
    full.alpha_composite(scene)
    view = full.resize((1280, 720), Image.LANCZOS)
    data = json.loads((UNITY_TITLE / "title.json").read_text(encoding="utf-8"))
    for c in data["chalk"]:
        for key in ("doodle", "file"):
            f = UNITY_TITLE / (Path(c[key]).name + ".png")
            if f.exists():
                im = Image.open(f).convert("RGBA").resize((round(c["w"]), round(c["h"])), Image.LANCZOS)
                layer = Image.new("RGBA", view.size)
                layer.paste(im, (round(c["x"]), round(c["y"])), im)  # paste allows the negative x of the chalk
                view.alpha_composite(layer)
    L = data["logo"]
    paste_fit(view, logo, (L["x"], L["y"], L["w"], L["h"]))
    return view


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    bg = build_bg()
    logo, scene = split_scene()
    bg.save(OUT / "bg.png")
    logo.save(OUT / "logo.png")
    scene.save(OUT / "scene.png")
    preview(bg, scene, logo).convert("RGB").save(OUT / "preview.png")
    print("wrote", OUT)


if __name__ == "__main__":
    main()
