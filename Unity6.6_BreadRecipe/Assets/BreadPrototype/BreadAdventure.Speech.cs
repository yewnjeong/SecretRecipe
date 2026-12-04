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
        // Bottom prompt/notice lettering at night outdoors, where the dark inks vanish into the blue dusk.
        private static readonly Color NightPromptInk = C("#FFF4DC"), NightHintInk = C("#EDE2C8");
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

        // The quest card, laid out in the UI layout editor (screen "탐험 HUD"); layer ids are the editor's.
        private const string HudScreen = "hud";
        private static readonly string[] DayIcons = { "hud_day_day", "hud_day_evening", "hud_day_night" };

        private void DrawQuestCard()
        {
            if (hudTitle == null) SetupSpeechStyles();
            Art("hud_quest_panel", UiLayout.Rect(HudScreen, "i4", new Rect(24, 19, 523, 142)));
            HudLabel("t8", new Rect(60, 31, 148, 44), Finished ? "가게 오픈" : $"이야기 {progress.quest + 1:00} / 08", hudStory);
            HudLabel("t6", new Rect(60, 69, 280, 38), Finished ? HomeName : progress.prologue ? Current.Name : "첫 편지", hudTitle);
            if (UiLayout.Find(HudScreen, "t7") is UiLayout.Layer goal && !goal.hidden)
                FitLabel(goal.Rect, Objective(), hudGoal, 13);
            else if (UiLayout.Find(HudScreen, "t7") == null) FitLabel(new Rect(60, 109, 300, 28), Objective(), hudGoal, 13);
            // The day count, with the time of day's icon in front of it.
            int day = dayCycle != null ? dayCycle.Day : Mathf.Max(1, progress.dayNumber);
            int phase = dayCycle != null ? (int)dayCycle.Current : 0;
            if (UiLayout.Find(HudScreen, "day_icon") is UiLayout.Layer icon && !icon.hidden)
                WithOpacity(icon, () => Art(DayIcons[phase], icon.Rect));
            HudLabel("tmx2xwjnnbqg", null, $"{day}일차", hudStory);
            // The panel's side tab carries the coins and the village's goodwill.
            Art("hud_coin", UiLayout.Rect(HudScreen, "imwxk71jf08k", new Rect(408, 76, 22, 22)));
            HudLabel("tmwxk71jfs06", new Rect(409, 67, 76, 42), Coins.ToString(), hudNumber);
            Art("hud_heart", UiLayout.Rect(HudScreen, "imwxk71jf8kx", new Rect(468, 76, 21, 21)));
            HudLabel("tmwxk71jfeea", new Rect(468, 67, 76, 42), progress.goodwill.ToString(), hudNumber);
        }

        private void HudLabel(string id, Rect? fallback, string text, GUIStyle style) => ScreenLabel(HudScreen, id, fallback, text, style);

        // A text layer of an editor screen: place and lettering from the editor, words from the game.
        // Without the layer, the fallback rect (or nothing, when there is none).
        private void ScreenLabel(string screen, string id, Rect? fallback, string text, GUIStyle style)
        {
            UiLayout.Layer layer = UiLayout.Find(screen, id);
            if (layer == null) { if (fallback is Rect r) FitText(r, text, style); return; }
            if (!layer.hidden) LayerLabel(layer.Rect, text, style, layer, 1);
        }

        // A picture layer of an editor screen drawn with the game's art; returns where it went.
        private Rect ScreenArt(string screen, string id, string art, Rect fallback)
        {
            UiLayout.Layer layer = UiLayout.Find(screen, id);
            if (layer == null) { Art(art, fallback); return fallback; }
            if (!layer.hidden) WithOpacity(layer, () => Art(art, layer.Rect));
            return layer.Rect;
        }

        // Every game label goes through here so no text spills out of (or past) its box: a box shorter than
        // two lines keeps the text on one line and shrinks it to the width (no lone "상" on a second line);
        // a taller box wraps and shrinks until the lines fit its height. Never below 60% of the style's size.
        private static void FitText(Rect rect, string text, GUIStyle style) => FitText(rect, new GUIContent(text), style);

        private static void FitText(Rect rect, GUIContent content, GUIStyle style)
        {
            int size = style.fontSize;
            bool wrap = style.wordWrap;
            string text = content.text;
            if (size > 0 && !string.IsNullOrEmpty(text) && rect.width > 1 && rect.height > 1)
            {
                int min = Mathf.Max(8, Mathf.RoundToInt(size * .6f));
                style.wordWrap = false;
                float lineHeight = style.CalcSize(new GUIContent("가")).y;
                if (text.IndexOf('\n') < 0 && rect.height < lineHeight * 1.8f)
                {
                    while (style.fontSize > min && style.CalcSize(content).x > rect.width) style.fontSize--;
                    // Still too long at the smallest size: wrapping beats running off the box.
                    if (style.CalcSize(content).x > rect.width) style.wordWrap = wrap;
                }
                else if (wrap)
                {
                    style.wordWrap = true;
                    while (style.fontSize > min && style.CalcHeight(content, rect.width) > rect.height) style.fontSize--;
                }
                else
                    while (style.fontSize > min && (style.CalcSize(content).x > rect.width || style.CalcSize(content).y > rect.height))
                        style.fontSize--;
            }
#if UNITY_EDITOR
            // Text that still overflows at the smallest size needs a bigger box in the layout editor.
            if (size > 0 && !string.IsNullOrEmpty(text) && rect.width > 1 && rect.height > 1 &&
                (style.wordWrap ? style.CalcHeight(content, rect.width) > rect.height + 2 : style.CalcSize(content).x > rect.width + 2) &&
                overflowReported.Add(text))
                Debug.LogWarning($"[UI 넘침] \"{text}\" 가 {rect.width:0}x{rect.height:0} 칸을 넘어요 (최소 글자 크기 {style.fontSize}).");
#endif
            GUI.Label(rect, content, style);
            style.fontSize = size;
            style.wordWrap = wrap;
        }

