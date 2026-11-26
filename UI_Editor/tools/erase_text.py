"""Erase the text baked into the UI artwork so the game can draw its own text.

Each region is a box (x0, y0, x1, y1) in the 1280x720 canvas. Inside a box, pixels whose
colour is far from the box's typical paper/wood colour are treated as ink, grown by a couple
of pixels, and filled from the surrounding texture with OpenCV inpainting. Alpha is kept.

Run:  uv run --with opencv-python-headless --with numpy python -I erase_text.py <src_dir> <out_dir>
"""
import sys
from pathlib import Path

import cv2
import numpy as np

REGIONS = {
    "광장 게시판.png": [
        (555, 150, 730, 192),
        (425, 272, 572, 310), (425, 340, 572, 378), (425, 408, 572, 446), (425, 476, 572, 514),
        (735, 278, 842, 306),
        (828, 543, 882, 572),
    ],
    "대굴 의뢰.png": [
        (540, 172, 742, 212),
        (606, 280, 724, 312), (606, 316, 678, 352), (606, 360, 678, 396),
        (622, 416, 722, 448), (770, 416, 870, 448),
        (478, 496, 832, 532),
    ],
    "일시정지.png": [
        (558, 138, 717, 187),
        (588, 248, 692, 280), (523, 323, 757, 362), (583, 401, 697, 441),
    ],
    "이름 정하기.png": [
        (403, 236, 842, 288), (343, 313, 902, 347), (303, 358, 407, 387),
        (313, 426, 337, 444), (893, 408, 977, 438), (858, 488, 957, 520),
    ],
    "이름.png": [
        (548, 232, 727, 282), (368, 313, 912, 347), (303, 358, 387, 387),
        (313, 426, 337, 444), (893, 408, 977, 438), (856, 488, 954, 520),
    ],
    "처음부터 다시.png": [
        (488, 178, 797, 222), (463, 343, 817, 380),
        (488, 503, 547, 532), (723, 503, 837, 534),
    ],
    "산책도장.png": [
        (573, 180, 707, 220), (523, 390, 757, 418),
    ],
    "레시피 연습.png": [
        (396, 143, 554, 177),
    ],
    "덜컹상회.png": [
        (568, 98, 712, 144),
        (288, 283, 482, 337), (548, 423, 742, 477),
        (598, 323, 692, 355), (338, 465, 432, 499),
        (858, 256, 957, 292), (818, 410, 1002, 442), (838, 458, 987, 494),
        (913, 556, 977, 590),
    ],
}

# How far (in RGB distance) a pixel must be from the box's typical colour to count as ink.
INK_DISTANCE = 70


def ink_mask(rgb: np.ndarray, box) -> np.ndarray:
    x0, y0, x1, y1 = box
    patch = rgb[y0:y1, x0:x1].astype(np.int32)
    typical = np.median(patch.reshape(-1, 3), axis=0)
    distance = np.sqrt(((patch - typical) ** 2).sum(axis=2))
    mask = (distance > INK_DISTANCE).astype(np.uint8) * 255
    mask = cv2.dilate(mask, np.ones((3, 3), np.uint8), iterations=2)
    full = np.zeros(rgb.shape[:2], np.uint8)
    full[y0:y1, x0:x1] = mask
    return full


def main(src_dir: Path, out_dir: Path) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    for name, boxes in REGIONS.items():
        data = np.fromfile(str(src_dir / name), np.uint8)
        bgra = cv2.imdecode(data, cv2.IMREAD_UNCHANGED)
        bgr, alpha = bgra[:, :, :3].copy(), bgra[:, :, 3]
        rgb = cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)
        mask = np.zeros(bgr.shape[:2], np.uint8)
        for box in boxes:
            mask |= ink_mask(rgb, box)
        cleaned = cv2.inpaint(bgr, mask, 5, cv2.INPAINT_TELEA)
        out = np.dstack([cleaned, alpha])
        ok, buf = cv2.imencode(".png", out)
        buf.tofile(str(out_dir / name))
        print(f"{name}: {len(boxes)} boxes, {int(mask.sum() / 255)} px erased")


if __name__ == "__main__":
    main(Path(sys.argv[1]), Path(sys.argv[2]))
