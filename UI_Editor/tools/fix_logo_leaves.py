"""The uploaded title logo (up_61c36290c3) has leaves running into the picture's edge, so they
end in a flat cut: two leaves on the right, the tip of a leaf on the left.

This writes a fixed copy with some empty margin where every cut leaf is grown out into a pointed
tip: past the old edge, the leaf's last column of pixels (outline, colour bands, glow) is
squeezed thinner and thinner until it closes, following the leaf's direction. The original upload
is left as it is; the fixed copy is added as its own upload and the title screen is pointed at it,
keeping the logo exactly where it was on screen.

Run:  uv run --no-project --with numpy --with opencv-python-headless python -I fix_logo_leaves.py
"""
import json
import uuid
from pathlib import Path

import cv2
import numpy as np

EDITOR = Path(__file__).resolve().parents[1]
UPLOADS = EDITOR / "assets" / "uploads"
LAYOUT = EDITOR / "layout.json"
SRC_ID = "up_61c36290c3"
PAD = 70        # empty margin added on the left and right
TIP = 0.5       # tip length, as a share of the cut's height


def runs(alpha_col):
    """Stretches of a pixel column that something (solid, not just glow) passes through."""
    on = alpha_col > 20
    out, start = [], None
    for y, v in enumerate(list(on) + [False]):
        if v and start is None:
            start = y
        elif not v and start is not None:
            if alpha_col[start:y].max() > 120:
                out.append((start, y))
            start = None
    return out


def centre(alpha_col, y0, y1):
    a = alpha_col[y0:y1].astype(float)
    return y0 + (a * np.arange(len(a))).sum() / max(a.sum(), 1)


def grow_tips(img, edge_x, step):
    """Grow out every cut at column edge_x; step is +1 to grow right, -1 to grow left."""
    a = img[..., 3]
    for y0, y1 in runs(a[:, edge_x]):
        h = y1 - y0
        length = max(4, int(h * TIP))
        # which way the leaf heads: drift of its centre over the last columns before the edge
        back = [edge_x - step * k for k in range(1, 14)]
        cs = [centre(a[:, x], max(0, y0 - 6), min(img.shape[0], y1 + 6)) for x in back]
        slope = np.polyfit(np.arange(1, 14), cs, 1)[0] * -1  # change in y per column moving outward
        strip = img[y0:y1, edge_x - step:edge_x - step + 1].astype(float)  # 1-px-wide last good column
        c0 = (y0 + y1) / 2
        for i in range(1, length + 1):
            f = (1 - (i / length) ** 1.6) ** 0.6   # rounded leaf tip that closes to a point
            nh = h * f
            if nh < 1:
                break
            col = cv2.resize(strip, (1, max(1, int(round(nh)))), interpolation=cv2.INTER_AREA)
            cy = c0 + slope * i
            top = int(round(cy - len(col) / 2))
            x = edge_x + step * i
            for j, px in enumerate(col[:, 0]):
                y = top + j
                if 0 <= y < img.shape[0] and img[y, x, 3] < px[3]:
                    img[y, x] = px.astype(np.uint8)


def main():
    uploads = json.loads((UPLOADS / "uploads.json").read_text("utf-8"))
    src = cv2.imread(str(EDITOR / uploads[SRC_ID]["file"]), cv2.IMREAD_UNCHANGED)
    H, W = src.shape[:2]
    img = np.zeros((H, W + 2 * PAD, 4), np.uint8)
    img[:, PAD:PAD + W] = src
    # Use the second column in from each edge as "the edge": the outermost one is often half-cut.
    grow_tips(img, PAD + W - 2, +1)
    grow_tips(img, PAD + 1, -1)

    new_id = "up_" + uuid.uuid4().hex[:10]
    cv2.imwrite(str(UPLOADS / f"{new_id}.png"), img)
    uploads[new_id] = {"kind": "image", "label": uploads[SRC_ID]["label"] + " (잎 보정)", "w": int(img.shape[1]), "h": H,
                       "file": f"assets/uploads/{new_id}.png"}
    (UPLOADS / "uploads.json").write_text(json.dumps(uploads, ensure_ascii=False, indent=2), "utf-8")
    print(new_id, img.shape)


if __name__ == "__main__":
    main()
