using System;
using System.Collections.Generic;
using UnityEngine;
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
        private static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out Color color); return color; }

        private sealed class Spot
        {
            public readonly Vector3 Position;
            public readonly string Text;
            public readonly Action Action;
            public readonly int Clue;
            public Spot(Vector3 position, string text, Action action, int clue)
            {
                Position = position;
                Text = text;
                Action = action;
                Clue = clue;
            }
        }

        private Vector3 FrontDoor(int shop) => DoorLocation(shop, Interaction.FrontDoor, Shops[shop] + new Vector3(0, 0, -2.5f));
        private Vector3 BackDoor(int shop) => DoorLocation(shop, Interaction.BackDoor, Shops[shop] + new Vector3(0, 0, 2.5f));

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
            hero.gameObject.SetActive(true);
            hero.position = arrival;
            hero.rotation = Quaternion.identity;
            cameraFocus = destination == Room.Village ? arrival : Vector3.zero;
            obstacles.Clear();
            spots.Clear();
            hiding = 0;
            guard = bench = resultModel = null;
            caughtUntil = 0;
            if (HasLayout) BindLayout(layouts[(int)room]);
            else if (room == Room.Village) BuildVillage();
            else BuildInterior();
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
            if (save) Save();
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
            limit = Mathf.Min(limit, CameraWallFraction(focus.x, offset.x, origin.x - 6.77f + padding, origin.x + 6.77f - padding));
            limit = Mathf.Min(limit, CameraWallFraction(focus.y, offset.y, origin.y + padding, cameraCeiling.bounds.min.y - padding));
            limit = Mathf.Min(limit, CameraWallFraction(focus.z, offset.z, origin.z - 5.34f + padding, origin.z + 5.34f - padding));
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

        private Transform Creature(string label, Color fur, Color scarf, Transform parent)
        {
            var root = new GameObject(label).transform;
            root.SetParent(parent, false);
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

                string sign = i == 0 && Finished ? "별꽃 빵집 · OPEN" : ShopNames[i + 1];
                AddSpot(FrontDoor(i), sign, Interaction.FrontDoor, () => Visit(index, false), i);
                if (i is 2 or 4)
                {
                    Box("뒷문", p + new Vector3(0,.85f,2.04f), new(1.04f,1.7f,.16f), Accents[i]);
                    AddSpot(BackDoor(i), sign + " 뒷문", Interaction.BackDoor, () => Visit(index, true), i);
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
            Transform residentModel = Creature("밤톨", C("#C98D6F"), C("#8A6E9E"), area);
            residentModel.position = resident;
            AddSpot(resident, "밤톨과 이야기", Interaction.Resident, TalkResident, parent: residentModel);
        }

        private void Visit(int index, bool back)
        {
            Room destination = (Room)(index + 1);
            if (destination is Room.Baguette or Room.Dessert)
            {
                if (Finished || destination != Current.Kitchen) { Notify("지금은 문이 닫혀 있어요."); return; }
                if (!back) { Notify("문이 잠겼어요. 가게 뒤편을 살펴보세요."); return; }
            }
            Enter(destination, Arrival(destination));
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

            AddSpot(new Vector3(0,0,-4.85f), "마을로 나가기", Interaction.Exit, Exit, parent: mat);
            if (recording != null) recording.spawn = Marker("입장 · 체크포인트", new Vector3(0,0,-4.4f), mat);
            AddSpot(Table + new Vector3(0,0,-1), "작업대", Interaction.Workbench, UseBench, parent: bench);
            if (Infiltration) { BuildInfiltration(); return; }
            if (room == Room.Home)
            {
                Vector3 book = new(-2.45f,0,1.9f);
                Transform stand = Box("도감 받침", book + Vector3.up*.43f, new(1.25f,.85f,.8f), Wood, true).transform;
                Box("레시피 도감", book + Vector3.up*.92f, new(.72f,.14f,.5f), accent).transform.SetParent(stand, true);
                AddSpot(book + Vector3.back*.65f, "레시피 도감 펼치기", Interaction.Book, OpenBook, parent: stand);
                if (Finished) MakeResultModel(7);
                return;
            }
            Vector3 baker = new(-2.6f,0,1.5f);
            string name = room == Room.Bread ? "모아" : "벨라";
            Transform bakerModel = Creature(name, accent, Cream, area);
            bakerModel.position = baker;
            AddSpot(baker, name + "와 이야기", Interaction.Baker, TalkBaker, parent: bakerModel);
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
            Vector3 hideout = new(-5.7f,0,-3.3f);
            Transform cupboard = Box("숨는 찬장", hideout + Vector3.up*.85f, new(1.15f,1.7f,.72f), Accents[(int)room - 1], true).transform;
            AddSpot(hideout + Vector3.back*.55f, "찬장에 숨기", Interaction.Hide, ToggleHide, parent: cupboard);
            Vector3[] clues = { new(-4.5f,0,1.1f), new(4.85f,0,-2.5f), new(-.9f,0,4.1f) };
            for (int i = 0; i < RequiredClues; i++)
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
            guard = Creature(room == Room.Baguette ? "루핀" : "로제", Accents[(int)room-1], Cream, area);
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
            string[] notes = room == Room.Baguette
                ? new[] { "가루·물·이스트·소금", "길게 성형해서 바삭하게 굽기" }
                : new[] { "밀가루와 버터로 반죽", "딸기 크림은 가운데에", "오븐에 굽고 크림으로 마무리" };
            progress.clues |= 1 << index;
            if (paper != null) paper.SetActive(false);
            Notify("단서 · " + notes[index]);
            Save();
        }

        private void ResetGuard()
        {
            guard.position = patrol[0];
            guard.rotation = Quaternion.LookRotation(patrol[1] - patrol[0]);
            patrolIndex = 1;
            suspicion = lost = 0;
            chasing = hasLastSeen = false;
        }

        private void UpdateGuard(float dt)
        {
            if (guard == null) return;
            Vector3 delta = hero.position - guard.position;
            bool visible = hiding == 0 && delta.sqrMagnitude < 25 &&
                Vector3.Dot(guard.forward, delta.normalized) > .707f && !BlockedSight(guard.position, hero.position);
            if (visible)
            {
                lastSeen = hero.position;
                hasLastSeen = true;
                lost = 0;
                suspicion = Mathf.Min(1.5f, suspicion + dt);
                if (suspicion >= 1.5f) chasing = true;
            }
            else
            {
                lost += dt;
                if (!chasing) suspicion = Mathf.Max(0, suspicion - dt * .9f);
                if (chasing && lost >= 3) { chasing = hasLastSeen = false; suspicion = 0; }
            }
            if (chasing && hiding == 0 && delta.sqrMagnitude < .67f && !BlockedSight(guard.position, hero.position))
            {
                hero.position = Entrance;
                caughtUntil = Now + 1.05f;
                ResetGuard();
                Notify("들켰다! 뒷문으로 돌아왔어요. 주운 단서는 그대로예요.");
                Save();
                return;
            }
            Vector3 target = chasing && hasLastSeen ? lastSeen : patrol[patrolIndex];
            Vector3 direction = target - guard.position;
            if (direction.sqrMagnitude < .09f)
            {
                if (!chasing) patrolIndex = (patrolIndex + 1) % patrol.Length;
                return;
            }
            guard.rotation = Quaternion.LookRotation(direction);
            guard.position = Move(guard.position, direction.normalized * Mathf.Min(direction.magnitude, dt * (chasing ? 3.75f : 1.85f)), .22f);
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
            next.x = Mathf.Clamp(p.x + velocity.x, room == Room.Village ? -20 : -6.45f, room == Room.Village ? 20 : 6.45f);
            if (Blocked(next, radius)) next.x = p.x;
            next.z = Mathf.Clamp(p.z + velocity.z, room == Room.Village ? -18 : -5.1f, room == Room.Village ? 17 : 5.08f);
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

        private void Exit()
        {
            int index = (int)room - 1;
            bool escaped = OnMission && progress.fieldBake;
            if (escaped) Complete();
            Enter(Room.Village, Infiltration ? BackDoor(index) + Vector3.forward * .5f : FrontDoor(index) + Vector3.back * .5f);
            if (escaped) Show("무사히 탈출했어요! 배운 기술을 도감에 기록했어요.");
        }

        private void OpenBook()
        {
            if (!progress.prologue)
            {
                progress.prologue = true;
                Save();
                Show("텅 빈 도감에 첫 장을 채워 보자. 햇살 빵집의 모아가 일손을 구하고 있다.");
                return;
            }
            mode = ScreenMode.Book;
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
            if (RejectOtherBread("모아")) return;
            if (room == Room.Cafe && !progress.puzzle)
            {
                puzzleIndex = 0;
                feedback = "";
                mode = ScreenMode.Puzzle;
                return;
            }
            progress.accepted = true;
            Save();
            Show(Current.Hint + "\n\n준비되면 작업대에서 E 키를 눌러요.");
        }

        private void TalkResident()
        {
            if (Finished || Current.Kitchen != Room.Home || progress.quest == 7)
            {
                Show("밤톨: 골목마다 빵 냄새가 달라. 네가 구울 빵은 어떤 냄새일까?");
                return;
            }
            if (progress.pending == progress.quest)
            {
                string bread = Current.Name;
                Complete();
                Show("밤톨: 이 맛이야! " + bread + " 한 조각 더 먹어도 돼?");
                return;
            }
            if (RejectOtherBread("밤톨")) return;
            progress.accepted = true;
            Save();
            Show(Current.Hint + "\n\n내 빵집의 작업대에서 만들어요.");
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
            if (!progress.prologue) { Notify("먼저 빈 도감을 펼쳐 보세요."); return; }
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
            if (progress.pending == progress.quest) { Notify(OnMission ? "완성했어요. 뒷문으로 나가세요!" : "완성한 빵을 의뢰인에게 가져가세요."); return; }
            if (OnMission && ClueCount() < RequiredClues) { Notify("쪽지를 모두 모아야 제조법을 알 수 있어요."); return; }
            if (!OnMission && progress.quest != 7 && !progress.accepted) { Notify("먼저 의뢰를 받아요."); return; }
            StartBake();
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
            resultModel.position = bench.TransformPoint(new Vector3(0,.735f,.04f));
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
        }
    }
}
