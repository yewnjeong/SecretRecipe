"""Split the title illustration (assets/sprites/title_bg.png) into the pieces the animated
title screen needs, and write them to assets/title/:

- bg_clean.png     the picture with the open lid and every letter/bread/crumb painted out
- door_closed.png  the mailbox door, drawn to fit the opening (shown before it pops open)
- mouth_open.png   the open lid with the letter and croissants in the mailbox mouth, cut as-is
- item_*.png       every letter, bread and crumb lying on the grass, cut at its final spot
- grass_mask.png   where the grass is (white), used by the page to sway it
- title_motion.json  positions of all of the above in the 1672x941 picture

All coordinates below are pixels of the 1672x941 original. The outlines of things that overlap
the brick wall were traced by hand; on the grass, items are "everything that isn't green".

Run:  uv run --no-project --with numpy --with opencv-contrib-python-headless python -I make_title_motion.py
"""
import json
from pathlib import Path

import cv2
import numpy as np

EDITOR = Path(__file__).resolve().parents[1]
SRC = EDITOR / "assets" / "sprites" / "title_bg.png"
OUT = EDITOR / "assets" / "title"

GRASS_TOP = 580  # below this line, anything that isn't green is an item
ROCKS = [(150, 835, 150, 90), (1170, 875, 175, 85), (1565, 860, 110, 70)]  # ellipses kept as they are
POST = (1380, 0, 1570, 800)  # mailbox post and bracket, kept

# Parts of items that stick up over the brick wall, traced by hand.
CAKE = [(202, 588), (206, 570), (235, 518), (268, 505), (292, 498), (318, 486), (338, 474), (355, 478), (378, 508),
        (372, 535), (390, 548), (403, 575), (404, 600), (395, 615), (378, 640), (365, 667), (355, 672), (205, 597)]
WALL_TOPS = [
    CAKE,
    [(718, 600), (716, 545), (735, 524), (765, 526), (800, 540), (825, 570), (830, 600)],  # croissant
    [(835, 590), (840, 575), (975, 522), (985, 525), (1005, 565), (1020, 610)],             # letter
]
# Breads lying on top of letters, traced by hand (their colours are too close to the tan letters).
TRACED_BREADS = [
    CAKE,
    [(527, 640), (543, 629), (570, 620), (590, 617), (617, 619), (645, 627), (666, 645), (683, 665), (694, 690),
     (692, 718), (680, 740), (658, 752), (636, 753), (624, 742), (615, 722), (596, 720), (578, 703), (560, 683),
     (544, 666), (529, 655)],
    [(722, 532), (755, 523), (792, 533), (814, 553), (826, 575), (824, 607), (812, 628), (795, 634), (778, 623),
     (768, 612), (752, 608), (737, 597), (726, 582), (718, 560)],
    [(1018, 588), (1050, 578), (1085, 585), (1095, 610), (1090, 640), (1060, 650), (1030, 647), (1016, 625)],
    [(955, 725), (1115, 725), (1115, 815), (955, 815)],  # lone croissant: a box is enough
]
# Open lid + the letter and croissants stuck in the mailbox mouth.
MOUTH = [(1270, 312), (1285, 294), (1330, 286), (1398, 290), (1398, 440), (1410, 462), (1370, 500), (1300, 532),
         (1235, 552), (1165, 552), (1134, 532), (1136, 503), (1150, 486), (1150, 425), (1153, 403), (1262, 356), (1272, 345)]
LOOSE_CRUMBS = [(1150, 447, 14), (1133, 547, 12), (680, 540, 16), (1116, 550, 9), (512, 559, 14), (548, 569, 18)]  # crumbs on the wall
HINGE = (1402, 444)  # bottom of the mailbox opening, where the door swings
OPENING = (1317, 222, 1403, 444)  # door box: left, top, right, bottom
# Closed-door art: the front face of the closed mailbox picture uploaded in the layout editor
# (box: left, top, right, bottom in that picture). It's squeezed into OPENING and recoloured to
# the title picture's red. Without the file, a plain door is drawn instead.
DOOR_REF = EDITOR / "assets" / "uploads" / "up_f4cfbec11a.png"
DOOR_REF_BOX = (0, 150, 192, 398)
# The same scene redrawn with the mailbox closed (1362x768). Its whole mailbox is cut out and shown
# before the lid pops open. GrabCut hints are boxes in that picture; the fit maps it onto the
# original mailbox (post centre and knob top line up), and below FADE_FROM it fades into the
# original post so the grass in front stays live.
CLOSED_REF = EDITOR / "assets" / "title" / "src" / "mailbox_closed_ref.webp"
CLOSED_AREA = (1030, 70, 1330, 640)
CLOSED_SURE = [(1060, 200, 1300, 365), (1200, 380, 1240, 600), (1210, 95, 1240, 160), (1172, 140, 1196, 260)]
CLOSED_MAYBE = (1150, 80, 1265, 190)  # knob and flag
CLOSED_SCALE = 1.24
CLOSED_POST = (1220, 1490)  # post centre x: in that picture -> in the title picture
CLOSED_TOP = (82, 102)      # knob top y: same
FADE_FROM, FADE_TO = 555, 575
# While the closed mailbox is shown (and rattles), the open one must not peek out around it: a
# second background has the whole mailbox above the grass painted out with bricks.
MAILBOX_AREA = (1300, 88, 1622, 550)


