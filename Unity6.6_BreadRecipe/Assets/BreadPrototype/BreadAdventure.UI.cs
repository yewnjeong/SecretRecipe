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
        private GUIStyle titleStyle, textStyle, smallStyle, buttonStyle, centeredStyle, stampKeyStyle;
        private Vector2 pointer;
        private bool pointerDown, pointerUp, timingPressed;
        private Rect? pressedButton;
        private ScreenMode pressedMode;
        private Step pressedStep;
        private static readonly string[] StepNames = { "재료", "반죽", "성형", "기술", "오븐", "완성" };
        private static readonly string[] FoldOptions = { "버터 올리기", "반죽 접기", "밀대로 펴기" };
        private static readonly int[] FoldOrder = { 0, 1, 2 };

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
                Label(rect.x + 16, rect.y, rect.width - 32, rect.height, "최대 8글자", smallStyle);
            if (focused)
                Keyboard.current?.SetIMECursorPosition(padding + new Vector2(rect.x + 16, rect.yMax) * scale);
        }

        private void DrawNaming(float scale, Vector2 padding)
        {
            bool shopStep = nameField == 1;
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), new Color(.2f, .14f, .18f, .55f));
            Panel(new Rect(290, 170, 700, 380));
            Label(330, 195, 620, 50, shopStep ? "와, " + nameInputs[0] + "! 좋은 이름이네요." : "반가워요! 이름이 뭐예요?", titleStyle);
            Label(330, 250, 620, 50, shopStep ? "이제 오래 비어 있던 이 빵집의 이름을 지어 볼까요?"
                : "오래 비어 있던 작은 빵집에 새 주인이 찾아왔어요.", smallStyle);
            NameField(new Rect(330, 350, 620, 54), nameField, shopStep ? "가게 이름" : "내 이름", scale, padding);
            Label(330, 422, 620, 30, "Enter  " + (shopStep ? "시작하기" : "다음"), smallStyle);
            GUI.enabled = nameInputs[nameField].Trim().Length > 0;
            if (Button(new Rect(770, 480, 180, 46), shopStep ? "시작하기" : "다음", Gold)) ConfirmNaming();
            GUI.enabled = true;
        }

        private void DrawStampGame()
        {
            Panel(new Rect(340,200,600,320));
            Label(372,220,540,50,"산책 도장 찍기",titleStyle);
            Label(372,272,540,34,"화면에 나온 순서대로 방향키(WASD)를 눌러 도장을 찍어요.",smallStyle);
            float width = 84, gap = 16, start = 640 - (stampSequence.Length*width + (stampSequence.Length-1)*gap)/2;
            for (int i = 0; i < stampSequence.Length; i++)
            {
                Rect key = new(start + i*(width+gap),330,width,84);
                Fill(key,i < stampProgress ? Mint : i == stampProgress ? Gold : C("#EADBC6"));
                GUI.Label(key,StampKeys[stampSequence[i]],stampKeyStyle ??= Style(40,Ink,FontStyle.Bold,TextAnchor.MiddleCenter));
            }
            Label(372,430,540,34,feedback,smallStyle);
            if (Button(new Rect(790,462,120,38),"그만두기",Mint)) CloseOverlay();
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
            Panel(new Rect(22,22,515,120));
            Label(42,33,470,28,RoomName(room) + "  /  " + (Finished ? "가게 오픈" : $"이야기 {progress.quest + 1:00} / 08"), smallStyle);
            Label(42,60,470,34,Finished ? HomeName : progress.prologue ? Current.Name : "첫 편지", titleStyle);
            Label(42,98,475,35,Objective(), smallStyle);
            if (Button(new Rect(1102,24,154,42),"도감   [Tab]",Paper) && mode == ScreenMode.Explore)
                mode = ScreenMode.Book;
            Label(26,667,790,33,"WASD / 방향키  이동     E  상호작용     Tab  도감     I  가방     Esc  메뉴",smallStyle);
            if (mode == ScreenMode.Explore)
            {
                Panel(new Rect(851,652,405,42));
                string cameraHelp = cameraReleased ? "게임 화면을 클릭해 시점 조작 재개" : "마우스  시점 회전   Esc  메뉴";
                if (room == Room.Village && HasBaitDish && !cameraReleased) cameraHelp += "   B  빵 미끼";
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
                    spot.Text == "좁은 틈으로 들어가기" || spot.Text.StartsWith("빵 나눠 주기") ||
                    (spot.Text == "분실물 줍기" &&
                    (hero.position-spot.Position).sqrMagnitude > 25))) continue;
                Vector3 world = view.WorldToScreenPoint(spot.Position + Vector3.up * (room == Room.Village ? .9f : 1.25f));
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
            string task = progress.errand == 4 ? "마을 의뢰 3건 완료 · 도와줘서 고마워요!"
                : progress.errand == 0 ? "분실물 찾기 1 · 서쪽 골목에 떨어진 장바구니를 찾아 주세요."
                : $"분실물 찾기 {progress.errand} · {Errands[progress.errand-1]}";
            Label(263,249,751,54,task,textStyle);
            Label(263,306,751,60,CanAdvanceErrand && progress.errand > 0
                ? "물건을 돌려주고 6코인을 받아요." : "물건을 찾으면 이 게시판으로 돌아오세요.",smallStyle);
            string hint = "마을 안내 · 덜컹상회는 중앙 가로수길을 따라 동쪽으로 가면 나와요.";
            Label(263,372,751,55,hint,smallStyle);
            GUI.enabled = CanAdvanceErrand;
            if (Button(new Rect(263,470,345,42),progress.errand == 0 ? "의뢰 받기" : "물건 돌려주기",Gold))
                AdvanceVillageErrand();
            GUI.enabled = true;
            if (Button(new Rect(873,470,141,42),"닫기",Mint)) CloseOverlay();
        }

        private void DrawVillageShop()
        {
            Panel(new Rect(230,137,820,449));
            Label(263,156,573,57,"덜컹상회",titleStyle);
            Label(842,164,175,42,$"코인  {Coins}",textStyle);
            string[] names = { "딸기색 스카프", HomeName + " 꽃화분", "펫 간식", "빵 미끼 접시  [B]" };
            for (int i = 0; i < names.Length; i++)
            {
                bool owned = i != 2 && (progress.purchases & (1 << i)) != 0;
                bool locked = i == 2 && progress.errand != 4;
                int y = 219 + i * 52;
                Label(265,y,480,45,names[i],textStyle);
                GUI.enabled = !owned && !locked && Coins >= ShopPrices[i];
                if (Button(new Rect(758,y,255,44),owned ? "구매 완료" : locked ? "펫과 만난 뒤 해금" : $"{ShopPrices[i]}코인에 구매",Gold))
                    BuyVillageItem(i);
                GUI.enabled = true;
            }
            Label(265,438,460,58,$"간식 {progress.treats}개 · {PetName}에게 준 간식 {progress.treatsFed}개",smallStyle);
            GUI.enabled = companion != null && progress.treats > 0;
            if (Button(new Rect(758,437,255,44),PetName + "에게 간식 주기",Mint)) FeedCompanion();
            GUI.enabled = true;
            if (Button(new Rect(873,519,140,40),"닫기",Mint)) CloseOverlay();
            Label(263,516,575,48,$"스카프는 가방에, 화분은 {HomeName} 수납장에 들어가요.",smallStyle);
        }

        private void DrawBag()
        {
            Panel(new Rect(22,60,410,620));
            Label(46,76,355,50,"가방",titleStyle);
            Label(46,136,355,38,OwnsScarf ? "딸기색 스카프" : "아직 구매한 옷이 없어요.",textStyle);
            if (OwnsScarf && Button(new Rect(46,180,355,42),progress.scarfEquipped ? "기본 스카프로 돌아가기" : "입어 보기",Gold))
                ToggleScarf();
            Label(46,236,355,34,$"시식용 빵 {progress.samples}개 · 펫 간식 {progress.treats}개",smallStyle);
            if (HasBaitDish) Label(46,266,355,33,"빵 미끼 접시 · 마을에서 B로 사용",smallStyle);
            Label(46,306,355,34,"펫",textStyle);
            int y = 344;
            if (progress.pets == 0)
                Label(46,y,355,60,"아직 함께하는 펫이 없어요. 마을의 식물 친구에게 빵을 나눠 줘 보세요.",smallStyle);
            for (int i = 0; i < PetKinds.Length; i++)
            {
                if ((progress.pets & (1 << i)) == 0) continue;
                float fullness = progress.petFullness[i];
                Label(46,y,355,30,$"{progress.petNames[i]} · {PetKinds[i]}   배부름 {Mathf.CeilToInt(fullness)}%",smallStyle);
                Fill(new Rect(46,y+31,355,8),C("#D9C5BA"));
                Fill(new Rect(46,y+31,355*fullness/100,8),fullness < HungryLevel ? Rose : Mint);
                GUI.enabled = progress.treats > 0 && fullness < 100;
                if (Button(new Rect(46,y+48,112,36),"간식 주기",Gold)) FeedPet(i,true);
                GUI.enabled = progress.samples > 0 && fullness < 100;
                if (Button(new Rect(166,y+48,112,36),"빵 주기",Gold)) FeedPet(i,false);
                GUI.enabled = progress.activePet != i;
                if (Button(new Rect(286,y+48,115,36),progress.activePet == i ? "산책 중" : "함께 걷기",Mint)) SetActivePet(i);
                GUI.enabled = true;
                y += 100;
            }
            if (Button(new Rect(278,628,123,39),"닫기 [I]",Mint)) CloseOverlay();
        }

        private void DrawStorage()
        {
            Panel(new Rect(22,188,410,332));
            Label(46,208,355,50,"꾸미기 수납장",titleStyle);
            Label(46,276,355,48,OwnsPlanter ? HomeName + " 꽃화분" : "덜컹상회에서 산 장식이 여기에 들어와요.",textStyle);
            if (OwnsPlanter && Button(new Rect(46,336,355,42),progress.planterPlaced ? "수납장에 넣기" : "꺼내서 놓기",Gold))
                ToggleHomeDecoration();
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
            Panel(new Rect(160,55,960,610));
            Label(196,76,670,55,"레시피 도감",titleStyle);
            if (Button(new Rect(974,84,110,36),"닫기",Mint)) CloseOverlay();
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

        private void DrawPause()
        {
            Panel(new Rect(413,224,454,272));
            Label(447,244,385,55,"일시 정지",titleStyle);
            if (Button(new Rect(447,321,385,48),"계속하기  [Esc]",Mint)) CloseOverlay();
            if (Button(new Rect(447,390,385,48),"처음부터 다시 시작",Rose)) mode = ScreenMode.Restart;
        }

        private void DrawRestart()
        {
            Panel(new Rect(300,217,680,280));
            Label(327,238,620,50,"처음부터 다시 시작할까요?",titleStyle);
            Label(327,298,620,79,"현재 이야기 진행, 연습 기록, 코인과 구매 내역이 초기화됩니다.",textStyle);
            if (Button(new Rect(327,415,246,43),"취소",Mint)) mode = ScreenMode.Pause;
            if (Button(new Rect(668,415,278,43),"초기화하고 시작",Rose)) RestartStory();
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

        private void DrawPuzzle()
        {
            Panel(new Rect(245,193,790,337));
            Label(276,208,728,51,"구름카페 시식 행사",titleStyle);
            Label(276,268,725,70,"라떼: 버터를 먼저 얹고, 반죽으로 덮은 다음 얇게 펴야 고운 결이 생겨. 순서대로 골라 볼래?",textStyle);
            for (int i = 0; i < FoldOptions.Length; i++)
            {
                int option = (i + 2) % FoldOptions.Length;
                if (!Button(new Rect(276+i*242,360,223,55),FoldOptions[option],Mint)) continue;
                if (option != FoldOrder[puzzleIndex])
                {
                    puzzleIndex = 0;
                    feedback = "버터가 새어 나왔어요. 처음부터 다시 접어 봐요.";
                }
                else if (++puzzleIndex == FoldOrder.Length)
                {
                    progress.puzzle = progress.accepted = true;
                    Save();
                    Show(Current.Hint + "\n\n접기 순서를 익혔어요. 작업대로 가요!");
                    return;
                }
                else feedback = $"좋아요!  {puzzleIndex} / 3";
            }
            Label(276,434,720,54,feedback,smallStyle);
        }

        private void DrawBake()
        {
            Recipe recipe = Recipes[bakeRecipe];
            Panel(new Rect(22,22,494,130));
            Label(43,30,452,50,practicing ? "연습 · " + recipe.Name : recipe.Name,titleStyle);
            bool showTechnique = SelectedTechniqueGames != 0;
            float chipWidth = showTechnique ? 68 : 83;
            float x = 43;
            for (int i = 0; i < StepNames.Length; i++)
            {
                if (i == (int)Step.Technique && !showTechnique) continue;
                Fill(new Rect(x,94,chipWidth,34), i == (int)step ? Gold : i < (int)step ? Mint : C("#EEDFC8"));
                Label(x,94,chipWidth,34,StepNames[i],centeredStyle);
                x += chipWidth + 7;
            }
            if (Button(new Rect(1120,24,136,38),"나가기 [Esc]",Paper))
            {
                CloseOverlay();
                return;
            }
            if (step == Step.Result)
            {
                DrawResult();
                return;
            }
            Panel(new Rect(22,168,494,526));
            switch (step)
            {
                case Step.Ingredients: DrawIngredients(recipe); break;
                case Step.Knead: DrawKnead(); break;
                case Step.Shape: DrawShape(recipe); break;
                case Step.Technique: DrawTechniqueGame(); break;
                case Step.Oven: DrawOven(); break;
            }
        }

        private void DrawIngredients(Recipe recipe)
        {
            Label(44,180,451,70,recipe.Hint,smallStyle);
            Rect bowl = new(45,324,447,63);
            Vector2 mouse = pointer;
            for (int i = 0; i < Ingredients.Length; i++)
            {
                Rect tile = new(45 + i * 56,261,53,50);
                bool selected = (ingredientMask & (1 << i)) != 0;
                int chapter = Mathf.Max(progress.quest,bakeRecipe);
                bool known = i switch { 3 => chapter >= 3, 4 => chapter >= 5, 5 => chapter >= 1, _ => true };
                Fill(tile, selected ? Mint : known ? C("#EBD8BB") : C("#D8C9BE"));
                Label(tile.x,tile.y,tile.width,tile.height,known ? Ingredients[i] : "(?)",centeredStyle);
                if (known && pointerDown && tile.Contains(mouse))
                {
                    if (selected) ingredientMask &= ~(1 << i);
                    else dragIngredient = i;
                    pointerDown = false;
                }
            }
            Fill(bowl, bowl.Contains(mouse) && dragIngredient >= 0 ? Mint : C("#E4C69B"));
            string contents = "";
            for (int i = 0; i < Ingredients.Length; i++)
                if ((ingredientMask & (1 << i)) != 0) contents += (contents.Length == 0 ? "" : " · ") + Ingredients[i];
            Label(bowl.x+6,bowl.y,bowl.width-12,bowl.height,contents.Length == 0 ? "그릇에 재료를 드래그하세요" : contents,centeredStyle);
            if (dragIngredient >= 0 && pointerUp)
            {
                if (bowl.Contains(mouse)) ingredientMask |= 1 << dragIngredient;
                dragIngredient = -1;
                pointerUp = false;
            }
            if (recipe.Techniques != 0) DrawTechniqueChoices();
            else Label(45,410,447,50,"담은 재료를 클릭하면 그릇에서 뺄 수 있어요.",smallStyle);
            Label(45,593,447,30,feedback,smallStyle);
            GUI.enabled = ingredientMask != 0;
            bool start = Button(new Rect(45,635,447,39),"반죽 시작",Gold);
            GUI.enabled = true;
            if (start)
            {
                feedback = "";
                SetStep(Step.Knead);
            }
            if (dragIngredient >= 0)
            {
                Fill(new Rect(mouse.x+12,mouse.y+8,88,29),Gold);
                Label(mouse.x+12,mouse.y+8,88,29,Ingredients[dragIngredient],centeredStyle);
            }
        }

        private void DrawTechniqueChoices()
        {
            if (bakeRecipe == 7)
            {
                Label(45,394,447,24,"제조법을 눌러 역할에 맞는 기술을 지정하세요.",smallStyle);
                for (int i = 0; i < Roles.Length; i++)
                {
                    int row = (i + 2) % Roles.Length;
                    Label(45,423+i*39,143,34,Roles[row],smallStyle);
                    string choice = roleChoices[row] < 0 ? "기술 고르기" : Techniques[roleChoices[row]];
                    if (Button(new Rect(193,423+i*39,299,34),choice,Mint))
                        roleChoices[row] = roleChoices[row] == 3 ? -1 : roleChoices[row] + 1;
                }
                techniqueMask = 0;
                for (int i = 0; i < roleChoices.Length; i++)
                    if (roleChoices[i] == i) techniqueMask |= 1 << i;
                return;
            }
            Label(45,397,447,35,"도감 기술  ·  힌트에 맞는 기술을 골라요",smallStyle);
            for (int i = 0; i < Techniques.Length; i++)
            {
                int bit = 1 << i;
                bool learned = (progress.learned & (1 << BasicRecipes[i])) != 0;
                GUI.enabled = learned;
                if (Button(new Rect(45 + i%2*226,436+i/2*49,218,41),learned ? Techniques[i] : "(?)",
                    (techniqueMask & bit) != 0 ? Mint : C("#EEDFC8"))) techniqueMask ^= bit;
            }
            GUI.enabled = true;
        }

        private void DrawKnead()
        {
            int required = Recipes[bakeRecipe].KneadChecks;
            float speed = .84f + bakeRecipe * .022f + kneads * .10f;
            float phase = Mathf.PingPong((Now-stageTime) * speed,1);
            float target = .23f + (kneads * 5 + bakeRecipe) % 7 * .085f;
            float tolerance = .109f - bakeRecipe * .0015f - kneads * .0062f;
            Label(45,194,445,60,$"초록 구간에서 스페이스바를 눌러요.   {kneads} / {required}   ·   기회 {2-stageMisses}",textStyle);
            Fill(new Rect(45,320,447,23),C("#E4C69B"));
            Fill(new Rect(45 + 447*(target-tolerance),320,447*2*tolerance,23),Mint);
            Fill(new Rect(45 + 447*phase-3,311,6,42),Plum);
            Label(45,389,445,42,feedback,smallStyle);
            if (!TimingButton(new Rect(45,533,447,55),"반죽하기   [Space]")) return;
            if (Mathf.Abs(phase-target) > tolerance) { FailBakeStage("반죽 타이밍을 놓쳤어요."); return; }
            feedback = "좋아요!";
            if (++kneads == required) SetStep(Step.Shape);
            else stageTime = Now;
        }

        private void DrawShape(Recipe recipe)
        {
            bool garnish = bakeRecipe == 7 && shapes == 1;
            string instruction = garnish ? "별 장식 빚기" : recipe.Shape;
            string gesture = garnish ? "별의 윤곽을 따라 꼭짓점을 하나씩 지나가요." : bakeRecipe switch
            {
                0 => "반죽을 잡고 직사각형 틀을 한 바퀴 돌아요.",
                1 => "왼쪽에서 오른쪽으로 긴 물결을 따라 밀어요.",
                2 => "바깥에서 안쪽으로 둥글게 말아요.",
                3 => "초승달의 한쪽 끝에서 반대쪽 끝까지 말아요.",
                4 => "지그재그로 반죽을 밀며 층을 접어요.",
                5 => "타원형 판을 한 바퀴 돌며 크림을 둘러요.",
                6 => "안쪽에서 바깥으로 크림 반죽을 풀어 말아요.",
                _ => "꽃잎 모양을 따라 반죽을 빚어요."
            };
            Label(45,196,447,58,instruction,textStyle);
            Label(45,260,447,42,$"{gesture}   ·   기회 {2-stageMisses}",smallStyle);
            Rect board = new(45,317,447,235);
            Fill(board,C("#E1BD91"));
            const int segments = 64;
            float tolerance = ShapeTolerance(shapeCheckpoint / (float)segments);
            Vector2 start = ShapePoint(0,garnish);
            Vector2 end = ShapePoint(1,garnish);
            Vector2 mouse = pointer;
            if (pointerDown && Vector2.Distance(mouse,start) <= 24)
            {
                shapeStart = mouse;
                shapeCheckpoint = 0;
                shapeOutsideSince = -1;
                feedback = "";
                pointerDown = false;
            }
            if (shapeStart.HasValue)
            {
                float closest = float.PositiveInfinity;
                int reached = shapeCheckpoint;
                for (int i = Mathf.Max(0,shapeCheckpoint-2); i < Mathf.Min(segments,shapeCheckpoint+5); i++)
                {
                    Vector2 from = ShapePoint(i/(float)segments,garnish);
                    Vector2 edge = ShapePoint((i+1)/(float)segments,garnish) - from;
                    float fraction = Mathf.Clamp01(Vector2.Dot(mouse-from,edge)/edge.sqrMagnitude);
                    float distance = Vector2.Distance(mouse,from+edge*fraction);
                    if (distance >= closest) continue;
                    closest = distance;
                    reached = i + (fraction >= .76f ? 1 : 0);
                }
                if (closest <= tolerance || (shapeCheckpoint == segments && Vector2.Distance(mouse,end) <= tolerance))
                {
                    shapeCheckpoint = Mathf.Max(shapeCheckpoint,reached);
                    shapeOutsideSince = -1;
                }
                else if (shapeOutsideSince < 0) shapeOutsideSince = Now;
                else if (Now - shapeOutsideSince > .18f)
                {
                    FailBakeStage("선을 벗어났어요.");
                    return;
                }
            }
            for (int i = 0; i < segments; i++)
            {
                Vector2 from = ShapePoint(i/(float)segments,garnish);
                Vector2 to = ShapePoint((i+1)/(float)segments,garnish);
                DrawShapeLine(from,to,ShapeTolerance(i/(float)segments)*.75f,i < shapeCheckpoint ? Mint : Paper);
            }
            Fill(new Rect(end.x-6,end.y-6,12,12),shapeCheckpoint == segments ? Mint : Wood);
            float progress = shapeCheckpoint / (float)segments;
            Vector2 dough = ShapePoint(progress,garnish);
            DrawRollingDough(dough,progress,shapeOutsideSince >= 0 && shapeStart.HasValue ? Rose : Gold);
            Label(45,555,447,36,shapeStart.HasValue ? $"성형  {Mathf.RoundToInt(progress*100)}%" : feedback,smallStyle);
            if (pointerUp && shapeStart.HasValue)
            {
                shapeStart = null;
                pointerUp = false;
                bool complete = shapeCheckpoint == segments && Vector2.Distance(mouse,end) <= tolerance;
                shapeCheckpoint = 0;
                if (!complete) { FailBakeStage("끝점에 닿기 전에 반죽을 놓았어요."); return; }
                shapes++;
                if (bakeRecipe == 7 && shapes == 1) { feedback = "꽃 반죽 완성. 별 장식을 따로 만들어요."; return; }
                FinishShaping();
            }
        }

        private void DrawTechniqueGame()
        {
            int game = System.Array.Find(TechniqueOrder, t => (pendingTechniqueGames & t) != 0);
            string help = game switch
            {
                Fermentation => "반죽이 점선 구간까지 부풀었을 때 스페이스바로 덮개를 열어요.",
                ButterFold => "왼쪽 반죽을 잡고 버터 위 가운데까지 끌어 덮어요.",
                SweetFilling => "짤주머니를 누른 채 왼쪽에서 오른쪽으로 선을 따라 크림을 채워요.",
                _ => "분무기를 누른 채 빵 위를 왼쪽에서 오른쪽으로 천천히 훑어요."
            };
            // Technique bits follow the order of the Techniques names.
            Label(45,190,447,54,Techniques[game switch { Fermentation => 0, CrispBake => 1, ButterFold => 2, _ => 3 }],titleStyle);
            Label(45,248,447,55,help,smallStyle);
            Fill(new Rect(45,319,447,219),C("#E1BD91"));
            switch (game)
            {
                case Fermentation: DrawFermentation(); break;
                case ButterFold: DrawButterFold(); break;
                case SweetFilling: DrawSweetFilling(); break;
                default: DrawCrispBake(); break;
            }
            Label(45,557,447,45,feedback,smallStyle);
        }

        private void DrawFermentation()
        {
            const float bottom = 505, low = .68f, high = .84f;
            float rise = (Now-stageTime) * (.2f + bakeRecipe*.01f);
            Rect bowl = new(158,400,220,110);
            Fill(new Rect(bowl.x-6,bottom-150,bowl.width+12,4),C("#B98D66"));
            float zoneTop = bottom-150*high, zoneBottom = bottom-150*low;
            Fill(new Rect(bowl.x-20,zoneTop,bowl.width+40,zoneBottom-zoneTop),new Color(.73f,.83f,.68f,.6f));
            float height = 150*Mathf.Min(rise,1.05f);
            float width = Mathf.Lerp(150,212,Mathf.Clamp01(rise));
            Fill(new Rect(268-width/2,bottom-height,width,height),Cream);
            Fill(new Rect(bowl.x,bottom-10,bowl.width,24),Wood);
            Label(380,zoneTop-4,110,30,"알맞게 부풂",smallStyle);
            if (rise > 1.05f)
            {
                feedback = "너무 부풀어서 꺼졌어요. 다시 발효해요.";
                stageTime = Now;
                return;
            }
            if (!TimingButton(new Rect(45,587,447,54),"덮개 열기   [Space]")) return;
            if (rise >= low && rise <= high)
            {
                FinishTechnique(Fermentation);
                return;
            }
            feedback = rise < low ? "아직 덜 부풀었어요. 다시 발효해요." : "너무 늦었어요. 다시 발효해요.";
            stageTime = Now;
        }

        private void DrawCrispBake()
        {
            const float left = 110, right = 426, top = 392, height = 82;
            const int segments = 10;
            Fill(new Rect(74,372,390,122),Paper);
            Fill(new Rect(left,top,right-left,height),C("#D9A25F"));
            for (int i = 0; i < shapeCheckpoint; i++)
                Fill(new Rect(left+i*(right-left)/segments,top,(right-left)/segments,height),new Color(.62f,.8f,.84f,.65f));
            Rect sprayer = new(left-46,top+20,36,42);
            if (pointerDown && sprayer.Contains(pointer))
            {
                shapeStart = pointer;
                shapeCheckpoint = 0;
                shapeOutsideSince = Now;
                feedback = "";
                pointerDown = false;
            }
            if (shapeStart.HasValue)
            {
                int reached = Mathf.FloorToInt(Mathf.InverseLerp(left,right-6,pointer.x)*segments);
                bool overBread = pointer.y > top-10 && pointer.y < top+height+10;
                // shapeOutsideSince holds the time the last segment was wetted, to catch rushed sprays.
                if (!overBread) Fail("빵 위를 벗어났어요. 분무기를 다시 잡아요.");
                else if (reached > shapeCheckpoint + 1 || (reached > shapeCheckpoint && Now - shapeOutsideSince < .09f))
                    Fail("너무 빨라요. 천천히 고르게 뿌려요.");
                else if (reached > shapeCheckpoint)
                {
                    shapeCheckpoint = reached;
                    shapeOutsideSince = Now;
                }
            }
            Vector2 nozzle = shapeStart.HasValue ? pointer : sprayer.center;
            Fill(new Rect(nozzle.x-18,nozzle.y-21,36,42),shapeStart.HasValue ? Gold : Mint);
            Label(nozzle.x-40,nozzle.y-56,80,30,"분무기",centeredStyle);
            if (!pointerUp || !shapeStart.HasValue) return;
            pointerUp = false;
            shapeStart = null;
            if (shapeCheckpoint >= segments) FinishTechnique(CrispBake);
            else Fail("오른쪽 끝까지 뿌린 뒤 마우스를 놓아요.");

            void Fail(string message)
            {
                shapeStart = null;
                shapeCheckpoint = 0;
                feedback = message;
            }
        }

        private void DrawButterFold()
        {
            Rect flap = new(82,385,107,92);
            Rect middle = new(230,385,107,92);
            Fill(new Rect(82,385,340,92),Paper);
            Fill(flap,Gold);
            Fill(middle,C("#F4CC74"));
            Label(middle.x,middle.y,middle.width,middle.height,"버터",centeredStyle);
            Label(flap.x,flap.y,flap.width,flap.height,"반죽 끝",centeredStyle);
            if (pointerDown && flap.Contains(pointer))
            {
                shapeStart = pointer;
                feedback = "";
                pointerDown = false;
            }
            if (!shapeStart.HasValue) return;
            float fold = Mathf.InverseLerp(flap.center.x,middle.center.x,pointer.x);
            Rect folded = new(Mathf.Lerp(flap.x,middle.x,fold),flap.y,flap.width,flap.height);
            Fill(folded,middle.Contains(pointer) ? Mint : C("#E7AB66"));
            Fill(new Rect(folded.x+8,folded.y+8,folded.width-16,6),Cream);
            if (!pointerUp) return;
            pointerUp = false;
            shapeStart = null;
            if (middle.Contains(pointer)) FinishTechnique(ButterFold);
            else feedback = "버터 위에서 놓아야 반죽이 접혀요.";
        }

        private void DrawSweetFilling()
        {
            const float left = 99, right = 436, lineY = 430;
            const int segments = 12;
            Vector2 start = new(left,lineY);
            Fill(new Rect(74,385,390,90),Paper);
            Fill(new Rect(left,lineY-15,right-left,30),C("#EBD4C2"));
            if (pointerDown && Vector2.Distance(pointer,start) <= 25)
            {
                shapeStart = pointer;
                shapeCheckpoint = 0;
                feedback = "";
                pointerDown = false;
            }
            if (shapeStart.HasValue)
            {
                if (Mathf.Abs(pointer.y-lineY) > 29)
                {
                    shapeStart = null;
                    shapeCheckpoint = 0;
                    feedback = "반죽 가운데 선을 따라 다시 채워요.";
                }
                else
                {
                    int reached = Mathf.FloorToInt(Mathf.InverseLerp(left,right-12,pointer.x)*segments);
                    if (reached > shapeCheckpoint + 3)
                    {
                        shapeStart = null;
                        shapeCheckpoint = 0;
                        feedback = "선의 왼쪽 끝부터 천천히 채워요.";
                    }
                    else shapeCheckpoint = Mathf.Max(shapeCheckpoint,reached);
                }
            }
            float filled = Mathf.Lerp(left,right,shapeCheckpoint/(float)segments);
            if (shapeCheckpoint > 0) Fill(new Rect(left,lineY-8,filled-left,16),Rose);
            Rect bag = new(filled-20,lineY-29,40,28);
            Fill(bag,shapeStart.HasValue ? Gold : Mint);
            Label(bag.x-28,bag.y-39,96,33,"짤주머니",centeredStyle);
            if (!pointerUp || !shapeStart.HasValue) return;
            pointerUp = false;
            shapeStart = null;
            if (shapeCheckpoint == segments) FinishTechnique(SweetFilling);
            else
            {
                shapeCheckpoint = 0;
                feedback = "오른쪽 끝까지 채운 뒤 마우스를 놓아요.";
            }
        }

        private float ShapeTolerance(float progress) => Mathf.Lerp(23,12,progress) - bakeRecipe*.35f;

        private Vector2 ShapePoint(float progress, bool garnish)
        {
            if (garnish)
            {
                float position = progress*10;
                int corner = Mathf.FloorToInt(position);
                return Vector2.Lerp(StarCorner(corner),StarCorner(corner+1),position-corner);
            }
            float turn = Mathf.PI*2*progress;
            switch (bakeRecipe)
            {
                case 0:
                    float edge = progress*4;
                    if (edge < 1) return new Vector2(Mathf.Lerp(123,413,edge),371);
                    if (edge < 2) return new Vector2(413,Mathf.Lerp(371,497,edge-1));
                    if (edge < 3) return new Vector2(Mathf.Lerp(413,123,edge-2),497);
                    return new Vector2(123,Mathf.Lerp(497,371,edge-3));
                case 1: return new Vector2(Mathf.Lerp(87,449,progress),434+Mathf.Sin(turn)*38);
                case 2:
                case 6:
                    float roll = bakeRecipe == 2 ? progress : 1-progress;
                    float radius = Mathf.Lerp(1,.12f,roll);
                    float angle = Mathf.PI + roll*2.65f*Mathf.PI;
                    return new Vector2(268+Mathf.Cos(angle)*168*radius,434+Mathf.Sin(angle)*100*radius);
                case 3: return new Vector2(Mathf.Lerp(101,435,progress),493-Mathf.Sin(progress*Mathf.PI)*116);
                case 4: return new Vector2(Mathf.Lerp(87,449,progress),380+108*Mathf.PingPong(progress*4,1));
                case 5: return new Vector2(268-130*Mathf.Cos(turn),434+79*Mathf.Sin(turn));
                default:
                    float petal = .76f + .24f*Mathf.Cos(turn*5);
                    return new Vector2(268-154*petal*Mathf.Cos(turn),434+90*petal*Mathf.Sin(turn));
            }
        }

        private static Vector2 StarCorner(int corner)
        {
            float angle = -Mathf.PI/2 + corner*Mathf.PI/5;
            float radius = corner % 2 == 0 ? 95 : 46;
            return new Vector2(268+Mathf.Cos(angle)*radius,434+Mathf.Sin(angle)*radius);
        }

        private static void DrawShapeLine(Vector2 from, Vector2 to, float width, Color color)
        {
            Matrix4x4 original = GUI.matrix;
            Vector2 edge = to-from;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(edge.y,edge.x)*Mathf.Rad2Deg,from);
            Fill(new Rect(from.x,from.y-width/2,edge.magnitude+2,width),color);
            GUI.matrix = original;
        }

        private static void DrawRollingDough(Vector2 point, float progress, Color dough)
        {
            Matrix4x4 original = GUI.matrix;
            GUIUtility.RotateAroundPivot(progress*progress*720,point);
            float length = Mathf.Lerp(36,20,progress);
            Fill(new Rect(point.x-length/2,point.y-11,length,22),Wood);
            Fill(new Rect(point.x-length/2+2,point.y-9,length-4,18),dough);
            for (int i = -1; i <= 1; i++)
                Fill(new Rect(point.x+i*5-1,point.y-7,2,14),Cream);
            GUI.matrix = original;
        }

        private void DrawOven()
        {
            Label(45,192,447,42,bakeRecipe == 7 && shapes == 2 ? "별 장식 따로 굽기" : "오븐 타이밍",textStyle);
            Label(45,241,447,34,$"초록 구간에서 스페이스바를 눌러요.   {ovenHits} / {OvenChecks}   ·   기회 {2-stageMisses}",smallStyle);
            Vector2 center = new(267,402);
            float roundProgress = ovenHits / (OvenChecks - 1f);
            float speed = (.39f + bakeRecipe*.018f + ovenHits*.072f) * Mathf.Lerp(1f,.65f,roundProgress);
            float rotation = (Now-stageTime) * speed;
            float phase = Mathf.Repeat(rotation,1);
            float target = .28f + (ovenHits * 3 + stageMisses + shapes) % 6 * .085f;
            float tolerance = .083f - bakeRecipe * .0014f - ovenHits * .004f;
            for (int i = 0; i < 72; i++)
            {
                float p = i / 72f;
                Vector2 point = center + DialPoint(p) * 91;
                Fill(new Rect(point.x-4,point.y-4,8,8),Mathf.Abs(p-target) <= tolerance ? Mint : Wood);
            }
            Vector2 tip = center + DialPoint(phase) * 82;
            if (Event.current.type == EventType.Repaint)
            {
                Matrix4x4 original = GUI.matrix;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(tip.y-center.y,tip.x-center.x)*Mathf.Rad2Deg,center);
                Fill(new Rect(center.x,center.y-3,82,6),Plum);
                GUI.matrix = original;
            }
            Fill(new Rect(center.x-6,center.y-6,12,12),Gold);
            Label(45,524,447,44,feedback,smallStyle);
            if (rotation >= 1.12f) CheckOven(false);
            else if (TimingButton(new Rect(45,587,447,54),"오븐 확인   [Space]"))
                CheckOven(Mathf.Abs(phase-target) <= tolerance);
        }

        private static Vector2 DialPoint(float phase)
        {
            float angle = phase * 2 * Mathf.PI;
            return new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle));
        }

        private bool TimingButton(Rect rect, string caption)
        {
            if (timingPressed)
            {
                timingPressed = false;
                return true;
            }
            return Button(rect,caption,Gold);
        }

        private void DrawResult()
        {
            Panel(new Rect(22,440,494,254));
            Label(45,454,447,55,result < 0 ? FailedBreads[-1-result] : Recipes[result].Name,titleStyle);
            string description = practicing
                ? result == bakeRecipe ? $"연습 성공! 이 레시피를 {progress.practiceSuccesses[bakeRecipe]}회 완성했어요."
                    : "연습 결과가 목표 레시피와 달라요. 재료와 기술을 다시 확인해요."
                : result < 0
                ? "퐁! 엉뚱한 빵이 나왔어요. 실패작은 도감에 기록했어요. 의뢰 힌트와 재료를 다시 확인해요."
                : OnMission ? "몰래 굽기에 성공했어요. 들키지 않게 빠져나가요."
                : bakeRecipe == 7 ? "바삭한 별을 꽃 반죽 위에 올렸어요. 작업대에서 별꽃빵을 진열해요."
                : "갓 구운 빵을 의뢰인에게 전해요.";
            Label(45,516,447,84,description,textStyle);
            bool retry = result < 0 || (practicing && result != bakeRecipe);
            if (Button(new Rect(45,623,447,45),retry ? "다시 만들기" : "탐험으로 돌아가기",Gold))
            {
                if (retry) { ClearResultModel(); ResetBake(); }
                else CloseOverlay();
            }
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
