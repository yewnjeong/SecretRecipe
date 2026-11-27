using UnityEngine;

namespace BreadPrototype
{
    // Explore HUD and NPC speech bubble, laid out in the UI layout editor (UI_Editor/layout.json,
    // screens "탐험 HUD" and "NPC 대화"). Coordinates are the 1280x720 UI canvas.
    public sealed partial class BreadAdventure
    {
        private static readonly Color HudInk = C("#3B2A2F"), SpeakerInk = C("#5E270D"), ContinueInk = C("#A0522D");
        // Lighter than HudInk, for notices that shouldn't compete with the [E] prompt.
        private static readonly Color HintInk = C("#7D6A6E");
        private const float TypeCharsPerSecond = 28, PortraitFps = 8;
        private const int PortraitFrames = 8;
        // Speech bubble size, and where its tail tip sits (x on screen, fraction of the art's width, bottom y).
        private const float SpeechScale = 1.3f, SpeechTailX = 1130, SpeechTailFraction = .76f, SpeechBottom = 471;
        // Where the player stands under narration when the layout editor has no "player_dreamy" layer.
        private static readonly Rect PlayerPortraitArea = new(1012, 464, 237, 418);

        [System.NonSerialized] private GUIStyle hudStory, hudTitle, hudGoal, hudNumber, hudPrompt, hudHint, speechName, speechText, speechContinue;

        // Who is talking (null for letters and other narration) and when the current line started typing.
        private string speakerName, speakerSpecies, lineSpeaker;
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
            hudHint = HudStyle(bold, 30, TextAnchor.MiddleCenter, HintInk);
            speechName = HudStyle(bold, Mathf.RoundToInt(30 * SpeechScale), TextAnchor.MiddleCenter, SpeakerInk);
            speechText = HudStyle(regular, Mathf.RoundToInt(21 * SpeechScale), TextAnchor.UpperLeft, HudInk);
            speechContinue = HudStyle(bold, Mathf.RoundToInt(18 * SpeechScale), TextAnchor.MiddleRight, ContinueInk);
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

        // Notices and small hints: the [E] prompt's lettering without a panel, in a lighter ink.
        // A long line shrinks to fit instead of wrapping.
        private void DrawHint(Rect rect, string text)
        {
            if (hudHint == null) SetupSpeechStyles();
            FitLabel(rect, text, hudHint, 18);
        }

        // ---------- NPC speech ----------

        // Called right after a talk opened the dialogue, with the NPC standing at that spot (or nulls).
        // The name written in the line wins over the one read from the scene.
        private void SetSpeaker(string name, string species)
        {
            speakerName = !string.IsNullOrEmpty(lineSpeaker) ? lineSpeaker : name;
            speakerSpecies = species;
        }

        // Model kind with a waving portrait, from a model object's name: "Mouse_Rigged" or "HatMouse" -> that species.
        private string PortraitSpecies(string objectName)
        {
            string species = objectName.Replace("_Rigged", "").Replace("(Clone)", "").Trim();
            return Resources.Load<Texture2D>($"BakeUI/npc/{species}/wave_00") != null ? species : null;
        }

        // The species of a walking NPC's model (the spot follows its body), e.g. 쿠왕/HatMouse.
        private string SpeciesOf(Transform body)
        {
            if (body == null) return null;
            foreach (Transform part in body.GetComponentsInChildren<Transform>())
                if (PortraitSpecies(part.name) is string species) return species;
            return null;
        }

        // Model kind of the NPC standing at a spot without an NpcGreeter or a body of its own.
        private string SpeciesNear(Vector3 spot)
        {
            string nearest = null;
            float best = 2.5f;
            foreach (Animator animator in FindObjectsByType<Animator>(FindObjectsSortMode.None))
            {
                if (hero != null && animator.transform.IsChildOf(hero)) continue;
                float distance = Vector3.ProjectOnPlane(animator.transform.position - spot, Vector3.up).magnitude;
                if (distance >= best || PortraitSpecies(animator.name) is not string species) continue;
                best = distance;
                nearest = species;
            }
            return nearest;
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
            // Layout offsets are from the 318-wide editor layout, scaled up by SpeechScale around the tail.
            const float s = SpeechScale;
            float width = 318 * s, left = SpeechTailX - SpeechTailFraction * width;
            float textWidth = 288 * s;
            float needed = speechText.CalcHeight(new GUIContent(text), textWidth);
            float grow = Mathf.Max(0, needed - 96 * s) + (named ? 0 : -28 * s);
            Rect bubble = new(left, SpeechBottom - 222 * s - grow, width, 222 * s + grow);

            DrawPortrait(new Rect(992, 456, 261, 338));
            Art("dialogue_bubble", bubble);
            if (named) FitLabel(new Rect(left + 50 * s, bubble.y + 23 * s, 210 * s, 28 * s), speakerName, speechName, 20);
            float textTop = bubble.y + (named ? 54 : 26) * s;
            GUI.Label(new Rect(left + 18 * s, textTop, textWidth, needed + 4), text.Substring(0, shown), speechText);

            Rect next = new(left + 144 * s, bubble.yMax - 79 * s, 132 * s, 26 * s);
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
        // Narration and letters, with no NPC talking, show the player character in the dreamy pose (BakeUI/player/dreamy_XX).
        private void DrawPortrait(Rect area)
        {
            int frame = Mathf.FloorToInt(Now * PortraitFps) % PortraitFrames;
            bool player = string.IsNullOrEmpty(speakerSpecies);
            string name = player ? $"player/dreamy_{frame:00}" : $"npc/{speakerSpecies}/wave_{frame:00}";
            // The player is placed in the UI layout editor (screen "NPC 대화", layer "player_dreamy").
            if (player) area = UiLayout.Rect("dialogue", "player_dreamy", PlayerPortraitArea);
            if (!bakeArt.TryGetValue(name, out Texture2D texture))
                bakeArt[name] = texture = Resources.Load<Texture2D>("BakeUI/" + name);
            if (texture == null) return;
            // Same height for every NPC; width follows the picture, centred on the spot under the bubble's tail.
            float width = area.height * texture.width / texture.height;
            GUI.DrawTexture(new Rect(area.center.x - width / 2, area.y, width, area.height), texture, ScaleMode.StretchToFill);
        }
    }
}
