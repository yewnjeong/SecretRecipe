using UnityEngine;
using UnityEngine.InputSystem;

namespace BreadPrototype
{
    // Restart, the three naming screens and the photo-mode overlay, laid out in the UI layout editor
    // (UI_Editor/layout.json screens "처음부터 다시", "이름 정하기 (나)/(가게)", "펫 이름 짓기", "사진 모드").
    // The tape buttons and the name field are part of each panel's art; the code draws the words on top.
    public sealed partial class BreadAdventure
    {
        private static readonly Color MenuDim = new(40 / 255f, 28 / 255f, 36 / 255f, .35f), PhotoCream = C("#FFF2DA");

        [System.NonSerialized] private GUIStyle menuHeading, menuBody, menuTape, menuTapeHover, nameHeading, nameBody, nameFieldLabel, nameTyped, nameCounter, photoTitle, photoTitleShadow, photoHelp;

        private void SetupMenuStyles()
        {
            Font bold = Resources.Load<Font>("Fonts/Gaegu-Bold"), regular = Resources.Load<Font>("Fonts/Gaegu-Regular");
            if (bold == null) bold = koreanFont;
            if (regular == null) regular = bold;
            menuHeading = HudStyle(bold, 30, TextAnchor.MiddleCenter, HudInk);
            menuBody = HudStyle(regular, 22, TextAnchor.MiddleCenter, HudInk);
            menuTape = HudStyle(bold, 20, TextAnchor.MiddleCenter, HudInk);
            menuTapeHover = HudStyle(bold, 20, TextAnchor.MiddleCenter, ContinueInk);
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
            // Cream title straight on the scene, with a soft shadow so it reads on bright skies too.
            GUI.Label(new Rect(42, 28, 220, 40), "사진 모드", photoTitleShadow);
            GUI.Label(new Rect(40, 26, 220, 40), "사진 모드", photoTitle);
            Art("photo_tape", new Rect(393, 523, 431, 146));
            GUI.Label(new Rect(416, 562, 390, 65), cameraReleased ? "게임 화면을 클릭해\n카메라 조작 재개"
                : "마우스: 회전   휠: 확대·축소   \nF2: 사진 찰칵   Esc: 나가기", photoHelp);
            if (Now < noticeUntil)
            {
                Panel(new Rect(381, 460, 518, 50));
                Label(394, 466, 492, 38, notice, centeredStyle);
            }
        }
    }
}
