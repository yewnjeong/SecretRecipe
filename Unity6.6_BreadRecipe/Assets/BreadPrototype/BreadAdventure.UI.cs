using UnityEngine;
using UnityEngine.InputSystem;

namespace BreadPrototype
{
    public sealed partial class BreadAdventure
    {
        private const float CanvasWidth = 1280, CanvasHeight = 720;
        private static readonly Color Paper = C("#FFF2DA"), Muted = C("#735C65"), Plum = C("#523C55");
        private static readonly Color Gold = C("#E7AF5E"), Mint = C("#BBD4AD"), Rose = C("#C96861");
        private GUIStyle titleStyle, textStyle, smallStyle, buttonStyle, centeredStyle;
        private Vector2 pointer;
        private bool pointerDown, pointerUp, timingPressed;
        private Rect? pressedButton;
        private ScreenMode pressedMode;
        private Step pressedStep;
        private static readonly string[] StepNames = { "재료", "반죽", "성형", "오븐", "완성" };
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
            if (!progress.prologue) return "작업대 옆에 놓인 빈 도감을 펼쳐요.";
            if (Finished) return "별꽃 빵집이 문을 열었어요. 마을을 자유롭게 둘러보세요.";
            if (progress.quest == 7 && progress.pending == 7) return "작업대에서 별꽃빵을 진열해 가게 문을 열어요.";
            if (OnMission)
            {
                if (progress.fieldBake) return "빵을 완성했어요. 뒷문까지 돌아가 탈출해요.";
                if (ClueCount() == RequiredClues) return "쪽지를 모두 모았어요. 주방 작업대에서 몰래 구워요.";
                return $"순찰을 피해 쪽지를 모아요.  {ClueCount()} / {RequiredClues}";
            }
            if (progress.pending >= 0 && progress.quest != 7)
                return $"완성한 {Recipes[progress.pending].Name}을 의뢰인에게 전달해요.";
            if (progress.accepted) return $"{ShopNames[(int)Current.Kitchen]}의 작업대에서 {Current.Name} 만들기";
            return Targets[progress.quest];
        }

