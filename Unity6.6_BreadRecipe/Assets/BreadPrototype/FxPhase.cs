using UnityEngine;

namespace BreadPrototype
{
    // 시간대 이펙트: lets a particle effect (and any Lights under it) run only in the chosen times of day.
    // Particles already in the air finish their life instead of popping out.
    public class FxPhase : MonoBehaviour
    {
        public bool day = true, afternoon = true, night = true;

        private DayCycle cycle;
        private ParticleSystem[] systems;
        private Light[] lights;
        private bool? shown;

        private void Start()
        {
            cycle = FindAnyObjectByType<DayCycle>();
            systems = GetComponentsInChildren<ParticleSystem>(true);
            lights = GetComponentsInChildren<Light>(true);
        }

        private void Update()
        {
            DayCycle.Phase phase = cycle != null ? cycle.Current : DayCycle.Phase.Day;
            bool show = phase switch { DayCycle.Phase.Afternoon => afternoon, DayCycle.Phase.Night => night, _ => day };
            if (shown == show) return;
            shown = show;
            foreach (var ps in systems)
            {
                var emission = ps.emission;
                emission.enabled = show;
                if (show && !ps.isPlaying) ps.Play(false);
            }
            foreach (var l in lights) l.enabled = show;
        }
    }
}
