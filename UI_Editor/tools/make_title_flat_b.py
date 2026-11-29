"""Title screen, flat style, version B: redrawn as vector art in the current title's layout.

Same composition as the painted title (wall, grass, rocks, mailbox with open lid, letters/breads/crumbs
at the spots in assets/title/title_motion.json), drawn in the flat look of the uploaded references.

Writes assets/title_flat/B/:
- scene.svg / scene.png   wall, grass, rocks, mailbox and items (1672x941)
- logo.svg  / logo.png    the logo on a transparent background
- preview.png             1280x720 like the game: scene + logo + chalk menu

Run:  uv run --no-project --with pillow --with numpy --with opencv-python-headless python -I make_title_flat_b.py
"""
import json
import math
import random
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
from make_title_flat_a import UNITY_TITLE, paste_fit  # noqa: E402

EDITOR = Path(__file__).resolve().parents[1]
OUT = EDITOR / "assets" / "title_flat" / "B"
MOTION = EDITOR / "assets" / "title" / "title_motion.json"
CHROME = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
W, H = 1672, 941

INK = "#7A3B22"          # outline brown used by the logo
CREAM = "#F8E9D2"
CREAM_D = "#E6CBA5"
RED, RED_D, RED_DD = "#E5534B", "#C9423C", "#9E2F2C"
YELLOW, YELLOW_D = "#F6BE3B", "#E9A52C"
BREAD, BREAD_L, BREAD_D = "#F0A03E", "#F8C96A", "#DD8630"
GRASS, GRASS_D, GRASS_L = "#9CCB4E", "#77B043", "#B4D965"
ROCK, ROCK_L = "#B08F86", "#C6A89E"
BRICKS = ["#E39A63", "#D0805C", "#C46F55", "#E9AA72", "#D98B5E"]
MORTAR = "#EBC9A3"

rnd = random.Random(7)


def wall():
    out = [f'<rect width="{W}" height="700" fill="{MORTAR}"/>']
    bw, bh, gap = 178, 70, 9
    for row in range(9):
        y = -28 + row * (bh + gap)
        x = -((row % 2) * (bw / 2)) - 30
        while x < W:
            c = rnd.choice(BRICKS)
            out.append(f'<rect x="{x:.0f}" y="{y}" width="{bw - gap}" height="{bh}" rx="13" fill="{c}"/>')
            x += bw
    return "\n".join(out)


def tuft(x, y, s, color):
    blades = []
    for i, (dx, ht, lean) in enumerate([(-22, 46, -14), (-9, 62, -5), (5, 70, 4), (18, 54, 12), (30, 38, 18)]):
        bx = x + dx * s
        tip_x, tip_y = bx + lean * s, y - ht * s
        blades.append(f'M{bx - 8 * s:.1f},{y} Q{bx - 4 * s:.1f},{y - ht * s * .55:.1f} {tip_x:.1f},{tip_y:.1f} '
                      f'Q{bx + 5 * s:.1f},{y - ht * s * .5:.1f} {bx + 9 * s:.1f},{y} Z')
    return f'<path d="{" ".join(blades)}" fill="{color}"/>'


def grass():
    top = 625
    bumps = " ".join(f"<circle cx='{x}' cy='{top + 18 + rnd.randint(-8, 8)}' r='{rnd.randint(38, 52)}' fill='{GRASS}'/>"
                     for x in range(-20, W + 60, 62))
    out = [bumps, f'<rect x="0" y="{top + 18}" width="{W}" height="{H - top}" fill="{GRASS}"/>']
    # lighter and darker swells on the lawn
    for _ in range(14):
        cx, cy = rnd.randint(0, W), rnd.randint(top + 90, H)
        out.append(f'<ellipse cx="{cx}" cy="{cy}" rx="{rnd.randint(90, 180)}" ry="{rnd.randint(22, 40)}" '
                   f'fill="{rnd.choice([GRASS_L, GRASS_D])}" opacity=".45"/>')
    for x in range(-10, W + 40, 70):
        out.append(tuft(x + rnd.randint(-15, 15), top + 30 + rnd.randint(-6, 10), rnd.uniform(.9, 1.3),
                        rnd.choice([GRASS_D, GRASS_D, GRASS_L])))
    for _ in range(18):
        out.append(tuft(rnd.randint(0, W), rnd.randint(top + 120, H + 10), rnd.uniform(.7, 1.1), GRASS_D))
    return "\n".join(out)


