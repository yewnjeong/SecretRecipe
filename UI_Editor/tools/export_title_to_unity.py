"""Copy the animated title screen into Unity: Resources/BakeUI/title/.

- the motion pieces from assets/title/ (background, grass mask, mailbox, lid, letters, breads...)
- the logo, the brush and any other pictures on the editor's "타이틀" screen
- the chalk lines ("시작하기", "게임 방법") and their circle/underline, rendered from title.html
  as transparent pictures (the chalk grain is part of the picture)
- title.json: where everything goes, read by BreadAdventure.Title.cs

The layout editor's server must be running (http://127.0.0.1:5177), Chrome must be installed.

Run:  uv run --no-project --with websocket-client --with pillow python -I export_title_to_unity.py
"""
import base64
import io
import json
import shutil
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
TITLE = EDITOR / "assets" / "title"
OUT = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI" / "title"
PORT = 9334
MARGIN = 200


def res(name):  # Resources.Load path of a picture in OUT
    return "BakeUI/title/" + Path(name).stem


def copy(src: Path, name: str) -> str:
    shutil.copyfile(src, OUT / name)
    return res(name)


def render_chalk(count):
    """Screenshots of each chalk line, once with only its words and once with only its doodle,
    on a transparent background at 2x. Returns [(text_png, doodle_png, rect)] in canvas px."""
    profile = tempfile.mkdtemp(prefix="title_export_")
    chrome = subprocess.Popen([CHROME, "--headless=new", f"--remote-debugging-port={PORT}", f"--user-data-dir={profile}",
                               "--hide-scrollbars", "--window-size=1680,1120", "about:blank"])
    try:
        for _ in range(50):
            try:
                pages = json.load(urllib.request.urlopen(f"http://127.0.0.1:{PORT}/json"))
                break
            except OSError:
                time.sleep(0.2)
        tab = Tab(next(p for p in pages if p["type"] == "page")["webSocketDebuggerUrl"])
        # a bigger page with the 1280x720 stage moved in by MARGIN, so lines reaching past the
        # stage's edge can still be captured (they're cut by the screen edge in the game anyway)
        tab.call("Emulation.setDeviceMetricsOverride", width=1280 + 2 * MARGIN, height=720 + 2 * MARGIN, deviceScaleFactor=2, mobile=False)
        tab.call("Emulation.setDefaultBackgroundColorOverride", color={"r": 0, "g": 0, "b": 0, "a": 0})
        tab.call("Page.enable")
        tab.call("Page.navigate", url="http://127.0.0.1:5177/title.html?t=30&bar=0")
        for _ in range(100):
            if tab.eval("document.querySelectorAll('.ui.chalk').length") == count:
                break
            time.sleep(0.1)
        tab.eval("document.fonts.ready.then(() => new Promise(r => setTimeout(r, 300)))")
        tab.eval(f"""fit = () => {{}}; const st = document.getElementById('stage');
            Object.assign(st.style, {{ transform: 'none', left: '{MARGIN}px', top: '{MARGIN}px', background: 'transparent', overflow: 'visible' }});
            document.documentElement.style.background = document.body.style.background = 'transparent';""")
        tab.eval("""1;
            for (const el of document.querySelectorAll('#gl, #fx, .ui:not(.chalk)')) el.style.visibility = 'hidden'; 1""")
        out = []
        for i in range(count):
            rect = tab.eval(f"""(() => {{ const el = [...document.querySelectorAll('.ui.chalk')].sort((a, b) => a.chalkIndex - b.chalkIndex)[{i}];
                const rs = [el.querySelector('.txt').getBoundingClientRect(), el.querySelector('svg').getBoundingClientRect()];
                const x = Math.floor(Math.min(...rs.map(r => r.left))) - 4, y = Math.floor(Math.min(...rs.map(r => r.top))) - 4;
                const r = Math.ceil(Math.max(...rs.map(r => r.right))) + 4, b = Math.ceil(Math.max(...rs.map(r => r.bottom))) + 4;
                const t = rs[0];
                return {{ x: x - {MARGIN}, y: y - {MARGIN}, w: r - x, h: b - y, text: el.layer.text,
                         tx: t.left - {MARGIN}, ty: t.top - {MARGIN}, tw: t.width, th: t.height }}; }})()""")
            shots = []
            for show in ("txt", "svg"):
                tab.eval(f"""for (const [n, el] of [...document.querySelectorAll('.ui.chalk')].sort((a, b) => a.chalkIndex - b.chalkIndex).entries()) {{
                    el.style.visibility = n === {i} ? '' : 'hidden';
                    el.querySelector('.txt').style.visibility = n === {i} && '{show}' === 'txt' ? '' : 'hidden';
                    el.querySelector('svg').style.visibility = n === {i} && '{show}' === 'svg' ? '' : 'hidden'; }} 1""")
                data = tab.call("Page.captureScreenshot", format="png",
                                clip={"x": rect["x"] + MARGIN, "y": rect["y"] + MARGIN, "width": rect["w"], "height": rect["h"], "scale": 1})["data"]
                shots.append(Image.open(io.BytesIO(base64.b64decode(data))).convert("RGBA"))
            out.append((shots[0], shots[1], rect))
        return out
    finally:
        chrome.terminate()


