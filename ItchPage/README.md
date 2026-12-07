# itch.io 페이지 키트 — Secret Recipe (몰래 구운 맛)

## 파일
| 파일 | 용도 |
| --- | --- |
| `cover_630x500.png` (`cover_1260x1000.png` 고해상도) | **Cover image** — 목록·검색에 보이는 카드 |
| `description_images/01_hero.gif` | **Description** 맨 위: 타이틀 오프닝처럼 움직이는 GIF (800×450, 약 1.4MB) |
| `description_images/03_gameplay.gif`, `05_friends.gif` | NPC가 손 흔드는 GIF (게임 대화창과 같은 8fps 손 흔들기, 각 0.7MB·1.5MB) |
| `description_images/02~06_*.png` | 나머지 이미지. 같은 번호의 PNG는 GIF가 안 움직일 때 쓰는 정지판 |
| `description_images/00_full_longimage.jpg` | 같은 디자인의 통짜 1장 (SNS·포트폴리오용) |
| `description.html` | 이미지 아래에 붙일 텍스트 설명 (검색 노출용·영문 포함) |
| `banner_960x300.png` | Theme의 **Banner** (로고만, 투명 배경) |
| `screenshots/` | **Screenshots** 칸 (인게임 F2 사진 + 타이틀) |
| `design/page.html` | 디자인 원본. 고친 뒤 아래 명령으로 다시 렌더링 |

## Edit game 입력값
- **Title**: Secret Recipe · **Project URL**: `secret-recipe` (원하는 대로)
- **Short description**: 몰래 배우고, 몰래 굽고! 동화 마을 베이킹 어드벤처
- **Classification**: Games · **Kind**: Downloadable · **Release status**: Prototype
- **Pricing**: No payments (또는 $0 or donate)
- **Uploads**: `Build` 폴더를 ZIP으로 묶어 올리고 **Windows** 체크. `Secret Recipe_BackUpThisFolder_ButDontShipItWithYourGame` 폴더는 빼야 해요.
- **Genre**: Adventure · **Tags**: 3D, Casual, Cozy, Cooking, Cute, Stealth, Exploration, Animals, Singleplayer, Third Person
- **AI generation disclosure**: itch가 필수로 묻는 항목이에요. 캐릭터 3D(VARCO), 타이틀 일러스트 등 AI 생성물이 들어갔다면 **Graphics**에 체크하세요.
- **Languages**: Korean · **Inputs**: Keyboard, Mouse

## Description 넣는 법
1. 편집기의 이미지 버튼으로 `01_hero.gif` → `02_about.png` → `03_gameplay.gif` → `04_recipes.png` → `05_friends.gif` → `06_download.png` 순서로 올려요. itch 이미지는 장당 약 3MB까지라 GIF는 그 아래로 맞췄어요. 올렸는데 GIF가 안 움직이면 Giphy에 올린 뒤 링크로 넣거나 `01_hero.png`를 쓰세요. 이미지 사이에 빈 줄이 생기지 않게 붙여 넣어야 이어져 보여요.
2. 그 아래에 `description.html` 내용을 붙여 넣어요 (브라우저에서 열고 복사하면 서식이 유지돼요). 이미지 속 글자는 검색되지 않아서 텍스트도 함께 두는 게 좋아요.

## Edit theme 추천값
- **Background**: `#F5E4C6` (이미지 배경색과 같아서 이미지 사이 틈이 안 보여요)
- **Text** `#5A3A26` · **Link** `#C8553D` · **Button** `#8A5232` (버튼 글자 흰색)
- **Banner**: `banner_960x300.png` · **Font**: 기본값 유지
- 스크린샷이 오른쪽 사이드바에 있으면 본문 폭이 좁아져요. 레퍼런스처럼 넓게 보이려면 Screenshots 위치를 아래로 옮기거나 레이아웃을 넓은 쪽으로 고르세요.

## 다시 렌더링
`design/page.html`을 고친 뒤:
```
"C:/Program Files/Google/Chrome/Application/chrome.exe" --headless=new --hide-scrollbars --allow-file-access-from-files --force-device-scale-factor=2 --window-size=720,2870 --screenshot=design/full.png design/page.html
```
그다음 구간 높이(580/440/500/360/370/620 px)대로 잘라 `description_images/`에 저장하세요.

## 히어로 GIF 다시 만들기
게임 오프닝 연출(`UI_Editor/tools/make_title_paint_gif.py`)을 그대로 불러와서 두루마리 글씨만 바꿔요. 타이틀 연출을 고치면 이것도 다시 돌리면 돼요.
```
uv run --no-project --with pillow --with numpy --with opencv-python-headless python -I design/make_hero_gif.py
```
용량 때문에 하늘·풀 흔들림은 멈춰 두었어요(`make_hero_gif.py`의 `still` 부분).

## NPC 손 흔들기 GIF 다시 만들기
`design/page.html`을 고쳤다면 `03_gameplay`·`05_friends` GIF도 다시 만들어야 해요. Chrome이나 Edge 중 설치된 쪽을 써요.
```
node design/capture_npc_frames.mjs
uv run --no-project --with pillow --with numpy python -I design/make_npc_gifs.py
```
