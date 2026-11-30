"""Notebook screens for the layout editor: the web editor's book pictures (book.png, recipe_book.png,
album.png, with their painted tabs and photo frames) and, on their pages, the layout of the Figma file
"게임 UI", page "책(TAB)". Each Figma page is mapped onto the picture's page: scaled by PAGE_SCALE around
the page centre (the pictures' pages are a little smaller than Figma's).

- book         "책 · 레시피 도감"   Figma "레시피 도감 · 별꽃빵 상세 예시" (the list, the detail with all slots)
- book_failed  "책 · 실패작 컬렉션"
- bag          "책 · 가방"
- album        "책 · 앨범"           photos go into album.png's painted frames
- album_empty  "책 · 앨범 (빈 상태)"

Layer ids are what BreadAdventure.Book.cs reads. Repeated things (cards, ingredient slots, items...)
have one layer per slot; the game falls back to the first slot's offsets for slots that are missing.
Replaces the old bag/book/album screens (their pictures are kept as the screens' base).

Run:  uv run --no-project --with pillow python -I make_book_screens.py
"""
import json
import shutil
from pathlib import Path

EDITOR = Path(__file__).resolve().parents[1]
LAYOUT = EDITOR / "layout.json"
MANIFEST = EDITOR / "assets" / "manifest.json"
BAKE_UI = EDITOR.parent / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "BakeUI"
INK, INK2 = "#59392B", "#58351E"

LEFT, RIGHT = (280, 120), (640, 120)          # Figma page origins on the 1280x720 canvas
FIGMA_CENTRES = ((460, 366), (820, 366))
# The web book pictures, drawn 580 px tall at (256, 70); centres of their left and right pages.
ART = {"book": ("book", 767), "recipe": ("recipe_book", 978), "album": ("album", 767)}
PAGE_CENTRES = {"book": ((480, 355), (821, 355)), "recipe": ((486, 355), (829, 355)), "album": ((480, 355), (821, 355))}
PAGE_SCALE = 0.9
TABS = [(340, 73, 105, 44), (448, 73, 105, 44), (557, 73, 104, 44)]   # the painted tabs
CLOSE = (990, 80, 42, 41)
PHOTO_WINDOWS = [(375, 196, 231, 135), (375, 393, 231, 135), (706, 196, 231, 135), (706, 393, 231, 135)]
BREADS = ["식빵", "바게트", "깜빠뉴", "크루아상", "버터 결 식빵", "케이크", "딸기 크림 크루아상", "별꽃빵"]
SPRITES = ["bread_white", "bread_baguette", "bread_campagne", "bread_croissant",
           "bread_butter_white", "bread_cake", "bread_strawberry_croissant", "bread_star"]
CARDS = [(23, 24), (181, 24), (23, 124), (181, 124), (23, 224), (181, 224), (23, 324), (181, 324)]

kind = "book"  # which picture the current screen is built on


def page_map(x, y, w, h):
    """A Figma rect -> the same rect on the picture's page (left or right page by its centre)."""
    side = 0 if x + w / 2 < 640 else 1
    (fx, fy), (px, py) = FIGMA_CENTRES[side], PAGE_CENTRES[kind][side]
    return px + (x - fx) * PAGE_SCALE, py + (y - fy) * PAGE_SCALE, w * PAGE_SCALE, h * PAGE_SCALE


def img(i, name, asset, x, y, w, h, raw=False):
    if not raw:
        x, y, w, h = page_map(x, y, w, h)
    return {"id": i, "type": "image", "name": name, "asset": asset, "x": round(x, 2), "y": round(y, 2),
            "w": round(w, 2), "h": round(h, 2), "flipX": False, "opacity": 1, "hidden": False, "locked": False}


def txt(i, name, text, x, y, w, h, size, color=INK2, align="center", valign="top", raw=False):
    if not raw:
        x, y, w, h = page_map(x, y, w, h)
        size = round(size * PAGE_SCALE, 1)
    return {"id": i, "type": "text", "name": name, "text": text, "x": round(x, 2), "y": round(y, 2), "w": round(w, 2), "h": round(h, 2),
            "size": size, "font": "bold", "color": color, "align": align, "valign": valign, "opacity": 1, "hidden": False, "locked": False}


