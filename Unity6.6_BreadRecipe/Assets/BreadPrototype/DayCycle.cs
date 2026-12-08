using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace BreadPrototype
{
    // 하루 흐름: 낮 → 오후(노을) → 밤 → 다음 날 아침.
    // One day is a 0..1 clock that only runs while the game says so (exploring), so talks, baking and menus
    // never eat daylight. Each phase has a full look (sun, ambient, fog, sky, post volume, lamps, fireflies)
    // and the clock blends neighbouring looks across a short dusk/dawn window.
    // Put it on a scene object; the game drives Running/Indoors and saves Clock/Day.
    public class DayCycle : MonoBehaviour
    {
        public enum Phase { Day, Afternoon, Night }

        [Serializable]
        public class Look
        {
            [Header("해 · 달")]
            public Color sunColor = Color.white;
            public float sunIntensity = 1.25f;
            [Tooltip("x = 고도, y = 방위")] public Vector2 sunAngles = new(49, -35);
            [Header("주변광 · 안개")]
            public Color ambient = Color.grey;
            public Color fogColor = Color.white;
            public float fogDensity = 0.0035f;
            [Header("하늘 (AnimeSky)")]
            public Color zenith = Color.blue, middle = Color.cyan, horizon = Color.white, belowHorizon = Color.white;
            public Color skySun = Color.white;
            public float skySunSize = 0.04f, skySunGlow = 0.6f;
            public Color cloudLit = Color.white, cloudShadow = Color.grey;
            [Range(0, 1)] public float stars;
            [Header("불빛")]
            [Range(0, 1)] public float lamps;
            [Range(0, 1)] public float fireflies;

            public Look MemberwiseCloneLook() => (Look)MemberwiseClone();
        }

        [Header("하루 길이 (실제 분)")]
        [SerializeField] private float dayMinutes = 7f;
        [SerializeField] private float afternoonMinutes = 3.5f;
        [SerializeField] private float nightMinutes = 3.5f;
        [Tooltip("시간대가 바뀔 때 섞이는 시간 (실제 초)")]
        [SerializeField] private float blendSeconds = 30f;

        [Header("연결")]
        [SerializeField] private Light sun;
        [SerializeField] private Volume dayVolume, afternoonVolume, nightVolume;
        [SerializeField] private Material lampGlowMaterial, fireflyMaterial;

        [Header("시간대별 모습")]
        [SerializeField] private Look day = new();
        [SerializeField] private Look afternoon = new();
        [SerializeField] private Look night = new();
        [Header("실내 (방 안)")]
        [Tooltip("실내에서는 바깥 시간대를 이만큼만 따라감 (0 = 방 조명만, 1 = 바깥과 같음)")]
        [SerializeField, Range(0, 1)] private float indoorFollow = 0.35f;
        [Tooltip("방 안의 낮 / 밤 조명 (해·달은 벽 너머 빛, 주변광은 방 안을 채우는 빛)")]
        [SerializeField] private Look indoorDay = new();
        [SerializeField] private Look indoorNight = new();
        [SerializeField] private Volume indoorVolume;
        [Tooltip("창틀 모양 쿠키로 바닥에 햇살 무늬를 비추는 조명 (방 안 · 낮과 오후에만)")]
        [SerializeField] private Light windowLight;
        [SerializeField] private float windowLightIntensity = 2.5f;

        [Header("가로등")]
        [SerializeField] private Color lampColor = new(1f, 0.72f, 0.4f);
        [SerializeField] private float lampIntensity = 3f, lampRange = 7f;
        [SerializeField] private Color doorColor = new(1f, 0.68f, 0.38f);
        [SerializeField] private float doorIntensity = 2.2f, doorRange = 5f;
        [Tooltip("'_Emission' 발광 맵이 달린 창문·등불 머티리얼의 밤 밝기 (블룸이 걸리도록 1보다 크게)")]
        [SerializeField] private float windowGlow = 2.6f;

        [Header("진행 (플레이 중 확인용)")]
        [SerializeField, Range(0, 1)] private float clock;
        [SerializeField] private int dayNumber = 1;

        public bool Running { get; set; }
        public bool Indoors { get; set; }
        public float Clock { get => clock; set => clock = Mathf.Repeat(value, 1); }
        public int Day { get => dayNumber; set => dayNumber = Mathf.Max(1, value); }
        public Phase Current => PhaseAt(clock);
        public event Action<Phase> PhaseChanged;

        private Material skyInstance;
        private readonly List<(Light light, Renderer glow, float strength)> lamps = new();
        private ParticleSystem fireflies;
        private Phase lastPhase;
        private float indoorBlend;
        private MaterialPropertyBlock block;
        private bool lampsBuilt;
        // Play-mode copies of the glowing window/lantern materials (the assets keep emission black).
        private readonly List<Material> glowMaterials = new();

        private float Total => Mathf.Max(0.1f, dayMinutes + afternoonMinutes + nightMinutes);
        private float AfternoonStart => dayMinutes / Total;
        private float NightStart => (dayMinutes + afternoonMinutes) / Total;

        public Phase PhaseAt(float t) => t < AfternoonStart ? Phase.Day : t < NightStart ? Phase.Afternoon : Phase.Night;

        // Start of each phase on the 0..1 clock, for jumping (sleeping, debug key).
        public float StartOf(Phase phase) => phase switch { Phase.Afternoon => AfternoonStart, Phase.Night => NightStart, _ => 0 };

        private void Awake()
        {
            if (sun == null) sun = RenderSettings.sun;
            if (RenderSettings.skybox != null)
            {
                // The sky asset stays untouched; play mode tints a copy.
                skyInstance = new Material(RenderSettings.skybox) { name = RenderSettings.skybox.name + " (시간대)" };
                RenderSettings.skybox = skyInstance;
            }
            CreateFireflies();
            lastPhase = Current;
            indoorBlend = Indoors ? 1 : 0;
        }

        private void Update()
        {
            // The game lays out its rooms in Start, so the lamps are looked up once everything has started.
            if (!lampsBuilt) { lampsBuilt = true; CreateLamps(); CreateGlowMaterials(); }
            if (Running)
            {
                clock += Time.deltaTime / (Total * 60f);
                if (clock >= 1) { clock -= 1; dayNumber++; }
            }
#if UNITY_EDITOR
            // F6 jumps to the next time of day (testing; editor only, never in a build).
            if (Keyboard.current?.f6Key.wasPressedThisFrame == true) Skip();
#endif
            Phase now = Current;
            if (now != lastPhase)
            {
                lastPhase = now;
                PhaseChanged?.Invoke(now);
            }
            indoorBlend = Mathf.MoveTowards(indoorBlend, Indoors ? 1 : 0, Time.deltaTime * 4f);
            Apply();
        }

        // Loading a save: jump straight to that time without announcing a phase change.
        public void Restore(float savedClock, int savedDay)
        {
            Clock = savedClock;
            Day = savedDay;
            lastPhase = Current;
        }

        // 0..1 through the current phase, for the HUD.
        public float PhaseProgress => Current switch
        {
            Phase.Day => Mathf.InverseLerp(0, AfternoonStart, clock),
            Phase.Afternoon => Mathf.InverseLerp(AfternoonStart, NightStart, clock),
            _ => Mathf.InverseLerp(NightStart, 1, clock)
        };

        public void Skip()
        {
            Phase next = (Phase)(((int)Current + 1) % 3);
            if (next == Phase.Day) dayNumber++;
            clock = StartOf(next) + 0.0005f;
        }

        // Look weights (day, afternoon, night) at this clock, with blends straddling each phase boundary.
        private Vector3 Weights(float t)
        {
            float half = blendSeconds / (Total * 60f) * 0.5f;
            float a = AfternoonStart, n = NightStart;
            if (t < a * 0.5f)
            {
                // Dawn straddles the wrap: the end of the night fades into the morning.
                float d = Smooth(Mathf.InverseLerp(1 - half, 1 + half, t + 1));
                return new Vector3(d, 0, 1 - d);
            }
            if (t < (a + n) * 0.5f)
            {
                float k = Smooth(Mathf.InverseLerp(a - half, a + half, t));
                return new Vector3(1 - k, k, 0);
            }
            if (t < (n + 1) * 0.5f)
            {
                float k = Smooth(Mathf.InverseLerp(n - half, n + half, t));
                return new Vector3(0, 1 - k, k);
            }
            float dawn = Smooth(Mathf.InverseLerp(1 - half, 1 + half, t));
            return new Vector3(dawn, 0, 1 - dawn);
        }

        private static float Smooth(float x) => x * x * (3 - 2 * x);

        // Applies the current clock right away (captures, tools) instead of waiting for the next frame.
        public void ApplyNow()
        {
            if (!lampsBuilt) { lampsBuilt = true; CreateLamps(); CreateGlowMaterials(); }
            Apply();
        }

        private void Apply()
        {
            Vector3 w = Weights(clock);
            Look outside = Mix(w);
            // Rooms have their own warm light (sunny by day, lamp-lit at night) and follow the
            // outdoor time of day only by indoorFollow, so they stay cosy and readable.
            float inside = indoorBlend * (1 - indoorFollow);
            Look look = inside > 0 ? Lerp(outside, Lerp(indoorDay, indoorNight, w.z), inside) : outside;

            if (sun != null)
            {
                sun.color = look.sunColor;
                sun.intensity = look.sunIntensity;
                sun.transform.rotation = Quaternion.Euler(look.sunAngles.x, look.sunAngles.y, 0);
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = look.ambient;
            RenderSettings.fogColor = look.fogColor;
            RenderSettings.fogDensity = look.fogDensity;
            ApplySky(skyInstance, outside);

            if (dayVolume) dayVolume.weight = w.x * (1 - inside);
            if (afternoonVolume) afternoonVolume.weight = w.y * (1 - inside);
            if (nightVolume) nightVolume.weight = w.z * (1 - inside);
            if (indoorVolume) indoorVolume.weight = inside;
            if (windowLight != null)
            {
                float sunny = indoorBlend * (w.x + 0.8f * w.y);
                windowLight.enabled = sunny > 0.01f;
                windowLight.intensity = windowLightIntensity * sunny;
                windowLight.color = Color.Lerp(day.sunColor, afternoon.sunColor, w.y / Mathf.Max(1e-4f, w.x + w.y));
            }

            // Lamps follow the outdoor clock even indoors.
            foreach (var (light, glow, strength) in lamps)
            {
                if (light == null) continue;
                light.enabled = outside.lamps > 0.02f;
                light.intensity = strength * outside.lamps;
                if (glow != null)
                {
                    glow.enabled = outside.lamps > 0.02f;
                    block ??= new MaterialPropertyBlock();
                    block.SetColor("_BaseColor", lampColor * (1 + 3 * outside.lamps) * outside.lamps);
                    glow.SetPropertyBlock(block);
                }
            }
            Color glowColour = Color.white * (windowGlow * outside.lamps);
            foreach (var m in glowMaterials) m.SetColor("_EmissionColor", glowColour);
            if (fireflies != null)
            {
                var emission = fireflies.emission;
                emission.rateOverTime = 14f * outside.fireflies * (1 - indoorBlend);
                Transform cam = Camera.main != null ? Camera.main.transform : null;
                if (cam != null)
                {
                    // Around where the camera looks, on the ground.
                    Vector3 p = cam.position + cam.forward * 30f;
                    if (Mathf.Abs(cam.forward.y) > 0.05f) p = cam.position + cam.forward * (cam.position.y / -cam.forward.y);
                    fireflies.transform.position = new Vector3(p.x, 0.9f, p.z);
                }
            }
        }

        private Look Mix(Vector3 w)
        {
            float sum = Mathf.Max(1e-4f, w.x + w.y + w.z);
            w /= sum;
            var o = new Look();
            o.sunColor = day.sunColor * w.x + afternoon.sunColor * w.y + night.sunColor * w.z;
            o.sunIntensity = day.sunIntensity * w.x + afternoon.sunIntensity * w.y + night.sunIntensity * w.z;
            // Angles blend through rotations so the sun swings the short way round.
            Quaternion q = Quaternion.Euler(day.sunAngles.x, day.sunAngles.y, 0);
            float acc = w.x;
            if (w.y > 0) { acc += w.y; q = Quaternion.Slerp(q, Quaternion.Euler(afternoon.sunAngles.x, afternoon.sunAngles.y, 0), w.y / acc); }
            if (w.z > 0) { acc += w.z; q = Quaternion.Slerp(q, Quaternion.Euler(night.sunAngles.x, night.sunAngles.y, 0), w.z / acc); }
            Vector3 e = q.eulerAngles;
            o.sunAngles = new Vector2(e.x, e.y);
            o.ambient = day.ambient * w.x + afternoon.ambient * w.y + night.ambient * w.z;
            o.fogColor = day.fogColor * w.x + afternoon.fogColor * w.y + night.fogColor * w.z;
            o.fogDensity = day.fogDensity * w.x + afternoon.fogDensity * w.y + night.fogDensity * w.z;
            o.zenith = day.zenith * w.x + afternoon.zenith * w.y + night.zenith * w.z;
            o.middle = day.middle * w.x + afternoon.middle * w.y + night.middle * w.z;
            o.horizon = day.horizon * w.x + afternoon.horizon * w.y + night.horizon * w.z;
            o.belowHorizon = day.belowHorizon * w.x + afternoon.belowHorizon * w.y + night.belowHorizon * w.z;
            o.skySun = day.skySun * w.x + afternoon.skySun * w.y + night.skySun * w.z;
            o.skySunSize = day.skySunSize * w.x + afternoon.skySunSize * w.y + night.skySunSize * w.z;
            o.skySunGlow = day.skySunGlow * w.x + afternoon.skySunGlow * w.y + night.skySunGlow * w.z;
            o.cloudLit = day.cloudLit * w.x + afternoon.cloudLit * w.y + night.cloudLit * w.z;
            o.cloudShadow = day.cloudShadow * w.x + afternoon.cloudShadow * w.y + night.cloudShadow * w.z;
            o.stars = day.stars * w.x + afternoon.stars * w.y + night.stars * w.z;
            o.lamps = day.lamps * w.x + afternoon.lamps * w.y + night.lamps * w.z;
            o.fireflies = day.fireflies * w.x + afternoon.fireflies * w.y + night.fireflies * w.z;
            return o;
        }

        // Only the lighting part (sun, ambient, fog) matters for rooms; the rest stays from a.
        private static Look Lerp(Look a, Look b, float t)
        {
            var o = a.MemberwiseCloneLook();
            o.sunColor = Color.Lerp(a.sunColor, b.sunColor, t);
            o.sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t);
            Vector3 e = Quaternion.Slerp(Quaternion.Euler(a.sunAngles.x, a.sunAngles.y, 0), Quaternion.Euler(b.sunAngles.x, b.sunAngles.y, 0), t).eulerAngles;
            o.sunAngles = new Vector2(e.x, e.y);
            o.ambient = Color.Lerp(a.ambient, b.ambient, t);
            o.fogColor = Color.Lerp(a.fogColor, b.fogColor, t);
            o.fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t);
            return o;
        }

        private static void ApplySky(Material m, Look look)
        {
            if (m == null) return;
            m.SetColor("_ZenithColor", look.zenith);
            m.SetColor("_MidColor", look.middle);
            m.SetColor("_HorizonColor", look.horizon);
            m.SetColor("_GroundColor", look.belowHorizon);
            m.SetColor("_SunColor", look.skySun);
            m.SetFloat("_SunSize", look.skySunSize);
            m.SetFloat("_SunGlow", look.skySunGlow);
            m.SetColor("_CloudColor", look.cloudLit);
            m.SetColor("_CloudShadow", look.cloudShadow);
            m.SetFloat("_Stars", look.stars);
        }

        // Where the night lights go by default: a warm point light (and a small glowing bulb for the bloom)
        // in every street lamp and lantern, plus one in front of every store door so the plaza pools with light.
        private struct LampSpot
        {
            public Transform parent;
            public string name;
            public Vector3 position;
            public Color colour;
            public float intensity, range, bulbSize;
        }

        private IEnumerable<LampSpot> DefaultLampSpots()
        {
            var seen = new HashSet<Transform>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                if (r is ParticleSystemRenderer || r.sharedMaterial == null) continue;
                string n = r.sharedMaterial.name;
                bool street = n.Contains("StreetLamp");
                if (!street && !n.Contains("Lantern")) continue;
                if (!seen.Add(r.transform)) continue;
                Bounds b = r.bounds;
                yield return new LampSpot
                {
                    parent = r.transform,
                    name = "밤 불빛",
                    position = street ? new Vector3(b.center.x, b.max.y - b.size.y * 0.16f, b.center.z) : b.center,
                    colour = lampColor,
                    intensity = lampIntensity * (street ? 1 : 0.6f),
                    range = street ? lampRange : lampRange * 0.6f,
                    bulbSize = street ? 0.22f : 0.14f
                };
            }
            foreach (var door in FindObjectsByType<StoreDoor>(FindObjectsInactive.Include))
            {
                Transform leaf = null;
                foreach (var t in door.GetComponentsInChildren<Transform>(true))
                    if (t != door.transform && t.name.Contains("Door") && !t.name.Contains("Frame")) { leaf = t; break; }
                if (leaf == null) continue;
                Vector3 outward = Vector3.ProjectOnPlane(leaf.position - door.transform.position, Vector3.up);
                outward = outward.sqrMagnitude > 0.01f ? outward.normalized : -door.transform.forward;
                yield return new LampSpot
                {
                    parent = door.transform,
                    name = "밤 불빛 · 문",
                    position = leaf.position + outward * 0.9f + Vector3.up * 1.4f,
                    colour = doorColor, intensity = doorIntensity, range = doorRange, bulbSize = 0
                };
            }
        }

        // The scene's own NightLights when there are any (placed with "밤 불빛 · 씬에 배치하기" and then edited);
        // otherwise temporary lights at the default spots.
        private void CreateLamps()
        {
            var placed = FindObjectsByType<NightLight>(FindObjectsInactive.Include);
            if (placed.Length > 0)
            {
                foreach (var night in placed)
                {
                    var light = night.GetComponent<Light>();
                    light.enabled = false;
                    RegisterLamp(light, night.bulbSize, night.intensity);
                }
                return;
            }
            foreach (var spot in DefaultLampSpots())
            {
                var go = new GameObject("밤 불빛") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(spot.parent, true);
                go.transform.position = spot.position;
                RegisterLamp(NewLampLight(go, spot), spot.bulbSize, spot.intensity);
            }
        }

        private static Light NewLampLight(GameObject go, LampSpot spot)
        {
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = spot.colour;
            light.range = spot.range;
            light.intensity = spot.intensity;
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        // Windows and lantern glass: every material whose emission map is a '*_Emission' texture (made from
        // the painted-out parts of its base colour) gets one shared play-mode copy whose glow follows the lamps.
        private void CreateGlowMaterials()
        {
            var copies = new Dictionary<Material, Material>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                if (r is ParticleSystemRenderer) continue;
                Material[] shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    Material m = shared[i];
                    if (m == null || !m.HasProperty("_EmissionMap")) continue;
                    Texture map = m.GetTexture("_EmissionMap");
                    if (map == null || !map.name.EndsWith("_Emission")) continue;
                    if (!copies.TryGetValue(m, out Material copy))
                    {
                        copy = new Material(m) { name = m.name + " (밤 불빛)" };
                        copy.EnableKeyword("_EMISSION");
                        copies[m] = copy;
                        glowMaterials.Add(copy);
                    }
                    shared[i] = copy;
                    changed = true;
                }
                if (changed) r.sharedMaterials = shared;
            }
        }

        private void OnDestroy()
        {
            foreach (var m in glowMaterials) if (m != null) Destroy(m);
            if (skyInstance != null) Destroy(skyInstance);
        }

        private void RegisterLamp(Light light, float bulbSize, float intensity)
        {
            Renderer glow = null;
            if (bulbSize > 0 && lampGlowMaterial != null)
            {
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bulb.name = "전구";
                bulb.hideFlags = HideFlags.DontSave;
                Destroy(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(light.transform, false);
                bulb.transform.localScale = Vector3.one * bulbSize / Mathf.Max(0.01f, light.transform.lossyScale.x);
                glow = bulb.GetComponent<Renderer>();
                glow.sharedMaterial = lampGlowMaterial;
                glow.shadowCastingMode = ShadowCastingMode.Off;
                glow.enabled = false;
            }
            lamps.Add((light, glow, intensity));
        }

        private void CreateFireflies()
        {
            if (fireflyMaterial == null) return;
            var go = new GameObject("반딧불") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            fireflies = go.AddComponent<ParticleSystem>();
            fireflies.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = fireflies.main;
            main.duration = 5;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4, 7);
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = new Color(1f, 0.85f, 0.4f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;
            var shape = fireflies.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36, 1.6f, 26);
            var noise = fireflies.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.35f;
            var fade = fireflies.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.3f, 0.5f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            var emission = fireflies.emission;
            emission.rateOverTime = 0;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = fireflyMaterial;
            fireflies.Play();
        }

        // Edit-mode previews of each look (sun, ambient, fog and volume weights; the sky asset is left alone).
        [ContextMenu("미리보기 · 낮")] private void PreviewDay() => Preview(new Vector3(1, 0, 0));
        [ContextMenu("미리보기 · 오후")] private void PreviewAfternoon() => Preview(new Vector3(0, 1, 0));
        [ContextMenu("미리보기 · 밤")] private void PreviewNight() => Preview(new Vector3(0, 0, 1));

        private void Preview(Vector3 w)
        {
            if (sun == null) sun = RenderSettings.sun;
            Look look = Mix(w);
            if (sun != null)
            {
                sun.color = look.sunColor;
                sun.intensity = look.sunIntensity;
                sun.transform.rotation = Quaternion.Euler(look.sunAngles.x, look.sunAngles.y, 0);
            }
            RenderSettings.ambientLight = look.ambient;
            RenderSettings.fogColor = look.fogColor;
            RenderSettings.fogDensity = look.fogDensity;
            if (dayVolume) dayVolume.weight = w.x;
            if (afternoonVolume) afternoonVolume.weight = w.y;
            if (nightVolume) nightVolume.weight = w.z;
            foreach (var night in FindObjectsByType<NightLight>(FindObjectsInactive.Include))
            {
                var light = night.GetComponent<Light>();
                light.enabled = look.lamps > 0.02f;
                light.intensity = night.intensity * look.lamps;
            }
        }

#if UNITY_EDITOR
        // Turns the default lamp spots into real scene objects (a "밤 불빛" child with Light + NightLight under
        // each lamp and shop door) so they can be moved, recoloured, copied or deleted. A lamp or door that
        // already has its light (by name, wherever it was moved) is skipped, so this can be rerun after adding lamps.
        [ContextMenu("밤 불빛 · 씬에 배치하기")]
        public void PlaceNightLights()
        {
            int made = 0;
            foreach (var spot in new List<LampSpot>(DefaultLampSpots()))
            {
                Transform had = spot.parent.Find(spot.name);
                if (had != null && had.GetComponent<NightLight>() != null) continue;
                var go = new GameObject(spot.name);
                UnityEditor.Undo.RegisterCreatedObjectUndo(go, "밤 불빛 배치");
                go.transform.SetParent(spot.parent, true);
                go.transform.position = spot.position;
                NewLampLight(go, spot);
                var night = go.AddComponent<NightLight>();
                night.intensity = spot.intensity;
                night.bulbSize = spot.bulbSize;
                made++;
            }
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Debug.Log($"밤 불빛 {made}개를 씬에 배치했어요.", this);
        }
#endif
    }
}
