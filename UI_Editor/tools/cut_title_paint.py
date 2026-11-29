"""Cut the painted title pieces out of the sheets in assets/title_paint/pieces/ and make the empty
background, all into assets/title_paint/cut/.

Sources (as uploaded):
- _01.png  two parchment scrolls (transparent)
- _02.png  the whole first scene, 1672x941: wall, path, sky, open mailbox, flying scrolls, croissants
- _03.png  piece sheet on white (the only one with the closed mailbox)
- _04.png  piece sheet on transparent, 1672x941: open mailbox spilling, chalk logo, letters, croissants

Writes:
- bg.png  the first scene with the scrolls, ground croissants and the open lid painted out
          (the mailbox body stays: the mailbox pieces are drawn over it)
- mailbox_closed.png, mailbox_open.png, logo.png, letter_*.png, croissant_*.png, crumb_*.png,
  scroll_small.png, scroll_big.png

Run:  uv run --no-project --with pillow --with numpy --with opencv-python-headless python -I cut_title_paint.py
"""
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

EDITOR = Path(__file__).resolve().parents[1]
SRC = EDITOR / "assets" / "title_paint" / "pieces"
OUT = EDITOR / "assets" / "title_paint" / "cut"
STEM = "KakaoTalk_20261129_233818706_"


def rgba(n):
    return np.array(Image.open(SRC / f"{STEM}{n}.png").convert("RGBA"))


def save(arr, name):
    im = Image.fromarray(arr)
    im = im.crop(im.getbbox())
    im.save(OUT / name)
    return im


def components(a, min_area=300):
    k, lab, st, _ = cv2.connectedComponentsWithStats((a[..., 3] > 40).astype(np.uint8), 8)
    return lab, [(i, *st[i]) for i in range(1, k) if st[i][4] >= min_area]


def keep(a, lab, ids, box=None):
    out = a.copy()
    out[..., 3] = np.where(np.isin(lab, ids), out[..., 3], 0)
    if box:
        x, y, w, h = box
        out = out[y:y + h, x:x + w]
    return out


def sheet_pieces():
    a = rgba("04")
    lab, comps = components(a, 300)
    letters, breads, crumbs = [], [], []
    logo_ids = []
    for i, x, y, w, h, area in comps:
        cx, cy = x + w / 2, y + h / 2
        if w > 400 and h > 500 and x > 900:
            save(keep(a, lab, [i]), "mailbox_open.png")
        elif x > 760 and y > 500 and w > 800:
            continue  # the landscape card: the scene already has one
        elif cy < 500 and cx < 900:
            logo_ids.append(i)
        elif area > 5000:
            # letters are pale, croissants golden
            px = a[lab == i][:, :3].astype(int)
            golden = (px[:, 0] - px[:, 2]).mean() > 70
            (breads if golden else letters).append(i)
        elif cx < 900 or cy > 400:
            crumbs.append(i)
    save(keep(a, lab, logo_ids), "logo.png")
    for n, i in enumerate(letters):
        save(keep(a, lab, [i]), f"letter_{n}.png")
    for n, i in enumerate(breads):
        save(keep(a, lab, [i]), f"croissant_{n}.png")
    for n, i in enumerate(crumbs):
        save(keep(a, lab, [i]), f"crumb_{n}.png")
    return len(letters), len(breads), len(crumbs)


