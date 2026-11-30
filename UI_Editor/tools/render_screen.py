"""Render one screen of layout.json to a 1280x720 PNG (for previews outside the editor).

Run:  uv run --no-project --with pillow python -I render_screen.py <screen_key> <out.png> [space_key]

space_key defaults to the base space (the first one). Other spaces use their own copy of a screen
when they have one, and the base screen otherwise - the same way the editor shows them.
"""
import json
import re
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

EDITOR = Path(__file__).resolve().parents[1]
FONTS = {
    "bold": EDITOR / "fonts" / "Gaegu-Bold.ttf",
    "regular": EDITOR / "fonts" / "Gaegu-Regular.ttf",
    "gothic": Path("C:/Windows/Fonts/malgun.ttf"),
    "gothicBold": Path("C:/Windows/Fonts/malgunbd.ttf"),
}
BACKGROUNDS = {"village": "assets/backgrounds/village.png", "village_dialogue": "assets/backgrounds/village_dialogue.png"}


def wrap(draw, text, font, width):
    lines = []
    for para in text.split("\n"):
        line = ""
        for word in para.split(" "):
            trial = (line + " " + word).strip()
            if draw.textlength(trial, font=font) <= width or not line:
                line = trial
            else:
                lines.append(line)
                line = word
        lines.append(line)
    return lines


def space_screens(layout: dict, space: dict) -> list:
    base = layout["spaces"][0]["screens"]
    if space is layout["spaces"][0]:
        return base
    own = {s["key"]: s for s in space["screens"]}
    base_keys = {s["key"] for s in base}
    return [own.get(s["key"], s) for s in base] + [s for s in space["screens"] if s["key"] not in base_keys]


def render(key: str, out: Path, space_key: str | None = None) -> None:
    layout = json.loads((EDITOR / "layout.json").read_text("utf-8"))
    manifest = json.loads((EDITOR / "assets" / "manifest.json").read_text("utf-8"))
    uploads_file = EDITOR / "assets" / "uploads" / "uploads.json"
    uploads = json.loads(uploads_file.read_text("utf-8")) if uploads_file.exists() else {}
    manifest.update({k: v for k, v in uploads.items() if v["kind"] == "image"})
    backgrounds = {**BACKGROUNDS, **{k: v["file"] for k, v in uploads.items() if v["kind"] == "background"}}
    space = next(s for s in layout["spaces"] if s["key"] == space_key) if space_key else layout["spaces"][0]
    screens = space_screens(layout, space)
    screen = next(s for s in screens if s["key"] == key)
    canvas = Image.new("RGBA", (1280, 720), (216, 216, 216, 255))
    background = space.get("background") if screen.get("background") == "space" else screen.get("background")
    bg = backgrounds.get(background)
    if bg:
        canvas.alpha_composite(Image.open(EDITOR / bg).convert("RGBA").resize((1280, 720)))
    if screen.get("dim"):
        canvas.alpha_composite(Image.new("RGBA", (1280, 720), (40, 28, 36, int(255 * screen["dim"]))))
    draw = ImageDraw.Draw(canvas)
    # A screen that stays visible underneath (e.g. the HUD during dialogue), minus its explore-only parts.
    under = next((s for s in screens if s["key"] == screen.get("underlay") and s is not screen), None)
    layers = [active_tab(l, under, screen.get("activeTab")) for l in (under["layers"] if under else []) if not l.get("exploreOnly")] + screen["layers"]
    for layer in layers:
        if layer.get("hidden"):
            continue
        x, y, w, h = (round(layer[k]) for k in ("x", "y", "w", "h"))
        if layer["type"] == "guide":
            draw_guide(draw, layer)
            continue
        if layer["type"] == "image":
            sprite = Image.open(EDITOR / manifest[layer["asset"]]["file"]).convert("RGBA").resize((w, h), Image.LANCZOS)
            if layer.get("flipX"):
                sprite = sprite.transpose(Image.FLIP_LEFT_RIGHT)
            if layer.get("opacity", 1) < 1:
                sprite.putalpha(sprite.getchannel("A").point(lambda a: int(a * layer["opacity"])))
            paste(canvas, sprite, x, y, layer.get("rotation", 0))
            draw = ImageDraw.Draw(canvas)
        else:
            if layer.get("rotation"):
                # Rotated text: draw it on its own sheet first, then turn the sheet around its centre.
                sheet = Image.new("RGBA", (w, h), (0, 0, 0, 0))
                draw_text(ImageDraw.Draw(sheet), layer, 0, 0, w, h)
                paste(canvas, sheet, x, y, layer["rotation"])
                draw = ImageDraw.Draw(canvas)
                continue
            draw_text(draw, layer, x, y, w, h)
    canvas.convert("RGB").save(out)
    print("saved", out)


