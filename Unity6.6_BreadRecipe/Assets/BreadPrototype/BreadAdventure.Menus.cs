using UnityEngine;
using UnityEngine.InputSystem;

namespace BreadPrototype
{
    // Pause, restart, the three naming screens and the photo-mode overlay, laid out in the UI layout editor
    // (UI_Editor/layout.json screens "일시 정지", "처음부터 다시", "이름 정하기 (나)/(가게)", "펫 이름 짓기", "사진 모드").
    // The tape buttons and the name field are part of each panel's art; the code draws the words on top.
    public sealed partial class BreadAdventure
    {
        private static readonly Color MenuDim = new(40 / 255f, 28 / 255f, 36 / 255f, .35f), PhotoCream = C("#FFF2DA");

        private bool pauseHelp; // the pause letter is turned over to the controls page
        private const string PhotoScreen = "photo", StorageScreen = "scrmx2mpgzt6rr"; // editor screens 사진 모드, 꾸미기 수납장

        [System.NonSerialized] private GUIStyle menuHeading, menuBody, menuTape, menuTapeHover, pauseTitle, pauseTape, pauseTapeHover, helpKey, helpText, nameHeading, nameBody, nameFieldLabel, nameTyped, nameCounter, photoTitle, photoTitleShadow, photoHelp;

        private void SetupMenuStyles()
        {
            Font bold = Resources.Load<Font>("Fonts/Gaegu-Bold"), regular = Resources.Load<Font>("Fonts/Gaegu-Regular");
            if (bold == null) bold = koreanFont;
            if (regular == null) regular = bold;
            menuHeading = HudStyle(bold, 30, TextAnchor.MiddleCenter, HudInk);
            menuBody = HudStyle(regular, 22, TextAnchor.MiddleCenter, HudInk);
            menuTape = HudStyle(bold, 20, TextAnchor.MiddleCenter, HudInk);
            menuTapeHover = HudStyle(bold, 20, TextAnchor.MiddleCenter, ContinueInk);
            pauseTitle = HudStyle(bold, 34, TextAnchor.MiddleCenter, HudInk);
            pauseTape = HudStyle(bold, 22, TextAnchor.MiddleCenter, HudInk);
            pauseTapeHover = HudStyle(bold, 22, TextAnchor.MiddleCenter, ContinueInk);
            helpKey = HudStyle(bold, 20, TextAnchor.MiddleRight, HudInk);
            helpText = HudStyle(regular, 20, TextAnchor.MiddleLeft, HudInk);
            nameHeading = HudStyle(bold, 38, TextAnchor.MiddleCenter, HudInk);
            nameBody = HudStyle(regular, 22, TextAnchor.MiddleCenter, HudInk);
            nameFieldLabel = HudStyle(bold, 20, TextAnchor.MiddleLeft, HudInk);
            nameTyped = HudStyle(regular, 24, TextAnchor.MiddleLeft, HudInk);
            nameCounter = HudStyle(regular, 20, TextAnchor.MiddleCenter, HudInk);
            photoTitle = HudStyle(bold, 30, TextAnchor.MiddleLeft, PhotoCream);
            photoTitleShadow = HudStyle(bold, 30, TextAnchor.MiddleLeft, new Color(.16f, .1f, .08f, .55f));
            photoHelp = HudStyle(bold, 19, TextAnchor.MiddleCenter, HudInk);
        }

        // A word on one of the panel's tape strips; the whole strip is the click area.
        private bool TapeButton(Rect tape, Rect caption, string text, bool enabled = true)
        {
            bool hovered = enabled && tape.Contains(pointer);
            Color previous = GUI.color;
            if (!enabled) GUI.color = new Color(1, 1, 1, .45f);
            FitLabel(caption, text, hovered ? menuTapeHover : menuTape, 14);
            GUI.color = previous;
            return enabled && Clicked(tape, hovered);
        }

        // ---------- 일시 정지 ----------

        private static readonly (string key, string what)[] HelpLines =
        {
            ("WASD / 방향키", "걷기"),
            ("Shift / Ctrl", "살금살금 / 달리기"),
            ("마우스", "카메라 돌리기"),
            ("E", "말 걸기, 줍기, 들어가기"),
            ("Tab", "가방, 레시피, 앨범"),
            ("F2", "사진 모드"),
            ("Esc", "일시 정지"),
        };

