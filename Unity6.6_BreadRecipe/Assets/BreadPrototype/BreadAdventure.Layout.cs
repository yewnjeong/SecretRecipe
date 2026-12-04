using System;
using System.Collections.Generic;
using UnityEngine;

namespace BreadPrototype
{
    public sealed partial class BreadAdventure
    {
        private enum Interaction { FrontDoor, BackDoor, Resident, Exit, Workbench, Book, Baker, Hide, Clue, NoticeBoard, Shop }

        [Serializable]
        private sealed class Anchor
        {
            public Transform point;
            public GameObject prop;
            public Interaction interaction;
            public int argument;
            public string label;
        }

        [Serializable]
        private sealed class Layout
        {
            public Transform root, spawn, workbench, patroller;
            public Transform[] patrolRoute;
            public List<Anchor> anchors = new();
            public List<Renderer> blockers = new();
            [NonSerialized] public bool copiesFound; // the scene doesn't change during play, so copied points are looked up once
        }

        [SerializeField] private Layout[] layouts;
        [SerializeField] private bool villagePlazaLayout;
        private Layout recording;
        private Transform geometryParent;
        private bool HasLayout => layouts != null && layouts.Length == ShopNames.Length && layouts[0]?.root != null;

        private void PrepareLayouts()
        {
            if (!HasLayout) return;
            foreach (Layout layout in layouts)
            {
                layout.root.gameObject.SetActive(false);
                layout.root.position = Vector3.zero;
            }
        }

        private Vector3 Arrival(Room destination)
        {
            Transform spawn = HasLayout ? layouts[(int)destination].spawn : null;
            return spawn != null ? spawn.position : new Vector3(0, 0, -4.4f);
        }

        private Vector3 DoorLocation(int shop, Interaction kind, Vector3 fallback)
        {
            Transform point = DoorAnchor(shop, kind);
            return point != null ? point.position : fallback;
        }

        private Transform DoorAnchor(int shop, Interaction kind)
        {
            if (!HasLayout) return null;
            foreach (Anchor anchor in layouts[(int)Room.Village].anchors)
                if (anchor.interaction == kind && anchor.argument == shop && anchor.point != null)
                    return anchor.point;
            return null;
        }

        private void BindLayout(Layout layout)
        {
            bench = layout.workbench;
            foreach (Renderer blocker in layout.blockers)
            {
                if (blocker == null || !blocker.gameObject.activeInHierarchy) continue;
                Bounds bounds = blocker.bounds;
                obstacles.Add(Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z));
            }
            // An interaction point copied in the scene (Ctrl+D) works like the one it was copied from,
            // e.g. more guest chairs in 비밀정원. Notes stay one per anchor (each has its own paper).
            // Looked up once: the village has ~13,000 transforms and this scan cost ~13ms every time the player came outside.
            if (!layout.copiesFound)
            {
                layout.copiesFound = true;
                foreach (Transform point in layout.root.GetComponentsInChildren<Transform>(true))
                {
                    if (!point.name.StartsWith("상호작용 · ", StringComparison.Ordinal) || layout.anchors.Exists(a => a.point == point)) continue;
                    Anchor copied = layout.anchors.Find(a => a.point != null && a.point.name == point.name && a.interaction != Interaction.Clue);
                    if (copied != null)
                        layout.anchors.Add(new Anchor { point = point, interaction = copied.interaction, argument = copied.argument, label = copied.label });
                }
            }
            foreach (Anchor anchor in layout.anchors)
            {
                int clue = anchor.interaction == Interaction.Clue ? 1 << anchor.argument : 0;
                if (clue != 0)
                {
                    bool available = OnMission && (progress.clues & clue) == 0;
                    if (anchor.prop != null) anchor.prop.SetActive(available);
                    if (!available) continue;
                }
                if (anchor.point == null || !anchor.point.gameObject.activeInHierarchy) continue;
                if (anchor.interaction == Interaction.Hide && !OnMission) continue;
                if (anchor.interaction == Interaction.BackDoor) continue;
                string label = anchor.interaction == Interaction.FrontDoor && anchor.argument == 0
                    ? (Finished ? HomeName + " · OPEN" : HomeName) : anchor.label;
                if (anchor.interaction == Interaction.Book) label = "연습테이블";
                // Scene hide points still carry the old "찬장에 숨기" label; the Garden's are guest chairs.
                if (anchor.interaction == Interaction.Hide) label = HideLabel;
                // The furniture an anchor sits under is the station it belongs to.
                if (anchor.interaction == Interaction.Workbench && bench == null) bench = anchor.point.parent;
                if (anchor.interaction == Interaction.Book) practiceBench = anchor.point.parent;
                // A baker's talk point sits under the baker, who may walk around the shop.
                Transform follow = anchor.interaction == Interaction.Baker ? anchor.point : null;
                spots.Add(new Spot(anchor.point.position, label, () => RunInteraction(anchor), clue, follow));
            }
            if (room == Room.Home && Finished && bench != null) MakeResultModel(7);
            guard = layout.patroller;
            if (guard != null && !sceneHomes.ContainsKey(guard)) sceneHomes[guard] = guard.position;
            if (guard == null || layout.patrolRoute == null || layout.patrolRoute.Length < 2) return;
            var waypoints = new List<Vector3>();
            foreach (Transform waypoint in layout.patrolRoute)
                if (waypoint != null) waypoints.Add(waypoint.position);
            patrol = waypoints.ToArray();
            if (patrol.Length < 2) { guard = null; return; }
            ResetGuard();
        }

