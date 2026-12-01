"""Day-phase icons for the HUD quest card ("N일차"): sun for 낮, orange sun for 오후, moon for 밤,
in the colours of the clock badge (BreadAdventure.Time.cs PhaseInks). Drawn 4x and scaled down.

Writes UI_Editor/assets/sprites/hud_day_{day,evening,night}.png (+ manifest) and Unity BakeUI/hud_day_*.png.

Run:  uv run --no-project --with pillow python -I make_day_icons.py
"""
import json
import math
from pathlib import Path

from PIL import Image, ImageDraw

EDITOR = Path(__file__).resolve().parents[1]
BAKE_UI = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI"
SIZE, K = 64, 4


def sun(color):
    n = SIZE * K
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = n / 2
    for i in range(8):
        a = math.pi * 2 * i / 8
        r0, r1 = n * .33, n * .47
        d.line([(c + math.cos(a) * r0, c + math.sin(a) * r0), (c + math.cos(a) * r1, c + math.sin(a) * r1)], fill=color, width=int(n * .085))
    r = n * .24
    d.ellipse([c - r, c - r, c + r, c + r], fill=color)
    return img.resize((SIZE, SIZE), Image.LANCZOS)


def moon(color):
    n = SIZE * K
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    r = n * .38
    d.ellipse([n / 2 - r, n / 2 - r, n / 2 + r, n / 2 + r], fill=color)
    cut = Image.new("L", (n, n), 0)
    ImageDraw.Draw(cut).ellipse([n / 2 - r + n * .2, n / 2 - r - n * .1, n / 2 + r + n * .2, n / 2 + r - n * .1], fill=255)
    img.putalpha(Image.composite(Image.new("L", (n, n), 0), img.getchannel("A"), cut))
    return img.resize((SIZE, SIZE), Image.LANCZOS)


def main():
    icons = {"day": (sun("#F2B33D"), "HUD · 낮 아이콘"), "evening": (sun("#EE7B45"), "HUD · 오후 아이콘"), "night": (moon("#7C8FD8"), "HUD · 밤 아이콘")}
    manifest = json.loads((EDITOR / "assets" / "manifest.json").read_text("utf-8"))
    for name, (img, label) in icons.items():
        img.save(EDITOR / "assets" / "sprites" / f"hud_day_{name}.png")
        img.save(BAKE_UI / f"hud_day_{name}.png")
        manifest[f"hud_day_{name}"] = {"label": label, "file": f"assets/sprites/hud_day_{name}.png", "source": f"BakeUI/hud_day_{name}.png",
                                       "x": 0, "y": 0, "w": 20, "h": 20, "textErased": False}
    (EDITOR / "assets" / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2), "utf-8")
    print("icons", list(icons))


if __name__ == "__main__":
    main()