def at(origin, x, y):
    return origin[0] + x, origin[1] + y


def screen(key, title, layers, note, tab):
    """The web book picture, its three tab words and the close button, under the page layers."""
    art, width = ART[kind]
    base = [img("base", "책 그림", art, 256, 70, width, 580, raw=True)]
    for n, (name, rect) in enumerate(zip(("가방", "레시피 도감", "앨범"), TABS)):
        base.append(txt(f"tab_text_{n}", f"탭 글자 {name}", name, *rect, 20, INK, valign="middle", raw=True))
    base.append(img("close", "닫기", "up_e31f1c3575", *CLOSE, raw=True))
    return {"key": key, "title": title, "background": "space", "dim": 0.24, "note": note, "activeTab": tab, "layers": base + layers}


def book_screen():
    global kind
    kind = "recipe"
    L = []
    silhouettes = {3: ("book_silhouette_0", 23, 15, 102, 61), 4: ("book_silhouette_1", 27, 23, 94, 51),
                   5: ("book_silhouette_2", 18.6, 15, 106.4, 61), 6: ("book_silhouette_3", 23, 15, 102, 61)}
    arts = {0: (34, 9, 79, 57), 1: (34, 8, 80, 58), 2: (35, 9, 77, 57), 7: (37.8, 4, 76.4, 61)}
    for i, (cx, cy) in enumerate(CARDS):
        x, y = at(LEFT, cx, cy)
        L.append(img(f"card_{i}", f"카드 {i + 1}", "book_card_selected" if i == 7 else "book_card_locked" if i in silhouettes else "book_card_normal", x, y, 148, 92))
        if i in arts:
            ax, ay, aw, ah = arts[i]
            L.append(img(f"art_{i}", f"빵 그림 {i + 1}", SPRITES[i], x + ax, y + ay, aw, ah))
            L.append(txt(f"name_{i}", f"빵 이름 {i + 1}", BREADS[i], x, y + 66, 148, 23, 18, INK))
        else:
            a, sx, sy, sw, sh = silhouettes[i]
            L.append(img(f"silhouette_{i}", f"실루엣 {i + 1}", a, x + sx, y + sy, sw, sh))
            L.append(txt(f"unknown_{i}", f"물음표 {i + 1}", "?", x + 27, y + 28, 94, 36, 29, "#FFF0D7"))
            L.append(img(f"lock_{i}", f"자물쇠 {i + 1}", "book_lock", x + 123, y + 11, 15, 17))
    L.append(txt("count", "발견 수", "발견 4 / 8", *at(LEFT, 0, 422), 360, 31, 25, INK))
    L.append(img("ribbon", "천 리본", "book_ribbon", *at(LEFT, 78, 460), 194.4, 51.6))
    L.append(txt("ribbon_text", "리본 글자", "실패작 컬렉션", *at(LEFT, 78, 471), 192, 25, 20, INK))
    L.append(txt("title", "빵 이름", "별꽃빵", *at(RIGHT, 0, 20), 360, 49, 39))
    L.append(img("title_line", "제목 밑줄", "book_line_title", *at(RIGHT, 126, 69), 108, 1.5))
    L.append(img("art", "빵 그림", SPRITES[7], *at(RIGHT, 89, 87), 177, 139))
    D = at(RIGHT, 27, 243)
    L.append(txt("detail_area", "상세 스크롤 영역 (이 안에서 스크롤돼요)", "", *D, 302, 220, 12))
    L.append(txt("ingredient_head", "재료 제목", "재료", *at(D, 0, 0), 270, 28, 22, align="left"))
    L.append(img("ingredient_line", "재료 구분선", "book_line_detail", *at(D, 0, 29), 276, 1))
    icons = ["flour", "water", "yeast", "butter", "cream", "salt"]
    names = ["밀가루", "물", "이스트", "버터", "딸기 크림", "소금"]
    for k in range(6):
        lx, ly = k % 3 * 94, 78 + k // 3 * 62
        L.append(img(f"ingredient_icon_{k}", f"재료 그림 {k + 1}", f"bake_icon_{icons[k]}", *at(D, lx + 21, ly - 39), 48, 39))
        L.append(txt(f"ingredient_name_{k}", f"재료 이름 {k + 1}", names[k], *at(D, lx, ly), 90, 21, 17))
    L.append(txt("technique_head", "기술 제목", "기술", *at(D, 0, 168), 270, 28, 22, align="left"))
    L.append(img("technique_line", "기술 구분선", "book_line_detail", *at(D, 0, 197), 276, 1))
    for k, name in enumerate(["부드러운 발효", "버터 층 접기", "달콤한 필링", "바삭한 굽기"]):
        L.append(img(f"technique_{k}", f"기술 칸 {k + 1}", "book_chip", *at(D, 0, 206 + 42 * k), 277, 34))
        L.append(txt(f"technique_text_{k}", f"기술 이름 {k + 1}", name, *at(D, 11, 211 + 42 * k), 247, 23, 18, align="left"))
    L.append(img("scroll_track", "스크롤 트랙", "book_scroll_track", *at(RIGHT, 334, 243), 6, 220))
    L.append(img("scroll_handle", "스크롤 손잡이", "book_scroll_handle", *at(RIGHT, 334, 243), 6, 121))
    return screen("book", "책 · 레시피 도감", L,
                  "피그마 '별꽃빵 상세 예시' 배치예요. 재료가 3개 이하면 기술 칸이 한 줄 위로 올라가요. 상세 내용이 상세 스크롤 영역보다 길면 휠로 스크롤돼요.", 1)