def draw_guide(draw, layer):
    """A drag guide like the game draws it: dashed brown line, orange start dot, green end dot."""
    f = layer["points"]
    pts = [(layer["x"] + f[i] * layer["w"], layer["y"] + f[i + 1] * layer["h"]) for i in range(0, len(f) - 1, 2)]
    on, left = True, 4.0
    for (ax, ay), (bx, by) in zip(pts, pts[1:]):
        seg = ((bx - ax) ** 2 + (by - ay) ** 2) ** .5
        t = 0.0
        while t < seg:
            step = min(left, seg - t)
            if on:
                draw.line([(ax + (bx - ax) * t / seg, ay + (by - ay) * t / seg),
                           (ax + (bx - ax) * (t + step) / seg, ay + (by - ay) * (t + step) / seg)], fill="#785A3D", width=2)
            t += step
            left -= step
            if left <= 0:
                on, left = not on, (4.0 if not on else 4.6)
    for (x, y), color in ((pts[-1], "#739A61"), (pts[0], "#F5B54F")):
        draw.ellipse([x - 5.3, y - 5.3, x + 5.3, y + 5.3], fill=color)


def active_tab(layer, frame, active):
    """Same as the editor: the step's own tab is drawn as the current one on the shared frame."""
    m = re.fullmatch(r"tab(_text)?_(\d+)", layer["id"])
    if active is None or not m:
        return layer
    on = int(m.group(2)) == active
    if not m.group(1):
        return {**layer, "asset": "bake_recipe_tab_on" if on else "bake_recipe_tab_off"}
    look = next((x for x in frame["layers"] if x["id"] == ("tab_text_0" if on else "tab_text_1")), None)
    return {**layer, **{k: look[k] for k in ("size", "font", "color")}} if look else layer


def paste(canvas, sprite, x, y, rotation):
    if rotation:
        w, h = sprite.size
        sprite = sprite.rotate(-rotation, resample=Image.BICUBIC, expand=True)
        x, y = round(x + w / 2 - sprite.width / 2), round(y + h / 2 - sprite.height / 2)
    sheet = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    sheet.paste(sprite, (x, y))
    canvas.alpha_composite(sheet)


def draw_text(draw, layer, x, y, w, h):
    font = ImageFont.truetype(str(FONTS.get(layer["font"], FONTS["bold"])), int(layer["size"]))
    lines = wrap(draw, layer["text"], font, w)
    line_h = layer["size"] * 1.22
    total = line_h * len(lines)
    top = {"top": y, "bottom": y + h - total}.get(layer.get("valign"), y + (h - total) / 2)
    for i, line in enumerate(lines):
        tw = draw.textlength(line, font=font)
        lx = {"left": x, "right": x + w - tw}.get(layer["align"], x + (w - tw) / 2)
        draw.text((lx, top + i * line_h + (line_h - layer["size"]) / 2), line, font=font, fill=layer["color"])


if __name__ == "__main__":
    render(sys.argv[1], Path(sys.argv[2]), sys.argv[3] if len(sys.argv) > 3 else None)