def poly(points):
    return np.array(points, np.int32)


def item_mask(src_hsv, shape):
    h, s = src_hsv[..., 0], src_hsv[..., 1]
    green = (h >= 30) & (h <= 85) & (s > 60)
    m = np.zeros(shape, np.uint8)
    m[GRASS_TOP:][~green[GRASS_TOP:]] = 1
    for cx, cy, ax, ay in ROCKS:
        cv2.ellipse(m, (cx, cy), (ax, ay), 0, 0, 360, 0, -1)
    x0, y0, x1, y1 = POST
    m[y0:y1, x0:x1] = 0
    for p in WALL_TOPS:
        cv2.fillPoly(m, [poly(p)], 1)
    return cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8)), green


def split_items(mask):
    """One mask per item: traced breads are cut out of their cluster, what's left splits into
    letters (big parts) and crumbs (small parts)."""
    traced = []
    for p in TRACED_BREADS:
        t = np.zeros_like(mask)
        cv2.fillPoly(t, [poly(p)], 1)
        traced.append(t)
    # The three letters in the middle pile touch; tell them apart by where they lie.
    yy, xx = np.mgrid[0:mask.shape[0], 0:mask.shape[1]]
    zone = np.where(xx < 641, 0, np.where((xx >= 832) | ((xx >= 800) & (yy < 652)), 2, 1)).astype(np.uint8)
    n, lab, stats, _ = cv2.connectedComponentsWithStats(mask, 8)
    pieces = []
    for i in range(1, n):
        comp = (lab == i).astype(np.uint8)
        if stats[i, 4] < 150:
            continue
        rest = comp.copy()
        for t in traced:
            if (comp & t).sum() > 0.3 * t.sum():
                bread = rest & t
                pieces.append(("bread", bread))
                rest &= 1 - bread
        if rest.sum() == comp.sum() and stats[i, 4] < 1600:
            pieces.append(("crumb", comp))
            continue
        parts = [rest]
        if rest.sum() != comp.sum() and stats[i, 2] > 400:  # the middle pile
            parts = [rest & (zone == z) for z in range(3)]
        for part in parts:
            part = cv2.morphologyEx(part, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
            k, plab, pst, _ = cv2.connectedComponentsWithStats(part, 8)
            for j in range(1, k):
                a = int(pst[j, 4])
                if a >= 150:
                    pieces.append(("letter" if a >= 3000 else "crumb", (plab == j).astype(np.uint8)))
    return pieces


def shift_fill(img, mask, box):
    """Fill mask inside box from the rest of the box (OpenCV shift-map inpainting)."""
    x0, y0, x1, y1 = box
    mm = mask[y0:y1, x0:x1]
    if not mm.any():
        return
    crop = cv2.cvtColor(img[y0:y1, x0:x1], cv2.COLOR_BGR2LAB)
    dst = np.zeros_like(crop)
    cv2.xphoto.inpaint(crop, 1 - mm, dst, cv2.xphoto.INPAINT_SHIFTMAP)
    sel = mm.astype(bool)
    img[y0:y1, x0:x1][sel] = cv2.cvtColor(dst, cv2.COLOR_LAB2BGR)[sel]


def clean_background(src_bgr, items):
    m = items.copy()
    cv2.fillPoly(m, [poly(MOUTH)], 1)
    for x, y, r in LOOSE_CRUMBS:
        cv2.circle(m, (x, y), r, 1, -1)
    m = cv2.dilate(cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((2, 2), np.uint8)), np.ones((7, 7), np.uint8))
    out = src_bgr.copy()
    # Inside the mailbox opening: a smooth fill is enough, the door or the open lid always covers it.
    interior = m.copy()
    interior[:, :1321] = 0
    interior[:, 1402:] = 0
    interior[445:] = 0
    out = cv2.inpaint(out, interior, 5, cv2.INPAINT_TELEA)
    rest = m & (1 - interior)
    grass = rest.copy(); grass[:575] = 0
    wall = rest.copy(); wall[575:] = 0
    under = wall.copy(); under[:445] = 0; under[:, :1300] = 0
    wall &= 1 - under
    # Grass first, so the wall pass can't copy item scraps from the grass edge.
    shift_fill(out, grass, (0, 575, 1380, 941))
    shift_fill(out, wall, (560, 260, 1324, 620))
    shift_fill(out, under, (1000, 445, 1420, 620))
    shift_fill(out, wall, (0, 380, 560, 620))
    return out


