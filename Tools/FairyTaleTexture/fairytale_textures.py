"""동화풍 텍스처 색감 일괄 보정.

원본은 BreadRecipe/_원본텍스처_백업/ 에 경로 그대로 복사해 두고, 보정은 항상 그 원본에서 다시 계산한다
(여러 번 돌려도 보정이 겹치지 않음).

  python fairytale_textures.py apply      # 백업(없을 때만) 후 보정 적용
  python fairytale_textures.py restore    # 백업 원본으로 되돌리기
  python fairytale_textures.py preview    # 적용하지 않고 전/후 비교 시트만 생성
"""
import hashlib
import json
import shutil
import sys
import time
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
UNITY = ROOT / "Unity6.6_BreadRecipe"
ART = UNITY / "Assets" / "ART"
BACKUP = ROOT / "_원본텍스처_백업"

SKIP = ("normal", "mask", "_ao.", "rough", "metal", "height", "blobshadow", " copy", "_emission")
# 캐릭터는 피부·털 색이 튀지 않게 절반 세기만.
SOFT = ("/NPC/", "/Player/")
# 원본이 특히 어둡고 탁한 텍스처는 더 세게 (레퍼런스의 밝은 연두 나뭇잎).
STRONG = {"TreeLeaf_BaseColor": 1.8}


def targets():
    for p in sorted(ART.rglob("*")):
        if p.suffix.lower() not in (".png", ".jpg", ".tga"):
            continue
        if any(s in p.name.lower() for s in SKIP) or p.stem.upper().endswith("_N"):
            continue
        meta = p.with_name(p.name + ".meta")
        if meta.exists() and "textureType: 1\n" in meta.read_text(encoding="utf-8", errors="ignore"):
            continue  # 노멀맵으로 임포트된 텍스처
        yield p


def bump(h, centre, half):
    """centre±half 에서 1→0 으로 부드럽게 줄어드는 색조 가중치 (원형 색상환)."""
    d = np.abs((h - centre + 180) % 360 - 180)
    t = np.clip(1 - d / half, 0, 1)
    return t * t * (3 - 2 * t)


def rgb_to_hsv(rgb):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = rgb.max(-1)
    mn = rgb.min(-1)
    d = mx - mn
    h = np.zeros_like(mx)
    m = d > 1e-6
    rm = m & (mx == r)
    gm = m & (mx == g) & ~rm
    bm = m & ~rm & ~gm
    h[rm] = ((g - b)[rm] / d[rm]) % 6
    h[gm] = (b - r)[gm] / d[gm] + 2
    h[bm] = (r - g)[bm] / d[bm] + 4
    h *= 60
    s = np.where(mx > 1e-6, d / np.maximum(mx, 1e-6), 0)
    return h, s, mx


def hsv_to_rgb(h, s, v):
    h = (h % 360) / 60
    i = np.floor(h).astype(int) % 6
    f = h - np.floor(h)
    p = v * (1 - s)
    q = v * (1 - s * f)
    t = v * (1 - s * (1 - f))
    choices = [
        np.stack([v, t, p], -1), np.stack([q, v, p], -1), np.stack([p, v, t], -1),
        np.stack([p, q, v], -1), np.stack([t, p, v], -1), np.stack([v, p, q], -1),
    ]
    out = np.zeros(h.shape + (3,))
    for k in range(6):
        out[i == k] = choices[k][i == k]
    return out


def grade(rgb, strength=1.0):
    """rgb: 0..1 float. 레퍼런스(맑은 연두 풀, 밝은 황토 흙, 진한 분홍/빨강, 맑은 하늘색) 방향으로."""
    h, s, v = rgb_to_hsv(rgb)
    green = bump(h, 108, 52)      # 올리브(약 60°)~청록까지의 초록, 황토(45°)는 제외
    warm = np.maximum(bump(h, 25, 40), bump(h, 340, 30))  # 빨강·주황·분홍
    yellow = bump(h, 50, 18)      # 노랑·황토
    blue = bump(h, 205, 45)
    # 채도가 낮은 픽셀(회색 돌, 흰색)은 거의 건드리지 않음.
    chroma = np.clip(s / 0.18, 0, 1)

    k = strength * chroma
    # 올리브 초록 → 싱그러운 연두, 청록 → 초록 쪽으로 당김
    h = h + (100 - h) * 0.3 * green * k
    amount = k * (0.45 * green + 0.14 * warm + 0.04 * yellow + 0.18 * blue) + 0.06 * strength
    # 중간 채도를 주로 올리고 이미 진한 색은 덜 올림 (형광 방지)
    s = 1 - (1 - np.clip(s, 0, 1)) ** (1 + amount)
    # 전체를 살짝 밝게(파스텔 동화톤), 초록·노랑은 더
    lift = 0.90 - 0.10 * k * green
    lift = 1 - (1 - lift) * strength
    v = np.clip(v, 0, 1) ** lift
    v = np.clip(v * (1 + 0.08 * k * green), 0, 1)
    out = hsv_to_rgb(h, s, v)
    # 아주 약한 따뜻함 (그림자 쪽 청회색 → 따뜻한 회색)
    warmth = 0.015 * strength
    out[..., 0] += warmth
    out[..., 2] -= warmth
    return np.clip(out, 0, 1)