        private void DrawExplore(float scale, Vector2 padding)
        {
            Panel(new Rect(22,22,515,120));
            Label(42,33,470,28,ShopNames[(int)room] + "  /  " + (Finished ? "가게 오픈" : $"이야기 {progress.quest + 1:00} / 08"), smallStyle);
            Label(42,60,470,34,Finished ? "별꽃 빵집" : progress.prologue ? Current.Name : "빈 도감", titleStyle);
            Label(42,98,475,35,Objective(), smallStyle);
            if (Button(new Rect(1102,24,154,42),"도감   [Tab]",Paper) && mode == ScreenMode.Explore)
                mode = ScreenMode.Book;
            Label(26,667,590,33,"WASD / 방향키  이동     E  상호작용     Tab  도감     Esc  닫기",smallStyle);
            if (mode == ScreenMode.Explore)
            {
                Panel(new Rect(851,652,405,42));
                string cameraHelp = cameraReleased ? "게임 화면을 클릭해 시점 조작 재개" : "마우스  시점 회전   Esc  커서 해제";
                if (!cameraReleased) cameraHelp += "   V  시점 비교";
                Label(867,657,371,31,cameraHelp,smallStyle);
            }
            if (Now < noticeUntil)
            {
                Panel(new Rect(381,583,518,50));
                Label(394,589,492,38,notice,centeredStyle);
            }
            if (OnMission)
            {
                Panel(new Rect(984,83,272,75));
                string guardState = chasing ? (lost > .35f ? "수색 중" : "추격 중!") : suspicion > 0 ? "의심 중" : "순찰 중";
                Label(1000,91,240,28,hiding == 1 ? "숨는 중  ·  E로 나오기" : guardState,smallStyle);
                Fill(new Rect(1000,125,240,8), C("#D9C5BA"));
                Fill(new Rect(1000,125,240 * Mathf.Clamp01(suspicion / 1.5f),8), chasing ? Rose : Gold);
            }
            if (mode != ScreenMode.Explore) return;
            Spot nearest = Nearest();
            foreach (Spot spot in spots)
            {
                if (spot.Clue != 0 && (progress.clues & spot.Clue) != 0) continue;
                if (room != Room.Village && spot != nearest && spot.Clue == 0 && spot.Text != "작업대") continue;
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
                Label(x+12,y,402,29,known ? Recipes[i].Name : $"{i+1:00}  ·  아직 발견하지 못한 레시피",textStyle);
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
            Label(196,565,860,46,"창작할 때는 완성 빵 대신 도감에서 배운 제조법을 골라요.",smallStyle);
        }

        private void DrawPuzzle()
        {
            Panel(new Rect(245,193,790,337));
            Label(276,208,728,51,"버터구름 카페 시식 행사",titleStyle);
            Label(276,268,725,70,"벨라: 버터를 먼저 얹고, 반죽으로 덮은 다음 얇게 펴야 고운 결이 생겨. 순서대로 골라 볼래?",textStyle);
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
            Label(43,30,452,50,recipe.Name,titleStyle);
            for (int i = 0; i < StepNames.Length; i++)
            {
                float x = 43 + i * 90;
                Fill(new Rect(x,94,83,34), i == (int)step ? Gold : i < (int)step ? Mint : C("#EEDFC8"));
                Label(x,94,83,34,StepNames[i],centeredStyle);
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
                Rect tile = new(45 + i * 75,265,69,45);
                bool selected = (ingredientMask & (1 << i)) != 0;
                Fill(tile, selected ? Mint : C("#EBD8BB"));
                Label(tile.x,tile.y,tile.width,tile.height,Ingredients[i],centeredStyle);
                if (pointerDown && tile.Contains(mouse))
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
                if (Button(new Rect(45 + i%2*226,436+i/2*49,218,41),learned ? Techniques[i] : "잠긴 기술",
                    (techniqueMask & bit) != 0 ? Mint : C("#EEDFC8"))) techniqueMask ^= bit;
            }
            GUI.enabled = true;
        }

        private void DrawKnead()
        {
            float phase = Mathf.PingPong((Now-stageTime)*.85f,1);
            float target = .33f + kneads * .11f;
            Label(45,194,445,60,$"초록 구간에서 클릭하세요.   {kneads} / 3",textStyle);
            Fill(new Rect(45,320,447,23),C("#E4C69B"));
            Fill(new Rect(45 + 447*(target-.13f),320,447*.26f,23),Mint);
            Fill(new Rect(45 + 447*phase-3,311,6,42),Plum);
            Label(45,389,445,42,feedback,smallStyle);
            if (!TimingButton(new Rect(45,533,447,55),"반죽하기   [Space]")) return;
            if (Mathf.Abs(phase-target) > .13f) { feedback = "MISS  ·  구간에 맞춰 다시 눌러요."; return; }
            feedback = "좋아요!";
            if (++kneads == 3) SetStep(Step.Shape);
        }

        private void DrawShape(Recipe recipe)
        {
            bool vertical = (bakeRecipe is 0 or 3 or 4 or 5) || (bakeRecipe == 7 && shapes == 1);
            string instruction = bakeRecipe == 7 && shapes == 1 ? "얇게 밀어 별 장식 만들기" : recipe.Shape;
            Label(45,196,447,58,instruction,textStyle);
            Label(45,260,447,42,vertical ? "아래에서 위로 밀어 올리세요." : "왼쪽에서 오른쪽으로 끌어 주세요.",smallStyle);
            Rect board = new(45,327,447,206);
            Fill(board,C("#E1BD91"));
            Vector2 start = vertical ? new Vector2(270,488) : new Vector2(110,430);
            Vector2 end = vertical ? new Vector2(270,369) : new Vector2(425,430);
            Fill(new Rect(start.x-27,start.y-22,54,44),Gold);
            Fill(new Rect(end.x-34,end.y-27,68,54),Mint);
            Label(start.x-27,start.y-22,54,44,"반죽",centeredStyle);
            Label(end.x-34,end.y-27,68,54,"도착",centeredStyle);
            Vector2 mouse = pointer;
            if (shapeStart.HasValue)
            {
                Vector2 dough = new(Mathf.Clamp(mouse.x,board.xMin,board.xMax),Mathf.Clamp(mouse.y,board.yMin,board.yMax));
                Fill(new Rect(dough.x-16,dough.y-12,32,24),Gold);
            }
            if (pointerDown && Vector2.Distance(mouse,start) < 33)
            {
                shapeStart = mouse;
                pointerDown = false;
            }
            if (pointerUp && shapeStart.HasValue)
            {
                shapeStart = null;
                pointerUp = false;
                if (Vector2.Distance(mouse,end) > 45) { feedback = "초록색 도착점까지 끌어 주세요."; return; }
                shapes++;
                if (bakeRecipe == 7 && shapes == 1) { feedback = "꽃 반죽 완성. 별 장식을 따로 만들어요."; return; }
                feedback = "";
                SetStep(Step.Oven);
            }
            Label(45,556,447,50,feedback,smallStyle);
        }

        private void DrawOven()
        {
            Label(45,192,447,42,bakeRecipe == 7 && shapes == 2 ? "별 장식 따로 굽기" : "오븐 타이밍",textStyle);
            Label(45,241,447,34,"바늘이 초록 구간에 닿을 때 눌러요.",smallStyle);
            Vector2 center = new(267,402);
            float phase = Mathf.Repeat((Now-stageTime) * .43f,1);
            float target = .34f + (ovenMisses + shapes) % 3 * .14f;
            for (int i = 0; i < 72; i++)
            {
                float p = i / 72f;
                Vector2 point = center + DialPoint(p) * 91;
                Fill(new Rect(point.x-4,point.y-4,8,8),Mathf.Abs(p-target) <= .085f ? Mint : Wood);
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
            if (TimingButton(new Rect(45,587,447,54),"오븐 확인   [Space]"))
                CheckOven(Mathf.Abs(phase-target) <= .085f);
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
            string description = result < 0
                ? "퐁! 엉뚱한 빵이 나왔어요. 실패작은 도감에 기록했어요. 의뢰 힌트와 재료를 다시 확인해요."
                : OnMission ? "몰래 굽기에 성공했어요. 들키지 않게 뒷문으로 돌아가요."
                : bakeRecipe == 7 ? "바삭한 별을 꽃 반죽 위에 올렸어요. 작업대에서 별꽃빵을 진열해요."
                : "갓 구운 빵을 의뢰인에게 전해요.";
            Label(45,516,447,84,description,textStyle);
            if (Button(new Rect(45,623,447,45),result < 0 ? "다시 만들기" : "탐험으로 돌아가기",Gold))
            {
                if (result < 0) { ClearResultModel(); StartBake(); }
                else CloseOverlay();
            }
        }

        private void DrawEnding()
        {
            float elapsed = Now-endingTime;
            string heading = elapsed < 6 ? "갓 구운 별꽃빵" : elapsed < 12 ? "첫 번째 빵을 진열했어요" : "빵도둑의 첫 번째 걸작!";
            Panel(new Rect(327,522,626,126));
            Label(348,533,584,53,heading,titleStyle);
            Label(348,590,584,42,elapsed < 12 ? "폭신한 반죽 · 버터 결 · 딸기 필링 · 바삭한 별" : "별꽃 빵집  ·  오늘부터 영업합니다",smallStyle);
            if (Button(new Rect(1120,24,136,38),"건너뛰기",Paper)) EndCredits();
        }
    }
}
