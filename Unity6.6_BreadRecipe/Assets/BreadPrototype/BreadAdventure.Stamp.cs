using UnityEngine;

namespace BreadPrototype
{
    // 산책 도장 game, laid out in the UI layout editor (UI_Editor/layout.json, screen "산책 도장").
    // The panel is the editor's image; its five baked arrow keys are covered by blank keys cut from the
    // same art (UI_Editor/tools/make_stamp_keys.py) so the random sequence can be drawn on top.
    public sealed partial class BreadAdventure
    {
        private static readonly string[] StampPlaces = { "서쪽 골목", "북쪽 과수원 길", "동쪽 덜컹상회 뒤뜰" };
        // Left edge of each baked key on screen (panel at 293,70; keys 70x71 at y 467, cut with a 3px margin).
        private static readonly float[] StampKeyLefts = { 397, 500, 603, 705, 808 };

        [System.NonSerialized] private GUIStyle stampTitle, stampHint, stampPlace;

#if UNITY_EDITOR
        // TEMP: screenshot hook.
        private void DebugStamp(int done)
        {
            int[] keys = { 0, 1, 2, 3, 0 };
            keys.CopyTo(stampSequence, 0);
            stampProgress = done;
            feedback = "";
            mode = ScreenMode.Stamp;
        }
#endif

        private void SetupStampStyles()
        {
            Font bold = Resources.Load<Font>("Fonts/Gaegu-Bold"), regular = Resources.Load<Font>("Fonts/Gaegu-Regular");
            if (bold == null) bold = koreanFont;
            if (regular == null) regular = bold;
            stampTitle = HudStyle(bold, 30, TextAnchor.MiddleCenter, HudInk);
            stampHint = HudStyle(regular, 20, TextAnchor.MiddleCenter, HudInk);
            stampPlace = HudStyle(bold, 17, TextAnchor.MiddleCenter, HudInk);
        }

        private void DrawStampGame()
        {
            if (stampTitle == null) SetupStampStyles();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), MenuDim);
            Art("stamp_note_panel", new Rect(293, 70, 677, 572));
            GUI.Label(new Rect(573, 180, 134, 40), "산책 도장", stampTitle);
            DrawStampSlots();
            FitLabel(new Rect(389, 397, 499, 28), string.IsNullOrEmpty(feedback) ? "순서대로 방향키(WASD)를 눌러요." : feedback, stampHint, 14);

            for (int i = 0; i < stampSequence.Length; i++)
            {
                bool current = i == stampProgress;
                Rect key = new(StampKeyLefts[i] - 3, 464, 76, 77);
                Art(current ? "stamp_note_key_orange" : "stamp_note_key_green", key);
                Matrix4x4 original = GUI.matrix;
                Rotate(StampArrowAngles[stampSequence[i]], key.center);
                Art(current ? "stamp_note_arrow_orange" : "stamp_note_arrow_green", key);
                GUI.matrix = original;
            }

            Rect close = new(856, 154, 52, 50);
            if (Clicked(close, close.Contains(pointer))) CloseOverlay();
        }

        // The three walk stamps: places already stamped today carry the inked paw, and the one being
        // stamped now breathes a little so it's clear which it is.
        private void DrawStampSlots()
        {
            const float size = 92;
            for (int i = 0; i < StampPlaces.Length; i++)
            {
                Vector2 centre = new(490 + i * 150, 316);
                bool done = (progress.dailyScore & (1 << i)) != 0, current = i == stampIndex && !done;
                float s = current ? size * (1 + Mathf.Sin(Now * 4) * 0.03f) : size;
                Color previous = GUI.color;
                if (current) GUI.color = new Color(1f, .78f, .55f);
                Art("stamp_slot", new Rect(centre.x - s / 2, centre.y - s / 2, s, s));
                GUI.color = previous;
                if (done) Art("stamp_mark", new Rect(centre.x - 44, centre.y - 44, 88, 88));
                FitLabel(new Rect(centre.x - 70, 364, 140, 24), StampPlaces[i], stampPlace, 13);
            }
        }
    }
}
