"""Turn the rendered 대굴 waving frames (assets/npc/raccoon_wave_XX.png, rendered from the Unity
Raccoon_Rigged model) into: tightly cropped frames sharing one box (for Unity later), an animated
transparent WebP for the editor, and a manifest entry.

Run:  uv run --no-project --with pillow --with numpy python -I npc_wave_sprite.py
"""
import json
from pathlib import Path

import numpy as np
from PIL import Image

EDITOR = Path(__file__).resolve().parents[1]
NPC = EDITOR / "assets" / "npc"
MANIFEST = EDITOR / "assets" / "manifest.json"
FPS = 8

frames = [Image.open(p).convert("RGBA") for p in sorted(NPC.glob("raccoon_wave_[0-9][0-9].png"))]
alpha = np.maximum.reduce([np.array(f)[:, :, 3] for f in frames])
ys, xs = np.nonzero(alpha > 8)
pad = 8
box = (max(xs.min() - pad, 0), max(ys.min() - pad, 0), min(xs.max() + pad + 1, frames[0].width), min(ys.max() + pad + 1, frames[0].height))
cropped = [f.crop(box) for f in frames]
out_dir = NPC / "cropped"
out_dir.mkdir(exist_ok=True)
for i, f in enumerate(cropped):
    f.save(out_dir / f"daegul_wave_{i:02d}.png")
cropped[0].save(NPC / "daegul_wave.webp", save_all=True, append_images=cropped[1:], duration=int(1000 / FPS),
                loop=0, lossless=True, disposal=2)

manifest = json.loads(MANIFEST.read_text("utf-8"))
w, h = cropped[0].size
manifest["npc_daegul_wave"] = {
    "label": "대굴 손 흔들기 (움직임)", "file": "assets/npc/daegul_wave.webp", "source": "Unity Raccoon_Rigged 렌더 8프레임",
    "x": 0, "y": 0, "w": w, "h": h, "textErased": False,
    "frames": [f"assets/npc/cropped/daegul_wave_{i:02d}.png" for i in range(len(cropped))], "fps": FPS,
}
MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), "utf-8")
print("frames", len(cropped), "size", w, "x", h)
