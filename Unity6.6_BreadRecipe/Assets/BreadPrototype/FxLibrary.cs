using System;
using System.Collections.Generic;
using UnityEngine;

namespace BreadPrototype
{
    // 이펙트 · FX: the game's one-shot effects, all editable in the scene.
    //  - World effects ("놀람 !", "하트" …) are the particle objects under "이벤트 원본". They stay switched off;
    //    the game copies one where something happens and plays it. Edit them like any particle system
    //    (turn one on to preview, switch it back off when done). Delete one to drop that effect.
    //  - Screen effects (baking, stamps, coins) are drawn over the UI; their settings are the "UI 연출" list below.
    public class FxLibrary : MonoBehaviour
    {
        [Tooltip("월드 이벤트 이펙트 원본이 모여 있는 곳 (꺼진 채로 두세요)")]
        public Transform eventRoot;

        [Serializable]
        public class UiBurst
        {
            public string name = "새 연출";
            public Texture2D texture;
            [Tooltip("한 번에 튀어나오는 개수")] public int count = 10;
            [Tooltip("시작 위치가 흩어지는 반경 (화면 px)")] public float radius = 8;
            [Tooltip("최소/최대 속도 (px/초)")] public Vector2 speed = new(80, 220);
            [Tooltip("튀는 방향 (도, -90 = 위)")] public float direction = -90;
            [Tooltip("방향 주변으로 퍼지는 각도 (360 = 사방)")] [Range(0, 360)] public float spread = 360;
            [Tooltip("아래로 당기는 힘 (음수면 위로 떠오름)")] public float gravity = 300;
            [Tooltip("공기 저항")] public float drag = 1.5f;
            [Tooltip("최소/최대 수명 (초)")] public Vector2 lifetime = new(.5f, .9f);
            [Tooltip("최소/최대 크기 (px)")] public Vector2 size = new(16, 30);
            [Tooltip("끝날 때 크기 배율")] public float endSize = .4f;
            [Tooltip("최대 회전 속도 (도/초)")] public float spin = 180;
            [Tooltip("하나씩 무작위로 고르는 색")] public Color[] colors = { Color.white };
        }

        [Tooltip("화면(UI) 위에 그리는 연출")]
        public List<UiBurst> uiBursts = new();

        private struct Bit
        {
            public UiBurst burst;
            public Vector2 position, velocity;
            public float age, life, size, rotation, spinRate;
            public Color color;
        }

        private readonly List<Bit> bits = new();
        private readonly Dictionary<string, GameObject> templates = new();
        private readonly Dictionary<string, float> emitDebt = new();
        private readonly List<(Transform fx, Transform target, Vector3 offset)> followers = new();

        // ------------------------------------------------------------ world

        private GameObject Template(string key)
        {
            if (templates.TryGetValue(key, out GameObject found) && found != null) return found;
            if (eventRoot == null) return null;
            Transform child = eventRoot.Find(key);
            templates[key] = child != null ? child.gameObject : null;
            return templates[key];
        }

        // Plays a copy of the template named key at position; with follow it keeps the same offset from that object.
        public void Play(string key, Vector3 position, Transform follow = null)
        {
            GameObject template = Template(key);
            if (template == null) return;
            GameObject copy = Instantiate(template, position, template.transform.rotation);
            copy.name = key;
            copy.transform.localScale = template.transform.lossyScale;
            copy.SetActive(true);
            float longest = .5f;
            foreach (var ps in copy.GetComponentsInChildren<ParticleSystem>())
            {
                var main = ps.main;
                main.loop = false;
                longest = Mathf.Max(longest, main.startDelay.constantMax + main.duration + main.startLifetime.constantMax);
                ps.Play(false);
            }
            Destroy(copy, longest + .2f);
            if (follow != null) followers.Add((copy.transform, follow, position - follow.position));
        }

