"""Small looping GIFs for itch (images over ~3 MB are rejected there)."""
import numpy as np
from PIL import Image


def write_gif(frames, path, durations, colors=200, palette_from=None):
    """frames: RGB images of one size. One shared palette (from palette_from, default first/middle/last
    frames) so colours don't flicker. Pixels that didn't change since the previous frame are written
    transparent, so the previous frame shows through and only the moving parts take space."""
    pick = palette_from or [frames[0], frames[len(frames) // 2], frames[-1]]
    w, h = frames[0].size
    sample = Image.new("RGB", (w, h * len(pick)))
    for k, f in enumerate(pick):
        sample.paste(f, (0, k * h))
    pal = sample.quantize(colors=colors, method=Image.Quantize.MEDIANCUT)
    palette = pal.getpalette()[:colors * 3] + [0, 0, 0] * (256 - colors)
    out_frames, prev_rgb, prev_idx = [], None, None
    for f in frames:
        rgb = np.asarray(f.convert("RGB"))
        idx = np.asarray(f.convert("RGB").quantize(palette=pal, dither=Image.Dither.FLOYDSTEINBERG)).copy()
        out = idx.copy()
        if prev_rgb is not None:
            same = np.abs(rgb.astype(int) - prev_rgb.astype(int)).max(-1) <= 3
            idx[same] = prev_idx[same]   # dither noise would otherwise change every frame
            out = idx.copy()
            out[same] = 255
        im = Image.fromarray(out, "P")
        im.putpalette(palette)
        im.info["transparency"] = 255
        out_frames.append(im)
        prev_rgb, prev_idx = rgb, idx
    out_frames[0].save(path, save_all=True, append_images=out_frames[1:], duration=durations, loop=0,
                       optimize=False, disposal=1, transparency=255)
    return path.stat().st_size
