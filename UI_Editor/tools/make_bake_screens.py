"""Adds the baking screens (every step, the finished bread and the failed bake) to the layout editor.

- Copies the step art the game draws from Unity's Resources/BakeUI into assets/bake/ and lists it
  in assets/manifest.json as "bake_<name>".
- Adds one screen per step to the village space of layout.json, placed exactly where the game draws
  it today: "굽기 · 공통 틀" (notebook, title, side tabs) and the steps on top of it as an underlay.
  Layer ids are what BreadAdventure.Bake.cs looks up, so keep them when editing.

Screens that already exist are left alone, so running this again never overwrites edits.
Close the editor tab (or reload it afterwards): the layout revision changes.

Run:  uv run --no-project --with pillow python -I make_bake_screens.py
"""
import json
import shutil
from pathlib import Path

from PIL import Image

EDITOR = Path(__file__).resolve().parents[1]
BAKE_UI = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI"
ART = EDITOR / "assets" / "bake"
MANIFEST = EDITOR / "assets" / "manifest.json"
LAYOUT = EDITOR / "layout.json"

INK = "#58351E"
# The game draws each step in the old Figma panel coordinates, scaled into the notebook page
# (see BakeContent / NotebookPage in BreadAdventure.Bake.cs). Same mapping here.
SCALE = min(495 / 748, 440 / 515)
TO_X, TO_Y = 384 + 495 / 2 - 748 * SCALE / 2, 165 + 440 / 2 - 515 * SCALE / 2

STEP_NAMES = ["재료", "반죽", "성형", "기술", "오븐", "완성"]
INGREDIENTS = ["밀가루", "물", "이스트", "버터", "딸기 크림", "소금", "설탕", "기름"]
INGREDIENT_ART = ["flour", "water", "yeast", "butter", "cream", "salt", "sugar", "oil"]
TECHNIQUES = ["부드러운 발효", "바삭한 굽기", "버터 층 접기", "달콤한 필링"]
ROLES = ["폭신한 반죽", "바삭한 별 장식", "버터 결", "딸기 필링"]


def panel(x, y, w, h):
    """Figma panel rect -> canvas rect, as the game draws it."""
    return TO_X + (x - 26) * SCALE, TO_Y + (y - 145) * SCALE, w * SCALE, h * SCALE


manifest = json.loads(MANIFEST.read_text("utf-8"))
ART.mkdir(parents=True, exist_ok=True)


def asset(name, label, rect, source=None):
    """Registers a picture (copied from BakeUI unless a source is given) and returns its manifest key."""
    key = "bake_" + name
    out = ART / f"{name}.png"
    if not out.exists():
        shutil.copy2(source or BAKE_UI / f"{name}.png", out)
    x, y, w, h = rect
    manifest[key] = {"label": "굽기 · " + label, "file": f"assets/bake/{name}.png", "source": f"BakeUI/{name}.png",
                     "x": round(x), "y": round(y), "w": round(w), "h": round(h), "textErased": False}
    return key


# The divider between the ingredient cards and the bowl is a plain line in the game.
line = ART / "line.png"
if not line.exists():
    Image.new("RGBA", (8, 64), (0xE4, 0xBC, 0x9C, 255)).save(line)


class Screen:
    def __init__(self, key, title, note, underlay="bake_frame", in_panel=True):
        self.data = {"key": key, "title": title, "background": "space", "dim": 0.35, "note": note, "layers": []}
        if underlay:
            self.data["underlay"] = underlay
        self.in_panel = in_panel

    def _rect(self, rect):
        x, y, w, h = panel(*rect) if self.in_panel else rect
        return {"x": round(x), "y": round(y), "w": round(w), "h": round(h)}

    def image(self, lid, name, key, rect):
        self.data["layers"].append({"id": lid, "type": "image", "name": name, "asset": key, **self._rect(rect),
                                    "flipX": False, "opacity": 1, "hidden": False, "locked": False})

    def text(self, lid, name, text, rect, size, bold=False, align="center", valign="middle"):
        # Panel text is drawn scaled down with the rest of the step.
        shown = size * SCALE if self.in_panel else size
        self.data["layers"].append({"id": lid, "type": "text", "name": name, "text": text, **self._rect(rect),
                                    "size": round(shown), "font": "bold" if bold else "regular", "color": INK,
                                    "align": align, "valign": valign, "opacity": 1, "hidden": False, "locked": False})

    # Pieces several steps share.
    def header(self, heading, counter=None, chances=True):
        self.text("heading", "단계 제목", heading, (46, 149, 520, 40), 32, True, "left", "top")
        if chances:
            self.text("chances", "남은 기회", "남은 기회 2", (585, 156, 164, 25), 20, False, "right", "top")
        if counter is not None:
            self.text("counter", "진행 횟수", counter, (226, 189, 346, 28), 25)

    def hint(self, text, above_button=True):
        rect = (54, 544, 689, 56) if above_button else (33, 602, 736, 56)
        self.text("hint", "안내 · 실패 문구", text, rect, 25, True, "center", "top")

    def button(self, caption, rect=(31, 602, 738, 50), size=27, lid="button"):
        self.image(lid, "버튼", asset("btn", "버튼", panel(*rect)), rect)
        x, y, w, h = rect
        self.text(lid + "_text", "버튼 글자", caption, (x, y + 2, w, h - 2), size, True)