def rocks():
    out = []
    for cx, cy, w, h in [(150, 835, 150, 90), (1170, 875, 175, 85), (1565, 860, 110, 70)]:
        for k, (ox, oy, sx) in enumerate([(-w * .28, h * .08, 1), (w * .3, h * .22, .7)]):
            rx, ry = w * .55 * sx, h * .85 * sx
            x0, y0 = cx + ox, cy + oy
            out.append(f'<path d="M{x0 - rx:.0f},{y0 + ry * .45:.0f} Q{x0 - rx * .9:.0f},{y0 - ry:.0f} {x0 + rx * .1:.0f},{y0 - ry:.0f} '
                       f'Q{x0 + rx:.0f},{y0 - ry * .8:.0f} {x0 + rx:.0f},{y0 + ry * .45:.0f} Z" fill="{ROCK}"/>')
            out.append(f'<path d="M{x0 - rx * .7:.0f},{y0 - ry * .1:.0f} Q{x0 - rx * .5:.0f},{y0 - ry * .85:.0f} {x0 + rx * .15:.0f},{y0 - ry * .85:.0f} '
                       f'Q{x0 - rx * .3:.0f},{y0 - ry * .5:.0f} {x0 - rx * .7:.0f},{y0 - ry * .1:.0f} Z" fill="{ROCK_L}"/>')
    return "\n".join(out)


def envelope(x, y, w, h, rot):
    cx, cy = x + w / 2, y + h / 2
    ew, eh = w * .92, h * .72
    l, t = cx - ew / 2, cy - eh / 2
    return (f'<g transform="rotate({rot:.1f} {cx:.0f} {cy:.0f})">'
            f'<rect x="{l:.0f}" y="{t:.0f}" width="{ew:.0f}" height="{eh:.0f}" rx="6" fill="{CREAM}" stroke="{CREAM_D}" stroke-width="3"/>'
            f'<path d="M{l + 4:.0f},{t + 4:.0f} L{cx:.0f},{t + eh * .58:.0f} L{l + ew - 4:.0f},{t + 4:.0f}" fill="none" stroke="{CREAM_D}" stroke-width="4" stroke-linejoin="round"/>'
            f'<path d="M{l + 4:.0f},{t + eh - 4:.0f} L{cx - ew * .12:.0f},{t + eh * .5:.0f} M{l + ew - 4:.0f},{t + eh - 4:.0f} L{cx + ew * .12:.0f},{t + eh * .5:.0f}" stroke="{CREAM_D}" stroke-width="3" opacity=".7"/>'
            f'</g>')


def croissant(x, y, w, h, rot):
    # a crescent of five puffy bands along an arc, thick in the middle, thin at the horns
    cx, cy = x + w / 2, y + h / 2
    rx, ry = w * .32, h * .3
    oy = cy + ry * .55
    t = min(w, h) * .55
    def pt(a):
        return cx + rx * math.cos(math.radians(a)), oy - ry * math.sin(math.radians(a)) * 1.25
    bands = [(165, 22, .62, BREAD), (15, 22, .62, BREAD), (130, 26, .78, BREAD_L), (50, 26, .78, BREAD_L), (90, 28, 1, BREAD)]
    parts = []
    for a, span, s, col in bands:
        (x1, y1), (x2, y2), (xm, ym) = pt(a - span / 2), pt(a + span / 2), pt(a)
        parts.append(f'<path d="M{x1:.1f},{y1:.1f} Q{2 * xm - (x1 + x2) / 2:.1f},{2 * ym - (y1 + y2) / 2:.1f} {x2:.1f},{y2:.1f}" '
                     f'fill="none" stroke="{col}" stroke-width="{t * s:.1f}" stroke-linecap="round"/>')
    return f'<g transform="rotate({rot:.1f} {cx:.0f} {cy:.0f})">{"".join(parts)}</g>'