def body_red(src_bgr):
    patch = src_bgr[320:380, 1440:1500].reshape(-1, 3).astype(float)
    return np.median(patch, axis=0)


def draw_door(src_bgr):
    """The mailbox door seen from the front-left: an arch filling the opening, in the box's red,
    with a dark outline, an inset rim and a small latch at the top."""
    x0, y0, x1, y1 = OPENING
    pad, k = 8, 4
    w, h = (x1 - x0 + 2 * pad) * k, (y1 - y0 + 2 * pad) * k
    canvas = np.zeros((h, w, 4), np.uint8)

    def arch(inset):
        left, right = (pad + inset) * k, (x1 - x0 + pad - inset) * k
        top, bottom = (pad + inset) * k, (y1 - y0 + pad) * k
        r = (right - left) // 2
        cy = top + int(r * 1.35)
        pts = [(left, bottom), (left, cy)]
        for a in np.linspace(np.pi, 2 * np.pi, 40):
            pts.append((int((left + right) / 2 + r * np.cos(a)), int(cy + r * 1.35 * np.sin(a))))
        pts += [(right, cy), (right, bottom)]
        return np.array(pts, np.int32)

    red = body_red(src_bgr)
    dark = np.array([30, 28, 90], float)  # outline, BGR
    cv2.fillPoly(canvas, [arch(0)], (*dark.tolist(), 255), cv2.LINE_AA)
    cv2.fillPoly(canvas, [arch(4)], (*(red * 0.82).tolist(), 255), cv2.LINE_AA)
    cv2.fillPoly(canvas, [arch(10)], (*red.tolist(), 255), cv2.LINE_AA)
    # soft shading: darker toward the bottom and right, like the box body
    # The three letters in the middle pile touch; tell them apart by where they lie.
    yy, xx = np.mgrid[0:h, 0:w]
    shade = 1 - 0.18 * (yy / h) - 0.12 * (xx / w)
    inner = np.zeros((h, w), np.uint8)
    cv2.fillPoly(inner, [arch(10)], 1)
    canvas[..., :3][inner > 0] = np.clip(canvas[..., :3][inner > 0] * shade[inner > 0, None], 0, 255)
    # highlight stroke along the left of the arch
    hl = arch(14)[1:30]
    cv2.polylines(canvas, [hl], False, (*np.clip(red * 1.35, 0, 255).tolist(), 255), 3 * k, cv2.LINE_AA)
    # latch at the top
    cx = w // 2
    cv2.rectangle(canvas, (cx - 7 * k, 2 * k), (cx + 7 * k, 16 * k), (*dark.tolist(), 255), -1, cv2.LINE_AA)
    cv2.rectangle(canvas, (cx - 5 * k, 4 * k), (cx + 5 * k, 14 * k), (60, 190, 240, 255), -1, cv2.LINE_AA)
    small = cv2.resize(canvas, (w // k, h // k), interpolation=cv2.INTER_AREA)
    return small, (x0 - pad, y0 - pad)


def red_pixels(bgr, alpha=None):
    hsv = cv2.cvtColor(bgr, cv2.COLOR_BGR2HSV).astype(int)
    m = ((hsv[..., 0] < 10) | (hsv[..., 0] > 170)) & (hsv[..., 1] > 100) & (hsv[..., 2] > 90)
    return m if alpha is None else m & (alpha > 200)


def door_from_reference(src_bgr):
    """The uploaded closed door, fitted to the opening and recoloured: its reds get the mean and
    spread (in Lab) of the title mailbox's reds, so it reads as the same painted metal."""
    ref = cv2.imread(str(DOOR_REF), cv2.IMREAD_UNCHANGED)
    x0, y0, x1, y1 = DOOR_REF_BOX
    door = ref[y0:y1, x0:x1].copy()
    ox0, oy0, ox1, oy1 = OPENING
    ox1 += 6  # a little wider so no gap shows between the door's top and the box
    door = cv2.resize(door, (ox1 - ox0, oy1 - oy0), interpolation=cv2.INTER_AREA)
    body = src_bgr[230:400, 1420:1590]
    target = cv2.cvtColor(body, cv2.COLOR_BGR2LAB).reshape(-1, 3)[red_pixels(body).ravel()].astype(float)
    lab = cv2.cvtColor(door[..., :3], cv2.COLOR_BGR2LAB).astype(float)
    mine = lab.reshape(-1, 3)[red_pixels(door[..., :3], door[..., 3]).ravel()]
    lab = (lab - mine.mean(0)) * (target.std(0) / np.maximum(mine.std(0), 1)) + target.mean(0)
    door[..., :3] = cv2.cvtColor(np.clip(lab, 0, 255).astype(np.uint8), cv2.COLOR_LAB2BGR)
    return door, (ox0, oy0)


def closed_mailbox(src_bgr):
    ref = cv2.imread(str(CLOSED_REF), cv2.IMREAD_COLOR) if CLOSED_REF.suffix != ".webp" else         cv2.cvtColor(np.array(__import__("PIL.Image", fromlist=["Image"]).open(CLOSED_REF).convert("RGB")), cv2.COLOR_RGB2BGR)
    mask = np.full(ref.shape[:2], cv2.GC_BGD, np.uint8)
    x0, y0, x1, y1 = CLOSED_AREA
    mask[y0:y1, x0:x1] = cv2.GC_PR_BGD
    x0, y0, x1, y1 = CLOSED_MAYBE
    mask[y0:y1, x0:x1] = cv2.GC_PR_FGD
    for x0, y0, x1, y1 in CLOSED_SURE:
        mask[y0:y1, x0:x1] = cv2.GC_FGD
    cv2.grabCut(ref, mask, None, np.zeros((1, 65)), np.zeros((1, 65)), 8, cv2.GC_INIT_WITH_MASK)
    m = ((mask == cv2.GC_FGD) | (mask == cv2.GC_PR_FGD)).astype(np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(m, 8)
    m = cv2.morphologyEx((lab == 1 + np.argmax(st[1:, 4])).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    # fit onto the title picture
    s = CLOSED_SCALE
    tx, ty = CLOSED_POST[1] - CLOSED_POST[0] * s, CLOSED_TOP[1] - CLOSED_TOP[0] * s
    H, W = src_bgr.shape[:2]
    M = np.float32([[s, 0, tx], [0, s, ty]])
    img = cv2.warpAffine(ref, M, (W, H), flags=cv2.INTER_CUBIC)
    alpha = cv2.warpAffine(m * 255, M, (W, H), flags=cv2.INTER_LINEAR)
    alpha = cv2.GaussianBlur(alpha, (3, 3), 0)
    ramp = np.clip((FADE_TO - np.arange(H)) / (FADE_TO - FADE_FROM), 0, 1)
    alpha = (alpha * ramp[:, None]).astype(np.uint8)
    # colour: match the redrawn mailbox's reds and the rest to the original mailbox, separately
    region = (slice(90, 560), slice(1260, 1620))
    sel = alpha[region] > 200
    for is_red in (True, False):
        src_m = sel & (red_pixels(src_bgr[region]) == is_red)
        new_m = sel & (red_pixels(img[region]) == is_red)
        a = cv2.cvtColor(src_bgr[region], cv2.COLOR_BGR2LAB).astype(float)[src_m]
        lab = cv2.cvtColor(img[region], cv2.COLOR_BGR2LAB).astype(float)
        b = lab[new_m]
        part = (red_pixels(img[region]) == is_red)
        lab[part] = (lab[part] - b.mean(0)) * (a.std(0) / np.maximum(b.std(0), 1)) + a.mean(0)
        img[region] = np.where(part[..., None], cv2.cvtColor(np.clip(lab, 0, 255).astype(np.uint8), cv2.COLOR_LAB2BGR), img[region])
    ys, xs = np.nonzero(alpha > 0)
    x0, y0, x1, y1 = xs.min(), ys.min(), xs.max() + 1, ys.max() + 1
    out = np.dstack([img, alpha])[y0:y1, x0:x1]
    cv2.imwrite(str(OUT / "mailbox_closed.png"), out)
    return {"file": "assets/title/mailbox_closed.png", "x": int(x0), "y": int(y0), "w": int(x1 - x0), "h": int(y1 - y0),
            "pivot": [CLOSED_POST[1], FADE_FROM]}


def background_without_mailbox(bg):
    out = bg.copy()
    m = np.zeros(bg.shape[:2], np.uint8)
    x0, y0, x1, y1 = MAILBOX_AREA
    m[y0:y1, x0:x1] = 1
    shift_fill(out, m, (640, 40, bg.shape[1], 600))
    return out


def cut(src_bgra, mask, name):
    ys, xs = np.nonzero(mask)
    x0, y0, x1, y1 = xs.min(), ys.min(), xs.max() + 1, ys.max() + 1
    img = src_bgra[y0:y1, x0:x1].copy()
    img[..., 3] = (mask[y0:y1, x0:x1] * 255).astype(np.uint8)
    cv2.imwrite(str(OUT / f"{name}.png"), img)
    return {"file": f"assets/title/{name}.png", "x": int(x0), "y": int(y0), "w": int(x1 - x0), "h": int(y1 - y0)}


def grass_mask(bg_bgr):
    hsv = cv2.cvtColor(bg_bgr, cv2.COLOR_BGR2HSV).astype(int)
    g = ((hsv[..., 0] >= 30) & (hsv[..., 0] <= 85) & (hsv[..., 1] > 60)).astype(np.uint8)
    g = cv2.dilate(g, np.ones((7, 7), np.uint8))
    keep = np.zeros_like(g)
    for cx, cy, ax, ay in ROCKS:
        cv2.ellipse(keep, (cx, cy), (ax - 6, ay - 6), 0, 0, 360, 1, -1)
    x0, y0, x1, y1 = POST
    keep[y0:y1, x0 + 50:x1 - 10] = 1
    keep[:460, 1300:] = 1
    g[keep > 0] = 0
    return cv2.GaussianBlur((g * 255).astype(np.uint8), (0, 0), 4)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for old in OUT.glob("item_*.png"):
        old.unlink()
    src_bgra = cv2.imread(str(SRC), cv2.IMREAD_UNCHANGED)
    src_bgr = src_bgra[..., :3].copy()
    hsv = cv2.cvtColor(src_bgr, cv2.COLOR_BGR2HSV).astype(int)
    H, W = src_bgr.shape[:2]

    items, _ = item_mask(hsv, (H, W))
    pieces = split_items(items)

    bg = clean_background(src_bgr, items)
    cv2.imwrite(str(OUT / "bg_clean.png"), bg)
    cv2.imwrite(str(OUT / "grass_mask.png"), grass_mask(bg))

    door, (dx, dy) = door_from_reference(src_bgr) if DOOR_REF.exists() else draw_door(src_bgr)
    cv2.imwrite(str(OUT / "door_closed.png"), door)

    mouth = np.zeros((H, W), np.uint8)
    cv2.fillPoly(mouth, [poly(MOUTH)], 1)
    mouth_info = cut(src_bgra, mouth, "mouth_open")

    data = {
        "size": [W, H],
        "hinge": list(HINGE),
        "door": {"file": "assets/title/door_closed.png", "x": dx, "y": dy, "w": int(door.shape[1]), "h": int(door.shape[0])},
        "mouth": mouth_info,
        "items": [],
    }
    if CLOSED_REF.exists():
        data["closed"] = closed_mailbox(src_bgr)
        cv2.imwrite(str(OUT / "bg_closed.png"), background_without_mailbox(bg))
        data["closedBackground"] = "assets/title/bg_closed.png"
    # Small bits along the grass edge that are really brick between grass blades: real crumbs are bright.
    pieces = [(k, m) for k, m in pieces if k != "crumb" or np.median(hsv[..., 2][m > 0]) >= 190]
    for i, (kind, m) in enumerate(pieces):
        info = cut(src_bgra, m, f"item_{i:02d}_{kind}")
        data["items"].append({"kind": kind, **info})
    (OUT / "title_motion.json").write_text(json.dumps(data, ensure_ascii=False, indent=2), "utf-8")
    kinds = [p[0] for p in pieces]
    print({k: kinds.count(k) for k in set(kinds)})


if __name__ == "__main__":
    main()