        // Whoever runs the shop: the owner who guards it, or the baker whose talk point sits under them.
        private static Transform StrollerOf(Layout layout)
        {
            if (layout == null) return null;
            if (layout.patroller != null) return layout.patroller;
            foreach (Anchor anchor in layout.anchors)
                if (anchor.interaction == Interaction.Baker && anchor.point != null && anchor.point.parent != layout.root)
                    return anchor.point.parent;
            return null;
        }

        private void RunInteraction(Anchor anchor)
        {
            switch (anchor.interaction)
            {
                case Interaction.FrontDoor: EnterThroughDoor(anchor.argument); break;
                case Interaction.BackDoor: Visit(anchor.argument, true); break;
                case Interaction.Resident: TalkResident(); break;
                case Interaction.Exit: ExitThroughDoor(); break;
                case Interaction.Workbench: if (bench != null) UseBench(); break;
                case Interaction.Book: UsePracticeBench(); break;
                case Interaction.Baker: TalkBaker(); break;
                case Interaction.Hide: ToggleHide(); break;
                case Interaction.Clue: CollectClue(anchor.argument, anchor.prop); break;
                case Interaction.NoticeBoard: mode = ScreenMode.NoticeBoard; break;
                case Interaction.Shop: mode = ScreenMode.Shop; break;
            }
        }

        private Transform Marker(string label, Vector3 position, Transform parent = null)
        {
            var marker = new GameObject(label).transform;
            marker.SetParent(parent != null ? parent : geometryParent != null ? geometryParent : area);
            marker.position = position;
            return marker;
        }

