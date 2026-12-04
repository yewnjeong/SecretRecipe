using UnityEngine;

namespace BreadPrototype
{
    // 불빛 일렁임: makes a Light flicker like a hearth or a candle (intensity and a little colour).
    // Put it on any Light in the scene; the Light's own intensity is the middle of the flicker.
    [RequireComponent(typeof(Light))]
    public class FxFlicker : MonoBehaviour
    {
        [Tooltip("밝기가 흔들리는 정도 (0 = 그대로, 0.3 = ±30%)")]
        [Range(0, 1)] public float amount = 0.25f;
        [Tooltip("흔들리는 빠르기")]
        public float speed = 6f;
        [Tooltip("어두워질 때 기우는 색 (불씨가 사그라드는 느낌)")]
        public Color dimColor = new(1f, 0.45f, 0.18f);
        [Tooltip("위치도 살짝 흔들기 (m) — 그림자가 일렁여요")]
        public float wobble = 0.03f;

        private Light lit;
        private float baseIntensity;
        private Color baseColor;
        private Vector3 basePosition;
        private float seed;

        private void Awake()
        {
            lit = GetComponent<Light>();
            baseIntensity = lit.intensity;
            baseColor = lit.color;
            basePosition = transform.localPosition;
            seed = Random.value * 100;
        }

        private void Update()
        {
            float t = Time.time * speed + seed;
            // Two layers of noise: a slow breath and a quick crackle.
            float n = Mathf.PerlinNoise(t * .35f, seed) * .65f + Mathf.PerlinNoise(t, seed + 7) * .35f;
            float k = (n - .5f) * 2; // -1..1
            lit.intensity = baseIntensity * (1 + k * amount);
            lit.color = Color.Lerp(baseColor, dimColor, Mathf.Clamp01(-k) * .5f);
            if (wobble > 0)
                transform.localPosition = basePosition + new Vector3(Mathf.PerlinNoise(t * .5f, 3) - .5f, Mathf.PerlinNoise(t * .5f, 9) - .5f, 0) * wobble * 2;
        }

        private void OnDisable()
        {
            if (lit == null) return;
            lit.intensity = baseIntensity;
            lit.color = baseColor;
            transform.localPosition = basePosition;
        }
    }
}
