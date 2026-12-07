"""Adds the 판매대 (bread stall) screen and the 손님 말풍선 (customer speech bubble) screen to the layout editor.

- Lists the close (X) button the game draws (Resources/BakeUI/btn_close.png) in assets/manifest.json
  as "bake_btn_close", copied into assets/bake/.
- Adds the screen "판매대" (key "stall") to the village space of layout.json, placed exactly where the game
  draws it today. Layer ids are what BreadAdventure.Stall.cs looks up, so keep them when editing:
  panel, title, row_icon_0-3 / row_name_0-3 / row_note_0-3 (a bag row is clicked around those three),
  empty_note (hidden in the editor only), row_up / row_down (scroll the bag when it holds more than four kinds), count, slot_0-3 / slot_icon_0-3 / slot_name_0-3, status, open, close.
  The game writes its own words into the text layers; the editor's words are only samples.

- Adds "손님 말풍선" (key "stall_bubble"): the bubble over a customer at the counter. Everything is placed relative
  to the "head" marker (the top of the customer's head on screen; the game never draws it): bubble, question ("?",
  shown first) and text (the order, then the reply).

A screen that already exists is left alone, so running this again never overwrites edits.
Close the editor tab (or reload it afterwards): the layout revision changes.

Run:  python -I make_stall_screen.py
"""
import json
import shutil
from pathlib import Path

EDITOR = Path(__file__).resolve().parents[1]
BAKE_UI = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI"
MANIFEST = EDITOR / "assets" / "manifest.json"
LAYOUT = EDITOR / "layout.json"

INK, HOVER, CREAM = "#3B2A2F", "#A0522D", "#FFF2DA"
# The game draws the wooden board (board_panel, 751x661) at this scale, top-left at (299, 60).
SCALE = .908


def board(x, y, w, h):
    return 299 + x * SCALE, 60 + y * SCALE, w * SCALE, h * SCALE


manifest = json.loads(MANIFEST.read_text("utf-8"))
if "bake_btn_close" not in manifest:
    out = EDITOR / "assets" / "bake" / "btn_close.png"
    out.parent.mkdir(parents=True, exist_ok=True)
    if not out.exists():
        shutil.copy2(BAKE_UI / "btn_close.png", out)
    manifest["bake_btn_close"] = {"label": "굽기 · 닫기 버튼 (X)", "file": "assets/bake/btn_close.png", "source": "BakeUI/btn_close.png",
                                  "x": 0, "y": 0, "w": 38, "h": 38, "textErased": False}
    MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), "utf-8")

layers = []


def image(id, name, asset, rect, opacity=1):
    x, y, w, h = rect
    layers.append({"id": id, "type": "image", "name": name, "asset": asset, "x": round(x, 1), "y": round(y, 1),
                   "w": round(w, 1), "h": round(h, 1), "flipX": False, "opacity": opacity, "hidden": False, "locked": False})


def text(id, name, words, rect, size, font="bold", color=INK, align="center"):
    x, y, w, h = rect
    layers.append({"id": id, "type": "text", "name": name, "text": words, "x": round(x, 1), "y": round(y, 1),
                   "w": round(w, 1), "h": round(h, 1), "size": size, "font": font, "color": color, "align": align,
                   "valign": "middle", "opacity": 1, "hidden": False, "locked": False})


image("panel", "판매대 게시판", "board", (299, 60, 751 * SCALE, 661 * SCALE))
text("title", "제목 (가게 이름 + 판매대)", "내 빵집 판매대", board(262, 118, 226, 54), 30)
samples = [("bread_white", "식빵 ×2", "3코인 · 눌러서 진열"), ("bread_baguette", "바게트 ×1", "4코인 · 눌러서 진열"),
           ("bread_campagne", "깜빠뉴 ×1", "5코인 · 눌러서 진열"), ("bread_croissant", "크루아상 ×2", "5코인 · 눌러서 진열")]
for i, top in enumerate((232, 301, 369, 437)):
    px, py, pw, ph = board(107, top, 248, 64)
    art, words, note = samples[i]
    image(f"row_icon_{i}", f"가방 {i + 1} · 빵 그림", art, (px + 10, py + 8, 42, ph - 16))
    text(f"row_name_{i}", f"가방 {i + 1} · 빵 이름", words, (px + 58, py + 4, pw - 66, ph * .55), 22, align="left")
    text(f"row_note_{i}", f"가방 {i + 1} · 가격 안내", note, (px + 58, py + ph * .5, pw - 66, ph * .45), 16, "regular", align="left")
