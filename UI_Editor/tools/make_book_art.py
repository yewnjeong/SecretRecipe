"""Art for the notebook (가방 · 레시피 도감 · 앨범), rebuilt from the Figma file "게임 UI", page "책(TAB)".

Each piece is laid out in HTML with the Figma values (sizes, colours, gradients, borders, radii,
shadows, and the Figma vector parts downloaded into assets/book/src/), rendered at 2x with a
transparent background in headless Chrome, and written to:
- UI_Editor/assets/book/<name>.png  (+ manifest entries "book_<name>", 1x sizes)
- Unity Resources/BakeUI/book/<name>.png

Run:  uv run --no-project --with websocket-client --with pillow python -I make_book_art.py
"""
import base64
import io
import json
import subprocess
import sys
import tempfile
import time
import urllib.request
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))  # -I leaves the script's folder off the path
from record_title import CHROME, Tab  # noqa: E402

EDITOR = Path(__file__).resolve().parents[1]
SRC = EDITOR / "assets" / "book" / "src"
OUT_EDITOR = EDITOR / "assets" / "book"
OUT_UNITY = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI" / "book"
MANIFEST = EDITOR / "assets" / "manifest.json"
PORT = 9335


def svg(name, inset=None):
    """A Figma vector part: an <img> filling its box (inset = Figma's percentage bleed)."""
    style = "position:absolute;inset:0;width:100%;height:100%"
    if inset:
        style = f"position:absolute;inset:{inset};"
    return f'<img src="file:///{(SRC / name).as_posix()}" style="{style};display:block">'


def grad(a, b):
    return f"linear-gradient(to bottom,{a},{b})"


def box(x, y, w, h, style="", inner=""):
    return f'<div style="position:absolute;left:{x}px;top:{y}px;width:{w}px;height:{h}px;box-sizing:border-box;{style}">{inner}</div>'


PAGE_INSET = "-0.14% -0.19%"
FLIP = "transform:scaleX(-1);"

