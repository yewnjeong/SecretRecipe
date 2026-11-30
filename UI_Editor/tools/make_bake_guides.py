"""Make the baking drag guides (dashed line + start/end dots) editable in the layout editor.

- "굽기 3 · 성형" gets one screen per bread (bake_shape_1..7, bake_shape_star for the star garnish),
  each with that bread's art where the game draws it today.
- "굽기 4 · 기술 바삭하게" gets screens for its other two pictures (bake_crisp_baguette, bake_crisp_star).
- Every shaping, butter, filling and spraying screen gets a "guide" layer: the path the player drags
  along, as points relative to the layer's box (flat [u0, v0, u1, v1, ...]). The game reads it
  (BreadAdventure.Bake.cs); without it, the built-in path is used.

The starting guides are the game's built-in paths, carried through the same art-layer move the game
does (Follow), simplified to a handful of points so they are easy to drag.
Existing guide layers and per-bread screens are left alone, so it is safe to run again.

Run:  uv run --no-project --with pillow python -I make_bake_guides.py
"""
import copy
import json
import math
import re
import shutil
from pathlib import Path

from PIL import Image

EDITOR = Path(__file__).resolve().parents[1]
LAYOUT = EDITOR / "layout.json"
MANIFEST = EDITOR / "assets" / "manifest.json"
BAKE_UI = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI"
CODE = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "BreadAdventure.Bake.cs"

# Same numbers as BreadAdventure.Bake.cs: the step is drawn in panel coordinates scaled into the notebook.
BAKE_ORIGIN = (21, 20)
CONTENT = (26, 145, 748, 515)
PAGE = (384, 165, 495, 440)
SCALE = min(PAGE[2] / CONTENT[2], PAGE[3] / CONTENT[3])
OFFSET = (PAGE[0] + PAGE[2] / 2 - CONTENT[2] * SCALE / 2 - (BAKE_ORIGIN[0] + CONTENT[0]) * SCALE,
          PAGE[1] + PAGE[3] / 2 - CONTENT[3] * SCALE / 2 - (BAKE_ORIGIN[1] + CONTENT[1]) * SCALE)

SHAPE_ART = [(113, 238, 562, 340), (146, 317, 506, 146), (211, 237, 349, 330), (204, 277, 380, 240),
             (185, 285, 427, 268), (242, 252, 304, 288), (210, 230, 367, 343), (233, 234, 322, 307)]
STAR_ART = (243, 244, 311, 288)
BREADS = ["식빵", "바게트", "깜빠뉴", "크루아상", "버터 결 식빵", "케이크", "딸기 크림 크루아상", "별꽃빵"]
BUTTER_ART, FILLING_ART, CRISP_ART = (207, 241, 384, 280), (212, 222, 383, 310), (276, 276, 294, 265)
SPRAYER_REST = (148, 281, 190, 121)
CRISP = {  # picture: (bread rect, left, right, lineY, startX), as in DrawCrispBake
    1: ((192, 336, 403, 120), 185, 602, 396, 176),
    7: ((274, 286, 250, 232), 237, 560, 408, 228),
    2: ((276, 276, 294, 265), 240, 601, 408, 239),
}


def to_canvas(d):  # drawing coordinates (panel + BakeOrigin) -> 1280x720 canvas
    return (d[0] * SCALE + OFFSET[0], d[1] * SCALE + OFFSET[1])


def panel_of(layer):  # B(): a layer's rect in panel coordinates
    x = (layer["x"] - OFFSET[0]) / SCALE - BAKE_ORIGIN[0]
    y = (layer["y"] - OFFSET[1]) / SCALE - BAKE_ORIGIN[1]
    return (x, y, layer["w"] / SCALE, layer["h"] / SCALE)


def follow_rect(now, start, r):
    kx, ky = now[2] / start[2], now[3] / start[3]
    return (now[0] + (r[0] - start[0]) * kx, now[1] + (r[1] - start[1]) * ky, r[2] * kx, r[3] * ky)


def follow_point(now, start, d):  # d in drawing coordinates
    px, py = d[0] - BAKE_ORIGIN[0], d[1] - BAKE_ORIGIN[1]
    return (now[0] + (px - start[0]) * now[2] / start[2] + BAKE_ORIGIN[0],
            now[1] + (py - start[1]) * now[3] / start[3] + BAKE_ORIGIN[1])


def rect_to_canvas(r):
    x, y = to_canvas((r[0] + BAKE_ORIGIN[0], r[1] + BAKE_ORIGIN[1]))
    return {"x": round(x, 1), "y": round(y, 1), "w": round(r[2] * SCALE, 1), "h": round(r[3] * SCALE, 1)}


# ---------- the built-in paths ----------

