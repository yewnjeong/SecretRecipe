"""Pad the Unity BakeUI PNGs to sizes that are multiples of 4, so Windows builds can store them as BC7.

BC7 works on 4x4 blocks; Unity leaves any texture whose width or height isn't a multiple of 4 uncompressed
(RGBA32, four times the memory and build size). This repeats the last column/row 1-3 times. The UI draws
each picture stretched into its own rect, so the extra pixels move nothing visibly and, being copies of the
edge, leave no seam. Only files that need it are rewritten; run it again after re-exporting art.

usage: python pad_bakeui_to_4.py [--backup DIR] [--dry-run]
"""
import argparse
import os
import shutil
import struct

from PIL import Image, PngImagePlugin

ROOT = os.path.join(os.path.dirname(__file__), "..", "..",
                    "Unity6.6_BreadRecipe", "Assets", "BreadPrototype", "Resources", "BakeUI")


def padded(im):
    w, h = im.size
    w4, h4 = (w + 3) // 4 * 4, (h + 3) // 4 * 4
    out = Image.new(im.mode, (w4, h4))
    if im.mode == "P":
        out.putpalette(im.getpalette())
        if "transparency" in im.info:
            out.info["transparency"] = im.info["transparency"]
    out.paste(im, (0, 0))
    if w4 > w:
        out.paste(im.crop((w - 1, 0, w, h)).resize((w4 - w, h), Image.NEAREST), (w, 0))
    if h4 > h:
        out.paste(out.crop((0, h - 1, w4, h)).resize((w4, h4 - h), Image.NEAREST), (0, h))
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--backup", help="copy each original here (same relative path) before rewriting it")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()
    root = os.path.abspath(ROOT)
    changed = 0
    for folder, _, files in os.walk(root):
        for name in files:
            if not name.lower().endswith(".png"):
                continue
            path = os.path.join(folder, name)
            with Image.open(path) as im:
                im.load()
                w, h = im.size
                if w % 4 == 0 and h % 4 == 0:
                    continue
                rel = os.path.relpath(path, root)
                print(f"{rel}: {w}x{h} -> {(w + 3) // 4 * 4}x{(h + 3) // 4 * 4}")
                changed += 1
                if args.dry_run:
                    continue
                if args.backup:
                    dst = os.path.join(args.backup, rel)
                    os.makedirs(os.path.dirname(dst), exist_ok=True)
                    shutil.copy2(path, dst)
                keep = {k: im.info[k] for k in ("icc_profile", "dpi") if k in im.info}
                # Unity reads the gAMA chunk (ignorePngGamma is off), so the colour chunks are carried over.
                info = PngImagePlugin.PngInfo()
                if "srgb" in im.info:
                    info.add(b"sRGB", bytes([im.info["srgb"]]))
                if "gamma" in im.info:
                    info.add(b"gAMA", struct.pack(">I", round(im.info["gamma"] * 100000)))
                padded(im).save(path, pnginfo=info, **keep)
    print(f"{changed} file(s) {'would be ' if args.dry_run else ''}padded")


if __name__ == "__main__":
    main()
