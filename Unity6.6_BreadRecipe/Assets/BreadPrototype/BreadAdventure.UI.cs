using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace BreadPrototype
{
    public sealed partial class BreadAdventure
    {
        private const float CanvasWidth = 1280, CanvasHeight = 720;
        private static readonly Color Paper = C("#FFF2DA"), Muted = C("#735C65"), Plum = C("#523C55");
        private static readonly Color Gold = C("#E7AF5E"), Mint = C("#BBD4AD"), Rose = C("#C96861");
        // Never serialized: GUIStyles restored by a script reload ignore font, size and alignment.
        [System.NonSerialized] private GUIStyle titleStyle, textStyle, smallStyle, buttonStyle, centeredStyle, promptStyle;
        private Vector2 pointer;
        private bool pointerDown, pointerUp, timingPressed;
        private Rect? pressedButton;
        private ScreenMode pressedMode;
        private Step pressedStep;
        private static readonly string[] StepNames = { "재료", "반죽", "성형", "기술", "오븐", "완성" };
        // Cafe fold lesson: puzzleIndex is the stage (0 butter, 1 left flap, 2 right flap, 3-4 rolling, 5 done).
        private float foldPinX, foldPressure, foldRolled, foldDoneAt;

        private void SetupUI()
        {
            koreanFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 24);
            titleStyle = Style(32, Ink, FontStyle.Bold);
            textStyle = Style(20, Ink);
            smallStyle = Style(15, Muted);
            centeredStyle = Style(17, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
            promptStyle = Style(26, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
            buttonStyle = Style(18, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
        }

        private GUIStyle Style(int size, Color color, FontStyle weight = FontStyle.Normal, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                font = koreanFont ?? GUI.skin.font,
                fontSize = size,
                fontStyle = weight,
                alignment = align,
                wordWrap = true
            };
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            style.focused.textColor = color;
            return style;
        }

        public enum TrailerHudMode { Shown, DialogueOnly, Hidden }
        // Set by TrailerDirector while recording the trailer; the game itself never changes it.
        public static TrailerHudMode TrailerHud = TrailerHudMode.Shown;
        internal Transform Hero => hero;
        internal Camera View => view;
        internal void TrailerCutaway(Vector3 cameraPosition, bool cutaway) => UpdateCameraWalls(cameraPosition, cutaway);

        private void OnGUI()
        {
            if (hero == null || Event.current.type != EventType.Repaint) return;
            if (TrailerHud == TrailerHudMode.Hidden) return;
            if (titleStyle == null) SetupUI();
            float scale = Mathf.Min(Screen.width / CanvasWidth, Screen.height / CanvasHeight);
            Vector2 padding = new((Screen.width - CanvasWidth * scale) * .5f, (Screen.height - CanvasHeight * scale) * .5f);
            Vector2 screenPointer = Mouse.current?.position.ReadValue() ?? Vector2.negativeInfinity;
            pointer = (new Vector2(screenPointer.x, Screen.height - screenPointer.y) - padding) / scale;
#if UNITY_EDITOR
            AutoplayGUI();
#endif
            GUI.matrix = Matrix4x4.TRS(padding, Quaternion.identity, new Vector3(scale, scale, 1));
            fxCanvasMatrix = GUI.matrix;
            if (TrailerHud == TrailerHudMode.DialogueOnly)
            {
                if (mode == ScreenMode.Dialogue) DrawDialogue();
                pointerDown = pointerUp = timingPressed = false;
                return;
            }
            switch (mode)
            {
                case ScreenMode.Explore: DrawExplore(scale, padding); break;
                case ScreenMode.Dialogue: DrawExplore(scale, padding); DrawDialogue(); break;
                case ScreenMode.Book: DrawBook(); break;
                case ScreenMode.Puzzle: DrawPuzzle(); break;
                case ScreenMode.Baking: DrawBake(); break;
                case ScreenMode.Ending: DrawEnding(); break;
                case ScreenMode.NoticeBoard: DrawNoticeBoard(); break;
                case ScreenMode.Shop: DrawVillageShop(); break;
                case ScreenMode.Stall: DrawStall(); break;
                case ScreenMode.Practice: DrawPractice(); break;
                case ScreenMode.Pause: DrawPause(); break;
                case ScreenMode.Restart: DrawRestart(); break;
                case ScreenMode.Daily: DrawDaily(); break;
                case ScreenMode.Bag: DrawBag(); break;
                case ScreenMode.Storage: DrawStorage(); break;
                case ScreenMode.Naming: DrawNaming(scale, padding); break;
                case ScreenMode.PetNaming: DrawPetNaming(scale, padding); break;
                case ScreenMode.Stamp: DrawStampGame(); break;
                case ScreenMode.Photo: DrawPhotoMode(); break;
                case ScreenMode.Album: DrawAlbum(); break;
                case ScreenMode.Title: DrawTitle(scale, padding); break;
            }
            DrawUiFx();
            DrawTransition();
            pointerDown = pointerUp = timingPressed = false;
        }

        private void CaptureUIInput()
        {
            var mouse = Mouse.current;
            pointerDown = mouse?.leftButton.wasPressedThisFrame == true;
            pointerUp = mouse?.leftButton.wasReleasedThisFrame == true;
            timingPressed = Keyboard.current?.spaceKey.wasPressedThisFrame == true;
            if (pointerDown) pressedButton = null;
        }

        // Text entry goes through the Input System so the Korean IME works; OnGUI only paints.
        private readonly string[] nameInputs = { "", "" };
        private int nameField, petCandidate = -1, backspaceHandledFrame = -1;
        private string imeComposition = "";
        private bool textInputActive, composedLastFrame, submitName;

        private void BeginTextInput(params string[] initial)
        {
            for (int i = 0; i < nameInputs.Length; i++)
                nameInputs[i] = i < initial.Length ? initial[i] ?? "" : "";
            nameField = 0;
            imeComposition = "";
            submitName = false;
            Keyboard keyboard = Keyboard.current;
            if (textInputActive || keyboard == null) return;
            keyboard.onTextInput += OnTextInput;
            keyboard.onIMECompositionChange += OnIMEComposition;
            keyboard.SetIMEEnabled(true);
            textInputActive = true;
        }

        private void EndTextInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (!textInputActive || keyboard == null) { textInputActive = false; return; }
            keyboard.onTextInput -= OnTextInput;
            keyboard.onIMECompositionChange -= OnIMEComposition;
            keyboard.SetIMEEnabled(false);
            textInputActive = false;
            imeComposition = "";
        }

        private void OnIMEComposition(IMECompositionString composition) => imeComposition = composition.ToString();

        private void OnTextInput(char character)
        {
            if (mode is not (ScreenMode.Naming or ScreenMode.PetNaming)) return;
            string text = nameInputs[nameField];
            if (character == '\b')
            {
                backspaceHandledFrame = Time.frameCount;
                if (text.Length > 0) nameInputs[nameField] = text[..^1];
                return;
            }
            if (character is '\r' or '\n') { submitName = true; return; }
            if (char.IsControl(character) || char.IsSurrogate(character) || text.Length >= NameLimit) return;
            nameInputs[nameField] = text + character;
        }

        private void UpdateNameInput(Keyboard keys)
        {
            bool composing = imeComposition.Length > 0;
            if (keys != null && !composing && !composedLastFrame)
            {
                // Some keyboards report backspace only as a key press, not as a text character.
                if (keys.backspaceKey.wasPressedThisFrame && backspaceHandledFrame != Time.frameCount && nameInputs[nameField].Length > 0)
                    nameInputs[nameField] = nameInputs[nameField][..^1];
                if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) submitName = true;
            }
            composedLastFrame = composing;
            if (!submitName) return;
            submitName = false;
            if (mode == ScreenMode.Naming) ConfirmNaming();
            else ConfirmPetName();
        }

        private void ConfirmPetName()
        {
            string name = nameInputs[0].Trim();
            if (name.Length == 0 || petCandidate < 0) return;
            EndTextInput();
            mode = ScreenMode.Explore;
            AdoptPet(petCandidate, name);
            petCandidate = -1;
        }

        private static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static void Panel(Rect rect)
        {
            Fill(new Rect(rect.x + 4, rect.y + 5, rect.width, rect.height), new Color(.15f,.09f,.14f,.25f));
            Fill(rect, Paper);
            Fill(new Rect(rect.x, rect.y, rect.width, 4), Gold);
        }

        private bool Button(Rect rect, string text, Color color)
        {
            Color background = GUI.enabled ? color : C("#DED3C3");
            bool hovered = GUI.enabled && rect.Contains(pointer);
            if (hovered) background = Color.Lerp(background, Color.white, .24f);
            Fill(rect, background);
            FitText(rect, text, buttonStyle);
            return Clicked(rect, hovered);
        }

        // A click counts only when press and release both land on the same control in the same screen.
        private bool Clicked(Rect rect, bool hovered)
        {
            HoverSound(rect, hovered);
            if (!hovered) return false;
            if (pointerDown)
            {
                pressedButton = rect;
                pressedMode = mode;
                pressedStep = step;
                pointerDown = false;
            }
            if (!pointerUp || pressedButton != rect || pressedMode != mode || (mode == ScreenMode.Baking && pressedStep != step))
                return false;
            pointerUp = false;
            pressedButton = null;
            Sfx("ui_click");
            return true;
        }

        private void Label(float x, float y, float w, float h, string text, GUIStyle style)
            => FitText(new Rect(x,y,w,h), text, style);

        private string Objective()
        {
            if (!progress.prologue) return $"{HomeName} 연습테이블에 놓인 편지를 읽어요.";
            if (Infiltration && progress.publicVisit) return "손님으로 입장했어요. 매장을 둘러볼 수 있어요.";
            if (Finished) return Josa(HomeName, "이", "가") + " 문을 열었어요. 마을을 자유롭게 둘러보세요.";
            if (progress.quest == 7 && progress.pending == 7) return "작업대에서 별꽃빵을 진열해 가게 문을 열어요.";
            if (OnMission)
            {
                if (progress.fieldBake) return "빵을 완성했어요. 들키지 않게 빠져나가요.";
                return SneakStep(true);
            }
            if (progress.pending >= 0 && progress.quest != 7)
                return $"완성한 {Recipes[progress.pending].Name}을 의뢰인에게 전달해요.";
            // A break-in recipe shows the same next step from anywhere (the village, home, another shop).
            if (progress.accepted && Current.Kitchen is Room.Baguette or Room.Dessert) return SneakStep(false);
            if (progress.accepted) return $"{RoomName(Current.Kitchen)}의 작업대에서 {Current.Name} 만들기";
            return string.Format(Targets[progress.quest], HomeName);
        }

        // The break-in steps in the order the workbench asks for (그믐화덕 and 비밀정원 alike):
        // sneak in and find the notes → throw them in the bin → eat the tasting bread → bake at the workbench.
        // Inside the shop the place is implied; elsewhere the card names it and how to get in.
        private string SneakStep(bool inside)
        {
            Room kitchen = Current.Kitchen;
            string shop = RoomName(kitchen);
            int need = kitchen == Room.Baguette ? 2 : 3, have = 0;
            for (int i = 0; i < need; i++) have += (progress.clues >> i) & 1;
            if (have < need)
                return inside ? $"들키지 않고 비법 쪽지를 찾아요.  쪽지 {have} / {need}"
                    : $"{shop} {(kitchen == Room.Dessert ? "탑 창문" : "책장")}으로 몰래 들어가 쪽지를 찾아요.  쪽지 {have} / {need}";
            if (!progress.evidenceDisposed) return inside ? "모은 쪽지를 휴지통에 몰래 버려요." : $"{shop}에 몰래 들어가 쪽지를 휴지통에 버려요.";
            if (!progress.sampleStolen) return inside ? "시식용 빵을 찾아서 먹어봐요." : $"{shop}에 몰래 들어가 시식용 빵을 찾아 먹어봐요.";
            return inside ? $"작업대에서 {Current.Name} 만들기" : $"{shop}에 몰래 들어가 작업대에서 {Current.Name} 만들기";
        }

        // Layout from the UI editor's "탐험 HUD" screen: the quest panel (with coins and goodwill on its tab)
        // and the [E] prompt. Tab still opens the bag; the key list and bag button were dropped from the screen.
        private void DrawExplore(float scale, Vector2 padding)
        {
            DrawQuestCard(); // carries the day and its time-of-day icon
            DrawCustomerBubble(scale, padding); // the 판매대 customer's "?" and lines over their head
            if (mode == ScreenMode.Explore && cameraReleased)
                DrawHint(new Rect(851,652,405,42),"게임 화면을 클릭해 시점 조작 재개");
            // Sits above the [E] prompt (y 590) so the two never overlap.
            if (Now < noticeUntil) DrawHint(new Rect(241,534,798,48),notice);
            if (mode != ScreenMode.Explore) return;
            // Only the bottom prompt names what E does; nothing floats over the characters.
            Spot nearest = Nearest();
            if (nearest == null) return;
            if (hiding == 0 && nearest.HoldSeconds > 0)
            {
                DrawInteractPrompt("[E 꾹]  " + nearest.Text);
                float fill = heldSpot == nearest ? Mathf.Clamp01(held / nearest.HoldSeconds) : 0;
                Rect bar = new(540,642,200,10);
                Color tint = GUI.color;
                GUI.color = new Color(0,0,0,.35f);
                GUI.DrawTexture(bar,Texture2D.whiteTexture);
                GUI.color = C("#F6D46F");
                GUI.DrawTexture(new Rect(bar.x,bar.y,bar.width * fill,bar.height),Texture2D.whiteTexture);
                GUI.color = tint;
                return;
            }
            // Normalize legacy scene/prefab prompt text so old "찬장" labels never leak into the live HUD.
            string promptText = hiding == 1 ? (room == Room.Dessert ? "의자에서 일어나기" : "바구니에서 나오기") : nearest.Text;
            promptText = promptText.Replace("찬장에 숨기", "바구니에 숨기")
                .Replace("찬장에서 나오기", "바구니에서 나오기");
            DrawInteractPrompt("[E]  " + promptText);
        }


        private ScreenMode notebookPage = ScreenMode.Bag;

        private static readonly ScreenMode[] NotebookPages = { ScreenMode.Bag, ScreenMode.Book, ScreenMode.Album };
        private static readonly string[] NotebookTitles = { "가방", "레시피 도감", "앨범" };

        private void TurnNotebookPage(ScreenMode page)
        {
            notebookPage = page;
            mode = page;
            albumSelected = null;
            ResetBookPage();
        }

        private void TurnNotebookPage(int step)
        {
            int index = System.Array.IndexOf(NotebookPages, mode);
            TurnNotebookPage(NotebookPages[(index + step + NotebookPages.Length) % NotebookPages.Length]);
        }

        // Laid out in the UI layout editor (screen "꾸미기 수납장"). Decorations aren't made yet.
        private void DrawStorage()
        {
            if (menuHeading == null) SetupMenuStyles();
            ScreenArt(StorageScreen, "imx2n1hywpoo", "storage_panel", new Rect(107, 43, 390, 634));
            ScreenLabel(StorageScreen, "tmx2n8nndfvp", new Rect(200, 100, 201, 60), "꾸미기 리스트", menuHeading);
            ScreenLabel(StorageScreen, "tmx2nd0dldn3", new Rect(208, 276, 202, 129), "Coming \nsoon!", menuHeading);
            Rect button = ScreenArt(StorageScreen, "imx2nb489lza", "board_button", new Rect(188, 520, 225, 54));
            bool hovered = button.Contains(pointer);
            UiLayout.Layer caption = UiLayout.Find(StorageScreen, "tmx2nc2i9b3w");
            if (caption is { hidden: false })
            {
                // the hover colour wins over the editor's colour, like the other paper buttons
                string color = caption.color;
                if (hovered) caption.color = null;
                LayerLabel(caption.Rect, "닫기", hovered ? menuTapeHover : menuTape, caption, 1);
                caption.color = color;
            }
            else if (caption == null) FitText(new Rect(200, 520, 200, 50), "닫기", hovered ? menuTapeHover : menuTape);
            if (Clicked(button, hovered)) CloseOverlay();
        }

        private void DrawDialogue() => DrawSpeech();

        private void StartFoldLesson()
        {
            puzzleIndex = 0;
            feedback = "";
            shapeStart = null;
            foldPinX = 625;
            foldPressure = foldRolled = 0;
        }

        // The ending captions: large Gaegu lettering in the middle of the screen, no panel behind it; a soft brown
        // outline keeps it readable over the scene. Each caption fades in. Esc still skips (see Update).
        [System.NonSerialized] private GUIStyle endingTitle, endingSub;

        private void DrawEnding()
        {
            float elapsed = Now-endingTime;
            int phase = elapsed < 6 ? 0 : elapsed < 12 ? 1 : 2;
            string heading = phase == 0 ? "갓 구운 별꽃빵" : phase == 1 ? "첫 번째 빵을 진열했어요" : PlayerName + "의 첫 번째 걸작!";
            string line = phase < 2 ? "폭신한 반죽 · 버터 결 · 딸기 필링 · 바삭한 별" : HomeName + " · 오늘부터 영업합니다";
            if (endingTitle == null)
            {
                Font bold = Resources.Load<Font>("Fonts/Gaegu-Bold");
                endingTitle = new GUIStyle(GUI.skin.label) { font = bold, fontSize = 84, alignment = TextAnchor.MiddleCenter, wordWrap = true, clipping = TextClipping.Overflow };
                endingSub = new GUIStyle(endingTitle) { fontSize = 38 };
            }
            float alpha = Mathf.SmoothStep(0, 1, (elapsed - phase * 6) / .8f);
            OutlinedText(new Rect(90, 230, 1100, 120), heading, endingTitle, new Color(1, .97f, .88f, alpha), new Color(.36f, .22f, .14f, .85f * alpha), 3.5f);
            OutlinedText(new Rect(90, 350, 1100, 60), line, endingSub, new Color(1, .93f, .78f, alpha), new Color(.36f, .22f, .14f, .8f * alpha), 2.5f);
        }

        // Text with an outline drawn as copies around it, then the fill on top.
        private static void OutlinedText(Rect rect, string text, GUIStyle style, Color fill, Color outline, float width)
        {
            Color keep = style.normal.textColor;
            style.normal.textColor = outline;
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6;
                GUI.Label(new Rect(rect.x + Mathf.Cos(angle) * width, rect.y + Mathf.Sin(angle) * width + 1.5f, rect.width, rect.height), text, style);
            }
            style.normal.textColor = fill;
            GUI.Label(rect, text, style);
            style.normal.textColor = keep;
        }
    }
}
