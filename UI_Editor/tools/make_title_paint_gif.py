"""Animated painted title, rendered straight to a GIF (and MP4) from the pieces in assets/title_paint/cut/.

Story:
1. "SECRET RECIPE" is chalked onto the wall, top line then bottom line.
2. The closed mailbox rattles, then bursts open in a puff.
3. Letters, croissants and crumbs pour out onto the grass.
4. Two parchment scrolls fly out and ride the wind up into the sky.
5. "게임 시작" and "게임 방법" are written onto the scrolls; they keep floating.

All positions are in the 1672x941 picture; frames are drawn at 1280x720.
Use --t 3.4 to save one frame (frame_3.4.png) instead of the whole GIF.

Run:  uv run --no-project --with pillow --with numpy --with opencv-python-headless python -I make_title_paint_gif.py [--t SECONDS]
"""
import json
import math
import random
import subprocess
import sys
import tempfile
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

EDITOR = Path(__file__).resolve().parents[1]
CUT = EDITOR / "assets" / "title_paint" / "cut"
OUT = EDITOR / "assets" / "title_paint"
FONT = EDITOR / "fonts" / "Gaegu-Bold.ttf"
PENCIL_FONT = EDITOR / "fonts" / "Gaegu-Regular.ttf"  # the words on the scrolls
W, H = 1280, 720
S = W / 1672
FPS = 15
LENGTH = 10.0

# ---------- timeline (seconds) ----------
WRITE = [(0.35, 1.25), (1.35, 2.25)]   # chalk: top line, bottom line
RATTLE = (2.45, 3.15)
POP = 3.15
POUR = 3.2                            # first item leaves the mailbox
SCROLLS = [(3.75, 6.0), (3.95, 6.2)]  # big, small: leave the mailbox -> arrive in the sky
INK = [(6.25, 7.05), (6.85, 7.65)]    # "게임 시작", "게임 방법" written

# ---------- layout (picture pixels) ----------
LOGO = dict(x=750, y=100, w=730)
CLOSED = dict(x=1342, y=345, s=0.66)
OPEN = dict(x=1166, y=344, s=1.08)
MOUTH = (1300, 600)          # where things come out of the open mailbox
PIVOT = (1576, 926)          # bottom of the post: the mailbox rocks around it
SCROLL_END = [dict(cx=474, cy=430, w=470, rot=-4), dict(cx=372, cy=150, w=250, rot=3)]
TEXT = [("게임 시작", 0.17), ("게임 방법", 0.2)]  # text and its size as a share of the scroll width

LANDING = [  # piece, centre x, centre y, width, rotation
    ("letter_0.png", 1160, 795, 190, -8), ("letter_1.png", 905, 842, 160, 7), ("letter_3.png", 1040, 885, 190, -3),
    ("letter_2.png", 1335, 872, 150, 5),
    ("croissant_1.png", 1015, 828, 150, -6), ("croissant_2.png", 1270, 878, 128, 10), ("croissant_0.png", 1150, 868, 86, -12),
    ("crumb_0.png", 960, 875, 22, 0), ("crumb_1.png", 1090, 842, 15, 0), ("crumb_2.png", 1210, 900, 20, 0),
    ("crumb_3.png", 1380, 905, 15, 0), ("crumb_4.png", 1235, 818, 18, 0), ("crumb_5.png", 870, 900, 18, 0),
    ("crumb_6.png", 1105, 905, 18, 0),
]
TEXT_AT = [(.56, .5), (.56, .5)]  # centre of the writing inside each scroll picture (share of its size)
CLOUD_SPEED = 3.0                # px per second (1280 wide frame) the clouds slide left
WIND_WHITE = 1.0                 # brightness of the wind streaks (0..1)
GRASS_SWAY = 1.0                 # strength of the grass waving
TEXT_ROT = [0, 0]                # extra tilt of the writing on top of its scroll's tilt (degrees, + clockwise)
SCREEN = "title_paint"           # layout editor screen with hand-placed positions (add_title_paint_to_editor.py)


