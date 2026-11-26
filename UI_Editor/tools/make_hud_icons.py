"""Render the HUD stat icons (SVG -> 256px PNG), cut a small label plate out of the quest
panel art, and register both in the editor's asset manifest.

Run:  uv run --no-project --with resvg-py --with opencv-python-headless --with numpy python -I make_hud_icons.py <raw_dir>
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np
import resvg_py

EDITOR = Path(__file__).resolve().parents[1]
ICONS = EDITOR / "assets" / "icons"
SPRITES = EDITOR / "assets" / "sprites"
MANIFEST = EDITOR / "assets" / "manifest.json"

NEW = {
    "icon_coin_drawn": "코인 아이콘 (직접 그림)",
    "icon_sample_bread_drawn": "시식 빵 아이콘 (직접 그림)",
    "icon_goodwill_drawn": "호감도 아이콘 (직접 그림)",
}


def main(raw: Path) -> None:
    manifest = json.loads(MANIFEST.read_text("utf-8"))
    for asset_id, label in NEW.items():
        svg = (ICONS / f"{asset_id.removesuffix('_drawn')}.svg").read_text("utf-8")
        png = bytes(resvg_py.svg_to_bytes(svg_string=svg, width=256, height=256))
        (SPRITES / f"{asset_id}.png").write_bytes(png)
        manifest[asset_id] = {"label": label, "file": f"assets/sprites/{asset_id}.png", "source": f"icons/{asset_id}.svg",
                              "x": 0, "y": 0, "w": 256, "h": 256, "textErased": False}

    # The quest panel's side tab doubles as a small plate behind each number.
    panel = cv2.imdecode(np.fromfile(str(raw / "상단 패널.png"), np.uint8), cv2.IMREAD_UNCHANGED)
    tab = panel[122:214, 494:704]
    ys, xs = np.nonzero(tab[:, :, 3] > 8)
    tab = tab[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    cv2.imencode(".png", tab)[1].tofile(str(SPRITES / "stat_plate.png"))
    manifest["stat_plate"] = {"label": "수치 받침(탭)", "file": "assets/sprites/stat_plate.png", "source": "상단 패널.png 오른쪽 탭",
                              "x": 0, "y": 0, "w": int(tab.shape[1]), "h": int(tab.shape[0]), "textErased": False}

    MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), "utf-8")
    print("plate", tab.shape[1], "x", tab.shape[0])


if __name__ == "__main__":
    main(Path(sys.argv[1]))
