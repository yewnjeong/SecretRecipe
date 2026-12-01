using UnityEngine;

namespace BreadPrototype
{
    // 밤 불빛: a point light that DayCycle turns on in the afternoon and night (street lamps, lanterns, shop doors).
    // Move, copy or delete these freely in the scene; colour and range come from the Light itself.
    // The Light is saved switched off so the edited scene stays in daylight (DayCycle's "미리보기 · 밤" shows them).
    [RequireComponent(typeof(Light))]
    public class NightLight : MonoBehaviour
    {
        [Tooltip("밤에 가장 밝을 때의 밝기")]
        public float intensity = 5f;
        [Tooltip("블룸이 걸리는 작은 전구 크기 (m, 0이면 전구 없이 빛만)")]
        public float bulbSize = 0.22f;

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.75f, 0.4f, 0.9f);
            Gizmos.DrawSphere(transform.position, 0.12f);
        }

        private void OnDrawGizmosSelected()
        {
            var light = GetComponent<Light>();
            Gizmos.color = new Color(1f, 0.75f, 0.4f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, light != null ? light.range : 1f);
        }
    }
}
