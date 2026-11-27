"""Prepare the layout editor: crop every UI image to its visible pixels, write the asset
manifest, and (only when none exists yet) the starting layout for every game screen.

Run:  uv run --no-project --with opencv-python-headless --with numpy python -I build.py <raw_dir>
"""
import json
import shutil
import sys
from pathlib import Path

import cv2
import numpy as np

EDITOR = Path(__file__).resolve().parents[1]
CLEAN = EDITOR / "assets" / "clean"
SPRITES = EDITOR / "assets" / "sprites"
PROJECT = EDITOR.parent
FONTS = PROJECT / "Unity6.6_BreadRecipe" / "Assets" / "BreadPrototype" / "Resources" / "Fonts"
SHOTS = PROJECT / "Screenshots" / "UI_20261120_1621"

# id, source file, label. Canvas art is 1280x720 and keeps its drawn position.
ASSETS = [
    ("quest_panel", "상단 패널.png", "상단 패널"),
    ("speech_bubble", "NPC 대화.png", "NPC 말풍선"),
    ("board", "광장 게시판.png", "광장 게시판"),
    ("daily", "대굴 의뢰.png", "대굴 의뢰"),
    ("shop", "덜컹상회.png", "덜컹상회"),
    ("recipe_book", "레시피 도감.png", "레시피 도감 책"),
    ("practice", "레시피 연습.png", "레시피 연습"),
    ("recipe", "레시피.png", "레시피 노트"),
    ("stamp", "산책도장.png", "산책 도장"),
    ("photo_tape", "스크린샷.png", "사진 모드 테이프"),
    ("album", "앨범.png", "앨범"),
    ("naming_shop", "이름 정하기.png", "이름 정하기(가게)"),
    ("naming_player", "이름.png", "이름 정하기(나)"),
    ("tape_buttons", "이름정하기 버튼.png", "테이프 버튼 2개"),
    ("pause", "일시정지.png", "일시 정지"),
    ("book", "책.png", "책(가방)"),
    ("restart", "처음부터 다시.png", "처음부터 다시"),
    ("logo", "145a2fa3d4d0b10ff4f9ab9244f787bc.png", "타이틀 로고"),
    ("title_bg", "4a54fedf-6d56-42f6-8c87-3db6b6a85761.png", "타이틀 배경"),
]


def read(path: Path) -> np.ndarray:
    img = cv2.imdecode(np.fromfile(str(path), np.uint8), cv2.IMREAD_UNCHANGED)
    if img.shape[2] == 3:
        img = np.dstack([img, np.full(img.shape[:2], 255, np.uint8)])
    return img


def write(path: Path, img: np.ndarray) -> None:
    cv2.imencode(".png", img)[1].tofile(str(path))


def build_assets(raw: Path) -> dict:
    SPRITES.mkdir(parents=True, exist_ok=True)
    manifest = {}
    for asset_id, name, label in ASSETS:
        source = CLEAN / name if (CLEAN / name).exists() else raw / name
        img = read(source)
        h, w = img.shape[:2]
        if (w, h) == (1280, 720):
            ys, xs = np.nonzero(img[:, :, 3] > 8)
            x0, x1, y0, y1 = int(xs.min()), int(xs.max()) + 1, int(ys.min()), int(ys.max()) + 1
            sprite = img[y0:y1, x0:x1]
        else:
            x0, y0, sprite = 0, 0, img
        write(SPRITES / f"{asset_id}.png", sprite)
        manifest[asset_id] = {
            "label": label, "file": f"assets/sprites/{asset_id}.png", "source": name,
            "x": x0, "y": y0, "w": int(sprite.shape[1]), "h": int(sprite.shape[0]),
            "textErased": (CLEAN / name).exists(),
        }
    (EDITOR / "assets" / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2), "utf-8")
    return manifest


