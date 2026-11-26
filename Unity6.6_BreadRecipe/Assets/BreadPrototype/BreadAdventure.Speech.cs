using UnityEngine;

namespace BreadPrototype
{
    // Explore HUD and NPC speech bubble, laid out in the UI layout editor (UI_Editor/layout.json,
    // screens "탐험 HUD" and "NPC 대화"). Coordinates are the 1280x720 UI canvas.
    public sealed partial class BreadAdventure
    {
        private static readonly Color HudInk = C("#3B2A2F"), SpeakerInk = C("#5E270D"), ContinueInk = C("#A0522D");
        private const float TypeCharsPerSecond = 28, PortraitFps = 8;
        private const int PortraitFrames = 8;

        [System.NonSerialized] private GUIStyle hudStory, hudTitle, hudGoal, hudNumber, hudPrompt, speechName, speechText, speechContinue;

        // Who is talking (null for letters and other narration) and when the current line started typing.
        private string speakerName, speakerSpecies;
        private float dialogueStart;

        private void SetupSpeechStyles()
        {
            Font bold = Resources.Load<Font>("Fonts/Gaegu-Bold"), regular = Resources.Load<Font>("Fonts/Gaegu-Regular");
            if (bold == null) bold = koreanFont;
            if (regular == null) regular = bold;
            hudStory = HudStyle(bold, 19, TextAnchor.MiddleLeft, HudInk);
            hudTitle = HudStyle(bold, 34, TextAnchor.MiddleLeft, HudInk);
            hudGoal = HudStyle(regular, 18, TextAnchor.MiddleLeft, HudInk);
            hudNumber = HudStyle(bold, 28, TextAnchor.MiddleCenter, HudInk);
            hudPrompt = HudStyle(bold, 30, TextAnchor.MiddleCenter, HudInk);
            speechName = HudStyle(bold, 30, TextAnchor.MiddleCenter, SpeakerInk);
            speechText = HudStyle(regular, 21, TextAnchor.UpperLeft, HudInk);
            speechContinue = HudStyle(bold, 18, TextAnchor.MiddleRight, ContinueInk);
        }

        private static GUIStyle HudStyle(Font font, int size, TextAnchor align, Color color)
        {
            var style = new GUIStyle(GUI.skin.label) { font = font, fontSize = size, alignment = align, wordWrap = true, clipping = TextClipping.Overflow };
            style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = color;
            return style;
        }

        // ---------- explore HUD ----------

        private void DrawQuestCard()
        {
            if (hudTitle == null) SetupSpeechStyles();
            Art("hud_quest_panel", new Rect(24, 19, 523, 142));
            GUI.Label(new Rect(60, 31, 148, 44), Finished ? "가게 오픈" : $"이야기 {progress.quest + 1:00} / 08", hudStory);
            GUI.Label(new Rect(60, 69, 280, 38), Finished ? HomeName : progress.prologue ? Current.Name : "첫 편지", hudTitle);
            FitLabel(new Rect(60, 109, 300, 28), Objective(), hudGoal, 13);
            // The panel's side tab carries the coins and the village's goodwill.
            Art("hud_coin", new Rect(408, 76, 22, 22));
            GUI.Label(new Rect(409, 67, 76, 42), Coins.ToString(), hudNumber);
            Art("hud_heart", new Rect(468, 76, 21, 21));
            GUI.Label(new Rect(468, 67, 76, 42), progress.goodwill.ToString(), hudNumber);
        }

        // One line that shrinks (down to minSize) instead of wrapping when the text is longer than the box.
        private static void FitLabel(Rect rect, string text, GUIStyle style, int minSize)
        {
            int size = style.fontSize;
            var content = new GUIContent(text);
            style.wordWrap = false;
            while (style.fontSize > minSize && style.CalcSize(content).x > rect.width) style.fontSize--;
            GUI.Label(rect, content, style);
            style.fontSize = size;
            style.wordWrap = true;
        }

        private void DrawInteractPrompt(string text)
        {
            if (hudPrompt == null) SetupSpeechStyles();
            GUI.Label(new Rect(241, 590, 798, 48), text, hudPrompt);
        }

        // ---------- NPC speech ----------

        // Called right after a talk opened the dialogue, with the NPC standing at that spot (or null).
        private void SetSpeaker(NpcGreeter greeter)
        {
            speakerName = greeter != null ? greeter.SpeakerName : null;
            speakerSpecies = greeter != null ? greeter.Species : null;
        }

        private bool DialogueTyped => (Now - dialogueStart) * TypeCharsPerSecond >= (dialogue?.Length ?? 0);

        // E (or a click on "계속"): the first press finishes the line being typed, the next one closes it.
        private void AdvanceDialogue()
        {
            if (!DialogueTyped) dialogueStart = Now - 1000;
            else CloseOverlay();
        }

        private void DrawSpeech()
        {
            if (speechText == null) SetupSpeechStyles();
            string text = dialogue ?? "";
            int shown = Mathf.Clamp(Mathf.FloorToInt((Now - dialogueStart) * TypeCharsPerSecond), 0, text.Length);
            bool typed = shown >= text.Length;
            bool named = !string.IsNullOrEmpty(speakerName);

            // The bubble keeps its bottom (and tail) above the NPC and grows upward for longer lines.
            Rect textBox = new(906, 303, 288, 96);
            float needed = speechText.CalcHeight(new GUIContent(text), textBox.width);
            float grow = Mathf.Max(0, needed - textBox.height) + (named ? 0 : -28);
            Rect bubble = new(888, 249 - grow, 318, 222 + grow);

            DrawPortrait(new Rect(992, 456, 261, 338));
            Art("dialogue_bubble", bubble);
            if (named) GUI.Label(new Rect(968, bubble.y + 23, 150, 28), speakerName, speechName);
            float textTop = bubble.y + (named ? 54 : 26);
            GUI.Label(new Rect(textBox.x, textTop, textBox.width, needed + 4), text.Substring(0, shown), speechText);

            Rect next = new(1032, bubble.yMax - 79, 132, 26);
            if (typed)
            {
                // A gentle blink tells the player the line is complete.
                Color previous = GUI.color;
                GUI.color = new Color(1, 1, 1, .55f + .45f * Mathf.Abs(Mathf.Sin(Now * 3)));
                GUI.Label(next, "[E] 계속", speechContinue);
                GUI.color = previous;
            }
            if (Clicked(bubble, bubble.Contains(pointer))) AdvanceDialogue();
        }

        // The talking NPC waving, rendered from its rigged model (Resources/BakeUI/npc/<Species>/wave_XX).
        private void DrawPortrait(Rect area)
        {
            if (string.IsNullOrEmpty(speakerSpecies)) return;
            int frame = Mathf.FloorToInt(Now * PortraitFps) % PortraitFrames;
            string name = $"npc/{speakerSpecies}/wave_{frame:00}";
            if (!bakeArt.TryGetValue(name, out Texture2D texture))
                bakeArt[name] = texture = Resources.Load<Texture2D>("BakeUI/" + name);
            if (texture == null) return;
            // Same height for every NPC; width follows the picture, centred on the spot under the bubble's tail.
            float width = area.height * texture.width / texture.height;
            GUI.DrawTexture(new Rect(area.center.x - width / 2, area.y, width, area.height), texture, ScaleMode.StretchToFill);
        }
    }
}
