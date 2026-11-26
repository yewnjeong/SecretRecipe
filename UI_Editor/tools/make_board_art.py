"""Notice-board art for the 광장 게시판 screen.

- board_button: the "마을 안내" plate cut from the board, recoloured to the "닫기" plate's cream,
  saved at 2x so the game can nine-slice it to any button width.
- item_*: the errand items (rendered from the Unity Mart Obj prefabs) cropped to square sprites.
Both go into the editor manifest and Unity's Resources/BakeUI.

Run:  uv run --no-project --with pillow --with numpy python -I make_board_art.py
"""
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

EDITOR = Path(__file__).resolve().parents[1]
SPRITES = EDITOR / "assets" / "sprites"
MANIFEST = EDITOR / "assets" / "manifest.json"
BAKE_UI = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI"

board = Image.open(EDITOR / "assets" / "clean" / "광장 게시판.png").convert("RGBA")
rgb = np.array(board)[:, :, :3].astype(np.float32)


def centre_mean(box):
    x0, y0, x1, y1 = box
    return rgb[y0:y1, x0:x1].reshape(-1, 3).mean(0)


# Plate interiors (away from borders and rivets) give the colour shift from one plate to the other.
town, close = centre_mean((712, 281, 852, 300)), centre_mean((850, 547, 905, 566))
plate_box = (694, 270, 870, 312)
plate = board.crop(plate_box)
arr = np.array(plate).astype(np.float32)
lum = arr[:, :, :3].mean(2)
# Light wood fill takes the close plate's colour; dark outline and rivets keep theirs (blended by brightness).
weight = np.clip((lum - 120) / 80, 0, 1)[..., None]
arr[:, :, :3] = arr[:, :, :3] * (1 - weight) + np.clip(arr[:, :, :3] * (close / town), 0, 255) * weight

# Cut the plate out of the paper behind it with a soft rounded rectangle.
w, h = plate.size
mask = Image.new("L", (w * 4, h * 4), 0)
ImageDraw.Draw(mask).rounded_rectangle((4, 4, w * 4 - 5, h * 4 - 5), radius=30, fill=255)
mask = mask.resize((w, h), Image.LANCZOS).filter(ImageFilter.GaussianBlur(0.4))
arr[:, :, 3] = np.array(mask, dtype=np.float32)
button = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA").resize((w * 2, h * 2), Image.LANCZOS)

manifest = json.loads(MANIFEST.read_text("utf-8"))


def register(asset_id, img, label, source):
    img.save(SPRITES / f"{asset_id}.png")
    BAKE_UI.mkdir(parents=True, exist_ok=True)
    img.save(BAKE_UI / f"{asset_id}.png")
    manifest[asset_id] = {"label": label, "file": f"assets/sprites/{asset_id}.png", "source": source,
                          "x": 0, "y": 0, "w": img.width, "h": img.height, "textErased": False}
    print(asset_id, img.size)


register("board_button", button, "게시판 버튼 (닫기 색)", "광장 게시판 '마을 안내' 명패 재색")

labels = {"item_gingerbread": "진저브레드 쿠키", "item_ribbon": "리본", "item_acorn": "도토리", "item_chair": "의자"}
for asset_id, label in labels.items():
    img = Image.open(EDITOR / "assets" / "items" / f"{asset_id}.png").convert("RGBA")
    ys, xs = np.nonzero(np.array(img)[:, :, 3] > 8)
    img = img.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    side = int(max(img.size) * 1.06)
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.alpha_composite(img, ((side - img.width) // 2, (side - img.height) // 2))
    register(asset_id, square.resize((256, 256), Image.LANCZOS), f"아이템 · {label}", "Unity ART/Mart Obj 렌더")

MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), "utf-8")
print("town", town.round(), "-> close", close.round())
