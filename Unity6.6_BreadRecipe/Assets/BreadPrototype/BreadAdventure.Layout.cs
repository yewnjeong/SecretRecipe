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
                if (anchor.interaction == Interaction.Book) label = "연습 작업대";
                // The furniture an anchor sits under is the station it belongs to.
                if (anchor.interaction == Interaction.Workbench && bench == null) bench = anchor.point.parent;
                if (anchor.interaction == Interaction.Book) practiceBench = anchor.point.parent;
                spots.Add(new Spot(anchor.point.position, label, () => RunInteraction(anchor), clue));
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

        private void RunInteraction(Anchor anchor)
        {
            switch (anchor.interaction)
            {
                case Interaction.FrontDoor: EnterThroughDoor(anchor.argument); break;
                case Interaction.BackDoor: Visit(anchor.argument, true); break;
                case Interaction.Resident: TalkResident(); break;
                case Interaction.Exit: Exit(false); break;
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
            }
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