def copy_support_files() -> None:
    (EDITOR / "fonts").mkdir(exist_ok=True)
    for font in ("Gaegu-Bold.ttf", "Gaegu-Regular.ttf", "OFL.txt"):
        shutil.copy2(FONTS / font, EDITOR / "fonts" / font)
    bg = EDITOR / "assets" / "backgrounds"
    bg.mkdir(exist_ok=True)
    for src, dst in (("04_탐험_HUD_마을.png", "village.png"), ("06_대화창.png", "village_dialogue.png")):
        img = read(SHOTS / src)
        write(bg / dst, cv2.resize(img, (1280, 720), interpolation=cv2.INTER_AREA))


# ---- starting layout -------------------------------------------------------------------

INK, BROWN, CREAM = "#3B2A2F", "#7A4A2A", "#FFF2DA"
_counter = [0]


def _id(prefix: str) -> str:
    _counter[0] += 1
    return f"{prefix}{_counter[0]}"


def img(manifest, asset, x=None, y=None, scale=1.0, flip=False, name=None):
    a = manifest[asset]
    return {"id": _id("i"), "type": "image", "name": name or a["label"], "asset": asset,
            "x": a["x"] if x is None else x, "y": a["y"] if y is None else y,
            "w": round(a["w"] * scale), "h": round(a["h"] * scale), "flipX": flip,
            "opacity": 1, "hidden": False, "locked": False}


def txt(text, box, size=None, font="bold", color=INK, align="center", name=None):
    x0, y0, x1, y1 = box
    return {"id": _id("t"), "type": "text", "name": name or text.split("\n")[0][:18], "text": text,
            "x": x0, "y": y0, "w": x1 - x0, "h": y1 - y0, "size": size or round((y1 - y0) * .72),
            "font": font, "color": color, "align": align, "valign": "middle",
            "opacity": 1, "hidden": False, "locked": False}


def screen(key, title, layers, background="village", dim=0.35, note=""):
    return {"key": key, "title": title, "background": background, "dim": dim, "note": note, "layers": layers}


