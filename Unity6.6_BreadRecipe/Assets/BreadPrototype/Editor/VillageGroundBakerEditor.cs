using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BreadPrototype
{
    [CustomEditor(typeof(VillageGroundBaker))]
    public class VillageGroundBakerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox(
                "흙바닥 바꾸는 법\n" +
                "1. 흙 영역: 위치·Y회전·X/Z 크기를 조절\n" +
                "2. 흙길: 자식 점들을 옮기면 길이 그 점들을 따라 휘어요 (점 Ctrl+D로 꺾임 추가)\n" +
                "3. 새로 만들기는 아래 버튼 또는 기존 것 Ctrl+D\n" +
                "4. '흙바닥 굽기'를 누르면 바닥 텍스처와 풀이 다시 만들어져요", MessageType.Info);
            var baker = (VillageGroundBaker)target;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("흙 영역 추가", GUILayout.Height(28))) AddPatch(baker);
                if (GUILayout.Button("흙길 추가", GUILayout.Height(28))) AddPath(baker);
            }
            if (GUILayout.Button("흙바닥 굽기", GUILayout.Height(32))) Bake(baker);
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }

        private static void AddPatch(VillageGroundBaker baker)
        {
            var go = new GameObject("흙 영역");
            Undo.RegisterCreatedObjectUndo(go, "Add dirt patch");
            go.transform.SetParent(baker.transform, false);
            Vector3 p = SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView.pivot : baker.transform.position;
            go.transform.position = new Vector3(p.x, 0f, p.z);
            go.transform.localScale = new Vector3(4f, 1f, 4f);
            go.AddComponent<GroundDirtPatch>();
            Selection.activeGameObject = go;
        }

        private static void AddPath(VillageGroundBaker baker)
        {
            var go = new GameObject("흙길");
            Undo.RegisterCreatedObjectUndo(go, "Add dirt path");
            go.transform.SetParent(baker.transform, false);
            go.AddComponent<GroundDirtPath>();
            Vector3 p = SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView.pivot : baker.transform.position;
            for (int i = 0; i < 3; i++)
            {
                var point = new GameObject($"점 {i + 1}");
                point.transform.SetParent(go.transform, false);
                point.transform.position = new Vector3(p.x - 3f + i * 3f, 0f, p.z + (i == 1 ? 1f : 0f));
            }
            Selection.activeGameObject = go;
        }

        // ---------- bake ----------

        public static void Bake(VillageGroundBaker baker)
        {
            if (!baker.ground) { Debug.LogError("[VillageGroundBaker] ground가 비어 있어요."); return; }
            var patches = baker.GetComponentsInChildren<GroundDirtPatch>();
            Texture2D baseTex = BakeBaseMap(baker, patches);
            if (baker.scatterGrass) ScatterGrass(baker, baseTex);
            Object.DestroyImmediate(baseTex);
            Debug.Log($"[VillageGroundBaker] 흙 영역 {patches.Length}개로 바닥을 구웠어요.");
        }

        // The meadow is a scaled cube; its top-face UVs run opposite to world X and Z.
        private static Vector2 UvToWorld(VillageGroundBaker b, float u, float v)
        {
            Vector3 c = b.ground.transform.position, s = b.ground.transform.lossyScale;
            return new Vector2(c.x + (0.5f - u) * s.x, c.z + (0.5f - v) * s.z);
        }

        private static Vector2 WorldToUv(VillageGroundBaker b, float x, float z)
        {
            Vector3 c = b.ground.transform.position, s = b.ground.transform.lossyScale;
            return new Vector2(0.5f - (x - c.x) / s.x, 0.5f - (z - c.z) / s.z);
        }

        private static Texture2D BakeBaseMap(VillageGroundBaker b, GroundDirtPatch[] patches)
        {
            Vector3 size = b.ground.transform.lossyScale;
            int w = Mathf.Clamp(Mathf.RoundToInt(size.x * b.pixelsPerMetre), 64, 4096);
            int h = Mathf.Clamp(Mathf.RoundToInt(size.z * b.pixelsPerMetre), 64, 4096);
            var dirt = Grab(b.dirtTexture, 512);
            var mott = Grab(b.mottleTexture, 512);
            var boxes = new Rect[patches.Length];
            for (int i = 0; i < patches.Length; i++) boxes[i] = patches[i].Bounds();
            var paths = new List<PathData>();
            var pathBoxes = new List<Rect>();
            foreach (var path in b.GetComponentsInChildren<GroundDirtPath>())
            {
                var line = path.Sample();
                if (line.Count < 2) continue;
                float m = path.width * (0.5f + path.widthJitter) + path.softness + path.edgeRoughness * 1.5f + 1.5f;
                float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
                foreach (var q in line) { x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); z0 = Mathf.Min(z0, q.y); z1 = Mathf.Max(z1, q.y); }
                paths.Add(new PathData { owner = path, line = line });
                pathBoxes.Add(Rect.MinMaxRect(x0 - m, z0 - m, x1 + m, z1 + m));
            }

            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector2 p = UvToWorld(b, (x + 0.5f) / w, (y + 0.5f) / h);
                float n1 = Fbm(p.x * 0.07f + 100, p.y * 0.07f + 100);
                float n2 = Fbm(p.x * 0.19f + 300, p.y * 0.19f + 300);
                Color c = Color.Lerp(b.grassDeep, b.grassLight, SS(0.28f, 0.62f, n1));
                c = Color.Lerp(c, b.grassWarm, SS(0.55f, 0.78f, n2) * 0.5f);
                if (mott != null) c *= Mathf.Lerp(0.94f, 1.06f, Mathf.Clamp01(Lum(Tile(mott, 512, p.x, p.y, 6f)) / 0.25f - 0.5f));

                // ragged edge: broad wobble + fine "grass fingers" reaching into the dirt
                float wob = (Fbm(p.x * 0.9f + 50, p.y * 0.9f + 50) - 0.5f) * 0.9f
                          + (Fbm(p.x * 3.1f + 70, p.y * 3.1f + 70) - 0.5f) * 0.45f;
                float d = 0f, worn = 0f;
                for (int i = 0; i < patches.Length; i++)
                {
                    if (!boxes[i].Contains(p)) continue;
                    float soft = patches[i].softness, dist = patches[i].Distance(p);
                    float rough = ((Fbm(p.x * 0.8f + 650 + i * 3, p.y * 0.8f + 350) - 0.5f) * 2f
                                 + (Fbm(p.x * 2.6f + 850, p.y * 2.6f + 950 + i * 7) - 0.5f)) * patches[i].edgeRoughness;
                    float k = patches[i].strength * (1f - SS(-soft, soft, dist + wob + rough));
                    d = Mathf.Max(d, k);
                    worn = Mathf.Max(worn, SS(0f, 2.5f, -dist) * k);
                }
                for (int i = 0; i < paths.Count; i++)
                {
                    if (!pathBoxes[i].Contains(p)) continue;
                    var o = paths[i].owner;
                    PathDistance(paths[i].line, p, out float dist, out float along);
                    float half = o.width * 0.5f * (1f + o.widthJitter * (Mathf.PerlinNoise(along * 0.3f + i * 13.1f, 7.7f) - 0.5f) * 2f);
                    // lumpy, bitten edge: two octaves of noise pushing the border in and out
                    float rough = ((Fbm(p.x * 1.1f + 600 + i * 7, p.y * 1.1f + 300) - 0.5f) * 2f
                                 + (Fbm(p.x * 3.3f + 800, p.y * 3.3f + 900 + i * 5) - 0.5f)) * o.edgeRoughness;
                    float soft = o.softness;
                    float k = o.strength * (1f - SS(-soft, soft, dist - half + rough));
                    // grass strips cutting across the path -> broken, stepping-stone patches
                    if (o.patchiness > 0f && k > 0f)
                    {
                        float f = 0.75f / o.patchScale;
                        float g = Fbm(p.x * f + 1000 + i * 31, p.y * f + 500);
                        float cut = Mathf.Lerp(0.2f, 0.62f, o.patchiness);
                        k *= SS(cut - 0.03f, cut + 0.05f, g);
                    }
                    d = Mathf.Max(d, k);
                    worn = Mathf.Max(worn, (1f - SS(0f, half * 0.8f, dist)) * k);   // trodden centre line
                }
                if (d > 0f) d *= Mathf.Lerp(0.85f, 1.0f, SS(0.25f, 0.65f, Fbm(p.x * 1.7f + 9, p.y * 1.7f + 9)));

                Color dc = DirtColour(b, dirt, p, d, worn);
                c = Color.Lerp(c, dc, d);
                c.a = 1f - d * 0.95f; // detail mask: fewer grass blades on dirt; also read by the grass scatter
                px[y * w + x] = c;
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(b.baseMapPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(b.baseMapPath, ImportAssetOptions.ForceSynchronousImport);
            return tex;
        }

        private static void ScatterGrass(VillageGroundBaker b, Texture2D baseTex)
        {
            Transform village = b.ground.transform.parent;
            Transform old = village.Find(b.grassRootName);
            if (old) Undo.DestroyObjectImmediate(old.gameObject);

            // keep grass out of buildings and props; big trees only block around the trunk
            var blocks = new List<Rect>();
            foreach (var r in village.GetComponentsInChildren<Renderer>())
            {
                if (r == b.ground || r.GetComponentInParent<VillageVista>()) continue;
                Bounds bb = r.bounds;
                if (bb.size.y > 7f) { blocks.Add(new Rect(r.transform.position.x - 1.4f, r.transform.position.z - 1.4f, 2.8f, 2.8f)); continue; }
                blocks.Add(new Rect(bb.min.x - 0.3f, bb.min.z - 0.3f, bb.size.x + 0.6f, bb.size.z + 0.6f));
            }
            bool Blocked(float x, float z, float minGrass)
            {
                var p = new Vector2(x, z);
                foreach (var r in blocks) if (r.Contains(p)) return true;
                Vector2 uv = WorldToUv(b, x, z);
                return baseTex.GetPixelBilinear(uv.x, uv.y).a < minGrass;
            }

            var root = new GameObject(b.grassRootName);
            root.transform.SetParent(village, false);
            var animeRoot = new GameObject("Anime 풀 덤불").transform;
            animeRoot.SetParent(root.transform, false);
            var tuftRoot = new GameObject("NatureStarterKit 풀 포기").transform;
            tuftRoot.SetParent(root.transform, false);

            Vector3 gc = b.ground.transform.position, gs = b.ground.transform.lossyScale;
            float minX = gc.x - gs.x * 0.5f, maxX = gc.x + gs.x * 0.5f, minZ = gc.z - gs.z * 0.5f, maxZ = gc.z + gs.z * 0.5f;
            // the meadow may be rolled into hills (VillageTerrain), so each blade stands on the baked mesh
            var groundCollider = b.ground.GetComponent<MeshCollider>();
            float flatTop = gc.y + Mathf.Abs(gs.y) * 0.5f;
            float Y(float x, float z) => VillageTerrainEditor.Top(groundCollider, new Vector3(x, 0f, z), flatTop);
            var rng = new System.Random(b.seed);
            float R() => (float)rng.NextDouble();
            int na = 0, nt = 0;

            if (b.animeGrassPrefab && b.animeSpacing > 0.1f)
            {
                float sp = b.animeSpacing;
                for (float x = minX + sp * 0.5f; x < maxX; x += sp)
                for (float z = minZ + sp * 0.5f; z < maxZ; z += sp)
                {
                    float qx = x + (R() - 0.5f) * sp * 0.93f, qz = z + (R() - 0.5f) * sp * 0.93f;
                    float clump = Mathf.PerlinNoise(qx * 0.16f + 40, qz * 0.16f + 70);
                    float edge = SS(0.7f, 0.95f, Mathf.Max(Mathf.Abs(qx - gc.x) / (gs.x * 0.5f), Mathf.Abs(qz - gc.z) / (gs.z * 0.5f)));
                    float keep = Mathf.Lerp(0.35f, 0.95f, SS(0.3f, 0.6f, clump + edge * 0.25f));
                    if (R() > keep || Blocked(qx, qz, 0.7f)) continue;
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(b.animeGrassPrefab, animeRoot);
                    float s = Mathf.Lerp(0.4f, 0.8f, R());
                    g.transform.SetPositionAndRotation(new Vector3(qx, Y(qx, qz), qz), Quaternion.Euler(0f, R() * 360f, 0f));
                    g.transform.localScale = new Vector3(s, s * Mathf.Lerp(0.85f, 1.15f, R()), s);
                    foreach (var mr in g.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (b.animeGrassMaterial) mr.sharedMaterial = b.animeGrassMaterial;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    na++;
                }
            }
            if (b.tuftMesh && b.tuftSpacing > 0.1f)
            {
                float sp = b.tuftSpacing;
                for (float x = minX + sp * 0.5f; x < maxX; x += sp)
                for (float z = minZ + sp * 0.5f; z < maxZ; z += sp)
                {
                    float qx = x + (R() - 0.5f) * sp * 0.92f, qz = z + (R() - 0.5f) * sp * 0.92f;
                    if (R() > b.tuftChance || Blocked(qx, qz, 0.5f)) continue; // tufts may overhang dirt edges
                    var g = new GameObject("GrassTuft");
                    g.transform.SetParent(tuftRoot, false);
                    float s = Mathf.Lerp(0.55f, 1.0f, R());
                    g.transform.SetPositionAndRotation(new Vector3(qx, Y(qx, qz), qz), Quaternion.Euler(0f, R() * 360f, 0f));
                    g.transform.localScale = new Vector3(s, s * Mathf.Lerp(0.8f, 1.2f, R()), s);
                    g.AddComponent<MeshFilter>().sharedMesh = b.tuftMesh;
                    var mr = g.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = R() < 0.55f ? b.tuftMaterialA : b.tuftMaterialB;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    nt++;
                }
            }
            animeRoot.name = $"Anime 풀 덤불 ({na})";
            tuftRoot.name = $"NatureStarterKit 풀 포기 ({nt})";
            Undo.RegisterCreatedObjectUndo(root, "Scatter grass");
        }

        // Painterly dirt: flat light/mid blotches, a lighter trodden centre, a darker damp rim
        // where it meets the grass, and a few pebble specks.
        private static Color DirtColour(VillageGroundBaker b, Color[] dirt, Vector2 p, float d, float worn)
        {
            Color light = Color.Lerp(b.dirtColor, new Color(0.95f, 0.87f, 0.69f), 0.5f);
            Color mid = new Color(b.dirtColor.r * 0.82f, b.dirtColor.g * 0.74f, b.dirtColor.b * 0.68f);
            Color dark = new Color(b.dirtColor.r * 0.62f, b.dirtColor.g * 0.55f, b.dirtColor.b * 0.48f);

            float blot = SS(0.42f, 0.6f, Fbm(p.x * 0.55f + 210, p.y * 0.55f + 120));
            Color c = Color.Lerp(mid, b.dirtColor, blot);
            c = Color.Lerp(c, light, worn * 0.55f + SS(0.62f, 0.75f, Fbm(p.x * 0.9f + 400, p.y * 0.9f + 40)) * 0.25f);
            c = Color.Lerp(c, dark, (1f - SS(0.3f, 0.85f, d)) * b.edgeDarkening);
            if (dirt != null)
            {
                Color dt = Tile(dirt, 512, p.x, p.y, 5f);
                c *= Mathf.Lerp(1f, Mathf.Clamp(Lum(dt) / 0.45f, 0.75f, 1.2f), 0.35f);
            }
            float peb = Mathf.PerlinNoise(p.x * 4.3f + 17, p.y * 4.3f + 91);
            if (peb > 0.8f) c = Color.Lerp(c, dark, SS(0.8f, 0.86f, peb) * 0.5f);
            else if (peb > 0.74f) c = Color.Lerp(c, light, SS(0.74f, 0.78f, peb) * 0.35f);
            c.a = 1f;
            return c;
        }

        private static void PathDistance(List<Vector2> line, Vector2 p, out float dist, out float along)
        {
            dist = float.MaxValue;
            along = 0f;
            float run = 0f;
            for (int i = 0; i < line.Count - 1; i++)
            {
                Vector2 a = line[i], ab = line[i + 1] - a;
                float len = ab.magnitude;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                float dd = Vector2.Distance(p, a + ab * t);
                if (dd < dist) { dist = dd; along = run + t * len; }
                run += len;
            }
        }

        private struct PathData
        {
            public GroundDirtPath owner;
            public List<Vector2> line;
        }

        // ---------- helpers ----------

        private static Color[] Grab(Texture2D t, int size)
        {
            if (!t) return null;
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(t, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var o = new Texture2D(size, size, TextureFormat.RGBA32, false);
            o.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            o.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var c = o.GetPixels();
            Object.DestroyImmediate(o);
            return c;
        }

        private static Color Tile(Color[] c, int size, float x, float z, float metres)
        {
            float u = x / metres, v = z / metres;
            u -= Mathf.Floor(u);
            v -= Mathf.Floor(v);
            return c[Mathf.Min(size - 1, (int)(v * size)) * size + Mathf.Min(size - 1, (int)(u * size))];
        }

        private static float Lum(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;

        private static float Fbm(float x, float z)
        {
            float s = 0f, a = 0.5f, f = 1f;
            for (int i = 0; i < 4; i++)
            {
                s += a * Mathf.PerlinNoise(x * f + 31.7f * i, z * f + 17.3f * i);
                f *= 2.03f;
                a *= 0.5f;
            }
            return s / 0.9375f;
        }

        private static float SS(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