def failed_screen():
    global kind
    kind = "recipe"
    L = []
    for i, (cx, cy) in enumerate(CARDS):
        x, y = at(LEFT, cx, cy)
        L.append(img(f"card_{i}", f"카드 {i + 1}", "book_card_selected" if i == 0 else "book_card_normal" if i < 3 else "book_card_locked", x, y, 148, 92))
        if i == 0:
            L.append(img("art_0", "실패작 그림 1", "book_burnt_toast", x + 37, y + 9, 73, 50.4))
            L.append(txt("name_0", "실패작 이름 1", "까맣게 탄 식빵", x, y + 66, 148, 21, 17))
        else:
            L.append(img(f"silhouette_{i}", f"실루엣 {i + 1}", "book_silhouette_failed", x + 34, y + 22, 80, 47))
            L.append(txt(f"unknown_{i}", f"물음표 {i + 1}", "?", x, y + 24, 148, 36, 29, "#FFF2D9"))
            L.append(img(f"lock_{i}", f"자물쇠 {i + 1}", "book_lock", x + 124, y + 10, 14, 17))
    L.append(txt("count", "발견 수", "발견 1 / 8", *at(LEFT, 0, 422), 360, 31, 25, INK))
    L.append(img("ribbon", "천 리본", "book_ribbon", *at(LEFT, 78, 460), 194.4, 51.6))
    L.append(txt("ribbon_text", "리본 글자", "레시피 도감으로 돌아가기", *at(LEFT, 78, 471), 192, 21, 17, INK))
    L.append(txt("title", "제목", "실패작 컬렉션", *at(RIGHT, 0, 20), 360, 40, 32))
    L.append(img("title_line", "제목 밑줄", "book_line_title", *at(RIGHT, 113, 64), 134, 1.5))
    L.append(img("art", "실패작 그림", "book_burnt_toast", *at(RIGHT, 78, 116), 203.4, 140.4))
    L.append(txt("name", "실패작 이름", "까맣게 탄 식빵", *at(RIGHT, 0, 302), 360, 38, 30))
    L.append(txt("description", "설명", "오븐 타이밍을 놓치면 발견해요.", *at(RIGHT, 66, 362), 266, 25, 20, align="left"))
    return screen("book_failed", "책 · 실패작 컬렉션", L, "레시피 도감의 '실패작 컬렉션' 리본을 누르면 나와요.", 1)