def build_layout(m: dict) -> dict:
    help_line = "WASD  이동   Shift  천천히   Ctrl  달리기   E  상호작용   Tab  가방·도감   F2  사진   Esc  메뉴"
    screens = [
        screen("title", "타이틀 (신규)", [
            img(m, "title_bg", 0, 0, 1280 / 1672, name="타이틀 배경"),
            img(m, "logo", 400, 20, 0.47, name="로고"),
            txt("시작하기", (540, 560, 740, 610), 34, color=CREAM),
        ], background="none", dim=0, note="타이틀 화면은 아직 게임에 없어요. 새로 만들 화면이에요."),
        screen("hud", "탐험 HUD", [
            img(m, "quest_panel", 24, 20, 0.8),
            txt("별가루 마을", (60, 40, 260, 62), 19, "regular", BROWN, "left", "지역 이름"),
            txt("첫 편지", (60, 62, 340, 100), 34, align="left", name="퀘스트 제목"),
            txt("연습 작업대에 놓인 편지를 읽어요.", (60, 102, 360, 130), 18, "regular", align="left", name="퀘스트 목표"),
            txt("이야기 01 / 08", (372, 62, 520, 106), 18, name="이야기 진행"),
            txt("가방·도감  [Tab]", (1072, 24, 1256, 66), 22, name="가방 버튼"),
            txt("코인 12  ·  시식 빵 0\n마을 호감도 0", (984, 83, 1256, 150), 18, "regular", align="left", name="코인·호감도"),
            txt("[E]  대굴과 이야기", (241, 600, 1039, 648), 30, name="상호작용 안내"),
            txt(help_line, (26, 667, 846, 700), 16, "regular", CREAM, "left", "조작 안내"),
        ], dim=0, note="퀘스트 카드, 코인, 상호작용 안내, 조작 안내가 항상 보이는 화면이에요."),
        screen("dialogue", "NPC 대화", [
            img(m, "speech_bubble", 722, 87, 0.7, flip=True),
            txt("대굴", (745, 100, 895, 128), 24, color="#A0522D", align="left", name="말하는 사람"),
            txt("어서 와! 광장 게시판에 새 의뢰가 붙었어. 한번 확인해 볼래?", (745, 128, 1013, 224), 22, "regular", align="left", name="대사"),
            txt("[E] 계속", (880, 226, 1012, 252), 18, color="#A0522D", align="right", name="계속 버튼"),
        ], dim=0, note="말풍선은 말하는 NPC 위치를 따라다니게 만들 수 있어요."),
        screen("board", "광장 게시판", [
            img(m, "board"),
            txt("광장 게시판", (555, 150, 730, 192), 30, name="제목"),
            txt("분실물 찾기 1", (425, 272, 572, 310), 22, name="의뢰 1"),
            txt("광장 정리", (425, 340, 572, 378), 22, name="의뢰 2"),
            txt("분실물 찾기 2", (425, 408, 572, 446), 22, name="의뢰 3"),
            txt("분실물 찾기 3", (425, 476, 572, 514), 22, name="의뢰 4"),
            txt("마을 안내", (735, 278, 842, 306), 20, name="안내 제목"),
            txt("서쪽 골목에 떨어진 진저브레드 쿠키를 찾아 주세요.\n\n물건을 돌려주고 6코인을 받아요.", (660, 320, 905, 470), 20, "regular", align="left", name="의뢰 내용"),
            txt("의뢰 받기", (660, 476, 905, 512), 22, color=BROWN, name="의뢰 버튼"),
            txt("닫기", (828, 543, 882, 572), 20, name="닫기"),
        ]),
        screen("daily", "대굴의 오늘 의뢰", [
            img(m, "daily"),
            txt("대굴의 오늘 의뢰", (520, 172, 762, 212), 30, name="제목"),
            txt("진행 0 / 3", (606, 280, 880, 312), 22, align="left", name="진행"),
            txt("빵 세 개 배달하기", (606, 316, 880, 352), 22, align="left", name="의뢰 이름"),
            txt("광장 사람들에게 시식 빵을 나눠 줘요.", (606, 352, 900, 400), 18, "regular", align="left", name="힌트"),
            txt("의뢰 받기", (622, 416, 722, 448), 19, name="받기 버튼"),
            txt("보상 받기", (770, 416, 870, 448), 19, name="보상 버튼"),
            txt("보상 5코인 · 하루에 한 번 새 의뢰가 열려요.", (478, 496, 832, 532), 20, "regular", name="하단 안내"),
        ]),
        screen("shop", "덜컹상회", [
            img(m, "shop"),
            txt("덜컹상회", (568, 98, 712, 144), 34, name="제목"),
            txt("코인 12", (858, 106, 1024, 152), 28, color=CREAM, name="코인"),
            txt("Coming soon!", (288, 283, 482, 337), 26, color="#2E6B2E", name="슬롯1 준비중"),
            txt("딸기색 스카프", (288, 250, 482, 280), 18, "regular", name="슬롯1 이름"),
            txt("펫 간식", (598, 323, 692, 355), 20, name="슬롯2 버튼"),
            txt("빵 미끼 접시", (338, 465, 432, 499), 18, name="슬롯3 버튼"),
            txt("Coming soon!", (548, 423, 742, 477), 26, color="#2E6B2E", name="슬롯4 준비중"),
            txt("펫 간식", (858, 256, 957, 292), 26, name="상세 이름"),
            txt("펫과 만난 뒤 해금", (818, 410, 1002, 442), 20, "regular", name="상세 조건"),
            txt("6코인에 구매", (838, 458, 987, 494), 22, name="구매 버튼"),
            txt("닫기", (913, 556, 977, 590), 22, name="닫기"),
        ]),
        screen("practice", "연습 작업대", [
            img(m, "practice"),
            txt("연습을 해보자!", (396, 143, 554, 177), 24, name="제목"),
            txt("식빵  ·  성공 0회", (360, 210, 590, 258), 22, name="레시피 1"),
            txt("크루아상  ·  성공 0회", (360, 276, 590, 324), 22, name="레시피 2"),
            txt("(?)", (360, 344, 590, 392), 22, name="레시피 3"),
            txt("배운 빵을 다시 만들고\n레시피별 성공 횟수를 기록해요.", (690, 350, 980, 420), 20, "regular", name="설명"),
        ]),
        screen("recipe", "굽기 (레시피 노트)", [
            img(m, "recipe"),
            txt("식빵을 만들자!", (360, 70, 700, 110), 32, align="left", name="제목"),
            txt("재료", (1012, 74, 1068, 104), 18, name="탭 재료"),
            txt("반죽", (1012, 108, 1068, 138), 18, name="탭 반죽"),
            txt("성형", (1012, 142, 1068, 172), 18, name="탭 성형"),
            txt("기술", (1012, 176, 1068, 206), 18, name="탭 기술"),
            txt("오븐", (1012, 210, 1068, 240), 18, name="탭 오븐"),
            txt("반죽 시작", (790, 604, 930, 640), 24, name="진행 버튼"),
        ], note="노트 오른쪽 탭과 아래 버튼 위치는 이미지에 맞춰 조정해 주세요."),
        screen("bag", "가방", [
            img(m, "book"),
            txt("가방", (330, 145, 380, 162), 13, name="탭 가방"),
            txt("옷", (340, 180, 600, 215), 24, align="left", name="옷 제목"),
            txt("Coming Soon", (340, 215, 600, 245), 18, "regular", align="left", name="옷 내용"),
            txt("가진 것", (340, 300, 600, 335), 24, align="left", name="가진 것 제목"),
            txt("시식용 빵 0개\n펫 간식 0개", (340, 335, 600, 400), 18, "regular", align="left", name="가진 것 목록"),
            txt("펫", (650, 180, 900, 215), 24, align="left", name="펫 제목"),
            txt("아직 함께하는 펫이 없어요. 마을의 식물 친구에게 빵을 나눠 줘 보세요.", (650, 215, 900, 300), 18, "regular", align="left", name="펫 내용"),
        ]),
        screen("book", "레시피 도감", [
            img(m, "recipe_book"),
            txt("레시피 도감", (360, 175, 600, 210), 26, align="left", name="제목"),
            txt("01  식빵\n02  크루아상\n03  (?)\n04  (?)", (360, 220, 600, 420), 22, "regular", align="left", name="레시피 목록"),
            txt("실패작 컬렉션", (650, 175, 900, 210), 26, align="left", name="실패작 제목"),
            txt("미발견\n미발견\n미발견", (650, 220, 900, 360), 22, "regular", align="left", name="실패작 목록"),
        ]),
        screen("album", "앨범", [
            img(m, "album"),
            txt("앨범", (330, 145, 380, 162), 13, name="탭 앨범"),
            txt("2026.11.20", (345, 340, 600, 362), 16, "regular", name="사진 날짜"),
        ], note="사진 칸 4개 위에 실제 사진이 들어가요."),
        screen("stamp", "산책 도장", [
            img(m, "stamp"),
            txt("산책 도장", (573, 180, 707, 220), 30, name="제목"),
            txt("순서대로 방향키(WASD)를 눌러요.", (523, 390, 757, 418), 20, "regular", name="안내"),
        ]),
        screen("pause", "일시 정지", [
            img(m, "pause"),
            txt("일시 정지", (558, 138, 717, 187), 34, name="제목"),
            txt("계속하기 [Esc]", (520, 248, 760, 280), 22, name="계속하기"),
            txt("처음부터 다시 시작", (515, 323, 765, 362), 22, name="처음부터"),
            txt("게임 방법", (520, 401, 760, 441), 22, name="게임 방법"),
        ]),
        screen("restart", "처음부터 다시", [
            img(m, "restart"),
            txt("처음부터 다시 시작할까요?", (468, 178, 800, 222), 30, name="제목"),
            txt("현재 이야기 진행, 소품, 펫과\n레시피 기록이 초기화돼요.", (430, 320, 850, 400), 22, "regular", name="설명"),
            txt("취소", (450, 503, 585, 532), 20, name="취소"),
            txt("처음부터 시작", (710, 503, 850, 534), 20, name="다시 시작"),
        ]),
        screen("naming_player", "이름 정하기 (나)", [
            img(m, "naming_player"),
            txt("반가워요!", (548, 232, 727, 282), 38, name="제목"),
            txt("오래 비어 있던 작은 빵집에 새 주인이 찾아왔어요.", (368, 313, 912, 347), 22, "regular", name="설명"),
            txt("내 이름", (303, 358, 450, 387), 20, align="left", name="입력 라벨"),
            txt("_", (313, 410, 700, 444), 24, "regular", align="left", name="입력 글자"),
            txt("0 / 10", (893, 408, 977, 438), 20, "regular", name="글자 수"),
            txt("다음 [Enter]", (840, 488, 970, 520), 20, name="다음 버튼"),
        ]),
        screen("naming_shop", "이름 정하기 (가게)", [
            img(m, "naming_shop"),
            txt("와, 몽글! 좋은 이름이네요.", (403, 236, 842, 288), 38, name="제목"),
            txt("이제 오래 비어 있던 이 빵집의 이름을 지어 볼까요?", (343, 313, 902, 347), 22, "regular", name="설명"),
            txt("가게 이름", (303, 358, 450, 387), 20, align="left", name="입력 라벨"),
            txt("_", (313, 410, 700, 444), 24, "regular", align="left", name="입력 글자"),
            txt("0 / 10", (893, 408, 977, 438), 20, "regular", name="글자 수"),
            txt("시작하기 [Enter]", (835, 488, 975, 520), 20, name="시작 버튼"),
        ]),
        screen("pet_naming", "펫 이름 짓기", [
            img(m, "naming_player"),
            txt("새 친구가 생겼어요!", (470, 232, 810, 282), 38, name="제목"),
            txt("빵 냄새를 따라온 식물 친구가 곁에 머물고 싶어 해요.", (330, 313, 950, 347), 22, "regular", name="설명"),
            txt("식물 친구 이름", (303, 358, 480, 387), 20, align="left", name="입력 라벨"),
            txt("_", (313, 410, 700, 444), 24, "regular", align="left", name="입력 글자"),
            txt("0 / 10", (893, 408, 977, 438), 20, "regular", name="글자 수"),
            txt("이름 짓기", (845, 488, 965, 520), 20, name="확인 버튼"),
        ], note="별도 이미지가 없어서 '이름 정하기(나)' 이미지를 같이 쓰고 있어요."),
        screen("photo", "사진 모드", [
            img(m, "photo_tape"),
            txt("사진 모드", (40, 26, 260, 66), 30, color=CREAM, align="left", name="모드 이름"),
            txt("마우스 회전   휠 확대·축소   WASD 구도   F2 찰칵   Esc 나가기", (380, 560, 850, 610), 18, "regular", name="조작 안내"),
        ], dim=0),
    ]
    for s in screens:
        if s["background"] == "village":
            s["background"] = "space"  # each space shows its own play-screen photo
    # The first space is the base; the others start empty and use the base screens until edited.
    spaces = [("village", "별가루 마을", "village"), ("home", "내 빵집", None), ("bread", "몽글공방", None),
              ("baguette", "그믐화덕", None), ("cafe", "구름카페", None), ("dessert", "비밀정원", None)]
    return {"version": 2, "canvas": {"w": 1280, "h": 720},
            "spaces": [{"key": k, "title": t, "background": bg, "screens": screens if i == 0 else []}
                       for i, (k, t, bg) in enumerate(spaces)]}


def main(raw: Path) -> None:
    manifest = build_assets(raw)
    copy_support_files()
    layout = EDITOR / "layout.json"
    if layout.exists():
        print("layout.json already exists, kept as is")
    else:
        layout.write_text(json.dumps(build_layout(manifest), ensure_ascii=False, indent=2), "utf-8")
        print("wrote starting layout.json")
    for k, v in manifest.items():
        print(f"{k:14} {v['x']:4},{v['y']:4}  {v['w']}x{v['h']}  erased={v['textErased']}")


if __name__ == "__main__":
    main(Path(sys.argv[1]))
