"""Cut the HUD stat icons out of the Figma '3D 이미지' sheets (transparent PNGs, 1774x887)
and register them as the editor's icon_coin / icon_sample_bread / icon_goodwill sprites.

Run:  uv run --no-project --with opencv-python-headless --with numpy python -I figma_icons.py <menu_icons.png> <breads.png>
  menu_icons.png = Figma node "05 메뉴 아이콘", breads.png = Figma node "01 완성 빵"
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np

EDITOR = Path(__file__).resolve().parents[1]
SPRITES = EDITOR / "assets" / "sprites"
MANIFEST = EDITOR / "assets" / "manifest.json"
SIZE = 512  # square output; generous so it stays sharp when scaled up

# asset id -> (sheet index, a point inside the object in sheet pixels, label)
PICKS = {
    "icon_coin": (0, (240, 255), "코인 아이콘 (Figma 밀 코인)"),
    "icon_goodwill": (0, (665, 255), "호감도 아이콘 (Figma 하트)"),
    "icon_sample_bread": (1, (190, 200), "시식 빵 아이콘 (Figma 식빵)"),
}


def cut(sheet: np.ndarray, point) -> np.ndarray:
    alpha = sheet[:, :, 3]
    _, labels = cv2.connectedComponents((alpha > 6).astype(np.uint8), connectivity=8)
    label = labels[point[1], point[0]]
    if label == 0:
        raise SystemExit(f"no object at {point}")
    ys, xs = np.nonzero(labels == label)
    x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
    obj = sheet[y0:y1, x0:x1].copy()
    obj[:, :, 3] = np.where(labels[y0:y1, x0:x1] == label, obj[:, :, 3], 0)
    # Fit into a square with a little breathing room, keeping proportions.
    h, w = obj.shape[:2]
    scale = (SIZE * 0.92) / max(w, h)
    obj = cv2.resize(obj, (round(w * scale), round(h * scale)), interpolation=cv2.INTER_AREA if scale < 1 else cv2.INTER_CUBIC)
    out = np.zeros((SIZE, SIZE, 4), np.uint8)
    # Centre on the visual mass rather than the bounding box, so shapes like the heart
    # (wide top, pointed bottom) sit level with round ones like the coin.
    ys = np.nonzero(obj[:, :, 3] > 40)[0]
    oy = int(np.clip(round(SIZE / 2 - ys.mean()), 0, SIZE - obj.shape[0]))
    ox = (SIZE - obj.shape[1]) // 2
    out[oy:oy + obj.shape[0], ox:ox + obj.shape[1]] = obj
    return out


def main(menu_path: str, breads_path: str) -> None:
    sheets = [cv2.imdecode(np.fromfile(p, np.uint8), cv2.IMREAD_UNCHANGED) for p in (menu_path, breads_path)]
    manifest = json.loads(MANIFEST.read_text("utf-8"))
    for asset_id, (sheet, point, label) in PICKS.items():
        icon = cut(sheets[sheet], point)
        cv2.imencode(".png", icon)[1].tofile(str(SPRITES / f"{asset_id}.png"))
        manifest[asset_id] = {"label": label, "file": f"assets/sprites/{asset_id}.png", "source": "Figma 게임 UI · 3D 이미지",
                              "x": 0, "y": 0, "w": SIZE, "h": SIZE, "textErased": False}
        print(asset_id, "ok")
    MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), "utf-8")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
