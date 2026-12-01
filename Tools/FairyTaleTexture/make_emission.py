"""'<이름>_BaseColor copy.png' 에서 빛날 부분(투명하게 지운 곳, 또는 흰색으로 칠한 곳)을 찾아
같은 폴더에 '<이름>_BaseColor_Emission.png' 발광 맵을 만든다.

  python make_emission.py            # Assets/ART 아래 모든 '* copy.png'
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

UNITY = Path(__file__).resolve().parents[2] / "Unity6.6_BreadRecipe"
ART = UNITY / "Assets" / "ART"
GLOW = np.array([1.0, 0.80, 0.52])  # 따뜻한 등불빛, 밝기는 머티리얼/DayCycle 에서 조절


def mask_of(copy: Path, original: Path):
    im = Image.open(copy)
    if im.mode in ("RGBA", "LA") or "transparency" in im.info:
        a = np.asarray(im.convert("RGBA"))[..., 3]
        return a < 128
    # 알파 없이 흰색으로 칠한 경우: 원본에선 흰색이 아니던 곳이 새로 흰색이 된 부분.
    c = np.asarray(im.convert("RGB")).astype(int)
    o = np.asarray(Image.open(original).convert("RGB")).astype(int)
    return (c.min(-1) >= 245) & (o.min(-1) < 215)


def build(copy: Path):
    original = copy.with_name(copy.name.replace(" copy.png", ".png"))
    m = mask_of(copy, original)
    # 가장자리를 살짝 번지게 (2048 기준 약 3px), 안쪽은 꽉 차게.
    img = Image.fromarray((m * 255).astype(np.uint8), "L")
    soft = np.asarray(img.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(2.5))).astype(float) / 255
    soft = np.maximum(soft, m.astype(float))
    rgb = (soft[..., None] * GLOW * 255 + 0.5).astype(np.uint8)
    out = original.with_name(original.stem + "_Emission.png")
    Image.fromarray(rgb, "RGB").save(out)
    print(f"{out.relative_to(UNITY)}  glow area {m.mean() * 100:.2f}%")


if __name__ == "__main__":
    files = [Path(a).resolve() for a in sys.argv[1:]] or sorted(ART.rglob("* copy.png"))
    for f in files:
        build(f)
