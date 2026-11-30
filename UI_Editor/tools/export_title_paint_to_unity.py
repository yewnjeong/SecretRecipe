"""Copy the painted title (make_title_paint_gif.py) into Unity: Resources/BakeUI/title_paint/.

Everything is prepared here exactly as the GIF draws it, so the game plays the same story live:
- bg.png, sky.png (sky painted over the village, for the drifting clouds), mask.png (R = sky, G = grass)
- logo_0.png / logo_1.png: the chalk logo split into its two strokes
- mailbox, scrolls, letters, croissants, crumbs
- ink_0.png / ink_1.png: "게임 시작" / "게임 방법" in the Gaegu pen, ready to be written onto the scrolls
- title_paint.json: positions (after the layout editor's "타이틀 그림 (마지막 장면)" screen), timeline,
  and every random flight already rolled. Read by BreadAdventure.Title.cs.

Run:  uv run --no-project --with pillow --with numpy --with opencv-python-headless python -I export_title_paint_to_unity.py
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))  # -I leaves the script's folder off the path
import make_title_paint_gif as g  # noqa: E402

OUT = g.EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI" / "title_paint"


def res(name):
    return "BakeUI/title_paint/" + Path(name).stem


def save(img, name):
    img.save(OUT / name)
    return res(name)


def main():
    print("positions from the layout editor" if g.apply_editor_layout() else "built-in positions (no editor screen yet)")
    OUT.mkdir(parents=True, exist_ok=True)
    for f in OUT.glob("*.png"):
        f.unlink()
    scene = g.Scene()

    save(g.load("bg.png"), "bg.png")
    save(Image.fromarray(scene.sky_src), "sky.png")
    mask = np.zeros((g.H, g.W, 3), np.uint8)
    mask[..., 0] = np.clip(scene.sky_m[..., 0] * 255, 0, 255)
    mask[..., 1] = np.clip(scene.grass_m * 255, 0, 255)
    save(Image.fromarray(mask), "mask.png")

    def piece(name):
        return save(g.load(name), name)

    data = {
        "size": [1672, 941],
        # (start, end) pairs flattened: Unity's JsonUtility can't read nested arrays
        "write": [v for w in g.WRITE for v in w], "rattle": list(g.RATTLE), "pop": g.POP,
        "scrollTimes": [v for s in g.SCROLLS for v in s], "ink": [v for i in g.INK for v in i],
        "length": g.LENGTH, "cloudSpeed": g.CLOUD_SPEED, "windWhite": g.WIND_WHITE, "grassSway": g.GRASS_SWAY,
        "logo": {"files": [save(p, f"logo_{i}.png") for i, p in enumerate(scene.logo_parts)],
                 "x": g.LOGO["x"], "y": g.LOGO["y"], "w": g.LOGO["w"], "rot": g.LOGO.get("rot", 0),
                 "imgW": scene.logo.width, "imgH": scene.logo.height},
        "closed": {"file": piece("mailbox_closed.png"), **g.CLOSED, "imgW": scene.closed.width, "imgH": scene.closed.height},
        "open": {"file": piece("mailbox_open.png"), **g.OPEN, "imgW": scene.open.width, "imgH": scene.open.height},
        "mouth": list(g.MOUTH), "pivot": list(g.PIVOT),
        "scrolls": [], "items": [], "leaves": scene.leaves,
    }
    for i, (name, end) in enumerate(zip(["scroll_big.png", "scroll_small.png"], g.SCROLL_END)):
        ink, pos = scene.ink[i]
        img = scene.scrolls[i]
        data["scrolls"].append({"file": piece(name), "imgW": img.width, "imgH": img.height, **end,
                                "text": g.TEXT[i][0], "ink": save(ink, f"ink_{i}.png"),
                                "inkX": pos[0], "inkY": pos[1], "inkW": ink.width, "inkH": ink.height, "inkRot": g.TEXT_ROT[i]})
    names = {}
    for (name, *_), it in zip(g.LANDING, scene.items):
        if name not in names:
            names[name] = piece(name)
        data["items"].append({"file": names[name], "imgW": it["img"].width, "imgH": it["img"].height,
                              **{k: it[k] for k in ("x", "y", "s", "rot", "start", "dur", "arc", "spin", "flutter", "phase")}})

    (OUT / "title_paint.json").write_text(json.dumps(data, ensure_ascii=False, indent=1), "utf-8")
    print("exported", len(list(OUT.glob("*.png"))), "pictures to", OUT)


if __name__ == "__main__":
    main()