def closed_mailbox():
    """The closed mailbox sits on white in _03: key the white out, keep the biggest blob on the right."""
    a = rgba("03")
    H, W = a.shape[:2]
    region = (int(W * .66), 0, W - int(W * .66), int(H * .6))
    x0, y0, w, h = region
    sub = a[y0:y0 + h, x0:x0 + w].copy()
    rgb = sub[..., :3].astype(int)
    dist = np.sqrt(((255 - rgb) ** 2).sum(-1))
    alpha = np.clip((dist - 18) * 6, 0, 255).astype(np.uint8)
    # holes inside the mailbox that are near-white (highlights) must stay solid: fill from the outline
    solid = (alpha > 60).astype(np.uint8)
    k, lab, st, _ = cv2.connectedComponentsWithStats(solid, 8)
    big = 1 + int(np.argmax(st[1:, 4]))
    blob = (lab == big).astype(np.uint8)
    filled = blob.copy()
    cnts, _ = cv2.findContours(blob, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    cv2.drawContours(filled, cnts, -1, 1, thickness=cv2.FILLED)
    alpha = np.where(filled > 0, np.maximum(alpha, (filled * 255).astype(np.uint8)), 0)
    # pull the edge in past the white fringe, then soften it a touch
    alpha = cv2.erode(alpha, np.ones((3, 3), np.uint8), iterations=2)
    edge = cv2.GaussianBlur(alpha, (3, 3), 0)
    sub[..., 3] = np.minimum(alpha, edge)
    return save(sub, "mailbox_closed.png")


def scrolls():
    a = rgba("01")
    lab, comps = components(a, 1000)
    comps.sort(key=lambda c: c[5])
    save(keep(a, lab, [comps[0][0]]), "scroll_small.png")
    save(keep(a, lab, [comps[-1][0]]), "scroll_big.png")


def background():
    img = cv2.cvtColor(rgba("02")[..., :3], cv2.COLOR_RGB2BGR)
    hsv = cv2.cvtColor(img, cv2.COLOR_BGR2HSV)
    H, S, V = hsv[..., 0].astype(int), hsv[..., 1].astype(int), hsv[..., 2].astype(int)
    mask = np.zeros(img.shape[:2], np.uint8)

    # flying scrolls: pale warm pixels inside their boxes (the sky around them is blue)
    for x0, y0, x1, y1 in [(245, 85, 500, 215), (240, 300, 710, 570)]:
        box = np.zeros_like(mask)
        box[y0:y1, x0:x1] = 1
        warm = ((H < 35) | (H > 160)) & (S > 25)
        mask |= (box & warm).astype(np.uint8)
    mask = cv2.morphologyEx(mask, cv2.MORPH_CLOSE, np.ones((15, 15), np.uint8))
    cnts, _ = cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    cnts = [c for c in cnts if cv2.contourArea(c) > 2000]
    mask = np.zeros_like(mask)
    cv2.drawContours(mask, cnts, -1, 1, thickness=cv2.FILLED)

    mask = cv2.dilate(mask, np.ones((9, 9), np.uint8))
    out = cv2.inpaint(img, mask * 255, 9, cv2.INPAINT_TELEA)

    # croissants and crumbs on the ground: covered with the grass and path from further left
    # (copying real texture looks better than inpainting, which smears)
    for (x0, y0, x1, y1), shift in [((930, 768, 1115, 886), 235), ((1200, 842, 1378, 922), 235),
                                    ((1195, 728, 1242, 772), 120), ((1258, 800, 1302, 836), 120)]:
        m = np.zeros(img.shape[:2], np.float32)
        cv2.ellipse(m, ((x0 + x1) // 2, (y0 + y1) // 2), ((x1 - x0) // 2, (y1 - y0) // 2), 0, 0, 360, 1, -1)
        m = cv2.GaussianBlur(m, (15, 15), 0)[..., None]
        out = (out * (1 - m) + np.roll(out, shift, axis=1) * m).astype(np.uint8)

    # open lid: replaced by the same band of wall and grass from just left of it
    lx0, ly0, lx1, ly1 = 1290, 595, 1540, 740
    red = ((H < 12) | (H > 170)) & (S > 90) & (V > 90)
    lid = np.zeros_like(mask)
    lid[ly0:ly1, lx0:lx1] = red[ly0:ly1, lx0:lx1]
    lid[700:735, 1310:1350] = 1  # the little foot under the lid
    lid[625:ly1, 1395:1530] |= red[625:ly1, 1395:1530]
    lid = cv2.morphologyEx(lid, cv2.MORPH_CLOSE, np.ones((21, 21), np.uint8))
    lid = cv2.dilate(lid, np.ones((7, 7), np.uint8))
    shift = 245
    src = np.roll(out, shift, axis=1)
    soft = cv2.GaussianBlur(lid.astype(np.float32), (21, 21), 0)[..., None]
    out = (out * (1 - soft) + src * soft).astype(np.uint8)

    # the whole mailbox (body, flag, post, bracket): covered with the wall and grass from its left,
    # so the mailbox pieces can be moved anywhere without a second mailbox showing behind them
    box = np.zeros(img.shape[:2], np.uint8)
    poly = np.array([(1396, 668), (1396, 470), (1418, 408), (1470, 390), (1528, 392), (1528, 342), (1622, 342),
                     (1622, 398), (1672, 405), (1672, 672), (1630, 672), (1630, 918), (1528, 918), (1528, 724),
                     (1490, 672)], np.int32)
    cv2.fillPoly(box, [poly], 1)
    box = cv2.dilate(box, np.ones((11, 11), np.uint8))
    soft = cv2.GaussianBlur(box.astype(np.float32), (25, 25), 0)[..., None]
    out = (out * (1 - soft) + np.roll(out, 300, axis=1) * soft).astype(np.uint8)
    # foot of the post: 300 px to the left is the stone path, so take the grass right beside it instead
    foot = np.zeros(img.shape[:2], np.float32)
    cv2.rectangle(foot, (1515, 800), (1645, 941), 1, -1)
    foot = cv2.GaussianBlur(foot, (31, 31), 0)[..., None]
    out = (out * (1 - foot) + np.roll(out, 135, axis=1) * foot).astype(np.uint8)

    Image.fromarray(cv2.cvtColor(out, cv2.COLOR_BGR2RGB)).save(OUT / "bg.png")


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    print("letters, breads, crumbs:", sheet_pieces())
    print("closed mailbox:", closed_mailbox().size)
    scrolls()
    background()
    for f in sorted(OUT.glob("*.png")):
        print(f.name, Image.open(f).size)


if __name__ == "__main__":
    main()
