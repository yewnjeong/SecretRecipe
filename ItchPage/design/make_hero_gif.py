"""itch.io hero GIF: the game's painted title opening (UI_Editor/tools/make_title_paint_gif.py),
with the two flying scrolls reading the tagline instead of the menu words.

Run:  uv run --no-project --with pillow --with numpy --with opencv-python-headless python -I make_hero_gif.py [--t SECONDS]
"""
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / "UI_Editor" / "tools"))
import make_title_paint_gif as tp  # noqa: E402
from PIL import Image  # noqa: E402

OUT = HERE.parent / "description_images"
WIDTH = 800          # GIF width (itch shows description images at most ~650-930 px wide)
FPS = 12
END = 8.6            # the tagline is fully written at ~7.7 s
HOLD_MS = 2600       # last frame stays this long before the loop restarts
TAGLINE = ["몰래 배우고,", "몰래 굽고!"]


def main():
    tp.apply_editor_layout()
    tp.TEXT = [(TAGLINE[i], share * 0.92) for i, (_, share) in enumerate(tp.TEXT)]
    scene = tp.Scene()
    # itch rejects images over ~3 MB: keep the background still (moving sky/grass repaint every pixel
    # of every frame); the chalk logo, mailbox, pour, scrolls and leaves still move
    still = scene.bg.copy()
    scene.living_bg = lambda t: still.copy()
    scene.wind_frame = lambda c, t: None
    if "--t" in sys.argv:
        t = float(sys.argv[sys.argv.index("--t") + 1])
        scene.frame(t).save(HERE / f"hero_frame_{t}.png")
        return
    h = round(tp.H * WIDTH / tp.W)
    frames = [scene.frame(i / FPS).resize((WIDTH, h), Image.LANCZOS) for i in range(round(END * FPS) + 1)]
    # one shared palette (taken from the finished picture plus the busy middle) so colours don't flicker
    sample = Image.new("RGB", (WIDTH, h * 3))
    for k, f in enumerate([frames[-1], frames[len(frames) // 2], frames[len(frames) // 3]]):
        sample.paste(f, (0, k * h))
    pal = sample.quantize(colors=160, method=Image.Quantize.MEDIANCUT)
    # dither noise differs frame to frame, so the GIF would store every frame whole; pixels that did not
    # change since the last frame keep last frame's palette index, leaving only moving parts to store
    import numpy as np
    q, prev_rgb, prev_idx = [], None, None
    for f in frames:
        rgb = np.asarray(f)
        idx = np.asarray(f.quantize(palette=pal, dither=Image.Dither.FLOYDSTEINBERG)).copy()
        out = idx.copy()
        if prev_rgb is not None:
            same = (np.abs(rgb.astype(int) - prev_rgb.astype(int)).max(-1) <= 3)
            idx[same] = prev_idx[same]
            out = idx.copy(); out[same] = 255   # transparent: the previous frame shows through
        im = Image.fromarray(out, "P"); im.putpalette(pal.getpalette()[:160 * 3] + [0, 0, 0] * 96)
        im.info["transparency"] = 255
        q.append(im); prev_rgb, prev_idx = rgb, idx
    durations = [round(1000 / FPS)] * (len(q) - 1) + [HOLD_MS]
    OUT.mkdir(exist_ok=True)
    path = OUT / "01_hero.gif"
    q[0].save(path, save_all=True, append_images=q[1:], duration=durations, loop=0, optimize=False, disposal=1, transparency=255)
    frames[-1].save(HERE / "hero_last.png")
    print(path, len(q), "frames", round(path.stat().st_size / 1e6, 2), "MB")


if __name__ == "__main__":
    main()
