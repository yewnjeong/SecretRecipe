"""Cut the eight bread illustrations out of the Figma sheet "01 완성 빵" (1774x887, 4x2 grid,
transparent) and register them as editor sprites bread_*.

Run:  uv run --no-project --with opencv-python-headless --with numpy python -I figma_breads.py <breads.png>
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np

EDITOR = Path(__file__).resolve().parents[1]
SPRITES = EDITOR / "assets" / "sprites"
MANIFEST = EDITOR / "assets" / "manifest.json"
SIZE = 384

# Grid order on the sheet, left to right, top row first.
BREADS = [
    ("bread_white", "식빵"), ("bread_campagne", "깜빠뉴"), ("bread_baguette", "바게트"), ("bread_croissant", "크루아상"),
    ("bread_strawberry_croissant", "딸기 크림 크루아상"), ("bread_butter_white", "버터 결 식빵"),
    ("bread_star", "별꽃빵"), ("bread_cake", "케이크"),
]


def main(sheet_path: str) -> None:
    sheet = cv2.imdecode(np.fromfile(sheet_path, np.uint8), cv2.IMREAD_UNCHANGED)
    h, w = sheet.shape[:2]
    cw, ch = w / 4, h / 2
    manifest = json.loads(MANIFEST.read_text("utf-8"))
    for i, (asset_id, label) in enumerate(BREADS):
        c, r = i % 4, i // 4
        cell = sheet[round(r * ch):round((r + 1) * ch), round(c * cw):round((c + 1) * cw)]
        ys, xs = np.nonzero(cell[:, :, 3] > 6)
        obj = cell[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
        k = (SIZE * 0.94) / max(obj.shape[:2])
        obj = cv2.resize(obj, (round(obj.shape[1] * k), round(obj.shape[0] * k)), interpolation=cv2.INTER_AREA)
        out = np.zeros((SIZE, SIZE, 4), np.uint8)
        oy, ox = (SIZE - obj.shape[0]) // 2, (SIZE - obj.shape[1]) // 2
        out[oy:oy + obj.shape[0], ox:ox + obj.shape[1]] = obj
        cv2.imencode(".png", out)[1].tofile(str(SPRITES / f"{asset_id}.png"))
        manifest[asset_id] = {"label": f"빵 · {label}", "file": f"assets/sprites/{asset_id}.png", "source": "Figma 게임 UI · 01 완성 빵",
                              "x": 0, "y": 0, "w": SIZE, "h": SIZE, "textErased": False}
        print(asset_id, "ok")
    MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), "utf-8")


if __name__ == "__main__":
    main(sys.argv[1])
