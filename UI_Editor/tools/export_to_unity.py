"""Copy the editor art the game now uses into Unity's Resources/BakeUI folder.

- HUD: quest panel, coin and heart icons
- Dialogue: speech bubble (pre-flipped the way the editor layout uses it)
- NPC waving portraits: assets/npc/species/<Species>/wave_XX.png, cropped to the union of all
  frames and scaled to 512 px tall -> BakeUI/npc/<Species>/wave_XX.png
- Player under narration bubbles: assets/player/dreamy/dreamy_XX.png (Pose_Dreamy, head swaying),
  cropped and scaled the same way -> BakeUI/player/dreamy_XX.png
- 연습 작업대 pieces (run make_practice_art.py first) and bread pictures -> BakeUI/practice_*, scroll_*, bread/
- Baking notebook and side tabs (run make_recipe_art.py first) -> BakeUI/recipe_*
- layout.json -> BakeUI/ui_layout.json, for builds (see UiLayout.cs)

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

def save_portrait(frames: list, rel: str) -> None:
    """Crop every frame to the union of all of them and scale to PORTRAIT_HEIGHT; rel takes the frame index."""
    alpha = np.maximum.reduce([np.array(f)[:, :, 3] for f in frames])
    ys, xs = np.nonzero(alpha > 8)
    box = (max(xs.min() - 6, 0), max(ys.min() - 6, 0), min(xs.max() + 7, frames[0].width), min(ys.max() + 7, frames[0].height))
    for i, frame in enumerate(frames):
        cropped = frame.crop(box)
        k = PORTRAIT_HEIGHT / cropped.height
        save(cropped.resize((round(cropped.width * k), PORTRAIT_HEIGHT), Image.LANCZOS), rel.format(i))


for species_dir in sorted((EDITOR / "assets" / "npc" / "species").iterdir()):
    frames = [Image.open(p).convert("RGBA") for p in sorted(species_dir.glob("wave_[0-9][0-9].png"))]
    save_portrait(frames, f"npc/{species_dir.name}/wave_{{:02d}}.png")

dreamy = [Image.open(p).convert("RGBA") for p in sorted((EDITOR / "assets" / "player" / "dreamy").glob("dreamy_[0-9][0-9].png"))]
save_portrait(dreamy, "player/dreamy_{:02d}.png")

# 연습 작업대: the notebook without its baked tapes, one tape for the scrolling list, the start button,
# scroll bar pieces (from make_practice_art.py) and the bread pictures, one per recipe.
save(Image.open(SPRITES / "practice_blank.png").convert("RGBA"), "practice_panel.png")
save(Image.open(SPRITES / "practice_tape.png").convert("RGBA"), "practice_tape.png")
start = Image.open(EDITOR / "assets" / "uploads" / "up_94e8282134.png").convert("RGBA")
save(start.resize((384, round(384 * start.height / start.width)), Image.LANCZOS), "practice_start.png")
save(Image.open(SPRITES / "scroll_track.png").convert("RGBA"), "scroll_track.png")
save(Image.open(SPRITES / "scroll_thumb.png").convert("RGBA"), "scroll_thumb.png")
for bread in sorted(SPRITES.glob("bread_*.png")):
    save(Image.open(bread).convert("RGBA").resize((256, 256), Image.LANCZOS), f"bread/{bread.stem[6:]}.png")

# Baking screen: the spiral notebook without its start button and the two side tabs (from make_recipe_art.py).
for name in ("recipe_notebook", "recipe_tab_on", "recipe_tab_off"):
    save(Image.open(SPRITES / f"{name}.png").convert("RGBA"), f"{name}.png")

# Builds read layer positions from this copy (the Unity editor reads layout.json itself, live).
(BAKE_UI / "ui_layout.json").write_text((EDITOR / "layout.json").read_text("utf-8"), "utf-8")
print("wrote ui_layout.json")
