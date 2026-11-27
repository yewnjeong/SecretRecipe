"""Local server for the texture painter.

Serves the painter page, the player GLB and the Player/Textures PNGs, and
accepts PNG uploads that overwrite the textures (previous file is backed up).
"""
import http.server
import os
import re
import shutil
import time

PORT = 5178
HERE = os.path.dirname(os.path.abspath(__file__))
TEX_DIR = os.path.normpath(os.path.join(HERE, "..", "..", "Player", "Textures"))
BACKUP_DIR = os.path.join(TEX_DIR, "_backup")
NAME_RE = re.compile(r"^Player_(Head|Body)_(BaseColor|Normal)\.png$")


class Handler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=HERE, **kwargs)

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def translate_path(self, path):
        path = path.split("?", 1)[0]
        if path.startswith("/tex/"):
            name = os.path.basename(path)
            if NAME_RE.match(name):
                return os.path.join(TEX_DIR, name)
        return super().translate_path(path)

    def do_POST(self):
        if not self.path.startswith("/save/"):
            self.send_error(404)
            return
        name = os.path.basename(self.path.split("?", 1)[0])
        if not NAME_RE.match(name):
            self.send_error(400, "bad texture name")
            return
        data = self.rfile.read(int(self.headers.get("Content-Length", 0)))
        if not data.startswith(b"\x89PNG"):
            self.send_error(400, "not a PNG")
            return
        target = os.path.join(TEX_DIR, name)
        os.makedirs(BACKUP_DIR, exist_ok=True)
        if os.path.exists(target):
            stamp = time.strftime("%Y%m%d_%H%M%S")
            shutil.copy2(target, os.path.join(BACKUP_DIR, f"{name[:-4]}_{stamp}.png"))
        with open(target, "wb") as f:
            f.write(data)
        self.send_response(200)
        self.send_header("Content-Type", "text/plain; charset=utf-8")
        self.end_headers()
        self.wfile.write(f"saved {name}".encode())


if __name__ == "__main__":
    print(f"Texture painter on http://127.0.0.1:{PORT}  (textures: {TEX_DIR})")
    http.server.ThreadingHTTPServer(("127.0.0.1", PORT), Handler).serve_forever()