text("empty_note", "가방이 비었을 때", "연습테이블에서 빵을 구워 와요.", board(115, 236, 232, 56), 18, "regular")
layers[-1]["hidden"] = True  # hidden here only (it sits over row 1); the game shows it whenever the bag is empty
text("row_up", "가방 위로 (빵 종류가 5개 이상일 때)", "▲", board(48, 262, 40, 40), 26, color=CREAM)
text("row_down", "가방 아래로 (빵 종류가 5개 이상일 때)", "▼", board(48, 420, 40, 40), 26, color=CREAM)
text("count", "진열대 개수", "진열대 1/4", board(432, 246, 168, 36), 20)
slot_samples = [("bread_croissant", "크루아상"), ("bread_white", "식빵"), ("bread_star", "별꽃빵"), ("bread_baguette", "바게트")]
for i in range(4):
    sx, sy, sw, sh = board(390 + i % 2 * 130, 296 + i // 2 * 102, 120, 94)
    art, words = slot_samples[i]
    image(f"slot_{i}", f"진열 {i + 1} · 칸", "book_cream_panel", (sx, sy, sw, sh), .5)
    image(f"slot_icon_{i}", f"진열 {i + 1} · 빵 그림", art, (sx + 18, sy + 4, sw - 36, sh * .62))
    text(f"slot_name_{i}", f"진열 {i + 1} · 빵 이름", words, (sx + 4, sy + sh * .66, sw - 8, sh * .32), 17)
text("status", "아래 안내", "손님이 먹고 싶은 빵이 있으면 팁과 호감도를 받아요.", board(104, 514, 418, 36), 17, color=CREAM)
text("open", "영업 시작 버튼", "영업 시작", board(533, 512, 134, 38), 20)
image("close", "닫기 (X)", "bake_btn_close", board(676, 196, 48, 48))

layout = json.loads(LAYOUT.read_text("utf-8"))
village = next(s for s in layout["spaces"] if s["key"] == "village")
existing = next((s for s in village["screens"] if s.get("key") == "stall"), None)
if existing:
    # Keep the user's edits; only add layers introduced since the screen was made.
    have = {l["id"] for l in existing["layers"]}
    added = [l for l in layers if l["id"] not in have]
    if added:
        existing["layers"].extend(added)
        layout["rev"] = layout.get("rev", 0) + 1
        LAYOUT.write_text(json.dumps(layout, ensure_ascii=False, indent=2), "utf-8")
        print("판매대: added", [l["id"] for l in added], "rev", layout["rev"])
    else:
        print("판매대 screen already there; left as it is")
else:
    screen = {"key": "stall", "title": "판매대", "background": "space", "dim": 0.35,
              "note": "집 앞 판매대(E). 왼쪽은 가방 속 빵, 오른쪽은 진열대 4칸. 글자는 게임이 채우고, 위치·크기·글꼴·색은 여기서 정해요. "
                      "'가방이 비었을 때' 안내는 1번 줄과 겹쳐서 여기서만 숨겨 뒀어요(게임에서는 가방이 비면 나와요). 켜서 옮기면 돼요.",
              "layers": layers}
    shops = [i for i, s in enumerate(village["screens"]) if s.get("key") == "shop"]
    village["screens"].insert(shops[0] + 1 if shops else len(village["screens"]), screen)
    layout["rev"] = layout.get("rev", 0) + 1
    LAYOUT.write_text(json.dumps(layout, ensure_ascii=False, indent=2), "utf-8")
    print(f"added 판매대 screen ({len(layers)} layers), rev {layout['rev']}")

layout = json.loads(LAYOUT.read_text("utf-8"))
village = next(s for s in layout["spaces"] if s["key"] == "village")
if any(s.get("key") == "stall_bubble" for s in village["screens"]):
    print("손님 말풍선 screen already there; left as it is")
else:
    layers = []
    hx, hy = 640, 330
    bw, bh = 210, 147
    bx, by = hx - bw * .76, hy - bh
    text("head", "▼ 손님 머리 (기준점 · 게임에선 안 보임)", "▼ 손님 머리", (hx - 60, hy, 120, 26), 16, "regular", "#C0392B")
    image("bubble", "말풍선", "speech_bubble", (bx, by, bw, bh))
    text("question", "? (먼저 뜸)", "?", (bx, by + 8, bw, bh * .7), 60, color="#EF8C1F")
    layers[-1]["hidden"] = True  # shares the bubble with the words; unhide to move it
    text("text", "대사 (주문 → 대답)", "깜빠뉴는 없네… 그럼 식빵 주세요!", (bx + 20, by + 14, bw - 40, bh * .66), 22)
    screen = {"key": "stall_bubble", "title": "손님 말풍선", "background": "space", "dim": 0,
              "note": "판매대 손님 머리 위 말풍선. '▼ 손님 머리'가 손님 머리 꼭대기 위치이고, 말풍선·글자는 그 기준점에서 떨어진 만큼 따라가요. "
                      "'?'가 먼저 뜨고 이어서 주문, 산 뒤에는 대답이 나와요. '?' 레이어는 대사와 겹쳐서 숨겨 뒀어요(게임에서는 나와요).",
              "layers": layers}
    stalls = [i for i, s in enumerate(village["screens"]) if s.get("key") == "stall"]
    village["screens"].insert(stalls[0] + 1 if stalls else len(village["screens"]), screen)
    layout["rev"] = layout.get("rev", 0) + 1
    LAYOUT.write_text(json.dumps(layout, ensure_ascii=False, indent=2), "utf-8")
    print(f"added 손님 말풍선 screen, rev {layout['rev']}")
