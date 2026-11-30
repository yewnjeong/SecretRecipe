"""Burnt versions of the finished-bread pictures, shown when a bake fails ("엉뚱한 빵").

Each Resources/BakeUI/result_N.png gets a result_N_burnt.png beside it: the crust is pulled toward
scorched brown, darker toward the rim (it burns from the outside in), with a few charred patches and
a faint grey haze. result_0_burnt is also added to the editor for laying out the failed screen.

Run:  uv run --no-project --with pillow --with numpy --with opencv-python-headless python -I make_burnt_breads.py
"""
import json
from pathlib import Path

import cv2
import numpy as np

EDITOR = Path(__file__).resolve().parents[1]
BAKE_UI = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI"
MANIFEST = EDITOR / "assets" / "manifest.json"

# toast ramp by brightness: charcoal -> burnt umber -> dark toast (BGR)
RAMP = np.array([[18, 20, 26], [22, 38, 66], [40, 72, 118], [86, 128, 168]], float)


def burn(img, seed):
    bgr, a = img[..., :3].astype(float), img[..., 3].astype(float) / 255
    lum = cv2.cvtColor(img[..., :3], cv2.COLOR_BGR2GRAY).astype(float) / 255
    # 0 at the rim, 1 deep inside: the rim burns hardest
    inside = cv2.distanceTransform((a > .5).astype(np.uint8), cv2.DIST_L2, 5)
    inside = np.clip(inside / max(inside.max() * .45, 1), 0, 1)
    rng = np.random.default_rng(seed)
    noise = cv2.GaussianBlur(rng.random(lum.shape), (0, 0), 9)
    noise = (noise - noise.min()) / max(np.ptp(noise), 1e-6)
    t = np.clip(lum * .85 * (.55 + .45 * inside) - (noise > .72) * .25, 0, 1)
    pos = t * (len(RAMP) - 1)
    lo = np.floor(pos).astype(int).clip(0, len(RAMP) - 2)
    f = (pos - lo)[..., None]
    toast = RAMP[lo] * (1 - f) + RAMP[lo + 1] * f
    out = bgr * .18 + toast * .82                       # keep a little of the original detail
    out = out * .9 + np.array([60, 60, 62]) * .1        # faint smoky haze
    res = img.copy()
    res[..., :3] = np.clip(out, 0, 255).astype(np.uint8)
    return res


def main():
    n = 0
    for src in sorted(BAKE_UI.glob("result_[0-9].png")):
        img = cv2.imread(str(src), cv2.IMREAD_UNCHANGED)
        out = burn(img, int(src.stem[-1]))
        cv2.imwrite(str(src.with_name(src.stem + "_burnt.png")), out)
        n += 1
        if src.stem == "result_0":
            cv2.imwrite(str(EDITOR / "assets" / "bake" / "result_0_burnt.png"), out)
    manifest = json.loads(MANIFEST.read_text("utf-8"))
    base = manifest["bake_result_0"]
    manifest["bake_result_0_burnt"] = {**base, "label": "굽기 · 탄 빵 (실패작)", "file": "assets/bake/result_0_burnt.png",
                                       "source": "BakeUI/result_0_burnt.png"}
    MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), "utf-8")
    print("burnt", n)


if __name__ == "__main__":
    main()
