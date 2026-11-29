"""Put the painted title's last frame into the layout editor as the screen "타이틀 그림 (마지막 장면)",
one layer per piece, so positions can be moved by hand. make_title_paint_gif.py reads them back.

Each layer carries a "role" the GIF script looks for:
  bg, logo, mailbox_open, mailbox_closed (hidden at first: it's where the closed mailbox stands
  before it bursts open), scroll_big, scroll_small, text_big, text_small, item:<file name>

The editor server must be running (http://127.0.0.1:5177). Running it again replaces the screen
with the GIF script's built-in defaults (the edited positions are lost; layout.json backups keep them).

Run:  uv run --no-project --with pillow --with numpy python -I add_title_paint_to_editor.py
"""
import base64
import io
import json
import sys
import urllib.request
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import make_title_paint_gif as G  # noqa: E402

SERVER = "http://127.0.0.1:5177"
KEY = "title_paint"
S = G.S


def post(path, payload):
    req = urllib.request.Request(SERVER + path, json.dumps(payload).encode("utf-8"), {"Content-Type": "application/json"})
    with urllib.request.urlopen(req) as r:
        return json.loads(r.read().decode("utf-8"))


def upload(img, label):
    buf = io.BytesIO()
    img.save(buf, "PNG")
    data = "data:image/png;base64," + base64.b64encode(buf.getvalue()).decode()
    return post("/api/upload", {"dataUrl": data, "kind": "image", "label": label, "w": img.width, "h": img.height})["id"]


def image_layer(role, name, img, label, cx, cy, w, rot=0, hidden=False, locked=False):
    """cx, cy, w in picture pixels (centre); stored as canvas pixels (top-left)."""
    h = w * img.height / img.width
    layer = {"id": f"tp_{role.replace(':', '_').replace('.', '_')}", "type": "image", "name": name, "role": role,
             "asset": upload(img, label), "x": round((cx - w / 2) * S, 1), "y": round((cy - h / 2) * S, 1),
             "w": round(w * S, 1), "h": round(h * S, 1), "flipX": False, "opacity": 1, "hidden": hidden, "locked": locked}
    if rot:
        layer["rotation"] = rot
    return layer


NAMES = {"letter": "편지", "croissant": "크루아상", "crumb": "부스러기"}


def main():
    scene = G.Scene()
    layers = [image_layer("bg", "배경", G.load("bg.png"), "새 타이틀 배경", 836, 470.5, 1672, locked=True)]
    lg = G.LOGO
    layers.append(image_layer("logo", "로고 (분필)", scene.logo, "새 타이틀 로고", lg["x"] + lg["w"] / 2,
                              lg["y"] + lg["w"] * scene.logo.height / scene.logo.width / 2, lg["w"]))
    for role, name, img, at, hidden in [("mailbox_closed", "우체통 (닫힘, 처음 장면)", scene.closed, G.CLOSED, True),
                                        ("mailbox_open", "우체통 (열림)", scene.open, G.OPEN, False)]:
        w = img.width * at["s"]
        layers.append(image_layer(role, name, img, f"새 타이틀 {name}", at["x"] + w / 2, at["y"] + img.height * at["s"] / 2, w, hidden=hidden))
    counts = {}
    for file, x, y, w, rot in G.LANDING:
        kind = file.split("_")[0]
        counts[kind] = counts.get(kind, 0) + 1
        name = f"{NAMES[kind]} {counts[kind]}"
        layers.append(image_layer(f"item:{file}", name, G.load(file), f"새 타이틀 {name}", x, y, w, rot))
    for i, (role, name) in enumerate([("scroll_big", "종이 (큰)"), ("scroll_small", "종이 (작은)")]):
        end, img = G.SCROLL_END[i], scene.scrolls[i]
        layers.append(image_layer(role, name, img, f"새 타이틀 {name}", end["cx"], end["cy"], end["w"], end["rot"]))
    for i, role in enumerate(["text_big", "text_small"]):
        end, img = G.SCROLL_END[i], scene.scrolls[i]
        text, share = G.TEXT[i]
        k = end["w"] / img.width                       # scroll picture px -> picture px
        size = img.width * share * k * S               # font size on the canvas
        cx = end["cx"] + (img.width * .56 - img.width / 2) * k
        w, h = size * len(text) * 1.0, size * 1.5
        layers.append({"id": f"tp_{role}", "type": "text", "name": f"글씨 ({text})", "role": role, "text": text,
                       "x": round(cx * S - w / 2, 1), "y": round(end["cy"] * S - h / 2, 1), "w": round(w, 1), "h": round(h, 1),
                       "size": round(size), "font": "bold", "color": "#5C3822", "align": "center", "valign": "middle",
                       "opacity": 1, "hidden": False, "locked": False, "rotation": end["rot"]})

    with urllib.request.urlopen(SERVER + "/layout.json") as r:
        layout = json.loads(r.read().decode("utf-8"))
    screens = layout["spaces"][0]["screens"]
    screens[:] = [s for s in screens if s["key"] != KEY]
    at = next(i for i, s in enumerate(screens) if s["key"] == "title") + 1
    screens.insert(at, {"key": KEY, "title": "타이틀 그림 (마지막 장면)", "background": "none", "dim": 0,
                        "note": "새 타이틀 GIF의 마지막 장면이에요. 조각을 옮기면 GIF가 이 위치로 다시 만들어져요. "
                                "닫힌 우체통은 숨겨져 있어요(처음 장면 위치). 글씨는 종이와 함께 움직여요.",
                        "layers": layers})
    print(post("/api/layout", layout), len(layers), "layers")


if __name__ == "__main__":
    main()