def process(src: Path, dst: Path, strength: float):
    im = Image.open(src)
    mode = im.mode
    rgba = im.convert("RGBA")
    a = np.asarray(rgba).astype(np.float64) / 255
    a[..., :3] = grade(a[..., :3], strength)
    out = Image.fromarray((a * 255 + 0.5).astype(np.uint8), "RGBA")
    if mode in ("RGB", "P", "L"):
        out = out.convert("RGB")
    # Unity 가 막 바뀐 파일을 임포트하느라 잠깐 잠그는 경우가 있어 몇 번 다시 시도한다.
    for attempt in range(20):
        try:
            if dst.suffix.lower() == ".jpg":
                out.convert("RGB").save(dst, quality=95)
            else:
                out.save(dst)
            return
        except OSError:
            if attempt == 19:
                raise
            time.sleep(0.5)


def strength_for(p: Path):
    if p.stem in STRONG:
        return STRONG[p.stem]
    rel = "/" + p.relative_to(UNITY).as_posix()
    return 0.5 if any(s in rel for s in SOFT) else 1.0


def backup_of(p: Path):
    return BACKUP / p.relative_to(UNITY)


MANIFEST = BACKUP / "graded_hashes.json"


def file_hash(p: Path):
    return hashlib.sha1(p.read_bytes()).hexdigest()


def apply():
    graded = json.loads(MANIFEST.read_text(encoding="utf-8")) if MANIFEST.exists() else {}
    n = 0
    for p in targets():
        key = p.relative_to(UNITY).as_posix()
        b = backup_of(p)
        # 백업이 없거나, 보정 뒤에 파일이 바뀌었으면(지형 다시 굽기·다시 칠하기) 지금 파일을 새 원본으로 삼는다.
        if not b.exists() or (key in graded and graded[key] != file_hash(p)):
            b.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(p, b)
            print("new original", key)
        process(b, p, strength_for(p))
        graded[key] = file_hash(p)
        n += 1
    BACKUP.mkdir(parents=True, exist_ok=True)
    MANIFEST.write_text(json.dumps(graded, indent=1, ensure_ascii=False), encoding="utf-8")
    print(f"{n} textures graded; originals in {BACKUP}")


def restore():
    n = 0
    for b in BACKUP.rglob("*"):
        if b.is_file() and b != MANIFEST:
            dst = UNITY / b.relative_to(BACKUP)
            shutil.copy2(b, dst)
            n += 1
    print(f"{n} textures restored")


def preview(out_path):
    tiles = []
    for p in targets():
        src = backup_of(p) if backup_of(p).exists() else p
        im = Image.open(src).convert("RGB")
        im.thumbnail((128, 128))
        a = np.asarray(im).astype(np.float64) / 255
        g = Image.fromarray((grade(a, strength_for(p)) * 255 + 0.5).astype(np.uint8))
        tile = Image.new("RGB", (260, 130), (40, 40, 40))
        tile.paste(im, (0, 0))
        tile.paste(g, (130, 0))
        tiles.append(tile)
    cols = 8
    rows = (len(tiles) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * 264, rows * 134), (20, 20, 20))
    for i, t in enumerate(tiles):
        sheet.paste(t, ((i % cols) * 264, (i // cols) * 134))
    sheet.save(out_path)
    print(len(tiles), "tiles ->", out_path)


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "preview"
    if cmd == "apply":
        apply()
    elif cmd == "restore":
        restore()
    else:
        preview(sys.argv[2] if len(sys.argv) > 2 else "preview.png")
