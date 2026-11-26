"""Local server for the UI layout editor.

Serves this folder and saves layout.json when the editor posts to /api/layout.
Each save keeps the previous layout in backups/ (last 200 kept).

Run from this folder:  python server.py   (then open http://127.0.0.1:5177)
"""
import json
import os
import shutil
import threading
import time
import uuid
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

ROOT = Path(__file__).resolve().parent
LAYOUT = ROOT / "layout.json"
BACKUPS = ROOT / "backups"
PORT = 5177
SAVE_LOCK = threading.Lock()


class Handler(SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=str(ROOT), **kwargs)

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def do_POST(self):
        if self.path != "/api/layout":
            self.send_error(404)
            return
        length = int(self.headers.get("Content-Length", 0))
        try:
            data = json.loads(self.rfile.read(length).decode("utf-8"))
            if not isinstance(data.get("screens"), list):
                raise ValueError("screens missing")
        except (ValueError, UnicodeDecodeError) as error:
            self.send_error(400, str(error))
            return
        # One save at a time: two saves arriving together used to write the same temp file at once
        # and leave a broken layout.json behind.
        with SAVE_LOCK:
            # Refuse saves from a window that loaded an older version, so two open editor windows
            # can't silently overwrite each other. The editor tells the user to reload instead.
            current_rev = current_layout_rev()
            if data.get("rev", 0) != current_rev:
                self.reply(409, {"ok": False, "conflict": True, "rev": current_rev})
                return
            data["rev"] = current_rev + 1
            BACKUPS.mkdir(exist_ok=True)
            if LAYOUT.exists():
                shutil.copy2(LAYOUT, BACKUPS / time.strftime("layout_%Y%m%d_%H%M%S.json"))
                for old in sorted(BACKUPS.glob("layout_*.json"))[:-200]:
                    old.unlink()
            text = json.dumps(data, ensure_ascii=False, indent=2)
            json.loads(text)  # never write something the editor can't read back
            tmp = LAYOUT.with_name(f"layout.{uuid.uuid4().hex}.tmp")
            with open(tmp, "w", encoding="utf-8") as f:
                f.write(text)
                f.flush()
                os.fsync(f.fileno())
            os.replace(tmp, LAYOUT)
        self.reply(200, {"ok": True, "rev": data["rev"], "savedAt": time.strftime("%H:%M:%S")})

    def reply(self, status, payload):
        body = json.dumps(payload).encode()
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, fmt, *args):
        if self.command == "POST":
            super().log_message(fmt, *args)


def current_layout_rev() -> int:
    """Rev of layout.json; if the file is unreadable, the newest readable backup's rev."""
    for path in [LAYOUT] + sorted(BACKUPS.glob("layout_*.json"), reverse=True):
        try:
            return json.loads(path.read_text("utf-8")).get("rev", 0)
        except (OSError, ValueError):
            continue
    return 0


if __name__ == "__main__":
    print(f"UI layout editor: http://127.0.0.1:{PORT}")
    ThreadingHTTPServer(("127.0.0.1", PORT), Handler).serve_forever()