def apply_editor_layout():
    """Take positions from the layout editor's "타이틀 그림 (마지막 장면)" screen, when it exists.
    Editor layers are in 1280x720 canvas pixels (top-left, width); everything here is picture pixels."""
    global LOGO, CLOSED, OPEN, MOUTH, PIVOT, SCROLL_END, LANDING, TEXT, TEXT_AT, TEXT_ROT
    layout = json.loads((EDITOR / "layout.json").read_text(encoding="utf-8"))
    screen = next((s for sp in layout["spaces"] for s in sp["screens"] if s["key"] == SCREEN), None)
    if not screen:
        return False
    by = {l.get("role"): l for l in screen["layers"] if l.get("role")}

    def rect(l):  # picture px: left, top, width, height, centre x, centre y
        x, y, w, h = l["x"] / S, l["y"] / S, l["w"] / S, l["h"] / S
        return x, y, w, h, x + w / 2, y + h / 2

    if "logo" in by:
        x, y, w, *_ = rect(by["logo"])
        LOGO = dict(x=x, y=y, w=w, rot=by["logo"].get("rotation", 0))
    open0, closed0, pivot0 = dict(OPEN), dict(CLOSED), PIVOT
    for role, name in [("mailbox_open", "mailbox_open.png"), ("mailbox_closed", "mailbox_closed.png")]:
        untouched = role == "mailbox_closed" and role in by and abs(by[role]["x"] - closed0["x"] * S) < 1 \
            and abs(by[role]["y"] - closed0["y"] * S) < 1
        if untouched and OPEN != open0:
            # the closed mailbox was never placed by hand: keep it where the open one now stands
            k = OPEN["s"] / open0["s"]
            CLOSED = dict(x=OPEN["x"] + (closed0["x"] - open0["x"]) * k, y=OPEN["y"] + (closed0["y"] - open0["y"]) * k, s=closed0["s"] * k)
            PIVOT = (OPEN["x"] + (pivot0[0] - open0["x"]) * k, OPEN["y"] + (pivot0[1] - open0["y"]) * k)
            continue
        if role in by:
            x, y, w, *_ = rect(by[role])
            img_w = Image.open(CUT / name).width
            new = dict(x=x, y=y, s=w / img_w)
            if role == "mailbox_open":
                # the mouth keeps its place on the mailbox picture
                MOUTH = (x + (MOUTH[0] - OPEN["x"]) / OPEN["s"] * new["s"], y + (MOUTH[1] - OPEN["y"]) / OPEN["s"] * new["s"])
                OPEN = new
            else:
                PIVOT = (x + (PIVOT[0] - CLOSED["x"]) / CLOSED["s"] * new["s"], y + (PIVOT[1] - CLOSED["y"]) / CLOSED["s"] * new["s"])
                CLOSED = new
    for i, role in enumerate(["scroll_big", "scroll_small"]):
        if role in by:
            l = by[role]
            x, y, w, h, cx, cy = rect(l)
            SCROLL_END[i] = dict(cx=cx, cy=cy, w=w, rot=l.get("rotation", 0))
    for i, (role, name) in enumerate([("text_big", "scroll_big.png"), ("text_small", "scroll_small.png")]):
        if role in by:
            l, end = by[role], SCROLL_END[i]
            img = Image.open(CUT / name)
            k = end["w"] / img.width
            *_, tx, ty = rect(l)
            a = math.radians(-end["rot"])  # into the scroll's own (unrotated) frame
            dx, dy = tx - end["cx"], ty - end["cy"]
            dx, dy = dx * math.cos(a) - dy * math.sin(a), dx * math.sin(a) + dy * math.cos(a)
            TEXT_AT[i] = (.5 + dx / k / img.width, .5 + dy / k / img.height)
            TEXT[i] = (l.get("text") or TEXT[i][0], l["size"] / S / k / img.width)
            TEXT_ROT[i] = l.get("rotation", 0) - end["rot"]
    # every item layer counts (copies made in the editor too), in layer order, hidden ones left out
    items = []
    for l in screen["layers"]:
        role = l.get("role") or ""
        if role.startswith("item:") and not l.get("hidden"):
            *_, w, h, cx, cy = rect(l)
            items.append((role[5:], cx, cy, w, l.get("rotation", 0)))
    if any((l.get("role") or "").startswith("item:") for l in screen["layers"]):
        LANDING = items
    return True