        private void LateUpdate()
        {
            for (int i = followers.Count - 1; i >= 0; i--)
            {
                var (fx, target, offset) = followers[i];
                if (fx == null || target == null) { followers.RemoveAt(i); continue; }
                fx.position = target.position + offset;
            }
        }

        // ------------------------------------------------------------ screen (canvas coordinates, 1280x720)

        private UiBurst Burst(string key)
        {
            foreach (var b in uiBursts) if (b.name == key) return b;
            return null;
        }

        public void PlayUi(string key, Vector2 canvasPoint, float amount = 1)
        {
            if (Burst(key) is not UiBurst burst) return;
            int n = Mathf.Max(1, Mathf.RoundToInt(burst.count * amount));
            for (int i = 0; i < n; i++) Spawn(burst, canvasPoint);
        }

        // A steady stream from somewhere in area (call every frame while it should run).
        public void EmitUi(string key, Rect area, float perSecond)
        {
            if (Burst(key) is not UiBurst burst) return;
            emitDebt.TryGetValue(key, out float debt);
            debt += perSecond * Time.unscaledDeltaTime;
            while (debt >= 1)
            {
                debt--;
                Spawn(burst, new Vector2(UnityEngine.Random.Range(area.xMin, area.xMax), UnityEngine.Random.Range(area.yMin, area.yMax)));
            }
            emitDebt[key] = debt;
        }

        private void Spawn(UiBurst burst, Vector2 at)
        {
            float angle = (burst.direction + UnityEngine.Random.Range(-.5f, .5f) * burst.spread) * Mathf.Deg2Rad;
            Vector2 dir = new(Mathf.Cos(angle), Mathf.Sin(angle));
            Color color = burst.colors is { Length: > 0 } ? burst.colors[UnityEngine.Random.Range(0, burst.colors.Length)] : Color.white;
            bits.Add(new Bit
            {
                burst = burst,
                position = at + UnityEngine.Random.insideUnitCircle * burst.radius,
                velocity = dir * UnityEngine.Random.Range(burst.speed.x, burst.speed.y),
                life = Mathf.Max(.05f, UnityEngine.Random.Range(burst.lifetime.x, burst.lifetime.y)),
                size = UnityEngine.Random.Range(burst.size.x, burst.size.y),
                rotation = UnityEngine.Random.Range(0, 360f),
                spinRate = UnityEngine.Random.Range(-burst.spin, burst.spin),
                color = color,
            });
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                Bit b = bits[i];
                b.age += dt;
                if (b.age >= b.life) { bits.RemoveAt(i); continue; }
                b.velocity.y += b.burst.gravity * dt;
                b.velocity *= Mathf.Exp(-b.burst.drag * dt);
                b.position += b.velocity * dt;
                b.rotation += b.spinRate * dt;
                bits[i] = b;
            }
        }

        // Called from OnGUI (Repaint) with the canvas matrix already set.
        public void DrawUi()
        {
            if (bits.Count == 0) return;
            Matrix4x4 keep = GUI.matrix;
            Color tint = GUI.color;
            foreach (Bit b in bits)
            {
                if (b.burst.texture == null) continue;
                float t = b.age / b.life;
                float size = b.size * Mathf.Lerp(1, b.burst.endSize, t) * Mathf.Min(1, t * 8 + .4f);
                float alpha = Mathf.Min(1, t * 10) * (t < .55f ? 1 : 1 - (t - .55f) / .45f);
                GUI.matrix = keep * Matrix4x4.TRS(b.position, Quaternion.Euler(0, 0, b.rotation), Vector3.one) * Matrix4x4.Translate(-b.position);
                GUI.color = new Color(b.color.r, b.color.g, b.color.b, b.color.a * alpha);
                GUI.DrawTexture(new Rect(b.position.x - size / 2, b.position.y - size / 2, size, size), b.burst.texture);
            }
            GUI.matrix = keep;
            GUI.color = tint;
        }

        public void ClearUi() => bits.Clear();
    }
}
