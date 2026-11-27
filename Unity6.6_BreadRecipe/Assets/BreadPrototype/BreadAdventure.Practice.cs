using UnityEngine;
using UnityEngine.InputSystem;

namespace BreadPrototype
{
    // 연습 작업대, laid out in the UI layout editor (UI_Editor/layout.json, screen "연습 작업대").
    // Left page: a scrolling list of recipe tapes (bread picture, name, successes). Right page: the chosen
    // recipe's picture, where it came from, difficulty, a short description and the start button.
    public sealed partial class BreadAdventure
    {
        // Per recipe (Recipes order): picture in BakeUI/bread/, difficulty out of 5, two-line description.
        private static readonly string[] BreadArt = { "white", "baguette", "campagne", "croissant", "butter_white", "cake", "strawberry_croissant", "star" };
        private static readonly int[] BreadDifficulty = { 1, 2, 2, 3, 3, 3, 4, 5 };
        private static readonly string[] BreadBlurbs =
        {
            "갓 구운 따끈한 부드러운 식빵\n심플하지만 언제나 맛있어요",
            "겉은 바삭, 속은 쫄깃한 바게트\n길쭉하게 빚는 게 포인트예요",
            "겉은 바삭하고 속은 폭신한 빵\n담백하고 끝맛이 살짝 짭짤해요",
            "버터 향 가득한 겹겹의 결\n한 입 베어 물면 바사삭!",
            "찢으면 결이 살아나는 식빵\n고소한 버터 향이 퍼져요",
            "폭신한 시트에 달콤한 크림\n특별한 날에 딱이에요",
            "바삭한 결 속에 상큼한 딸기 크림\n달콤하고 새콤해요",
            "모든 기술을 담은 별 모양 빵\n우리 가게의 첫 걸작이에요",
        };

        // The list viewport on the left page, tape size and row pitch (canvas px).
        private static readonly Rect PracticeList = new(346, 196, 262, 356);
        private const float TapeWidth = 246, TapeHeight = 65, RowPitch = 68, ScrollStep = 40;
        private static readonly Rect ScrollTrack = new(614, 200, 9, 348);

        [System.NonSerialized] private GUIStyle practiceTitle, practiceRow, practiceName, practiceSource, practiceInfo, practiceButton, practiceFooter;
        private int practiceSelected = -1;
        private float practiceScroll;
        private bool draggingScroll;
        private float scrollGrab;

        private void SetupPracticeStyles()
        {
            Font bold = Resources.Load<Font>("Fonts/Gaegu-Bold"), regular = Resources.Load<Font>("Fonts/Gaegu-Regular");
            if (bold == null) bold = koreanFont;
            if (regular == null) regular = bold;
            practiceTitle = HudStyle(bold, 24, TextAnchor.MiddleCenter, HudInk);
            practiceRow = HudStyle(bold, 22, TextAnchor.MiddleLeft, HudInk);
            practiceName = HudStyle(bold, 21, TextAnchor.MiddleLeft, HudInk);
            practiceSource = HudStyle(regular, 17, TextAnchor.UpperLeft, HudInk);
            practiceInfo = HudStyle(regular, 19, TextAnchor.MiddleLeft, HudInk);
            practiceButton = HudStyle(bold, 23, TextAnchor.MiddleCenter, HudInk);
            practiceFooter = HudStyle(regular, 20, TextAnchor.MiddleCenter, HudInk);
        }

        private bool Learned(int recipe) => (progress.learned & (1 << recipe)) != 0;

        // Called when the bench opens: start on the first learned recipe at the top of the list.
        private void OpenPractice()
        {
            practiceSelected = -1;
            practiceScroll = 0;
            draggingScroll = false;
            mode = ScreenMode.Practice;
        }

        private void DrawPractice()
        {
            if (practiceTitle == null) SetupPracticeStyles();
            if (practiceSelected < 0 || !Learned(practiceSelected))
            {
                practiceSelected = -1;
                for (int i = 0; i < Recipes.Length && practiceSelected < 0; i++)
                    if (Learned(i)) practiceSelected = i;
            }

            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), MenuDim);
            Art("practice_panel", new Rect(266, 87, 751, 501));
            GUI.Label(new Rect(396, 143, 158, 34), "연습을 해보자!", practiceTitle);

            DrawPracticeList();
            DrawPracticeDetails();