screens = []

# Shared frame: drawn straight on the canvas, not scaled.
frame = Screen("bake_frame", "굽기 · 공통 틀", "모든 굽기 단계 밑에 깔리는 노트·제목·단계 탭이에요. 닫기(X)는 노트 오른쪽 위를 따라가요.",
               underlay=None, in_panel=False)
frame.image("notebook", "레시피 노트", asset("recipe_notebook", "레시피 노트", (310, 36, 709, 647),
                                         EDITOR / "assets" / "sprites" / "recipe_notebook.png"), (310, 36, 709, 647))
frame.text("title", "제목", "식빵을 만들자!", (398, 106, 430, 52), 35, True, "left")
for i, step in enumerate(STEP_NAMES):
    tab = (893, 120 + i * 70, 126, 71)
    on = i == 0
    art = "recipe_tab_on" if on else "recipe_tab_off"
    frame.image(f"tab_{i}", f"탭 {step}", asset(art, "탭 (지금)" if on else "탭", tab, EDITOR / "assets" / "sprites" / f"{art}.png"), tab)
    frame.text(f"tab_text_{i}", f"탭 글자 {step}", step, (tab[0] + 8, tab[1] + 3, 104, 64), 30 if on else 25, on)
screens.append(frame)


def ingredient_screen(key, title, note, variant):
    s = Screen(key, title, note)
    s.text("section_left", "재료 고르기 제목", "재료 고르기", (34, 151, 310, 40), 32, True, "left")
    s.text("section_right", "담은 재료 제목", "담은 재료", (385, 151, 369, 40), 32, True, "left")
    s.image("divider", "구분선", asset("line", "구분선", panel(360, 154, 2, 500), line), (360, 154, 2, 500))
    for i, name in enumerate(INGREDIENTS):
        x, y = 34 + i % 2 * 164, 202 + i // 2 * 109
        s.image(f"card_{i}", f"재료 칸 {name}", asset("card_normal", "재료 칸", panel(x - 2, y - 2, 157, 105)), (x - 2, y - 2, 157, 105))
        s.image(f"icon_{i}", f"재료 그림 {name}", asset("icon_" + INGREDIENT_ART[i], "재료 " + name, panel(x + 32, y + 7, 90, 63)), (x + 32, y + 7, 90, 63))
        s.text(f"label_{i}", f"재료 이름 {name}", name, (x, y + 71, 153, 25), 20, False, "center", "top")
    if variant == "plain":
        s.image("bowl", "그릇", asset("bowl_base", "그릇", panel(394, 191, 355, 355)), (394, 191, 355, 355))
    else:
        s.image("bowl", "그릇", asset("bowl_base", "그릇", panel(479, 240, 196, 196)), (479, 240, 196, 196))
        s.text("recipe_hint", "의뢰 힌트", "(의뢰 힌트가 들어가요)", (385, 190, 385, 50), 18, False, "left", "top")
    if variant == "techniques":
        s.text("tech_title", "기술 안내", "도감 기술 · 힌트에 맞는 기술을 골라요", (385, 442, 385, 24), 18, False, "left", "top")
        for i, name in enumerate(TECHNIQUES):
            rect = (412 + i % 2 * 170, 474 + i // 2 * 38, 160, 30)
            s.image(f"chip_{i}", f"기술 칸 {name}", asset("tab_todo", "기술 칸", panel(*rect)), rect)
            s.text(f"chip_text_{i}", f"기술 이름 {name}", name, rect, 18)
    if variant == "roles":
        s.text("tech_title", "기술 안내", "제조법을 눌러 역할에 맞는 기술을 지정하세요.", (385, 440, 385, 24), 18, False, "left", "top")
        for i in range(len(ROLES)):
            y = 466 + i * 24
            s.text(f"role_{i}", f"역할 {i + 1}", ROLES[(i + 2) % len(ROLES)], (385, y, 120, 22), 18, False, "left", "top")
            s.image(f"chip_{i}", f"역할 기술 칸 {i + 1}", asset("tab_todo", "기술 칸", panel(505, y, 265, 22)), (505, y, 265, 22))
            s.text(f"chip_text_{i}", f"역할 기술 {i + 1}", "기술 고르기", (505, y, 265, 22), 18)
    s.button("반죽 시작", (382, 572, 387, 66), 40)
    s.text("feedback", "안내 · 실패 문구", "반죽 타이밍을 놓쳤어요. 두 번 실패했어요. 재료 선택부터 다시 시작해요.", (382, 640, 387, 26), 18)
    return s


screens.append(ingredient_screen("bake_ingredients", "굽기 1 · 재료 고르기", "기술을 고르지 않는 레시피(식빵·바게트 등). 실패 문구는 두 번 실패해서 처음으로 돌아왔을 때 떠요.", "plain"))
screens.append(ingredient_screen("bake_ingredients_tech", "굽기 1 · 재료 고르기 (기술)", "기술도 고르는 레시피. 재료 칸은 '재료 고르기'와 따로 움직여요.", "techniques"))
screens.append(ingredient_screen("bake_ingredients_star", "굽기 1 · 재료 고르기 (별꽃빵)", "별꽃빵은 역할마다 기술을 지정해요.", "roles"))

s = Screen("bake_knead", "굽기 2 · 반죽", "초록 구간과 바늘은 막대를 따라 움직여요. 반죽 그림은 식빵 기준이고 다른 빵도 같이 따라가요.")
s.header("반죽하기", "성공 0 / 3")
s.image("track", "타이밍 막대", asset("knead_track", "반죽 막대", panel(77, 227, 644, 21)), (77, 227, 644, 21))
s.image("zone", "초록 구간 (높이만 적용)", asset("knead_zone", "초록 구간", panel(270, 224, 129, 28)), (270, 224, 129, 28))
s.image("needle", "바늘 (높이·폭만 적용)", asset("knead_needle", "바늘", panel(395, 219, 8, 40)), (395, 219, 8, 40))
s.image("bowl", "반죽 그릇", asset("knead_bowl", "반죽 그릇", panel(267, 274, 263, 263)), (267, 274, 263, 263))
s.image("dough", "반죽", asset("knead_dough_0", "반죽", panel(297, 319, 205, 173)), (297, 319, 205, 173))
s.hint("바늘이 초록 구간에 들어오면 Space를 눌러요.")
s.button("반죽하기 [Space]")
screens.append(s)

s = Screen("bake_shape", "굽기 3 · 성형", "식빵 틀 기준이에요. 틀을 옮기거나 키우면 따라 그리는 길도 같이 바뀌어요(다른 빵도 같은 비율).")
s.header("식빵 틀에 담기", "성형 0%")
s.image("art", "성형 그림", asset("shape_0", "성형 틀", panel(113, 238, 562, 340)), (113, 238, 562, 340))
s.hint("반죽을 잡고 틀을 따라 한 바퀴 돌아요.", False)
screens.append(s)

s = Screen("bake_ferment", "굽기 4 · 기술 발효", "덮개 그림은 표시선에 딱 맞게 부푼 크기예요. 표시선도 그림을 따라가요.")
s.header("부드러운 발효", chances=False)
s.image("art", "발효 덮개", asset("proof", "발효 덮개", panel(223, 211, 353, 310)), (223, 211, 353, 310))
s.hint("반죽이 표시선까지 부풀면 덮개를 열어요.")
s.button("덮개 열기 [Space]")
screens.append(s)

s = Screen("bake_butter", "굽기 4 · 기술 버터 접기", "끌어 접는 선은 그림을 따라가요.")
s.header("버터 층 접기", chances=False)
s.image("art", "버터 접기 그림", asset("tech_3", "버터 접기", panel(207, 241, 384, 280)), (207, 241, 384, 280))
s.hint("왼쪽 반죽을 잡고 버터 위 가운데까지 밀어 접어요.", False)
screens.append(s)

s = Screen("bake_filling", "굽기 4 · 기술 필링", "크림을 채우는 선은 그림을 따라가요.")
s.header("달콤한 필링", chances=False)
s.image("art", "필링 그림", asset("tech_5", "필링", panel(212, 222, 383, 310)), (212, 222, 383, 310))
s.hint("짤주머니를 누른 채 왼쪽에서 오른쪽으로 크림을 채워요.", False)
screens.append(s)

s = Screen("bake_crisp", "굽기 4 · 기술 바삭하게", "둥근 빵 기준이에요(바게트·별도 같은 비율로 따라가요). 분무기는 처음 놓이는 자리예요.")
s.header("바삭한 굽기", chances=False)
s.image("art", "빵 그림", asset("tech_2", "바삭 굽기 빵", panel(276, 276, 294, 265)), (276, 276, 294, 265))
s.image("sprayer", "분무기", asset("sprayer", "분무기", panel(148, 281, 190, 121)), (148, 281, 190, 121))
s.hint("분무기를 누른 채 빵 위를 왼쪽에서 오른쪽으로 천천히 훑어요.", False)
screens.append(s)

s = Screen("bake_oven", "굽기 5 · 오븐", "다이얼 바늘과 초록 구간은 다이얼 그림을 따라가요.")
s.header("오븐 타이밍", "성공 0 / 3")
s.image("oven", "오븐", asset("oven_body", "오븐", panel(176, 262, 452, 253)), (176, 262, 452, 253))
s.image("dial", "다이얼", asset("dial_face", "다이얼", panel(263, 241, 274, 274)), (263, 241, 274, 274))
s.image("needle", "다이얼 바늘 (다이얼을 따라가요)", asset("dial_needle", "다이얼 바늘", panel(263, 241, 274, 274)), (263, 241, 274, 274))
s.hint("바늘이 초록 구간에 들어오면 Space를 눌러요.")
s.button("오븐 확인 [Space]")
screens.append(s)

s = Screen("bake_result", "굽기 6 · 완성", "식빵 기준이에요. 다른 빵 그림도 같은 비율로 따라가요. 설명·버튼 글자는 상황마다 바뀌어요.")
s.header("레시피 획득 성공", chances=False)
s.image("art", "완성 빵", asset("result_0", "완성 빵", panel(211, 228, 376, 289)), (211, 228, 376, 289))
s.hint("갓 구운 빵을 의뢰인에게 전해요.")
s.button("탐험으로 돌아가기")
screens.append(s)

s = Screen("bake_result_fail", "굽기 6 · 실패작", "엉뚱한 재료로 구웠을 때. 반죽 그림은 게임에서 그을린 색으로 칠해져요.")
s.header("돌멩이 번", chances=False)
s.image("art", "실패작", asset("knead_dough_0", "반죽", panel(297, 300, 205, 173)), (297, 300, 205, 173))
s.hint("퐁! 엉뚱한 빵이 나왔어요. 실패작은 도감에 기록했어요. 의뢰 힌트와 재료를 다시 확인해요.")
s.button("다시 만들기")
screens.append(s)

MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), "utf-8")

layout = json.loads(LAYOUT.read_text("utf-8"))
village = layout["spaces"][0]
existing = {sc["key"] for sc in village["screens"]}
added = [sc.data for sc in screens if sc.data["key"] not in existing]
if added:
    # Right after the old notebook screen, so the baking screens sit together in the list.
    keys = [sc["key"] for sc in village["screens"]]
    at = keys.index("recipe") + 1 if "recipe" in keys else len(keys)
    village["screens"][at:at] = added
    layout["rev"] = layout.get("rev", 0) + 1
    LAYOUT.write_text(json.dumps(layout, ensure_ascii=False, indent=2), "utf-8")
print("added", [sc["key"] for sc in added], "skipped", sorted(existing & {sc.data["key"] for sc in screens}))
