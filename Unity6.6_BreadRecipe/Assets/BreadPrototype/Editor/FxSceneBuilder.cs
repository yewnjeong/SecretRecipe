using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BreadPrototype
{
    // Menu "Bread/이펙트 · 씬에 배치하기": builds the effect materials (Assets/ART/FX/Materials) and places the
    // effects as ordinary scene objects so they can be moved and tuned by hand:
    //  - "이펙트 · …" children on the ovens, chimneys, fountain, stream, waterfall and each room;
    //  - the root object "이펙트 · FX" (FxLibrary) with its switched-off event templates and the screen effects.
    // Anything that already exists under its name is left alone, so rerunning only fills in what is missing.
    public static class FxSceneBuilder
    {
        private const string FxFolder = "Assets/ART/FX";

        [MenuItem("Bread/이펙트 · 씬에 배치하기")]
        public static void Build()
        {
            var made = new List<string>();
            var mats = Materials();
            Scene scene = SceneManager.GetActiveScene();
            Transform[] all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform space = all.FirstOrDefault(t => t.name.StartsWith("편집용 공간"));
            if (space == null) { Debug.LogWarning("[FX] '편집용 공간' 을 찾지 못했어요."); return; }
            Transform village = space.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("00"));

            // --- ovens
            foreach (Transform t in all)
            {
                if (!t.name.StartsWith("BrickOven") || t.GetComponent<MeshRenderer>() == null) continue;
                if (Has(t, "이펙트 · 화덕 불")) continue;
                Hearth(t, mats);
                made.Add("화덕 불 · " + t.parent.name + " (" + RoomOf(t) + ")");
            }
            foreach (Transform t in all)
            {
                if (!t.name.StartsWith("CountertopOven") || t.GetComponent<MeshRenderer>() == null) continue;
                if (Has(t, "이펙트 · 오븐 온기")) continue;
                SmallOven(t, mats);
                made.Add("오븐 온기 · " + RoomOf(t));
            }

            // --- village
            if (village != null)
            {
                foreach (Transform t in village.GetComponentsInChildren<Transform>(true))
                    if (t.name.EndsWith("_Chimney") && t.GetComponent<Renderer>() != null && !Has(t, "이펙트 · 굴뚝 연기"))
                    {
                        ChimneySmoke(t, mats);
                        made.Add("굴뚝 연기 · " + t.name);
                    }
                if (village.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Fountain") is Transform fountain && !Has(fountain, "이펙트 · 분수 물보라"))
                {
                    Fountain(fountain, mats);
                    made.Add("분수 물보라");
                }
                if (village.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "물길") is Transform stream && !Has(stream, "이펙트 · 물 반짝임"))
                {
                    StreamGlints(stream, mats);
                    made.Add("물 반짝임");
                }
                if (village.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "폭포 웅덩이 물") is Transform pool && !Has(pool.parent, "이펙트 · 폭포 물안개"))
                {
                    WaterfallMist(pool, mats);
                    made.Add("폭포 물안개");
                }
                if (!Has(village, "이펙트 · 마을 바람"))
                {
                    VillageAir(village, mats);
                    made.Add("마을 꽃잎 · 나뭇잎 · 꽃가루");
                }
            }

            // --- rooms
            foreach (Transform room in space)
            {
                if (room == village || Has(room, "이펙트 · 실내 먼지")) continue;
                RoomDust(room, mats);
                made.Add("실내 먼지 · " + room.name);
            }

            // --- library (event templates + screen effects)
            GameObject lib = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<FxLibrary>() != null);
            if (lib == null)
            {
                lib = new GameObject("이펙트 · FX", typeof(FxLibrary));
                Undo.RegisterCreatedObjectUndo(lib, "FX");
                made.Add("이펙트 · FX");
            }
            var library = lib.GetComponent<FxLibrary>();
            Transform events = lib.transform.Find("이벤트 원본 (꺼둔 채로)");
            if (events == null)
            {
                events = new GameObject("이벤트 원본 (꺼둔 채로)").transform;
                events.SetParent(lib.transform, false);
            }
            library.eventRoot = events;
            foreach (var (name, build) in EventTemplates(mats))
            {
                if (events.Find(name) != null) continue;
                GameObject go = build();
                go.name = name;
                go.transform.SetParent(events, false);
                go.SetActive(false);
                made.Add("이벤트 · " + name);
            }
            if (library.uiBursts.Count == 0)
            {
                library.uiBursts = DefaultUiBursts();
                made.Add("UI 연출 " + library.uiBursts.Count + "개");
            }
            EditorUtility.SetDirty(library);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[FX] 배치 완료: " + (made.Count == 0 ? "새로 만든 것 없음" : string.Join(", ", made)));
        }

        private static bool Has(Transform t, string child) => t.Find(child) != null;

        private static string RoomOf(Transform t)
        {
            for (Transform p = t; p != null; p = p.parent)
                if (p.parent != null && p.parent.name.StartsWith("편집용 공간")) return p.name;
            return "?";
        }

        // ------------------------------------------------------------ materials and textures

        private class Mats
        {
            public Material fire, spark, softAdd, smoke, petal, leaf, exclaim, question, drop, ring, confetti, soft;
            public Texture2D smokeTex, sparkTex, ringTex, confettiTex, softTex;
        }

        private static Texture2D Tex(string name)
        {
            string path = $"{FxFolder}/Textures/{name}.png";
            if (AssetImporter.GetAtPath(path) is TextureImporter imp)
            {
                bool dirty = false;
                if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
                if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (imp.textureCompression != TextureImporterCompression.Uncompressed && name.StartsWith("fx_") && (name.Contains("exclaim") || name.Contains("question")))
                { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material Mat(string name, Texture2D tex, bool additive)
        {
            string path = $"{FxFolder}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            if (!AssetDatabase.IsValidFolder($"{FxFolder}/Materials")) AssetDatabase.CreateFolder(FxFolder, "Materials");
            m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", additive ? 2 : 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0);
            m.SetFloat("_ColorMode", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_BLENDMODE_ADD");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Mats Materials()
        {
            var x = new Mats
            {
                smokeTex = Tex("fx_smoke"), sparkTex = Tex("fx_spark"), ringTex = Tex("fx_ring"),
                confettiTex = Tex("fx_confetti"), softTex = Tex("fx_soft"),
            };
            x.fire = Mat("FX_Fire", Tex("fx_fire_sheet"), true);
            x.spark = Mat("FX_Spark", x.sparkTex, true);
            x.softAdd = Mat("FX_Glow", x.softTex, true);
            x.soft = Mat("FX_Dot", x.softTex, false);
            x.smoke = Mat("FX_Smoke", x.smokeTex, false);
            x.petal = Mat("FX_Petal", Tex("fx_petal"), false);
            x.leaf = Mat("FX_Leaf", Tex("fx_leaf"), false);
            x.exclaim = Mat("FX_Bubble_Exclaim", Tex("fx_exclaim"), false);
            x.question = Mat("FX_Bubble_Question", Tex("fx_question"), false);
            x.drop = Mat("FX_Drop", Tex("fx_drop"), false);
            x.ring = Mat("FX_Ring", x.ringTex, true);
            x.confetti = Mat("FX_Confetti", x.confettiTex, false);
            AssetDatabase.SaveAssets();
            return x;
        }

        // ------------------------------------------------------------ particle helpers

        private static ParticleSystem PS(string name, Transform parent, Vector3 localPos, Material mat)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "FX");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.playOnAwake = true;
            main.loop = true;
            main.startRotation = 0;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.alignment = ParticleSystemRenderSpace.View;
            return ps;
        }

        private static ParticleSystem.MinMaxCurve Range(float a, float b) => new(a, b);

        private static Gradient Fade(Color a, Color b, float peak = 1, float inAt = .15f, float outFrom = .6f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0), new GradientColorKey(b, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(peak, inAt), new GradientAlphaKey(peak, outFrom), new GradientAlphaKey(0, 1) });
            return g;
        }

        private static void ColorOver(ParticleSystem ps, Gradient g)
        {
            var c = ps.colorOverLifetime;
            c.enabled = true;
            c.color = g;
        }

        private static void SizeOver(ParticleSystem ps, params (float t, float v)[] keys)
        {
            var s = ps.sizeOverLifetime;
            s.enabled = true;
            s.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(keys.Select(k => new Keyframe(k.t, k.v)).ToArray()));
        }

        private static void Noise(ParticleSystem ps, float strength, float frequency)
        {
            var n = ps.noise;
            n.enabled = true;
            n.strength = strength;
            n.frequency = frequency;
            n.scrollSpeed = .3f;
        }

        private static void Burst(ParticleSystem ps, int count)
        {
            var main = ps.main;
            main.loop = false;
            main.duration = .2f;
            var e = ps.emission;
            e.rateOverTime = 0;
            e.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
        }

        private static void Box(ParticleSystem ps, Vector3 size)
        {
            var s = ps.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Box;
            s.scale = size;
        }

        private static void Sphere(ParticleSystem ps, float radius, bool hemisphere = false)
        {
            var s = ps.shape;
            s.enabled = true;
            s.shapeType = hemisphere ? ParticleSystemShapeType.Hemisphere : ParticleSystemShapeType.Sphere;
            s.radius = radius;
            if (hemisphere) s.rotation = new Vector3(-90, 0, 0);
        }

        private static void Cone(ParticleSystem ps, float angle, float radius)
        {
            var s = ps.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Cone;
            s.angle = angle;
            s.radius = radius;
            s.rotation = new Vector3(-90, 0, 0);
        }

        // Effects under a scaled object (chimneys, the stream, rooms) are kept at scale 1 so their sizes are metres.
        private static void Unscale(Transform t)
        {
            Vector3 p = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(1 / p.x, 1 / p.y, 1 / p.z);
        }

        private static GameObject Group(string name, Transform parent, Vector3 worldPos)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "FX");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = parent.rotation;
            Unscale(go.transform);
            return go;
        }

        // ------------------------------------------------------------ ambient effects

        // Brick oven: the mouth faces the mesh's local +Z (about 0.35 wide, 0.3 tall, centre 0.06 above the mesh centre).
        private static void Hearth(Transform oven, Mats m)
        {
            var g = new GameObject("이펙트 · 화덕 불");
            Undo.RegisterCreatedObjectUndo(g, "FX");
            g.transform.SetParent(oven, false);
            g.transform.localPosition = new Vector3(0, -.08f, -.03f); // behind whatever sits in the mouth

            var fire = PS("불꽃", g.transform, Vector3.zero, m.fire);
            var main = fire.main;
            main.startLifetime = Range(.55f, .85f);
            main.startSpeed = Range(.02f, .08f);
            main.startSize = Range(.24f, .34f);
            main.startColor = new Color(1, .92f, .85f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 40;
            fire.emission.SetBursts(Array.Empty<ParticleSystem.Burst>());
            var e = fire.emission; e.rateOverTime = 18;
            Box(fire, new Vector3(.26f, .01f, .12f));
            var sheet = fire.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = sheet.numTilesY = 4;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, 1));
            sheet.startFrame = Range(0, 15);
            sheet.cycleCount = 2;
            var vel = fire.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local; vel.y = Range(.08f, .16f);
            vel.x = Range(0f, 0f); vel.z = Range(0f, 0f);
            SizeOver(fire, (0, .55f), (.25f, 1), (.75f, .9f), (1, .4f));
            ColorOver(fire, Fade(Color.white, new Color(1, .55f, .3f), 1, .18f, .55f));
            var fr = fire.GetComponent<ParticleSystemRenderer>();
            fr.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            fr.sortingFudge = -1;

            var embers = PS("불씨", g.transform, new Vector3(0, .05f, 0), m.spark);
            main = embers.main;
            main.startLifetime = Range(.9f, 1.8f);
            main.startSpeed = Range(.15f, .4f);
            main.startSize = Range(.012f, .03f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1, .75f, .3f), new Color(1, .45f, .15f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -.05f;
            e = embers.emission; e.rateOverTime = 5;
            Cone(embers, 25, .1f);
            Noise(embers, .25f, 1.2f);
            ColorOver(embers, Fade(Color.white, new Color(1, .3f, .1f), 1, .05f, .5f));

            var glow = PS("불 아래 빛", g.transform, new Vector3(0, .04f, 0), m.softAdd);
            main = glow.main;
            main.startLifetime = Range(.6f, .9f);
            main.startSpeed = 0;
            main.startSize = Range(.34f, .42f);
            main.startColor = new Color(1, .45f, .15f, .3f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            e = glow.emission; e.rateOverTime = 4;
            ColorOver(glow, Fade(Color.white, Color.white, 1, .3f, .6f));

            var lightGo = new GameObject("화덕 불빛");
            Undo.RegisterCreatedObjectUndo(lightGo, "FX");
            lightGo.transform.SetParent(g.transform, false);
            lightGo.transform.localPosition = new Vector3(0, .12f, .42f); // just outside the mouth: lights the room, not the inside
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1, .58f, .26f);
            l.intensity = 1.2f;
            l.range = 3.5f;
            l.shadows = LightShadows.None;
            lightGo.AddComponent<FxFlicker>();

            var smoke = PS("굴뚝 연기", oven, new Vector3(0, .5f, 0), m.smoke);
            main = smoke.main;
            main.startLifetime = Range(1.6f, 2.4f);
            main.startSpeed = Range(.08f, .16f);
            main.startSize = Range(.08f, .14f);
            main.startColor = new Color(.92f, .9f, .88f, .35f);
            main.startRotation = Range(0, Mathf.PI * 2);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            e = smoke.emission; e.rateOverTime = 2.5f;
            Cone(smoke, 8, .03f);
            Noise(smoke, .08f, .6f);
            SizeOver(smoke, (0, .5f), (1, 2.6f));
            ColorOver(smoke, Fade(Color.white, Color.white, 1, .2f, .4f));
            var rot = smoke.rotationOverLifetime; rot.enabled = true; rot.z = Range(-.5f, .5f);
        }

        private static Bounds BoundsOf(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>().Where(r => r is MeshRenderer).ToArray();
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        private static void SmallOven(Transform oven, Mats m)
        {
            Bounds b = BoundsOf(oven);
            var g = Group("이펙트 · 오븐 온기", oven, b.center);
            var lightGo = new GameObject("오븐 불빛");
            Undo.RegisterCreatedObjectUndo(lightGo, "FX");
            lightGo.transform.SetParent(g.transform, false);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1, .62f, .32f);
            l.intensity = 1.8f;
            l.range = 2.5f;
            l.shadows = LightShadows.None;
            var flicker = lightGo.AddComponent<FxFlicker>();
            flicker.amount = .1f;
            flicker.speed = 2;
            flicker.wobble = 0;

            var steam = PS("김", g.transform, Vector3.zero, m.smoke);
            steam.transform.position = new Vector3(b.center.x, b.max.y, b.center.z);
            var main = steam.main;
            main.startLifetime = Range(1.4f, 2.2f);
            main.startSpeed = Range(.15f, .3f);
            main.startSize = Range(.1f, .18f);
            main.startColor = new Color(1, 1, 1, .3f);
            main.startRotation = Range(0, Mathf.PI * 2);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = steam.emission; e.rateOverTime = 2;
            Box(steam, new Vector3(b.size.x * .5f, .01f, b.size.z * .5f));
            Noise(steam, .1f, .6f);
            SizeOver(steam, (0, .4f), (1, 2.2f));
            ColorOver(steam, Fade(Color.white, Color.white, 1, .25f, .45f));
        }

        private static void ChimneySmoke(Transform chimney, Mats m)
        {
            Bounds b = chimney.GetComponent<Renderer>().bounds;
            var smoke = PS("이펙트 · 굴뚝 연기", chimney, Vector3.zero, m.smoke);
            smoke.transform.position = new Vector3(b.center.x, b.max.y + .05f, b.center.z);
            smoke.transform.rotation = Quaternion.identity;
            Unscale(smoke.transform);
            var main = smoke.main;
            main.startLifetime = Range(5, 7);
            main.startSpeed = Range(.4f, .6f);
            main.startSize = Range(.9f, 1.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.98f, .96f, .94f, .8f), new Color(.88f, .86f, .88f, .75f));
            main.startRotation = Range(0, Mathf.PI * 2);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var e = smoke.emission; e.rateOverTime = 3f;
            Cone(smoke, 6, Mathf.Min(b.size.x, b.size.z) * .2f);
            Noise(smoke, .35f, .25f);
            var vel = smoke.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = Range(.25f, .4f); vel.y = Range(0f, 0f); vel.z = Range(.05f, .12f);
            SizeOver(smoke, (0, .5f), (1, 3f));
            ColorOver(smoke, Fade(Color.white, Color.white, 1, .12f, .35f));
            var rot = smoke.rotationOverLifetime; rot.enabled = true; rot.z = Range(-.3f, .3f);
        }

        private static void Fountain(Transform fountain, Mats m)
        {
            Bounds b = BoundsOf(fountain);
            var g = Group("이펙트 · 분수 물보라", fountain, b.center);
            g.transform.rotation = Quaternion.identity;

            var drops = PS("물방울", g.transform, Vector3.zero, m.drop);
            drops.transform.position = new Vector3(b.center.x, b.max.y - .15f, b.center.z);
            var main = drops.main;
            main.startLifetime = Range(.6f, 1);
            main.startSpeed = Range(1.2f, 2.2f);
            main.startSize = Range(.05f, .09f);
            main.startColor = new Color(.8f, .93f, 1f, .85f);
            main.gravityModifier = .7f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = drops.emission; e.rateOverTime = 26;
            Cone(drops, 30, .08f);
            ColorOver(drops, Fade(Color.white, Color.white, 1, .05f, .7f));
            var dr = drops.GetComponent<ParticleSystemRenderer>();
            dr.renderMode = ParticleSystemRenderMode.Stretch;
            dr.velocityScale = .05f;
            dr.lengthScale = 1.2f;

            float water = b.min.y + b.size.y * .3f;
            var glints = PS("물 반짝임", g.transform, Vector3.zero, m.spark);
            glints.transform.position = new Vector3(b.center.x, water, b.center.z);
            main = glints.main;
            main.startLifetime = Range(.4f, .9f);
            main.startSpeed = 0;
            main.startSize = Range(.08f, .18f);
            main.startColor = new Color(1, 1, .95f, .9f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            e = glints.emission; e.rateOverTime = 14;
            var s = glints.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Circle; s.radius = Mathf.Min(b.extents.x, b.extents.z) * .8f; s.rotation = new Vector3(-90, 0, 0);
            SizeOver(glints, (0, 0), (.4f, 1), (1, 0));

            var mist = PS("물안개", g.transform, Vector3.zero, m.smoke);
            mist.transform.position = new Vector3(b.center.x, water + .1f, b.center.z);
            main = mist.main;
            main.startLifetime = Range(1.5f, 2.5f);
            main.startSpeed = Range(.05f, .15f);
            main.startSize = Range(.5f, .9f);
            main.startColor = new Color(.9f, .96f, 1f, .18f);
            main.startRotation = Range(0, Mathf.PI * 2);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            e = mist.emission; e.rateOverTime = 3;
            s = mist.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Circle; s.radius = Mathf.Min(b.extents.x, b.extents.z) * .4f; s.rotation = new Vector3(-90, 0, 0);
            SizeOver(mist, (0, .6f), (1, 1.6f));
            ColorOver(mist, Fade(Color.white, Color.white, 1, .3f, .5f));
        }

        private static void StreamGlints(Transform stream, Mats m)
        {
            Bounds b = BoundsOf(stream);
            var glints = PS("이펙트 · 물 반짝임", stream, Vector3.zero, m.spark);
            glints.transform.position = new Vector3(b.center.x, b.max.y + .04f, b.center.z);
            glints.transform.rotation = Quaternion.identity;
            Unscale(glints.transform);
            var main = glints.main;
            main.startLifetime = Range(.5f, 1.1f);
            main.startSpeed = 0;
            main.startSize = Range(.1f, .22f);
            main.startColor = new Color(1, 1, .92f, .85f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            var e = glints.emission; e.rateOverTime = Mathf.Clamp(b.size.x * b.size.z * .6f, 20, 120);
            Box(glints, new Vector3(b.size.x * .7f, .01f, b.size.z * .98f));
            SizeOver(glints, (0, 0), (.35f, 1), (1, 0));
            var vel = glints.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = Range(0f, 0f); vel.y = Range(0f, 0f); vel.z = Range(-.4f, -.25f);
        }

        private static void WaterfallMist(Transform pool, Mats m)
        {
            Bounds b = pool.GetComponent<Renderer>() is Renderer r ? r.bounds : new Bounds(pool.position, new Vector3(20, 1, 20));
            var mist = PS("이펙트 · 폭포 물안개", pool.parent, Vector3.zero, m.smoke);
            mist.transform.position = new Vector3(b.center.x, b.max.y + .3f, b.center.z);
            mist.transform.rotation = Quaternion.identity;
            var main = mist.main;
            main.startLifetime = Range(4, 6);
            main.startSpeed = Range(.4f, .9f);
            main.startSize = Range(4, 8);
            main.startColor = new Color(.95f, .98f, 1, .35f);
            main.startRotation = Range(0, Mathf.PI * 2);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = mist.emission; e.rateOverTime = 5;
            Box(mist, new Vector3(b.size.x * .5f, .5f, b.size.z * .4f));
            Noise(mist, .6f, .15f);
            SizeOver(mist, (0, .6f), (1, 1.7f));
            ColorOver(mist, Fade(Color.white, Color.white, 1, .25f, .5f));
            var rot = mist.rotationOverLifetime; rot.enabled = true; rot.z = Range(-.2f, .2f);
        }

        private static void VillageAir(Transform village, Mats m)
        {
            var g = Group("이펙트 · 마을 바람", village, new Vector3(5, 0, 0));
            g.transform.rotation = Quaternion.identity;

            var petals = PS("꽃잎", g.transform, new Vector3(-4, 7, 0), m.petal);
            var main = petals.main;
            main.startLifetime = Range(9, 13);
            main.startSpeed = 0;
            main.startSize = Range(.14f, .22f);
            main.startRotation3D = true;
            main.startRotationX = Range(0, Mathf.PI * 2); main.startRotationY = Range(0, Mathf.PI * 2); main.startRotationZ = Range(0, Mathf.PI * 2);
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(new Color(1, .74f, .82f), 0), new GradientColorKey(new Color(1, .93f, .95f), .5f), new GradientColorKey(new Color(1, .9f, .62f), 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = .012f;
            main.maxParticles = 600;
            var e = petals.emission; e.rateOverTime = 32;
            Box(petals, new Vector3(60, 1, 44));
            Noise(petals, .7f, .3f);
            var vel = petals.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = Range(.5f, .9f); vel.y = Range(-.25f, -.45f); vel.z = Range(.1f, .25f);
            var rot = petals.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
            rot.x = Range(-3, 3); rot.y = Range(-2, 2); rot.z = Range(-2, 2);
            ColorOver(petals, Fade(Color.white, Color.white, 1, .08f, .85f));
            petals.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
            var phase = petals.gameObject.AddComponent<FxPhase>(); phase.night = false;

            var leaves = PS("나뭇잎", g.transform, new Vector3(-4, 7, 0), m.leaf);
            main = leaves.main;
            main.startLifetime = Range(9, 13);
            main.startSpeed = 0;
            main.startSize = Range(.18f, .28f);
            main.startRotation3D = true;
            main.startRotationX = Range(0, Mathf.PI * 2); main.startRotationY = Range(0, Mathf.PI * 2); main.startRotationZ = Range(0, Mathf.PI * 2);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.55f, .75f, .32f), new Color(.85f, .78f, .35f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = .015f;
            e = leaves.emission; e.rateOverTime = 12;
            Box(leaves, new Vector3(60, 1, 44));
            Noise(leaves, .6f, .3f);
            vel = leaves.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = Range(.5f, .9f); vel.y = Range(-.3f, -.5f); vel.z = Range(.1f, .25f);
            rot = leaves.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
            rot.x = Range(-2.5f, 2.5f); rot.y = Range(-2, 2); rot.z = Range(-2, 2);
            ColorOver(leaves, Fade(Color.white, Color.white, 1, .08f, .85f));
            leaves.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;

            var pollen = PS("꽃가루", g.transform, new Vector3(0, 1.4f, 0), m.softAdd);
            main = pollen.main;
            main.startLifetime = Range(5, 8);
            main.startSpeed = Range(0, .1f);
            main.startSize = Range(.04f, .08f);
            main.startColor = new Color(1, .93f, .62f, .55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            e = pollen.emission; e.rateOverTime = 30;
            Box(pollen, new Vector3(52, 2.4f, 38));
            Noise(pollen, .35f, .4f);
            ColorOver(pollen, Fade(Color.white, Color.white, 1, .2f, .7f));
            phase = pollen.gameObject.AddComponent<FxPhase>(); phase.night = false;
        }

        private static void RoomDust(Transform room, Mats m)
        {
            var dust = PS("이펙트 · 실내 먼지", room, Vector3.zero, m.softAdd);
            dust.transform.localPosition = new Vector3(0, 1.6f, 0);
            dust.transform.rotation = Quaternion.identity;
            Unscale(dust.transform);
            float size = room.name.Contains("그믐") ? 14 : room.name.Contains("비밀") ? 13 : 8;
            var main = dust.main;
            main.startLifetime = Range(6, 10);
            main.startSpeed = Range(0, .03f);
            main.startSize = Range(.025f, .05f);
            main.startColor = new Color(1, .9f, .72f, .45f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = dust.emission; e.rateOverTime = size * 1.4f;
            Box(dust, new Vector3(size * .85f, 2.4f, size * .85f));
            Noise(dust, .12f, .3f);
            ColorOver(dust, Fade(Color.white, Color.white, 1, .25f, .7f));
        }

        // ------------------------------------------------------------ event templates

        private static IEnumerable<(string, Func<GameObject>)> EventTemplates(Mats m)
        {
            yield return ("놀람 !", () => Bubble(m.exclaim, 1.1f, .9f));
            yield return ("의심 ?", () => Bubble(m.question, 1.4f, .8f));
            yield return ("반짝", () =>
            {
                var holder = new GameObject();
                Undo.RegisterCreatedObjectUndo(holder, "FX");
                Sparkles(m, holder.transform, 14);
                return holder;
            });
            yield return ("먼지 퐁", () => Puff(m, 8, new Color(.92f, .86f, .76f, .8f), .3f, .7f, .7f, 1.2f));
            yield return ("훔치기", () =>
            {
                var go = Puff(m, 10, new Color(.78f, .72f, .9f, .85f), .35f, .8f, .8f, 1.4f);
                Sparkles(m, go.transform, 10);
                return go;
            });
            yield return ("발걸음 먼지", () => Puff(m, 3, new Color(.86f, .76f, .6f, .5f), .12f, .28f, .2f, .45f));
        }

        private static ParticleSystem Root(string name, Material mat)
        {
            var holder = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(holder, "FX");
            var ps = holder.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = true;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var shape = ps.shape; shape.enabled = false;
            var r = holder.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private static GameObject Bubble(Material mat, float life, float size)
        {
            var ps = Root("bubble", mat);
            var main = ps.main;
            main.startLifetime = life;
            main.startSpeed = 0;
            main.startSize = size;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            Burst(ps, 1);
            SizeOver(ps, (0, 0), (.08f, 1.25f), (.16f, .95f), (.22f, 1), (.85f, 1), (1, 0));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .85f), new GradientAlphaKey(0, 1) });
            ColorOver(ps, g);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sortingFudge = -10;
            r.pivot = new Vector3(0, .5f, 0);
            return ps.gameObject;
        }

        private static void Sparkles(Mats m, Transform parent, int count)
        {
            var ps = Root("반짝임", m.spark);
            ps.transform.SetParent(parent, false);
            var main = ps.main;
            main.startLifetime = Range(.45f, .9f);
            main.startSpeed = Range(.8f, 2f);
            main.startSize = Range(.1f, .24f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1, .93f, .55f), Color.white);
            main.startRotation = Range(0, Mathf.PI * 2);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            Burst(ps, count);
            Sphere(ps, .25f);
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.limit = .2f; limit.dampen = .12f;
            SizeOver(ps, (0, .2f), (.2f, 1), (1, 0));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = Range(-3, 3);
        }

        private static GameObject Puff(Mats m, int count, Color color, float minSize, float maxSize, float minSpeed, float maxSpeed)
        {
            var ps = Root("puff", m.smoke);
            var main = ps.main;
            main.startLifetime = Range(.5f, .85f);
            main.startSpeed = Range(minSpeed, maxSpeed);
            main.startSize = Range(minSize, maxSize);
            main.startColor = color;
            main.startRotation = Range(0, Mathf.PI * 2);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            Burst(ps, count);
            Sphere(ps, .1f, true);
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.limit = .1f; limit.dampen = .15f;
            SizeOver(ps, (0, .5f), (1, 1.5f));
            ColorOver(ps, Fade(Color.white, Color.white, 1, .05f, .4f));
            return ps.gameObject;
        }

        // ------------------------------------------------------------ screen effects

        private static FxLibrary.UiBurst Ui(string name, string tex, int count, float radius, Vector2 speed, float direction, float spread,
            float gravity, float drag, Vector2 life, Vector2 size, float endSize, float spin, params Color[] colors) => new()
        {
            name = name, texture = Tex(tex), count = count, radius = radius, speed = speed, direction = direction, spread = spread,
            gravity = gravity, drag = drag, lifetime = life, size = size, endSize = endSize, spin = spin, colors = colors,
        };

        private static Color C(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;

        public static List<FxLibrary.UiBurst> DefaultUiBursts() => new()
        {
            Ui("반짝 작게", "fx_spark", 3, 6, new(30, 90), -90, 360, 0, 3, new(.3f, .5f), new(10, 20), .2f, 90, Color.white, C("#FFE9A8")),
            Ui("링", "fx_ring", 1, 0, new(0, 0), -90, 0, 0, 0, new(.45f, .45f), new(40, 40), 3.5f, 0, C("#FFF3D0")),
            Ui("완성 반짝", "fx_spark", 24, 80, new(80, 260), -90, 360, 0, 2.5f, new(.6f, 1.2f), new(18, 40), .2f, 90, C("#FFE58A"), Color.white, C("#FFC6D9")),
            Ui("완성 꽃가루", "fx_confetti", 40, 30, new(300, 620), -90, 120, 700, 1.2f, new(1.2f, 1.8f), new(12, 20), .8f, 540,
                C("#FF8C99"), C("#FFD966"), C("#8FD9A0"), C("#80BFFF"), C("#D9A0FF")),
            Ui("도장 잉크", "fx_soft", 10, 10, new(80, 200), -90, 360, 0, 5, new(.3f, .5f), new(8, 16), .5f, 0, C("#C0503F"), C("#D9725C")),
            Ui("동전", "fx_spark", 20, 20, new(200, 420), -90, 150, 600, 1, new(.8f, 1.2f), new(16, 28), .5f, 180, C("#FFD54A"), C("#FFE89A")),
        };
    }
}