        private void DrawPause()
        {
            if (menuHeading == null) SetupMenuStyles();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), MenuDim);
            if (pauseHelp)
            {
                DrawPauseHelp();
                return;
            }
            Art("menu_pause", new Rect(365, 65, 546, 587));
            GUI.Label(new Rect(558, 138, 159, 49), "일시 정지", pauseTitle);
            if (PauseTape(new Rect(505, 233, 266, 60), new Rect(520, 248, 240, 32), "계속하기 [Esc]")) CloseOverlay();
            else if (PauseTape(new Rect(507, 310, 266, 62), new Rect(515, 323, 250, 39), "처음부터 다시 시작")) mode = ScreenMode.Restart;
            else if (PauseTape(new Rect(505, 388, 266, 62), new Rect(520, 401, 240, 40), "게임 방법")) pauseHelp = true;
        }

        private void DrawPauseHelp()
        {
            int pick = DrawHelpPage("계속하기");
            if (pick == 1) pauseHelp = false;
            else if (pick == 2) CloseOverlay();
        }

        // The controls page (editor screen "게임 방법", shared by the pause menu and the title): the restart letter,
        // title on top, the keys in two columns, two tapes below. Returns 1 for the left tape, 2 for the right one.
        // The words come from the editor; the right tape's word is the caller's (계속하기 / 시작하기).
        private const string HelpScreen = "help";

        private int DrawHelpPage(string next)
        {
            Art("menu_restart", UiLayout.Rect(HelpScreen, "panel", new Rect(370, 103, 541, 516)));
            HelpLabel("heading", new Rect(468, 178, 332, 44), "게임 방법", menuHeading);
            for (int i = 0; i < HelpLines.Length; i++)
            {
                float y = 246 + i * 33;
                HelpLabel("key_" + i, new Rect(420, y, 170, 30), HelpLines[i].key, helpKey);
                HelpLabel("what_" + i, new Rect(612, y, 260, 30), HelpLines[i].what, helpText);
            }
            if (HelpTape("back_text", new Rect(448, 503, 135, 29), null)) return 1;
            if (HelpTape("next_text", new Rect(710, 503, 140, 31), next)) return 2;
            return 0;
        }

        private void HelpLabel(string id, Rect fallback, string text, GUIStyle style)
        {
            if (UiLayout.Find(HelpScreen, id) is not UiLayout.Layer layer || layer.type != "text") { GUI.Label(fallback, text, style); return; }
            LayerLabel(layer.Rect, string.IsNullOrEmpty(layer.text) ? text : layer.text, style, layer, 1);
        }

        // A tape strip on the letter: the caption layer sits on it and the strip around it is the click area.
        private bool HelpTape(string id, Rect fallback, string text)
        {
            UiLayout.Layer layer = UiLayout.Find(HelpScreen, id);
            Rect caption = layer?.Rect ?? fallback;
            Rect tape = new(caption.x - 12, caption.y - 11, caption.width + 25, caption.height + 22);
            bool hovered = tape.Contains(pointer);
            string words = text ?? (string.IsNullOrEmpty(layer?.text) ? "돌아가기" : layer.text);
            GUIStyle style = hovered ? menuTapeHover : menuTape;
            if (layer is { hidden: false } && layer.type == "text")
            {
                // keep the hover colour: lettering from the editor, colour from the tape state
                string color = layer.color;
                if (hovered) layer.color = null;
                LayerLabel(caption, words, style, layer, 1);
                layer.color = color;
            }
            else if (layer == null) FitLabel(caption, words, style, 14);
            return Clicked(tape, hovered);
        }

        private bool PauseTape(Rect tape, Rect caption, string text)
        {
            bool hovered = tape.Contains(pointer);
            FitLabel(caption, text, hovered ? pauseTapeHover : pauseTape, 16);
            return Clicked(tape, hovered);
        }

        // ---------- 처음부터 다시 ----------

        private void DrawRestart()
        {
            if (menuHeading == null) SetupMenuStyles();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), MenuDim);
            Art("menu_restart", new Rect(370, 103, 541, 516));
            GUI.Label(new Rect(468, 178, 332, 44), "처음부터 다시 시작할까요?", menuHeading);
            GUI.Label(new Rect(430, 320, 420, 80), "현재 이야기 진행, 소품, 펫과\n레시피 기록이 초기화돼요.", menuBody);
            if (TapeButton(new Rect(436, 492, 160, 52), new Rect(448, 503, 135, 29), "취소")) mode = ScreenMode.Pause;
            else if (TapeButton(new Rect(698, 492, 164, 52), new Rect(710, 503, 140, 31), "처음부터 시작")) RestartStory();
        }

        // ---------- 이름 정하기 (나 / 가게) and 펫 이름 짓기 ----------

        private void DrawNaming(float scale, Vector2 padding)
        {
            bool shopStep = nameField == 1;
            DrawNamePanel(scale, padding, shopStep ? "naming_shop_panel" : "naming_player_panel",
                shopStep ? $"와, {nameInputs[0]}! 좋은 이름이네요." : "반가워요!",
                shopStep ? "이제 오래 비어 있던 이 빵집의 이름을 지어 볼까요?" : "오래 비어 있던 작은 빵집에 새 주인이 찾아왔어요.",
                shopStep ? "가게 이름" : "내 이름", nameField,
                shopStep ? "시작하기" : "다음", ConfirmNaming);
        }

        private void DrawPetNaming(float scale, Vector2 padding)
        {
            string kind = petCandidate >= 0 ? PetKinds[petCandidate] : "식물 친구";
            DrawNamePanel(scale, padding, "naming_player_panel", "새 친구가 생겼어요!",
                $"빵 냄새를 따라온 {Josa(kind, "이", "가")} 곁에 머물고 싶어 해요.", kind + " 이름", 0, "이름 짓기", ConfirmPetName);
        }

        private void DrawNamePanel(float scale, Vector2 padding, string art, string title, string subtitle, string label, int field, string button, System.Action confirm)
        {
            if (nameHeading == null) SetupMenuStyles();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), MenuDim);
            Art(art, new Rect(215, 152, 853, 415));
            // Titles carry the player's name, so long ones shrink to stay on one line inside the paper.
            FitLabel(new Rect(300, 232, 680, 52), title, nameHeading, 26);
            FitLabel(new Rect(300, 312, 680, 34), subtitle, nameBody, 17);
            GUI.Label(new Rect(303, 358, 260, 29), label, nameFieldLabel);

            string typed = nameInputs[field] + imeComposition;
            bool caret = Mathf.Repeat(Now, 1) < .55f;
            GUI.Label(new Rect(313, 410, 560, 34), typed + (caret ? "_" : ""), nameTyped);
            GUI.Label(new Rect(893, 409, 84, 30), $"{nameInputs[field].Length} / {NameLimit}", nameCounter);
            Keyboard.current?.SetIMECursorPosition(padding + new Vector2(313, 450) * scale);

            if (TapeButton(new Rect(818, 476, 180, 56), new Rect(835, 488, 140, 32), button + " [Enter]", nameInputs[field].Trim().Length > 0))
                confirm();
        }

        // ---------- 사진 모드 ----------

        private void DrawPhotoMode()
        {
            if (photoCapturing) return;
            if (photoTitle == null) SetupMenuStyles();
            if (Now < photoFlashUntil)
                Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), new Color(1, 1, 1, Mathf.InverseLerp(photoFlashUntil, photoFlashUntil - .25f, Now) * .85f));
            // Laid out in the UI layout editor (screen "사진 모드").
            // Cream title straight on the scene, with a soft shadow so it reads on bright skies too.
            UiLayout.Layer title = UiLayout.Find(PhotoScreen, "t112");
            if (title is { hidden: false })
            {
                var shadow = new UiLayout.Layer { size = title.size, font = title.font, align = title.align, valign = title.valign, opacity = title.opacity };
                LayerLabel(new Rect(title.x + 2, title.y + 2, title.w, title.h), "사진 모드", photoTitleShadow, shadow, 1);
                LayerLabel(title.Rect, "사진 모드", photoTitle, title, 1);
            }
            else if (title == null)
            {
                GUI.Label(new Rect(42, 28, 220, 40), "사진 모드", photoTitleShadow);
                GUI.Label(new Rect(40, 26, 220, 40), "사진 모드", photoTitle);
            }
            ScreenArt(PhotoScreen, "i111", "photo_tape", new Rect(393, 523, 431, 146));
            ScreenLabel(PhotoScreen, "t113", new Rect(416, 562, 390, 65), cameraReleased ? "게임 화면을 클릭해\n카메라 조작 재개"
                : "마우스: 회전   휠: 확대·축소   \nF2: 사진 찰칵   Esc: 나가기", photoHelp);
            if (Now < noticeUntil) DrawHint(new Rect(241, 461, 798, 48), notice);
        }
    }
}
