using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BreadPrototype
{
    // Menu BreadPrototype/문 너머 이미지 굽기: for every shop, photographs its inside (from just inside its door)
    // and the village (from just outside its door), saves the shots in Assets/BreadPrototype/DoorViews, and puts
    // each one on a DoorView quad standing behind the matching door leaf:
    //   바깥 문 뒤 "문 너머 · 매장 안"  — seen while the village door swings open,
    //   안쪽 문 뒤 "문 너머 · 마을"     — seen while the shop's inside door swings open.
    // It also gives every inside door a StoreDoor that swings into the room. Rerun it after rearranging a shop;
    // quads keep any position, rotation or scale you gave them.
    public static class DoorViewBaker
    {
        private const string Folder = "Assets/BreadPrototype/DoorViews";
        private const string InsideName = "문 너머 · 매장 안", OutsideName = "문 너머 · 마을";
        private const int ShotWidth = 640;

        private struct Leaf
        {
            public Transform transform;
            public Vector3 center, normal; // normal: flat, either side
            public float width, height, thickness, floor;
            public Renderer[] silhouette; // what fills the doorway when shut: its outline crops the picture
        }

        [MenuItem("BreadPrototype/문 너머 이미지 굽기")]
        public static void Bake()
        {
            var adventure = Object.FindAnyObjectByType<BreadAdventure>();
            if (adventure == null) { Debug.LogError("BreadAdventure가 씬에 없어요."); return; }
            Directory.CreateDirectory(Folder);
            var layouts = new SerializedObject(adventure).FindProperty("layouts");
            Transform villageRoot = Root(layouts, 0);

            var light = new LightingState();
            var activated = new List<GameObject>();
            // The player waits in the scene at a shop's door; keep them out of the pictures.
            var hero = new SerializedObject(adventure).FindProperty("hero").objectReferenceValue as Transform;
            bool heroShown = hero != null && hero.gameObject.activeSelf;
            if (heroShown) hero.gameObject.SetActive(false);
            try
            {
                foreach (var (shop, point) in Anchors(layouts, 0, "FrontDoor"))
                {
                    if (shop + 1 >= layouts.arraySize) continue;
                    Transform roomRoot = Root(layouts, shop + 1);
                    StoreDoor outsideDoor = point.parent != null ? point.parent.GetComponentInChildren<StoreDoor>() : null;
                    if (roomRoot == null || outsideDoor == null) continue;
                    if (!roomRoot.gameObject.activeSelf) { roomRoot.gameObject.SetActive(true); activated.Add(roomRoot.gameObject); }

                    List<Leaf> outsideLeaves = Leaves(outsideDoor.transform);
                    List<Leaf> insideLeaves = Leaves(roomRoot);
                    if (outsideLeaves.Count == 0 || insideLeaves.Count == 0) continue;
                    Leaf front = Nearest(outsideLeaves, point.position);
                    Vector3 exit = Anchor(layouts, shop + 1, "Exit")?.position ?? Center(roomRoot);
                    Leaf back = Nearest(insideLeaves, exit);
                    // The game's own idea of out (BreadAdventure.FrontDoorOutward): against the anchor's forward.
                    Vector3 outward = Away(front.normal, front.center, front.center + Vector3.ProjectOnPlane(point.forward, Vector3.up));
                    // The way-out point stands just inside the door, so it marks the room side (a room's renderers
                    // can reach far past the walls).
                    Vector3 inward = -Away(back.normal, back.center, exit);
                    string name = roomRoot.name.Contains("·") ? roomRoot.name.Split('·')[1].Trim() : roomRoot.name;

                    light.Interior();
                    Texture2D inside = Shoot(back.center + inward * .25f, back.floor, inward, back.width / back.height, $"{name}_매장안");
                    light.Village();
                    Texture2D outside = Shoot(front.center + outward * .35f, front.floor, outward, front.width / front.height, $"{name}_마을");

                    foreach (Leaf leaf in outsideLeaves)
                        Place(outsideDoor.transform, InsideName, leaf, -Away(leaf.normal, leaf.center, Center(outsideDoor.transform)), inside, $"{name}_매장안");
                    Place(back.transform.parent, OutsideName, back, -inward, outside, $"{name}_마을");
                    if (!back.transform.parent.TryGetComponent(out StoreDoor insideDoor))
                        insideDoor = Undo.AddComponent<StoreDoor>(back.transform.parent.gameObject);
                    var door = new SerializedObject(insideDoor);
                    door.FindProperty("swingToward").vector3Value = inward;
                    door.ApplyModifiedProperties();
                    Debug.Log($"[문 너머] {name}: 매장 안 · 마을 이미지를 구웠어요.");
                }

                // Sneak-in entrances (그믐화덕 bookshelf, 비밀정원 tower window): the spot in the village and, under the
                // shop's room, the inside spot with the same index.
                foreach (VillageSpot outsideSpot in Object.FindObjectsByType<VillageSpot>(FindObjectsInactive.Include))
                {
                    if (outsideSpot.kind != VillageSpotKind.SecretEntrance || villageRoot == null || !outsideSpot.transform.IsChildOf(villageRoot)) continue;
                    VillageSpot insideSpot = null;
                    Transform roomRoot = null;
                    for (int k = 1; k < layouts.arraySize; k++)
                        if (Root(layouts, k) is Transform r)
                            foreach (VillageSpot spot in r.GetComponentsInChildren<VillageSpot>(true))
                                if (spot.kind == VillageSpotKind.SecretEntrance && spot.index == outsideSpot.index) { insideSpot = spot; roomRoot = r; }
                    if (insideSpot == null || Opening(outsideSpot) is not Leaf front || Opening(insideSpot) is not Leaf back) continue;
                    if (!roomRoot.gameObject.activeSelf) { roomRoot.gameObject.SetActive(true); activated.Add(roomRoot.gameObject); }
                    // Each spot stands on its own side of the entrance: the village side, and the room side.
                    Vector3 outward = Toward(front.normal, front.center, outsideSpot.transform.position);
                    Vector3 roomward = Toward(back.normal, back.center, insideSpot.transform.position);
                    string name = (roomRoot.name.Contains("·") ? roomRoot.name.Split('·')[1].Trim() : roomRoot.name) + "_몰래";

                    light.Interior();
                    Texture2D inside = Shoot(back.center + roomward * .3f, Eye(back) - 1.45f, roomward, back.width / back.height, $"{name}_매장안");
                    light.Village();
                    Texture2D outside = Shoot(front.center + outward * .4f, Eye(front) - 1.45f, outward, front.width / front.height, $"{name}_마을");
                    Place(outsideSpot.transform, InsideName, front, -outward, inside, $"{name}_매장안");
                    Place(insideSpot.transform, OutsideName, back, -roomward, outside, $"{name}_마을");
                    Debug.Log($"[문 너머] {name}: 매장 안 · 마을 이미지를 구웠어요.");
                }
            }
            finally
            {
                light.Restore();
                if (heroShown) hero.gameObject.SetActive(true);
                foreach (GameObject go in activated) go.SetActive(false);
            }
            EditorSceneManager.MarkSceneDirty(adventure.gameObject.scene);
        }

        // ---------- editing in the scene ----------

        private const string ShowMenu = "BreadPrototype/문 너머 이미지 · 씬에서 보기";
        private static bool ShowInScene => EditorPrefs.GetBool(ShowMenu, false);

        // Shows every doorway picture in the Scene view (they cover the closed doors while on); play ignores this.
        [MenuItem(ShowMenu)]
        private static void ToggleShow()
        {
            bool show = !ShowInScene;
            EditorPrefs.SetBool(ShowMenu, show);
            foreach (DoorView view in Object.FindObjectsByType<DoorView>(FindObjectsInactive.Include))
            {
                var renderer = view.GetComponent<Renderer>();
                Undo.RecordObject(renderer, ShowMenu);
                renderer.enabled = show;
            }
        }

        [MenuItem(ShowMenu, true)]
        private static bool ToggleShowCheck()
        {
            Menu.SetChecked(ShowMenu, ShowInScene);
            return true;
        }

        // ---------- scene lookups ----------

        private static Transform Root(SerializedProperty layouts, int index) =>
            layouts.GetArrayElementAtIndex(index).FindPropertyRelative("root").objectReferenceValue as Transform;

        private static IEnumerable<(int argument, Transform point)> Anchors(SerializedProperty layouts, int index, string kind)
        {
            SerializedProperty anchors = layouts.GetArrayElementAtIndex(index).FindPropertyRelative("anchors");
            for (int a = 0; a < anchors.arraySize; a++)
            {
                SerializedProperty anchor = anchors.GetArrayElementAtIndex(a);
                SerializedProperty interaction = anchor.FindPropertyRelative("interaction");
                if (interaction.enumNames[interaction.enumValueIndex] != kind) continue;
                if (anchor.FindPropertyRelative("point").objectReferenceValue is Transform point)
                    yield return (anchor.FindPropertyRelative("argument").intValue, point);
            }
        }

        private static Transform Anchor(SerializedProperty layouts, int index, string kind)
        {
            foreach (var (_, point) in Anchors(layouts, index, kind)) return point;
            return null;
        }

        // Door leaves follow StoreDoor's rule: a mesh whose name has "Door" but not "Frame".
        private static List<Leaf> Leaves(Transform root)
        {
            var found = new List<Leaf>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.Contains("Door") || t.name.Contains("Frame")) continue;
                if (!t.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null || !t.TryGetComponent(out Renderer renderer)) continue;
                Vector3 size = filter.sharedMesh.bounds.size;
                int up = 0;
                for (int i = 1; i < 3; i++)
                    if (Mathf.Abs(Vector3.Dot(Axis(t, i), Vector3.up)) > Mathf.Abs(Vector3.Dot(Axis(t, up), Vector3.up))) up = i;
                int a = (up + 1) % 3, b = (up + 2) % 3;
                float la = Length(t, size, a), lb = Length(t, size, b);
                int thin = la < lb ? a : b;
                Bounds bounds = renderer.bounds;
                found.Add(new Leaf
                {
                    transform = t,
                    center = bounds.center,
                    normal = Vector3.ProjectOnPlane(Axis(t, thin), Vector3.up).normalized,
                    width = Mathf.Max(la, lb),
                    thickness = Mathf.Min(la, lb),
                    height = bounds.size.y,
                    floor = bounds.min.y,
                    silhouette = new[] { renderer },
                });
            }
            return found;
        }

        // The part of a sneak-in entrance that moves (bookshelf panels, window leaves) as one opening.
        private static Leaf? Opening(VillageSpot spot)
        {
            var parts = new List<Transform>();
            if (spot.movingPart != null) parts.Add(spot.movingPart);
            if (spot.swingLeaves != null) foreach (Transform leaf in spot.swingLeaves) if (leaf != null) parts.Add(leaf);
            Bounds? all = null;
            var renderers = new List<Renderer>();
            foreach (Transform part in parts)
                foreach (Renderer r in part.GetComponentsInChildren<Renderer>())
                {
                    renderers.Add(r);
                    if (all is Bounds b) { b.Encapsulate(r.bounds); all = b; } else all = r.bounds;
                }
            if (all is not Bounds open) return null;
            bool thinX = open.size.x < open.size.z;
            return new Leaf
            {
                transform = parts[0],
                center = open.center,
                normal = thinX ? Vector3.right : Vector3.forward,
                width = thinX ? open.size.z : open.size.x,
                thickness = thinX ? open.size.x : open.size.z,
                height = open.size.y,
                floor = open.min.y,
                silhouette = renderers.ToArray(),
            };
        }

        // Eye height for a shot through an opening: standing height, or the middle of a window up high.
        private static float Eye(Leaf opening) => Mathf.Min(opening.floor + 1.45f, opening.center.y + .2f);

        private static Vector3 Toward(Vector3 normal, Vector3 from, Vector3 to) =>
            Vector3.Dot(normal, Vector3.ProjectOnPlane(to - from, Vector3.up)) >= 0 ? normal : -normal;

        private static Vector3 Axis(Transform t, int i) => t.TransformDirection(i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward).normalized;
        private static float Length(Transform t, Vector3 size, int i) => size[i] * Mathf.Abs(t.lossyScale[i]);

        private static Leaf Nearest(List<Leaf> leaves, Vector3 point)
        {
            Leaf best = leaves[0];
            foreach (Leaf leaf in leaves)
                if ((leaf.center - point).sqrMagnitude < (best.center - point).sqrMagnitude) best = leaf;
            return best;
        }

        private static Vector3 Center(Transform root)
        {
            Bounds? all = null;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                if (r.GetComponent<DoorView>() != null) continue;
                if (all is Bounds b) { b.Encapsulate(r.bounds); all = b; } else all = r.bounds;
            }
            return all?.center ?? root.position;
        }

        // The leaf's normal turned to point away from a center.
        private static Vector3 Away(Vector3 normal, Vector3 from, Vector3 center) =>
            Vector3.Dot(normal, Vector3.ProjectOnPlane(from - center, Vector3.up)) >= 0 ? normal : -normal;

        // ---------- pictures ----------

        private static Texture2D Shoot(Vector3 at, float floor, Vector3 look, float aspect, string file)
        {
            int height = Mathf.RoundToInt(ShotWidth / Mathf.Clamp(aspect, .3f, 1.5f));
            var go = new GameObject("문 너머 촬영") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var cam = go.AddComponent<Camera>();
                go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
                cam.fieldOfView = 62;
                cam.nearClipPlane = .05f;
                cam.farClipPlane = 400;
                go.transform.SetPositionAndRotation(new Vector3(at.x, floor + 1.45f, at.z), Quaternion.LookRotation(look) * Quaternion.Euler(6, 0, 0));
                var rt = RenderTexture.GetTemporary(ShotWidth, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var shot = new Texture2D(ShotWidth, height, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(0, 0, ShotWidth, height), 0, 0);
                shot.Apply();
                RenderTexture.active = null;
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                string path = $"{Folder}/{file}.png";
                File.WriteAllBytes(path, shot.EncodeToPNG());
                Object.DestroyImmediate(shot);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            finally { Object.DestroyImmediate(go); }
        }

        // A quad in the doorway, turned toward whoever looks through it (from the village for a village door,
        // from the room for an inside door).
        // An existing quad keeps its placement and only gets the new picture.
        private static void Place(Transform parent, string name, Leaf leaf, Vector3 farSide, Texture2D picture, string file)
        {
            string matPath = $"{Folder}/{file}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", picture);
            // The picture is cut to the door's outline (transparent outside it), so an arched doorway shows no corners.
            mat.SetFloat("_AlphaClip", 1);
            mat.SetFloat("_Cutoff", .5f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(mat);

            Transform quad = null;
            foreach (Transform child in parent)
                if (child.name == name && (child.position - leaf.center).sqrMagnitude < 4) quad = child;
            if (quad == null)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                Undo.RegisterCreatedObjectUndo(go, name);
                go.name = name;
                quad = go.transform;
                quad.SetParent(parent, true);
                // On the viewer's side of the closed leaf, so no wall behind the door can cover it; DoorView hides it
                // until the leaf swings open.
                quad.SetPositionAndRotation(leaf.center - farSide * (leaf.thickness / 2 + .012f), Quaternion.LookRotation(farSide));
                Vector3 parentScale = parent.lossyScale;
                quad.localScale = new Vector3(leaf.width * 1.04f / parentScale.x, leaf.height * 1.02f / parentScale.y, 1 / parentScale.z);
                go.AddComponent<DoorView>();
            }
            var view = new SerializedObject(quad.GetComponent<DoorView>() ?? quad.gameObject.AddComponent<DoorView>());
            view.FindProperty("leaf").objectReferenceValue = leaf.transform;
            if (!view.FindProperty("keepPicture").boolValue)
                view.FindProperty("picture").objectReferenceValue = Crop($"{Folder}/{file}.png", quad, leaf.silhouette, $"{Folder}/{file}_{leaf.transform.name}.png") ?? picture;
            view.ApplyModifiedProperties();
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // Hidden while the door is shut (DoorView turns it on as the leaf opens);
            // BreadPrototype/문 너머 이미지 · 씬에서 보기 shows them for editing.
            renderer.enabled = ShowInScene;
        }

        // ---------- cutting a picture to the door's outline ----------

        private const int MaskLayer = 31;

        // Photographs the shut door from straight in front, framed exactly like the quad, as a white silhouette;
        // the picture keeps its pixels inside the silhouette and turns transparent outside.
        private static Texture2D Crop(string photoPath, Transform quad, Renderer[] silhouette, string outPath)
        {
            if (silhouette == null || silhouette.Length == 0 || !File.Exists(photoPath)) return null;
            var photo = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            photo.LoadImage(File.ReadAllBytes(photoPath));
            int w = photo.width, h = photo.height;

            var white = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            white.SetColor("_BaseColor", Color.white);
            var layers = new int[silhouette.Length];
            var materials = new Material[silhouette.Length][];
            var go = new GameObject("문 모양 촬영") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            try
            {
                for (int i = 0; i < silhouette.Length; i++)
                {
                    layers[i] = silhouette[i].gameObject.layer;
                    materials[i] = silhouette[i].sharedMaterials;
                    silhouette[i].gameObject.layer = MaskLayer;
                    var flat = new Material[materials[i].Length];
                    for (int m = 0; m < flat.Length; m++) flat[m] = white;
                    silhouette[i].sharedMaterials = flat;
                }
                var cam = go.AddComponent<Camera>();
                go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
                Vector3 size = quad.lossyScale;
                cam.orthographic = true;
                cam.orthographicSize = Mathf.Abs(size.y) / 2;
                cam.aspect = Mathf.Abs(size.x / size.y);
                cam.cullingMask = 1 << MaskLayer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.nearClipPlane = .01f;
                cam.farClipPlane = 6;
                go.transform.SetPositionAndRotation(quad.position - quad.forward * 3, quad.rotation);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var mask = new Texture2D(w, h, TextureFormat.RGBA32, false);
                mask.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = null;
                cam.targetTexture = null;

                Color32[] pixels = photo.GetPixels32(), cut = mask.GetPixels32();
                for (int i = 0; i < pixels.Length; i++) pixels[i].a = cut[i].r > 128 ? (byte)255 : (byte)0;
                photo.SetPixels32(pixels);
                File.WriteAllBytes(outPath, photo.EncodeToPNG());
                Object.DestroyImmediate(mask);
            }
            finally
            {
                for (int i = 0; i < silhouette.Length; i++)
                {
                    silhouette[i].gameObject.layer = layers[i];
                    silhouette[i].sharedMaterials = materials[i];
                }
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(white);
                Object.DestroyImmediate(photo);
            }
            AssetDatabase.ImportAsset(outPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(outPath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        // ---------- lighting while shooting ----------

        private sealed class LightingState
        {
            private readonly Color ambient = RenderSettings.ambientLight;
            private readonly bool fog = RenderSettings.fog;
            private readonly Dictionary<Volume, float> weights = new();

            public LightingState()
            {
                foreach (Volume v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include)) weights[v] = v.weight;
            }

            public void Interior() => Set("후처리 · 실내", Look("indoorDay"), false);
            public void Village() => Set("후처리 · 낮", Look("day"), fog);

            private void Set(string volume, Color look, bool useFog)
            {
                foreach (Volume v in weights.Keys) v.weight = v.name == volume ? 1 : 0;
                RenderSettings.ambientLight = look;
                RenderSettings.fog = useFog;
            }

            private Color Look(string field)
            {
                var cycle = Object.FindAnyObjectByType<DayCycle>();
                SerializedProperty p = cycle != null ? new SerializedObject(cycle).FindProperty(field + ".ambient") : null;
                return p != null ? p.colorValue : ambient;
            }

            public void Restore()
            {
                foreach (var (v, w) in weights) if (v != null) v.weight = w;
                RenderSettings.ambientLight = ambient;
                RenderSettings.fog = fog;
            }
        }
    }
}