def crumb(x, y, w, h):
    cx, cy = x + w / 2, y + h / 2
    r = max(6, min(w, h) * .45)
    petals = "".join(f'<circle cx="{cx + math.cos(a) * r * .55:.1f}" cy="{cy + math.sin(a) * r * .55:.1f}" r="{r * .5:.1f}"/>'
                     for a in [i * 2 * math.pi / 5 for i in range(5)])
    return f'<g fill="{BREAD_L}">{petals}<circle cx="{cx:.1f}" cy="{cy:.1f}" r="{r * .5:.1f}"/></g>'


def cake(x, y, w, h):
    s = w / 200
    def P(px, py):
        return f"{x + px * s:.1f},{y + py * s:.1f}"
    return (f'<g transform="rotate(-18 {x + w / 2:.0f} {y + h / 2:.0f})">'
            f'<polygon points="{P(10, 95)} {P(190, 95)} {P(190, 170)} {P(10, 170)}" fill="#F9D27E"/>'
            f'<rect x="{x + 10 * s:.1f}" y="{y + 120 * s:.1f}" width="{180 * s:.1f}" height="{14 * s:.1f}" fill="{CREAM}"/>'
            f'<circle cx="{x + 55 * s:.1f}" cy="{y + 128 * s:.1f}" r="{14 * s:.1f}" fill="{RED}"/><circle cx="{x + 55 * s:.1f}" cy="{y + 128 * s:.1f}" r="{7 * s:.1f}" fill="#F27D73"/>'
            f'<circle cx="{x + 130 * s:.1f}" cy="{y + 128 * s:.1f}" r="{14 * s:.1f}" fill="{RED}"/><circle cx="{x + 130 * s:.1f}" cy="{y + 128 * s:.1f}" r="{7 * s:.1f}" fill="#F27D73"/>'
            f'<polygon points="{P(10, 95)} {P(190, 95)} {P(160, 70)} {P(40, 70)}" fill="{CREAM}"/>'
            f'<rect x="{x + 10 * s:.1f}" y="{y + 160 * s:.1f}" width="{180 * s:.1f}" height="{12 * s:.1f}" fill="{YELLOW_D}"/>'
            f'<ellipse cx="{x + 100 * s:.1f}" cy="{y + 66 * s:.1f}" rx="{38 * s:.1f}" ry="{18 * s:.1f}" fill="#FFF6E6"/>'
            f'<path d="M{P(78, 52)} Q{P(100, 5)} {P(124, 52)} Q{P(100, 70)} {P(78, 52)} Z" fill="{RED}"/>'
            f'<path d="M{P(92, 22)} l{-14 * s:.1f},{-12 * s:.1f} M{P(100, 18)} l0,{-16 * s:.1f} M{P(108, 22)} l{14 * s:.1f},{-12 * s:.1f}" stroke="#6FAF45" stroke-width="{7 * s:.1f}" stroke-linecap="round"/>'
            f'</g>')


