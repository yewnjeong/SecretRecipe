using UnityEngine;

namespace BreadPrototype
{
    // 대굴의 오늘 의뢰, laid out in the UI layout editor (UI_Editor/layout.json, screen "대굴의 오늘 의뢰").
    // The stacked-paper frame on the left shows the request's item, rendered from the project's own models.
    public sealed partial class BreadAdventure
    {
        // DailyNames order: 마을 산책 도장, 갓 구운 빵 홍보, 식물 친구 만나기.
        private static readonly string[] DailyArt = { "daily_stamp", "daily_bread", "daily_plant" };

        [System.NonSerialized] private GUIStyle dailyTitle, dailyLine, dailyHint, dailyButton, dailyButtonHover, dailyFooter;

        private void SetupDailyStyles()
        {
            Font bold = Resources.Load<Font>("Fonts/Gaegu-Bold"), regular = Resources.Load<Font>("Fonts/Gaegu-Regular");
            if (bold == null) bold = koreanFont;
            if (regular == null) regular = bold;
            dailyTitle = HudStyle(bold, 30, TextAnchor.MiddleCenter, HudInk);
            dailyLine = HudStyle(bold, 22, TextAnchor.MiddleLeft, HudInk);
            dailyHint = HudStyle(regular, 18, TextAnchor.UpperLeft, HudInk);
            dailyButton = HudStyle(bold, 19, TextAnchor.MiddleCenter, HudInk);
            dailyButtonHover = HudStyle(bold, 19, TextAnchor.MiddleCenter, ContinueInk);
            dailyFooter = HudStyle(regular, 20, TextAnchor.MiddleCenter, HudInk);
        }

        private void DrawDaily()
        {
            if (dailyTitle == null) SetupDailyStyles();
            int kind = Mathf.Clamp(progress.dailyKind, 0, DailyNames.Length - 1);
            int goal = DailyGoals[kind];
            bool done = progress.dailyState == 2;

            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), MenuDim);
            Art("daily_panel", new Rect(310, 76, 660, 567));
            GUI.Label(new Rect(519, 172, 242, 40), "대굴의 오늘 의뢰", dailyTitle);
            Art(DailyArt[kind], new Rect(433, 311, 124, 124));

            GUI.Label(new Rect(606, 280, 274, 32), done ? "오늘 의뢰 완료!" : $"진행 {Mathf.Min(DailyProgress, goal)} / {goal}", dailyLine);
            FitLabel(new Rect(606, 316, 274, 36), DailyNames[kind], dailyLine, 16);
            FitWrappedLabel(new Rect(606, 352, 294, 48), DailyHints[kind], dailyHint, 13);

            // The two wooden buttons are part of the art; the words light up when they can be pressed.
            bool canAccept = progress.dailyState == 0;
            bool canClaim = progress.dailyState == 1 && DailyProgress >= goal;
            if (DailyButton(new Rect(610, 404, 125, 52), new Rect(622, 413, 100, 36), "의뢰 받기", canAccept) ||
                DailyButton(new Rect(758, 404, 125, 52), new Rect(770, 413, 100, 38), "보상 받기", canClaim))
                AdvanceDaily();

            GUI.Label(new Rect(478, 496, 354, 36), done ? "내일 새 부탁이 열려요. 또 와 줘!" : "보상 5코인 · 하루에 한 번 새 의뢰가 열려요.", dailyFooter);

            Rect close = new(856, 152, 54, 52);
            if (Clicked(close, close.Contains(pointer))) CloseOverlay();
        }

        private bool DailyButton(Rect plate, Rect caption, string text, bool enabled)
        {
            bool hovered = enabled && plate.Contains(pointer);
            Color previous = GUI.color;
            if (!enabled) GUI.color = new Color(1, 1, 1, .4f);
            GUI.Label(caption, text, hovered ? dailyButtonHover : dailyButton);
            GUI.color = previous;
            return enabled && Clicked(plate, hovered);
        }

        // Wrapped text that shrinks (down to minSize) until it fits the box's height.
        private static void FitWrappedLabel(Rect rect, string text, GUIStyle style, int minSize)
        {
            int size = style.fontSize;
            var content = new GUIContent(text);
            while (style.fontSize > minSize && style.CalcHeight(content, rect.width) > rect.height) style.fontSize--;
            GUI.Label(rect, content, style);
            style.fontSize = size;
        }
    }
}
