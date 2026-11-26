"""Copy the editor art the game now uses into Unity's Resources/BakeUI folder.

- HUD: quest panel, coin and heart icons
- Dialogue: speech bubble (pre-flipped the way the editor layout uses it)
- NPC waving portraits: assets/npc/species/<Species>/wave_XX.png, cropped to the union of all
  frames and scaled to 512 px tall -> BakeUI/npc/<Species>/wave_XX.png

Run:  uv run --no-project --with pillow --with numpy python -I export_to_unity.py
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageOps

EDITOR = Path(__file__).resolve().parents[1]
SPRITES = EDITOR / "assets" / "sprites"
BAKE_UI = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI"
PORTRAIT_HEIGHT = 512


def save(img: Image.Image, rel: str) -> None:
    out = BAKE_UI / rel
    out.parent.mkdir(parents=True, exist_ok=True)
    img.save(out, optimize=True)
    print("wrote", out.relative_to(BAKE_UI), img.size)


save(Image.open(SPRITES / "quest_panel.png").convert("RGBA"), "hud_quest_panel.png")
save(Image.open(SPRITES / "icon_coin.png").convert("RGBA").resize((128, 128), Image.LANCZOS), "hud_coin.png")
save(Image.open(SPRITES / "icon_goodwill.png").convert("RGBA").resize((128, 128), Image.LANCZOS), "hud_heart.png")
save(ImageOps.mirror(Image.open(SPRITES / "speech_bubble.png").convert("RGBA")), "dialogue_bubble.png")

for species_dir in sorted((EDITOR / "assets" / "npc" / "species").iterdir()):
    frames = [Image.open(p).convert("RGBA") for p in sorted(species_dir.glob("wave_[0-9][0-9].png"))]
    alpha = np.maximum.reduce([np.array(f)[:, :, 3] for f in frames])
    ys, xs = np.nonzero(alpha > 8)
    box = (max(xs.min() - 6, 0), max(ys.min() - 6, 0), min(xs.max() + 7, frames[0].width), min(ys.max() + 7, frames[0].height))
    for i, frame in enumerate(frames):
        cropped = frame.crop(box)
        k = PORTRAIT_HEIGHT / cropped.height
        save(cropped.resize((round(cropped.width * k), PORTRAIT_HEIGHT), Image.LANCZOS), f"npc/{species_dir.name}/wave_{i:02d}.png")