def code_paths():
    src = CODE.read_text("utf-8")
    out = {}
    for name in ("BaguettePath", "CampagnePath", "CrescentPath", "ZigzagPath", "CakePath", "SpiralPath", "StarPath"):
        body = re.search(name + r"\s*=\s*\{(.*?)\};", src, re.S).group(1)
        nums = [float(v.rstrip("f")) for v in re.findall(r"-?\d+(?:\.\d+)?f?", body)]
        out[name] = [(nums[i] + BAKE_ORIGIN[0], nums[i + 1] + BAKE_ORIGIN[1]) for i in range(0, len(nums), 2)]
    return out


def loaf_outline():
    left, right, top, bottom, radius = 187, 601, 302, 473, 16
    line = [(217, top)]

    def corner(cx, cy, start):
        for step in range(10):
            a = math.radians(start + step * 10)
            line.append((cx + math.cos(a) * radius, cy + math.sin(a) * radius))
    corner(right - radius, top + radius, -90)
    corner(right - radius, bottom - radius, 0)
    corner(left + radius, bottom - radius, 90)
    line.append((left, top + radius))
    return [(x + BAKE_ORIGIN[0], y + BAKE_ORIGIN[1]) for x, y in line]


def petal_outline():
    line = []
    for i in range(257):
        a = math.pi * 1.1 + math.pi * 2 * i / 256
        r = 124 * (.8 - .2 * math.sin(5 * a))
        line.append((394 + math.cos(a) * r + BAKE_ORIGIN[0], 388 + math.sin(a) * r * .95 + BAKE_ORIGIN[1]))
    return line


def simplify(points, eps):
    """Douglas-Peucker: drop points that sit within eps of the line through their neighbours."""
    if len(points) < 3:
        return points
    (x0, y0), (x1, y1) = points[0], points[-1]
    dx, dy = x1 - x0, y1 - y0
    norm = math.hypot(dx, dy)
    def dist(p):
        if norm < 1e-6:  # closed loop: start and end are the same point
            return math.hypot(p[0] - x0, p[1] - y0)
        return abs(dy * p[0] - dx * p[1] + x1 * y0 - y1 * x0) / norm
    i, d = max(((i, dist(p)) for i, p in enumerate(points[1:-1], 1)), key=lambda t: t[1])
    if d <= eps:
        return [points[0], points[-1]]
    return simplify(points[:i + 1], eps)[:-1] + simplify(points[i:], eps)


def guide_layer(canvas_points, name, pad=6):
    xs, ys = [p[0] for p in canvas_points], [p[1] for p in canvas_points]
    x0, y0 = min(xs) - pad, min(ys) - pad
    w, h = max(xs) - min(xs) + 2 * pad, max(ys) - min(ys) + 2 * pad
    flat = []
    for x, y in canvas_points:
        flat += [round((x - x0) / w, 4), round((y - y0) / h, 4)]
    return {"id": "guide", "type": "guide", "name": name, "x": round(x0, 1), "y": round(y0, 1), "w": round(w, 1), "h": round(h, 1),
            "points": flat, "opacity": 1, "hidden": False, "locked": False}


# ---------- editor assets ----------

def register_art(manifest, key, file, label):
    if key in manifest:
        return
    src = BAKE_UI / file
    dst = EDITOR / "assets" / "bake" / file
    if not dst.exists():
        shutil.copyfile(src, dst)
    w, h = Image.open(dst).size
    manifest[key] = {"label": label, "file": f"assets/bake/{file}", "source": f"BakeUI/{file}", "x": 0, "y": 0,
                     "w": round(w / 2 * SCALE), "h": round(h / 2 * SCALE), "textErased": False}  # art is 2x panel px