def clamp01(u):
    return max(0.0, min(1.0, u))


def ease_out_cubic(u):
    return 1 - (1 - u) ** 3


def ease_in_out(u):
    return 2 * u * u if u < .5 else 1 - (-2 * u + 2) ** 2 / 2


def ease_out_back(u, c=1.7):
    return 1 + (c + 1) * (u - 1) ** 3 + c * (u - 1) ** 2


def load(name):
    return Image.open(CUT / name).convert("RGBA")


def paste(canvas, img, cx, cy, scale=1.0, rot=0.0, alpha=1.0, sx=1.0, sy=1.0):
    """Draw img centred at picture point (cx, cy)."""
    w, h = max(1, round(img.width * scale * sx * S)), max(1, round(img.height * scale * sy * S))
    im = img.resize((w, h), Image.BICUBIC)
    if rot:
        im = im.rotate(-rot, Image.BICUBIC, expand=True)
    if alpha < 1:
        a = im.getchannel("A").point(lambda v: int(v * alpha))
        im.putalpha(a)
    layer_pos = (round(cx * S - im.width / 2), round(cy * S - im.height / 2))
    canvas.alpha_composite(im, (0, 0)) if False else _composite(canvas, im, layer_pos)


def _composite(canvas, im, pos):
    x, y = pos
    # clip to the canvas (alpha_composite needs non-negative positions)
    l, t = max(0, -x), max(0, -y)
    r, b = min(im.width, canvas.width - x), min(im.height, canvas.height - y)
    if r <= l or b <= t:
        return
    canvas.alpha_composite(im.crop((l, t, r, b)), (x + l, y + t))


# ---------- prepared pieces ----------
def chalk_logo():
    """The logo sheet has a grey-brown backing behind the letters; on the wall that becomes a faint smudge."""
    img = load("logo.png")
    a = np.array(img).astype(np.float32)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    mx, mn = np.maximum(np.maximum(r, g), b), np.minimum(np.minimum(r, g), b)
    sat = (mx - mn) / np.maximum(mx, 1)
    backing = (sat < .28) & (mx > 70) & (mx < 175)
    a[..., 3] = np.where(backing, a[..., 3] * .22, a[..., 3])
    return Image.fromarray(a.astype(np.uint8))


def split_logo(img):
    """Two strokes for the chalk writing: the white SECRET (with the hat, whisk, sparkles and leaves),
    then the yellow RECIPE with the underline under it."""
    a = np.array(img)
    r, g, b = (a[..., i].astype(int) for i in range(3))
    h = a.shape[0]
    rows = np.arange(h)[:, None]

    mx, mn = np.maximum(np.maximum(r, g), b), np.minimum(np.minimum(r, g), b)
    white = (mx > 190) & (mx - mn < 45)
    yellow = (r > 170) & (g > 140) & (b < 150) & (r - b > 70) & (rows > h * .33)
    # grow the yellow letters over their dark outline, the keyhole and the smudge around them,
    # but never onto the white SECRET letters
    grown = cv2.morphologyEx(yellow.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((31, 31), np.uint8))
    grown = cv2.dilate(grown, np.ones((25, 25), np.uint8)).astype(bool)
    cols = np.arange(a.shape[1])[None, :]
    green = (g > r + 15) & (g > b + 15) & (rows > h * .55) & (cols > a.shape[1] * .8)  # the leaf by the E
    # white chalk specks on the RECIPE letters' edges go with RECIPE (SECRET ends above half height)
    second = (grown & (~white | (rows > h * .5))) | green | (rows > h * .76)
    second &= ~((g > r + 15) & (g > b + 15) & (cols < a.shape[1] * .3))  # the left leaves stay with SECRET
    first_a, second_a = a.copy(), a.copy()
    first_a[..., 3] = np.where(second, 0, a[..., 3])
    second_a[..., 3] = np.where(second, a[..., 3], 0)
    return Image.fromarray(first_a), Image.fromarray(second_a)


