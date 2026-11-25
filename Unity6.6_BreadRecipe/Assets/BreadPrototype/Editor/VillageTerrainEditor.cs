using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BreadPrototype
{
    [CustomEditor(typeof(VillageTerrain))]
    public class VillageTerrainEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox(
                "언덕 바꾸는 법\n" +
                "1. 언덕: 위치·Y회전·X/Z 크기(폭·깊이 m), 높이·평평한 꼭대기 비율을 조절\n" +
                "2. 새로 만들기는 아래 버튼 또는 기존 것 Ctrl+D\n" +
                "3. '지형 굽기'를 누르면 바닥이 다시 만들어지고, 그 위의 건물·소품·풀·상호작용 지점이 새 높이로 옮겨져요\n" +
                "건물은 언덕의 평평한 꼭대기(안쪽 원) 안에 두세요. 경사에 걸치면 한쪽이 떠요.", MessageType.Info);
            var terrain = (VillageTerrain)target;
            if (GUILayout.Button("언덕 추가", GUILayout.Height(28))) AddHill(terrain);
            if (GUILayout.Button("지형 굽기", GUILayout.Height(32))) Bake(terrain);
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }

        private static void AddHill(VillageTerrain terrain)
        {
            var go = new GameObject("언덕");
            Undo.RegisterCreatedObjectUndo(go, "Add hill");
            go.transform.SetParent(terrain.transform, false);
            Vector3 p = SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView.pivot : terrain.transform.position;
            go.transform.position = new Vector3(p.x, 0f, p.z);
            go.transform.localScale = new Vector3(8f, 1f, 8f);
            go.AddComponent<GroundHill>();
            Selection.activeGameObject = go;
        }

        // ---------- bake ----------

        public static void Bake(VillageTerrain terrain)
        {
            MeshRenderer ground = terrain.ground;
            if (!ground) { Debug.LogError("[VillageTerrain] ground가 비어 있어요."); return; }
            Transform village = ground.transform.parent;
            var hills = terrain.GetComponentsInChildren<GroundHill>();

            // where everything stands now, measured on the current ground before it changes
            var targets = new List<Transform>();
            if (terrain.seatObjects)
                foreach (Transform child in village) Collect(child, terrain, ground, targets);
            var collider = ground.GetComponent<MeshCollider>();
            float flatTop = FlatTop(ground);
            var before = new float[targets.Count];
            for (int i = 0; i < targets.Count; i++)
                before[i] = Top(collider, targets[i].position, flatTop);

            Mesh mesh = BuildMesh(terrain, ground, hills, flatTop);
            var filter = ground.GetComponent<MeshFilter>();
            Undo.RecordObject(filter, "Bake village terrain");
            filter.sharedMesh = mesh;
            if (!collider) collider = Undo.AddComponent<MeshCollider>(ground.gameObject);
            Undo.RecordObject(collider, "Bake village terrain");
            collider.sharedMesh = null;
            collider.sharedMesh = mesh;
            if (!ground.GetComponent<WalkSurface>()) Undo.AddComponent<WalkSurface>(ground.gameObject);

            int moved = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                Vector3 p = targets[i].position;
                float rise = flatTop + terrain.HeightAt(hills, p.x, p.z) - before[i];
                if (Mathf.Abs(rise) < 0.002f) continue;
                Undo.RecordObject(targets[i], "Seat on terrain");
                targets[i].position = p + Vector3.up * rise;
                moved++;
            }
            Physics.SyncTransforms();
            Debug.Log($"[VillageTerrain] 언덕 {hills.Length}개로 지형을 구웠어요. 오브젝트 {moved}개를 새 높이로 옮겼어요.");
        }

        // The meadow top before any hill: the scaled cube's top face.
        private static float FlatTop(MeshRenderer ground)
        {
            Transform t = ground.transform;
            return t.position.y + Mathf.Abs(t.lossyScale.y) * 0.5f;
        }

        public static float Top(MeshCollider collider, Vector3 p, float fallback)
        {
            if (collider && collider.sharedMesh &&
                collider.Raycast(new Ray(new Vector3(p.x, 200f, p.z), Vector3.down), out RaycastHit hit, 400f))
                return hit.point.y;
            return fallback;
        }

        // Things standing on the meadow move with it as one piece: buildings, props with a mesh or
        // collider, spots, and anything small. Plain groups spread over the map are opened up instead.
        private static void Collect(Transform t, VillageTerrain terrain, MeshRenderer ground, List<Transform> targets)
        {
            if (t == ground.transform || t == terrain.transform || t.GetComponent<VillageGroundBaker>() || t.GetComponent<VillageVista>()) return;
            bool whole = t.childCount == 0 || t.GetComponent<Renderer>() || t.GetComponent<Collider>() ||
                         t.GetComponent<StoreDoor>() || t.GetComponent<VillageSpot>() || Spread(t) < 4f;
            if (whole) { targets.Add(t); return; }
            foreach (Transform child in t) Collect(child, terrain, ground, targets);
        }

        private static float Spread(Transform t)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return any ? Mathf.Max(b.size.x, b.size.z) : float.MaxValue;
        }

        // A grid over the meadow's top face with the cube's UV layout (so the baked colour map still
        // fits), plus skirts down to the old bottom so the edges look like before.
        private static Mesh BuildMesh(VillageTerrain terrain, MeshRenderer ground, GroundHill[] hills, float flatTop)
        {
            Transform t = ground.transform;
            Vector3 c = t.position, s = t.lossyScale;
            int nx = Mathf.Max(2, Mathf.CeilToInt(s.x / terrain.cellSize) + 1);
            int nz = Mathf.Max(2, Mathf.CeilToInt(s.z / terrain.cellSize) + 1);
            var verts = new List<Vector3>(nx * nz + (nx + nz) * 8);
            var uvs = new List<Vector2>(verts.Capacity);
            var tris = new List<int>((nx - 1) * (nz - 1) * 6 + (nx + nz) * 12);

            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                float lx = -0.5f + (float)i / (nx - 1), lz = -0.5f + (float)j / (nz - 1);
                float h = terrain.HeightAt(hills, c.x + lx * s.x, c.z + lz * s.z);
                verts.Add(new Vector3(lx, 0.5f + h / s.y, lz));
                uvs.Add(new Vector2(0.5f - lx, 0.5f - lz));
            }
            for (int j = 0; j < nz - 1; j++)
            for (int i = 0; i < nx - 1; i++)
            {
                int a = j * nx + i, b = a + nx;
                tris.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
            }

            // skirts: walk the rim counter-clockwise seen from above, each side facing outwards
            var rim = new List<int>();
            for (int i = 0; i < nx; i++) rim.Add(i);
            for (int j = 1; j < nz; j++) rim.Add(j * nx + nx - 1);
            for (int i = nx - 2; i >= 0; i--) rim.Add((nz - 1) * nx + i);
            for (int j = nz - 2; j >= 1; j--) rim.Add(j * nx);
            rim.Add(0);
            for (int k = 0; k < rim.Count - 1; k++)
            {
                Vector3 top0 = verts[rim[k]], top1 = verts[rim[k + 1]];
                int v = verts.Count;
                verts.Add(top0); verts.Add(top1);
                verts.Add(new Vector3(top1.x, -0.5f, top1.z)); verts.Add(new Vector3(top0.x, -0.5f, top0.z));
                uvs.Add(uvs[rim[k]]); uvs.Add(uvs[rim[k + 1]]); uvs.Add(uvs[rim[k + 1]]); uvs.Add(uvs[rim[k]]);
                tris.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            }

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(terrain.meshPath);
            bool create = mesh == null;
            if (create) mesh = new Mesh { name = "VillageTerrain" };
            mesh.Clear();
            mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh, terrain.meshPath);
            else EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssets();
            return mesh;
        }
    }
}