def main():
    if OUT.exists():
        for f in OUT.glob("*.png"):
            f.unlink()
    OUT.mkdir(parents=True, exist_ok=True)
    motion = json.loads((TITLE / "title_motion.json").read_text("utf-8"))

    def piece(info, name=None):
        src = EDITOR / info["file"]
        return {**{k: info[k] for k in ("x", "y", "w", "h")}, "file": copy(src, name or src.name)}

    data = {
        "size": motion["size"], "hinge": motion["hinge"],
        "background": copy(TITLE / "bg_clean.png", "bg_clean.png"),
        "grassMask": copy(TITLE / "grass_mask.png", "grass_mask.png"),
        "door": piece(motion["door"]), "mouth": piece(motion["mouth"]),
        "items": [{"kind": it["kind"], **piece(it)} for it in motion["items"]],
    }
    if "closed" in motion:
        data["closed"] = {**piece(motion["closed"]), "pivot": motion["closed"]["pivot"]}
    if "closedBackground" in motion:
        data["closedBackground"] = copy(EDITOR / motion["closedBackground"], "bg_closed.png")

    # logo, brush and other pictures from the editor's title screen (1280x720 canvas px)
    layout = json.loads((EDITOR / "layout.json").read_text("utf-8"))
    uploads = json.loads((EDITOR / "assets" / "uploads" / "uploads.json").read_text("utf-8"))
    manifest = {**json.loads((EDITOR / "assets" / "manifest.json").read_text("utf-8")), **uploads}
    screen = next(s for s in layout["spaces"][0]["screens"] if s["key"] == "title")
    data["extras"] = []
    chalk_count = 0
    for l in screen["layers"]:
        if l.get("hidden"):
            continue
        if l["type"] == "text":
            chalk_count += bool(l.get("chalk"))
            continue
        if l["asset"] == "title_bg":
            continue
        role = l.get("motion")
        name = f"{role}.png" if role in ("title", "brush") else f"extra_{len(data['extras'])}.png"
        entry = {"x": l["x"], "y": l["y"], "w": l["w"], "h": l["h"], "rot": l.get("rotation", 0), "opacity": l.get("opacity", 1),
                 "flip": bool(l.get("flipX")), "file": copy(EDITOR / manifest[l["asset"]]["file"], name)}
        if role == "title":
            data["logo"] = entry
        elif role == "brush":
            data["brush"] = entry
        else:
            data["extras"].append(entry)

    data["chalk"] = []
    for i, (text_img, doodle_img, r) in enumerate(render_chalk(chalk_count)):
        text_img.save(OUT / f"chalk_{i}.png")
        doodle_img.save(OUT / f"chalk_{i}_doodle.png")
        data["chalk"].append({"text": r["text"], "x": r["x"], "y": r["y"], "w": r["w"], "h": r["h"],
                              "hit": [round(r["tx"]), round(r["ty"]), round(r["tw"]), round(r["th"])],  # the words' box, clickable
                              "file": res(f"chalk_{i}.png"), "doodle": res(f"chalk_{i}_doodle.png")})

    (OUT / "title.json").write_text(json.dumps(data, ensure_ascii=False, indent=1), "utf-8")
    print("exported", len(list(OUT.glob("*.png"))), "pictures to", OUT)


if __name__ == "__main__":
    main()