def main():
    layout = json.loads(LAYOUT.read_text("utf-8"))
    manifest = json.loads(MANIFEST.read_text("utf-8"))
    screens = layout["spaces"][0]["screens"]
    by_key = {s["key"]: s for s in screens}
    paths = code_paths()
    builtin = [loaf_outline(), paths["BaguettePath"], paths["CampagnePath"], paths["CrescentPath"], paths["ZigzagPath"],
               paths["CakePath"], paths["SpiralPath"], petal_outline()]
    star = paths["StarPath"]

    def layer(screen, lid):
        return next((l for l in screen["layers"] if l["id"] == lid), None)

    def add_screen(base, key, title, art_asset, art_rect_panel, extra=None):
        if key in by_key:
            return by_key[key], False
        s = copy.deepcopy(base)
        s["key"], s["title"] = key, title
        s["layers"] = [l for l in s["layers"] if l["id"] != "guide"]
        art = layer(s, "art")
        art.update(asset=art_asset, **rect_to_canvas(art_rect_panel))
        if extra:
            extra(s)
        screens.insert(screens.index(base) + 1 + sum(1 for x in screens if x["key"].startswith(base["key"] + "_")), s)
        by_key[key] = s
        return s, True

    def ensure_guide(screen, canvas_points, name, eps=1.4):
        if layer(screen, "guide"):
            return False
        pts = simplify(canvas_points, eps)
        screen["layers"].append(guide_layer(pts, name))
        return len(pts)

    report = []
    # shaping: one screen per bread + the star garnish
    shape = by_key["bake_shape"]
    art_now = panel_of(layer(shape, "art"))
    for n in range(8):
        follow = lambda d: to_canvas(follow_point(art_now, SHAPE_ART[0], d))
        if n == 0:
            s = shape
        else:
            register_art(manifest, f"bake_shape_{n}", f"shape_{n}.png", f"굽기 · 성형 {BREADS[n]}")
            s, _ = add_screen(shape, f"bake_shape_{n}", f"굽기 3 · 성형 ({BREADS[n]})", f"bake_shape_{n}",
                              follow_rect(art_now, SHAPE_ART[0], SHAPE_ART[n]))
            s["note"] = f"{BREADS[n]} 성형 화면이에요. 점선(따라 그리는 길)의 점을 끌어 옮기고, 선 위를 더블클릭하면 점이 생기고, 점을 우클릭하면 지워져요."
        report.append((s["key"], ensure_guide(s, [follow(d) for d in builtin[n]], "따라 그리는 길")))
    shape["note"] = "식빵 성형 화면이에요(빵마다 화면이 따로 있어요). 점선(따라 그리는 길)의 점을 끌어 옮기고, 선 위를 더블클릭하면 점이 생기고, 점을 우클릭하면 지워져요."
    register_art(manifest, "bake_shape_7b", "shape_7b.png", "굽기 · 성형 별 장식")
    s, _ = add_screen(shape, "bake_shape_star", "굽기 3 · 성형 (별꽃빵 별 장식)", "bake_shape_7b",
                      follow_rect(art_now, SHAPE_ART[0], STAR_ART))
    s["note"] = "별꽃빵의 두 번째 성형(별 장식)이에요."
    report.append((s["key"], ensure_guide(s, [to_canvas(follow_point(art_now, SHAPE_ART[0], d)) for d in star], "따라 그리는 길")))

    # butter fold and sweet filling: one straight line each, dragged left to right
    for key, art_start, left, right, y, name in (("bake_butter", BUTTER_ART, 183, 614, 381, "끌어 접는 선"),
                                                 ("bake_filling", FILLING_ART, 161, 626, 396, "크림 채우는 선")):
        s = by_key[key]
        now = panel_of(layer(s, "art"))
        pts = [to_canvas(follow_point(now, art_start, (x + BAKE_ORIGIN[0], y + BAKE_ORIGIN[1]))) for x in (left, right)]
        report.append((key, ensure_guide(s, pts, name)))
        s["note"] = f"{name}은 왼쪽 점에서 오른쪽 점까지 가로로 끌어요. 점을 끌어 위치·길이를 바꿀 수 있어요(가로선으로 써요)."

    # spraying: the round loaf screen + baguette and star pictures
    crisp = by_key["bake_crisp"]
    art_now = panel_of(layer(crisp, "art"))
    spray_now = panel_of(layer(crisp, "sprayer"))
    for pic, key, title in ((2, "bake_crisp", None), (1, "bake_crisp_baguette", "굽기 4 · 기술 바삭하게 (바게트)"),
                            (7, "bake_crisp_star", "굽기 4 · 기술 바삭하게 (별 장식)")):
        bread, left, right, y, start_x = CRISP[pic]
        rest = (start_x - 91, y - 127, 190, 121)
        if pic == 2:
            s = crisp
        else:
            register_art(manifest, f"bake_tech_{pic}", f"tech_{pic}.png", f"굽기 · 바삭하게 {'바게트' if pic == 1 else '별 장식'}")
            def place_sprayer(scr, rest=rest):
                layer(scr, "sprayer").update(**rect_to_canvas(follow_rect(spray_now, SPRAYER_REST, rest)))
            s, _ = add_screen(crisp, key, title, f"bake_tech_{pic}", follow_rect(art_now, CRISP_ART, bread), place_sprayer)
        pts = [to_canvas(follow_point(art_now, CRISP_ART, (x + BAKE_ORIGIN[0], y + BAKE_ORIGIN[1]))) for x in (left, right)]
        report.append((s["key"], ensure_guide(s, pts, "분무 선")))
        s["note"] = "분무 선은 왼쪽 점에서 오른쪽 점까지 가로로 훑어요. 분무기는 처음 놓이는 자리예요."

    layout["rev"] = layout.get("rev", 0) + 1
    LAYOUT.write_text(json.dumps(layout, ensure_ascii=False, indent=2), "utf-8")
    MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), "utf-8")
    for key, n in report:
        print(key, "guide points:", n if n else "kept")


if __name__ == "__main__":
    main()