        private void RecordSpot(Vector3 position, string label, Interaction interaction, int argument, Transform parent, GameObject prop)
        {
            if (recording == null) return;
            recording.anchors.Add(new Anchor
            {
                point = Marker("상호작용 · " + label, position, parent),
                prop = prop,
                interaction = interaction,
                argument = argument,
                label = label
            });
        }

#if UNITY_EDITOR
        // Marks every layout anchor in the Scene view; door arrows point into the shop.
        private void OnDrawGizmos()
        {
            if (layouts == null) return;
            foreach (Layout layout in layouts)
            {
                if (layout?.anchors == null) continue;
                Gizmos.color = new Color(1f,.93f,.45f);
                foreach (Anchor anchor in layout.anchors)
                {
                    if (anchor?.point == null || !anchor.point.gameObject.activeInHierarchy) continue;
                    Vector3 p = anchor.point.position;
                    Gizmos.DrawWireSphere(p + Vector3.up * .05f, .25f);
                    if (anchor.interaction == Interaction.FrontDoor)
                        Gizmos.DrawLine(p + Vector3.up * .1f, p + Vector3.up * .1f + anchor.point.forward * 1.2f);
                }
                if (layout.spawn != null && layout.spawn.gameObject.activeInHierarchy)
                {
                    Gizmos.color = Color.cyan;
                    Gizmos.DrawWireCube(layout.spawn.position + Vector3.up * .05f, new Vector3(.5f,.1f,.5f));
                }
                DrawRouteGizmo(RoutePoints(layout.patrolRoute), new Color(1f,.45f,.3f));
                if (layout.root != null && layout.root.Find("평소 동선") is Transform stroll)
                    DrawRouteGizmo(StrollPoints(stroll), new Color(.45f,.95f,.5f));
            }
        }

        private static void DrawRouteGizmo(Vector3[] route, Color color)
        {
            if (route == null) return;
            Gizmos.color = color;
            for (int i = 0; i < route.Length; i++)
            {
                Gizmos.DrawLine(route[i] + Vector3.up * .1f, route[(i + 1) % route.Length] + Vector3.up * .1f);
                Gizmos.DrawWireSphere(route[i] + Vector3.up * .1f, .15f);
            }
        }

        // Right-click the Bread Adventure header in the Inspector to watch the shop guards walk their patrol routes
        // (two laps, at their in-game walking speed). In edit mode everyone is put back where they stood afterwards.
        [ContextMenu("매장 순찰 미리보기")]
        private void PreviewPatrols()
        {
            if (Application.isPlaying || layouts == null) return;
            var walkers = new List<(Transform body, Vector3[] route, float speed)>();
            for (int i = 0; i < layouts.Length; i++)
            {
                Layout layout = layouts[i];
                if (layout?.root == null) continue;
                float speed = i == (int)Room.Baguette ? 2.5f : 3f;
                if (layout.patroller != null && RoutePoints(layout.patrolRoute) is Vector3[] route)
                    walkers.Add((layout.patroller, route, speed));
                foreach (RoomSpot spot in layout.root.GetComponentsInChildren<RoomSpot>(true))
                    if (spot.kind == RoomSpotKind.Patrol && RoutePoints(spot.route) is Vector3[] extra)
                        walkers.Add((spot.transform, extra, speed));
            }
            PreviewRoutes(walkers, 0);
        }

        // The everyday walk of each shop owner along the "평소 동선" points, with the pause at every point.
        [ContextMenu("매장 평소 동선 미리보기")]
        private void PreviewStrolls()
        {
            if (Application.isPlaying || layouts == null) return;
            var walkers = new List<(Transform body, Vector3[] route, float speed)>();
            foreach (Layout layout in layouts)
                if (layout?.root != null && StrollerOf(layout) is Transform owner && layout.root.Find("평소 동선") is Transform stroll
                    && StrollPoints(stroll) is Vector3[] route)
                    walkers.Add((owner, route, StrollSpeed));
            PreviewRoutes(walkers, StrollPause);
        }