# name: (width, height, margin, html inside a w x h box). Margin leaves room for shadows; the saved
# picture covers the box plus the margin on every side (the editor/game place it at x - margin, y - margin).
PIECES = {
    "base": (768, 580, 30, "".join([
        box(0, 42, 768, 528, f"background:{grad('#c98b6e', '#a45e4b')};border:2.5px solid #59392b;border-radius:24px;box-shadow:0 8px 18px 1px rgba(57,36,30,.29)"),
        box(10, 48, 748, 516, inner=svg("53fd2.svg", "-0.19% -0.13%")),
        box(15, 60, 738, 497, f"background:{grad('#f8e6ca', '#d6b68f')};border:2px solid #ceaf8b;border-radius:19px"),
        box(24, 55, 360, 492, "", "".join(box(0, dy, 360, 500, inner=svg(f, PAGE_INSET))
                                         for dy, f in ((9, "d9396.svg"), (6, "71455.svg"), (3, "6d62c.svg"), (0, "6b077.svg")))),
        box(384, 55, 360, 492, "", "".join(box(0, dy, 360, 500, FLIP, svg(f, PAGE_INSET))
                                          for dy, f in ((9, "b6151.svg"), (6, "424b4.svg"), (3, "93a4a.svg"), (0, "93761.svg")))),
        box(-6, 170, 31, 43, inner=svg("2b108.svg", "-2.33% -3.23%")),
    ])),
    "tab_on": (138, 47, 0, box(0, 0, 138, 47, f"background:{grad('#ffd47f', '#eeaa48')};border:2px solid #59392b;border-radius:14px")),
    "tab_off": (138, 47, 0, box(0, 0, 138, 47, f"background:{grad('#f3d7bf', '#dbae90')};border:2px solid #59392b;border-radius:14px")),
    "card_selected": (148, 92, 0, box(0, 0, 148, 92, "background:#ffdfab;border:2px solid #ca851f;border-radius:11px")),
    "card_normal": (148, 92, 0, box(0, 0, 148, 92, "background:#f8e5cb;border:2px solid #ceaf8b;border-radius:11px")),
    "card_locked": (148, 92, 0, box(0, 0, 148, 92, f"background:{grad('#faebd5', '#f1dec2')};border:2px solid #ceaf8b;border-radius:11px")),
    "lock": (15, 17, 0, box(2, 0, 11, 12, "background:#f8e5cb;border:2px solid #866a50;border-radius:5px")
             + box(0, 6, 15, 11, "background:#866a50;border-radius:3px")),
    "silhouette_0": (102, 61, 0, svg("ac450.svg")),
    "silhouette_1": (94, 51, 0, svg("88e18.svg")),
    "silhouette_2": (106.4, 61, 0, svg("6c9a8.svg")),
    "silhouette_3": (102, 61, 0, svg("06aec.svg")),
    "silhouette_4": (102, 61, 0, svg("689fd.svg")),
    "silhouette_failed": (80, 47, 0, svg("73c9e.svg")),
    "ribbon": (194.4, 51.6, 0, svg("9e3e8.svg", "-1.55% -0.41%")),
    "close": (38, 38, 0, svg("c3437.svg")),
    "chip": (277, 34, 0, box(0, 0, 277, 34, "background:#f7e0be;border:1.5px solid #dcb895;border-radius:8px")),
    "cream_panel": (91.6, 86, 0, box(0, 0, 91.6, 86, f"background:{grad('#fff3dd', '#f5dfbf')};border:1.4px solid #bc8a66;border-radius:15.9px")),
    "button_try": (106, 28, 0, box(0, 0, 106, 28, "background:#ffd47f;border:1.5px solid #c39673;border-radius:8px")),
    "button_yellow": (78.8, 24.2, 0, box(0, 0, 78.8, 24.2, f"background:{grad('#ffd47f', '#eeaa48')};border:1.17px solid #c39673;border-radius:6.2px")),
    "button_green": (78.8, 24.2, 0, box(0, 0, 78.8, 24.2, f"background:{grad('#d5ddb5', '#b2be94')};border:1.17px solid #c39673;border-radius:6.2px")),
    "scarf": (78, 75, 0, svg("27963.svg")),
    "item_blank": (54.2, 54.2, 0, svg("c70e5.svg")),
    "pet_face": (77, 75, 0, svg("40eb6.svg")),
    "photo_frame": (284, 169, 0, box(0, 0, 284, 169, f"background:{grad('#fff4dd', '#f0dfc7')};border:1.5px solid #ceac8e;border-radius:3px")),
    "photo_blank": (270, 154, 0, box(0, 0, 270, 154, f"background:{grad('#a0aca1', '#697d76')}")),
    "tape": (62.5, 25.2, 0, box(0.75, 2.6, 61, 20, f"background:{grad('#e3c9a9', '#c7ac8d')};border-radius:2px;transform:rotate(-5deg)")),
    "arrow_prev": (13, 16, 0, svg("53d5c.svg")),
    "arrow_next": (13, 16, 0, svg("3db48.svg")),
    # lines and bars (stretched to their layer's size)
    "line_title": (8, 2, 0, box(0, 0, 8, 2, "background:#bd8765")),
    "line_detail": (8, 2, 0, box(0, 0, 8, 2, "background:#d7b794")),
    "line_bag": (8, 2, 0, box(0, 0, 8, 2, "background:#d6b591")),
    "scroll_track": (6, 40, 0, box(0, 0, 6, 40, "background:#e6ccac;border-radius:3px")),
    "scroll_handle": (6, 40, 0, box(0, 0, 6, 40, "background:#b38c6b;border-radius:3px")),
    "bar_back": (252, 9, 0, box(0, 0, 252, 9, "background:#d9c6a6;border-radius:5px")),
    "bar_fill": (152, 9, 0, box(0, 0, 152, 9, "background:#9cae79;border-radius:5px")),
}
LABELS = {"base": "책 · 표지와 내지", "tab_on": "책 · 탭 (지금)", "tab_off": "책 · 탭", "card_selected": "책 · 카드 (선택)",
          "card_normal": "책 · 카드", "card_locked": "책 · 카드 (미발견)", "lock": "책 · 자물쇠", "ribbon": "책 · 천 리본",
          "close": "책 · 닫기", "chip": "책 · 기술 칸", "cream_panel": "책 · 아이템 칸", "button_try": "책 · 입어 보기",
          "button_yellow": "책 · 노란 버튼", "button_green": "책 · 초록 버튼", "scarf": "책 · 스카프 (임시)",
          "item_blank": "책 · 아이템 (임시)", "pet_face": "책 · 펫 얼굴 (임시)", "photo_frame": "책 · 인화지",
          "photo_blank": "책 · 빈 사진", "tape": "책 · 종이 테이프", "arrow_prev": "책 · 이전 페이지", "arrow_next": "책 · 다음 페이지",
          "silhouette_failed": "책 · 실패작 실루엣"}