def mailbox():
    # post and bracket
    out = [f'<rect x="1452" y="440" width="78" height="440" rx="10" fill="{CREAM}"/>',
           f'<rect x="1492" y="440" width="38" height="440" rx="8" fill="{CREAM_D}" opacity=".6"/>',
           f'<path d="M1452,560 L1385,470 L1410,455 L1470,530 Z" fill="{CREAM}"/>',
           f'<ellipse cx="1491" cy="880" rx="56" ry="14" fill="{GRASS_D}" opacity=".6"/>']
    # body: rounded-top tunnel seen from the front-left
    out += [f'<path d="M1330,450 L1330,300 Q1330,215 1420,212 L1540,212 Q1620,215 1622,300 L1622,450 Z" fill="{RED}"/>',
            f'<path d="M1330,450 L1330,300 Q1330,215 1405,212 L1430,212 Q1405,240 1404,300 L1404,450 Z" fill="{RED_D}"/>',
            f'<path d="M1342,444 L1342,305 Q1342,235 1392,232 Q1395,250 1394,305 L1394,444 Z" fill="{RED_DD}"/>',
            f'<rect x="1404" y="410" width="218" height="40" fill="{RED_D}"/>']
    out += [f'<circle cx="{x}" cy="430" r="7" fill="{CREAM}"/>' for x in (1440, 1490, 1540, 1590)]
    # knob and flag
    out += [f'<rect x="1462" y="186" width="70" height="30" rx="12" fill="{CREAM}"/>',
            f'<circle cx="1497" cy="160" r="34" fill="{RED}"/><circle cx="1486" cy="148" r="10" fill="#F07D74"/>',
            f'<rect x="1340" y="195" width="20" height="170" rx="8" fill="{YELLOW}"/>',
            f'<rect x="1340" y="190" width="70" height="44" rx="8" fill="{YELLOW}"/>',
            f'<circle cx="1350" cy="352" r="18" fill="{YELLOW_D}"/><circle cx="1350" cy="352" r="7" fill="{RED_D}"/>']
    # open lid hanging from the hinge, with a letter and croissants in the mouth
    out += [f'<path d="M1402,444 L1180,540 Q1130,560 1150,590 Q1170,612 1230,595 L1410,470 Z" fill="{RED}"/>',
            f'<path d="M1402,444 L1180,540 Q1150,552 1160,575 L1395,470 Z" fill="{RED_D}"/>',
            f'<circle cx="1205" cy="568" r="11" fill="{BREAD_L}"/>',
            envelope(1220, 360, 160, 120, -28),
            croissant(1275, 300, 120, 110, -40),
            croissant(1290, 400, 120, 100, 15)]
    return "\n".join(out)


def scene_svg():
    motion = json.loads(MOTION.read_text(encoding="utf-8"))
    letters, breads = [], []  # breads drawn over the letters, as in the painted title
    for i, it in enumerate(motion["items"]):
        x, y, w, h = it["x"], it["y"], it["w"], it["h"]
        rot = rnd.uniform(-18, 18)
        if it["kind"] == "letter":
            letters.append(envelope(x, y, w, h, rot))
        elif it["kind"] == "crumb":
            breads.append(crumb(x, y, w, h))
        elif i == 0:
            breads.append(cake(x, y, w, h))
        else:
            breads.append(croissant(x, y, w, h, rot))
    items = letters + breads
    body = "\n".join([wall(), grass(), rocks(), mailbox(), *items])
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">{body}</svg>'


