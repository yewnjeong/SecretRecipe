"""Paint the old UI out of the gameplay screenshots used as editor backgrounds.

Run:  uv run --no-project --with opencv-python-headless --with numpy python -I clean_backgrounds.py
"""
from pathlib import Path

import cv2
import numpy as np

BG = Path(__file__).resolve().parents[1] / "assets" / "backgrounds"

# Old HUD boxes in 1280x720 coordinates.
HUD = [
    (18, 16, 392, 134),      # quest card
    (1066, 20, 1260, 70),    # bag button
    (978, 80, 1262, 156),    # coins panel
    (16, 660, 676, 704),     # key help line
    (844, 646, 1262, 702),   # camera help panel
    (876, 314, 1020, 356),   # "대굴과 이야기" label
    (1116, 258, 1212, 300),  # "그음화덕" label
]
DIALOGUE = HUD + [(270, 458, 1012, 648)]

for name, boxes in (("village.png", HUD), ("village_dialogue.png", DIALOGUE)):
    path = BG / name
    img = cv2.imdecode(np.fromfile(str(path), np.uint8), cv2.IMREAD_COLOR)
    mask = np.zeros(img.shape[:2], np.uint8)
    for x0, y0, x1, y1 in boxes:
        mask[y0:y1, x0:x1] = 255
    out = cv2.inpaint(img, mask, 9, cv2.INPAINT_TELEA)
    cv2.imencode(".png", out)[1].tofile(str(path))
    print("cleaned", name)
