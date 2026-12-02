using UnityEngine;

namespace BreadPrototype
{
    // 광장 게시판, laid out in the UI layout editor (UI_Editor/layout.json, screen "광장 게시판").
    // Left: the four village errands in order. Right: the errand being looked at, with its item picture,
    // what to do, and the board button (닫기-coloured plate) that accepts or hands in the current errand.
    public sealed partial class BreadAdventure
    {
        // Rows top to bottom: the three lost items, then tidying the plaza chairs.
        private static readonly string[] BoardRowTitles = { "분실물 찾기 1", "분실물 찾기 2", "분실물 찾기 3", "광장 정리" };
        private static readonly string[] BoardRowArt = { "item_gingerbread", "item_ribbon", "item_acorn", "item_chair" };
        private static readonly Rect[] BoardRows =
        {
            new(382, 270, 229, 38), new(382, 339, 229, 38), new(382, 406, 229, 38), new(382, 475, 229, 42),
        };

        [System.NonSerialized] private GUIStyle boardTitle, boardRow, boardRowMuted, boardHeading, boardBody, boardButton;
        private int viewedBoardRow = -1; // row being looked at; -1 = the current errand

        private void SetupBoardStyles()
        {
            Font bold = Resources.Load<Font>("Fonts/Gaegu-Bold"), regular = Resources.Load<Font>("Fonts/Gaegu-Regular");
            if (bold == null) bold = koreanFont;
            if (regular == null) regular = bold;
            boardTitle = HudStyle(bold, 30, TextAnchor.MiddleCenter, HudInk);
            boardRow = HudStyle(bold, 22, TextAnchor.MiddleCenter, HudInk);
            boardRowMuted = HudStyle(bold, 22, TextAnchor.MiddleCenter, new Color(.23f, .16f, .18f, .45f));
            boardHeading = HudStyle(bold, 20, TextAnchor.MiddleCenter, HudInk);
            boardBody = HudStyle(regular, 19, TextAnchor.UpperCenter, HudInk);
            boardButton = HudStyle(bold, 22, TextAnchor.MiddleCenter, HudInk);
        }

        // progress.errand: 0 = nothing taken yet, 1-3 = finding lost item 0-2, ChairErrand = chairs, ErrandsDone = all done.
        private static int RowErrand(int row) => row < 3 ? row + 1 : ChairErrand;

        private int CurrentBoardRow => progress.errand >= ErrandsDone ? 3 : progress.errand == 0 ? 0 : progress.errand == ChairErrand ? 3 : progress.errand - 1;

        private void DrawNoticeBoard()
        {
            if (boardTitle == null) SetupBoardStyles();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), new Color(40 / 255f, 28 / 255f, 36 / 255f, .35f));
            Art("board_panel", new Rect(265, 26, 751, 661));
            GUI.Label(new Rect(524, 147, 233, 51), "광장 게시판", boardTitle);

            int current = CurrentBoardRow;
            int shown = viewedBoardRow < 0 ? current : viewedBoardRow;
            for (int row = 0; row < BoardRows.Length; row++)
            {
                Rect text = BoardRows[row];
                Rect plate = new(text.x - 8, text.y - 12, text.width + 16, text.height + 24);
                bool done = progress.errand > RowErrand(row) || progress.errand >= ErrandsDone;
                bool open = done || row == current;
                bool hovered = plate.Contains(pointer);
                if (row == shown) Fill(new Rect(plate.x + 2, plate.yMax - 7, plate.width - 4, 3), new Color(.85f, .55f, .25f, .8f));
                Color previous = GUI.color;
                if (hovered) GUI.color = new Color(1, .93f, .82f);
                GUI.Label(text, done ? BoardRowTitles[row] + "  · 완료" : BoardRowTitles[row], open ? boardRow : boardRowMuted);
                GUI.color = previous;
                if (Clicked(plate, hovered)) viewedBoardRow = row;
            }

            GUI.Label(new Rect(703, 276, 158, 28), "마을 안내", boardHeading);
            Art(BoardRowArt[shown], new Rect(739, 310, 86, 86));
            GUI.Label(new Rect(660, 402, 245, 68), BoardDescription(shown, current), boardBody);

            // The button only belongs to the errand that is up now.
            if (shown == current && progress.errand < ErrandsDone)
            {
                bool chairs = progress.errand == ChairErrand;
                string caption = progress.errand == 0 ? "의뢰 받기" : chairs ? "정리 다 했어요" : "물건 돌려주기";
                Rect plateRect = new(660, 471, 245, 46);
                bool enabled = CanAdvanceErrand;
                bool hovered = enabled && plateRect.Contains(pointer);
                Color previous = GUI.color;
                GUI.color = !enabled ? new Color(1, 1, 1, .5f) : hovered ? new Color(1, .95f, .86f) : Color.white;
                SlicedArt("board_button", plateRect, 16);
                GUI.Label(new Rect(660, 476, 245, 36), caption, boardButton);
                GUI.color = previous;
                if (enabled && Clicked(plateRect, hovered)) { AdvanceVillageErrand(); viewedBoardRow = -1; }
            }

            Rect close = new(797, 539, 129, 37);
            if (Clicked(close, close.Contains(pointer))) CloseOverlay();
            GUI.Label(new Rect(801, 543, 121, 29), "닫기", boardHeading);
        }

        private string BoardDescription(int row, int current)
        {
            bool done = progress.errand > RowErrand(row) || progress.errand >= ErrandsDone;
            // Errands read "<place>의 <item>"; the board names the item and gives the place once it's taken.
            string item = row < 3 ? Errands[row] : "", place = "";
            int split = item.LastIndexOf("의 ", System.StringComparison.Ordinal);
            if (split > 0) { place = item[..split]; item = item[(split + 2)..]; }
            string task = row < 3 ? "마을에서 " + new[] { "진저브레드쿠키", "리본", "도토리" }[row] + Josa(new[] { "진저브레드쿠키", "리본", "도토리" }[row], "을", "를") + " 찾아주세요." : "쓰러진 의자를 세워 주세요.";
            if (done) return task + "\n해결한 의뢰예요. 고마워요!";
            if (row != current) return task + "\n앞의 의뢰를 끝내면 열려요.";
            // Second lines stay short so the text never runs into the button (two lines fit the box).
            if (progress.errand == 0) return task + "\n의뢰를 받고 찾으러 가요.";
            if (row == 3)
                return ChairsLeft == 0 ? "의자를 모두 세웠어요!\n알려 주면 6코인을 받아요." : $"{task}\n세운 의자 {ChairCount - ChairsLeft} / {ChairCount}";
            return CanAdvanceErrand ? task + "\n돌려주면 6코인을 받아요." : task + $"\n{place}에 있어요.";
        }
    }
}