            GUI.Label(new Rect(688, 475, 290, 70), "배운 빵을 다시 만들고\n레시피별 성공 횟수를 기록해요.", practiceFooter);
            Rect close = new(946, 121, 41, 39);
            if (Clicked(close, close.Contains(pointer))) CloseOverlay();
        }

        private void DrawPracticeList()
        {
            float content = Recipes.Length * RowPitch + 6;
            float maxScroll = Mathf.Max(0, content - PracticeList.height);

            // Mouse wheel over the left page, or dragging the scroll thumb.
            Mouse mouse = Mouse.current;
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0;
            if (Mathf.Abs(wheel) > .01f && new Rect(PracticeList.x, PracticeList.y, ScrollTrack.xMax - PracticeList.x + 8, PracticeList.height).Contains(pointer))
                practiceScroll -= Mathf.Sign(wheel) * ScrollStep;
            float thumbHeight = Mathf.Max(36, ScrollTrack.height * Mathf.Min(1, PracticeList.height / content));
            float travel = ScrollTrack.height - thumbHeight;
            Rect thumb = new(ScrollTrack.x, ScrollTrack.y + (maxScroll > 0 ? practiceScroll / maxScroll * travel : 0), ScrollTrack.width, thumbHeight);
            Rect thumbHit = new(thumb.x - 8, thumb.y, thumb.width + 16, thumb.height);
            if (pointerDown && maxScroll > 0 && thumbHit.Contains(pointer)) { draggingScroll = true; scrollGrab = pointer.y - thumb.y; }
            if (mouse == null || !mouse.leftButton.isPressed) draggingScroll = false;
            if (draggingScroll && travel > 0)
                practiceScroll = (pointer.y - scrollGrab - ScrollTrack.y) / travel * maxScroll;
            practiceScroll = Mathf.Clamp(practiceScroll, 0, maxScroll);

            bool overList = PracticeList.Contains(pointer) && !draggingScroll;
            GUI.BeginGroup(PracticeList);
            for (int i = 0; i < Recipes.Length; i++)
            {
                float y = 4 + i * RowPitch - practiceScroll;
                if (y + TapeHeight < 0 || y > PracticeList.height) continue;
                bool known = Learned(i), chosen = i == practiceSelected;
                Rect row = new(PracticeList.x + 6, PracticeList.y + y, TapeWidth + 8, TapeHeight);
                bool hovered = known && overList && row.Contains(pointer);
                // The chosen tape sticks out to the right; a hovered one peeks out a little.
                Rect tape = new(6 + (chosen ? 8 : hovered ? 4 : 0), y, TapeWidth, TapeHeight);
                Color previous = GUI.color;
                if (!known) GUI.color = new Color(1, 1, 1, .75f);
                Art("practice_tape", tape);
                GUI.color = previous;
                if (known)
                {
                    Art("bread/" + BreadArt[i], new Rect(tape.x + 26, tape.y + 4, 58, 58));
                    FitLabel(new Rect(tape.x + 106, tape.y + 7, 130, 28), Recipes[i].Name, practiceRow, 15);
                    GUI.Label(new Rect(tape.x + 106, tape.y + 33, 130, 26), $"성공 {progress.practiceSuccesses[i]}회", practiceRow);
                }
                else GUI.Label(new Rect(tape.x + 8, tape.y + 8, 230, 48), "(?)", practiceTitle);
                if (known && Clicked(row, hovered)) practiceSelected = i;
            }
            GUI.EndGroup();

            if (maxScroll > 0)
            {
                SlicedArt("scroll_track", ScrollTrack, ScrollTrack.width / 2);
                SlicedArt("scroll_thumb", thumb, thumb.width / 2);
            }
        }

        private void DrawPracticeDetails()
        {
            int i = practiceSelected;
            if (i < 0)
            {
                GUI.Label(new Rect(868, 163, 134, 60), "(?)", practiceName);
                GUI.Label(new Rect(735, 353, 240, 60), "아직 배운 레시피가 없어요.", practiceInfo);
                return;
            }
            Recipe recipe = Recipes[i];
            // The bread sits in the taped photo frame.
            Art("bread/" + BreadArt[i], new Rect(712, 150, 130, 130));
            FitLabel(new Rect(868, 163, 134, 60), recipe.Name, practiceName, 14);
            string source = recipe.Kitchen == Room.Home ? $"{HomeName}에서\n새로 만든 레시피에요." : $"{RoomName(recipe.Kitchen)}에서\n훔친 레시피에요.";
            GUI.Label(new Rect(868, 210, 140, 70), source, practiceSource);
            int stars = BreadDifficulty[i];
            GUI.Label(new Rect(735, 303, 213, 60), "난이도  " + new string('★', stars) + new string('☆', 5 - stars), practiceInfo);
            GUI.Label(new Rect(735, 353, 260, 60), BreadBlurbs[i], practiceInfo);

            // The button lifts a couple of pixels and its words turn warm under the pointer.
            Rect start = new(744, 416, 192, 54);
            bool hovered = start.Contains(pointer);
            float lift = hovered ? -2 : 0;
            Art("practice_start", new Rect(start.x, start.y + lift, start.width, start.height));
            practiceButton.normal.textColor = hovered ? ContinueInk : HudInk;
            GUI.Label(new Rect(750, 416 + lift, 181, 56), "연습 시작", practiceButton);
            if (Clicked(start, hovered)) StartPractice(i);
        }
    }
}