def logo_svg():
    font = (Path.home() / "AppData/Local/Microsoft/Windows/Fonts/Montserrat-Black.ttf").as_uri()
    lw, lh = 960, 620
    def letters(word, x0, y, size, step, fill, rots):
        out = []
        for i, ch in enumerate(word):
            x = x0 + i * step
            out.append(f'<text x="{x}" y="{y}" font-size="{size}" text-anchor="middle" fill="{fill}" stroke="{INK}" '
                       f'stroke-width="26" stroke-linejoin="round" paint-order="stroke" transform="rotate({rots[i]} {x} {y})">{ch}</text>')
        return "".join(out)
    secret = letters("SECRET", 245, 290, 150, 104, "#FFF4E2", [-6, 3, -4, 5, -3, 4])
    # RECIPE: the I is a keyhole block
    rec = letters("REC", 205, 470, 185, 128, YELLOW, [-5, 4, -3])
    pe = letters("PE", 715, 470, 185, 128, YELLOW, [4, -5])
    key = (f'<g transform="rotate(3 590 405)"><rect x="540" y="318" width="100" height="168" rx="30" fill="{YELLOW}" stroke="{INK}" stroke-width="13"/>'
           f'<circle cx="590" cy="385" r="22" fill="{INK}"/><path d="M576,395 L566,452 L614,452 L604,395 Z" fill="{INK}"/></g>')
    hat = (f'<g transform="rotate(-12 300 110)"><circle cx="255" cy="105" r="48" fill="#FFF4E2"/><circle cx="310" cy="80" r="58" fill="#FFF4E2"/>'
           f'<circle cx="362" cy="108" r="46" fill="#FFF4E2"/><rect x="232" y="118" width="140" height="70" rx="12" fill="#FFF4E2"/>'
           f'<rect x="232" y="160" width="140" height="28" rx="8" fill="{CREAM_D}"/></g>')
    spoon = (f'<g transform="rotate(14 860 200)"><ellipse cx="860" cy="120" rx="40" ry="55" fill="{YELLOW}"/>'
             f'<rect x="850" y="160" width="20" height="170" rx="10" fill="{YELLOW}"/></g>'
             f'<g transform="rotate(32 905 230)" fill="none" stroke="#FFF4E2" stroke-width="10"><ellipse cx="905" cy="170" rx="30" ry="62"/>'
             f'<ellipse cx="905" cy="170" rx="12" ry="62"/></g><rect x="880" y="225" width="16" height="120" rx="8" fill="#FFF4E2" transform="rotate(32 905 230)"/>')
    leaves = (f'<path d="M120,330 Q120,240 210,250 Q215,330 120,330 Z" fill="#5FAE45"/><path d="M95,410 Q110,330 190,350 Q180,420 95,410 Z" fill="#4E9A3C"/>'
              f'<path d="M870,470 Q930,420 965,480 Q920,530 870,470 Z" fill="#5FAE45"/>')
    sparks = (f'<path d="M150,190 L175,150 L190,165 Z M140,225 L195,210 L195,232 Z" fill="{YELLOW}" stroke="{YELLOW}" stroke-width="10" stroke-linejoin="round"/>'
              f'<path d="M915,330 q8,-28 16,0 q28,8 0,16 q-8,28 -16,0 q-28,-8 0,-16 Z" fill="{YELLOW}"/>')
    swoosh = f'<path d="M260,560 Q520,500 790,555" fill="none" stroke="{CREAM}" stroke-width="30" stroke-linecap="round"/>'
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{lw}" height="{lh}" viewBox="0 0 {lw} {lh}">'
            f'<style>@font-face{{font-family:L;src:url("{font}")}} text{{font-family:L;font-weight:900}}</style>'
            f'{leaves}{hat}{spoon}{sparks}{secret}{rec}{key}{pe}{swoosh}</svg>'), (lw, lh)


def render(svg, size, out_png):
    with tempfile.TemporaryDirectory() as tmp:
        page = Path(tmp) / "p.html"
        page.write_text(f'<!doctype html><html><body style="margin:0;background:transparent">{svg}</body></html>', encoding="utf-8")
        subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files",
                        "--default-background-color=00000000", f"--window-size={size[0]},{size[1]}",
                        "--virtual-time-budget=3000", f"--screenshot={out_png}", page.as_uri()],
                       check=True, capture_output=True)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    scene = scene_svg()
    (OUT / "scene.svg").write_text(scene, encoding="utf-8")
    render(scene, (W, H), OUT / "scene.png")
    logo, size = logo_svg()
    (OUT / "logo.svg").write_text(logo, encoding="utf-8")
    render(logo, size, OUT / "logo.png")
    logo_img = Image.open(OUT / "logo.png").convert("RGBA")
    logo_img = logo_img.crop(logo_img.getbbox())
    logo_img.save(OUT / "logo.png")

    view = Image.open(OUT / "scene.png").convert("RGBA").resize((1280, 720), Image.LANCZOS)
    data = json.loads((UNITY_TITLE / "title.json").read_text(encoding="utf-8"))
    for c in data["chalk"]:
        for key in ("doodle", "file"):
            f = UNITY_TITLE / (Path(c[key]).name + ".png")
            if f.exists():
                im = Image.open(f).convert("RGBA").resize((round(c["w"]), round(c["h"])), Image.LANCZOS)
                layer = Image.new("RGBA", view.size)
                layer.paste(im, (round(c["x"]), round(c["y"])), im)
                view.alpha_composite(layer)
    L = data["logo"]
    paste_fit(view, logo_img, (L["x"], L["y"], L["w"], L["h"]))
    view.convert("RGB").save(OUT / "preview.png")
    print("wrote", OUT)


if __name__ == "__main__":
    main()
