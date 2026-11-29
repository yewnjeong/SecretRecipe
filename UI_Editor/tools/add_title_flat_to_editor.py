"""Put the two flat-style title versions into the layout editor as their own screens,
one movable layer per piece, so their positions can be edited by hand.

- "타이틀 플랫 A": pieces cut from the uploaded flat pictures (make_title_flat_a.py)
- "타이틀 플랫 B": the redrawn vector version (make_title_flat_b.py), each piece rendered on its own

Pieces are uploaded through the editor server (/api/upload) and the screens are saved through
/api/layout, so backups and the "someone else saved" check work as usual. Running it again replaces
both screens (the old uploads stay in assets/uploads/).

The editor server must be running (http://127.0.0.1:5177).
Run:  uv run --no-project --with pillow --with numpy --with opencv-python-headless python -I add_title_flat_to_editor.py
"""
import base64
import io
import json
import sys
import tempfile
import urllib.request
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import make_title_flat_a as A  # noqa: E402
import make_title_flat_b as B  # noqa: E402

SERVER = "http://127.0.0.1:5177"
PIC_W, PIC_H = 1672, 941
CANVAS_W, CANVAS_H = 1280, 720
S = CANVAS_W / PIC_W


def post(path, payload):
    req = urllib.request.Request(SERVER + path, json.dumps(payload).encode("utf-8"),
                                 {"Content-Type": "application/json"})
    with urllib.request.urlopen(req) as r:
        return json.loads(r.read().decode("utf-8"))


def upload(img, label):
    buf = io.BytesIO()
    img.save(buf, "PNG")
    data = "data:image/png;base64," + base64.b64encode(buf.getvalue()).decode()
    return post("/api/upload", {"dataUrl": data, "kind": "image", "label": label, "w": img.width, "h": img.height})["id"]


def crop_piece(img):
    """Trim to the visible part; returns (piece, x, y) in picture pixels."""
    box = img.getbbox()
    return img.crop(box), box[0], box[1]


def a_pieces():
    bg = A.build_bg()
    logo, scene = A.split_scene()
    lab, st, cen, k = A.components(scene)
    pieces = []
    for i in range(1, k):
        x, y, w, h, area = st[i]
        if area < 40:
            continue
        part = A.keep(scene, lab, [i]).crop((x, y, x + w, y + h))
        name = "우체통" if h > 500 else ("케이크" if cen[i][0] < 400 and cen[i][1] < 700 else "조각")
        pieces.append((name, part, x, y))
    return bg, logo, pieces


def b_pieces():
    motion = json.loads(B.MOTION.read_text(encoding="utf-8"))
    frags = [("배경", "\n".join([B.wall(), B.grass(), B.rocks()])), ("우체통", B.mailbox())]
    letters, breads = [], []
    for i, it in enumerate(motion["items"]):
        x, y, w, h = it["x"], it["y"], it["w"], it["h"]
        rot = B.rnd.uniform(-18, 18)
        if it["kind"] == "letter":
            letters.append(("편지", B.envelope(x, y, w, h, rot)))
        elif it["kind"] == "crumb":
            breads.append(("부스러기", B.crumb(x, y, w, h)))
        elif i == 0:
            breads.append(("케이크", B.cake(x, y, w, h)))
        else:
            breads.append(("크루아상", B.croissant(x, y, w, h, rot)))
    frags += letters + breads
    # render all pieces in one page as a grid of picture-sized SVGs, then cut them apart
    cols = 5
    rows = -(-len(frags) // cols)
    svgs = "".join(f'<svg xmlns="http://www.w3.org/2000/svg" width="{PIC_W}" height="{PIC_H}" '
                   f'viewBox="0 0 {PIC_W} {PIC_H}" style="position:absolute;left:{(n % cols) * PIC_W}px;top:{(n // cols) * PIC_H}px">{f}</svg>'
                   for n, (_, f) in enumerate(frags))
    with tempfile.TemporaryDirectory() as tmp:
        sheet = Path(tmp) / "sheet.png"
        B.render(svgs, (PIC_W * cols, PIC_H * rows), sheet)
        big = Image.open(sheet).convert("RGBA")
    out = []
    for n, (name, _) in enumerate(frags):
        x0, y0 = (n % cols) * PIC_W, (n // cols) * PIC_H
        out.append((name, big.crop((x0, y0, x0 + PIC_W, y0 + PIC_H))))
    bg = out[0][1]
    pieces = [(name, *crop_piece(img)) for name, img in out[1:]]
    logo_svg, size = B.logo_svg()
    with tempfile.TemporaryDirectory() as tmp:
        f = Path(tmp) / "logo.png"
        B.render(logo_svg, size, f)
        logo = Image.open(f).convert("RGBA")
    return bg, logo.crop(logo.getbbox()), pieces


def layer(lid, name, asset, x, y, w, h, locked=False):
    return {"id": lid, "type": "image", "name": name, "asset": asset, "x": round(x, 1), "y": round(y, 1),
            "w": round(w, 1), "h": round(h, 1), "flipX": False, "opacity": 1, "hidden": False, "locked": locked}


def fit(img, box):
    x, y, w, h = box
    s = min(w / img.width, h / img.height)
    return x + (w - img.width * s) / 2, y + (h - img.height * s) / 2, img.width * s, img.height * s


def build_screen(tag, title, bg, logo, pieces, chalk_layers, logo_box):
    layers = [layer(f"{tag}_bg", "배경", upload(bg, f"플랫{tag} 배경"), 0, 0, CANVAS_W, CANVAS_H, locked=True)]
    counts = {}
    for name, img, x, y in pieces:
        counts[name] = counts.get(name, 0) + 1
        label = f"{name} {counts[name]}" if name not in ("우체통", "케이크") else name
        layers.append(layer(f"{tag}_p{len(layers)}", label, upload(img, f"플랫{tag} {label}"),
                            x * S, y * S, img.width * S, img.height * S))
    layers.append(layer(f"{tag}_logo", "로고", upload(logo, f"플랫{tag} 로고"), *fit(logo, logo_box)))
    for c in chalk_layers:
        c = dict(c)
        c["id"] = f"{tag}_{c['id']}"
        layers.append(c)
    return {"key": f"title_flat_{tag.lower()}", "title": title, "background": "none", "dim": 0,
            "note": f"플랫 그림체 시안 {tag}. 조각을 끌어서 위치를 바꿀 수 있어요. 배경은 잠겨 있어요.", "layers": layers}


def main():
    with urllib.request.urlopen(SERVER + "/layout.json") as r:
        layout = json.loads(r.read().decode("utf-8"))
    screens = layout["spaces"][0]["screens"]
    title = next(s for s in screens if s["key"] == "title")
    chalk = [l for l in title["layers"] if l.get("chalk")]
    logo_l = next(l for l in title["layers"] if l.get("motion") == "title")
    logo_box = (logo_l["x"], logo_l["y"], logo_l["w"], logo_l["h"])

    new = [build_screen("A", "타이틀 플랫 A (조각 그대로)", *a_pieces(), chalk, logo_box),
           build_screen("B", "타이틀 플랫 B (새로 그림)", *b_pieces(), chalk, logo_box)]
    screens[:] = [s for s in screens if not s["key"].startswith("title_flat_")]
    at = screens.index(title) + 1
    screens[at:at] = new
    res = post("/api/layout", layout)
    print("saved", res, [len(s["layers"]) for s in new])


if __name__ == "__main__":
    main()
