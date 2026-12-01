using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BreadPrototype
{
    [CustomEditor(typeof(VillageVista))]
    public class VillageVistaEditor : UnityEditor.Editor
    {
        private const float BaseDepth = 10f, MaxHeight = 110f, Eps = 0.001f;

        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox(
                "바깥 풍경 바꾸는 법\n" +
                "1. 강: '강 경로' 자식 점들을 옮기면 강이 그 점들을 따라가요 (북쪽 → 남쪽 순서, 마을 안 두 점은 그대로)\n" +
                "2. 산·언덕 높이, 나무 수 등은 아래 값으로 조절\n" +
                "3. '바깥 풍경 굽기'를 누르면 지형·색·풀·나무·바깥 물길이 다시 만들어져요\n" +
                "마을 '지형 굽기'로 언덕을 바꿨다면 경계를 맞추려고 여기서도 한 번 더 구워 주세요.\n" +
                "만든 뒤에는 Terrain 도구로 직접 조각하거나 나무를 더 칠해도 돼요 (다시 구우면 덮어써요).", MessageType.Info);
            var vista = (VillageVista)target;
            if (GUILayout.Button("바깥 풍경 굽기", GUILayout.Height(32))) Bake(vista);
            if (GUILayout.Button("땅 색만 다시 굽기 (나무·풀·물길은 그대로)", GUILayout.Height(24))) BakeGroundColour(vista);
            if (GUILayout.Button("하늘·안개 적용", GUILayout.Height(26))) ApplySky();
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }

        // ---------- context shared by the bake steps ----------

        private sealed class Ctx
        {
            public VillageVista v;
            public GroundHill[] hills;
            public float minX, maxX, minZ, maxZ, flatTop;
            public float ox, oz, cell;
            public int res;
            public float[] h;          // world heights, [z * res + x]
            public float[] slope;      // rise per metre
            public List<Vector2> river = new List<Vector2>();
            public List<float> riverRun = new List<float>();

            public VistaPad[] pads;
            public GroundDirtPatch[] patches;
            public Rect[] patchBoxes;
            public List<GroundDirtPath> paths = new List<GroundDirtPath>();
            public List<List<Vector2>> pathLines = new List<List<Vector2>>();
            public List<Rect> pathBoxes = new List<Rect>();

            public float VillageTop(float x, float z) => flatTop + v.village.HeightAt(hills, x, z);

            // What the bank is like here: a sandy beach, a stony stretch, or grass right down to the water.
            // Two unrelated noises so the kinds come and go irregularly.
            public float SandWidth(float x, float z) => Mathf.Lerp(0.05f, 2.0f, SS(0.38f, 0.66f, Fbm(x * 0.045f + 311f, z * 0.045f + 97f)));
            public float Stony(float x, float z) => SS(0.5f, 0.72f, Fbm(x * 0.06f + 733f, z * 0.06f + 41f));

            // River half width here. Same as WidthFactor in StylizedStream.shader so the carved bed and the
            // water line up: waves of unrelated lengths and directions plus occasional pools, calm near the village.
            public float HalfWidth(float x, float z)
            {
                if (v.riverWidthVariation <= 0f) return v.riverHalfWidth;
                float k = 40f / Mathf.Max(v.riverWidthPeriod, 1f);
                float px = x * k, pz = z * k;
                float w = 0.38f * Mathf.Sin(px * 0.071f + pz * 0.043f + 0.3f) + 0.27f * Mathf.Sin(-px * 0.029f + pz * 0.117f + 2.1f)
                        + 0.15f * Mathf.Sin(px * 0.173f - pz * 0.061f + 4.4f) + 0.2f * Mathf.Sin(px * 0.011f + pz * 0.023f + 1.3f);
                float pool = SS(0.35f, 0.8f, 0.6f * Mathf.Sin(px * 0.037f - pz * 0.089f + 5.2f) + 0.4f * Mathf.Sin(px * 0.131f + pz * 0.053f + 0.7f));
                float f = w * 0.55f + pool * 0.7f;
                float calm = SS(0f, 15f, RectDistance(x, z, out _));
                return v.riverHalfWidth * Mathf.Max(0.35f, 1f + v.riverWidthVariation * f * calm);
            }

            // How much worn dirt the village ground baker paints here (0..1). A copy of its formula, so
            // patches and paths that run off the edge of the square carry on outside it.
            public float Dirt(float x, float z)
            {
                var p = new Vector2(x, z);
                bool near = false;
                foreach (Rect r in patchBoxes) if (r.Contains(p)) { near = true; break; }
                if (!near) foreach (Rect r in pathBoxes) if (r.Contains(p)) { near = true; break; }
                if (!near) return 0f;
                float wob = (Fbm(p.x * 0.9f + 50, p.y * 0.9f + 50) - 0.5f) * 0.9f + (Fbm(p.x * 3.1f + 70, p.y * 3.1f + 70) - 0.5f) * 0.45f;
                float d = 0f;
                for (int i = 0; i < patches.Length; i++)
                {
                    if (!patchBoxes[i].Contains(p)) continue;
                    float soft = patches[i].softness, dist = patches[i].Distance(p);
                    float rough = ((Fbm(p.x * 0.8f + 650 + i * 3, p.y * 0.8f + 350) - 0.5f) * 2f
                                 + (Fbm(p.x * 2.6f + 850, p.y * 2.6f + 950 + i * 7) - 0.5f)) * patches[i].edgeRoughness;
                    d = Mathf.Max(d, patches[i].strength * (1f - SS(-soft, soft, dist + wob + rough)));
                }
                for (int i = 0; i < paths.Count; i++)
                {
                    if (!pathBoxes[i].Contains(p)) continue;
                    GroundDirtPath o = paths[i];
                    PathDistance(pathLines[i], p, out float dist, out float along);
                    float half = o.width * 0.5f * (1f + o.widthJitter * (Mathf.PerlinNoise(along * 0.3f + i * 13.1f, 7.7f) - 0.5f) * 2f);
                    float rough = ((Fbm(p.x * 1.1f + 600 + i * 7, p.y * 1.1f + 300) - 0.5f) * 2f
                                 + (Fbm(p.x * 3.3f + 800, p.y * 3.3f + 900 + i * 5) - 0.5f)) * o.edgeRoughness;
                    float k = o.strength * (1f - SS(-o.softness, o.softness, dist - half + rough));
                    if (o.patchiness > 0f && k > 0f)
                    {
                        float f = 0.75f / o.patchScale;
                        float cut = Mathf.Lerp(0.2f, 0.62f, o.patchiness);
                        k *= SS(cut - 0.03f, cut + 0.05f, Fbm(p.x * f + 1000 + i * 31, p.y * f + 500));
                    }
                    d = Mathf.Max(d, k);
                }
                if (d > 0f) d *= Mathf.Lerp(0.85f, 1.0f, SS(0.25f, 0.65f, Fbm(p.x * 1.7f + 9, p.y * 1.7f + 9)));
                return d;
            }

            // dirt that touches the edge of the square spills a little way outside with a ragged rim
            public float DirtWithSpill(float x, float z)
            {
                float own = Dirt(x, z);
                float d = RectDistance(x, z, out Vector2 edge);
                if (d <= 0f || d >= 6f) return own;
                float reach = 2.2f + Fbm(x * 0.7f + 31f, z * 0.7f + 17f) * 2.6f;
                return Mathf.Max(own, Dirt(edge.x, edge.y) * (1f - SS(0f, reach, d)));
            }

            public float RectDistance(float x, float z, out Vector2 edge)
            {
                float cx = Mathf.Clamp(x, minX, maxX), cz = Mathf.Clamp(z, minZ, maxZ);
                edge = new Vector2(cx, cz);
                return Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
            }

            public bool Inside(float x, float z, float margin) =>
                x > minX + margin && x < maxX - margin && z > minZ + margin && z < maxZ - margin;

            // distance to the river line and how far along it (from the spring) the closest point is
            public float RiverDistance(float x, float z, out float along)
            {
                along = 0f;
                if (river.Count < 2) return float.MaxValue;
                var p = new Vector2(x, z);
                float best = float.MaxValue;
                for (int i = 0; i < river.Count - 1; i++)
                {
                    Vector2 a = river[i], ab = river[i + 1] - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                    float d = Vector2.Distance(p, a + ab * t);
                    if (d < best) { best = d; along = riverRun[i] + t * ab.magnitude; }
                }
                return best;
            }

            public float HeightAt(float x, float z)
            {
                float fx = Mathf.Clamp((x - ox) / cell, 0, res - 1.001f), fz = Mathf.Clamp((z - oz) / cell, 0, res - 1.001f);
                int ix = (int)fx, iz = (int)fz;
                float tx = fx - ix, tz = fz - iz;
                float a = Mathf.Lerp(h[iz * res + ix], h[iz * res + ix + 1], tx);
                float b = Mathf.Lerp(h[(iz + 1) * res + ix], h[(iz + 1) * res + ix + 1], tx);
                return Mathf.Lerp(a, b, tz);
            }

            public float SlopeAt(float x, float z)
            {
                int ix = Mathf.Clamp(Mathf.RoundToInt((x - ox) / cell), 0, res - 1);
                int iz = Mathf.Clamp(Mathf.RoundToInt((z - oz) / cell), 0, res - 1);
                return slope[iz * res + ix];
            }
        }

        // ---------- bake ----------

        public static void BakeGroundColour(VillageVista v)
        {
            if (!v.terrain) { Debug.LogError("[VillageVista] 먼저 '바깥 풍경 굽기'를 해 주세요."); return; }
            Ctx c = Prepare(v);
            if (c == null) return;
            BakeHeights(c);   // only for colour lookups; the terrain heights are left untouched
            BakeColour(c, v.terrain);
            ClearGrassOnDirt(c, v.terrain);
            AssetDatabase.SaveAssets();
        }

        // grass that now stands on dirt is removed; every other grass cell is left as it is
        private static void ClearGrassOnDirt(Ctx c, Terrain terrain)
        {
            TerrainData data = terrain.terrainData;
            int dres = data.detailResolution;
            if (dres == 0) return;
            float dc = c.v.size / dres;
            for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
            {
                int[,] map = data.GetDetailLayer(0, 0, dres, dres, layer);
                bool changed = false;
                for (int j = 0; j < dres; j++)
                for (int i = 0; i < dres; i++)
                {
                    if (map[j, i] == 0) continue;
                    if (c.DirtWithSpill(c.ox + (i + 0.5f) * dc, c.oz + (j + 0.5f) * dc) > 0.3f) { map[j, i] = 0; changed = true; }
                }
                if (changed) data.SetDetailLayer(0, 0, layer, map);
            }
        }

        public static void Bake(VillageVista v)
        {
            Ctx c = Prepare(v);
            if (c == null) return;
            try
            {
                EditorUtility.DisplayProgressBar("바깥 풍경 굽기", "지형 높이", 0.1f);
                BakeHeights(c);
                Terrain terrain = EnsureTerrain(c);
                EditorUtility.DisplayProgressBar("바깥 풍경 굽기", "땅 색", 0.35f);
                BakeColour(c, terrain);
                EditorUtility.DisplayProgressBar("바깥 풍경 굽기", "풀", 0.6f);
                BakeGrass(c, terrain);
                EditorUtility.DisplayProgressBar("바깥 풍경 굽기", "나무", 0.75f);
                BakeTrees(c, terrain);
                EditorUtility.DisplayProgressBar("바깥 풍경 굽기", "물길과 강가", 0.9f);
                BakeRiver(c);
                terrain.Flush();
                SeatGrounded(v, terrain);
                SetupDecorCulling(v);
            }
            finally { EditorUtility.ClearProgressBar(); }
            AssetDatabase.SaveAssets();
            Debug.Log($"[VillageVista] 바깥 풍경을 구웠어요. ({v.size:0} m, 강 점 {c.river.Count}개)");
        }

        private static Ctx Prepare(VillageVista v)
        {
            if (!v.village || !v.village.ground || !v.groundBaker) { Debug.LogError("[VillageVista] village / groundBaker가 비어 있어요."); return null; }
            Directory.CreateDirectory(v.assetFolder);
            var c = new Ctx { v = v, hills = v.village.GetComponentsInChildren<GroundHill>() };
            Transform g = v.village.ground.transform;
            Vector3 gc = g.position, gs = g.lossyScale;
            c.minX = gc.x - gs.x * 0.5f; c.maxX = gc.x + gs.x * 0.5f;
            c.minZ = gc.z - gs.z * 0.5f; c.maxZ = gc.z + gs.z * 0.5f;
            c.flatTop = gc.y + Mathf.Abs(gs.y) * 0.5f;
            c.res = v.heightResolution;
            c.cell = v.size / (c.res - 1);
            // snap the terrain grid onto the village mesh grid so the shared edge has the same vertices
            c.ox = c.minX + Mathf.Round((gc.x - v.size * 0.5f - c.minX) / c.cell) * c.cell;
            c.oz = c.minZ + Mathf.Round((gc.z - v.size * 0.5f - c.minZ) / c.cell) * c.cell;
            if (v.riverPath)
                foreach (Transform p in v.riverPath) c.river.Add(new Vector2(p.position.x, p.position.z));
            float run = 0f;
            for (int i = 0; i < c.river.Count; i++)
            {
                if (i > 0) run += Vector2.Distance(c.river[i - 1], c.river[i]);
                c.riverRun.Add(run);
            }
            // dirt patches on the village ground plus the ones placed under the vista (wider dirt near landmarks)
            var allPatches = new List<GroundDirtPatch>(v.groundBaker.GetComponentsInChildren<GroundDirtPatch>());
            allPatches.AddRange(v.GetComponentsInChildren<GroundDirtPatch>());
            c.patches = allPatches.ToArray();
            c.patchBoxes = new Rect[c.patches.Length];
            for (int i = 0; i < c.patches.Length; i++) c.patchBoxes[i] = c.patches[i].Bounds();
            c.pads = v.GetComponentsInChildren<VistaPad>();
            // dirt paths drawn on the village ground plus the ones placed under the vista (paths out to landmarks)
            var allPaths = new List<GroundDirtPath>(v.groundBaker.GetComponentsInChildren<GroundDirtPath>());
            allPaths.AddRange(v.GetComponentsInChildren<GroundDirtPath>());
            foreach (var path in allPaths)
            {
                var line = path.Sample();
                if (line.Count < 2) continue;
                float m = path.width * (0.5f + path.widthJitter) + path.softness + path.edgeRoughness * 1.5f + 1.5f;
                float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
                foreach (var q in line) { x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); z0 = Mathf.Min(z0, q.y); z1 = Mathf.Max(z1, q.y); }
                c.paths.Add(path);
                c.pathLines.Add(line);
                c.pathBoxes.Add(Rect.MinMaxRect(x0 - m, z0 - m, x1 + m, z1 + m));
            }
            return c;
        }

        private static void BakeHeights(Ctx c)
        {
            VillageVista v = c.v;
            int res = c.res;
            c.h = new float[res * res];
            for (int j = 0; j < res; j++)
            for (int i = 0; i < res; i++)
            {
                float x = c.ox + i * c.cell, z = c.oz + j * c.cell;
                float d = c.RectDistance(x, z, out Vector2 e);
                float hw;
                if (d <= Eps)
                    // under the village: the shared rim matches the mesh, the rest hides below it
                    hw = c.VillageTop(x, z) - (c.Inside(x, z, Eps) ? 0.3f : 0f);
                else
                {
                    float dr = c.RiverDistance(x, z, out float along);
                    float edgeH = c.VillageTop(e.x, e.y);
                    hw = Mathf.Lerp(edgeH, Landscape(c, x, z, d, dr, along), SS(0f, v.seamBlend, d));
                    // the stream bed, getting deeper away from the village edge and from the spring
                    float rw = c.HalfWidth(x, z);
                    float ch = SS(rw + 1.0f, rw * 0.45f, dr) * SS(0f, 5f, d) * SS(0f, 6f, along);
                    hw = Mathf.Lerp(hw, -v.riverDepth, ch);
                    // hand-placed pads: hill tops for landmarks, level spots, basins under waterfalls
                    foreach (VistaPad pad in c.pads)
                    {
                        if (!pad || !pad.isActiveAndEnabled) continue;
                        float k = pad.Weight(x, z) * SS(0f, 4f, d);
                        if (k > 0f) hw = Mathf.Lerp(hw, pad.Height, k);
                    }
                }
                c.h[j * res + i] = hw;
            }
            c.slope = new float[res * res];
            for (int j = 0; j < res; j++)
            for (int i = 0; i < res; i++)
            {
                float dx = c.h[j * res + Mathf.Min(i + 1, res - 1)] - c.h[j * res + Mathf.Max(i - 1, 0)];
                float dz = c.h[Mathf.Min(j + 1, res - 1) * res + i] - c.h[Mathf.Max(j - 1, 0) * res + i];
                c.slope[j * res + i] = Mathf.Sqrt(dx * dx + dz * dz) / (2f * c.cell);
            }
        }

        // Meadow swells near the village, broad hills further out and a ridged mountain ring at the
        // edge; the river runs through a flat valley that cuts the southern mountains.
        private static float Landscape(Ctx c, float x, float z, float d, float dr, float along)
        {
            VillageVista v = c.v;
            float meadow = Fbm(x * 0.03f + 11f, z * 0.03f + 5f) * v.meadowHeight * SS(0f, 22f, d);
            float hills = SS(0.42f, 0.8f, Fbm(x * 0.008f + 200f, z * 0.008f + 50f)) * v.hillHeight * SS(30f, 100f, d);
            float ridge = 1f - Mathf.Abs(2f * Fbm(x * 0.006f + 500f, z * 0.006f + 300f) - 1f);
            float mount = SS(v.mountainStart - 50f, v.mountainStart + 60f, d) * (0.4f + 0.6f * ridge) * v.mountainHeight;
            // a broad valley follows the river; around the spring it ends in a rounded hollow in the hills
            float rw = c.HalfWidth(x, z);
            float valley = SS(rw + v.floodplain + 70f, rw + v.floodplain, dr);
            float l = meadow + (hills + mount) * (1f - valley);
            float flat = SS(rw + v.floodplain, rw + 2f, dr);
            return Mathf.Lerp(l, 0.22f + meadow * 0.15f, flat);
        }

        private static Terrain EnsureTerrain(Ctx c)
        {
            VillageVista v = c.v;
            string dataPath = $"{v.assetFolder}/VistaTerrain.asset";
            TerrainData data = v.terrain ? v.terrain.terrainData : AssetDatabase.LoadAssetAtPath<TerrainData>(dataPath);
            if (!data)
            {
                data = new TerrainData();
                AssetDatabase.CreateAsset(data, dataPath);
            }
            data.heightmapResolution = c.res;
            data.size = new Vector3(v.size, MaxHeight, v.size);
            var hm = new float[c.res, c.res];
            for (int j = 0; j < c.res; j++)
            for (int i = 0; i < c.res; i++)
                hm[j, i] = Mathf.Clamp01((c.h[j * c.res + i] + BaseDepth) / MaxHeight);
            data.SetHeights(0, 0, hm);

            // cut the terrain away under the village square
            int hr = data.holesResolution;
            var holes = new bool[hr, hr];
            float hc = v.size / hr;
            for (int j = 0; j < hr; j++)
            for (int i = 0; i < hr; i++)
            {
                float x0 = c.ox + i * hc, z0 = c.oz + j * hc;
                holes[j, i] = !(x0 >= c.minX - Eps && x0 + hc <= c.maxX + Eps && z0 >= c.minZ - Eps && z0 + hc <= c.maxZ + Eps);
            }
            data.SetHoles(0, 0, holes);
            EditorUtility.SetDirty(data);

            Terrain terrain = v.terrain;
            if (!terrain)
            {
                GameObject go = Terrain.CreateTerrainGameObject(data);
                Undo.RegisterCreatedObjectUndo(go, "Create vista terrain");
                go.name = "바깥 지형 · Terrain";
                go.transform.SetParent(v.transform, true);
                terrain = go.GetComponent<Terrain>();
                Undo.RecordObject(v, "Vista terrain");
                v.terrain = terrain;
            }
            Undo.RecordObject(terrain.transform, "Vista terrain");
            terrain.transform.position = new Vector3(c.ox, -BaseDepth, c.oz);
            Undo.RecordObject(terrain, "Vista terrain");
            if (!terrain.materialTemplate)
            {
                string matPath = $"{v.assetFolder}/VistaTerrain.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!mat)
                {
                    mat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                terrain.materialTemplate = mat;
            }
            terrain.heightmapPixelError = 1f;
            terrain.basemapDistance = 2000f;
            terrain.drawInstanced = true;
            terrain.treeDistance = v.treeDrawDistance;
            terrain.treeBillboardDistance = v.treeDrawDistance;   // mesh trees only; the fog hides the cut-off
            terrain.treeMaximumFullLODCount = 10000;
            terrain.detailObjectDistance = 110f;
            terrain.detailObjectDensity = 1f;
            terrain.shadowCastingMode = ShadowCastingMode.TwoSided;
            return terrain;
        }

        // Trees keep clear of the windmill hill top, the waterfall pool and similar pads (not the high plateau).
        private static bool OnLandmark(Ctx c, float x, float z)
        {
            foreach (VistaPad pad in c.pads)
                if (pad && pad.isActiveAndEnabled && pad.Height < 20f && pad.Weight(x, z) > 0.05f) return true;
            return false;
        }

        private static TreePrototype[] ForestPrototypes(VillageVista v)
        {
            if (v.forestTrees == null) return null;
            var list = new List<TreePrototype>();
            foreach (GameObject t in v.forestTrees)
            {
                // terrain trees need a renderer or an LOD group on the prefab root
                if (!t || (!t.GetComponent<MeshRenderer>() && !t.GetComponent<LODGroup>())) continue;
                // terrain trees are drawn instanced when their materials allow it
                foreach (Renderer rr in t.GetComponentsInChildren<Renderer>())
                    foreach (Material m in rr.sharedMaterials)
                        if (m && !m.enableInstancing) { m.enableInstancing = true; EditorUtility.SetDirty(m); }
                list.Add(new TreePrototype { prefab = t, bendFactor = 0f });
            }
            return list.Count > 0 ? list.ToArray() : null;
        }

        // Small scenery (flowers, tufts, stones) out in the vista fades out by distance: each piece gets a
        // one-level LOD group that culls it at about decorDrawDistance (bigger pieces stay longer).
        private static readonly string[] DecorGroups =
            { "꽃 · 바깥 초원", "돌 · 바깥 초원", "생성됨 · 강가 풀꽃", "생성됨 · 강가 돌", "생성됨 · 물속 돌" };

        public static void SetupDecorCulling(VillageVista v)
        {
            float bias = Mathf.Max(QualitySettings.lodBias, 0.01f);
            foreach (string name in DecorGroups)
            {
                Transform group = v.transform.Find(name);
                if (!group) continue;
                foreach (Transform t in group)
                {
                    Renderer[] rs = t.GetComponentsInChildren<Renderer>();
                    if (rs.Length == 0) continue;
                    LODGroup lg = t.GetComponent<LODGroup>();
                    if (!lg) lg = t.gameObject.AddComponent<LODGroup>();
                    lg.SetLODs(new[] { new LOD(0.01f, rs) });
                    lg.RecalculateBounds();
                    // relative screen height at distance D is size / (2 D tan(fov/2)); about 1.15 D for a 60 degree view
                    float reach = v.decorDrawDistance * Mathf.Clamp(lg.size / 0.8f, 1f, 2.5f);
                    float cull = Mathf.Clamp(bias * lg.size / (1.15f * reach), 0.0005f, 0.5f);
                    lg.SetLODs(new[] { new LOD(cull, rs) });
                    lg.fadeMode = LODFadeMode.None;
                }
            }
        }

        // Hand-placed scenery marked VistaGrounded follows the new ground.
        private static void SeatGrounded(VillageVista v, Terrain terrain)
        {
            float Ground(Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;
            foreach (VistaGrounded g in Object.FindObjectsByType<VistaGrounded>(FindObjectsInactive.Include))
            {
                if (g.seatChildren)
                    foreach (Transform t in g.transform)
                    {
                        Undo.RecordObject(t, "Seat on vista");
                        Vector3 p = t.position;
                        t.position = new Vector3(p.x, Ground(p) + g.heightOffset, p.z);
                    }
                else
                {
                    Undo.RecordObject(g.transform, "Seat on vista");
                    Vector3 p = g.transform.position;
                    g.transform.position = new Vector3(p.x, Ground(p) + g.heightOffset, p.z);
                }
            }
        }

        // ---------- colour ----------

        // The village meadow is URP/Lit with its baked colour map multiplied (Detail x2) by a 3 m grass-stroke
        // texture. Terrain layers can't multiply, so each layer is that stroke texture pre-tinted with one of
        // the meadow colours, and the splat weights reproduce the same noise blend as VillageGroundBakerEditor.
        private static void BakeColour(Ctx c, Terrain terrain)
        {
            VillageVista v = c.v;
            VillageGroundBaker b = v.groundBaker;
            Material groundMat = v.village.ground.sharedMaterial;
            Texture detail = groundMat && groundMat.HasProperty("_DetailAlbedoMap") ? groundMat.GetTexture("_DetailAlbedoMap") : null;
            Vector3 gs = v.village.ground.transform.lossyScale, gc = v.village.ground.transform.position;
            Vector2 tiles = detail ? groundMat.GetTextureScale("_DetailAlbedoMap") : new Vector2(18f, 13.333f);
            Vector2 tile2 = new Vector2(gs.x / Mathf.Max(tiles.x, 0.01f), gs.z / Mathf.Max(tiles.y, 0.01f));
            float tile = tile2.x;
            // mirrored sample m(u) = d(1 - u) at (x - ox)/tile + off/tile has to equal d(tiles/2 - (x - cx)/tile)
            Vector2 offset = new Vector2(
                Repeat(tile2.x * (1f - tiles.x * 0.5f) + c.ox - gc.x, tile2.x),
                Repeat(tile2.y * (1f - tiles.y * 0.5f) + c.oz - gc.z, tile2.y));

            Color warmLight = Color.Lerp(b.grassLight, b.grassWarm, 0.2f);
            var layers = new[]
            {
                Layer(v, "VistaGrassDeep", detail, b.grassDeep, tile2, offset),
                Layer(v, "VistaGrassLight", detail, warmLight, tile2, offset),
                Layer(v, "VistaGrassHill", detail, v.mountainGreen, tile2, offset),
                // one layer for dirt, river bed and bare rock: URP terrain draws only four layers in one pass
                DirtLayer(v, b, c),
            };
            TerrainData data = terrain.terrainData;
            data.terrainLayers = layers;
            int r = Mathf.Clamp(v.colourResolution, 256, 2048);
            data.alphamapResolution = r;
            var w = new float[r, r, layers.Length];
            for (int y = 0; y < r; y++)
            for (int x = 0; x < r; x++)
            {
                float wx = c.ox + (x + 0.5f) / r * v.size, wz = c.oz + (y + 0.5f) / r * v.size;
                // same deep -> light blend the village colour map uses
                float light = SS(0.28f, 0.62f, Fbm(wx * 0.07f + 100, wz * 0.07f + 100));
                float hw = c.HeightAt(wx, wz);
                float hill = SS(4f, 45f, hw) * 0.7f;
                float rock = SS(0.55f, 1.1f, c.SlopeAt(wx, wz)) * SS(0.4f, 0.65f, Fbm(wx * 0.05f + 70, wz * 0.05f + 20) + 0.25f) * 0.3f;   // bare slopes share the dirt layer, so only a hint
                float dr = c.RiverDistance(wx, wz, out _);
                float rw = c.HalfWidth(wx, wz);
                float sand = c.SandWidth(wx, wz) + c.Stony(wx, wz) * 0.6f;
                float bed = Mathf.Max(rock, SS(rw + sand, rw - 0.4f, dr) * (1f - SS(0.1f, 0.6f, hw)));
                float dirt = 1f - (1f - c.DirtWithSpill(wx, wz)) * (1f - bed);
                w[y, x, 0] = (1f - light) * (1f - hill) * (1f - dirt);
                w[y, x, 1] = light * (1f - hill) * (1f - dirt);
                w[y, x, 2] = hill * (1f - dirt);
                w[y, x, 3] = dirt;
            }
            data.SetAlphamaps(0, 0, w);
        }

        private static float Repeat(float x, float m) => x - Mathf.Floor(x / m) * m;

        private static TerrainLayer Layer(VillageVista v, string name, Texture detail, Color tint, Vector2 tile, Vector2 offset)
        {
            int size = 512;
            Color[] d = detail ? Grab(detail, size) : null;
            var px = new Color[size * size];
            Color tl = tint.linear;
            // URP Lit's Detail x2: albedo * (2 * detail), on linear colours
            const float colourSpaceDouble = 2f;
            for (int i = 0; i < px.Length; i++)
            {
                Color o = tint;
                if (d != null)
                {
                    int px0 = i % size, py0 = i / size;
                    Color dl = d[(size - 1 - py0) * size + (size - 1 - px0)].linear;   // mirrored like the village UVs
                    o = new Color(Mathf.Clamp01(tl.r * dl.r * colourSpaceDouble), Mathf.Clamp01(tl.g * dl.g * colourSpaceDouble), Mathf.Clamp01(tl.b * dl.b * colourSpaceDouble)).gamma;
                }
                o.a = 0f;   // terrain reads diffuse alpha as smoothness: keep it matte like the village ground
                px[i] = o;
            }
            string texPath = $"{v.assetFolder}/{name}.png";
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);

            string layerPath = $"{v.assetFolder}/{name}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (!layer)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, layerPath);
            }
            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            layer.tileSize = tile;
            layer.tileOffset = offset;
            layer.smoothness = 0f;
            layer.metallic = 0f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        // The baker's dirt: light/mid blotches over its dirt texture, no grass-stroke detail on top.
        private static TerrainLayer DirtLayer(VillageVista v, VillageGroundBaker b, Ctx c)
        {
            const int size = 512;
            const float tile = 5f;
            Color[] dt = b.dirtTexture ? Grab(b.dirtTexture, size) : null;
            Color mid = new Color(b.dirtColor.r * 0.82f, b.dirtColor.g * 0.74f, b.dirtColor.b * 0.68f);
            Color light = Color.Lerp(b.dirtColor, new Color(0.95f, 0.87f, 0.69f), 0.5f);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // tileable blotches: noise sampled on a torus
                float a = x / (float)size * Mathf.PI * 2f, bb = y / (float)size * Mathf.PI * 2f;
                float blot = SS(0.4f, 0.62f, Mathf.PerlinNoise(Mathf.Cos(a) * 1.6f + Mathf.Sin(bb) * 0.7f + 20f, Mathf.Sin(a) * 1.6f + Mathf.Cos(bb) * 1.6f + 7f));
                // the village ground's dirt mix (its grass-stroke overlay darkens it a touch, hence the 0.93)
                // big blotches would repeat every tile, so only a faint wash; the broad variation comes from the splat blend
                Color col = Color.Lerp(Color.Lerp(mid, b.dirtColor, 0.62f + blot * 0.16f), light, 0.08f) * 0.93f;
                if (dt != null)
                {
                    Color t = dt[y * size + x];
                    float lum = t.r * 0.3f + t.g * 0.59f + t.b * 0.11f;
                    col *= Mathf.Lerp(1f, Mathf.Clamp(lum / 0.45f, 0.75f, 1.2f), 0.35f);
                }
                col.a = 0f;
                px[y * size + x] = col;
            }
            string texPath = $"{v.assetFolder}/VistaDirt.png";
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            string layerPath = $"{v.assetFolder}/VistaDirt.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (!layer)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, layerPath);
            }
            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            layer.tileSize = new Vector2(tile, tile);
            layer.tileOffset = new Vector2(Repeat(c.ox, tile), Repeat(c.oz, tile));
            layer.smoothness = 0f;
            layer.metallic = 0f;
            EditorUtility.SetDirty(layer);
            return layer;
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

        private static Color[] Grab(Texture t, int size)
        {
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

        // ---------- grass ----------

        private static void BakeGrass(Ctx c, Terrain terrain)
        {
            VillageVista v = c.v;
            VillageGroundBaker b = v.groundBaker;
            var protos = new List<DetailPrototype>();
            GameObject anime = b.animeGrassPrefab ? GrassPrefab(v, "VistaGrass", b.animeGrassPrefab.GetComponent<MeshFilter>().sharedMesh, b.animeGrassMaterial) : null;
            GameObject tuft = b.tuftMesh ? GrassPrefab(v, "VistaTuft", b.tuftMesh, b.tuftMaterialA) : null;
            if (anime) protos.Add(Detail(anime, 0.4f, 0.8f, 0.35f, 0.9f));
            if (tuft) protos.Add(Detail(tuft, 0.55f, 1.0f, 0.45f, 1.2f));
            TerrainData data = terrain.terrainData;
            data.detailPrototypes = protos.ToArray();
            int dres = Mathf.RoundToInt(v.size / 0.5f);
            data.SetDetailResolution(dres, 32);
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            var rng = new System.Random(v.seed + 7);
            float dc = v.size / dres;
            for (int layer = 0; layer < protos.Count; layer++)
            {
                var map = new int[dres, dres];
                float chance = v.grassDensity * (layer == 0 ? 1f : 0.55f);
                for (int j = 0; j < dres; j++)
                for (int i = 0; i < dres; i++)
                {
                    float x = c.ox + (i + 0.5f) * dc, z = c.oz + (j + 0.5f) * dc;
                    float d = c.RectDistance(x, z, out _);
                    if (d < 0.3f) continue;
                    if (c.RiverDistance(x, z, out _) < c.HalfWidth(x, z) + c.SandWidth(x, z) * 0.7f + 0.1f) continue;
                    float hw = c.HeightAt(x, z);
                    if (c.DirtWithSpill(x, z) > 0.3f) continue;
                    float p = chance * Mathf.Lerp(1f, 0.25f, SS(30f, 150f, d)) * (1f - SS(0.7f, 1.1f, c.SlopeAt(x, z))) * (1f - SS(25f, 45f, hw));
                    p *= Mathf.Lerp(0.45f, 1.15f, SS(0.3f, 0.6f, Mathf.PerlinNoise(x * 0.16f + 40, z * 0.16f + 70)));
                    if (rng.NextDouble() < p) map[j, i] = 1;
                }
                data.SetDetailLayer(0, 0, layer, map);
            }
        }

        private static GameObject GrassPrefab(VillageVista v, string name, Mesh mesh, Material mat)
        {
            string path = $"{v.assetFolder}/{name}.prefab";
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            if (mat && !mat.enableInstancing) { mat.enableInstancing = true; EditorUtility.SetDirty(mat); }
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static DetailPrototype Detail(GameObject prefab, float minW, float maxW, float minH, float maxH) => new DetailPrototype
        {
            prototype = prefab,
            usePrototypeMesh = true,
            useInstancing = true,
            renderMode = DetailRenderMode.VertexLit,
            minWidth = minW, maxWidth = maxW, minHeight = minH, maxHeight = maxH,
            healthyColor = Color.white, dryColor = Color.white,
            noiseSpread = 0.3f,
        };

        // ---------- trees ----------

        private static void BakeTrees(Ctx c, Terrain terrain)
        {
            VillageVista v = c.v;
            var protos = ForestPrototypes(v) ?? TreePrototypes(v);
            TerrainData data = terrain.terrainData;
            data.treePrototypes = protos;
            var rng = new System.Random(v.seed);
            float R() => (float)rng.NextDouble();
            var trees = new List<TreeInstance>();
            const float grid = 6.5f;
            for (float z = c.oz + grid * 0.5f; z < c.oz + v.size; z += grid)
            for (float x = c.ox + grid * 0.5f; x < c.ox + v.size; x += grid)
            {
                float px = x + (R() - 0.5f) * grid * 0.9f, pz = z + (R() - 0.5f) * grid * 0.9f;
                float d = c.RectDistance(px, pz, out _);
                if (d < 10f) continue;
                if (c.RiverDistance(px, pz, out _) < c.HalfWidth(px, pz) + 6f) continue;
                if (c.SlopeAt(px, pz) > 0.8f) continue;
                if (c.DirtWithSpill(px, pz) > 0.15f) continue;            // paths and worn patches stay open
                if (OnLandmark(c, px, pz)) continue;
                float forest = SS(0.43f, 0.58f, Fbm(px * 0.011f + 7f, pz * 0.011f + 3f));
                float p = forest * 0.95f + 0.05f;
                // the meadow next to the village keeps only loose groups and a few lone trees
                p *= Mathf.Lerp(0.18f, 1f, SS(15f, 70f, d));
                p *= 1f - SS(35f, 60f, c.HeightAt(px, pz)) * 0.6f;   // thinner on the high ridges
                if (R() > p) continue;
                float s = Mathf.Lerp(0.75f, 1.35f, R());
                trees.Add(new TreeInstance
                {
                    prototypeIndex = rng.Next(protos.Length),
                    position = new Vector3((px - c.ox) / v.size, 0f, (pz - c.oz) / v.size),
                    widthScale = s * Mathf.Lerp(0.9f, 1.1f, R()),
                    heightScale = s,
                    rotation = R() * Mathf.PI * 2f,
                    color = Color.white,
                    lightmapColor = Color.white,
                });
            }
            // keep the nearest ones when there are too many
            if (trees.Count > v.farTreeCount)
            {
                trees.Sort((a, bb) => Dist(c, a).CompareTo(Dist(c, bb)));
                trees.RemoveRange(v.farTreeCount, trees.Count - v.farTreeCount);
            }
            data.SetTreeInstances(trees.ToArray(), true);

            // a few real village trees right outside the square so the edge matches the village
            Transform near = Fresh(v.transform, "생성됨 · 가까운 나무");
            if (!v.nearTree) return;
            var placed = new List<Vector2>();
            for (int tries = 0; tries < 4000 && placed.Count < v.nearTreeCount; tries++)
            {
                float px = Mathf.Lerp(c.minX - 55f, c.maxX + 55f, R()), pz = Mathf.Lerp(c.minZ - 55f, c.maxZ + 55f, R());
                float d = c.RectDistance(px, pz, out _);
                if (d < 6f || d > 55f) continue;
                if (c.RiverDistance(px, pz, out _) < c.HalfWidth(px, pz) + 5f) continue;
                if (SS(0.4f, 0.6f, Fbm(px * 0.02f + 9f, pz * 0.02f + 4f)) < R() * 0.9f) continue;
                var q = new Vector2(px, pz);
                bool crowded = false;
                foreach (var o in placed) if (Vector2.Distance(o, q) < 9f) { crowded = true; break; }
                if (crowded) continue;
                placed.Add(q);
                var t = (GameObject)PrefabUtility.InstantiatePrefab(v.nearTree, near);
                float s = Mathf.Lerp(7.5f, 10.5f, R());
                t.transform.SetPositionAndRotation(new Vector3(px, c.HeightAt(px, pz) - 0.25f, pz), Quaternion.Euler(0f, R() * 360f, 0f));
                t.transform.localScale = Vector3.one * s;
            }
        }

        private static float Dist(Ctx c, TreeInstance t) =>
            c.RectDistance(c.ox + t.position.x * c.v.size, c.oz + t.position.z * c.v.size, out _);

        // Soft round storybook trees for the distance: a trunk and a few lumpy balls of leaves,
        // coloured from the village tree so the forest reads as the same kind of tree.
        private static TreePrototype[] TreePrototypes(VillageVista v)
        {
            Color leaf = new Color(0.36f, 0.62f, 0.24f), bark = new Color(0.45f, 0.3f, 0.2f);
            if (v.nearTree)
                foreach (var r in v.nearTree.GetComponentsInChildren<Renderer>())
                    foreach (var m in r.sharedMaterials)
                    {
                        if (!m) continue;
                        if (m.name.ToLower().Contains("leaf")) leaf = Average(m) * 1.2f;
                        else bark = Color.Lerp(Average(m), new Color(0.35f, 0.27f, 0.22f), 0.55f);
                    }
            Material leafA = LitMaterial(v, "VistaLeafA", leaf);
            Material leafB = LitMaterial(v, "VistaLeafB", Color.Lerp(leaf, new Color(0.78f, 0.86f, 0.36f), 0.3f));
            Material leafC = LitMaterial(v, "VistaLeafC", Color.Lerp(leaf, new Color(0.18f, 0.42f, 0.32f), 0.3f));
            Material barkM = LitMaterial(v, "VistaBark", bark);
            var shapes = new[]
            {
                new[] { new Vector4(0f, 6.2f, 0f, 3.4f), new Vector4(1.8f, 5.3f, 0.6f, 2.5f), new Vector4(-1.6f, 5.6f, -0.9f, 2.6f), new Vector4(0.2f, 8f, -0.2f, 2.3f) },
                new[] { new Vector4(0f, 6.4f, 0f, 2.7f), new Vector4(0f, 8.8f, 0.1f, 2.0f), new Vector4(0.9f, 5.1f, 0.4f, 2.0f), new Vector4(-0.7f, 7.4f, -0.5f, 1.9f) },
                new[] { new Vector4(0f, 5.6f, 0f, 3.6f), new Vector4(2.6f, 5.0f, 0.5f, 2.6f), new Vector4(-2.4f, 5.2f, -0.6f, 2.7f), new Vector4(0.4f, 7.1f, 1.2f, 2.4f) },
            };
            var mats = new[] { leafA, leafB, leafC, leafA };
            var protos = new TreePrototype[4];
            for (int k = 0; k < 4; k++)
            {
                Mesh mesh = TreeMesh(shapes[k % 3], k);
                string meshPath = $"{v.assetFolder}/VistaTree_{k}.asset";
                var old = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (old) { old.Clear(); EditorUtility.CopySerialized(mesh, old); mesh = old; }
                else AssetDatabase.CreateAsset(mesh, meshPath);
                var go = new GameObject($"VistaTree_{k}");
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = new[] { barkM, mats[k] };
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{v.assetFolder}/VistaTree_{k}.prefab");
                Object.DestroyImmediate(go);
                protos[k] = new TreePrototype { prefab = prefab, bendFactor = 0f };
            }
            return protos;
        }

        private static Mesh TreeMesh(Vector4[] balls, int seed)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var trunk = new List<int>();
            var leaves = new List<int>();
            // trunk: tapered hexagonal post
            const int sides = 6;
            for (int k = 0; k <= sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(n * 0.45f + Vector3.down * 0.6f); norms.Add(n);
                verts.Add(n * 0.28f + Vector3.up * 5.6f); norms.Add(n);
            }
            for (int k = 0; k < sides; k++)
            {
                int a = k * 2;
                trunk.AddRange(new[] { a, a + 1, a + 3, a, a + 3, a + 2 });
            }
            Icosphere(out var sv, out var st);
            for (int bi = 0; bi < balls.Length; bi++)
            {
                Vector4 ball = balls[bi];
                int start = verts.Count;
                foreach (Vector3 p in sv)
                {
                    float lump = 1f + (Mathf.PerlinNoise(p.x * 1.7f + bi * 3.1f + seed, p.z * 1.7f + p.y * 1.3f) - 0.5f) * 0.28f;
                    var q = new Vector3(p.x, p.y * 0.86f, p.z) * ball.w * lump;
                    verts.Add(new Vector3(ball.x, ball.y, ball.z) + q);
                    norms.Add(p);
                }
                foreach (int t in st) leaves.Add(start + t);
            }
            var mesh = new Mesh { name = $"VistaTree_{seed}" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(trunk, 0);
            mesh.SetTriangles(leaves, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Icosphere(out List<Vector3> verts, out List<int> tris)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            verts = new List<Vector3>
            {
                new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
                new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
                new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            tris = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                                   3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int s = 0; s < 2; s++)
            {
                var cache = new Dictionary<long, int>();
                var next = new List<int>();
                var vv = verts;
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int m)) return m;
                    vv.Add(((vv[a] + vv[b]) * 0.5f).normalized);
                    return cache[key] = vv.Count - 1;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], cc = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, cc), ca = Mid(cc, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, cc, ca, bc, ab, bc, ca });
                }
                tris = next;
            }
        }

        private static Material LitMaterial(VillageVista v, string name, Color colour)
        {
            string path = $"{v.assetFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", 0.08f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // base colour times the average of its texture
        private static Color Average(Material m)
        {
            Color tint = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
            Texture tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            if (!tex) return tint;
            var rt = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(tex, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var o = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            o.ReadPixels(new Rect(0, 0, 8, 8), 0, 0);
            o.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Color sum = Color.clear;
            foreach (Color p in o.GetPixels()) sum += p;
            Object.DestroyImmediate(o);
            Color avg = sum / 64f;
            return new Color(tint.r * avg.r, tint.g * avg.g, tint.b * avg.b, 1f);
        }

        // ---------- river ----------

        private static void BakeRiver(Ctx c)
        {
            VillageVista v = c.v;
            Transform root = Fresh(v.transform, "생성됨 · 바깥 물길");
            Transform stones = Fresh(v.transform, "생성됨 · 강가 돌");
            var stream = GameObject.Find("물길")?.GetComponent<MeshRenderer>();
            if (!stream || c.river.Count < 2) { Debug.LogWarning("[VillageVista] '물길' 또는 강 경로 점이 없어요."); return; }
            Material source = stream.sharedMaterial;
            string waterFolder = $"{v.assetFolder}/Water";
            Directory.CreateDirectory(waterFolder);
            float y = stream.transform.position.y, sy = stream.transform.lossyScale.y;
            int n = c.river.Count;
            for (int k = 0; k < n - 1; k++)
            {
                Vector2 a = c.river[k], b = c.river[k + 1];
                Vector2 mid = (a + b) * 0.5f;
                // the stretch through the village already has its own stream
                if (c.RectDistance(a.x, a.y, out _) <= 0.01f && c.RectDistance(b.x, b.y, out _) <= 0.01f) continue;
                Vector2 dir = (b - a).normalized;
                Vector2 dirPrev = k > 0 ? (a - c.river[k - 1]).normalized : dir;
                Vector2 dirNext = k < n - 2 ? (c.river[k + 2] - b).normalized : dir;
                Vector2 nA = (dirPrev + dir).normalized, nB = (dir + dirNext).normalized;
                float extend = v.riverHalfWidth * (1f + v.riverWidthVariation * 1.3f) * 1.2f + 1f;

                var mat = AssetDatabase.LoadAssetAtPath<Material>($"{waterFolder}/Stream_{k}.mat");
                if (!mat) { mat = new Material(source); AssetDatabase.CreateAsset(mat, $"{waterFolder}/Stream_{k}.mat"); }
                else mat.CopyPropertiesFromMaterial(source);
                mat.SetVector("_BankCenter", new Vector4(mid.x, mid.y, 0, 0));
                mat.SetVector("_FlowDir", new Vector4(dir.x, dir.y, 0, 0));
                mat.SetFloat("_StreamHalfWidth", v.riverHalfWidth);
                mat.SetFloat("_WidthVar", v.riverWidthVariation);
                mat.SetFloat("_WidthPeriod", v.riverWidthPeriod);
                mat.SetVector("_CalmRect", new Vector4(c.minX, c.minZ, c.maxX, c.maxZ));
                mat.SetVector("_ClipStart", new Vector4(a.x, a.y, nA.x, nA.y));
                mat.SetVector("_ClipEnd", new Vector4(b.x, b.y, nB.x, nB.y));
                EditorUtility.SetDirty(mat);

                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(seg.GetComponent<Collider>());
                seg.name = $"물길 {k}";
                seg.transform.SetParent(root, false);
                seg.transform.SetPositionAndRotation(new Vector3(mid.x, y, mid.y), Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y)));
                float maxHalf = v.riverHalfWidth * (1f + v.riverWidthVariation * 1.3f);
                seg.transform.localScale = new Vector3(maxHalf * 2f + 1f, sy, Vector2.Distance(a, b) + extend * 2f);
                var mr = seg.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = stream.receiveShadows;
            }

            // rocks continuing the village banks a little way past the edge
            var rocks = new[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ART/Mart Obj/Outdoor/Stone1.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ART/Mart Obj/Outdoor/Stone2.prefab"),
            };
            if (!rocks[0] || !rocks[1]) return;
            var rng = new System.Random(v.seed + 3);
            float R() => (float)rng.NextDouble();
            Vector2 spring = c.river[0], flow = (c.river[1] - c.river[0]).normalized;
            for (int i = 0; i < 9; i++)
            {
                float ang = (R() - 0.5f) * Mathf.PI * 1.3f;
                Vector2 off = Rotate(-flow, ang) * Mathf.Lerp(0.5f, 3.2f, R());
                Vector2 q = spring + off;
                var rock = (GameObject)PrefabUtility.InstantiatePrefab(rocks[rng.Next(2)], stones);
                float sc = Mathf.Lerp(2.2f, 4.2f, R());
                rock.transform.SetPositionAndRotation(new Vector3(q.x, c.HeightAt(q.x, q.y) - 0.2f * sc, q.y), Quaternion.Euler(0f, R() * 360f, 0f));
                rock.transform.localScale = new Vector3(sc, sc * Mathf.Lerp(0.7f, 1.2f, R()), sc);
            }
            // Like the village stream: rock clusters on the water line, small stones peeking out of the
            // water, grass tufts and flowers on the bank top. Rocks run the whole length; the small dressing
            // stops where the fog would hide it anyway.
            Transform inWater = Fresh(v.transform, "생성됨 · 물속 돌");
            Transform plants = Fresh(v.transform, "생성됨 · 강가 풀꽃");
            var grass = v.groundBaker.animeGrassPrefab;
            var flowers = new[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ART/Riverside/RiverFlower_White.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ART/Riverside/RiverFlower_Pink.prefab"),
            };
            float waterY = stream.transform.position.y;
            GameObject Rock(Transform parent) => (GameObject)PrefabUtility.InstantiatePrefab(rocks[rng.Next(2)], parent);
            float total = c.riverRun[n - 1];
            for (float s = 0f; s < total; s += Mathf.Lerp(0.8f, 1.8f, R()))
            {
                Vector2 p = PointAlong(c, s, out Vector2 dir);
                float d = c.RectDistance(p.x, p.y, out _);
                if (d < 1f || s < 4f) continue;
                Vector2 across = new Vector2(-dir.y, dir.x);
                float rw = c.HalfWidth(p.x, p.y), stony = c.Stony(p.x, p.y), sand = c.SandWidth(p.x, p.y);
                bool near = d < v.bankDecorLength;

                // rock clusters sitting on the water line, much denser on stony stretches; near the village
                // each rock gets a skirt of grass with flowers tucked into it, like the village banks
                for (int sideI = 0; sideI < 2; sideI++)
                {
                    float side = sideI == 0 ? -1f : 1f;
                    if (R() > Mathf.Lerp(0.12f, 0.75f, stony)) continue;
                    int count = 1 + (int)(R() * Mathf.Lerp(1.5f, 4.5f, stony));
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 q = p + dir * (R() - 0.5f) * 1.6f + across * side * (rw - 0.3f + R() * 0.9f);
                        var rock = Rock(stones);
                        float sc = Mathf.Lerp(0.5f, 1.0f, R()) * Mathf.Lerp(1.1f, 1.9f, R() * (0.4f + stony * 0.6f));
                        rock.transform.SetPositionAndRotation(new Vector3(q.x, Mathf.Max(c.HeightAt(q.x, q.y), waterY - 0.1f) + 0.12f * sc, q.y), Quaternion.Euler(0f, R() * 360f, 0f));
                        rock.transform.localScale = new Vector3(sc, sc * Mathf.Lerp(0.75f, 1.1f, R()), sc);
                        if (near) DressRock(q, sc, side, across, dir, rw);
                    }
                }

                // small stones in the current, more where the stream is narrow and fast
                float narrow = 1f - SS(v.riverHalfWidth * 0.8f, v.riverHalfWidth * 1.4f, rw);
                if (R() < 0.25f + narrow * 0.45f + stony * 0.2f)
                {
                    int count = 1 + (int)(R() * 3f);
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 q = p + dir * (R() - 0.5f) * 1.2f + across * (R() * 2f - 1f) * (rw - 0.5f);
                        var rock = Rock(inWater);
                        float sc = Mathf.Lerp(0.2f, 0.7f, R() * R());
                        rock.transform.SetPositionAndRotation(new Vector3(q.x, waterY - 0.14f, q.y), Quaternion.Euler(0f, R() * 360f, 0f));
                        rock.transform.localScale = new Vector3(sc, sc * Mathf.Lerp(0.7f, 1.1f, R()), sc);
                    }
                }

                if (!near) continue;
                // the bank itself: where it's grassy the tufts grow right down to the water; on beaches they
                // start behind the sand. Flowers come in mixed white/pink patches inside the grass.
                for (int sideI = 0; sideI < 2; sideI++)
                {
                    float side = sideI == 0 ? -1f : 1f;
                    float edge = rw - 0.15f + sand * 0.75f;
                    int tufts = 1 + (int)(R() * Mathf.Lerp(3.5f, 1.5f, sand / 2f));
                    for (int k = 0; k < tufts; k++)
                        Tuft(p + dir * (R() - 0.5f) * 1.6f + across * side * (edge + R() * R() * 1.6f));
                    if (Fbm(p.x * 0.13f + side * 9f, p.y * 0.13f + 4f) > 0.42f && R() < 0.8f - stony * 0.25f)
                        FlowerPatch(p + across * side * (edge + 0.2f + R() * 0.8f), dir, 3 + rng.Next(6));
                }
            }

            void Tuft(Vector2 q)
            {
                GameObject g;
                if (grass && R() < 0.6f)
                {
                    g = (GameObject)PrefabUtility.InstantiatePrefab(grass, plants);
                    foreach (var mr in g.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (v.groundBaker.animeGrassMaterial) mr.sharedMaterial = v.groundBaker.animeGrassMaterial;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    float sc = Mathf.Lerp(0.6f, 0.95f, R());
                    g.transform.localScale = new Vector3(sc, sc * Mathf.Lerp(0.9f, 1.25f, R()), sc);
                }
                else if (v.groundBaker.tuftMesh)
                {
                    // the cross-shaped tufts the village banks mix in, in both of its greens
                    g = new GameObject("GrassTuft");
                    g.transform.SetParent(plants, false);
                    g.AddComponent<MeshFilter>().sharedMesh = v.groundBaker.tuftMesh;
                    var mr = g.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = R() < 0.55f ? v.groundBaker.tuftMaterialA : v.groundBaker.tuftMaterialB;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    float sc = Mathf.Lerp(0.8f, 1.3f, R());
                    g.transform.localScale = new Vector3(sc, sc * Mathf.Lerp(1.0f, 1.35f, R()), sc);
                }
                else return;
                g.transform.SetPositionAndRotation(new Vector3(q.x, c.HeightAt(q.x, q.y) - 0.03f, q.y), Quaternion.Euler(0f, R() * 360f, 0f));
            }

            void FlowerPatch(Vector2 centre, Vector2 dir, int count)
            {
                if (!flowers[0] || !flowers[1]) return;
                float pinkShare = R() * 0.8f;   // some patches mostly white, some mixed
                for (int k = 0; k < count; k++)
                {
                    Vector2 q = centre + Rotate(dir, R() * Mathf.PI * 2f) * Mathf.Lerp(0.1f, 0.9f, R());
                    var f = (GameObject)PrefabUtility.InstantiatePrefab(flowers[R() < pinkShare ? 1 : 0], plants);
                    f.transform.SetPositionAndRotation(new Vector3(q.x, c.HeightAt(q.x, q.y) - 0.01f, q.y), Quaternion.Euler(0f, R() * 360f, 0f));
                    f.transform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.15f, R());   // tall enough to show above the tufts
                }
            }

            // grass hugging the land side of a rock, with flowers poking out of it now and then
            void DressRock(Vector2 at, float sc, float side, Vector2 across, Vector2 dir, float rw)
            {
                int tufts = 2 + (int)(R() * 3f);
                for (int k = 0; k < tufts; k++)
                {
                    float ang = (R() - 0.5f) * Mathf.PI * 1.4f;
                    Vector2 outDir = Rotate(across * side, ang);
                    Tuft(at + outDir * (0.45f * sc + R() * 0.6f));
                }
                if (R() < 0.75f)
                    FlowerPatch(at + across * side * (0.55f * sc + 0.35f) + dir * (R() - 0.5f) * sc, dir, 3 + rng.Next(5));
            }
        }

        private static Vector2 Rotate(Vector2 v, float a) =>
            new Vector2(v.x * Mathf.Cos(a) - v.y * Mathf.Sin(a), v.x * Mathf.Sin(a) + v.y * Mathf.Cos(a));

        private static Vector2 PointAlong(Ctx c, float s, out Vector2 dir)
        {
            for (int i = 0; i < c.river.Count - 1; i++)
            {
                float len = c.riverRun[i + 1] - c.riverRun[i];
                if (s <= c.riverRun[i + 1] || i == c.river.Count - 2)
                {
                    dir = (c.river[i + 1] - c.river[i]).normalized;
                    return Vector2.Lerp(c.river[i], c.river[i + 1], Mathf.Clamp01((s - c.riverRun[i]) / Mathf.Max(len, 1e-4f)));
                }
            }
            dir = Vector2.down;
            return c.river[0];
        }

        // ---------- sky ----------

        public static void ApplySky()
        {
            const string matPath = "Assets/ART/Sky/AnimeSky.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat)
            {
                mat = new Material(Shader.Find("BreadPrototype/AnimeSky"));
                // keep the sun of the old procedural sky
                if (RenderSettings.skybox && RenderSettings.skybox.HasProperty("_SunSize"))
                    mat.SetFloat("_SunSize", RenderSettings.skybox.GetFloat("_SunSize"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            RenderSettings.skybox = mat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0035f;
            RenderSettings.fogColor = mat.GetColor("_HorizonColor");
            DynamicGI.UpdateEnvironment();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        // ---------- helpers ----------

        private static Transform Fresh(Transform parent, string name)
        {
            Transform old = parent.Find(name);
            if (old) Undo.DestroyObjectImmediate(old.gameObject);
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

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
