using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace BreadPrototype
{
    public sealed partial class BreadAdventure
    {
        private static readonly Vector3[] Shops =
        {
            new(0, 0, -11), new(-10, 0, 1), new(10, 0, 1), new(-8, 0, 10), new(8, 0, 10)
        };
        private static readonly Color[] Accents =
        {
            C("#C87163"), C("#D89848"), C("#6578A5"), C("#8A9B69"), C("#AD6D8D")
        };
        private static readonly Color Cream = C("#FFF2D6"), Wood = C("#895B49"), Ink = C("#392A3A");
        private static readonly Vector3 Table = new(3.9f, 0, 2.6f);
        private readonly List<Rect> obstacles = new();
        private readonly List<Renderer> rearCameraWalls = new();
        private readonly List<Renderer> frontCameraWalls = new();
        private readonly List<Renderer> leftCameraWalls = new();
        private readonly List<Renderer> rightCameraWalls = new();
        private readonly List<Renderer> ceilingRenderers = new();
        private float? ceilingHeight;
        private RoomSpot[] roomSpots = Array.Empty<RoomSpot>();
        private readonly List<Spot> spots = new();
        private readonly Dictionary<Color, Material> materials = new();
        private Shader worldShader;
        private Transform companion;
        private CapsuleCollider[] bodies = Array.Empty<CapsuleCollider>();
        // Inner wall faces of the current interior, relative to its origin (x/z).
        private Vector2 roomMin = new(-6.77f, -5.34f), roomMax = new(6.77f, 5.34f);
        // Walkable village rectangle (x/z), taken from the grass ground when the scene has one.
        private Vector2 villageMin = new(-20, -18), villageMax = new(30, 17);
        private const float HeroRadius = .27f;
        // Scene colliders block from just above the feet; walk surfaces (bridges, stairs) can be stepped onto up to StepHeight.
        // 비밀정원's tower stairs rise .76 per step.
        private const float StepHeight = .8f, LowClearance = .12f, BodyTop = 1.5f, DoorOpenSeconds = .45f;
        private readonly Collider[] overlapHits = new Collider[32];
        private readonly RaycastHit[] groundHits = new RaycastHit[16];
        private VillageSpot[] villageSpots = Array.Empty<VillageSpot>();
        // Capture the exact tower-window world position before switching into the Garden scene.
        private Vector3 secretGardenReturnPoint;
        private bool hasSecretGardenReturnPoint;
        private readonly Dictionary<Transform, Vector3> sceneHomes = new();
        private float guestWarningUntil;
        private Transform roomProps;
        private Transform homePlanter;
        private readonly Dictionary<Transform, Vector3> bakerHomes = new();
        private readonly int[] shopVisits = new int[ShopNames.Length];
        private static readonly string[] Errands = { "진저브레드쿠키", "리본", "도토리" };
        private static readonly Vector3[] ErrandLocations = { new(-15,0,4), new(-8,0,14), new(27,0,9) };
        private static readonly Vector3[] PlazaErrandLocations = { new(-17.8f,0,4.8f), new(-14.6f,0,-7.2f), new(27,0,9) };
        private static readonly Vector3[] HiddenPassages = { new(13.3f,0,2.3f), new(4.8f,0,10.85f) };
        private static readonly Vector3[] InteriorScales =
        {
            Vector3.one, new(.86f,1,.88f), new(1,1,1.04f),
            new(.94f,1,1.18f), new(1.14f,1,.92f), new(1.19f,1,1.13f)
        };
        private const float DetectionThreshold = .9f;
        private readonly Watch[] watches = { new(), new() };
        private readonly List<VillageWalker> walkers = new();
        private VillageWalker baitTarget;
        private GameObject baitDish;
        // "빵 미끼 접시 (원본)" in the scene: Blender plate + croissant, placed and sized by hand. Each bait is a copy.
        [SerializeField] private GameObject baitDishTemplate;
        private readonly int[] stampSequence = new int[5];
        private int stampIndex, stampProgress;
        private static readonly int[] StoryRequestChapters = { 2, 4, 6 };
        private static readonly string[] StoryResidents = { "두두", "와앙", "밤톨" };
        private static readonly string[] DailyNames = { "마을 산책 도장", "갓 구운 빵 홍보", "식물 친구 만나기" };
        private static readonly string[] DailyHints =
        {
            "구름카페 근처, 몽글공방 근처, 덜컹상회 근처에서 산책 도장을 찍어요.",
            "마을을 걷는 주민 두 명에게 직접 구운 빵을 한 조각씩 건네요.",
            "식물 친구에게 다가가 E로 빵 미끼를 놓고, 다가올 때까지 기다려요."
        };
        private static readonly int[] DailyGoals = { 3, 2, 1 };

        private sealed class VillageWalker
        {
            public Transform Body;
            public Vector3[] Route;
            public int Next;
            public int Index;
            public bool Animal;
            public Spot Spot;
        }

        private sealed class Watch
        {
            public Transform Body;
            public Vector3[] Route;
            public Vector3 LastSeen;
            public int Next;
            public float Suspicion, Lost, Stalled;
            public WalkPath Path;
            // Angry: set off by the siren or the stolen sample; knows where the thief is until they hide.
            public bool Chasing, Angry;
        }
        private static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out Color color); return color; }

        private sealed class Spot
        {
            private readonly Vector3 position;
            private readonly Transform movingTarget;
            public Vector3 Position => movingTarget != null ? movingTarget.position : position;
            public Transform Body => movingTarget;
            public readonly string Text;
            public readonly Action Action;
            public readonly int Clue;
            // Above zero: E has to be held this long, standing here, before the action runs.
            public float HoldSeconds;
            public Spot(Vector3 position, string text, Action action, int clue, Transform movingTarget = null)
            {
                this.position = position;
                this.movingTarget = movingTarget;
                Text = text;
                Action = action;
                Clue = clue;
            }
        }

        private Vector3 FrontDoor(int shop) => DoorLocation(shop, Interaction.FrontDoor, Shops[shop] + new Vector3(0, 0, -2.5f));
        private Vector3 BackDoor(int shop) => DoorLocation(shop, Interaction.BackDoor, Shops[shop] + new Vector3(0, 0, 2.5f));

        private Vector3 FrontDoorOutward(int shop)
        {
            Transform point = DoorAnchor(shop, Interaction.FrontDoor);
            return point != null ? -point.forward : Vector3.back;
        }

        private void CreateWorld()
        {
            worldShader = Resources.Load<Material>("BreadPalette")?.shader;
            if (worldShader == null)
                worldShader = Shader.Find(GraphicsSettings.currentRenderPipeline == null ? "Standard" : "Universal Render Pipeline/Lit");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = C("#B6A9AD");
            if (Application.isPlaying) PrepareLayouts();
            if (HasLayout) villageSpots = layouts[(int)Room.Village].root.GetComponentsInChildren<VillageSpot>(true);
            if (view != null && hero != null) return;
            view = new GameObject("Bread camera").AddComponent<Camera>();
            view.transform.SetParent(transform);
            view.gameObject.AddComponent<AudioListener>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = C("#C9DCCA");
            view.orthographic = true;
            view.orthographicSize = 8;
            var sun = new GameObject("Afternoon sun").AddComponent<Light>();
            sun.transform.SetParent(transform);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(49, -35, 0);
            sun.color = C("#FFE7C4");
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            hero = Creature("빵도둑", C("#ECA76D"), C("#6F8483"), transform);
        }

        private void Enter(Room destination, Vector3 arrival, bool save = true, bool preserveArrival = false)
        {
            LeaveStall();
            if (roomProps != null) Destroy(roomProps.gameObject);
            if (area != null)
            {
                UpdateCameraWalls(Vector3.zero, false);
                ClearResultModel();
                area.gameObject.SetActive(false);
                if (!HasLayout) Destroy(area.gameObject);
            }
            if (HasLayout)
            {
                area = layouts[(int)destination].root;
                area.gameObject.SetActive(true);
            }
            else
            {
                area = new GameObject(ShopNames[(int)destination]).transform;
                area.SetParent(transform);
            }
            room = destination;
            roomSpots = room == Room.Village ? Array.Empty<RoomSpot>() : area.GetComponentsInChildren<RoomSpot>(true);
            UpdateRoomBounds();
            roomProps = new GameObject("플레이 소품").transform;
            roomProps.SetParent(area,false);
            homePlanter = null;
            shopVisits[(int)room]++;
            hero.gameObject.SetActive(true);
            // Stand on whatever is under the arrival point (stairs in front of a door, the meadow's hills).
            if (destination == Room.Village && !preserveArrival) arrival.y = GroundHeight(arrival, arrival.y);
            hero.position = arrival;
            hero.rotation = Quaternion.identity;
            cameraFocus = destination == Room.Village ? arrival : Vector3.zero;
            obstacles.Clear();
            spots.Clear();
            hiding = 0;
            guestPretending = false;
            guard = bench = resultModel = null;
            practiceBench = null;
            caughtUntil = 0;
            scolding = false;
            alarmClues = 0;
            silencedSirens.Clear();
            companion = null;
            guestWarningUntil = 0;
            strollRoute = null;
            stroller = null;
            walkers.Clear();
            baitTarget = null;
            baitDish = null;
            watches[0].Body = watches[1].Body = null;
            if (HasLayout) BindLayout(layouts[(int)room]);
            else if (room == Room.Village) { BuildVillage(); ExtendVillage(null); }
            else { BuildInterior(); ResizeInterior(area, (int)room); }
            Physics.SyncTransforms();
            hero.position = new Vector3(arrival.x, GroundHeight(arrival, arrival.y), arrival.z);
            if (room == Room.Village)
            {
                if (!preserveArrival && villagePlazaLayout && HeroBlocked(hero.position))
                {
                    hero.position = FrontDoor(0) + FrontDoorOutward(0) * 1.65f;
                    cameraFocus = hero.position;
                }
                SpawnErrandFind();
                SpawnFallenChairs();
                SpawnHiddenEntrance();
                SpawnCompanion();
                PopulateVillage();
                SetupStall();
            }
            else
            {
                ShowMissionProps();
                if (OnMission) SetupInfiltration();
                else if (Infiltration && guard != null)
                {
                    // Off-mission visits find the owner standing where they were placed in the scene.
                    if (sceneHomes.TryGetValue(guard, out Vector3 post)) guard.position = post;
                    spots.Add(new Spot(guard.position, guard.name + " · 이야기",
                        () => Show(guard.name + ": 어서 와! 오늘은 편하게 둘러봐."), 0,guard));
                    // The owner may walk over to a guest at the workbench; their own capsule must not block their steps.
                    MakeMover(guard);
                    StartStroll(guard);
                }
                else if (!Infiltration && HasLayout) StartStroll(StrollerOf(layouts[(int)room]));
            }
            if (room == Room.Home && HasLayout && area.Find("도감 받침") is Transform stand)
            {
                practiceBench = stand;
                Transform oldBook = stand.Find("레시피 도감");
                if (oldBook != null) oldBook.gameObject.SetActive(false);
                TrackRoomProp(Primitive(PrimitiveType.Cylinder, "연습 반죽 그릇", stand.localPosition + Vector3.up * .48f,
                    new(.58f,.03f,.47f), Cream));
            }
            ApplyScarf();
            if (room == Room.Home)
            {
                BuildHomeStorage();
                ApplyHomeDecoration();
            }
            CollectCameraWalls();
            CollectFurniture();
            CollectBodies();
            if (save) Save();
        }

        // Interiors can be resized in the scene, so the walkable area comes from the walls themselves.
        private void UpdateRoomBounds()
        {
            Renderer left = PartRenderer("왼쪽 벽"), right = PartRenderer("오른쪽 벽");
            Renderer back = PartRenderer("뒷벽"), front = PartRenderer("앞벽");
            if (room == Room.Village && area.Find("초원")?.GetComponent<Renderer>() is Renderer ground)
            {
                villageMin = new Vector2(ground.bounds.min.x + .6f, ground.bounds.min.z + .6f);
                villageMax = new Vector2(ground.bounds.max.x - .6f, ground.bounds.max.z - .6f);
            }
            if (room == Room.Village || left == null || right == null || back == null || front == null) return;
            Vector3 origin = area.position;
            roomMin = new Vector2(left.bounds.max.x - origin.x, front.bounds.max.z - origin.z);
            roomMax = new Vector2(right.bounds.min.x - origin.x, back.bounds.min.z - origin.z);
        }

        // Converts a point measured from the inner walls into the interior's local space.
        private Vector3 RoomLocal(float x, float z)
        {
            Vector3 scale = area.lossyScale;
            return new Vector3(x / scale.x, 0, z / scale.z);
        }

        // Walls may sit directly under the room or inside a group (e.g. "WF"), with the mesh on a child.
        private Transform FindPart(string label) => FindIn(area, label);

        private Renderer PartRenderer(string label) => FindPart(label)?.GetComponentInChildren<Renderer>();

        private static readonly string[] ShellParts = { "뒷벽", "앞벽", "왼쪽 벽", "오른쪽 벽", "천장" };

        // Gathers what hides when the baking/ending camera looks in from outside a wall:
        // each wall plus the windows and doors mounted on it, and the ceiling.
        private void CollectCameraWalls()
        {
            rearCameraWalls.Clear();
            frontCameraWalls.Clear();
            leftCameraWalls.Clear();
            rightCameraWalls.Clear();
            ceilingRenderers.Clear();
            ceilingHeight = null;
            if (room == Room.Village) return;
            List<Renderer>[] groups = { rearCameraWalls, frontCameraWalls, leftCameraWalls, rightCameraWalls, ceilingRenderers };
            var shells = new Transform[ShellParts.Length];
            for (int i = 0; i < ShellParts.Length; i++)
            {
                shells[i] = FindPart(ShellParts[i]);
                if (shells[i] != null) groups[i].AddRange(shells[i].GetComponentsInChildren<Renderer>());
            }
            if (ceilingRenderers.Count > 0) ceilingHeight = ceilingRenderers[0].bounds.min.y;
            foreach (Transform prop in area)
            {
                if (prop.name is "벽 띠" or "창문" && prop.TryGetComponent(out Renderer rear)) rearCameraWalls.Add(rear);
                if (prop.name is "출입문" or "문손잡이" && prop.TryGetComponent(out Renderer front)) frontCameraWalls.Add(front);
            }
            Transform shell = shells[0] != null ? shells[0].parent : null;
            if (shell == null || shell == area) return;
            foreach (Transform piece in shell)
            {
                if (Array.IndexOf(shells, piece) >= 0 || piece.name == "바닥") continue;
                foreach (Renderer renderer in piece.GetComponentsInChildren<Renderer>())
                {
                    int nearest = -1;
                    float best = .6f * .6f;
                    for (int i = 0; i < 4; i++)
                    {
                        if (shells[i] == null || shells[i].GetComponentInChildren<Renderer>() is not Renderer wall) continue;
                        float distance = wall.bounds.SqrDistance(renderer.bounds.center);
                        if (distance >= best) continue;
                        best = distance;
                        nearest = i;
                    }
                    if (nearest >= 0) groups[nearest].Add(renderer);
                }
            }
        }

        private void UpdateCameraWalls(Vector3 cameraPosition, bool cutaway)
        {
            foreach (Renderer wall in rearCameraWalls)
                if (wall != null) wall.forceRenderingOff = cutaway && cameraPosition.z >= wall.bounds.min.z - .15f;
            foreach (Renderer wall in frontCameraWalls)
                if (wall != null) wall.forceRenderingOff = cutaway && cameraPosition.z <= wall.bounds.max.z + .15f;
            foreach (Renderer wall in leftCameraWalls)
                if (wall != null) wall.forceRenderingOff = cutaway && cameraPosition.x <= wall.bounds.max.x + .15f;
            foreach (Renderer wall in rightCameraWalls)
                if (wall != null) wall.forceRenderingOff = cutaway && cameraPosition.x >= wall.bounds.min.x - .15f;
            foreach (Renderer ceiling in ceilingRenderers)
                if (ceiling != null) ceiling.forceRenderingOff = cutaway;
        }

        private Vector3 ConstrainIndoorCamera(Vector3 focus, Vector3 offset)
        {
            if (ceilingHeight is not float ceiling) return offset;
            const float padding = .22f;
            Vector3 origin = area.position;
            float limit = 1;
            limit = Mathf.Min(limit, CameraWallFraction(focus.x, offset.x, origin.x + roomMin.x + padding, origin.x + roomMax.x - padding));
            limit = Mathf.Min(limit, CameraWallFraction(focus.y, offset.y, origin.y + padding, ceiling - padding));
            limit = Mathf.Min(limit, CameraWallFraction(focus.z, offset.z, origin.z + roomMin.y + padding, origin.z + roomMax.y - padding));
            return offset * Mathf.Clamp(limit, .08f, 1);
        }

        private static float CameraWallFraction(float start, float delta, float min, float max)
        {
            if (delta > 0 && start + delta > max) return (max - start) / delta;
            if (delta < 0 && start + delta < min) return (min - start) / delta;
            return 1;
        }

        private GameObject Primitive(PrimitiveType type, string label, Vector3 position, Vector3 scale, Color color, Transform parent = null)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = label;
            Transform targetParent = parent != null ? parent : geometryParent != null ? geometryParent : area;
            obj.transform.SetParent(targetParent, false);
            if (parent == null && geometryParent != null) obj.transform.position = position;
            else obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            var collider = obj.GetComponent<Collider>();
            collider.enabled = false;
            if (Application.isPlaying) Destroy(collider);
            else DestroyImmediate(collider);
            if (!materials.TryGetValue(color, out Material material))
            {
                material = new Material(worldShader) { color = color };
                materials.Add(color, material);
            }
            obj.GetComponent<Renderer>().sharedMaterial = material;
            return obj;
        }

        private GameObject Box(string label, Vector3 position, Vector3 size, Color color, bool block = false)
        {
            if (block) obstacles.Add(new Rect(position.x - size.x / 2, position.z - size.z / 2, size.x, size.z));
            GameObject box = Primitive(PrimitiveType.Cube, label, position, size, color);
            if (block && recording != null) recording.blockers.Add(box.GetComponent<Renderer>());
            return box;
        }

        [Serializable]
        private sealed class CharacterModel
        {
            public string name;
            public GameObject prefab;
        }

        // Matched against the end of a creature's label, so "순찰 직원 · 따끔이" finds "따끔이".
        [SerializeField] private CharacterModel[] characterModels;
        // Indexed like PetKinds.
        [SerializeField] private GameObject[] petModels;
        private const float CharacterModelScale = 1.7f, PetModelScale = 1.5f;

        private GameObject CharacterModelFor(string label)
        {
            if (characterModels == null) return null;
            foreach (CharacterModel model in characterModels)
                if (model.prefab != null && !string.IsNullOrEmpty(model.name) && label.EndsWith(model.name))
                    return model.prefab;
            return null;
        }

        private static bool AttachModel(Transform root, GameObject prefab, float scale)
        {
            if (prefab == null) return false;
            Transform model = Instantiate(prefab, root, false).transform;
            model.name = prefab.name;
            model.localScale = Vector3.one * scale;
            return true;
        }

        private Transform Creature(string label, Color fur, Color scarf, Transform parent)
        {
            var root = new GameObject(label).transform;
            root.SetParent(parent, false);
            if (AttachModel(root, CharacterModelFor(label), CharacterModelScale))
            {
                AddCreatureBody(root);
                return root;
            }
            Primitive(PrimitiveType.Sphere, "몸", new(0,.41f,0), new(.61f,.78f,.54f), fur, root);
            Primitive(PrimitiveType.Sphere, "머리", new(0,.94f,.06f), new(.72f,.65f,.63f), fur, root);
            Primitive(PrimitiveType.Sphere, "스카프", new(0,.68f,.09f), new(.58f,.16f,.59f), scarf, root);
            foreach (int side in new[] { -1, 1 })
            {
                Primitive(PrimitiveType.Sphere, "귀", new(side*.24f,1.29f,0), new(.21f,.42f,.2f), fur, root)
                    .transform.localRotation = Quaternion.Euler(0, 0, -side * 20);
                Primitive(PrimitiveType.Sphere, "눈", new(side*.14f,1,.34f), new(.065f,.09f,.045f), Ink, root);
                Primitive(PrimitiveType.Sphere, "발", new(side*.17f,.12f,.12f), new(.24f,.21f,.33f), Cream, root);
            }
            Primitive(PrimitiveType.Sphere, "꼬리", new(0,.42f,-.32f), new(.34f,.35f,.4f), Cream, root);
            AddCreatureBody(root);
            return root;
        }

        private static void AddCreatureBody(Transform creature) => AddBody(creature, new(0,.65f,0), 1.35f, .34f);

        private static void AddBody(Transform body, Vector3 center, float height, float radius)
        {
            // A capsule already set up on the character in the scene keeps its size.
            if (!body.TryGetComponent(out CapsuleCollider capsule))
            {
                capsule = body.gameObject.AddComponent<CapsuleCollider>();
                capsule.center = center;
                capsule.height = height;
                capsule.radius = radius;
            }
            // Character capsules are triggers so scene-collider checks skip them; BodyBlocks handles characters.
            capsule.isTrigger = true;
        }

        // Every character root carries a capsule, and the player may not walk through any of them, pets included.
        private void CollectBodies()
        {
            foreach (Transform part in area.GetComponentsInChildren<Transform>(true))
                if (part.Find("몸") != null && part.Find("머리") != null) AddCreatureBody(part);
            bodies = Array.FindAll(area.GetComponentsInChildren<CapsuleCollider>(true), body => body.isTrigger);
        }

        // Characters that walk around shouldn't bump into their own model's colliders. Capsules set up on the model
        // become triggers instead, so they still stop the player through BodyBlocks at the size given in the scene.
        private static void MakeMover(Transform body)
        {
            if (body == null) return;
            foreach (Collider part in body.GetComponentsInChildren<Collider>(true))
            {
                if (part.isTrigger) continue;
                if (part is CapsuleCollider) part.isTrigger = true;
                else part.enabled = false;
            }
        }

        private bool BodyBlocks(Vector3 from, Vector3 to)
        {
            foreach (CapsuleCollider body in bodies)
            {
                if (body == null || !body.enabled || !body.gameObject.activeInHierarchy) continue;
                Transform owner = body.transform;
                if (owner == hero) continue;
                Vector3 scale = owner.lossyScale;
                float reach = body.radius * Mathf.Max(scale.x, scale.z) + HeroRadius;
                Vector3 center = owner.TransformPoint(body.center);
                float before = Flat(center - from).sqrMagnitude, after = Flat(center - to).sqrMagnitude;
                // Moving away is always allowed so the player never gets stuck inside a character.
                if (after < reach * reach && after < before) return true;
            }
            return false;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);

        private void MoveHero(Vector3 velocity)
        {
            Vector3 start = hero.position;
            // Someone placed on top of a collider may always walk off it.
            bool stuck = HeroBlocked(start);
            foreach (Vector3 attempt in new[] { velocity, new Vector3(velocity.x,0,0), new Vector3(0,0,velocity.z) })
            {
                if (attempt.sqrMagnitude < 1e-8f) continue;
                Vector3 next = ClampToRoom(start + attempt);
                float ground = GroundHeight(next, start.y);
                if (ground > start.y + StepHeight) continue;
                next.y = ground;
                if ((!stuck && HeroBlocked(next)) || BodyBlocks(start, next)) continue;
                hero.position = next;
                return;
            }
        }

        private bool HeroBlocked(Vector3 feet) =>
            BlockedByRects(feet, HeroRadius) || PhysicsBlocked(feet, HeroRadius, OnRaisedSurface(feet));

        private VillageTerrain villageTerrain;

        // Standing on a bridge or stairs, not just higher up the meadow's hills. On the hills, fences, rocks and
        // house foundations must still block like on flat ground, so only raised walk surfaces get the step clearance.
        private bool OnRaisedSurface(Vector3 feet)
        {
            if (feet.y <= area.position.y + .02f) return false;
            if (villageTerrain == null) villageTerrain = FindAnyObjectByType<VillageTerrain>();
            GameObject meadow = villageTerrain != null && villageTerrain.ground != null ? villageTerrain.ground.gameObject : null;
            int count = Physics.RaycastNonAlloc(feet + Vector3.up * .1f, Vector3.down, groundHits, .35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (groundHits[i].collider.gameObject != meadow && IsWalkSurface(groundHits[i].collider)) return true;
            return false;
        }

        // Colliders placed in the scene block like walls. Walk surfaces only block above a step,
        // and while standing on one, low colliders under it (river banks under a bridge) are stepped over.
        private bool PhysicsBlocked(Vector3 feet, float radius, bool onSurface)
        {
            radius = Mathf.Max(radius, .05f);
            return Overlaps(feet, radius, onSurface ? StepHeight : LowClearance, false) || Overlaps(feet, radius, StepHeight, true);
        }

        private bool Overlaps(Vector3 feet, float radius, float clearance, bool walkSurfaces)
        {
            Vector3 bottom = feet + Vector3.up * (clearance + radius);
            Vector3 top = feet + Vector3.up * Mathf.Max(clearance + radius, BodyTop - radius);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, overlapHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (IsWalkSurface(overlapHits[i]) == walkSurfaces) return true;
            return false;
        }

        private static bool IsWalkSurface(Collider collider) => collider.GetComponentInParent<WalkSurface>() != null;

        // The highest walk surface no more than a step above the feet, or the floor of the room.
        private float GroundHeight(Vector3 point, float feetY)
        {
            float floor = area != null ? area.position.y : 0;
            Vector3 origin = new(point.x, Mathf.Max(feetY, floor) + StepHeight + .05f, point.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, StepHeight + 12, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float ground = floor;
            for (int i = 0; i < count; i++)
                if (IsWalkSurface(groundHits[i].collider)) ground = Mathf.Max(ground, groundHits[i].point.y);
            return ground;
        }

        private Vector3 ClampToRoom(Vector3 p)
        {
            if (room == Room.Village)
            {
                p.x = Mathf.Clamp(p.x, villageMin.x, villageMax.x);
                p.z = Mathf.Clamp(p.z, villageMin.y, villageMax.y);
                return p;
            }
            Vector3 origin = area.position;
            p.x = Mathf.Clamp(p.x, origin.x + roomMin.x + .32f, origin.x + roomMax.x - .32f);
            p.z = Mathf.Clamp(p.z, origin.z + roomMin.y + .24f, origin.z + roomMax.y - .26f);
            return p;
        }

        // Plant friends: kind 0 is a leaf sprout, kind 1 wears a flower on its head.
        private Transform PlantFriend(string label, int kind, Transform parent)
        {
            var root = new GameObject(label).transform;
            root.SetParent(parent, false);
            if (AttachModel(root, petModels != null && kind < petModels.Length ? petModels[kind] : null, PetModelScale))
            {
                AddBody(root, new(0,.68f,0), 1.4f, .55f);
                return root;
            }
            Color body = kind == 0 ? C("#C7DE9A") : C("#F3E3C4"), leaf = C("#7FAE5E");
            Primitive(PrimitiveType.Sphere, "몸", new(0,.62f,0), new(1.05f,1.1f,1), body, root);
            foreach (int side in new[] { -1, 1 })
            {
                Primitive(PrimitiveType.Sphere, "눈", new(side*.2f,.72f,.46f), new(.11f,.15f,.07f), Ink, root);
                Primitive(PrimitiveType.Sphere, "발", new(side*.24f,.1f,.08f), new(.32f,.2f,.4f), leaf, root);
                if (kind == 0)
                    Primitive(PrimitiveType.Sphere, "잎", new(side*.22f,1.32f,0), new(.42f,.12f,.24f), leaf, root)
                        .transform.localRotation = Quaternion.Euler(0, 0, side * 28);
            }
            Primitive(PrimitiveType.Cylinder, "줄기", new(0,1.2f,0), new(.08f,.1f,.08f), leaf, root);
            if (kind == 1)
            {
                for (int i = 0; i < 5; i++)
                {
                    float angle = i * Mathf.PI * 2 / 5;
                    Primitive(PrimitiveType.Sphere, "꽃잎", new(Mathf.Cos(angle)*.24f,1.36f,Mathf.Sin(angle)*.24f),
                        new(.26f,.09f,.26f), C("#F2A7B8"), root);
                }
                Primitive(PrimitiveType.Sphere, "꽃술", new(0,1.39f,0), new(.18f,.1f,.18f), C("#FFDC72"), root);
            }
            AddBody(root, new(0,.68f,0), 1.4f, .55f);
            return root;
        }

        private void AddSpot(Vector3 position, string text, Interaction interaction, Action action,
            int argument = 0, Transform parent = null, GameObject prop = null)
        {
            RecordSpot(position, text, interaction, argument, parent, prop);
            int clue = interaction == Interaction.Clue ? 1 << argument : 0;
            spots.Add(new Spot(position, text, action, clue));
        }

        private void BuildVillage()
        {
            Box("초원", new(0,-.27f,0), new(44,.5f,40), C("#9AB180"));
            Box("중앙 가로수길", new(0,-.015f,0), new(28,.05f,4), C("#DDC2A1"));
            Box("남북 오솔길", new(0,-.01f,0), new(4,.05f,31), C("#DDC2A1"));
            Primitive(PrimitiveType.Cylinder, "광장", new(0,0,0), new(9,.04f,9), C("#E8CEAC"));
            GameObject fountain = Primitive(PrimitiveType.Cylinder, "분수", new(-2,.25f,0), new(1.8f,.25f,1.8f), Cream);
            Primitive(PrimitiveType.Cylinder, "물", new(-2,.52f,0), new(1.55f,.025f,1.55f), C("#7EB5B5"));
            obstacles.Add(new Rect(-2.8f,-.8f,1.6f,1.6f));
            if (recording != null) recording.blockers.Add(fountain.GetComponent<Renderer>());

            for (int i = 0; i < Shops.Length; i++)
            {
                int index = i;
                Vector3 p = Shops[i];
                if (recording != null) geometryParent = Marker(ShopNames[i + 1] + " · 외관", p);
                Box("가게", p + Vector3.up * 1.3f, new(5.5f,2.6f,4), Cream, true);
                Box("지붕", p + Vector3.up * 2.75f, new(6,.55f,4.4f), Accents[i]);
                Box("지붕 마루", p + Vector3.up * 3.08f, new(5.3f,.25f,2.4f), Accents[i]);
                Box("굴뚝", p + new Vector3(1.8f,3.35f,.7f), new(.6f,1,.65f), Wood);
                Box("문", p + new Vector3(0,.85f,-2.04f), new(1.15f,1.7f,.13f), Wood);
                Box("간판", p + new Vector3(0,2.12f,-2.12f), new(2.65f,.48f,.2f), Accents[i]);
                for (int j = -3; j <= 3; j++)
                    Box("차양", p + new Vector3(j*.39f,1.79f,-2.28f), new(.4f,.12f,.68f), j%2 == 0 ? Cream : Accents[i]);
                foreach (int side in new[] { -1, 1 })
                    Box("창문", p + new Vector3(side*1.8f,1.34f,-2.05f), new(1.06f,.97f,.1f), C("#EFC87C"));
                if (i == 0 && Finished)
                    Primitive(PrimitiveType.Sphere, "별꽃 간판 장식", p + new Vector3(0,2.2f,-2.25f), new(.55f,.32f,.17f), C("#FFDC72"));

                string sign = i == 0 && Finished ? HomeName + " · OPEN" : RoomName((Room)(i + 1));
                AddSpot(FrontDoor(i), sign, Interaction.FrontDoor, () => Visit(index, false), i);
                if (i is 2 or 4)
                {
                    Box("뒷문", p + new Vector3(0,.85f,2.04f), new(1.04f,1.7f,.16f), Accents[i]);
                    if (recording != null)
                        RecordSpot(BackDoor(i), sign + " 뒷문", Interaction.BackDoor, i, null, null);
                }
                geometryParent = null;
            }
            for (int i = 0; i < 19; i++)
            {
                float angle = i * 2.39996f;
                Vector3 p = new(Mathf.Cos(angle)*(16+i%3),0,Mathf.Sin(angle)*(15+i%4));
                Box("나무 기둥", p + Vector3.up*.6f, new(.32f,1.2f,.32f), Wood);
                Primitive(PrimitiveType.Sphere, "나무 수관", p + Vector3.up*1.65f, new(1.65f,2.05f,1.6f), i%2 == 0 ? C("#708D68") : C("#8DA16E"));
            }
            Vector3 resident = new(2.1f,0,.1f);
            Transform residentModel = Creature("대굴", C("#C98D6F"), C("#8A6E9E"), area);
            residentModel.position = resident;
            AddSpot(resident, "대굴과 이야기", Interaction.Resident, TalkResident, parent: residentModel);
        }

        private void Visit(int index, bool back)
        {
            Room destination = (Room)(index + 1);
            progress.publicVisit = destination is Room.Baguette or Room.Dessert;
            Enter(destination, Arrival(destination));
            // The inside door swings shut behind the player, the village showing through it.
            if (!back && InsideDoor() is StoreDoor door)
            {
                door.SnapOpen(hero.position);
                door.Close();
            }
            if (progress.publicVisit) Notify("손님으로 입장했어요. 매장을 둘러볼 수 있어요.");
        }

        // The shop's own inside door (a StoreDoor under the room, set up by 문 너머 이미지 굽기), nearest the player.
        private StoreDoor InsideDoor()
        {
            if (room == Room.Village || area == null) return null;
            StoreDoor nearest = null;
            float best = float.MaxValue;
            foreach (StoreDoor door in area.GetComponentsInChildren<StoreDoor>())
            {
                float distance = (door.transform.position - hero.position).sqrMagnitude;
                if (distance < best) { best = distance; nearest = door; }
            }
            return nearest;
        }

        // Pressing E at the way out swings the inside door open onto the village, then steps outside.
        private void ExitThroughDoor()
        {
            StoreDoor door = InsideDoor();
            if (door == null) { Exit(false); return; }
            DoorSound(true);
            door.Open(hero.position);
            DoorTransition(DoorOpenSeconds, () =>
            {
                // Put away shut, so the room isn't found with its door ajar next time.
                door.SnapClosed();
                Exit(false);
            });
        }

        private void ExtendVillage(Layout layout)
        {
            Transform village = layout?.root ?? area;
            if (village.Find("동쪽 덜컹상회 골목") != null) return;
            Transform ground = village.Find("초원");
            ground.localPosition += Vector3.right * 5;
            ground.localScale += Vector3.right * 10;
            Material road = village.Find("중앙 가로수길").GetComponent<Renderer>().sharedMaterial;
            Material wood = village.Find("분수").GetComponent<Renderer>().sharedMaterial;
            Material green = ground.GetComponent<Renderer>().sharedMaterial;
            Material trim = village.Find("내 빵집 · 외관/지붕")?.GetComponent<Renderer>().sharedMaterial ?? road;
            var extension = new GameObject("동쪽 덜컹상회 골목").transform;
            extension.SetParent(village,false);
            AddInteriorPanel(extension,"동쪽 오솔길",new(19,.01f,0),new(12,.05f,3.6f),road);
            AddInteriorPanel(extension,"덜컹상회 앞마당",new(24,.01f,4),new(5,.05f,8),road);
            AddInteriorPanel(extension,"뒤뜰 길",new(26.5f,.01f,9),new(5,.05f,2.5f),road);
            AddInteriorPanel(extension,"덜컹상회 지붕",new(24,2.55f,5.7f),new(5,.24f,3.1f),trim);
            Renderer counter = AddInteriorPanel(extension,"덜컹상회 진열대",new(24,.55f,4.65f),new(3.55f,1.1f,.82f),wood);
            AddInteriorPanel(extension,"덜컹상회 간판",new(24,2.25f,4.1f),new(2.4f,.42f,.15f),trim);
            foreach (int side in new[] { -1, 1 })
            {
                AddInteriorPanel(extension,"덜컹상회 기둥",new(24+side*2.08f,1.25f,5.7f),new(.19f,2.5f,.19f),wood);
                AddInteriorPanel(extension,"상품 상자",new(24+side*.83f,1.25f,4.65f),new(.55f,.27f,.5f),side > 0 ? green : trim);
            }
            for (int i = 0; i < 5; i++)
            {
                AddInteriorPanel(extension,"뒤뜰 화단",new(28.6f,.23f,3+1.7f*i),new(.7f,.46f,.7f),wood);
                AddInteriorPanel(extension,"뒤뜰 잎",new(28.6f,.66f,3+1.7f*i),new(.59f,.45f,.58f),green);
            }
            Renderer board = AddInteriorPanel(extension,"광장 게시판",new(3.75f,1.25f,-3.25f),new(2.05f,1.12f,.18f),wood);
            AddInteriorPanel(extension,"게시판 지붕",new(3.75f,1.94f,-3.25f),new(2.3f,.2f,.68f),trim);
            for (int i = -1; i <= 1; i++)
            {
                AddInteriorPanel(extension,"게시판 다리",new(3.75f+i*.82f,.57f,-3.25f),new(.13f,1.15f,.15f),wood);
                AddInteriorPanel(extension,"게시판 공고",new(3.75f+i*.55f,1.23f,-3.36f),new(.36f,.55f,.045f),road);
            }
            AddTownAnchor(layout, counter, new Vector3(24,0,3.65f), "덜컹상회", Interaction.Shop);
            AddTownAnchor(layout, board, new Vector3(3.75f,0,-4.02f), "광장 게시판", Interaction.NoticeBoard);
        }

        private void AddTownAnchor(Layout layout, Renderer prop, Vector3 position, string label, Interaction interaction)
        {
            if (layout != null)
            {
                layout.anchors.Add(new Anchor { point = Marker(label, position + layout.root.position, prop.transform), label = label, interaction = interaction });
                layout.blockers.Add(prop);
                return;
            }
            Bounds bounds = prop.bounds;
            obstacles.Add(Rect.MinMaxRect(bounds.min.x,bounds.min.z,bounds.max.x,bounds.max.z));
            spots.Add(new Spot(position,label,() => mode = interaction == Interaction.Shop ? ScreenMode.Shop : ScreenMode.NoticeBoard,0));
        }

        private static void ResizeInterior(Transform interior, int index)
        {
            interior.localScale = InteriorScales[index];
            foreach (string name in new[] { "뒷벽", "왼쪽 벽", "오른쪽 벽", "앞벽" })
            {
                Transform wall = interior.Find(name);
                if (wall == null || wall.localScale.y >= 3.4f) continue;
                wall.localScale += Vector3.up * .65f;
                wall.localPosition += Vector3.up * .325f;
            }
            Transform ceiling = interior.Find("천장");
            if (ceiling != null && ceiling.localPosition.y < 3.4f) ceiling.localPosition += Vector3.up * .65f;
            Transform light = interior.Find("실내 조명");
            if (light != null && light.localPosition.y < 3) light.localPosition += Vector3.up * .55f;
        }

        private void TrackRoomProp(GameObject prop) => prop.transform.SetParent(roomProps,true);

        // Board errands: 1-3 return a lost item, 4 stands the plaza's fallen chairs back up; 5 means all done.
        private const int ChairErrand = 4, ErrandsDone = 5;

        private bool CanAdvanceErrand => progress.errand < ErrandsDone &&
            (progress.errand == 0 || (progress.errand == ChairErrand ? ChairsLeft == 0 : (progress.finds & (1 << (progress.errand - 1))) != 0));

        private int ChairCount
        {
            get
            {
                int count = 0;
                foreach (VillageSpot spot in villageSpots)
                    if (spot != null && spot.kind == VillageSpotKind.FallenChair && spot.movingPart != null) count++;
                return count;
            }
        }

        private int ChairsLeft
        {
            get
            {
                int left = 0;
                foreach (VillageSpot spot in villageSpots)
                    if (spot != null && spot.kind == VillageSpotKind.FallenChair && spot.movingPart != null &&
                        (progress.chairsFixed & (1 << spot.index)) == 0) left++;
                return left;
            }
        }

        // Fallen chairs stay as placed until the clean-up errand; ones already stood up stay up.
        private void SpawnFallenChairs()
        {
            foreach (VillageSpot spot in villageSpots)
            {
                if (spot == null || spot.kind != VillageSpotKind.FallenChair || spot.movingPart == null) continue;
                Transform chair = spot.movingPart;
                if (!fallenPoses.ContainsKey(chair)) fallenPoses[chair] = (chair.position, chair.rotation);
                int bit = 1 << spot.index;
                if ((progress.chairsFixed & bit) != 0)
                {
                    StandChair(spot, false);
                    continue;
                }
                // Not stood up in this save (e.g. after restarting the story): lie back down as placed.
                var (fallenPosition, fallenRotation) = fallenPoses[chair];
                chair.SetPositionAndRotation(fallenPosition, fallenRotation);
                if (progress.errand != ChairErrand) continue;
                AddTemporarySpot(spot.transform.position,"의자 세우기",() =>
                {
                    progress.chairsFixed |= bit;
                    StandChair(spot, true);
                    Save();
                    Notify(ChairsLeft == 0 ? "의자를 모두 세웠어요! 광장 게시판에 알려요." : $"의자를 세웠어요. 남은 의자 {ChairsLeft}개");
                });
            }
        }

        private readonly Dictionary<Transform, (Vector3 position, Quaternion rotation)> fallenPoses = new();

        // Turns the chair so its upright axis points up again, keeping its facing, and sets it on the ground.
        private void StandChair(VillageSpot spot, bool animate)
        {
            Transform chair = spot.movingPart;
            if (!fallenPoses.ContainsKey(chair)) fallenPoses[chair] = (chair.position, chair.rotation);
            var (fallenPosition, fallenRotation) = fallenPoses[chair];
            Vector3 up = fallenRotation * spot.uprightAxis.normalized;
            Quaternion upright = Quaternion.FromToRotation(up, Vector3.up) * fallenRotation;
            chair.SetPositionAndRotation(fallenPosition, upright);
            float lowest = float.MaxValue;
            foreach (Renderer part in chair.GetComponentsInChildren<Renderer>()) lowest = Mathf.Min(lowest, part.bounds.min.y);
            Vector3 standing = fallenPosition + Vector3.up * (area.position.y - (lowest < float.MaxValue ? lowest : area.position.y));
            if (!animate)
            {
                chair.position = standing;
                return;
            }
            chair.SetPositionAndRotation(fallenPosition, fallenRotation);
            caughtUntil = Now + .55f;
            StartCoroutine(StandUpMotion(chair, fallenPosition, fallenRotation, standing, upright));
        }

        // A small hop while the chair swings upright.
        private static System.Collections.IEnumerator StandUpMotion(Transform chair, Vector3 fromPosition, Quaternion fromRotation, Vector3 toPosition, Quaternion toRotation)
        {
            const float seconds = .5f;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / seconds);
                chair.SetPositionAndRotation(Vector3.Lerp(fromPosition, toPosition, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .35f,
                    Quaternion.Slerp(fromRotation, toRotation, k));
                yield return null;
            }
            chair.SetPositionAndRotation(toPosition, toRotation);
            Physics.SyncTransforms();
        }

        private int Coins => Mathf.Max(0, progress.quest*2 + Mathf.Max(0,progress.errand-1)*6 + progress.dailyCoins
            + progress.salesCoins - progress.coinsSpent);
        // 호감도 is a second currency at 덜컹상회: what's left to spend.
        private int Goodwill => Mathf.Max(0, progress.goodwill - progress.goodwillSpent);
        private static readonly int[] ShopPrices = { 5, 7, 3, 6 };
        // An item's price in 호감도: 2.5 per coin, rounded up (4 coins = 10 호감도).
        private const float GoodwillPerCoin = 2.5f;
        private static int GoodwillPrice(int item) => Mathf.CeilToInt(ShopPrices[item] * GoodwillPerCoin);
        private bool HasBaitDish => progress.baitDishes > 0;

        private void BuyVillageItem(int item, bool withGoodwill = false)
        {
            bool owned = (progress.purchases & (1 << item)) != 0;
            bool affordable = withGoodwill ? Goodwill >= GoodwillPrice(item) : Coins >= ShopPrices[item];
            if (!affordable || (item != 2 && item != 3 && owned) || (item == 2 && progress.pets == 0)) return;
            if (withGoodwill) progress.goodwillSpent += GoodwillPrice(item);
            else progress.coinsSpent += ShopPrices[item];
            if (item == 2) progress.treats++;
            else if (item == 3) progress.baitDishes++;
            else progress.purchases |= 1 << item;
            Save();
        }

        private void FeedCompanion() => FeedPet(progress.activePet);

        private bool OwnsScarf => (progress.purchases & 1) != 0;
        private bool OwnsPlanter => (progress.purchases & 2) != 0;

        private void ToggleScarf()
        {
            if (!OwnsScarf) return;
            progress.scarfEquipped = !progress.scarfEquipped;
            ApplyScarf();
            Save();
        }

        private void ApplyScarf()
        {
            if (hero.Find("스카프") is Transform scarf &&
                scarf.TryGetComponent(out Renderer renderer))
            {
                var tint = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(tint);
                Color color = OwnsScarf && progress.scarfEquipped ? C("#C46B83") : renderer.sharedMaterial.color;
                tint.SetColor("_BaseColor",color);
                renderer.SetPropertyBlock(tint);
            }
        }

        private RoomSpot RoomSpotHere(RoomSpotKind kind)
        {
            foreach (RoomSpot spot in roomSpots)
                if (spot != null && spot.kind == kind) return spot;
            return null;
        }

        private RoomSpot RoomSpotIn(Room target, RoomSpotKind kind)
        {
            if (!HasLayout) return null;
            foreach (RoomSpot spot in layouts[(int)target].root.GetComponentsInChildren<RoomSpot>(true))
                if (spot.kind == kind) return spot;
            return null;
        }

        // Where a break-in starts and where a caught thief is sent back to: the scene's vent spot,
        // else the old fixed spot by the side wall.
        private Vector3 VentPoint(Room target)
        {
            if (RoomSpotIn(target, RoomSpotKind.Vent) is RoomSpot vent) return vent.transform.position;
            Vector3 local = new(target == Room.Baguette ? 5.9f : -5.9f,0,-2.2f);
            return HasLayout ? layouts[(int)target].root.TransformPoint(local) : Vector3.Scale(local, InteriorScales[(int)target]);
        }

        // 비밀정원 is entered through the tower window, 그믐화덕 through the vent behind the bookshelf.
        private string SneakWay => room == Room.Dessert ? "창문" : "책장";

        // Break-in props placed in the scene only appear while sneaking in.
        private void ShowMissionProps()
        {
            foreach (RoomSpot spot in roomSpots)
            {
                if (spot == null) continue;
                // The vent spot stays: the inside window/bookshelf may sit under it.
                bool visible = spot.kind switch
                {
                    RoomSpotKind.Vent => true,
                    RoomSpotKind.Patrol => OnMission,
                    RoomSpotKind.TrashBin => OnMission && !progress.evidenceDisposed,
                    RoomSpotKind.SampleTray => OnMission && !progress.sampleStolen,
                    _ => spot.gameObject.activeSelf
                };
                spot.gameObject.SetActive(visible);
            }
        }

        private void BuildHomeStorage()
        {
            if (RoomSpotHere(RoomSpotKind.Storage) is RoomSpot storage)
            {
                spots.Add(new Spot(storage.transform.position,"꾸미기 수납장",() => mode = ScreenMode.Storage,0));
                return;
            }
            Vector3 location = RoomLocal(roomMin.x + .55f, .25f);
            var cabinet = Box("꾸미기 수납장",location+Vector3.up*.62f,new(.85f,1.24f,1.27f),Wood);
            TrackRoomProp(cabinet);
            TrackRoomProp(Box("수납장 손잡이",location+new Vector3(.45f,.65f,0),new(.13f,.16f,.24f),Gold));
            Bounds bounds = cabinet.GetComponent<Renderer>().bounds;
            obstacles.Add(Rect.MinMaxRect(bounds.min.x,bounds.min.z,bounds.max.x,bounds.max.z));
            spots.Add(new Spot(area.TransformPoint(location+Vector3.right*.85f),"꾸미기 수납장",() => mode = ScreenMode.Storage,0));
        }

        private void ToggleHomeDecoration()
        {
            if (room != Room.Home || !OwnsPlanter) return;
            progress.planterPlaced = !progress.planterPlaced;
            ApplyHomeDecoration();
            Save();
        }

        private void ApplyHomeDecoration()
        {
            bool visible = OwnsPlanter && progress.planterPlaced;
            if (homePlanter == null) homePlanter = RoomSpotHere(RoomSpotKind.Planter)?.transform;
            if (homePlanter == null && visible)
            {
                homePlanter = new GameObject("구매한 꽃화분").transform;
                homePlanter.SetParent(roomProps,false);
                homePlanter.localPosition = RoomLocal(roomMin.x + 1.6f, roomMax.y - 2.05f);
                Primitive(PrimitiveType.Cylinder,"화분",Vector3.up*.23f,new(.52f,.23f,.52f),Wood,homePlanter);
                Primitive(PrimitiveType.Sphere,"꽃잎",Vector3.up*.56f,new(.52f,.39f,.51f),Rose,homePlanter);
            }
            if (homePlanter != null) homePlanter.gameObject.SetActive(visible);
        }

        private VillageSpot SceneSpot(VillageSpotKind kind, int index)
        {
            foreach (VillageSpot spot in villageSpots)
                if (spot != null && spot.kind == kind && spot.index == index) return spot;
            return null;
        }

        private VillageSpot SecretEntrance(Room destination) =>
            SceneSpot(VillageSpotKind.SecretEntrance, destination == Room.Dessert ? 1 : 0);

        private Vector3 PassageOutside(Room destination)
        {
            if (SecretEntrance(destination) is VillageSpot entrance)
                // 비밀정원은 진입 순간 저장한 탑 창문 좌표로 돌아간다.
                return destination == Room.Dessert && hasSecretGardenReturnPoint
                    ? secretGardenReturnPoint
                    : entrance.ExitPosition;
            int index = destination == Room.Dessert ? 1 : 0;
            int shop = (int)destination - 1;
            return BackDoor(shop) + HiddenPassages[index] - (Shops[shop] + Vector3.forward * 2.5f);
        }

        private StoreDoor DoorFor(int shop)
        {
            Transform point = DoorAnchor(shop, Interaction.FrontDoor);
            return point != null && point.parent != null ? point.parent.GetComponentInChildren<StoreDoor>() : null;
        }

        // Pressing E at a shop swings its door open, then steps inside.
        private void EnterThroughDoor(int shop)
        {
            StoreDoor door = DoorFor(shop);
            DoorSound(true);
            if (door == null) { Visit(shop, false); return; }
            door.Open(FrontDoor(shop));
            DoorTransition(DoorOpenSeconds, () =>
            {
                door.Close();
                Visit(shop, false);
            });
        }

        private static System.Collections.IEnumerator AfterSeconds(float seconds, Action action)
        {
            yield return new WaitForSecondsRealtime(seconds);
            action();
        }

        // Going through a door or passage: while it swings open the light past it fills the screen
        // (a warm cream wash), the player steps through at its brightest, and the new place fades in.
        private const float TransitionOut = .35f, TransitionIn = .45f;
        private static readonly Color TransitionTint = new(1f, .96f, .86f);
        private float transitionAlpha;

        private void DoorTransition(float openSeconds, Action atBrightest)
        {
            float start = Mathf.Max(0, openSeconds - TransitionOut + .1f);
            caughtUntil = Now + start + TransitionOut + TransitionIn;
            StartCoroutine(AfterSeconds(start, () => StartCoroutine(Transition(atBrightest))));
        }

        private System.Collections.IEnumerator Transition(Action atBrightest)
        {
            for (float t = 0; t < TransitionOut; t += Time.unscaledDeltaTime)
            {
                transitionAlpha = Mathf.SmoothStep(0, 1, t / TransitionOut);
                yield return null;
            }
            transitionAlpha = 1;
            atBrightest();
            yield return null;
            for (float t = 0; t < TransitionIn; t += Time.unscaledDeltaTime)
            {
                transitionAlpha = 1 - Mathf.SmoothStep(0, 1, t / TransitionIn);
                yield return null;
            }
            transitionAlpha = 0;
        }

        private void DrawTransition()
        {
            if (transitionAlpha <= 0) return;
            Matrix4x4 matrix = GUI.matrix;
            Color color = GUI.color;
            GUI.matrix = Matrix4x4.identity;
            GUI.color = new Color(TransitionTint.r, TransitionTint.g, TransitionTint.b, transitionAlpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.matrix = matrix;
        }

        // 그믐화덕's bookshelf slides aside; 비밀정원 is entered through the tower window at the top of the stairs.
        private void SneakIn(VillageSpot entrance, Room destination)
        {
            // Enter() 전, 플레이어가 창문 앞 계단 위에 서 있던 발 위치를 보존한다.
            // (창문 스팟 자체는 탑 벽 안쪽/공중이라 그 아래로 지면을 찾으면 계단 밑 땅에 떨어진다.)
            if (destination == Room.Dessert)
            {
                secretGardenReturnPoint = hero.position;
                hasSecretGardenReturnPoint = true;
            }
            DoorSound(false);
            entrance.Open();
            Vector3 facing = Flat(entrance.transform.forward);
            if (facing.sqrMagnitude > .01f) hero.rotation = Quaternion.LookRotation(facing);
            float wait = entrance.HasMotion ? entrance.openSeconds + .15f : .35f;
            DoorTransition(wait, () =>
            {
                entrance.Close();
                progress.publicVisit = false;
                Enter(destination,VentPoint(destination));
                // The inside half of the entrance closes behind the player too.
                if (InsidePassage() is VillageSpot inside)
                {
                    inside.SnapOpen();
                    inside.Close();
                }
            });
        }

        private VillageSpot InsidePassage() => RoomSpotHere(RoomSpotKind.Vent)?.passage;

        // Leaving a break-in the way the player came: the inside door opens first.
        private void SneakOut()
        {
            DoorSound(false);
            if (InsidePassage() is not VillageSpot inside || !inside.HasMotion) { Exit(true); return; }
            inside.Open();
            DoorTransition(inside.openSeconds + .15f, () => Exit(true));
        }

        private void SpawnHiddenEntrance()
        {
            if (Finished || Current.Kitchen is not (Room.Baguette or Room.Dessert)) return;
            Room destination = Current.Kitchen;
            if (SecretEntrance(destination) is VillageSpot entrance)
            {
                string label = destination == Room.Baguette ? "책장 밀어 열기" : "창문으로 몰래 들어가기";
                spots.Add(new Spot(entrance.transform.position,label,() => SneakIn(entrance,destination),0));
                return;
            }
            Vector3 position = PassageOutside(destination);
            float side = destination == Room.Baguette ? 1 : -1;
            TrackRoomProp(Box("벽 아래 환기구",position + new Vector3(-side*.48f,.43f,0),
                new(.14f,.68f,.7f),Wood));
            TrackRoomProp(Box("쌓인 자루",position + new Vector3(-side*.29f,.29f,-.61f),
                new(.52f,.58f,.56f),C("#CEAB79")));
            spots.Add(new Spot(position,"좁은 틈으로 들어가기",() =>
            {
                progress.publicVisit = false;
                Enter(destination,VentPoint(destination));
            },0));
        }

        // Vent, bin, sample tray and the second guard come from RoomSpots when the room has them.
        private void SetupInfiltration()
        {
            scolding = false;
            Vector3 exit = new(room == Room.Baguette ? 5.9f : -5.9f,0,-2.2f);
            if (RoomSpotHere(RoomSpotKind.Vent) == null)
                TrackRoomProp(Box("실내 환기구",new Vector3(Mathf.Sign(exit.x)*6.7f,.43f,exit.z),new(.12f,.68f,.7f),Wood));
            spots.Add(new Spot(Entrance,Josa(SneakWay,"으로","로") + " 빠져나가기",SneakOut,0));
            Vector3[] clues = { new(-4.5f,0,1.1f), new(4.85f,0,-2.5f), new(-.9f,0,4.1f) };
            // The note visuals and pickup points are authored in the scene as Paper.prefab anchors.
            // Do not create runtime Cube stand-ins here: BindLayout already registers the pickup
            // interaction and toggles each authored paper according to clue progress.
            GameObject[] cluePapers = new GameObject[RequiredClues];
            if (HasLayout && layouts[(int)room]?.anchors != null)
                foreach (Anchor anchor in layouts[(int)room].anchors)
                    if (anchor.interaction == Interaction.Clue && anchor.argument >= 0 &&
                        anchor.argument < cluePapers.Length)
                        cluePapers[anchor.argument] = anchor.prop;
            // If the Garden layout has no authored siren spots, create one per note so its alarm
            // / silence / chase sequence is identical to the Grime Oven's.
            bool hasSceneSiren = false;
            foreach (RoomSpot existingSpot in roomSpots)
                if (existingSpot != null && existingSpot.kind == RoomSpotKind.Siren) { hasSceneSiren = true; break; }
            if (room == Room.Dessert && !hasSceneSiren)
            {
                var generated = new List<RoomSpot>();
                for (int i = 0; i < cluePapers.Length; i++)
                {
                    if (cluePapers[i] == null) continue;
                    Vector3 bellPosition = clues[i] + new Vector3(.72f,.52f,.25f);
                    GameObject bell = Primitive(PrimitiveType.Cylinder, "사이렌", bellPosition, new(.28f,.5f,.28f), C("#D9A45E"));
                    TrackRoomProp(bell);
                    RoomSpot siren = bell.AddComponent<RoomSpot>();
                    siren.kind = RoomSpotKind.Siren;
                    siren.clue = cluePapers[i];
                    generated.Add(siren);
                }
                if (generated.Count > 0)
                {
                    RoomSpot[] combined = new RoomSpot[roomSpots.Length + generated.Count];
                    Array.Copy(roomSpots, combined, roomSpots.Length);
                    generated.CopyTo(combined, roomSpots.Length);
                    roomSpots = combined;
                }
            }

            // Reaching a bell before its note lets the thief switch it off; the note can then be taken quietly.
            if (ClueCount() < RequiredClues)
                foreach (RoomSpot spot in roomSpots)
                {
                    if (spot == null || spot.kind != RoomSpotKind.Siren || !spot.gameObject.activeInHierarchy) continue;
                    // A bell whose own note is already gone has nothing left to guard.
                    if (spot.clue != null && !spot.clue.activeSelf) continue;
                    RoomSpot siren = spot;
                    Vector3 bell = siren.transform.position;
                    bell.y = area.position.y;
                    AddStealthTask(bell,"사이렌 끄기",() => true,"",() =>
                    {
                        silencedSirens.Add(siren);
                        Sfx("siren_off");
                        StartCoroutine(SilenceMotion(siren.transform));
                        Notify("딸깍. 사이렌을 몰래 꺼 뒀어요.");
                    }, hold: SirenHoldSeconds);
                }
            if (!progress.evidenceDisposed)
            {
                Vector3 bin;
                Transform lid = null;
                if (RoomSpotHere(RoomSpotKind.TrashBin) is RoomSpot sceneBin) { bin = sceneBin.transform.position; lid = sceneBin.movingPart; }
                else
                {
                    Vector3 local = room == Room.Baguette ? new(-5.6f,0,2.12f) : new(5.6f,0,.9f);
                    TrackRoomProp(Primitive(PrimitiveType.Cylinder,"휴지통",local + Vector3.up*.38f,new(.55f,.38f,.55f),C("#777869")));
                    bin = area.TransformPoint(local);
                }
                AddStealthTask(bin,"휴지통",() => ClueCount() == RequiredClues,
                    "버릴 게 아직 없어요.",() =>
                    {
                        progress.evidenceDisposed = true;
                        progress.sampleAttempted = false;
                        Notify("주머니 속 쪽지를 몰래 버렸어요.");
                        Save();
                    }, () => WobbleLid(lid));
            }
            if (!progress.sampleStolen)
            {
                Vector3 tray;
                GameObject sample;
                if (RoomSpotHere(RoomSpotKind.SampleTray) is RoomSpot sceneTray)
                {
                    tray = sceneTray.transform.position;
                    sample = FindIn(sceneTray.transform, "시식용 빵")?.gameObject ?? sceneTray.gameObject;
                    sample.SetActive(true);
                }
                else
                {
                    Vector3 local = room == Room.Baguette ? new(1.9f,0,3.3f) : new(-5.55f,0,2.35f);
                    TrackRoomProp(Box("시식용 빵 받침",local+Vector3.up*.43f,new(.69f,.85f,.65f),Wood));
                    sample = Primitive(PrimitiveType.Sphere,"시식용 빵",local+Vector3.up*.96f,new(.53f,.25f,.38f),Gold);
                    TrackRoomProp(sample);
                    tray = area.TransformPoint(local);
                }
                AddStealthTask(tray,"시식용 빵 훔치기",() => true,"",() =>
                    {
                        progress.sampleStolen = true;
                        progress.sampleAttempted = true;
                        sample.SetActive(false);
                        // Holding the owner's notes while stealing gives the thief away.
                        if (ClueCount() > 0 && !progress.evidenceDisposed) StartScolding();
                        else Notify("시식용 빵을 챙겼어요.");
                    });
            }
            if (room == Room.Baguette) return;
            if (RoomSpotHere(RoomSpotKind.Patrol) is RoomSpot patroller && patroller.route != null && patroller.route.Length >= 2)
            {
                var points = new List<Vector3>();
                foreach (Transform point in patroller.route)
                    if (point != null) points.Add(Flat(point.position));
                if (points.Count >= 2)
                {
                    watches[1].Body = patroller.transform;
                    watches[1].Route = points.ToArray();
                    AddCreatureBody(patroller.transform);
                    MakeMover(patroller.transform);
                    ResetWatch(watches[1],1);
                    return;
                }
            }
            Vector3[] route =
            {
                new(5.65f,0,-3.65f), new(5.65f,0,.5f), new(2.05f,0,.5f), new(2.05f,0,-3.65f)
            };
            for (int i = 0; i < route.Length; i++) route[i] = area.TransformPoint(route[i]);
            watches[1].Body = Creature("순찰 직원 · 따끔이",
                Accents[(int)room-1],C("#C9A5A6"),roomProps);
            watches[1].Route = route;
            MakeMover(watches[1].Body);
            ResetWatch(watches[1],1);
        }

        private static Transform FindIn(Transform root, string label)
        {
            foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
                if (part.name == label) return part;
            return null;
        }

        private void AddStealthTask(Vector3 position, string label, Func<bool> ready, string hint, Action complete, Action pressed = null, float hold = 0)
        {
            Spot spot = null;
            spot = new Spot(position,label,() =>
            {
                pressed?.Invoke();
                if (!ready()) { Notify(hint); return; }
                spots.Remove(spot);
                complete();
                Save();
            },0) { HoldSeconds = hold };
            spots.Add(spot);
        }

        private Coroutine lidWobble;

        private void WobbleLid(Transform lid)
        {
            if (lid == null) return;
            Sfx("bin_lid", .7f);
            if (lidWobble != null) StopCoroutine(lidWobble);
            lidWobble = StartCoroutine(LidWobbleMotion(lid, Quaternion.identity));
        }

        // A swing lid rocks back and forth around its hinge and settles.
        private static System.Collections.IEnumerator LidWobbleMotion(Transform lid, Quaternion rest)
        {
            const float seconds = 1.1f, swing = 22f, swingsPerSecond = 2.6f;
            for (float t = 0; t < seconds && lid != null; t += Time.deltaTime)
            {
                float angle = swing * Mathf.Exp(-t * 3.2f) * Mathf.Sin(t * swingsPerSecond * Mathf.PI * 2);
                lid.localRotation = rest * Quaternion.AngleAxis(angle, Vector3.right);
                yield return null;
            }
            if (lid != null) lid.localRotation = rest;
        }

        private void AddTemporarySpot(Vector3 position, string label, Action action)
        {
            Spot spot = null;
            spot = new Spot(position,label,() => { spots.Remove(spot); action(); },0);
            spots.Add(spot);
        }

        private void SpawnErrandFind()
        {
            // Lost items placed in the scene stay hidden until their errand comes up.
            foreach (VillageSpot spot in villageSpots)
                if (spot != null && spot.kind == VillageSpotKind.LostItem) spot.gameObject.SetActive(false);
            int index = progress.errand - 1;
            if (index < 0 || index >= Errands.Length || (progress.finds & (1 << index)) != 0) return;
            if (SceneSpot(VillageSpotKind.LostItem, index) is VillageSpot lost)
            {
                lost.gameObject.SetActive(true);
                AddTemporarySpot(lost.transform.position,"분실물 줍기",() =>
                {
                    progress.finds |= 1 << index;
                    lost.gameObject.SetActive(false);
                    Save();
                    Notify("찾았어요! 광장 게시판에 돌려줘요.");
                });
                return;
            }
            Vector3 position = (villagePlazaLayout ? PlazaErrandLocations : ErrandLocations)[index];
            GameObject item = Box(Errands[index],position + Vector3.up*.22f,new(.54f,.38f,.47f),Accents[index]);
            TrackRoomProp(item);
            AddTemporarySpot(position,"분실물 줍기",() =>
            {
                progress.finds |= 1 << index;
                item.SetActive(false);
                Save();
                Notify("찾았어요! 광장 게시판에 돌려줘요.");
            });
        }

        private void AdvanceVillageErrand()
        {
            if (!CanAdvanceErrand) return;
            progress.errand++;
            // Skip the chair errand when the scene has no fallen chairs.
            if (progress.errand == ChairErrand && ChairCount == 0) progress.errand++;
            Save();
            if (progress.errand == ErrandsDone) Notify("게시판 의뢰를 모두 해결했어요! 마을이 고마워해요.");
            else if (progress.errand == ChairErrand) { SpawnFallenChairs(); Notify("광장에 쓰러진 의자를 세워 주세요."); }
            else SpawnErrandFind();
        }

        private void SpawnCompanion()
        {
            if (companion != null || room != Room.Village || progress.activePet < 0) return;
            companion = PlantFriend(PetName, progress.activePet, roomProps);
            // The visuals go under one child that hops while the pet walks; the body capsule stays on the root.
            companionHop = new GameObject("통통").transform;
            companionHop.SetParent(companion, false);
            for (int i = companion.childCount - 1; i >= 0; i--)
                if (companion.GetChild(i) != companionHop) companion.GetChild(i).SetParent(companionHop, false);
            companionHopPhase = 0;
            MakeMover(companion);
            companion.localScale = Vector3.one * .42f;
            companion.position = BesideHero();
        }

        // Just behind the player, standing on whatever ground is there (the village has hills).
        private Vector3 BesideHero()
        {
            Vector3 p = hero.position - hero.forward * 1.2f;
            p.y = GroundHeight(p, hero.position.y);
            return p;
        }

        private void AdoptPet(int kind, string name)
        {
            progress.pets |= 1 << kind;
            progress.petNames[kind] = name;
            progress.petFullness[kind] = 100;
            progress.petBond[kind] = Mathf.Max(progress.petBond[kind], PetBondStart);
            Vector3 position = BesideHero();
            VillageWalker wild = walkers.Find(walker => walker.Animal && walker.Index == kind);
            if (wild != null)
            {
                position = wild.Body.position;
                walkers.Remove(wild);
                spots.Remove(wild.Spot);
                if (wild.Body.GetComponent<VillageSpot>() != null) wild.Body.gameObject.SetActive(false);
                else Destroy(wild.Body.gameObject);
            }
            SetActivePet(kind);
            if (companion != null) companion.position = position;
            Save();
            Notify(Josa(name, "과", "와") + " 함께 산책해요!");
        }

        private void SetActivePet(int kind)
        {
            progress.activePet = kind;
            if (companion != null) Destroy(companion.gameObject);
            companion = null;
            SpawnCompanion();
        }

        private void UpdateCompanion(float dt)
        {
            if (progress.activePet < 0) return;
            float before = progress.petFullness[progress.activePet];
            float fullness = progress.petFullness[progress.activePet] = Mathf.Max(0, before - FullnessLossPerSecond * dt);
            if (before >= HungryLevel && fullness < HungryLevel)
                Notify(Josa(PetName, "이", "가") + " 배고파 보여요. 가방(Tab)에서 밥을 줘요.");
            if (companion == null) return;
            Vector3 direction = Flat(hero.position - companion.position);
            // A starving pet sits down and waits to be fed.
            if (direction.sqrMagnitude <= 1.5f || fullness <= 0) { CompanionHop(false, dt); return; }
            companion.rotation = Quaternion.LookRotation(direction);
            if (direction.sqrMagnitude > 49 && fullness >= HungryLevel)
            {
                companion.position = BesideHero();
                return;
            }
            float speed = fullness < HungryLevel ? 2.2f : 5.3f;
            Vector3 from = companion.position;
            companion.position = WalkerStep(from, direction.normalized * (speed * dt), .15f);
            CompanionHop((companion.position - from).sqrMagnitude > 1e-6f, dt, fullness < HungryLevel);
        }

        // Boing, boing: while the pet walks it bounces in little hops (squashing as it lands, stretching as it
        // leaves the ground); standing still, it finishes the hop it is in and settles.
        private Transform companionHop;
        private float companionHopPhase;
        private const float HopHeight = .55f, HopsPerSecond = 3.4f;

        private void CompanionHop(bool moving, float dt, bool tired = false)
        {
            if (companionHop == null) return;
            if (moving || companionHopPhase % 1 > .02f)
            {
                companionHopPhase += dt * (tired ? HopsPerSecond * .6f : HopsPerSecond);
                if (!moving && companionHopPhase % 1 < dt * HopsPerSecond) companionHopPhase = Mathf.Floor(companionHopPhase);
            }
            float t = companionHopPhase % 1;
            // Height in the root's (scaled) space; the squash is strongest at the ground.
            float lift = Mathf.Sin(t * Mathf.PI) * HopHeight * (tired ? .5f : 1);
            float squash = Mathf.Cos(t * Mathf.PI * 2) * .09f * (moving ? 1 : 0);
            companionHop.localPosition = new Vector3(0, lift, 0);
            companionHop.localScale = new Vector3(1 + squash * .6f, 1 - squash, 1 + squash * .6f);
        }

        private void FeedPet(int kind)
        {
            if (kind < 0 || (progress.pets & (1 << kind)) == 0) return;
            if (progress.treats <= 0)
            {
                Notify("덜컹상회에서 펫 간식을 사 주세요.");
                return;
            }
            progress.treats--;
            progress.treatsFed++;
            progress.petFullness[kind] = Mathf.Min(100, progress.petFullness[kind] + 45);
            // Each treat: 애정도 +10%; every 10% gained makes the village like the bakery a little more.
            int bond = Mathf.Min(100, progress.petBond[kind] + PetBondPerTreat);
            bool closer = bond > progress.petBond[kind];
            progress.petBond[kind] = bond;
            if (closer) progress.goodwill++;
            Save();
            Notify(Josa(progress.petNames[kind], "이", "가") + " 펫 간식을 맛있게 먹었어요!" +
                (closer ? $" 애정도 {bond}% · 마을 호감도 +1" : ""));
        }

        private Vector3 VaryBakerPosition(Transform baker)
        {
            if (!bakerHomes.TryGetValue(baker, out Vector3 home))
                bakerHomes[baker] = home = baker.localPosition;
            int variation = (shopVisits[(int)room] - 1 + progress.quest) % 3;
            // Offsets were tuned for the original 13.5 x 10.7 room; shrink them with the room.
            Vector3 shift = variation == 0 ? Vector3.zero : variation == 1 ? new Vector3(-1.7f,0,-2.2f) : new Vector3(2.8f,0,1.55f);
            Vector3 fit = RoomLocal(roomMax.x / 6.77f, roomMax.y / 5.34f);
            baker.localPosition = home + new Vector3(shift.x * fit.x, 0, shift.z * fit.z);
            return baker.position;
        }

        private void BuildInterior()
        {
            Color accent = Accents[(int)room - 1];
            Box("바닥", new(0,-.2f,0), new(14,.38f,11), C("#D6AE8F"));
            for (int i = -6; i < 7; i++)
                for (int j = -5; j < 5; j++)
                    if ((i+j)%2 == 0)
                        Box("바닥 타일", new(i,-.006f,j+.5f), new(.98f,.02f,.98f), C("#E2BE9F"));
            Box("뒷벽", new(0,1.42f,5.45f), new(14,2.85f,.22f), Cream);
            Box("왼쪽 벽", new(-6.88f,1,0), new(.22f,2,10.9f), Cream);
            Box("벽 띠", new(0,.43f,5.31f), new(14,.86f,.1f), accent);
            for (int i = -1; i <= 1; i++)
                Box("창문", new(i*3.45f,1.7f,5.28f), new(1.8f,1.35f,.1f), C("#A4C8C9"));
            bench = Box("작업대", Table + Vector3.up*.55f, new(2.25f,1.1f,1.25f), Wood, true).transform;
            Box("작업대 상판", Table + Vector3.up*1.12f, new(2.4f,.16f,1.36f), Cream).transform.SetParent(bench, true);
            Primitive(PrimitiveType.Cylinder, "반죽 그릇", Table + Vector3.up*1.27f, new(.54f,.08f,.54f), accent)
                .transform.SetParent(bench, true);
            Box("오븐", new(5.2f,1,4.65f), new(1.8f,2,1.2f), accent, true);
            Box("오븐 창", new(5.2f,1.13f,4.02f), new(1.2f,.61f,.1f), Ink);
            Transform mat = Box("문 앞 매트", new(0,.015f,-4.85f), new(2.2f,.04f,.8f), accent).transform;
            EncloseInterior(area);

            if (!OnMission || recording != null)
                AddSpot(new Vector3(0,0,-4.85f), "마을로 나가기", Interaction.Exit, () => Exit(false), parent: mat);
            if (recording != null) recording.spawn = Marker("입장 · 체크포인트", new Vector3(0,0,-4.4f), mat);
            AddSpot(Table + new Vector3(0,0,-1), "작업대", Interaction.Workbench, UseBench, parent: bench);
            if (Infiltration) { BuildInfiltration(); return; }
            if (room == Room.Home)
            {
                Vector3 book = new(-2.45f,0,1.9f);
                Transform stand = Box("도감 받침", book + Vector3.up*.43f, new(1.25f,.85f,.8f), Wood, true).transform;
                Box("레시피 도감", book + Vector3.up*.92f, new(.72f,.14f,.5f), accent).transform.SetParent(stand, true);
                practiceBench = stand;
                AddSpot(book + Vector3.back*.65f, "연습테이블", Interaction.Book, UsePracticeBench, parent: stand);
                if (Finished) MakeResultModel(7);
                return;
            }
            Vector3 baker = new(-2.6f,0,1.5f);
            string name = room == Room.Bread ? "몽실" : "라떼";
            Transform bakerModel = Creature(name, accent, Cream, area);
            bakerModel.position = baker;
            AddSpot(Application.isPlaying ? VaryBakerPosition(bakerModel) : baker, Josa(name,"과","와") + " 이야기", Interaction.Baker, TalkBaker, parent: bakerModel);
        }

        private void EncloseInterior(Transform interior)
        {
            if (interior.Find("천장") != null) return;
            Transform left = interior.Find("왼쪽 벽");
            Material wall = left.GetComponent<Renderer>().sharedMaterial;
            Material door = interior.Find("문 앞 매트").GetComponent<Renderer>().sharedMaterial;
            left.localPosition = new Vector3(-6.88f,1.42f,0);
            left.localScale = new Vector3(.22f,2.85f,11);
            AddInteriorPanel(interior, "오른쪽 벽", new(6.88f,1.42f,0), new(.22f,2.85f,11), wall);
            AddInteriorPanel(interior, "앞벽", new(0,1.42f,-5.45f), new(14,2.85f,.22f), wall);
            AddInteriorPanel(interior, "출입문", new(0,1.05f,-5.28f), new(1.55f,2.1f,.12f), door);
            AddInteriorPanel(interior, "문손잡이", new(.48f,1,-5.19f), new(.11f,.11f,.09f), wall);
            Renderer ceiling = AddInteriorPanel(interior, "천장", new(0,2.94f,0), new(14,.2f,11), wall);
            ceiling.shadowCastingMode = ShadowCastingMode.Off;
            var fill = new GameObject("실내 조명").AddComponent<Light>();
            fill.transform.SetParent(interior, false);
            fill.transform.localPosition = new Vector3(0,2.55f,0);
            fill.type = LightType.Point;
            fill.color = C("#FFF0DA");
            fill.range = 12;
            fill.intensity = 1.15f;
        }

        private static Renderer AddInteriorPanel(Transform interior, string label, Vector3 position, Vector3 size, Material material)
        {
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = label;
            panel.transform.SetParent(interior, false);
            panel.transform.localPosition = position;
            panel.transform.localScale = size;
            Collider collider = panel.GetComponent<Collider>();
            collider.enabled = false;
            if (Application.isPlaying) Destroy(collider);
            else DestroyImmediate(collider);
            Renderer renderer = panel.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        private void BuildInfiltration()
        {
            Vector3[] shelves = room == Room.Baguette
                ? new[] { new Vector3(-2,0,0), new Vector3(1.8f,0,2.4f) }
                : new[] { new Vector3(-3,0,-1), new Vector3(.5f,0,1.7f), new Vector3(-3.6f,0,3.5f) };
            foreach (Vector3 shelf in shelves)
            {
                Box("밀가루 선반", shelf + Vector3.up*.68f, new(2,1.36f,.85f), Wood, true);
                Box("선반 상판", shelf + Vector3.up*1.37f, new(2.12f,.09f,.95f), Cream);
            }
            // Three hide points: the Baguette shop uses cupboards; the Secret Garden uses guest chairs.
            foreach (Vector3 hideout in new[] { new Vector3(-5.7f,0,-3.3f), new Vector3(5.7f,0,-3.3f), new Vector3(-5.6f,0,3.6f) })
            {
                if (room == Room.Dessert)
                {
                    TrackRoomProp(Box("손님용 의자 좌판", hideout + Vector3.up*.48f, new(.82f,.14f,.72f), C("#B88759")));
                    TrackRoomProp(Box("손님용 의자 등받이", hideout + new Vector3(0,.92f,.28f), new(.82f,.78f,.13f), C("#A8754A")));
                    for (int leg = 0; leg < 4; leg++)
                    {
                        float x = (leg % 2 == 0 ? -.31f : .31f);
                        float z = (leg < 2 ? -.25f : .25f);
                        TrackRoomProp(Box("손님용 의자 다리", hideout + new Vector3(x,.22f,z), new(.1f,.44f,.1f), C("#93613E")));
                    }
                    AddSpot(hideout + Vector3.back*.72f, "의자에 앉아 손님인 척하기", Interaction.Hide, ToggleHide);
                }
                else
                {
                    Transform cupboard = Box("숨는 바구니", hideout + Vector3.up*.85f, new(1.15f,1.7f,.72f), Accents[(int)room - 1], true).transform;
                    AddSpot(hideout + Vector3.back*.55f, "바구니에 숨기", Interaction.Hide, ToggleHide, parent: cupboard);
                }
            }
            patrol = room == Room.Baguette
                ? new[] { new Vector3(-4,0,4.35f), new Vector3(.45f,0,4.35f), new Vector3(.45f,0,-2.6f), new Vector3(-4,0,-2.6f) }
                : new[] { new Vector3(-1.65f,0,4.4f), new Vector3(2.45f,0,4.4f), new Vector3(2.45f,0,-1.1f), new Vector3(-1.65f,0,-1.1f) };
            guard = Creature(room == Room.Baguette ? "애옹" : "로지", Accents[(int)room-1], Cream, area);
            ResetGuard();
            if (recording != null)
            {
                recording.patroller = guard;
                Transform route = Marker("순찰 경로", Vector3.zero);
                recording.patrolRoute = new Transform[patrol.Length];
                for (int i = 0; i < patrol.Length; i++)
                    recording.patrolRoute[i] = Marker($"지점 {i + 1}", patrol[i], route);
            }
        }

        // 비밀정원 hides the thief as a seated guest; the other shops use baskets.
        private string HideLabel => room == Room.Dessert ? "의자에 앉아 손님인 척하기" : "바구니에 숨기";

        private Vector3 standBeforeSitting;
        // How far the seated pose's hip joints sit above the player's feet point (Pose_Sit at the player's scale).
        private const float SeatedHipHeight = .36f;

        // The furniture a hide point sits under (a guest chair, a basket), found from the point's position.
        private Transform HideFurniture(Vector3 point)
        {
            if (HasLayout)
                foreach (Anchor anchor in layouts[(int)room].anchors)
                    if (anchor.interaction == Interaction.Hide && anchor.point != null && (anchor.point.position - point).sqrMagnitude < .01f)
                        return anchor.point.parent;
            return null;
        }

        // Lowers the thief into the basket of this hide point so only the face shows over the rim,
        // turned toward where they climbed in from.
        private bool PeekFrom(Vector3 point)
        {
            Collider basket = HideFurniture(point)?.GetComponentInChildren<Collider>();
            if (basket == null) return false;
            Bounds b = basket.bounds;
            float neck = heroAnimator != null && heroAnimator.GetBoneTransform(HumanBodyBones.Head) is Transform head
                ? head.position.y - hero.position.y : 1.1f;
            hero.position = new Vector3(b.center.x, b.max.y - neck + .08f, b.center.z);
            Vector3 facing = Flat(standBeforeSitting - b.center);
            if (facing.sqrMagnitude > .001f) hero.rotation = Quaternion.LookRotation(facing);
            return true;
        }

        // Sits the thief on the chair whose hide point this is: on its seat, facing the way the chair faces
        // (the chair model's +Z points out from the backrest).
        // How far the seat reaches from its middle toward its front. A turned chair's world bounds are larger than
        // the seat, so a box collider is measured along its own axes.
        private static float HalfDepth(Collider seat, Bounds b, Vector3 facing)
        {
            if (seat is BoxCollider box)
            {
                Transform t = box.transform;
                Vector3 half = Vector3.Scale(box.size * .5f, t.lossyScale);
                return Mathf.Abs(Vector3.Dot(facing, t.right)) * Mathf.Abs(half.x) + Mathf.Abs(Vector3.Dot(facing, t.up)) * Mathf.Abs(half.y)
                    + Mathf.Abs(Vector3.Dot(facing, t.forward)) * Mathf.Abs(half.z);
            }
            return Mathf.Min(b.extents.x, b.extents.z);
        }

        // Hip to knee of the player's rig (world units), for seating her at the right depth.
        private float ThighLength()
        {
            Animator animator = hero.GetComponentInChildren<Animator>();
            Transform hip = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg) : null;
            Transform knee = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg) : null;
            return hip != null && knee != null ? Vector3.Distance(hip.position, knee.position) : .22f;
        }

        private void SitOn(Vector3 point)
        {
            Transform chair = HideFurniture(point);
            Collider seat = chair != null ? chair.GetComponentInChildren<Collider>() : null;
            if (seat == null) { hero.position = point; return; }
            Bounds b = seat.bounds;
            float top = Mathf.Min(b.max.y, GroundHeight(point, point.y) + .75f);
            Vector3 facing = Flat(chair.forward).normalized;
            // Sit toward the front of the seat: the knees go just past its front edge so the shins hang down in
            // front of the chair (sat in the middle, her short legs ended inside the seat and the feet vanished).
            Vector3 middle = new(b.center.x, top - SeatedHipHeight, b.center.z);
            if (facing.sqrMagnitude > .001f)
            {
                float halfDepth = HalfDepth(seat, b, facing);
                float thigh = ThighLength();
                middle += facing * Mathf.Max(0, halfDepth - thigh * .8f);
                hero.rotation = Quaternion.LookRotation(facing);
            }
            hero.position = middle;
        }

        private void ToggleHide()
        {
            hiding = 1 - hiding;
            if (room == Room.Dessert)
            {
                // Keep the avatar visible in the Garden, but freeze movement and suppress patrol detection
                // just like hiding in the Baguette shop. The existing controller has no seated animation.
                guestPretending = hiding == 1;
                hero.gameObject.SetActive(true);
                if (hiding == 1)
                {
                    // Remember where the thief stood so standing up puts them back there, not stuck in the chair.
                    standBeforeSitting = hero.position;
                    if (Nearest() is Spot chair) SitOn(chair.Position);
                    Sfx("chair");
                    Notify("의자에 앉아 손님인 척해요. E 키로 일어나기.");
                }
                else
                {
                    hero.position = standBeforeSitting;
                    Notify("손님인 척하기를 그만뒀어요.");
                }
                return;
            }
            guestPretending = false;
            if (hiding == 1)
            {
                // Down in the basket with only the face above the rim; without a basket to fit, vanish as before.
                standBeforeSitting = hero.position;
                if (!(Nearest() is Spot basket && PeekFrom(basket.Position))) hero.gameObject.SetActive(false);
            }
            else
            {
                hero.position = standBeforeSitting;
                hero.gameObject.SetActive(true);
            }
            Notify(hiding == 1 ? "바구니에 숨었어요. E 키로 나오기." : "바구니에서 나왔어요.");
        }

        private void CollectClue(int index, GameObject paper)
        {
            if (!OnMission) return;
            string[] notes = room == Room.Baguette
                ? new[] { "발효시킨 담백한 반죽, 끝맛은 살짝 짭짤하게", "길게 빚어서 겉은 바삭하게" }
                : new[] { "발효 없이 만드는 고소한 시트", "상큼한 과일 맛은 가운데에", "단맛은 속 재료에서만 내기" };
            RoomSpot siren = SirenFor(paper, paper != null ? paper.transform.position : hero.position);
            if (siren != null && !silencedSirens.Contains(siren))
            {
                StartCoroutine(RingMotion(siren.transform));
                alarmClues |= 1 << index;
                foreach (Watch watch in watches) MakeAngry(watch);
                Notify("사이렌이 울렸어요! 사이렌을 먼저 꺼보세요");
                Save();
                return; // Keep the note available; no clue is awarded until the siren is off.
            }
            progress.clues |= 1 << index;
            if (paper != null) paper.SetActive(false);
            Notify("단서 · " + notes[index]);
            Save();
        }

        private void MakeAngry(Watch watch)
        {
            if (watch.Body == null) return;
            if (!watch.Chasing) NpcGreeter.Startle(watch.Body);
            watch.Chasing = watch.Angry = true;
            watch.Suspicion = DetectionThreshold;
            watch.LastSeen = hero.position;
            watch.Lost = 0;
            watch.Path = null;
        }

        private RoomSpot SirenFor(GameObject paper, Vector3 near)
        {
            RoomSpot nearest = null;
            float best = float.MaxValue;
            foreach (RoomSpot spot in roomSpots)
            {
                if (spot == null || spot.kind != RoomSpotKind.Siren) continue;
                if (paper != null && spot.clue == paper) return spot;
                if (spot.clue != null) continue;
                float distance = (spot.transform.position - near).sqrMagnitude;
                if (distance < best) { best = distance; nearest = spot; }
            }
            return nearest;
        }

        // A switched-off bell gives one small muffled shiver and settles.
        private static System.Collections.IEnumerator SilenceMotion(Transform bell)
        {
            Quaternion rest = bell.localRotation;
            const float seconds = .45f;
            for (float t = 0; t < seconds && bell != null; t += Time.deltaTime)
            {
                bell.localRotation = rest * Quaternion.Euler(0, 0, Mathf.Sin(t * 40) * 4 * (1 - t / seconds));
                yield return null;
            }
            if (bell != null) bell.localRotation = rest;
        }

        private static System.Collections.IEnumerator RingMotion(Transform bell)
        {
            Quaternion rest = bell.localRotation;
            const float seconds = 2.2f;
            for (float t = 0; t < seconds && bell != null; t += Time.deltaTime)
            {
                float fade = 1 - t / seconds;
                bell.localRotation = rest * Quaternion.Euler(Mathf.Sin(t * 47) * 9 * fade, 0, Mathf.Sin(t * 61) * 14 * fade);
                yield return null;
            }
            if (bell != null) bell.localRotation = rest;
        }

        private void StartScolding()
        {
            Watch owner = watches[0];
            if (owner.Body == null) return;
            scolding = true;
            MakeAngry(owner);
            Notify("앗! " + owner.Body.name + "에게 들켰어요. 화가 나서 다가와요!");
        }

        private void ResetGuard()
        {
            MakeMover(guard);
            watches[0].Body = guard;
            watches[0].Route = patrol;
            ResetWatch(watches[0],Mathf.Max(0,shopVisits[(int)room] - 1) % patrol.Length);
        }

        private static void ResetWatch(Watch watch, int start)
        {
            watch.Body.position = watch.Route[start];
            watch.Next = (start + 1) % watch.Route.Length;
            watch.Body.rotation = Quaternion.LookRotation(watch.Route[watch.Next] - watch.Route[start]);
            watch.Suspicion = watch.Lost = 0;
            watch.Chasing = watch.Angry = false;
            watch.Path = null;
        }

        private void UpdateGuard(float dt)
        {
            bool sneaking = Sneaking;
            bool moving = Keyboard.current is { } keys && !sneaking &&
                (keys.wKey.isPressed || keys.aKey.isPressed || keys.sKey.isPressed || keys.dKey.isPressed ||
                 keys.upArrowKey.isPressed || keys.leftArrowKey.isPressed || keys.downArrowKey.isPressed || keys.rightArrowKey.isPressed);
            foreach (Watch watch in watches)
            {
                if (watch.Body == null || !AdvanceWatch(watch,moving,sneaking,dt)) continue;
                if (scolding && watch == watches[0])
                {
                    scolding = false;
                    progress.sampleStolen = false;
                    Scold(watch.Body, "쪽지를 먼저 버려야 해! 빵은 돌려받을게. 썩 나가!");
                    return;
                }
                if (watch.Angry && alarmClues != 0)
                {
                    // Caught after the siren: the notes picked up since it rang go back where they were.
                    progress.clues &= ~alarmClues;
                    Scold(watch.Body, "사이렌이 다 알려 줬어! 내 쪽지는 돌려받을게. 썩 나가!");
                    return;
                }
                Sfx("caught");
                hero.position = Entrance;
                caughtUntil = Now + 1.05f;
                foreach (Watch patrolWatch in watches)
                    if (patrolWatch.Body != null) ResetWatch(patrolWatch,0);
                Notify("들켰다! " + Josa(SneakWay,"으로","로") + " 돌아왔어요. 챙긴 물건은 그대로예요.");
                Save();
                return;
            }
        }

        // The guard who caught the thief scolds them face to face, in a bubble with their own portrait,
        // and once the line is read the thief is sent back to where they came in.
        private void Scold(Transform guardBody, string line)
        {
            string owner = guardBody.name;
            Vector3 face = Flat(hero.position - guardBody.position);
            if (face.sqrMagnitude > .01f)
            {
                guardBody.rotation = Quaternion.LookRotation(face);
                hero.rotation = Quaternion.LookRotation(-face);
            }
            Sfx("caught");
            Show(owner + ": " + line);
            SetSpeaker(owner, SpeciesOf(guardBody) ?? SpeciesNear(guardBody.position) ?? speakerSpecies);
            afterDialogueAction = () =>
            {
                Enter(room,Entrance);
                caughtUntil = Now + 1.05f;
            };
        }

        private bool AdvanceWatch(Watch watch, bool moving, bool sneaking, float dt)
        {
            Vector3 delta = hero.position - watch.Body.position;
            float range = sneaking ? 3.1f : room == Room.Baguette ? 5.7f : 7f;
            bool sees = delta.sqrMagnitude < range*range &&
                Vector3.Dot(watch.Body.forward,delta.normalized) > (sneaking ? .78f : .57f);
            bool hears = moving && delta.sqrMagnitude < (Running ? 9f : 2.9f);
            bool visible = !trailerUnseen && hiding == 0 && (sees || hears) && !BlockedSight(watch.Body.position,hero.position);
            if (watch.Angry)
            {
                // An angry guard knows where the thief is unless they hide; hiding long enough shakes them off.
                if (hiding == 0) { watch.LastSeen = hero.position; watch.Lost = 0; }
                else if ((watch.Lost += dt) >= 4)
                {
                    watch.Chasing = watch.Angry = false;
                    watch.Suspicion = 0;
                    watch.Path = null;
                    if (watch == watches[0]) scolding = false;
                    // Once nobody is angry any more, the thief got away with the notes.
                    if (!watches[0].Angry && !watches[1].Angry) alarmClues = 0;
                    Notify(Josa(watch.Body.name, "이", "가") + " 두리번거리다 돌아갔어요.");
                }
            }
            else if (visible)
            {
                watch.LastSeen = hero.position;
                watch.Lost = 0;
                watch.Suspicion = Mathf.Min(DetectionThreshold,watch.Suspicion + dt*(sneaking ? .35f : 1));
                if (watch.Suspicion >= DetectionThreshold && !watch.Chasing)
                {
                    watch.Chasing = true;
                    NpcGreeter.Startle(watch.Body);
                }
            }
            else
            {
                watch.Lost += dt;
                if (!watch.Chasing) watch.Suspicion = Mathf.Max(0,watch.Suspicion-dt*.52f);
                if (watch.Chasing && watch.Lost >= 3.75f) { watch.Chasing = false; watch.Suspicion = 0; }
            }
            if (watch.Chasing && hiding == 0 && delta.sqrMagnitude < .67f && !BlockedSight(watch.Body.position,hero.position))
                return true;
            Vector3 target = watch.Chasing ? watch.LastSeen : watch.Route[watch.Next];
            Vector3 direction = target - watch.Body.position;
            if (direction.sqrMagnitude < .09f)
            {
                if (watch.Angry) watch.Body.Rotate(0,140*dt,0); // looking around where the thief vanished
                else if (!watch.Chasing) { watch.Next = (watch.Next + 1) % watch.Route.Length; watch.Path = null; }
                return false;
            }
            float radius = BodyRadius(watch.Body);
            // Patrol points are walked to around the furniture; a chase heads straight for the thief,
            // except an angry guard storming over from behind the furniture, whose path is redrawn as the thief moves on.
            if (!watch.Chasing)
            {
                Vector3 corner = Flat(Waypoint(ref watch.Path, watch.Body.position, target, radius) - watch.Body.position);
                if (corner.sqrMagnitude > 1e-6f) direction = corner;
            }
            else if (watch.Angry && BlockedSight(watch.Body.position, target))
            {
                Vector3 goal = watch.Path != null && Flat(watch.Path.Goal - target).sqrMagnitude < 1.44f ? watch.Path.Goal : target;
                Vector3 corner = Flat(Waypoint(ref watch.Path, watch.Body.position, goal, radius) - watch.Body.position);
                if (corner.sqrMagnitude > 1e-6f) direction = corner;
            }
            else watch.Path = null;
            direction.y = 0;
            watch.Body.rotation = Quaternion.LookRotation(direction);
            float speed = watch.Chasing ? (watch.Angry ? 3.9f : 5.1f) : PatrolSpeed;
            Vector3 before = watch.Body.position;
            // On patrol they walk around the thief like anyone else; a chase is meant to reach them.
            watch.Body.position = Move(before,direction.normalized * Mathf.Min(direction.magnitude,dt*speed),radius,watch.Body,!watch.Chasing);
            bool stalled = (watch.Body.position - before).sqrMagnitude < 1e-6f;
            // A patrol point that cannot be reached at all is given up rather than walked into.
            watch.Stalled = stalled && !watch.Chasing ? watch.Stalled + dt : 0;
            if (watch.Stalled > 2f) { watch.Next = (watch.Next + 1) % watch.Route.Length; watch.Stalled = 0; watch.Path = null; }
            else if (watch.Stalled > .6f && watch.Stalled - dt <= .6f) watch.Path = null;
            return false;
        }

        private bool BlockedSight(Vector3 from, Vector3 to)
        {
            int samples = Mathf.CeilToInt(Vector3.Distance(from, to) / .15f);
            for (int i = 1; i < samples; i++)
            {
                // Each sample stands on the ground beneath it, so a hill (e.g. the flower friend's) isn't a wall.
                Vector3 p = Vector3.Lerp(from, to, (float)i / samples);
                if (BlockedByRects(p, 0)) return true;
                float ground = GroundHeight(p, p.y);
                if (PhysicsBlocked(new Vector3(p.x, ground, p.z), 0, ground > area.position.y + .02f)) return true;
            }
            return false;
        }

        // Ground-level check used by characters and sight lines: code-made obstacles plus scene colliders.
        private bool Blocked(Vector3 p, float radius) =>
            BlockedByRects(p, radius) || PhysicsBlocked(new Vector3(p.x, area.position.y, p.z), radius, false);

        private bool BlockedByRects(Vector3 p, float radius)
        {
            foreach (Rect rect in obstacles)
                if (p.x > rect.xMin - radius && p.x < rect.xMax + radius &&
                    p.z > rect.yMin - radius && p.z < rect.yMax + radius) return true;
            return false;
        }

        // Patrol walking speed in the break-in shops (그믐화덕 a little slower than 비밀정원).
        private float PatrolSpeed => room == Room.Baguette ? 2.5f : 3f;

        // One walking step for a shop character: around furniture and scene colliders, and — given who is walking —
        // around the other characters and (avoidHero) the player, waiting rather than walking through them.
        private Vector3 Move(Vector3 p, Vector3 velocity, float radius, Transform self = null, bool avoidHero = false)
        {
            Vector3 next = p;
            Vector3 clamped = ClampToRoom(p + velocity);
            if (self != null && CharacterInTheWay(self, p, clamped, radius, avoidHero)) return p;
            // Someone already touching furniture (placed close to it in the scene) may only step out of it:
            // straight to a free spot, or farther from the furniture without running into anything else.
            if (NpcBlocked(p, radius))
            {
                if (!NpcBlocked(clamped, radius)) return clamped;
                bool awayFromFurniture = FurnitureClearance(clamped) > FurnitureClearance(p) + 1e-4f;
                bool intoCollider = Blocked(clamped, radius) && !Blocked(p, radius);
                return awayFromFurniture && !intoCollider ? clamped : p;
            }
            next.x = clamped.x;
            if (NpcBlocked(next, radius)) next.x = p.x;
            next.z = clamped.z;
            if (NpcBlocked(next, radius)) next.z = p.z;
            return next;
        }

        // Another character's body (or the player's) that this step would walk into. Stepping away is always allowed.
        private bool CharacterInTheWay(Transform self, Vector3 from, Vector3 to, float radius, bool avoidHero)
        {
            if (avoidHero && hero.gameObject.activeInHierarchy && hiding == 0 && Closer(hero.position, HeroRadius + radius, from, to)) return true;
            foreach (CapsuleCollider body in bodies)
            {
                if (body == null || !body.enabled || !body.gameObject.activeInHierarchy) continue;
                Transform owner = body.transform;
                if (owner == hero || owner == self || owner.IsChildOf(self) || self.IsChildOf(owner)) continue;
                Vector3 scale = owner.lossyScale;
                if (Closer(owner.TransformPoint(body.center), body.radius * Mathf.Max(scale.x, scale.z) + radius, from, to)) return true;
            }
            return false;
        }

        private static bool Closer(Vector3 center, float reach, Vector3 from, Vector3 to)
        {
            float before = Flat(center - from).sqrMagnitude, after = Flat(center - to).sqrMagnitude;
            return after < reach * reach && after < before;
        }

        // Scene colliders are often smaller than the furniture they sit in (a capsule under a round table top),
        // so walking characters also keep clear of each piece's mesh box, turned with the piece.
        private readonly List<Renderer> furniture = new();

        private void CollectFurniture()
        {
            furniture.Clear();
            if (room == Room.Village || area == null) return;
            var characters = new List<Transform> { hero, guard, stroller, companion };
            foreach (Watch watch in watches) characters.Add(watch.Body);
            foreach (RoomSpot spot in roomSpots)
                if (spot != null && spot.kind == RoomSpotKind.Patrol) characters.Add(spot.transform);
            float floor = area.position.y;
            // The room shell (walls, door frames) is handled by the room bounds and its own colliders;
            // a door frame's box would also fill its doorway.
            Transform shell = area.Find("WF");
            foreach (Renderer part in area.GetComponentsInChildren<Renderer>())
            {
                if (part is not MeshRenderer || part.transform.IsChildOf(roomProps)) continue;
                if (shell != null && part.transform.IsChildOf(shell)) continue;
                Bounds b = part.bounds;
                // Floors, walls and ceilings are too wide; lanterns hang above heads; rugs, bells and notes are flat or small.
                if (b.size.x > 6 || b.size.z > 6 || b.min.y > floor + 1.5f || b.max.y < floor + .15f) continue;
                if (Mathf.Max(b.size.x, b.size.z) < .55f) continue;
                bool character = false;
                foreach (Transform body in characters)
                    if (body != null && part.transform.IsChildOf(body)) { character = true; break; }
                if (!character) furniture.Add(part);
            }
        }

        private bool NpcBlocked(Vector3 p, float radius) => Blocked(p, radius) || FurnitureClearance(p) < radius;

        // Ground distance from p to the nearest furniture mesh box (0 inside one).
        private float FurnitureClearance(Vector3 p)
        {
            float nearest = float.MaxValue;
            foreach (Renderer part in furniture)
            {
                if (part == null || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                Bounds local = part.localBounds;
                Transform t = part.transform;
                Vector3 q = t.InverseTransformPoint(new Vector3(p.x, part.bounds.center.y, p.z));
                Vector3 closest = t.TransformPoint(Vector3.Max(local.min, Vector3.Min(local.max, q)));
                nearest = Mathf.Min(nearest, Flat(closest - p).magnitude);
            }
            return nearest;
        }

        // How far a walking character keeps from furniture: half the width of their model as it looks
        // (a fluffy sheep is much wider than its capsule), measured once while they stand still.
        private readonly Dictionary<Transform, float> bodyRadii = new();

        private float BodyRadius(Transform body)
        {
            if (body == null) return .22f;
            if (bodyRadii.TryGetValue(body, out float radius)) return radius;
            radius = .22f;
            foreach (Renderer part in body.GetComponentsInChildren<Renderer>())
            {
                Vector3 extents = part.bounds.extents;
                radius = Mathf.Max(radius, Mathf.Min(extents.x, extents.z));
            }
            return bodyRadii[body] = Mathf.Min(radius, .8f);
        }

        private Spot Nearest()
        {
            Spot nearest = null;
            float distance = 1.45f * 1.45f;
            foreach (Spot spot in spots)
            {
                if (spot.Clue != 0 && (progress.clues & spot.Clue) != 0) continue;
                // A walker who stepped away to buy bread (see 판매대) isn't there to talk to.
                if (spot.Body != null && !spot.Body.gameObject.activeInHierarchy) continue;
                float squared = (spot.Position - hero.position).sqrMagnitude;
                if (squared >= distance) continue;
                distance = squared;
                nearest = spot;
            }
            return nearest;
        }

        private void Interact()
        {
            Spot spot = Nearest();
            if (spot == null) return;
            spot.Action();
            // Only a talk counts (a nearby shop door doesn't). The NPC standing there reacts; one that keeps
            // greeting stops once the talk, and any shop it leads to, is over.
            if (mode is ScreenMode.Dialogue or ScreenMode.Shop)
            {
                talkingToNpc = true;
                // The thief turns to whoever she is talking to for the ta-da.
                Vector3 face = Flat(spot.Position - hero.position);
                if (face.sqrMagnitude > .01f) hero.rotation = Quaternion.LookRotation(face);
                NpcGreeter greeter = NpcGreeter.Greet(spot.Position, () => mode != ScreenMode.Explore);
                // The speech bubble shows who is talking, waving.
                if (mode == ScreenMode.Dialogue)
                    SetSpeaker(greeter != null ? greeter.SpeakerName : null, SpeciesOf(spot.Body) ?? greeter?.Species ?? SpeciesNear(spot.Position) ?? speakerSpecies);
            }
        }

        // During a break-in the thief may leave through the vent or simply walk out the front door.
        private void Exit(bool throughPassage)
        {
            int index = (int)room - 1;
            bool stealth = OnMission;
            bool escaped = stealth && progress.fieldBake;
            // 내 빵집's door is up its front steps: come out onto the top step.
            float doorClearance = villagePlazaLayout && index == 0 ? .2f : .5f;
            // SneakOut explicitly requests the secret passage; do not downgrade it to the front door
            // if mission flags changed while the player was inside.
            bool sneaking = throughPassage;
            Vector3 arrival = sneaking ? PassageOutside(room) : FrontDoor(index) + FrontDoorOutward(index) * doorClearance;
            VillageSpot entrance = sneaking ? SecretEntrance(room) : null;
            if (escaped) Complete();
            progress.publicVisit = false;
            Enter(Room.Village,arrival,preserveArrival:sneaking);
            if (room == Room.Village && sneaking && index == (int)Room.Dessert - 1)
                hasSecretGardenReturnPoint = false;
            // The way out closes behind the player.
            if (entrance != null)
            {
                entrance.SnapOpen();
                entrance.Close();
            }
            else if (!sneaking && DoorFor(index) is StoreDoor door)
            {
                door.SnapOpen(FrontDoor(index));
                door.Close();
            }
            if (escaped) Show("무사히 탈출했어요! 배운 기술을 도감에 기록했어요.");
        }

        private void UsePracticeBench()
        {
            if (!progress.prologue)
            {
                progress.prologue = true;
                Save();
                Show("몽실의 편지: 몽글공방에서 일손을 구해. 첫 빵을 같이 만들어 보자!\n\n배운 빵은 여기서 연습하고, 가방과 레시피 도감은 Tab으로 열 수 있어요.");
                return;
            }
            OpenPractice();
        }

        private void TalkBaker()
        {
            if (Finished || room != Current.Kitchen) { Show("제빵사: 어서 와! 오늘도 고소한 냄새가 좋지?"); return; }
            if (progress.pending == progress.quest)
            {
                string bread = Current.Name;
                Complete();
                Show("완벽해! " + bread + " 만드는 법을 도감에 적어 두렴." + (progress.quest == StallUnlockQuest
                    ? $"\n\n참, {HomeName} 앞에 작은 판매대를 놓아 뒀어. 구운 빵을 진열해서 마을 사람들에게 팔아 봐!" : ""));
                return;
            }
            if (RejectOtherBread(room == Room.Cafe ? "라떼" : "몽실")) return;
            if (room == Room.Cafe && !progress.puzzle)
            {
                StartFoldLesson();
                mode = ScreenMode.Puzzle;
                return;
            }
            progress.accepted = true;
            Save();
            Show(Current.Hint + "\n\n준비되면 작업대에서 E 키를 눌러요.");
        }

        private void TalkResident()
        {
            RefreshDaily();
            int goal = DailyGoals[Mathf.Clamp(progress.dailyKind, 0, DailyGoals.Length - 1)];
            // 대굴 says hello first; the request sheet opens when the line is closed.
            Show(progress.dailyState switch
            {
                0 => "대굴: 왔구나! 오늘 부탁할 일이 하나 있는데, 들어 볼래?",
                1 when DailyProgress >= goal => "대굴: 벌써 다 했어? 역시! 보상 챙겨 가.",
                1 => "대굴: 오늘 부탁은 잘 되고 있어? 한번 확인해 보자.",
                _ => "대굴: 오늘 의뢰는 끝! 고마워, 내일 또 와 줘.",
            });
            afterDialogue = ScreenMode.Daily;
        }

        private void TalkStoryResident(int index)
        {
            string name = StoryResidents[index];
            // Outside their own chapter, requesters are ordinary villagers.
            if (progress.quest != StoryRequestChapters[index])
            {
                TalkVillager(name, ResidentBit + index);
                return;
            }
            if (progress.pending == progress.quest)
            {
                string bread = Current.Name;
                Complete();
                Show(name + ": 이 맛이야! " + bread + " 한 조각 더 먹어도 돼?");
                return;
            }
            if (RejectOtherBread(name)) return;
            progress.accepted = true;
            Save();
            Show(name + ": " + Current.Hint + $"\n\n{HomeName}의 작업대에서 만들어요.");
        }

        private void PopulateVillage()
        {
            if (PopulateVillageFromScene()) return;
            Vector3[] neighbors = villagePlazaLayout
                ? new Vector3[] { new(-12,0,-.9f), new(-4.6f,0,-8.2f), new(6.8f,0,10.8f) }
                : new Vector3[] { new(-13,0,-1.7f), new(-5.05f,0,7.25f), new(5.05f,0,7.3f) };
            for (int i = 0; i < neighbors.Length; i++)
            {
                int index = i;
                Transform resident = Creature(StoryResidents[i],Accents[i+1],Cream,roomProps);
                resident.position = neighbors[i];
                spots.Add(new Spot(resident.position,StoryResidents[i] + " · 이야기",() => TalkStoryResident(index),0));
            }
            if (villagePlazaLayout)
            {
                AddVillageWalker("뭉치",0,false,new(-11.6f,0,0),new(-8,0,0),new(-4.5f,0,-2.8f),new(-7,0,-6),new(-11.6f,0,-5.6f));
                AddVillageWalker("쿠왕",1,false,new(7,0,0),new(15,0,0),new(15,0,10.9f),
                    new(8,0,10.9f),new(5.3f,0,7),new(6.6f,0,2.5f));
                AddVillageWalker("휘릭",2,false,new(21.5f,0,.3f),new(24,0,1.25f),new(26.7f,0,3.5f),new(26.7f,0,10.9f),
                    new(21.5f,0,10.9f));
                AddVillageWalker("새싹 친구",0,true,new(-8.3f,0,10.6f),new(-5.6f,0,10.7f),new(-3.5f,0,11.3f));
            }
            else
            {
                AddVillageWalker("뭉치",0,false,new(-8,0,-.8f),new(-5.8f,0,-3.8f),new(-2.8f,0,-4.8f),new(-6.4f,0,-5.6f));
                AddVillageWalker("쿠왕",1,false,new(5.5f,0,.4f),new(7,0,-2.7f),new(13.2f,0,-2.7f),new(15.5f,0,-.6f),
                    new(15.5f,0,-3.7f),new(6.2f,0,-3.7f));
                AddVillageWalker("휘릭",2,false,new(21,0,.3f),new(24,0,1.25f),new(26.7f,0,3.5f),new(26.7f,0,7.25f),
                    new(21,0,7.25f));
                AddVillageWalker("새싹 친구",0,true,new(-7.8f,0,15.6f),new(-4.8f,0,16.45f),new(-1.9f,0,15.6f));
            }
            AddVillageWalker("꽃새싹 친구",1,true,new(24.1f,0,9.3f),new(26.1f,0,10.45f),new(27.7f,0,8.9f));
            Vector3[] stamps = villagePlazaLayout
                ? new Vector3[] { new(-10.85f,0,6.6f),new(-4.8f,0,11.2f),new(25.9f,0,9.55f) }
                : new Vector3[] { new(-14,0,5),new(-3,0,15.3f),new(25.9f,0,9.55f) };
            for (int i = 0; i < stamps.Length; i++)
            {
                int index = i;
                TrackRoomProp(Box("산책 도장 표식",stamps[i]+Vector3.up*.28f,new(.28f,.56f,.28f),Accents[i]));
                spots.Add(new Spot(stamps[i],"산책 도장 찍기",() => StampWalk(index),0));
            }
        }

        // Residents, walkers, stamps, the notice board and the shop are placed in the scene with VillageSpot.
        private bool PopulateVillageFromScene()
        {
            if (villageSpots.Length == 0) return false;
            foreach (VillageSpot spot in villageSpots)
            {
                if (spot == null) continue;
                Transform t = spot.transform;
                int index = spot.index;
                switch (spot.kind)
                {
                    case VillageSpotKind.StoryResident when index >= 0 && index < StoryResidents.Length:
                        // A requester with a route strolls along it like the walkers.
                        if (spot.route != null && Array.Exists(spot.route, point => point != null))
                        {
                            AddSceneWalker(spot, StoryResidents[index] + " · 이야기", () => TalkStoryResident(index));
                            break;
                        }
                        AddCreatureBody(t);
                        spots.Add(new Spot(t.position,StoryResidents[index] + " · 이야기",() => TalkStoryResident(index),0,t));
                        break;
                    case VillageSpotKind.Walker when index >= 0 && index < 3:
                    case VillageSpotKind.PlantFriend when index >= 0 && index < PetKinds.Length:
                        AddSceneWalker(spot);
                        break;
                    case VillageSpotKind.WalkStamp when index >= 0 && index < 3:
                        spots.Add(new Spot(t.position,"산책 도장 찍기",() => StampWalk(index),0));
                        break;
                    case VillageSpotKind.NoticeBoard:
                        spots.Add(new Spot(t.position,"광장 게시판",() => mode = ScreenMode.NoticeBoard,0));
                        break;
                    case VillageSpotKind.Shop:
                        // Talking to the shopkeeper opens the shop; with a line, the shop opens once it has been read.
                        string shopLabel = string.IsNullOrEmpty(spot.speaker) ? "덜컹상회" : spot.speaker + " · 덜컹상회";
                        spots.Add(new Spot(t.position,shopLabel,() =>
                        {
                            if (string.IsNullOrEmpty(spot.line)) { mode = ScreenMode.Shop; return; }
                            Show(spot.speaker + ": " + spot.line);
                            afterDialogue = ScreenMode.Shop;
                        },0));
                        break;
                    case VillageSpotKind.Villager:
                        string villager = string.IsNullOrEmpty(spot.speaker) ? t.name : spot.speaker;
                        spots.Add(new Spot(t.position,villager + " · 이야기",() => TalkVillager(villager, VillagerBit + index),0));
                        break;
                    case VillageSpotKind.Greeter:
                        spots.Add(new Spot(t.position,spot.speaker + " · 이야기",() => Show(spot.speaker + ": " + spot.line),0));
                        break;
                }
            }
            return true;
        }

        private void AddSceneWalker(VillageSpot spot, string label = null, Action talk = null)
        {
            bool animal = spot.kind == VillageSpotKind.PlantFriend;
            Transform body = spot.transform;
            bool adopted = animal && (progress.pets & (1 << spot.index)) != 0;
            body.gameObject.SetActive(!adopted);
            if (adopted) return;
            if (!sceneHomes.TryGetValue(body, out Vector3 home)) sceneHomes[body] = home = body.position;
            var route = new List<Vector3>();
            if (spot.route != null)
                foreach (Transform point in spot.route)
                    if (point != null) route.Add(Flat(point.position) + Vector3.up * home.y);
            if (route.Count == 0) route.Add(home);
            body.position = route[0];
            MakeMover(body);
            if (animal) AddBody(body, new(0,.68f,0), 1.4f, .55f);
            else AddCreatureBody(body);
            var walker = new VillageWalker
            {
                Body = body, Route = route.ToArray(), Next = route.Count > 1 ? 1 : 0, Index = spot.index, Animal = animal
            };
            walkers.Add(walker);
            walker.Spot = animal ? new Spot(body.position,"빵 미끼 놓기",PlaceBreadBait,0,body)
                : new Spot(body.position,label ?? body.name + " · 이야기",talk ?? (() => PromoteBakery(walker)),0,body);
            spots.Add(walker.Spot);
        }

        private void AddVillageWalker(string name, int index, bool animal, params Vector3[] route)
        {
            if (animal && (progress.pets & (1 << index)) != 0) return;
            Transform body = animal ? PlantFriend(name,index,roomProps) : Creature(name,Accents[index+1],Cream,roomProps);
            MakeMover(body);
            body.position = route[0];
            if (animal) body.localScale = Vector3.one*.36f;
            // Only the primitive stand-in needs ears swapped for hair; a real model already looks the part.
            else if (body.Find("몸") != null)
            {
                foreach (Transform part in body)
                    if (part.name is "귀" or "꼬리") part.gameObject.SetActive(false);
                Primitive(PrimitiveType.Sphere,"머리카락",new(0,1.13f,-.02f),new(.72f,.36f,.66f),Wood,body);
            }
            var walker = new VillageWalker { Body = body, Route = route, Next = 1, Index = index, Animal = animal };
            walkers.Add(walker);
            // Bait goes down with E next to a plant friend, like any other interaction.
            walker.Spot = animal ? new Spot(body.position,"빵 미끼 놓기",PlaceBreadBait,0,body)
                : new Spot(body.position,name + " · 이야기",() => PromoteBakery(walker),0,body);
            spots.Add(walker.Spot);
        }

        private void UpdateVillageWalkers(float dt)
        {
            foreach (VillageWalker walker in walkers)
            {
                bool lured = walker == baitTarget && baitDish != null;
                Vector3 target = lured ? baitDish.transform.position : walker.Route[walker.Next];
                Vector3 delta = Flat(target - walker.Body.position);
                if (delta.sqrMagnitude < .15f)
                {
                    if (lured) CompleteBreadBait(walker);
                    else walker.Next = (walker.Next+1) % walker.Route.Length;
                    continue;
                }
                walker.Body.rotation = Quaternion.LookRotation(delta);
                float speed = lured ? 2.25f : walker.Animal ? .9f : 1.3f;
                Vector3 next = WalkerStep(walker.Body.position,delta.normalized*Mathf.Min(delta.magnitude,speed*dt),.13f);
                // Walkers wait instead of walking through the player.
                if (WalkerBumpsHero(walker.Body, next)) continue;
                walker.Body.position = next;
            }
        }

        // Like the player's movement: follows the ground and walk surfaces, so walkers can cross the bridges.
        private Vector3 WalkerStep(Vector3 from, Vector3 velocity, float radius)
        {
            foreach (Vector3 attempt in new[] { velocity, new Vector3(velocity.x,0,0), new Vector3(0,0,velocity.z) })
            {
                if (attempt.sqrMagnitude < 1e-8f) continue;
                Vector3 next = ClampToRoom(from + attempt);
                float ground = GroundHeight(next, from.y);
                if (ground > from.y + StepHeight) continue;
                next.y = ground;
                if (BlockedByRects(next, radius) || PhysicsBlocked(next, radius, ground > area.position.y + .02f)) continue;
                return next;
            }
            return from;
        }

        private bool WalkerBumpsHero(Transform body, Vector3 next)
        {
            if (!hero.gameObject.activeInHierarchy) return false;
            // The biggest capsule on the walker (its own or the model's) sets how close it may come.
            float reach = HeroRadius + .15f;
            foreach (CapsuleCollider capsule in body.GetComponentsInChildren<CapsuleCollider>(true))
            {
                Vector3 scale = capsule.transform.lossyScale;
                Vector3 center = capsule.transform.TransformPoint(capsule.center);
                float offset = Flat(center - body.position).magnitude;
                reach = Mathf.Max(reach, HeroRadius + offset + capsule.radius * Mathf.Max(scale.x, scale.z));
            }
            float before = Flat(hero.position - body.position).sqrMagnitude, after = Flat(hero.position - next).sqrMagnitude;
            return after < reach * reach && after < before;
        }

        private void PromoteBakery(VillageWalker walker) => TalkVillager(walker.Body.name, walker.Index);

        // Bits in promotedToday: walkers 0-2, requesters 3-5, other villagers from 6.
        private const int ResidentBit = 3, VillagerBit = 6;

        // An ordinary villager: takes a piece of bread if the player has one to spare, otherwise just says hi.
        private void TalkVillager(string name, int bitIndex)
        {
            RefreshDaily();
            int bit = 1 << bitIndex;
            if ((progress.promotedToday & bit) != 0) { Show(name + ": 안녕! 아까 준 빵 정말 맛있었어."); return; }
            if (progress.samples <= (baitDish != null ? 1 : 0)) { Show(name + ": 안녕! 오늘도 좋은 하루 보내~"); return; }
            UseSample();
            progress.promotedToday |= bit;
            progress.goodwill++;
            CountDailyAction(1);
            Save();
            Show(name + ": 안녕! 우와, 빵이다! 고마워, 친구들한테도 자랑할게.");
            Notify(name + "에게 빵을 나눠 줬어요. 호감도 +1");
        }

        private void PlaceBreadBait()
        {
            if (!HasBaitDish) { Notify("덜컹상회에서 빵 미끼 접시를 살 수 있어요."); return; }
            if (baitDish != null) { Notify("미끼를 놓아 둔 곳에서 조금 기다려요."); return; }
            if (progress.samples == 0) { Notify("직접 구운 빵이 한 조각 필요해요."); return; }
            RefreshDaily();
            float nearest = 4.5f*4.5f;
            foreach (VillageWalker walker in walkers)
            {
                if (!walker.Animal) continue;
                float distance = (walker.Body.position-hero.position).sqrMagnitude;
                if (distance >= nearest || BlockedSight(walker.Body.position,hero.position)) continue;
                nearest = distance;
                baitTarget = walker;
            }
            if (baitTarget == null) { Notify("식물 친구 가까이에서 놓아 보세요."); return; }
            progress.baitDishes--;
            Save();
            if (baitDishTemplate != null)
            {
                baitDish = Instantiate(baitDishTemplate, roomProps);
                baitDish.name = "빵 미끼 접시";
                baitDish.transform.SetPositionAndRotation(new Vector3(hero.position.x, GroundHeight(hero.position, hero.position.y), hero.position.z),
                    Quaternion.Euler(0, hero.eulerAngles.y, 0) * baitDishTemplate.transform.localRotation);
                baitDish.SetActive(true);
            }
            else
            {
                baitDish = Primitive(PrimitiveType.Cylinder,"빵 미끼 접시",hero.position + Vector3.up*.07f,
                    new(.5f,.035f,.5f),Cream,roomProps);
                Primitive(PrimitiveType.Sphere,"미끼 빵",new(0,1.2f,0),new(.55f,.7f,.55f),Gold,baitDish.transform);
            }
            Notify("접시를 놓았어요. 식물 친구가 가까이 올 때까지 기다려요.");
        }

        private void CompleteBreadBait(VillageWalker walker)
        {
            RefreshDaily();
            UseSample();
            progress.befriendedToday |= 1 << walker.Index;
            CountDailyAction(2);
            Save();
            Destroy(baitDish);
            baitDish = null;
            baitTarget = null;
            int affinity = progress.petAffinity[walker.Index] = Mathf.Min(BaitsToBefriend, progress.petAffinity[walker.Index] + 1);
            Save();
            if (affinity < BaitsToBefriend)
            {
                Notify(Josa(walker.Body.name, "이", "가") + $" 빵을 먹었어요. 친해지는 중 ♥ {affinity}/{BaitsToBefriend}");
                return;
            }
            petCandidate = walker.Index;
            BeginTextInput("");
            mode = ScreenMode.PetNaming;
        }

        private void RefreshDaily()
        {
            DateTime today = DateTime.Today;
            int date = today.Year*10000 + today.Month*100 + today.Day;
            if (progress.dailyDate == date) return;
            progress.dailyDate = date;
            progress.dailyState = progress.dailyScore = progress.promotedToday = progress.befriendedToday = 0;
            bool wildFriendsLeft = progress.pets != (1 << PetKinds.Length) - 1;
            progress.dailyKind = today.DayOfYear % (HasBaitDish && wildFriendsLeft ? 3 : progress.learned != 0 ? 2 : 1);
        }

        private void StampWalk(int index)
        {
            RefreshDaily();
            if (progress.dailyState != 1 || progress.dailyKind != 0) { Notify("광장의 대굴에게 산책 의뢰를 받은 뒤 도장을 찍을 수 있어요."); return; }
            if ((progress.dailyScore & (1 << index)) != 0) { Notify("여기는 오늘 이미 도장을 찍었어요."); return; }
            stampIndex = index;
            stampProgress = 0;
            for (int i = 0; i < stampSequence.Length; i++) stampSequence[i] = UnityEngine.Random.Range(0, 4);
            feedback = "";
            mode = ScreenMode.Stamp;
        }

        // Arrow art rotation for each stamp key: up, left, down, right.
        private static readonly float[] StampArrowAngles = { 0, -90, 180, 90 };

        private void UpdateStampGame(Keyboard keys)
        {
            if (keys == null) return;
            int pressed = keys.wKey.wasPressedThisFrame || keys.upArrowKey.wasPressedThisFrame ? 0
                : keys.aKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame ? 1
                : keys.sKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame ? 2
                : keys.dKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame ? 3 : -1;
            if (pressed < 0) return;
            if (pressed != stampSequence[stampProgress])
            {
                stampProgress = 0;
                feedback = "앗, 도장이 번졌어요! 처음부터 다시 눌러요.";
                return;
            }
            feedback = "";
            if (++stampProgress < stampSequence.Length) return;
            progress.dailyScore |= 1 << stampIndex;
            Save();
            mode = ScreenMode.Explore;
            Notify($"쾅! 산책 도장 {DailyProgress}/3");
        }

        private void CountDailyAction(int kind)
        {
            if (progress.dailyState == 1 && progress.dailyKind == kind)
                progress.dailyScore = Mathf.Min(progress.dailyScore+1,DailyGoals[kind]);
        }

        private int DailyProgress
        {
            get
            {
                int score = progress.dailyScore;
                return progress.dailyKind == 0 ? (score & 1) + ((score >> 1) & 1) + ((score >> 2) & 1) : score;
            }
        }

        private void AdvanceDaily()
        {
            if (progress.dailyState == 0)
            {
                progress.dailyState = 1;
                int flags = progress.dailyKind == 1 ? progress.promotedToday : progress.dailyKind == 2 ? progress.befriendedToday : 0;
                if (progress.dailyKind != 0)
                    progress.dailyScore = Mathf.Min((flags & 1) + ((flags >> 1) & 1) + ((flags >> 2) & 1),DailyGoals[progress.dailyKind]);
            }
            else if (progress.dailyState == 1 && DailyProgress >= DailyGoals[progress.dailyKind])
            {
                progress.dailyState = 2;
                progress.dailyCoins += 5;
            }
            Save();
        }

        private bool RejectOtherBread(string speaker)
        {
            if (progress.pending < 0) return false;
            string bread = Recipes[progress.pending].Name;
            progress.pending = -1;
            Save();
            Show(speaker + ": " + bread + "도 맛있지만, 이번에 부탁한 빵은 달라.\n\n" + Current.Hint);
            return true;
        }

        private void UseBench()
        {
            if (Infiltration && progress.publicVisit)
            {
                if (guard == null) Show("주인: 잠깐! 작업대는 직원만 쓸 수 있어요.");
                else if (guestWarningUntil == 0)
                {
                    guestWarningUntil = Now + 8;
                    // The owner first looks up at the noise, then walks over.
                    approachPath = null;
                    approachDelay = .4f;
                    approachSpeed = 0;
                }
                return;
            }
            if (!progress.prologue) { Notify("먼저 연습테이블 위의 편지를 읽어 보세요."); return; }
            if (Finished || room != Current.Kitchen) { Notify("현재 의뢰에 필요한 작업대가 아니에요."); return; }
            if (progress.pending == progress.quest && progress.quest == 7)
            {
                Complete();
                MakeResultModel(7);
                mode = ScreenMode.Ending;
                endingTime = Now;
                leavingEnding = false;
                return;
            }
            if (progress.pending == progress.quest) { Notify(OnMission ? "완성했어요. 들키지 않게 빠져나가요." : "완성한 빵을 의뢰인에게 가져가세요."); return; }
            if (OnMission && (ClueCount() < RequiredClues || !progress.evidenceDisposed || !progress.sampleStolen))
            {
                Notify("아직 준비가 덜 된 것 같아요.");
                return;
            }
            if (!OnMission && progress.quest != 7 && !progress.accepted) { Notify("먼저 의뢰를 받아요."); return; }
            StartBake();
        }

        // Off-mission the shop's owner strolls along the "평소 동선" points placed under the shop (in order, looping),
        // pausing at each one. They stop and face the player who comes close, and resume afterwards.
        private const float StrollSpeed = 1.6f, StrollPause = 1.3f, StrollGreetRange = 1.8f;
        private Transform stroller;
        private Vector3[] strollRoute;
        private int strollNext;
        private float strollWait, strollStuck;

        private void StartStroll(Transform owner)
        {
            Transform path = area.Find("평소 동선");
            if (path == null || owner == null) return;
            var points = new List<Vector3>();
            foreach (Transform point in path)
                if (point.gameObject.activeSelf) points.Add(Flat(point.position));
            if (points.Count < 2) return;
            // The owner walks around the shop; their own capsule must not block their steps.
            MakeMover(owner);
            stroller = owner;
            strollRoute = points.ToArray();
            // Always start the walk at 지점 1, then go round in order.
            strollNext = 0;
            strollPath = null;
            strollWait = StrollPause;
            strollStuck = 0;
        }

        // Points of a walk between two route points, found around the furniture.
        private sealed class WalkPath
        {
            public List<Vector3> Points;
            public int Index;
            public Vector3 Goal;
        }

        private WalkPath strollPath;

        // The next corner to head for on the way to goal; the way is (re)planned when the goal changes.
        private Vector3 Waypoint(ref WalkPath path, Vector3 from, Vector3 goal, float radius)
        {
            if (path == null || Flat(path.Goal - goal).sqrMagnitude > .01f)
                path = new WalkPath { Points = FindPath(from, goal, radius) ?? new List<Vector3> { goal }, Goal = goal };
            while (path.Index < path.Points.Count - 1 && Flat(path.Points[path.Index] - from).sqrMagnitude < .04f)
                path.Index++;
            return path.Points[path.Index];
        }

        private void UpdateStroll(float dt)
        {
            if (strollRoute == null || stroller == null || guestWarningUntil != 0) return;
            Vector3 toHero = Flat(hero.position - stroller.position);
            if (toHero.sqrMagnitude < StrollGreetRange * StrollGreetRange)
            {
                if (toHero.sqrMagnitude > .01f)
                    stroller.rotation = Quaternion.RotateTowards(stroller.rotation, Quaternion.LookRotation(toHero), 360 * dt);
                return;
            }
            if ((strollWait -= dt) > 0) return;
            Vector3 goal = strollRoute[strollNext];
            // A point that cannot be reached at all (placed inside furniture) is given up after a while.
            if (Flat(goal - stroller.position).sqrMagnitude < .04f || strollStuck > 2f)
            {
                strollNext = (strollNext + 1) % strollRoute.Length;
                strollWait = strollStuck > 2f ? 0 : StrollPause;
                strollStuck = 0;
                strollPath = null;
                return;
            }
            float radius = BodyRadius(stroller);
            Vector3 direction = Flat(Waypoint(ref strollPath, stroller.position, goal, radius) - stroller.position);
            if (direction.sqrMagnitude < 1e-6f) direction = Flat(goal - stroller.position);
            stroller.rotation = Quaternion.RotateTowards(stroller.rotation, Quaternion.LookRotation(direction), 300 * dt);
            Vector3 before = stroller.position;
            stroller.position = Move(before, direction.normalized * Mathf.Min(direction.magnitude, StrollSpeed * dt), radius, stroller, true);
            if ((stroller.position - before).sqrMagnitude < 1e-6f)
            {
                // Stuck on a corner: plan the way again once, then keep trying until the point is given up.
                if (strollStuck < .6f && strollStuck + dt >= .6f) strollPath = null;
                strollStuck += dt;
            }
            else strollStuck = 0;
        }

        // The owner walks around the furniture to an open spot in front of the guest, eases to a stop,
        // turns to face them and only then speaks.
        private List<Vector3> approachPath;
        private int approachIndex;
        private float approachDelay, approachSpeed, approachReplan;
        private Vector3 approachHero;

        private void UpdateGuestOwner(float dt)
        {
            if (guestWarningUntil == 0 || guard == null) return;
            float radius = BodyRadius(guard);
            float stop = Mathf.Max(1.6f, radius + HeroRadius + .55f);
            Vector3 toHero = Flat(hero.position - guard.position);
            if (approachDelay > 0)
            {
                approachDelay -= dt;
                TurnTowards(guard, toHero, 420 * dt);
                return;
            }
            bool arrived = toHero.sqrMagnitude <= (stop + .1f) * (stop + .1f);
            if (!arrived && Now < guestWarningUntil)
            {
                // Plan again if the guest has walked off since the last plan.
                if (approachPath == null || ((approachReplan -= dt) <= 0 && Flat(hero.position - approachHero).sqrMagnitude > 1f))
                {
                    approachHero = hero.position;
                    approachReplan = .5f;
                    approachPath = ApproachSpot(guard.position, hero.position, stop, radius) is Vector3 spot
                        ? FindPath(guard.position, spot, radius) : null;
                    approachIndex = 0;
                    if (approachPath == null) arrived = true;
                }
                if (!arrived)
                {
                    while (approachIndex < approachPath.Count && Flat(approachPath[approachIndex] - guard.position).sqrMagnitude < .01f)
                        approachIndex++;
                    if (approachIndex >= approachPath.Count) arrived = true;
                    else
                    {
                        Vector3 step = Flat(approachPath[approachIndex] - guard.position);
                        float left = step.magnitude;
                        for (int i = approachIndex + 1; i < approachPath.Count; i++)
                            left += Vector3.Distance(approachPath[i - 1], approachPath[i]);
                        // Speed up from standing, slow down over the last metre.
                        approachSpeed = Mathf.Min(Mathf.MoveTowards(approachSpeed, 2.4f, 5f * dt), Mathf.Max(.6f, left * 2f));
                        TurnTowards(guard, step, 540 * dt);
                        guard.position = Move(guard.position, step.normalized * Mathf.Min(step.magnitude, approachSpeed * dt), radius);
                        return;
                    }
                }
            }
            // Face the guest before speaking.
            if (toHero.sqrMagnitude > .01f && Quaternion.Angle(guard.rotation, Quaternion.LookRotation(toHero)) > 8 && Now < guestWarningUntil + 1)
            {
                TurnTowards(guard, toHero, 420 * dt);
                return;
            }
            guestWarningUntil = 0;
            approachPath = null;
            strollPath = null;
            strollWait = StrollPause;
            Show(guard.name + ": 잠깐! 작업대에 손대면 안 돼요. 손님은 매장만 둘러봐 주세요.");
        }

        private static void TurnTowards(Transform body, Vector3 direction, float maxDegrees)
        {
            if (direction.sqrMagnitude > .0001f)
                body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(Flat(direction)), maxDegrees);
        }

        // An open spot a step away from the guest, on the side nearest the walker, with nothing between them.
        private Vector3? ApproachSpot(Vector3 walker, Vector3 guest, float distance, float radius)
        {
            Vector3? best = null;
            float bestScore = float.MaxValue;
            guest.y = area.position.y;
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI / 12;
                Vector3 spot = guest + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * distance;
                if ((ClampToRoom(spot) - spot).sqrMagnitude > .0001f || NpcBlocked(spot, radius) || BlockedSight(spot, guest)) continue;
                float score = Flat(spot - walker).magnitude;
                if (score < bestScore) { bestScore = score; best = spot; }
            }
            return best;
        }

        // Grid search around the furniture (quarter-metre cells), then straightened where the way is clear.
        private List<Vector3> FindPath(Vector3 from, Vector3 to, float radius)
        {
            const float cell = .25f;
            const int limit = 60;
            Vector3 origin = new(from.x, area.position.y, from.z);
            var walkable = new Dictionary<int, bool>();
            int Key(int x, int z) => (x + limit) * 1000 + z + limit;
            Vector3 At(int x, int z) => origin + new Vector3(x * cell, 0, z * cell);
            bool Open(int x, int z)
            {
                if (Mathf.Abs(x) > limit || Mathf.Abs(z) > limit) return false;
                int key = Key(x, z);
                if (walkable.TryGetValue(key, out bool free)) return free;
                Vector3 p = At(x, z);
                free = (x == 0 && z == 0) || ((ClampToRoom(p) - p).sqrMagnitude < .0001f && !NpcBlocked(p, radius));
                walkable[key] = free;
                return free;
            }
            int gx = Mathf.RoundToInt((to.x - origin.x) / cell), gz = Mathf.RoundToInt((to.z - origin.z) / cell);
            if (!Open(gx, gz)) return null;
            var cost = new Dictionary<int, float> { [Key(0, 0)] = 0 };
            var cameFrom = new Dictionary<int, int>();
            var open = new List<(int x, int z)> { (0, 0) };
            var closed = new HashSet<int>();
            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 }, dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
            bool found = false;
            for (int searched = 0; searched < 5000 && open.Count > 0; searched++)
            {
                int bestIndex = 0;
                float bestF = float.MaxValue;
                for (int i = 0; i < open.Count; i++)
                {
                    var (ox, oz) = open[i];
                    float f = cost[Key(ox, oz)] + Mathf.Sqrt((ox - gx) * (ox - gx) + (oz - gz) * (oz - gz));
                    if (f < bestF) { bestF = f; bestIndex = i; }
                }
                var (cx, cz) = open[bestIndex];
                open.RemoveAt(bestIndex);
                int current = Key(cx, cz);
                if (cx == gx && cz == gz) { found = true; break; }
                if (!closed.Add(current)) continue;
                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + dx[d], nz = cz + dz[d];
                    if (!Open(nx, nz) || (d >= 4 && (!Open(cx + dx[d], cz) || !Open(cx, cz + dz[d])))) continue;
                    int next = Key(nx, nz);
                    float g = cost[current] + (d >= 4 ? 1.414f : 1f);
                    if (cost.TryGetValue(next, out float known) && known <= g) continue;
                    cost[next] = g;
                    cameFrom[next] = current;
                    open.Add((nx, nz));
                }
            }
            if (!found) return null;
            var cells = new List<Vector3>();
            for (int key = Key(gx, gz); ; key = cameFrom[key])
            {
                cells.Add(At(key / 1000 - limit, key % 1000 - limit));
                if (!cameFrom.ContainsKey(key)) break;
            }
            cells.Reverse();
            cells[cells.Count - 1] = new Vector3(to.x, origin.y, to.z);
            var path = new List<Vector3>();
            Vector3 anchor = from;
            for (int i = 1; i < cells.Count; i++)
                if (!ClearWalk(anchor, cells[i], radius)) { path.Add(cells[i - 1]); anchor = cells[i - 1]; }
            path.Add(cells[cells.Count - 1]);
            return path;
        }

        private bool ClearWalk(Vector3 from, Vector3 to, float radius)
        {
            int samples = Mathf.CeilToInt(Vector3.Distance(Flat(from), Flat(to)) / .15f);
            for (int i = 1; i <= samples; i++)
                if (NpcBlocked(Vector3.Lerp(from, to, (float)i / samples), radius)) return false;
            return true;
        }

        private int ClueCount()
        {
            int count = 0;
            for (int i = 0; i < RequiredClues; i++) count += (progress.clues >> i) & 1;
            return count;
        }

        private void MakeResultModel(int baked)
        {
            ClearResultModel();
            resultModel = new GameObject(baked < 0 ? FailedBreads[-1-baked] : Recipes[baked].Name).transform;
            resultModel.SetParent(area);
            resultModel.position = StationTop(BakeStation) + Vector3.up * .15f;
            BuildBreadShape(baked, resultModel);
        }

        // The primitive bread for a recipe (or, below zero, a failed bake), centred on root.
        private void BuildBreadShape(int baked, Transform resultModel)
        {
            Color crust = baked < 0 ? new[] { C("#77686C"), C("#AD8467"), C("#AC75A8") }[-1-baked] : C("#D49751");
            Vector3 size = baked == 1 ? new(1.3f,.29f,.39f) : baked is 0 or 4 ? new(.81f,.54f,.65f) : new(.84f,.42f,.75f);
            Primitive(baked == 5 ? PrimitiveType.Cylinder : PrimitiveType.Sphere, "빵", Vector3.zero, size, crust, resultModel);
            int marks = baked is 1 or 3 or 6 ? 4 : 3;
            for (int i = 0; i < marks; i++)
                Primitive(PrimitiveType.Sphere, "빵 결", new((i-(marks-1)*.5f)*.19f,size.y*.43f,0), new(.08f,.05f,.29f), Cream, resultModel);
            if (baked == 7)
            {
                for (int i = 0; i < 5; i++)
                {
                    float angle = i * Mathf.PI * .4f;
                    Vector3 ray = new(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                    Primitive(PrimitiveType.Sphere, "별 장식", ray*.15f + Vector3.up*.28f, new(.14f,.065f,.37f), C("#FFD46E"), resultModel)
                        .transform.localRotation = Quaternion.LookRotation(ray);
                }
            }
        }

        // The top of a counter or table: the widest mesh under it, so props on top don't count.
        private static Vector3 StationTop(Transform station)
        {
            Renderer surface = null;
            float widest = -1;
            foreach (Renderer renderer in station.GetComponentsInChildren<Renderer>())
            {
                float footprint = renderer.bounds.size.x * renderer.bounds.size.z;
                if (footprint <= widest) continue;
                widest = footprint;
                surface = renderer;
            }
            if (surface == null) return station.position + Vector3.up * .735f;
            Bounds top = surface.bounds;
            return new Vector3(top.center.x, top.max.y, top.center.z);
        }

        private void ClearResultModel()
        {
            if (resultModel != null) Destroy(resultModel.gameObject);
            resultModel = null;
        }

        private void OnDestroy()
        {
            foreach (Material material in materials.Values) Destroy(material);
            if (koreanFont != null) Destroy(koreanFont);
            if (bakeDot != null) Destroy(bakeDot);
        }
    }
}