def bag_screen():
    global kind
    kind = "book"
    L = [txt("clothes_title", "옷 제목", "옷", *at(LEFT, 32, 24), 290, 36, 29),
         img("clothes_line", "옷 구분선", "book_line_bag", *at(LEFT, 30, 60), 300, 1.4)]
    C = at(LEFT, 24, 72)
    L.append(txt("clothes_area", "옷 스크롤 영역", "", *C, 311, 145, 12))
    L.append(img("clothes_art_0", "옷 그림", "book_scarf", *at(C, 52, 6), 78, 75))
    L.append(txt("clothes_name_0", "옷 이름", "딸기색 스카프", *at(C, 148, 15), 183, 25, 20, align="left"))
    L.append(img("clothes_button_0", "입어 보기 버튼", "book_button_try", *at(C, 148, 43), 106, 28))
    L.append(txt("clothes_button_text_0", "입어 보기 글자", "입어 보기", *at(C, 148, 44), 106, 27, 18, valign="middle"))
    L.append(img("clothes_track", "옷 스크롤 트랙", "book_scroll_track", *at(LEFT, 341, 72), 5, 145))
    L.append(img("clothes_handle", "옷 스크롤 손잡이", "book_scroll_handle", *at(LEFT, 341, 72), 5, 92))
    L += [txt("items_title", "아이템 제목", "아이템", *at(LEFT, 30, 222), 300, 34, 27),
          img("items_line", "아이템 구분선", "book_line_bag", *at(LEFT, 30, 255), 300, 1.4)]
    I = at(LEFT, 24, 272)
    L.append(txt("items_area", "아이템 스크롤 영역", "", *I, 311, 198, 12))
    for k, (px, py) in enumerate([(9, 6), (110, 6), (210, 6), (9, 99), (110, 99), (210, 99)]):
        x, y = at(I, px, py)
        L.append(img(f"item_{k}", f"아이템 칸 {k + 1}", "book_cream_panel", x, y, 91.6, 86))
        L.append(img(f"item_icon_{k}", f"아이템 그림 {k + 1}", SPRITES[k], x + 18.7, y + 8.4, 54.2, 54.2))
        L.append(txt(f"item_name_{k}", f"아이템 이름 {k + 1}", BREADS[k] + " 1", x, y + 63.6, 91.6, 20, 16))
    L.append(img("items_track", "아이템 스크롤 트랙", "book_scroll_track", *at(LEFT, 341, 272), 5, 198))
    L.append(img("items_handle", "아이템 스크롤 손잡이", "book_scroll_handle", *at(LEFT, 341, 272), 5, 141))
    L += [txt("pets_title", "펫 제목", "펫", *at(RIGHT, 25, 24), 310, 36, 29),
          img("pets_line", "펫 구분선", "book_line_bag", *at(RIGHT, 30, 60), 300, 1.4)]
    for k, (dx, dy) in enumerate([(0, 0), (-1, 206)]):
        P = at(RIGHT, dx, dy)
        L.append(txt(f"pet_name_{k}", f"펫 이름 {k + 1}", "이름", *at(P, 30, 74), 300, 31, 25))
        L.append(img(f"pet_face_{k}", f"펫 얼굴 {k + 1}", "book_pet_face", *at(P, 142, 110), 77, 75))
        L.append(txt(f"pet_affinity_{k}", f"애정도 글자 {k + 1}", "애정도 60%", *at(P, 30, 197), 300, 19, 15))
        L.append(img(f"pet_bar_{k}", f"애정도 막대 {k + 1}", "book_bar_back", *at(P, 54, 217), 252, 9))
        L.append(img(f"pet_fill_{k}", f"애정도 채움 {k + 1}", "book_bar_fill", *at(P, 54, 217), 152, 9))
        for b, (name, bx, asset) in enumerate((("간식 주기", 55, "book_button_yellow"), ("펫 두기", 140.1, "book_button_yellow"), ("산책 하기", 226, "book_button_green"))):
            L.append(img(f"pet_button_{k}_{b}", f"{name} 버튼 {k + 1}", asset, *at(P, bx, 235), 78.8, 24.2))
            L.append(txt(f"pet_button_text_{k}_{b}", f"{name} 글자 {k + 1}", name, *at(P, bx, 235), 78.8, 24.2, 14, valign="middle"))
    L.append(txt("pet_unknown_1", "모르는 펫 물음표", "?", *at(RIGHT, 147, 332), 67, 49, 39, "#FFF2DD"))
    L.append(img("pets_divider", "펫 사이 선", "book_line_bag", *at(RIGHT, 76, 273), 208, 1))
    return screen("bag", "책 · 가방", L, "옷은 아직 게임에 없어서 게임에서는 '준비 중'으로 나와요. 아이템은 가진 것만 칸에 채워져요.", 0)


