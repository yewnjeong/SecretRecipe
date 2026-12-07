"""Gameplay and friends sections as GIFs with the NPCs waving (frames from capture_npc_frames.mjs).

Run:  node capture_npc_frames.mjs
      uv run --no-project --with pillow --with numpy python -I make_npc_gifs.py
"""
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from gifutil import write_gif  # noqa: E402
from PIL import Image  # noqa: E402

OUT = HERE.parent / "description_images"
FRAME_MS = 125   # 8 fps, same as the game's talking portraits

for name in ["03_gameplay", "05_friends"]:
    files = sorted((HERE / "frames" / name).glob("f*.png"))
    frames = [Image.open(f).convert("RGB") for f in files]
    size = write_gif(frames, OUT / f"{name}.gif", [FRAME_MS] * len(frames), colors=220)
    print(name, len(frames), "frames", round(size / 1e6, 2), "MB")
