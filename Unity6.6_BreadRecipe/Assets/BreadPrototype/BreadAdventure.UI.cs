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
        [System.NonSerialized] private GUIStyle titleStyle, textStyle, smallStyle, buttonStyle, centeredStyle;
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

        private void OnGUI()
        {
            if (hero == null || Event.current.type != EventType.Repaint) return;
            if (titleStyle == null) SetupUI();
            float scale = Mathf.Min(Screen.width / CanvasWidth, Screen.height / CanvasHeight);
            Vector2 padding = new((Screen.width - CanvasWidth * scale) * .5f, (Screen.height - CanvasHeight * scale) * .5f);
            Vector2 screenPointer = Mouse.current?.position.ReadValue() ?? Vector2.negativeInfinity;
            pointer = (new Vector2(screenPointer.x, Screen.height - screenPointer.y) - padding) / scale;
            GUI.matrix = Matrix4x4.TRS(padding, Quaternion.identity, new Vector3(scale, scale, 1));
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
            }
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

        private void NameField(Rect rect, int index, string caption, float scale, Vector2 padding)
        {
            bool focused = nameField == index;
            if (pointerDown && rect.Contains(pointer)) nameField = index;
            Label(rect.x, rect.y - 30, rect.width, 26, caption, smallStyle);
            Fill(rect, focused ? Color.white : C("#F6E8D2"));
            Fill(new Rect(rect.x, rect.yMax - 3, rect.width, 3), focused ? Gold : C("#DED3C3"));
            string shown = nameInputs[index] + (focused ? imeComposition : "");
            bool caret = focused && Mathf.Repeat(Now, 1) < .55f;
            Label(rect.x + 16, rect.y, rect.width - 32, rect.height, shown + (caret ? "|" : ""), textStyle);
            if (shown.Length == 0 && !focused)
                Label(rect.x + 16, rect.y, rect.width - 32, rect.height, $"최대 {NameLimit}글자", smallStyle);
            if (focused)
                Keyboard.current?.SetIMECursorPosition(padding + new Vector2(rect.x + 16, rect.yMax) * scale);
        }

        private void DrawPetNaming(float scale, Vector2 padding)
        {
            string kind = petCandidate >= 0 ? PetKinds[petCandidate] : "식물 친구";
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), new Color(.2f, .14f, .18f, .4f));
            Panel(new Rect(330, 190, 620, 340));
            Label(366, 212, 550, 50, "새 친구가 생겼어요!", titleStyle);
            Label(366, 264, 550, 52, $"빵 냄새를 따라온 {Josa(kind, "이", "가")} 곁에 머물고 싶어 해요. 이름을 지어 주세요.", smallStyle);
            NameField(new Rect(366, 370, 548, 54), 0, kind + " 이름", scale, padding);
            GUI.enabled = nameInputs[0].Trim().Length > 0;
            if (Button(new Rect(734, 464, 180, 46), "이름 짓기", Gold)) ConfirmPetName();
            GUI.enabled = true;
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
            GUI.Label(rect, text, buttonStyle);
            return Clicked(rect, hovered);
        }

        // A click counts only when press and release both land on the same control in the same screen.
        private bool Clicked(Rect rect, bool hovered)
        {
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
            return true;
        }

        private void Label(float x, float y, float w, float h, string text, GUIStyle style)
            => GUI.Label(new Rect(x,y,w,h), text, style);

        private string Objective()
        {
            if (!progress.prologue) return $"{HomeName} 연습 작업대에 놓인 편지를 읽어요.";
            if (Infiltration && progress.publicVisit) return "손님으로 입장했어요. 매장을 둘러볼 수 있어요.";
            if (Finished) return Josa(HomeName, "이", "가") + " 문을 열었어요. 마을을 자유롭게 둘러보세요.";
            if (progress.quest == 7 && progress.pending == 7) return "작업대에서 별꽃빵을 진열해 가게 문을 열어요.";
            if (OnMission)
            {
                if (progress.fieldBake) return "빵을 완성했어요. 들키지 않게 빠져나가요.";
                return $"들키지 않고 비법을 알아내요.  쪽지 {ClueCount()} / {RequiredClues}";
            }
            if (progress.pending >= 0 && progress.quest != 7)
                return $"완성한 {Recipes[progress.pending].Name}을 의뢰인에게 전달해요.";
            if (progress.accepted) return $"{RoomName(Current.Kitchen)}의 작업대에서 {Current.Name} 만들기";
            return string.Format(Targets[progress.quest], HomeName);
        }

        private void DrawExplore(float scale, Vector2 padding)
        {
            DrawQuestCard();
            if (Button(new Rect(1072,24,184,42),"가방·도감   [Tab]",Paper) && mode == ScreenMode.Explore)
                mode = notebookPage;
            Label(26,667,820,33,"WASD  이동   Shift  천천히   Ctrl  달리기   E  상호작용   Tab  가방·도감   F2  사진   Esc  메뉴",smallStyle);
            if (mode == ScreenMode.Explore)
            {
                Panel(new Rect(851,652,405,42));
                string cameraHelp = cameraReleased ? "게임 화면을 클릭해 시점 조작 재개" : "마우스  시점 회전   Esc  메뉴";
                Label(867,657,371,31,cameraHelp,smallStyle);
            }
            if (Now < noticeUntil)
            {
                Panel(new Rect(381,583,518,50));
                Label(394,589,492,38,notice,centeredStyle);
            }
            if (OnMission)
            {
                int count = watches[1].Body != null ? 2 : 1;
                Panel(new Rect(984,83,272,40+count*43));
                Label(1000,88,240,25,hiding == 1 ? "숨는 중 · E로 나오기" : Sneaking ? "살금살금 이동 중" : "Shift · 살금살금",smallStyle);
                for (int i = 0; i < count; i++)
                {
                    Watch watch = watches[i];
                    int y = 115 + i*43;
                    string state = watch.Chasing ? (watch.Lost > .35f ? "수색 중" : "추격 중!") : watch.Suspicion > 0 ? "의심 중" : "순찰 중";
                    Label(1000,y,240,25,$"순찰 {i+1}  ·  {state}",smallStyle);
                    Fill(new Rect(1000,y+27,240,6),C("#D9C5BA"));
                    Fill(new Rect(1000,y+27,240*Mathf.Clamp01(watch.Suspicion/DetectionThreshold),6),watch.Chasing ? Rose : Gold);
                }
            }
            else if (room == Room.Village)
            {
                Panel(new Rect(984,83,272,67));
                Label(999,88,243,25,$"코인 {Coins}   ·   시식 빵 {progress.samples}",smallStyle);
                Label(999,115,243,25,$"마을 호감도 {progress.goodwill}",smallStyle);
            }
            if (mode != ScreenMode.Explore) return;
            Spot nearest = Nearest();
            foreach (Spot spot in spots)
            {
                if (spot.Clue != 0 && (progress.clues & spot.Clue) != 0) continue;
                if (spot != nearest && (room != Room.Village ? spot.Text != "작업대" :
                    spot.Text == "좁은 틈으로 들어가기" || spot.Text.StartsWith("빵 나눠 주기") || spot.Text == "빵 미끼 놓기" ||
                    (spot.Text == "분실물 줍기" &&
                    (hero.position-spot.Position).sqrMagnitude > 25))) continue;
                Vector3 anchor = spot.Position + Vector3.up * (room == Room.Village ? .9f : 1.25f);
                // Other village labels only show nearby and when nothing stands between the camera and them.
                if (spot != nearest && room == Room.Village &&
                    ((hero.position - spot.Position).sqrMagnitude > LabelRange * LabelRange || !LabelInSight(anchor))) continue;
                Vector3 world = view.WorldToScreenPoint(anchor);
                float x = (world.x - padding.x) / scale, y = (Screen.height - world.y - padding.y) / scale;
                if (world.z <= 0 || x < 76 || x > 1204 || y < 150 || y > 575) continue;
                string text = spot == nearest ? "E   " + (hiding == 1 ? "찬장에서 나오기" : spot.Text) : spot.Text;
                float width = Mathf.Clamp(text.Length * 16 + 22, 85, 240);
                Fill(new Rect(x-width/2,y-16,width,32), spot == nearest ? Gold : Paper);
                Label(x-width/2,y-16,width,32,text,centeredStyle);
            }
            if (nearest != null)
                Label(321,634,638,33,"[E]  " + (hiding == 1 ? "찬장에서 나오기" : nearest.Text),centeredStyle);
        }

        private const float LabelRange = 12;

        // True when no scene collider blocks the view from the camera to the label (the spot's own character may).
        private bool LabelInSight(Vector3 point)
        {
            Vector3 from = view.transform.position, delta = point - from;
            float distance = delta.magnitude;
            return !Physics.Raycast(from, delta / distance, out RaycastHit hit, distance, CameraBlockers, QueryTriggerInteraction.Ignore)
                || hit.distance > distance - 1.2f;
        }

        private void DrawDaily()
        {
            Panel(new Rect(230,163,820,399));
            Label(263,183,755,54,"대굴의 오늘 의뢰",titleStyle);
            Label(263,248,755,49,DailyNames[progress.dailyKind],textStyle);
            Label(263,301,755,70,DailyHints[progress.dailyKind],smallStyle);
            string status = progress.dailyState == 2 ? "오늘 의뢰 완료. 다음 날 새 부탁이 열려요."
                : $"진행 {DailyProgress} / {DailyGoals[progress.dailyKind]}   ·   보상 5코인";
            Label(263,380,755,42,status,textStyle);
            GUI.enabled = progress.dailyState == 0 ||
                (progress.dailyState == 1 && DailyProgress >= DailyGoals[progress.dailyKind]);
            if (Button(new Rect(263,467,327,43),progress.dailyState == 0 ? "오늘 의뢰 받기" : "보상 받기",Gold))
                AdvanceDaily();
            GUI.enabled = true;
            if (Button(new Rect(874,467,140,43),"닫기",Mint)) CloseOverlay();
        }

        private void DrawNoticeBoard()
        {
            Panel(new Rect(230,166,820,388));
            Label(263,183,720,54,"광장 게시판",titleStyle);
            bool chairs = progress.errand == ChairErrand;
            string task = progress.errand == ErrandsDone ? "마을 의뢰 모두 완료 · 도와줘서 고마워요!"
                : progress.errand == 0 ? "분실물 찾기 1 · 서쪽 골목에 떨어진 진저브레드 쿠키를 찾아 주세요."
                : chairs ? $"광장 정리 · 쓰러진 의자를 세워 주세요.  ({ChairCount - ChairsLeft}/{ChairCount})"
                : $"분실물 찾기 {progress.errand} · {Errands[progress.errand-1]}";
            Label(263,249,751,54,task,textStyle);
            string reward = chairs ? "의자를 모두 세우고 알려 주면 6코인을 받아요." : "물건을 돌려주고 6코인을 받아요.";
            string pending = chairs ? "의자를 모두 세우면 이 게시판으로 돌아오세요." : "물건을 찾으면 이 게시판으로 돌아오세요.";
            Label(263,306,751,60,CanAdvanceErrand && progress.errand > 0 ? reward : pending,smallStyle);
            string hint = "마을 안내 · 덜컹상회는 중앙 가로수길을 따라 동쪽으로 가면 나와요.";
            Label(263,372,751,55,hint,smallStyle);
            GUI.enabled = CanAdvanceErrand;
            if (Button(new Rect(263,470,345,42),progress.errand == 0 ? "의뢰 받기" : chairs ? "정리 다 했어요" : "물건 돌려주기",Gold))
                AdvanceVillageErrand();
            GUI.enabled = true;
            if (Button(new Rect(873,470,141,42),"닫기",Mint)) CloseOverlay();
        }

        private void DrawVillageShop()
        {
            Panel(new Rect(230,137,820,449));
            Label(263,156,573,57,"덜컹상회",titleStyle);
            Label(842,164,175,42,$"코인  {Coins}",textStyle);
            string[] names = { "딸기색 스카프", HomeName + " 꽃화분", "펫 간식", "빵 미끼 접시" };
            for (int i = 0; i < names.Length; i++)
            {
                // Decorations (scarf, planter) aren't made yet.
                bool comingSoon = i is 0 or 1;
                bool owned = i != 2 && (progress.purchases & (1 << i)) != 0;
                bool locked = i == 2 && progress.errand != ErrandsDone;
                int y = 219 + i * 52;
                Label(265,y,480,45,names[i],textStyle);
                GUI.enabled = !comingSoon && !owned && !locked && Coins >= ShopPrices[i];
                string price = comingSoon ? "Coming Soon" : owned ? "구매 완료" : locked ? "펫과 만난 뒤 해금" : $"{ShopPrices[i]}코인에 구매";
                if (Button(new Rect(758,y,255,44),price,Gold))
                    BuyVillageItem(i);
                GUI.enabled = true;
            }
            Label(265,438,460,58,$"간식 {progress.treats}개 · {PetName}에게 준 간식 {progress.treatsFed}개",smallStyle);
            GUI.enabled = companion != null && progress.treats > 0;
            if (Button(new Rect(758,437,255,44),PetName + "에게 간식 주기",Mint)) FeedCompanion();
            GUI.enabled = true;
            if (Button(new Rect(873,519,140,40),"닫기",Mint)) CloseOverlay();
        }

        private ScreenMode notebookPage = ScreenMode.Bag;

        private static readonly ScreenMode[] NotebookPages = { ScreenMode.Bag, ScreenMode.Book, ScreenMode.Album };
        private static readonly string[] NotebookTitles = { "가방", "레시피 도감", "앨범" };

        private void TurnNotebookPage(ScreenMode page)
        {
            notebookPage = page;
            mode = page;
            albumSelected = null;
        }

        private void TurnNotebookPage(int step)
        {
            int index = System.Array.IndexOf(NotebookPages, mode);
            TurnNotebookPage(NotebookPages[(index + step + NotebookPages.Length) % NotebookPages.Length]);
        }

        // Shared frame for the bag, recipe-book and album pages, with page tabs at the top.
        private void DrawNotebook()
        {
            Panel(new Rect(160,55,960,610));
            float x = 196;
            for (int i = 0; i < NotebookPages.Length; i++)
            {
                bool open = mode == NotebookPages[i];
                float width = NotebookTitles[i].Length * 22 + 60;
                if (Button(new Rect(x,74,width,44),NotebookTitles[i],open ? Gold : C("#EADBC6")) && !open) TurnNotebookPage(NotebookPages[i]);
                x += width + 8;
            }
            Label(x + 16,80,300,32,"←  →  페이지 넘기기",smallStyle);
            if (Button(new Rect(954,78,130,38),"닫기  [Tab]",Mint)) CloseOverlay();
            Fill(new Rect(196,126,888,2),C("#E4D3BC"));
        }

        private void DrawBag()
        {
            DrawNotebook();
            // Outfits aren't made yet.
            Label(196,144,400,40,"옷",textStyle);
            Label(196,186,400,38,"Coming Soon",smallStyle);
            Label(196,300,400,40,"가진 것",textStyle);
            Label(196,342,400,34,$"시식용 빵 {progress.samples}개",smallStyle);
            Label(196,374,400,34,$"펫 간식 {progress.treats}개",smallStyle);
            if (HasBaitDish) Label(196,406,400,34,"빵 미끼 접시 · 식물 친구 앞에서 E로 사용",smallStyle);

            const float x = 640, w = 444;
            Label(x,144,w,40,"펫",textStyle);
            float y = 190;
            if (progress.pets == 0)
                Label(x,y,w,60,"아직 함께하는 펫이 없어요. 마을의 식물 친구에게 빵을 나눠 줘 보세요.",smallStyle);
            for (int i = 0; i < PetKinds.Length; i++)
            {
                if ((progress.pets & (1 << i)) == 0) continue;
                float fullness = progress.petFullness[i];
                Label(x,y,w,30,$"{progress.petNames[i]} · {PetKinds[i]}   배부름 {Mathf.CeilToInt(fullness)}%",smallStyle);
                Fill(new Rect(x,y+31,w,8),C("#D9C5BA"));
                Fill(new Rect(x,y+31,w*fullness/100,8),fullness < HungryLevel ? Rose : Mint);
                GUI.enabled = progress.treats > 0 && fullness < 100;
                if (Button(new Rect(x,y+50,140,38),"간식 주기",Gold)) FeedPet(i,true);
                GUI.enabled = progress.samples > 0 && fullness < 100;
                if (Button(new Rect(x+150,y+50,140,38),"빵 주기",Gold)) FeedPet(i,false);
                GUI.enabled = progress.activePet != i;
                if (Button(new Rect(x+300,y+50,144,38),progress.activePet == i ? "산책 중" : "함께 걷기",Mint)) SetActivePet(i);
                GUI.enabled = true;
                y += 112;
            }
        }

        private void DrawStorage()
        {
            Panel(new Rect(22,188,410,332));
            // Decorations aren't made yet.
            Label(46,208,355,50,"꾸미기 수납장",titleStyle);
            Label(46,276,355,48,"Coming Soon",textStyle);
            if (Button(new Rect(278,447,123,39),"닫기",Mint)) CloseOverlay();
        }

        private void DrawDialogue()
        {
            Panel(new Rect(275,463,730,178));
            Label(300,474,680,111,dialogue,textStyle);
            if (Button(new Rect(818,588,160,36),"계속   [E]",Gold)) CloseOverlay();
        }

        private void DrawBook()
        {
            DrawNotebook();
            for (int i = 0; i < Recipes.Length; i++)
            {
                bool known = (progress.learned & (1 << i)) != 0;
                int technique = System.Array.IndexOf(BasicRecipes, i);
                float x = i < 4 ? 196 : 656;
                float y = 150 + i % 4 * 67;
                Fill(new Rect(x,y,426,54), known ? Mint : C("#EEDFC8"));
                Label(x+12,y,402,29,known ? Recipes[i].Name : $"{i+1:00}  ·  (?)",textStyle);
                if (known) Label(x+12,y+28,402,23,technique >= 0 ? Techniques[technique] : "창작 레시피 완성",smallStyle);
            }
            Label(196,433,824,38,"실패작 컬렉션",textStyle);
            for (int i = 0; i < FailedBreads.Length; i++)
            {
                bool known = (progress.failures & (1 << i)) != 0;
                float x = 196 + i * 302;
                Fill(new Rect(x,478,282,60), known ? C("#EBD0D8") : C("#EEDFC8"));
                Label(x,478,282,60,known ? FailedBreads[i] : "미발견",centeredStyle);
            }
            Label(196,565,860,46,"창작할 때는 도감에서 배운 제조법을 골라요.",smallStyle);
        }

        private void DrawPractice()
        {
            Panel(new Rect(230,126,820,466));
            Label(261,147,680,49,"연습 작업대",titleStyle);
            Label(261,202,742,44,"배운 빵을 다시 만들고 레시피별 성공 횟수를 기록해요.",smallStyle);
            for (int i = 0; i < Recipes.Length; i++)
            {
                bool known = (progress.learned & (1 << i)) != 0;
                GUI.enabled = known;
                string label = known ? $"{Recipes[i].Name}  ·  성공 {progress.practiceSuccesses[i]}회" : "(?)";
                bool selected = Button(new Rect(262 + i/4*386,255 + i%4*62,365,48),label,Gold);
                GUI.enabled = true;
                if (selected) { StartPractice(i); return; }
            }
            if (Button(new Rect(866,522,146,42),"닫기",Mint)) CloseOverlay();
        }

        private void StartFoldLesson()
        {
            puzzleIndex = 0;
            feedback = "";
            shapeStart = null;
            foldPinX = 625;
            foldPressure = foldRolled = 0;
        }

        private void DrawEnding()
        {
            float elapsed = Now-endingTime;
            string heading = elapsed < 6 ? "갓 구운 별꽃빵" : elapsed < 12 ? "첫 번째 빵을 진열했어요" : PlayerName + "의 첫 번째 걸작!";
            Panel(new Rect(327,522,626,126));
            Label(348,533,584,53,heading,titleStyle);
            Label(348,590,584,42,elapsed < 12 ? "폭신한 반죽 · 버터 결 · 딸기 필링 · 바삭한 별" : HomeName + "  ·  오늘부터 영업합니다",smallStyle);
            if (Button(new Rect(1120,24,136,38),"건너뛰기",Paper)) EndCredits();
        }
    }
}