def album_screen():
    global kind
    kind = "album"
    L = [img(f"photo_{k}", f"사진 {k + 1}", "book_photo_blank", *rect, raw=True) for k, rect in enumerate(PHOTO_WINDOWS)]
    L.append(txt("page", "페이지 번호", "1 / 2", 619, 538, 82, 24, 17, raw=True))
    L.append(img("page_prev", "이전 페이지", "book_arrow_prev", 600, 542, 12, 14.4, raw=True))
    L.append(img("page_next", "다음 페이지", "book_arrow_next", 708, 542, 12, 14.4, raw=True))
    return screen("album", "책 · 앨범", L, "사진은 그림에 그려진 액자 안에 들어가요. 사진을 누르면 크게 볼 수 있어요.", 2)


def album_empty_screen():
    global kind
    kind = "album"
    L = [txt("empty_left", "왼쪽 안내", "아직 찍은 사진이 없어요.", *at(LEFT, 56, 230), 248, 33, 25, valign="middle"),
         txt("empty_right", "오른쪽 안내", "탐험하다가 사진을 찍으면\n이곳에 추억이 쌓여요.", *at(RIGHT, 25, 217), 310, 58, 23, valign="middle")]
    return screen("album_empty", "책 · 앨범 (빈 상태)", L, "사진이 한 장도 없을 때예요.", 2)


def copy_to_unity(manifest):
    """The pictures the game draws for these screens, into Resources/BakeUI/book/."""
    out = BAKE_UI / "book"
    out.mkdir(parents=True, exist_ok=True)
    for key in ["book", "recipe_book", "album", "up_e31f1c3575"] + SPRITES:
        src = EDITOR / (manifest.get(key) or json.loads((EDITOR / "assets" / "uploads" / "uploads.json").read_text("utf-8"))[key])["file"]
        shutil.copyfile(src, out / (("close" if key == "up_e31f1c3575" else key) + ".png"))


def main():
    layout = json.loads(LAYOUT.read_text("utf-8"))
    manifest = json.loads(MANIFEST.read_text("utf-8"))
    manifest["book_burnt_toast"] = {"label": "책 · 까맣게 탄 식빵", "file": "assets/book/burnt_toast.png", "source": "BakeUI/book/burnt_toast.png",
                                    "x": 0, "y": 0, "w": 203, "h": 140, "textErased": False}
    screens = layout["spaces"][0]["screens"]
    new = [book_screen(), failed_screen(), bag_screen(), album_screen(), album_empty_screen()]
    keys = {s["key"] for s in new} | {"book_frame"}
    first = next((n for n, s in enumerate(screens) if s["key"] in keys), len(screens))
    screens[:] = [s for s in screens if s["key"] not in keys]
    screens[first:first] = new
    for sp in layout["spaces"][1:]:
        sp["screens"] = [s for s in sp["screens"] if s["key"] not in keys]
    layout["rev"] = layout.get("rev", 0) + 1
    LAYOUT.write_text(json.dumps(layout, ensure_ascii=False, indent=2), "utf-8")
    MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), "utf-8")
    copy_to_unity(manifest)
    print("screens:", [(s["key"], len(s["layers"])) for s in new])


if __name__ == "__main__":
    main()
