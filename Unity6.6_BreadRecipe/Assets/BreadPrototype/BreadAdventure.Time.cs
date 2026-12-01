using UnityEngine;

namespace BreadPrototype
{
    // 하루 흐름: the scene's DayCycle keeps the clock and the looks; the game decides when time runs
    // (only while exploring), saves it, and tells the player when the light changes.
    public sealed partial class BreadAdventure
    {
        [SerializeField] private DayCycle dayCycle;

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
    }
}
