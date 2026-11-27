"""Draw the 덜컹상회 pet-treat bone (ivory chew, softly shaded).

An ivory bone with rounded, lit edges (light from the upper left), a slightly darker underside,
a thin warm outline, fine surface grain and a few small pores. Drawn at 4x and scaled down.

Writes assets/sprites/shop_pet_treat.png (512 x 248, same aspect as before) and copies it to
Unity's Resources/BakeUI. The previous flat cartoon version is in backups/shop_pet_treat_old.

Run:  python -I make_shop_bone.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

EDITOR = Path(__file__).resolve().parents[1]
OUT = EDITOR / "assets" / "sprites" / "shop_pet_treat.png"
BAKE_UI = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI" / "shop_pet_treat.png"

W, H, SS = 512, 248, 4                      # final size and supersampling
ANGLE = np.radians(-13)                     # leaning up to the right
CENTRE = (256, 120)
HALF_LEN, HALF_THICK = 132, 35              # shaft
LOBE_R, LOBE_SPREAD = 47, 33                # end knobs
BEVEL = 20                                  # how far in from the edge the surface is rounded (px)
OUTLINE = 3

BASE = np.array([243, 233, 212], np.float32)     # ivory
SHADE = np.array([196, 176, 142], np.float32)    # turned-away surface
SIDE = np.array([214, 196, 162], np.float32)     # underside rim
OUTLINE_C = np.array([142, 116, 86], np.float32)
PORE_C = np.array([188, 168, 134], np.float32)

ys, xs = np.mgrid[0:H * SS, 0:W * SS].astype(np.float32) / SS


def local(dx=0.0, dy=0.0):
    x, y = xs - CENTRE[0] - dx, ys - CENTRE[1] - dy
    c, s = np.cos(ANGLE), np.sin(ANGLE)
    return x * c + y * s, -x * s + y * c


LOBES = [(su * HALF_LEN, sv * LOBE_SPREAD) for su in (-1, 1) for sv in (-1, 1)]


def bone(grow=0.0, dx=0.0, dy=0.0):
    u, v = local(dx, dy)
    m = (np.abs(u) <= HALF_LEN) & (np.abs(v) <= HALF_THICK + grow)
    for lu, lv in LOBES:
        m |= (u - lu) ** 2 + (v - lv) ** 2 <= (LOBE_R + grow) ** 2
    return m


def _box(a, r, axis):
    if r < 1:
        return a
    pad = [(0, 0), (0, 0)]
    pad[axis] = (r + 1, r)
    c = np.cumsum(np.pad(a, pad, mode="edge"), axis=axis)
    hi = np.take(c, np.arange(2 * r + 1, c.shape[axis]), axis=axis)
    lo = np.take(c, np.arange(0, c.shape[axis] - 2 * r - 1), axis=axis)
    return (hi - lo) / (2 * r + 1)


def blur(a, px):
    """Gaussian-ish blur (three box passes) with a radius of px final-size pixels."""
    a = a.astype(np.float32)
    r = max(1, int(round(px * SS * 0.9)))
    for _ in range(3):
        a = _box(_box(a, r, 0), r, 1)
    return a


# depth from the edge (0 at the rim .. BEVEL inside), from stacked shrunken outlines
face = bone()
depth = np.zeros(face.shape, np.float32)
steps = np.linspace(0, BEVEL, 26)
for k in steps[1:]:
    depth += bone(-k) * (steps[1] - steps[0])
depth = blur(depth, 1.2)

# rounded profile -> surface normal -> soft light from the upper left
t = np.clip(depth / BEVEL, 0, 1)
height = np.sqrt(1 - (1 - t) ** 2) * BEVEL * 0.9
gy, gx = np.gradient(height * SS)
n = np.stack([-gx, -gy, np.ones_like(gx) * 1.0], -1)
n /= np.linalg.norm(n, axis=-1, keepdims=True)
light = np.array([-0.45, -0.6, 0.66], np.float32)
light /= np.linalg.norm(light)
diffuse = np.clip((n * light).sum(-1), 0, 1)
half = light + np.array([0, 0, 1], np.float32)
half /= np.linalg.norm(half)
spec = np.clip((n * half).sum(-1), 0, 1) ** 28

# fine grain so it reads as a real baked chew rather than flat paint
rng = np.random.default_rng(11)
grain = blur(rng.normal(0, 1, face.shape), 0.6) * 0.6 + blur(rng.normal(0, 1, face.shape), 3.0) * 2.2

shade = np.clip(0.35 + diffuse * 0.75, 0, 1.08)[..., None]
colour = SHADE + (BASE - SHADE) * shade
colour += grain[..., None] * 3.5
colour += spec[..., None] * 38

# a few small pores
u, v = local()
pores = np.zeros(face.shape, np.float32)
for _ in range(18):
    pu, pv = rng.uniform(-150, 150), rng.uniform(-40, 40)
    r = rng.uniform(1.6, 3.0)
    pores = np.maximum(pores, np.clip(1 - np.sqrt((u - pu) ** 2 + (v - pv) ** 2) / r, 0, 1))
pores = blur(pores, 0.4) * (depth > BEVEL * 0.4)
colour = colour * (1 - pores[..., None] * 0.55) + PORE_C * pores[..., None] * 0.55

# underside: the bone's thickness showing below, darker towards the bottom
THICK = 9
under = face.copy()
for k in np.linspace(0, THICK, 12):
    under |= bone(dy=k)
outline = under.copy()
for k in np.linspace(0, THICK, 12):
    outline |= bone(OUTLINE, dy=k)

img = np.zeros(face.shape + (4,), np.float32)
img[outline, :3] = OUTLINE_C
side = under & ~face
side_shade = np.clip(0.75 + blur(face.astype(np.float32), 2.5) * 0.25, 0, 1)[..., None]
img[side, :3] = (SIDE * side_shade)[side]
img[face, :3] = colour[face]
# contact shadow under the face edge on the side
edge_shadow = blur(face.astype(np.float32), 1.5)
img[side, :3] *= (1 - (edge_shadow[side] * 0.25))[:, None]
img[..., 3] = outline * 255.0

big = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8), "RGBA")
out = big.resize((W, H), Image.LANCZOS)
OUT.parent.mkdir(parents=True, exist_ok=True)
out.save(OUT, optimize=True)
out.save(BAKE_UI, optimize=True)
print("wrote", OUT, "and", BAKE_UI, out.size)
