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
        private Renderer leftCameraWall, rightCameraWall, cameraCeiling;
        private readonly List<Spot> spots = new();
        private readonly Dictionary<Color, Material> materials = new();
        private Shader worldShader;
        private Transform companion;
        private CapsuleCollider[] bodies = Array.Empty<CapsuleCollider>();
        // Inner wall faces of the current interior, relative to its origin (x/z).
        private Vector2 roomMin = new(-6.77f, -5.34f), roomMax = new(6.77f, 5.34f);
        private const float HeroRadius = .27f;
        private float guestWarningUntil;
        private Transform roomProps;
        private Transform homePlanter;
        private readonly Dictionary<Transform, Vector3> bakerHomes = new();
        private readonly int[] shopVisits = new int[ShopNames.Length];
        private static readonly string[] Errands = { "광장 서쪽 골목의 장바구니", "카페 뒤뜰의 리본", "마을 동쪽 길의 반짝 씨앗" };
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
        private readonly int[] stampSequence = new int[5];
        private int stampIndex, stampProgress;
        private static readonly int[] StoryRequestChapters = { 2, 4, 6 };
        private static readonly string[] StoryResidents = { "두두", "와앙", "밤톨" };
        private static readonly string[] DailyNames = { "마을 산책 도장", "갓 구운 빵 홍보", "식물 친구 만나기" };
        private static readonly string[] DailyHints =
        {
            "서쪽 골목, 북쪽 과수원 길, 동쪽 덜컹상회 뒤뜰에서 산책 도장을 찍어요.",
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
            public Vector3? Investigate;
            public int Next;
            public float Suspicion, Lost, InvestigateUntil;
            public bool Chasing;
        }
        private static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out Color color); return color; }

        private sealed class Spot
        {
            private readonly Vector3 position;
            private readonly Transform movingTarget;
            public Vector3 Position => movingTarget != null ? movingTarget.position : position;
            public readonly string Text;
            public readonly Action Action;
            public readonly int Clue;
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

        private void Enter(Room destination, Vector3 arrival, bool save = true)
        {
            if (roomProps != null) Destroy(roomProps.gameObject);
            if (area != null)
            {
                foreach (Renderer wall in rearCameraWalls)
                    if (wall != null) wall.forceRenderingOff = false;
                foreach (Renderer wall in frontCameraWalls)
                    if (wall != null) wall.forceRenderingOff = false;
                if (leftCameraWall != null) leftCameraWall.forceRenderingOff = false;
                if (rightCameraWall != null) rightCameraWall.forceRenderingOff = false;
                if (cameraCeiling != null) cameraCeiling.forceRenderingOff = false;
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
            UpdateRoomBounds();
            roomProps = new GameObject("플레이 소품").transform;
            roomProps.SetParent(area,false);
            homePlanter = null;
            shopVisits[(int)room]++;
            hero.gameObject.SetActive(true);
            hero.position = arrival;
            hero.rotation = Quaternion.identity;
            cameraFocus = destination == Room.Village ? arrival : Vector3.zero;
            obstacles.Clear();
            spots.Clear();
            hiding = 0;
            guard = bench = resultModel = null;
            practiceBench = null;
            caughtUntil = 0;
            scolding = false;
            companion = null;
            guestWarningUntil = 0;
            walkers.Clear();
            baitTarget = null;
            baitDish = null;
            watches[0].Body = watches[1].Body = null;
            if (HasLayout) BindLayout(layouts[(int)room]);
            else if (room == Room.Village) { BuildVillage(); ExtendVillage(null); }
            else { BuildInterior(); ResizeInterior(area, (int)room); }
            if (room == Room.Village)
            {
                if (villagePlazaLayout && Blocked(hero.position, .35f))
                {
                    hero.position = FrontDoor(0) + FrontDoorOutward(0) * 1.65f;
                    cameraFocus = hero.position;
                }
                SpawnErrandFind();
                SpawnHiddenEntrance();
                SpawnCompanion();
                PopulateVillage();
            }
            else if (OnMission) SetupInfiltration();
            else if (Infiltration && guard != null)
            {
                guard.position = area.TransformPoint(new Vector3(1.6f,0,-1.25f));
                spots.Add(new Spot(guard.position, guard.name + " · 이야기",
                    () => Show(guard.name + ": 어서 와! 오늘은 편하게 둘러봐."), 0,guard));
            }
            if (room == Room.Home && HasLayout)
            {
                Transform stand = area.Find("도감 받침");
                practiceBench = stand;
                Transform oldBook = stand != null ? stand.Find("레시피 도감") : null;
                if (oldBook != null) oldBook.gameObject.SetActive(false);
                if (stand != null)
                    TrackRoomProp(Primitive(PrimitiveType.Cylinder, "연습 반죽 그릇", stand.localPosition + Vector3.up * .48f,
                        new(.58f,.03f,.47f), Cream));
            }
            ApplyScarf();
            if (room == Room.Home)
            {
                BuildHomeStorage();
                ApplyHomeDecoration();
            }
            rearCameraWalls.Clear();
            frontCameraWalls.Clear();
            leftCameraWall = rightCameraWall = cameraCeiling = null;
            if (room != Room.Village)
            {
                foreach (Transform prop in area)
                {
                    if (prop.name is "뒷벽" or "벽 띠" or "창문")
                    {
                        if (prop.TryGetComponent(out Renderer wall)) rearCameraWalls.Add(wall);
                    }
                    else if (prop.name == "왼쪽 벽") leftCameraWall = prop.GetComponent<Renderer>();
                    else if (prop.name == "오른쪽 벽") rightCameraWall = prop.GetComponent<Renderer>();
                    else if (prop.name == "천장") cameraCeiling = prop.GetComponent<Renderer>();
                    else if (prop.name is "앞벽" or "출입문" or "문손잡이")
                    {
                        if (prop.TryGetComponent(out Renderer wall)) frontCameraWalls.Add(wall);
                    }
                }
            }
            CollectBodies();
            if (save) Save();
        }

        // Interiors can be resized in the scene, so the walkable area comes from the walls themselves.
        private void UpdateRoomBounds()
        {
            Renderer left = area.Find("왼쪽 벽")?.GetComponent<Renderer>(), right = area.Find("오른쪽 벽")?.GetComponent<Renderer>();
            Renderer back = area.Find("뒷벽")?.GetComponent<Renderer>(), front = area.Find("앞벽")?.GetComponent<Renderer>();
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

        private void UpdateCameraWalls(Vector3 cameraPosition, bool cutaway)
        {
            foreach (Renderer wall in rearCameraWalls)
                if (wall != null) wall.forceRenderingOff = cutaway && cameraPosition.z >= wall.bounds.min.z - .15f;
            foreach (Renderer wall in frontCameraWalls)
                if (wall != null) wall.forceRenderingOff = cutaway && cameraPosition.z <= wall.bounds.max.z + .15f;
            if (leftCameraWall != null)
                leftCameraWall.forceRenderingOff = cutaway && cameraPosition.x <= leftCameraWall.bounds.max.x + .15f;
            if (rightCameraWall != null)
                rightCameraWall.forceRenderingOff = cutaway && cameraPosition.x >= rightCameraWall.bounds.min.x - .15f;
            if (cameraCeiling != null) cameraCeiling.forceRenderingOff = cutaway;
        }

        private Vector3 ConstrainIndoorCamera(Vector3 focus, Vector3 offset)
        {
            if (cameraCeiling == null) return offset;
            const float padding = .22f;
            Vector3 origin = area.position;
            float limit = 1;
            limit = Mathf.Min(limit, CameraWallFraction(focus.x, offset.x, origin.x + roomMin.x + padding, origin.x + roomMax.x - padding));
            limit = Mathf.Min(limit, CameraWallFraction(focus.y, offset.y, origin.y + padding, cameraCeiling.bounds.min.y - padding));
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
            if (!body.TryGetComponent(out CapsuleCollider capsule)) capsule = body.gameObject.AddComponent<CapsuleCollider>();
            capsule.center = center;
            capsule.height = height;
            capsule.radius = radius;
        }

        // Every character root carries a capsule, and the player may not walk through any of them, pets included.
        private void CollectBodies()
        {
            foreach (Transform part in area.GetComponentsInChildren<Transform>(true))
                if (part.Find("몸") != null && part.Find("머리") != null) AddCreatureBody(part);
            bodies = area.GetComponentsInChildren<CapsuleCollider>(true);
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
            foreach (Vector3 attempt in new[] { velocity, new Vector3(velocity.x,0,0), new Vector3(0,0,velocity.z) })
            {
                Vector3 next = Move(start, attempt, HeroRadius);
                if (BodyBlocks(start, next)) continue;
                hero.position = next;
                return;
            }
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
            if (progress.publicVisit) Notify("손님으로 입장했어요. 매장을 둘러볼 수 있어요.");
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

        private bool CanAdvanceErrand => progress.errand < 4 &&
            (progress.errand == 0 || (progress.finds & (1 << (progress.errand - 1))) != 0);

        private int Coins => Mathf.Max(0, 6 + progress.quest*2 + Mathf.Max(0,progress.errand-1)*6 + progress.dailyCoins
            + progress.goodwill/3 - progress.coinsSpent);
        private static readonly int[] ShopPrices = { 5, 7, 3, 6 };
        private bool HasBaitDish => (progress.purchases & (1 << 3)) != 0;

        private void BuyVillageItem(int item)
        {
            bool owned = (progress.purchases & (1 << item)) != 0;
            if (Coins < ShopPrices[item] || (item != 2 && owned) || (item == 2 && progress.pets == 0)) return;
            progress.coinsSpent += ShopPrices[item];
            if (item == 2) progress.treats++;
            else progress.purchases |= 1 << item;
            Save();
        }

        private void FeedCompanion() => FeedPet(progress.activePet, true);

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

        private void BuildHomeStorage()
        {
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

        private Vector3 PassageOutside(Room destination)
        {
            int index = destination == Room.Dessert ? 1 : 0;
            int shop = (int)destination - 1;
            return BackDoor(shop) + HiddenPassages[index] - (Shops[shop] + Vector3.forward * 2.5f);
        }

        private void SpawnHiddenEntrance()
        {
            if (Finished || Current.Kitchen is not (Room.Baguette or Room.Dessert)) return;
            Room destination = Current.Kitchen;
            Vector3 position = PassageOutside(destination);
            float side = destination == Room.Baguette ? 1 : -1;
            TrackRoomProp(Box("벽 아래 환기구",position + new Vector3(-side*.48f,.43f,0),
                new(.14f,.68f,.7f),Wood));
            TrackRoomProp(Box("쌓인 자루",position + new Vector3(-side*.29f,.29f,-.61f),
                new(.52f,.58f,.56f),C("#CEAB79")));
            spots.Add(new Spot(position,"좁은 틈으로 들어가기",() =>
            {
                Vector3 inside = new(side*5.9f,0,-2.2f);
                Vector3 scale = HasLayout ? layouts[(int)destination].root.lossyScale : InteriorScales[(int)destination];
                progress.publicVisit = false;
                Enter(destination,Vector3.Scale(inside,scale));
            },0));
        }

        private void SetupInfiltration()
        {
            scolding = false;
            Vector3 exit = new(room == Room.Baguette ? 5.9f : -5.9f,0,-2.2f);
            TrackRoomProp(Box("실내 환기구",new Vector3(Mathf.Sign(exit.x)*6.7f,.43f,exit.z),new(.12f,.68f,.7f),Wood));
            spots.Add(new Spot(Entrance,"환기구로 빠져나가기",() => Exit(true),0));
            if (!progress.evidenceDisposed)
            {
                Vector3 bin = room == Room.Baguette ? new(-5.6f,0,2.12f) : new(5.6f,0,.9f);
                TrackRoomProp(Primitive(PrimitiveType.Cylinder,"휴지통",bin + Vector3.up*.38f,new(.55f,.38f,.55f),C("#777869")));
                AddStealthTask(bin,"휴지통",() => ClueCount() == RequiredClues,
                    "버릴 게 아직 없어요.",() =>
                    {
                        progress.evidenceDisposed = true;
                        Notify("주머니 속 쪽지를 몰래 버렸어요.");
                    });
            }
            if (!progress.sampleStolen)
            {
                Vector3 tray = room == Room.Baguette ? new(1.9f,0,3.3f) : new(-5.55f,0,2.35f);
                TrackRoomProp(Box("시식용 빵 받침",tray+Vector3.up*.43f,new(.69f,.85f,.65f),Wood));
                GameObject sample = Primitive(PrimitiveType.Sphere,"시식용 빵",tray+Vector3.up*.96f,new(.53f,.25f,.38f),Gold);
                TrackRoomProp(sample);
                AddStealthTask(tray,"시식용 빵 훔치기",() => true,"",() =>
                    {
                        progress.sampleStolen = true;
                        sample.SetActive(false);
                        // Holding the owner's notes while stealing gives the thief away.
                        if (ClueCount() > 0 && !progress.evidenceDisposed) StartScolding();
                        else Notify("시식용 빵을 챙겼어요.");
                    });
            }
            if (room == Room.Baguette) return;
            Vector3[] route =
            {
                new(5.65f,0,-3.65f), new(5.65f,0,.5f), new(2.05f,0,.5f), new(2.05f,0,-3.65f)
            };
            for (int i = 0; i < route.Length; i++) route[i] = area.TransformPoint(route[i]);
            watches[1].Body = Creature("순찰 직원 · 따끔이",
                Accents[(int)room-1],C("#C9A5A6"),roomProps);
            watches[1].Route = route;
            ResetWatch(watches[1],1);
        }

        private void AddStealthTask(Vector3 position, string label, Func<bool> ready, string hint, Action complete)
        {
            Spot spot = null;
            spot = new Spot(area.TransformPoint(position),label,() =>
            {
                if (!ready()) { Notify(hint); return; }
                spots.Remove(spot);
                complete();
                Save();
            },0);
            spots.Add(spot);
        }

        private void AddTemporarySpot(Vector3 position, string label, Action action)
        {
            Spot spot = null;
            spot = new Spot(position,label,() => { spots.Remove(spot); action(); },0);
            spots.Add(spot);
        }

        private void SpawnErrandFind()
        {
            int index = progress.errand - 1;
            if (index < 0 || index >= Errands.Length || (progress.finds & (1 << index)) != 0) return;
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
            Save();
            if (progress.errand == 4) Notify("게시판 의뢰를 모두 해결했어요! 마을이 고마워해요.");
            else SpawnErrandFind();
        }

        private void SpawnCompanion()
        {
            if (companion != null || room != Room.Village || progress.activePet < 0) return;
            companion = PlantFriend(PetName, progress.activePet, roomProps);
            companion.localScale = Vector3.one * .42f;
            companion.position = hero.position - hero.forward * 1.2f;
        }

        private void AdoptPet(int kind, string name)
        {
            progress.pets |= 1 << kind;
            progress.petNames[kind] = name;
            progress.petFullness[kind] = 100;
            Vector3 position = hero.position - hero.forward * 1.2f;
            VillageWalker wild = walkers.Find(walker => walker.Animal && walker.Index == kind);
            if (wild != null)
            {
                position = wild.Body.position;
                walkers.Remove(wild);
                spots.Remove(wild.Spot);
                Destroy(wild.Body.gameObject);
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
            Vector3 direction = hero.position - companion.position;
            // A starving pet sits down and waits to be fed.
            if (direction.sqrMagnitude <= 1.5f || fullness <= 0) return;
            companion.rotation = Quaternion.LookRotation(direction);
            if (direction.sqrMagnitude > 49 && fullness >= HungryLevel)
            {
                companion.position = hero.position - hero.forward * 1.2f;
                return;
            }
            float speed = fullness < HungryLevel ? 2.2f : 5.3f;
            companion.position = Move(companion.position, direction.normalized * (speed * dt), .15f);
        }

        private void FeedPet(int kind, bool treat)
        {
            if (kind < 0 || (progress.pets & (1 << kind)) == 0) return;
            if (treat ? progress.treats == 0 : progress.samples == 0) return;
            if (treat) { progress.treats--; progress.treatsFed++; }
            else progress.samples--;
            progress.petFullness[kind] = Mathf.Min(100, progress.petFullness[kind] + (treat ? 45 : 25));
            Save();
            Notify(Josa(progress.petNames[kind], "이", "가") + " 맛있게 먹었어요!");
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
                AddSpot(book + Vector3.back*.65f, "연습 작업대", Interaction.Book, UsePracticeBench, parent: stand);
                if (Finished) MakeResultModel(7);
                return;
            }
            Vector3 baker = new(-2.6f,0,1.5f);
            string name = room == Room.Bread ? "몽실" : "라떼";
            Transform bakerModel = Creature(name, accent, Cream, area);
            bakerModel.position = baker;
            AddSpot(Application.isPlaying ? VaryBakerPosition(bakerModel) : baker, name + "와 이야기", Interaction.Baker, TalkBaker, parent: bakerModel);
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
            // One cupboard near each group of notes, so the siren never leaves the thief without cover.
            foreach (Vector3 hideout in new[] { new Vector3(-5.7f,0,-3.3f), new Vector3(5.7f,0,-3.3f), new Vector3(-5.6f,0,3.6f) })
            {
                Transform cupboard = Box("숨는 찬장", hideout + Vector3.up*.85f, new(1.15f,1.7f,.72f), Accents[(int)room - 1], true).transform;
                AddSpot(hideout + Vector3.back*.55f, "찬장에 숨기", Interaction.Hide, ToggleHide, parent: cupboard);
            }
            Vector3[] clues = { new(-4.5f,0,1.1f), new(4.85f,0,-2.5f), new(-.9f,0,4.1f) };
            for (int i = 0; i < RequiredClues && (OnMission || !Application.isPlaying); i++)
            {
                int bit = 1 << i;
                if ((progress.clues & bit) != 0) continue;
                var paper = Box("쪽지", clues[i] + Vector3.up*.17f, new(.48f,.15f,.36f), C("#F6D46F"));
                int index = i;
                AddSpot(clues[i], "쪽지 줍기", Interaction.Clue, () => CollectClue(index, paper), i, paper.transform, paper);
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

        private void ToggleHide()
        {
            hiding = 1 - hiding;
            hero.gameObject.SetActive(hiding == 0);
            Notify(hiding == 1 ? "찬장에 숨었어요. E 키로 나오기." : "찬장에서 나왔어요.");
        }

        private void CollectClue(int index, GameObject paper)
        {
            if (!OnMission) return;
            string[] notes = room == Room.Baguette
                ? new[] { "발효시킨 담백한 반죽, 끝맛은 살짝 짭짤하게", "길게 빚어서 겉은 바삭하게" }
                : new[] { "발효 없이 만드는 고소한 시트", "상큼한 과일 맛은 가운데에", "단맛은 속 재료에서만 내기" };
            progress.clues |= 1 << index;
            if (paper != null) paper.SetActive(false);
            Vector3 alarm = paper != null ? paper.transform.position : hero.position;
            alarm.y = 0;
            // The shelf is wired to a siren: everyone on patrol comes to check the spot.
            foreach (Watch watch in watches)
            {
                if (watch.Body == null || watch.Chasing) continue;
                watch.Investigate = alarm;
                watch.InvestigateUntil = -1;
            }
            Notify("삐용삐용! 사이렌이 울렸어요.  단서 · " + notes[index]);
            Save();
        }

        private void StartScolding()
        {
            Watch owner = watches[0];
            if (owner.Body == null) return;
            scolding = true;
            owner.Chasing = true;
            owner.Suspicion = DetectionThreshold;
            owner.LastSeen = hero.position;
            owner.Lost = 0;
            Notify(owner.Body.name + ": 거기 서! 내 쪽지까지 들고 빵을 훔쳐?!");
        }

        private void ResetGuard()
        {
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
            watch.Chasing = false;
            watch.Investigate = null;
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
                    string owner = watch.Body.name;
                    Enter(room,Entrance);
                    caughtUntil = Now + 1.05f;
                    Show(owner + ": 내 쪽지를 몰래 들고 다니면서 빵까지 훔치다니! 빵은 돌려받을게. 썩 나가!");
                    return;
                }
                hero.position = Entrance;
                caughtUntil = Now + 1.05f;
                foreach (Watch patrolWatch in watches)
                    if (patrolWatch.Body != null) ResetWatch(patrolWatch,0);
                Notify("들켰다! 환기구로 돌아왔어요. 챙긴 물건은 그대로예요.");
                Save();
                return;
            }
        }

        private bool AdvanceWatch(Watch watch, bool moving, bool sneaking, float dt)
        {
            Vector3 delta = hero.position - watch.Body.position;
            float range = sneaking ? 3.1f : room == Room.Baguette ? 5.7f : 7f;
            bool sees = delta.sqrMagnitude < range*range &&
                Vector3.Dot(watch.Body.forward,delta.normalized) > (sneaking ? .78f : .57f);
            bool hears = moving && delta.sqrMagnitude < (Running ? 9f : 2.9f);
            bool visible = hiding == 0 && (sees || hears) && !BlockedSight(watch.Body.position,hero.position);
            if (scolding && watch == watches[0])
            {
                // The angry owner knows where the thief is unless they hide; hiding long enough shakes them off.
                if (hiding == 0) { watch.LastSeen = hero.position; watch.Lost = 0; }
                else if ((watch.Lost += dt) >= 4)
                {
                    scolding = watch.Chasing = false;
                    watch.Suspicion = 0;
                    Notify(watch.Body.name + ": 어디 갔지...? 분명 여기 있었는데.");
                }
            }
            else if (visible)
            {
                watch.LastSeen = hero.position;
                watch.Lost = 0;
                watch.Suspicion = Mathf.Min(DetectionThreshold,watch.Suspicion + dt*(sneaking ? .35f : 1));
                if (watch.Suspicion >= DetectionThreshold) watch.Chasing = true;
            }
            else
            {
                watch.Lost += dt;
                if (!watch.Chasing) watch.Suspicion = Mathf.Max(0,watch.Suspicion-dt*.52f);
                if (watch.Chasing && watch.Lost >= 3.75f) { watch.Chasing = false; watch.Suspicion = 0; }
            }
            if (watch.Chasing && hiding == 0 && delta.sqrMagnitude < .67f && !BlockedSight(watch.Body.position,hero.position))
                return true;
            bool investigating = !watch.Chasing && watch.Investigate.HasValue;
            Vector3 target = watch.Chasing ? watch.LastSeen : investigating ? watch.Investigate.Value : watch.Route[watch.Next];
            Vector3 direction = target - watch.Body.position;
            if (direction.sqrMagnitude < .09f)
            {
                if (investigating)
                {
                    // Look around the siren spot for a moment, then go back on patrol.
                    if (watch.InvestigateUntil < 0) watch.InvestigateUntil = Now + 2.6f;
                    watch.Body.Rotate(0,140*dt,0);
                    if (Now >= watch.InvestigateUntil) watch.Investigate = null;
                }
                else if (!watch.Chasing) watch.Next = (watch.Next + 1) % watch.Route.Length;
                return false;
            }
            watch.Body.rotation = Quaternion.LookRotation(direction);
            float speed = watch.Chasing ? (scolding ? 3.9f : 5.1f) : investigating ? 3.2f : room == Room.Baguette ? 1.85f : 2.35f;
            watch.Body.position = Move(watch.Body.position,direction.normalized * Mathf.Min(direction.magnitude,dt*speed),.22f);
            return false;
        }

        private bool BlockedSight(Vector3 from, Vector3 to)
        {
            int samples = Mathf.CeilToInt(Vector3.Distance(from, to) / .15f);
            for (int i = 1; i < samples; i++)
                if (Blocked(Vector3.Lerp(from, to, (float)i / samples), 0)) return true;
            return false;
        }

        private bool Blocked(Vector3 p, float radius)
        {
            foreach (Rect rect in obstacles)
                if (p.x > rect.xMin - radius && p.x < rect.xMax + radius &&
                    p.z > rect.yMin - radius && p.z < rect.yMax + radius) return true;
            return false;
        }

        private Vector3 Move(Vector3 p, Vector3 velocity, float radius)
        {
            Vector3 next = p;
            bool village = room == Room.Village;
            Vector3 origin = area.position;
            next.x = Mathf.Clamp(p.x + velocity.x, village ? -20 : origin.x + roomMin.x + .32f, village ? 30 : origin.x + roomMax.x - .32f);
            if (Blocked(next, radius)) next.x = p.x;
            next.z = Mathf.Clamp(p.z + velocity.z, village ? -18 : origin.z + roomMin.y + .24f, village ? 17 : origin.z + roomMax.y - .26f);
            if (Blocked(next, radius)) next.z = p.z;
            return next;
        }

        private Spot Nearest()
        {
            Spot nearest = null;
            float distance = 1.45f * 1.45f;
            foreach (Spot spot in spots)
            {
                if (spot.Clue != 0 && (progress.clues & spot.Clue) != 0) continue;
                float squared = (spot.Position - hero.position).sqrMagnitude;
                if (squared >= distance) continue;
                distance = squared;
                nearest = spot;
            }
            return nearest;
        }

        private void Interact() => Nearest()?.Action();

        // During a break-in the thief may leave through the vent or simply walk out the front door.
        private void Exit(bool throughPassage)
        {
            int index = (int)room - 1;
            bool stealth = OnMission;
            bool escaped = stealth && progress.fieldBake;
            float doorClearance = villagePlazaLayout && index == 0 ? 1.65f : .5f;
            Vector3 arrival = stealth && throughPassage ? PassageOutside(room) : FrontDoor(index) + FrontDoorOutward(index) * doorClearance;
            if (escaped) Complete();
            progress.publicVisit = false;
            Enter(Room.Village,arrival);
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
            mode = ScreenMode.Practice;
        }

        private void TalkBaker()
        {
            if (Finished || room != Current.Kitchen) { Show("제빵사: 어서 와! 오늘도 고소한 냄새가 좋지?"); return; }
            if (progress.pending == progress.quest)
            {
                string bread = Current.Name;
                Complete();
                Show("완벽해! " + bread + " 만드는 법을 도감에 적어 두렴.");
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
            mode = ScreenMode.Daily;
        }

        private void TalkStoryResident(int index)
        {
            string name = StoryResidents[index];
            if (progress.quest != StoryRequestChapters[index])
            {
                Show(name + ": 안녕! 오늘은 마을에 어떤 빵 냄새가 나는지 둘러보고 있어.");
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

        private void AddVillageWalker(string name, int index, bool animal, params Vector3[] route)
        {
            if (animal && (progress.pets & (1 << index)) != 0) return;
            Transform body = animal ? PlantFriend(name,index,roomProps) : Creature(name,Accents[index+1],Cream,roomProps);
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
                : new Spot(body.position,"빵 나눠 주기 · "+name,() => PromoteBakery(walker),0,body);
            spots.Add(walker.Spot);
        }

        private void UpdateVillageWalkers(float dt)
        {
            foreach (VillageWalker walker in walkers)
            {
                bool lured = walker == baitTarget && baitDish != null;
                Vector3 target = lured ? baitDish.transform.position : walker.Route[walker.Next];
                target.y = 0;
                Vector3 delta = target - walker.Body.position;
                if (delta.sqrMagnitude < .15f)
                {
                    if (lured) CompleteBreadBait(walker);
                    else walker.Next = (walker.Next+1) % walker.Route.Length;
                    continue;
                }
                walker.Body.rotation = Quaternion.LookRotation(delta);
                float speed = lured ? 2.25f : walker.Animal ? .9f : 1.3f;
                walker.Body.position = Move(walker.Body.position,delta.normalized*Mathf.Min(delta.magnitude,speed*dt),.13f);
            }
        }

        private void PromoteBakery(VillageWalker walker)
        {
            RefreshDaily();
            int bit = 1 << walker.Index;
            if ((progress.promotedToday & bit) != 0) { Notify(walker.Body.name + "에게는 오늘 이미 빵을 건넸어요."); return; }
            if (progress.samples <= (baitDish != null ? 1 : 0))
            {
                Notify("나눠 줄 빵이 없어요. 작업대에서 빵을 직접 구워요.");
                return;
            }
            progress.samples--;
            progress.promotedToday |= bit;
            progress.goodwill++;
            CountDailyAction(1);
            Save();
            Notify(walker.Body.name + "에게 우리 빵집을 알렸어요. 호감도 +1");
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
            baitDish = Primitive(PrimitiveType.Cylinder,"빵 미끼 접시",hero.position + Vector3.up*.07f,
                new(.5f,.035f,.5f),Cream,roomProps);
            Primitive(PrimitiveType.Sphere,"미끼 빵",new(0,1.2f,0),new(.55f,.7f,.55f),Gold,baitDish.transform);
            Notify("접시를 놓았어요. 식물 친구가 가까이 올 때까지 기다려요.");
        }

        private void CompleteBreadBait(VillageWalker walker)
        {
            RefreshDaily();
            progress.samples--;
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
                else if (guestWarningUntil == 0) guestWarningUntil = Now + 3;
                return;
            }
            if (!progress.prologue) { Notify("먼저 연습 작업대 위의 편지를 읽어 보세요."); return; }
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

        private void UpdateGuestOwner(float dt)
        {
            if (guestWarningUntil == 0 || guard == null) return;
            Vector3 direction = hero.position - guard.position;
            if (direction.sqrMagnitude <= 1.35f*1.35f || Now >= guestWarningUntil)
            {
                if (direction.sqrMagnitude > .01f) guard.rotation = Quaternion.LookRotation(direction);
                guestWarningUntil = 0;
                Show(guard.name + ": 잠깐! 작업대에 손대면 안 돼요. 손님은 매장만 둘러봐 주세요.");
                return;
            }
            guard.rotation = Quaternion.LookRotation(direction);
            guard.position = Move(guard.position,direction.normalized * Mathf.Min(direction.magnitude,2.8f*dt),.22f);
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
            resultModel.position = BakeStation.TransformPoint(new Vector3(0,.735f,.04f));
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
