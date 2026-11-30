using UnityEngine;

namespace BreadPrototype
{
    // 하루 흐름: the scene's DayCycle keeps the clock and the looks; the game decides when time runs
    // (only while exploring), saves it, and tells the player when the light changes.
    public sealed partial class BreadAdventure
    {
        [SerializeField] private DayCycle dayCycle;
        [System.NonSerialized] private GUIStyle clockStyle, clockIcon;
        private static readonly string[] PhaseNames = { "낮", "오후", "밤" };
        private static readonly string[] PhaseIcons = { "☀", "☀", "☾" };
        private static readonly Color[] PhaseInks = { C("#F2B33D"), C("#EE7B45"), C("#7C8FD8") };

        private void InitDayCycle()
        {
            if (dayCycle == null) dayCycle = FindAnyObjectByType<DayCycle>();
            if (dayCycle == null) return;
            dayCycle.Restore(progress.dayClock, progress.dayNumber);
            dayCycle.PhaseChanged -= OnPhaseChanged;
            dayCycle.PhaseChanged += OnPhaseChanged;
        }

        // Called every frame before the mode early-outs: the clock runs only while the player is free to walk.
        private void SyncDayCycle()
        {
            if (dayCycle == null) return;
            dayCycle.Running = mode == ScreenMode.Explore;
            dayCycle.Indoors = room != Room.Village;
        }

        private void SaveDayCycle()
        {
            if (dayCycle == null) return;
            progress.dayClock = dayCycle.Clock;
            progress.dayNumber = dayCycle.Day;
        }

        private void OnPhaseChanged(DayCycle.Phase phase)
        {
            Notify(phase switch
            {
                DayCycle.Phase.Afternoon => "해가 기울기 시작했어. 마을이 노을빛으로 물들어.",
                DayCycle.Phase.Night => "밤이 찾아왔어. 가로등에 하나둘 불이 켜져.",
                _ => $"새 아침이 밝았어! {dayCycle.Day}일째 날이야."
            });
            Save();
        }

        // Top-right badge: the time of day, the day count and how far through this part of the day it is.
        private void DrawClock()
        {
            if (dayCycle == null) return;
            if (clockStyle == null)
            {
                if (hudStory == null) SetupSpeechStyles();
                clockStyle = new GUIStyle(hudStory) { fontSize = 22, alignment = TextAnchor.MiddleLeft };
                Font symbols = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Symbol", "Malgun Gothic" }, 32);
                clockIcon = new GUIStyle(GUI.skin.label) { font = symbols, fontSize = 28, alignment = TextAnchor.MiddleCenter };
            }
            int phase = (int)dayCycle.Current;
            Rect box = new(1086, 24, 170, 58);
            Fill(new Rect(box.x + 3, box.y + 4, box.width, box.height), new Color(.15f, .09f, .14f, .22f));
            Fill(box, new Color(1f, .95f, .86f, .94f));
            clockIcon.normal.textColor = PhaseInks[phase];
            GUI.Label(new Rect(box.x + 6, box.y + 4, 42, 42), PhaseIcons[phase], clockIcon);
            GUI.Label(new Rect(box.x + 50, box.y + 4, 116, 40), $"{PhaseNames[phase]} · {dayCycle.Day}일째", clockStyle);
            Fill(new Rect(box.x + 12, box.y + 46, box.width - 24, 5), new Color(.45f, .35f, .3f, .2f));
            Fill(new Rect(box.x + 12, box.y + 46, (box.width - 24) * dayCycle.PhaseProgress, 5), PhaseInks[phase]);
        }
    }
}
