"""Save the animated title screen as a GIF and its last frame as a PNG.

Starts the installed Chrome headless, opens title.html, holds the animation at each moment with
window.freezeAt, takes a screenshot per frame (Chrome DevTools protocol) and joins them into a GIF.
The layout editor's server must be running (http://127.0.0.1:5177).

Run:  uv run --no-project --with websocket-client --with pillow python -I record_title.py [out_dir]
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

import websocket
from PIL import Image

CHROME = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
URL = "http://127.0.0.1:5177/title.html?t=0&bar=0"
PORT = 9333
FPS = 12
HOLD = 1.5               # seconds the finished screen stays before the GIF loops
GIF_SIZE = (640, 360)


class Tab:
    def __init__(self, ws_url):
        self.ws = websocket.create_connection(ws_url, timeout=60, suppress_origin=True)
        self.n = 0

    def call(self, method, **params):
        self.n += 1
        self.ws.send(json.dumps({"id": self.n, "method": method, "params": params}))
        while True:
            msg = json.loads(self.ws.recv())
            if msg.get("id") == self.n:
                if "error" in msg:
                    raise RuntimeError(msg["error"])
                return msg["result"]

    def eval(self, expr):
        r = self.call("Runtime.evaluate", expression=expr, awaitPromise=True, returnByValue=True)
        return r["result"].get("value")

    def shot(self):
        data = self.call("Page.captureScreenshot", format="png")["data"]
        return Image.open(io.BytesIO(base64.b64decode(data))).convert("RGB")


def main(out_dir: Path) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    profile = tempfile.mkdtemp(prefix="title_rec_")
    chrome = subprocess.Popen([CHROME, "--headless=new", f"--remote-debugging-port={PORT}", f"--user-data-dir={profile}",
                               "--hide-scrollbars", "--window-size=1280,720", "--use-angle=swiftshader",
                               "--enable-unsafe-swiftshader", "about:blank"])
    try:
        for _ in range(50):
            try:
                pages = json.load(urllib.request.urlopen(f"http://127.0.0.1:{PORT}/json"))
                break
            except OSError:
                time.sleep(0.2)
        tab = Tab(next(p for p in pages if p["type"] == "page")["webSocketDebuggerUrl"])
        tab.call("Emulation.setDeviceMetricsOverride", width=1280, height=720, deviceScaleFactor=1, mobile=False)
        tab.call("Page.enable")
        tab.call("Page.navigate", url=URL)
        for _ in range(100):
            if tab.eval("typeof T !== 'undefined' && !!T.logo && document.querySelectorAll('#ui .ui').length > 0"):
                break
            time.sleep(0.1)
        tab.eval("document.fonts.ready.then(() => true)")
        # last moment anything moves: the chalk lines and their circle/underline finish drawing
        end = tab.eval("T.logo + 0.45 * document.querySelectorAll('.ui.chalk').length + 0.6")
        frames = []
        for i in range(int(end * FPS) + 1):
            tab.eval(f"window.freezeAt = {i / FPS}; new Promise(r => requestAnimationFrame(() => requestAnimationFrame(() => r(1))))")
            frames.append(tab.shot())
    finally:
        chrome.terminate()
    frames[-1].save(out_dir / "타이틀_모션_완성.png")
    small = [f.resize(GIF_SIZE, Image.LANCZOS) for f in frames]
    durations = [round(1000 / FPS)] * len(small)
    durations[-1] = int(HOLD * 1000)
    small[0].save(out_dir / "타이틀_모션.gif", save_all=True, append_images=small[1:], duration=durations, loop=0, optimize=True)
    print(f"{len(frames)} frames, {end:.2f}s ->", out_dir / "타이틀_모션.gif")


if __name__ == "__main__":
    main(Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2] / "Screenshots")