def written(img, u, slant=0.18):
    """Reveal img left to right up to share u, with a slanted soft edge (chalk or pen stroke)."""
    if u >= 1:
        return img
    w, h = img.size
    mask = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(mask)
    edge = u * (w * (1 + slant)) - w * slant
    d.polygon([(0, 0), (edge + w * slant, 0), (edge, h), (0, h)], fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(4))
    out = img.copy()
    out.putalpha(Image.fromarray((np.array(img.getchannel("A")) * (np.array(mask) / 255)).astype(np.uint8)))
    return out


def pencil_text(text, size, seed=3):
    """Words written in pencil: thin hand lettering, each letter a little tilted and off the line,
    graphite with paper grain showing through and a faint second pass of the pencil."""
    rnd = random.Random(seed)
    font = ImageFont.truetype(str(PENCIL_FONT), size)
    pad = size // 2
    width = round(font.getlength(text) * 1.08) + 2 * pad
    mask = Image.new("L", (width, size * 2), 0)
    x = pad
    for ch in text:
        adv = font.getlength(ch)
        if ch.strip():
            s = size * rnd.uniform(.94, 1.06)
            f = ImageFont.truetype(str(PENCIL_FONT), round(s))
            glyph = Image.new("L", (round(s * 1.6), round(s * 1.6)), 0)
            ImageDraw.Draw(glyph).text((s * .3, s * .15), ch, font=f, fill=255, stroke_width=max(1, size // 55), stroke_fill=255)
            glyph = glyph.rotate(rnd.uniform(-6, 6), Image.BICUBIC)
            mask.paste(glyph, (round(x - s * .3), round(size * .25 + rnd.uniform(-.05, .05) * size)), glyph)
        x += adv * rnd.uniform(1.0, 1.07)
    a = np.array(mask, np.float32) / 255
    # the pencil goes over it once more, a hair off
    again = np.roll(np.roll(a, max(1, size // 45), axis=1), max(1, size // 60), axis=0)
    a = np.clip(a + again * .35, 0, 1)
    # graphite grain: fine noise dragged along the stroke direction, so the paper shows through
    nrnd = np.random.default_rng(seed)
    noise = nrnd.random(a.shape).astype(np.float32)
    k = np.zeros((7, 7), np.float32)
    cv2.line(k, (0, 5), (6, 1), 1.0)
    noise = cv2.filter2D(noise, -1, k / k.sum())
    noise = (noise - noise.min()) / (noise.max() - noise.min())
    a = a * np.clip(.25 + noise * 1.0, 0, 1)
    a = cv2.GaussianBlur(a, (0, 0), .6)
    ys, xs = np.nonzero(a > .02)
    a = a[max(0, ys.min() - 8):ys.max() + 9, max(0, xs.min() - 8):xs.max() + 9]
    out = np.zeros((*a.shape, 4), np.uint8)
    out[..., 0], out[..., 1], out[..., 2] = 74, 40, 22   # dark brown pencil
    out[..., 3] = np.clip(a * 250, 0, 255).astype(np.uint8)
    return Image.fromarray(out)


def text_on_scroll(scroll, text, share, at=(.56, .5)):
    """Scroll picture with the pencil text drawn on it, plus the text alone (for the writing reveal)."""
    size = round(scroll.width * share)
    ink = pencil_text(text, size)
    # sit the text in the middle of the flat part of the scroll (right of the rolled end)
    pos = (round(scroll.width * at[0] - ink.width / 2), round(scroll.height * at[1] - ink.height / 2))
    return ink, pos


# ---------- one frame ----------
class Scene:
    def __init__(self):
        self.bg = load("bg.png").resize((W, H), Image.LANCZOS)
        self.logo = chalk_logo()
        self.logo_parts = split_logo(self.logo)
        self.closed, self.open = load("mailbox_closed.png"), load("mailbox_open.png")
        self.scrolls = [load("scroll_big.png"), load("scroll_small.png")]
        self.ink = [text_on_scroll(sc, *TEXT[i], TEXT_AT[i]) for i, sc in enumerate(self.scrolls)]
        rnd = random.Random(5)
        self.items = []
        start = POUR
        for n, (name, x, y, w, rot) in enumerate(LANDING):
            img = load(name)
            crumb = name.startswith("crumb")
            letter = name.startswith("letter")
            dist = math.hypot(x - MOUTH[0], y - MOUTH[1])
            self.items.append(dict(img=img, x=x, y=y, s=w / img.width, rot=rot, start=start,
                                   dur=(0.38 if crumb else 0.7 if letter else 0.55) + dist / 3000 + rnd.random() * .08,
                                   arc=(70 if crumb else 150) + rnd.random() * 90,
                                   spin=(rnd.choice([-1, 1])) * (300 if crumb else 200 if letter else 420) * (0.6 + rnd.random() * .5),
                                   flutter=22 if letter else 0, phase=rnd.random() * 6.28))
            start += 0.045 if crumb else 0.08
        self.leaves = [dict(y=rnd.uniform(60, 560), speed=rnd.uniform(160, 260), phase=rnd.uniform(0, 6.28),
                            t0=rnd.uniform(0, LENGTH), size=rnd.uniform(7, 12)) for _ in range(9)]
        self.prepare_wind()

    # ---------- living background: clouds drift, grass sways ----------
    def prepare_wind(self):
        bg = np.array(self.bg.convert("RGB"))
        hsv = cv2.cvtColor(bg, cv2.COLOR_RGB2HSV)
        hh, ss, vv = (hsv[..., i].astype(int) for i in range(3))
        rows, cols = np.mgrid[0:H, 0:W]
        # sky: blue or cloud-white, left of the wall's edge (which leans a little to the left going down)
        edge = 692 - 0.27 * rows
        region = (rows < 540) & (cols < edge + 80)
        sky = (((hh >= 90) & (hh <= 130) & (ss > 35)) | ((vv > 200) & (ss < 45) & (rows < 330))) & (rows < 520) & (cols < edge)
        sky = cv2.morphologyEx(sky.astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
        # only the big open sky (not white walls of the village, not specks between ivy leaves)
        k, lab, st, _ = cv2.connectedComponentsWithStats(sky, 8)
        sky = (lab == 1 + int(np.argmax(st[1:, 4]))).astype(np.uint8)
        not_sky = cv2.dilate(((1 - sky) & region).astype(np.uint8), np.ones((9, 9), np.uint8))
        sky = sky & (1 - not_sky) | cv2.erode(sky, np.ones((9, 9), np.uint8))
        self.sky_m = cv2.GaussianBlur(cv2.erode(sky, np.ones((5, 5), np.uint8)).astype(np.float32), (15, 15), 0)[..., None]
        # sky painted over everything that isn't sky (village, trees, ivy, wall edge), so clouds sliding
        # left only ever pull in more sky
        self.sky_src = cv2.inpaint(bg, (not_sky * 255).astype(np.uint8), 9, cv2.INPAINT_TELEA)
        # grass and flowers near the ground
        green = (hh >= 28) & (hh <= 85) & (ss > 60) & (rows > 520)
        grass = cv2.dilate(green.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(np.float32)
        self.grass_m = cv2.GaussianBlur(grass, (15, 15), 0)
        self.X, self.Y = cols.astype(np.float32), rows.astype(np.float32)
        self.bg_np = bg

    def living_bg(self, t):
        X, Y = self.X, self.Y
        # clouds: slow slide to the left with a gentle roll
        mx = X + CLOUD_SPEED * t + 2.0 * np.sin(t * .6 + Y * .02)
        sky = cv2.remap(self.sky_src, mx, Y, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
        base = (self.bg_np * (1 - self.sky_m) + sky * self.sky_m).astype(np.uint8)
        # grass: gusts roll across from right to left, small ripples ride on top
        gust = (.5 + .5 * np.sin(t * 1.1 + X * .006)) ** 2
        bend = np.sin(t * 2.3 + X * .05 + Y * .08) * .7 + np.sin(t * 3.7 + X * .11 - Y * .04) * .3
        dx = (bend * (1.4 + 2.0 * gust) + gust * 2.6) * GRASS_SWAY * self.grass_m
        dy = np.abs(dx) * .2
        out = cv2.remap(base, X + dx, Y + dy, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
        return Image.fromarray(out).convert("RGBA")

    def wind_frame(self, c, t):
        """Soft, misty wind streaks sweeping across the sky now and then.
        Only the streak's opacity is drawn and blurred, then a pale sky-white is laid on through it:
        blurring coloured lines on a transparent layer would pull dark edges in."""
        core_m = Image.new("L", (W, H), 0)
        mist_m = Image.new("L", (W, H), 0)
        d, g = ImageDraw.Draw(core_m), ImageDraw.Draw(mist_m)
        drawn = False
        for k, (period, offset, y0, amp) in enumerate([(3.4, 0.2, 150, 34), (4.1, 1.9, 300, 40), (3.8, 3.1, 430, 30)]):
            u = ((t - offset) % period) / 2.4
            if u > 1 or t < offset:
                continue
            head = 1000 - u * 1250          # moves right to left, with the wind
            fade = math.sin(u * math.pi)
            n = 48
            # a lazy S-curve that ends in a little curl at the head
            pts = []
            for i in range(n):
                x = head + i * 8
                y = y0 + math.sin(x * .009 + k + t * .8) * amp
                if i < 8:                    # curl at the leading end
                    a = (8 - i) / 8 * math.pi * .9
                    y -= math.sin(a) * 16
                    x -= (1 - math.cos(a)) * 10
                pts.append((x, y))
            # strongest just behind the head, fading out to nothing along the tail
            for j in range(n - 1):
                s = (j + .5) / (n - 1)
                env = math.sin(math.pi * min(1, s * 1.6)) ** .6 * (1 - s) ** .7 if s < .3 else (1 - s) ** 1.2 * 1.25
                env = max(0.0, min(1.0, env))
                g.line(pts[j:j + 2], fill=int(255 * fade * env), width=round(10 + 18 * env))
                d.line(pts[j:j + 2], fill=int(255 * fade * env), width=max(2, round(2 + 4 * env)))
            drawn = True
        if drawn:
            mist = np.array(mist_m.filter(ImageFilter.GaussianBlur(9)), np.float32) / 255
            core = np.array(core_m.filter(ImageFilter.GaussianBlur(2.5)), np.float32) / 255
            alpha = np.clip(mist * .6 + core * .6, 0, 1) * WIND_WHITE
            tint = np.empty((H, W, 4), np.uint8)
            tint[..., 0], tint[..., 1], tint[..., 2] = 236, 246, 255   # pale sky white
            tint[..., 3] = (alpha * 255).astype(np.uint8)
            c.alpha_composite(Image.fromarray(tint))

    def mailbox(self, c, t):
        if t < POP:
            rot, lift = 0.0, 0.0
            if RATTLE[0] < t < RATTLE[1]:
                u = (t - RATTLE[0]) / (RATTLE[1] - RATTLE[0])
                pulse = math.sin(u * math.pi * 8) * math.sin(u * math.pi)
                rot, lift = pulse * 2.2, abs(pulse) * 7
            self.draw_rocking(c, self.closed, CLOSED, rot, lift, 1, 1)
        else:
            u = clamp01((t - POP) / 0.35)
            squash = math.sin(u * math.pi) * (1 - u) * .12
            self.draw_rocking(c, self.open, OPEN, 0, 0, 1 + squash, 1 - squash)

    def draw_rocking(self, c, img, at, rot, lift, sx, sy):
        s = at["s"]
        cx = at["x"] + img.width * s / 2
        cy = at["y"] + img.height * s / 2
        # rotate around the post bottom: move the centre accordingly
        px, py = PIVOT
        a = math.radians(rot)
        dx, dy = cx - px, cy - py
        dy = dy * sy
        cx2 = px + dx * math.cos(a) - dy * math.sin(a)
        cy2 = py + dx * math.sin(a) + dy * math.cos(a) - lift
        paste(c, img, cx2, cy2, s, rot, 1, sx, sy)

    def puff(self, c, t):
        u = t - POP
        if not -0.02 < u < 0.7:
            return
        rnd = random.Random(11)
        layer = Image.new("RGBA", (W, H))
        d = ImageDraw.Draw(layer)
        for _ in range(16):
            ang = rnd.random() * math.tau
            dist = (40 + rnd.random() * 110) * ease_out_cubic(min(1, u / .45))
            x = MOUTH[0] + 20 + math.cos(ang) * dist * 1.3
            y = MOUTH[1] - 70 + math.sin(ang) * dist * .8
            r = (24 + rnd.random() * 30) * (.5 + .8 * ease_out_cubic(min(1, u / .3)))
            a = int(220 * (1 - clamp01((u - .15) / .5)))
            d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], fill=(255, 248, 235, a))
        c.alpha_composite(layer.filter(ImageFilter.GaussianBlur(2)))

    def logo_frame(self, c, t):
        p = [ease_in_out(clamp01((t - a) / (b - a))) for a, b in WRITE]
        if p[0] <= 0:
            return
        img = self.logo
        full = written(self.logo_parts[0], p[0])
        if p[1] > 0:
            full = full.copy()
            full.alpha_composite(written(self.logo_parts[1], p[1]))
        s = LOGO["w"] / img.width
        lcx, lcy = LOGO["x"] + img.width * s / 2, LOGO["y"] + img.height * s / 2
        lrot = LOGO.get("rot", 0)
        paste(c, full, lcx, lcy, s, lrot)
        # chalk dust at the writing tip
        for line, (a, b) in enumerate(WRITE):
            if a < t < b:
                u = p[line]
                tip_x = LOGO["x"] + LOGO["w"] * (u * 1.1 - .05)
                tip_y = LOGO["y"] + img.height * s * (.28 if line == 0 else .7) + math.sin(t * 40) * 18
                ra = math.radians(lrot)  # follow the logo's tilt
                tip_x, tip_y = (lcx + (tip_x - lcx) * math.cos(ra) - (tip_y - lcy) * math.sin(ra),
                                lcy + (tip_x - lcx) * math.sin(ra) + (tip_y - lcy) * math.cos(ra))
                d = ImageDraw.Draw(c)
                rnd = random.Random(int(t * 100))
                for _ in range(10):
                    dx, dy = rnd.gauss(0, 14), rnd.gauss(8, 12)
                    r = rnd.uniform(1, 2.6)
                    d.ellipse([(tip_x + dx) * S - r, (tip_y + dy) * S - r, (tip_x + dx) * S + r, (tip_y + dy) * S + r],
                              fill=(255, 252, 240, rnd.randint(120, 230)))

    def item_frame(self, c, t):
        for it in self.items:
            if t < it["start"]:
                continue
            u = clamp01((t - it["start"]) / it["dur"])
            if u < 1:
                ux = ease_out_cubic(u) * .35 + u * .65
                x = MOUTH[0] + (it["x"] - MOUTH[0]) * ux + math.sin(u * 9 + it["phase"]) * it["flutter"] * (1 - u)
                y = MOUTH[1] + (it["y"] - MOUTH[1]) * u - it["arc"] * 4 * u * (1 - u)
                rot = it["rot"] + it["spin"] * (1 - ease_out_cubic(u))
                grow = .35 + .65 * ease_out_cubic(min(1, u * 1.6))
                paste(c, it["img"], x, y, it["s"] * grow, rot)
            else:
                v = clamp01((t - it["start"] - it["dur"]) / .22)
                b = math.sin(v * math.pi) * (1 - v) * .18
                paste(c, it["img"], it["x"], it["y"] + b * 10, it["s"], it["rot"], 1, 1 + b, 1 - b)

    def scroll_frame(self, c, t):
        for i, ((t0, t1), end) in enumerate(zip(SCROLLS, SCROLL_END)):
            if t < t0:
                continue
            img = self.scrolls[i]
            ink, pos = self.ink[i]
            iu = clamp01((t - INK[i][0]) / (INK[i][1] - INK[i][0]))
            if iu > 0:
                img = img.copy()
                piece = written(ink, ease_in_out(iu), .05)
                if TEXT_ROT[i]:
                    centre = (pos[0] + ink.width / 2, pos[1] + ink.height / 2)
                    piece = piece.rotate(-TEXT_ROT[i], Image.BICUBIC, expand=True)
                    img.alpha_composite(piece, (round(centre[0] - piece.width / 2), round(centre[1] - piece.height / 2)))
                else:
                    img.alpha_composite(piece, pos)
            s_end = end["w"] / img.width
            u = clamp01((t - t0) / (t1 - t0))
            if u < 1:
                e = ease_in_out(u)
                # out of the mouth, a loop up over the wall, then drifting left into place
                p0 = (MOUTH[0] - 30, MOUTH[1] - 40)
                p1 = (1120 - i * 60, 40 + i * 30)
                p2 = (end["cx"] + 260, end["cy"] - 120)
                p3 = (end["cx"], end["cy"])
                x = (1 - e) ** 3 * p0[0] + 3 * (1 - e) ** 2 * e * p1[0] + 3 * (1 - e) * e * e * p2[0] + e ** 3 * p3[0]
                y = (1 - e) ** 3 * p0[1] + 3 * (1 - e) ** 2 * e * p1[1] + 3 * (1 - e) * e * e * p2[1] + e ** 3 * p3[1]
                y += math.sin(u * 14 + i) * 14 * (1 - u)
                flip = math.cos(u * math.pi * 5 + i)          # paper turning over in the wind
                sy = .25 + .75 * abs(flip) if u < .8 else .25 + .75 * max(abs(flip), (u - .8) / .2)
                rot = end["rot"] + math.sin(u * 9 + i * 2) * 28 * (1 - u)
                grow = .2 + .8 * ease_out_cubic(min(1, u * 1.4))
                paste(c, img, x, y, s_end * grow, rot, 1, 1, sy)
            else:
                k = t - t1
                bob = math.sin(k * 1.7 + i * 1.3) * 7
                rot = end["rot"] + math.sin(k * 1.3 + i) * 1.6
                settle = math.sin(clamp01(k / .5) * math.pi) * (1 - clamp01(k / .5)) * .06
                paste(c, img, end["cx"], end["cy"] + bob, s_end, rot, 1, 1 + settle, 1 - settle)

    def leaves_frame(self, c, t):
        d = ImageDraw.Draw(c)
        for lf in self.leaves:
            k = (t - lf["t0"]) % LENGTH
            x = 1700 - k * lf["speed"]
            if x < -40:
                continue
            y = lf["y"] + math.sin(k * 2 + lf["phase"]) * 30 + k * 12
            a = k * 3 + lf["phase"]
            r = lf["size"]
            pts = [(x + math.cos(a) * r * 1.6, y + math.sin(a) * r * 1.6), (x + math.cos(a + 1.57) * r * .6, y + math.sin(a + 1.57) * r * .6),
                   (x - math.cos(a) * r * 1.6, y - math.sin(a) * r * 1.6), (x - math.cos(a + 1.57) * r * .6, y - math.sin(a + 1.57) * r * .6)]
            d.polygon([(px * S, py * S) for px, py in pts], fill=(176, 214, 96, 230))

    def frame(self, t):
        c = self.living_bg(t)
        self.wind_frame(c, t)
        self.logo_frame(c, t)
        self.leaves_frame(c, t)
        self.mailbox(c, t)
        self.puff(c, t)
        self.item_frame(c, t)
        self.scroll_frame(c, t)
        return c.convert("RGB")


def main():
    print("positions from the layout editor" if apply_editor_layout() else "built-in positions (no editor screen yet)")
    scene = Scene()
    if "--t" in sys.argv:
        t = float(sys.argv[sys.argv.index("--t") + 1])
        scene.frame(t).save(OUT / f"frame_{t}.png")
        print("saved", OUT / f"frame_{t}.png")
        return
    n = round(LENGTH * FPS)
    with tempfile.TemporaryDirectory() as tmp:
        for i in range(n):
            scene.frame(i / FPS).save(Path(tmp) / f"f{i:04d}.png")
        src = str(Path(tmp) / "f%04d.png")
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-framerate", str(FPS), "-i", src, "-c:v", "libx264", "-pix_fmt", "yuv420p",
                        "-crf", "18", str(OUT / "title_paint.mp4")], check=True)
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-framerate", str(FPS), "-i", src, "-vf",
                        "scale=960:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=200[p];[b][p]paletteuse=dither=sierra2_4a",
                        str(OUT / "title_paint.gif")], check=True)
        scene.frame(LENGTH - 0.01).save(OUT / "title_paint_last.png")
    print("wrote", OUT / "title_paint.gif", OUT / "title_paint.mp4")


if __name__ == "__main__":
    main()