        private void PreviewRoutes(List<(Transform body, Vector3[] route, float speed)> walkers, float pause)
        {
            if (walkers.Count == 0) return;
            var rest = new List<(Vector3, Quaternion)>();
            var laps = new List<float>();
            foreach (var walker in walkers)
            {
                rest.Add((walker.body.position, walker.body.rotation));
                float lap = 0;
                for (int k = 0; k < walker.route.Length; k++)
                    lap += Vector3.Distance(walker.route[k], walker.route[(k + 1) % walker.route.Length]) / walker.speed + pause;
                laps.Add(lap);
            }
            float longest = 0;
            foreach (float lap in laps) longest = Mathf.Max(longest, 2 * lap);
            double start = UnityEditor.EditorApplication.timeSinceStartup;
            void Step()
            {
                float t = (float)(UnityEditor.EditorApplication.timeSinceStartup - start);
                bool done = this == null || t >= longest;
                for (int w = 0; w < walkers.Count && !done; w++)
                {
                    var (body, route, speed) = walkers[w];
                    if (body == null) continue;
                    if (t >= 2 * laps[w]) { body.SetPositionAndRotation(rest[w].Item1, rest[w].Item2); continue; }
                    float along = t % laps[w];
                    for (int k = 0; k < route.Length; k++)
                    {
                        Vector3 a = route[k], b = route[(k + 1) % route.Length];
                        float walk = Vector3.Distance(a, b) / speed;
                        if (along > walk + pause) { along -= walk + pause; continue; }
                        body.position = Vector3.Lerp(a, b, walk > 0 ? Mathf.Clamp01(along / walk) : 1);
                        if (walk > 0) body.rotation = Quaternion.LookRotation(b - a);
                        break;
                    }
                }
                if (done)
                {
                    for (int w = 0; w < walkers.Count; w++)
                        if (walkers[w].body != null) walkers[w].body.SetPositionAndRotation(rest[w].Item1, rest[w].Item2);
                    UnityEditor.EditorApplication.update -= Step;
                }
                UnityEditor.SceneView.RepaintAll();
            }
            UnityEditor.EditorApplication.update += Step;
        }

        private static Vector3[] RoutePoints(Transform[] markers)
        {
            if (markers == null) return null;
            var points = new List<Vector3>();
            foreach (Transform marker in markers)
                if (marker != null) points.Add(marker.position);
            return points.Count >= 2 ? points.ToArray() : null;
        }

        private static Vector3[] StrollPoints(Transform path)
        {
            var points = new List<Vector3>();
            foreach (Transform point in path)
                if (point.gameObject.activeSelf) points.Add(point.position);
            return points.Count >= 2 ? points.ToArray() : null;
        }

        [ContextMenu("Create editable layout")]
        private void CreateEditableLayout()
        {
            if (HasLayout || Application.isPlaying) return;
            string scenePath = gameObject.scene.path;
            if (string.IsNullOrEmpty(scenePath))
                throw new InvalidOperationException("Save the scene before generating its layout.");
            string palettePath = System.IO.Path.ChangeExtension(scenePath, null) + " Materials.asset";
            if (UnityEditor.AssetDatabase.LoadMainAssetAtPath(palettePath) != null)
                throw new InvalidOperationException("A layout material asset already exists next to this scene.");

            var group = new GameObject("편집용 공간 · Village + 5 Interiors").transform;
            group.SetParent(transform, false);
            Vector3[] positions =
            {
                Vector3.zero, new(34,0,12), new(51,0,12),
                new(68,0,12), new(34,0,-3), new(51,0,-3)
            };
            layouts = new Layout[ShopNames.Length];
            CreateWorld();
            view.name = "Main Camera";
            view.tag = "MainCamera";
            view.transform.position = new Vector3(0,28,-26);
            view.transform.LookAt(Vector3.zero);
            view.orthographicSize = 17;
            hero.position = new Vector3(0,0,-8);
            for (int i = 0; i < layouts.Length; i++)
            {
                room = (Room)i;
                area = new GameObject($"{i:00} · {ShopNames[i]}").transform;
                area.SetParent(group, false);
                recording = layouts[i] = new Layout { root = area };
                if (room == Room.Village) { BuildVillage(); ExtendVillage(recording); }
                else { BuildInterior(); ResizeInterior(area, i); }
                if (room != Room.Village) recording.workbench = bench;
                area.position = positions[i];
                recording = null;
                spots.Clear();
                obstacles.Clear();
            }
            bool first = true;
            foreach (Material material in materials.Values)
            {
                material.name = "Palette " + ColorUtility.ToHtmlStringRGB(material.color);
                if (first) UnityEditor.AssetDatabase.CreateAsset(material, palettePath);
                else UnityEditor.AssetDatabase.AddObjectToAsset(material, palettePath);
                first = false;
            }
            materials.Clear();
            area = null;
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif
    }
}