#if UNITY_EDITOR
        private static readonly System.Collections.Generic.HashSet<string> overflowReported = new();
#endif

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
            SetInk(hudPrompt, NightOutside ? NightPromptInk : HudInk);
            FitText(new Rect(241, 590, 798, 48), text, hudPrompt);
        }

        private bool NightOutside => dayCycle != null && dayCycle.Current == DayCycle.Phase.Night && room == Room.Village;

        private static void SetInk(GUIStyle style, Color color)
            => style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = color;

        // Notices and small hints: the [E] prompt's lettering without a panel, in a lighter ink.
        // A long line shrinks to fit instead of wrapping.
        private void DrawHint(Rect rect, string text)
        {
            if (hudHint == null) SetupSpeechStyles();
            SetInk(hudHint, NightOutside ? NightHintInk : HintInk);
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
            foreach (Transform part in body.GetComponentsInChildren<Transform>(true))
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

        // Model kind of the NPC called by that name ("라떼: ..."): the guard, a greeter, or a named object in this room.
        private string SpeciesNamed(string npcName)
        {
            if (guard != null && guard.name == npcName && (SpeciesOf(guard) ?? SpeciesNear(guard.position)) is string guardSpecies)
                return guardSpecies;
            foreach (NpcGreeter greeter in FindObjectsByType<NpcGreeter>(FindObjectsSortMode.None))
                if (greeter.SpeakerName == npcName && PortraitSpecies(greeter.Species) is string species) return species;
            if (area != null)
                foreach (Transform part in area.GetComponentsInChildren<Transform>())
                    if (part.name == npcName && SpeciesOf(part) is string species) return species;
            // A hint can quote an owner from another room (e.g. 라떼 while in the village).
            if (HasLayout)
                foreach (var layout in layouts)
                    if (layout.root != null && layout.root != area)
                        foreach (Transform part in layout.root.GetComponentsInChildren<Transform>(true))
                            if (part.name == npcName && SpeciesOf(part) is string species) return species;
            return null;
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
                FitText(next, "[E] 계속", speechContinue);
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
            // A letter ("몽실의 편지: …") shows the painted mailbox from the title screen, open with the letter and
            // croissants spilling out, where the player would stand.
            bool letter = player && speakerName != null && speakerName.Contains("편지");
            string name = letter ? "title_paint/mailbox_open" : player ? $"player/dreamy_{frame:00}" : $"npc/{speakerSpecies}/wave_{frame:00}";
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