def main():
    OUT_EDITOR.mkdir(parents=True, exist_ok=True)
    OUT_UNITY.mkdir(parents=True, exist_ok=True)
    # every piece on one page, stacked down with gaps
    y, parts, spots = 40, [], {}
    for name, (w, h, m, inner) in PIECES.items():
        spots[name] = (40 - m, y - m, w + 2 * m, h + 2 * m)
        parts.append(f'<div id="{name}" style="position:absolute;left:40px;top:{y}px;width:{w}px;height:{h}px">{inner}</div>')
        y += h + 2 * m + 40
    html = f'<!doctype html><html><body style="margin:0;background:transparent;width:900px;height:{y}px">{"".join(parts)}</body></html>'
    page = Path(tempfile.mkdtemp(prefix="book_art_")) / "pieces.html"
    page.write_text(html, "utf-8")

    profile = tempfile.mkdtemp(prefix="book_art_profile_")
    chrome = subprocess.Popen([CHROME, "--headless=new", f"--remote-debugging-port={PORT}", f"--user-data-dir={profile}",
                               "--allow-file-access-from-files", "--hide-scrollbars", "about:blank"])
    try:
        for _ in range(50):
            try:
                pages = json.load(urllib.request.urlopen(f"http://127.0.0.1:{PORT}/json"))
                break
            except OSError:
                time.sleep(0.2)
        tab = Tab(next(p for p in pages if p["type"] == "page")["webSocketDebuggerUrl"])
        tab.call("Emulation.setDeviceMetricsOverride", width=900, height=int(y), deviceScaleFactor=2, mobile=False)
        tab.call("Emulation.setDefaultBackgroundColorOverride", color={"r": 0, "g": 0, "b": 0, "a": 0})
        tab.call("Page.enable")
        tab.call("Page.navigate", url=page.as_uri())
        for _ in range(100):
            if tab.eval("document.readyState === 'complete' && [...document.images].every(i => i.complete && i.naturalWidth)"):
                break
            time.sleep(0.1)
        manifest = json.loads(MANIFEST.read_text("utf-8"))
        for name, (x, yy, w, h) in spots.items():
            data = tab.call("Page.captureScreenshot", format="png", captureBeyondViewport=True,
                            clip={"x": x, "y": yy, "width": w, "height": h, "scale": 1})["data"]
            img = Image.open(io.BytesIO(base64.b64decode(data))).convert("RGBA")
            for out in (OUT_EDITOR, OUT_UNITY):
                img.save(out / f"{name}.png")
            m = PIECES[name][2]
            manifest[f"book_{name}"] = {"label": LABELS.get(name, "책 · " + name), "file": f"assets/book/{name}.png",
                                        "source": f"BakeUI/book/{name}.png", "x": 0, "y": 0,
                                        "w": round(w, 1), "h": round(h, 1), "margin": m, "textErased": False}
        MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), "utf-8")
    finally:
        chrome.terminate()
    print("rendered", len(spots), "pieces")


if __name__ == "__main__":
    main()
