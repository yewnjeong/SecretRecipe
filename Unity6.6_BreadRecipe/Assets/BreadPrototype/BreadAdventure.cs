using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BreadPrototype
{
    public sealed partial class BreadAdventure : MonoBehaviour
    {
        private enum Room { Village, Home, Bread, Baguette, Cafe, Dessert }
        private enum ScreenMode { Explore, Dialogue, Book, Puzzle, Baking, Ending }
        private enum Step { Ingredients, Knead, Shape, Oven, Result }

        private sealed class Recipe
        {
            public readonly string Name, Hint, Shape;
            public readonly Room Kitchen;
            public readonly int Ingredients, Techniques;

            public Recipe(string name, Room kitchen, int ingredients, int techniques, string hint, string shape)
            {
                Name = name;
                Kitchen = kitchen;
                Ingredients = ingredients;
                Techniques = techniques;
                Hint = hint;
                Shape = shape;
            }
        }

        // Ingredients: flour, water, yeast, butter, strawberry cream, salt.
        // Techniques: fermentation, crisp baking, butter folds, filling.
        private static readonly Recipe[] Recipes =
        {
            new("식빵", Room.Bread, 7, 0, "모아: 밀가루, 물, 이스트를 담아 보렴. 천천히 발효하면 속이 폭신해진단다.", "반죽을 틀에 넣기"),
            new("바게트", Room.Baguette, 39, 0, "쪽지: 밀가루, 물, 이스트, 소금. 길게 성형한 뒤 겉을 바삭하게 굽는다.", "반죽을 길게 늘이기"),
            new("깜빠뉴", Room.Home, 39, 3, "밤톨: 속은 폭신하고 겉은 깨물면 바삭한 빵을 만들어 줘. 밀가루, 물, 이스트, 소금이면 돼.", "둥글게 말기"),
            new("크루아상", Room.Cafe, 15, 0, "벨라: 밀가루, 물, 이스트에 버터를 넣고 반죽을 접어 얇은 결을 만들어 봐.", "버터 반죽 접기"),
            new("버터 결 식빵", Room.Home, 15, 5, "밤톨: 폭신한 식빵을 찢었을 때 버터 향이 나는 결이 보이면 좋겠어. 밀가루, 물, 이스트, 버터가 필요해.", "접은 반죽을 틀에 넣기"),
            new("케이크", Room.Dessert, 25, 0, "쪽지: 밀가루와 버터로 반죽을 만들고 딸기 크림을 가운데 채운다.", "딸기 크림 채우기"),
            new("딸기 크림 크루아상", Room.Home, 31, 12, "밤톨: 겉에는 버터 결이 바삭하고 속에는 딸기 크림이 가득했으면 해. 밀가루, 물, 이스트, 버터, 딸기 크림을 써 봐.", "크림을 넣어 말기"),
            new("별꽃빵", Room.Home, 63, 15, "도감: 폭신한 반죽 안에 버터 결과 딸기 필링을 담고, 바삭한 별을 따로 구워 얹자. 재료 여섯 가지를 모두 사용한다.", "꽃 반죽 빚기")
        };

        private static readonly string[] ShopNames =
            { "별가루 마을", "내 빵집", "햇살 빵집", "달그림자 빵집", "버터구름 카페", "비밀정원 디저트숍" };
        private static readonly string[] Targets =
        {
            "햇살 빵집의 모아를 도와 식빵을 굽자.",
            "달그림자 빵집 뒷문으로 들어가 단서 2개를 찾자.",
            "광장의 밤톨에게 깜빠뉴 의뢰를 듣자.",
            "버터구름 카페의 시식 행사에서 접기 기술을 배우자.",
            "광장의 밤톨에게 버터 결 식빵 의뢰를 듣자.",
            "비밀정원 디저트숍 뒷문으로 들어가 단서 3개를 찾자.",
            "광장의 밤톨에게 딸기 크림 크루아상 의뢰를 듣자.",
            "내 빵집에서 별꽃빵을 완성해 진열하자."
        };
        private static readonly string[] Ingredients = { "밀가루", "물", "이스트", "버터", "딸기 크림", "소금" };
        private static readonly string[] Techniques = { "부드러운 발효", "바삭한 굽기", "버터 층 접기", "달콤한 필링" };
        private static readonly string[] Roles = { "폭신한 반죽", "바삭한 별 장식", "버터 결", "딸기 필링" };
        private static readonly int[] BasicRecipes = { 0, 1, 3, 5 };
        private static readonly string[] FailedBreads = { "돌멩이 번", "꼬불 반죽", "보랏빛 빵" };
        private const float MouseLookSensitivity = .18f;
        private const string SaveKey = "BreadPrototype.Save.v1";

        [Serializable]
        private sealed class Progress
        {
            public bool prologue, accepted, puzzle, fieldBake;
            public int quest, learned, failures, clues, room;
            public int pending = -1;
            public Vector3 position;
        }

        private Progress progress = new();
        private Room room;
        private ScreenMode mode;
        private Step step;
        [SerializeField] private Camera view;
        [SerializeField] private Transform hero;
        private Transform area, guard, bench, resultModel;
        private Vector3 cameraFocus, cameraOffset, lastSeen;
        private float cameraYaw, cameraPitch = 42;
        private bool cameraReleased, cameraCursorLocked;
        private bool useHighCamera;
        private Vector3[] patrol;
        private int patrolIndex, hiding, puzzleIndex;
        private float suspicion, lost, caughtUntil, noticeUntil;
        private bool chasing, hasLastSeen, leavingEnding;
        private string dialogue, notice, feedback;
        private int ingredientMask, techniqueMask, kneads, shapes, ovenMisses, result, bakeRecipe;
        private readonly int[] roleChoices = { -1, -1, -1, -1 };
        private float stageTime, endingTime, lastSaved;
        private int dragIngredient = -1;
        private Vector2? shapeStart;
        private Font koreanFont;

        private Recipe Current => Recipes[Mathf.Min(progress.quest, Recipes.Length - 1)];
        private bool Finished => progress.quest == Recipes.Length;
        private bool Infiltration => room is Room.Baguette or Room.Dessert;
        private bool OnMission => !Finished && room == Current.Kitchen && Infiltration;
        private int RequiredClues => room == Room.Baguette ? 2 : 3;
        private Vector3 Entrance => Arrival(room);
        private static float Now => Time.unscaledTime;

        private void Start()
        {
            Application.targetFrameRate = 60;
            Load();
            CreateWorld();
            Room initialRoom = (Room)progress.room;
            Enter(initialRoom, PlayerPrefs.HasKey(SaveKey) ? progress.position : Arrival(initialRoom));
            if (!progress.prologue)
            {
                Show("오래 비어 있던 작은 빵집. 먼지 쌓인 작업대 옆에 빈 레시피 도감이 놓여 있다.\n\n가까이 가서 E 키로 도감을 펼쳐 보자.");
            }
        }

        private void Load()
        {
            string json = PlayerPrefs.GetString(SaveKey, "");
            if (json.Length > 0)
            {
                try { progress = JsonUtility.FromJson<Progress>(json) ?? new Progress(); }
                catch (ArgumentException) { progress = new Progress(); }
            }
            else
            {
                progress.room = (int)Room.Home;
                progress.position = Arrival(Room.Home);
            }
            progress.quest = Mathf.Clamp(progress.quest, 0, Recipes.Length);
            progress.room = Mathf.Clamp(progress.room, 0, ShopNames.Length - 1);
        }

        private void Save()
        {
            if (hero == null) return;
            progress.room = (int)room;
            progress.position = OnMission ? Entrance : hero.position;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(progress));
            PlayerPrefs.Save();
            lastSaved = Now;
        }

        private void OnApplicationQuit() => Save();

        private void Update()
        {
            if (hero == null) return;
            Keyboard keys = Keyboard.current;
            CaptureUIInput();
            bool escape = keys?.escapeKey.wasPressedThisFrame == true;
            if (mode == ScreenMode.Ending)
            {
                if (Now - endingTime >= 24 || escape) EndCredits();
                return;
            }
            if (escape && mode != ScreenMode.Explore)
            {
                CloseOverlay();
                return;
            }
            if (keys?.tabKey.wasPressedThisFrame == true && mode is ScreenMode.Explore or ScreenMode.Book)
                mode = mode == ScreenMode.Explore ? ScreenMode.Book : ScreenMode.Explore;
            if (mode == ScreenMode.Dialogue && keys?.eKey.wasPressedThisFrame == true)
                mode = ScreenMode.Explore;
            else if (mode == ScreenMode.Explore && Now >= caughtUntil)
            {
                if (keys?.vKey.wasPressedThisFrame == true)
                    useHighCamera = !useHighCamera;
                UpdateCameraInput(escape);
                if (hiding == 0 && keys != null)
                {
                    float x = Axis(keys.dKey.isPressed || keys.rightArrowKey.isPressed, keys.aKey.isPressed || keys.leftArrowKey.isPressed);
                    float z = Axis(keys.wKey.isPressed || keys.upArrowKey.isPressed, keys.sKey.isPressed || keys.downArrowKey.isPressed);
                    Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
                    Vector3 right = Vector3.Cross(Vector3.up, forward);
                    Vector3 movement = Vector3.ClampMagnitude(right * x + forward * z, 1);
                    if (movement.sqrMagnitude > 0)
                    {
                        hero.rotation = Quaternion.LookRotation(movement);
                        hero.position = Move(hero.position, movement * (4.6f * Time.deltaTime), .27f);
                    }
                }
                if (keys?.eKey.wasPressedThisFrame == true) Interact();
                if (mode == ScreenMode.Explore && OnMission) UpdateGuard(Time.deltaTime);
                if (Now - lastSaved > 8) Save();
            }
        }

        private static float Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        private void UpdateCameraInput(bool escape)
        {
            Mouse mouse = Mouse.current;
            if (escape || (cameraCursorLocked && Cursor.lockState != CursorLockMode.Locked))
            {
                cameraReleased = true;
                SetCameraCursor(false);
                return;
            }
            if (mouse == null || !Application.isFocused) return;
            if (cameraReleased)
            {
                if (mouse.leftButton.wasPressedThisFrame) cameraReleased = false;
                return;
            }
            if (cameraCursorLocked) ApplyMouseLook(mouse.delta.ReadValue());
        }

        private void ApplyMouseLook(Vector2 delta)
        {
            cameraYaw = Mathf.Repeat(cameraYaw + delta.x * MouseLookSensitivity, 360);
            cameraPitch = Mathf.Clamp(cameraPitch - delta.y * MouseLookSensitivity, 22, 78);
        }

        private void SetCameraCursor(bool locked)
        {
            if (cameraCursorLocked == locked) return;
            cameraCursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void OnDisable() => SetCameraCursor(false);

        private void OnApplicationFocus(bool focused)
        {
            if (focused || !cameraCursorLocked) return;
            cameraReleased = true;
            SetCameraCursor(false);
        }

        private void LateUpdate()
        {
            if (hero == null) return;
            SetCameraCursor(mode == ScreenMode.Explore && !cameraReleased && Application.isFocused && Mouse.current != null);
            bool outside = room == Room.Village;
            bool behindPlayer = !useHighCamera && mode is not (ScreenMode.Baking or ScreenMode.Ending);
            Vector3 focus = hero.position + Vector3.up * (behindPlayer ? .9f : .65f);
            float pitch = behindPlayer ? 14 + (cameraPitch - 22) * .75f : cameraPitch;
            float distance = behindPlayer ? 4.5f : outside ? 13 : 10;
            Vector3 offset = Quaternion.Euler(pitch, cameraYaw, 0) * (Vector3.back * distance);
            float size = outside ? 3.8f : 3.3f;
            if (mode == ScreenMode.Baking)
            {
                focus = bench.position + new Vector3(0, 1, 0);
                offset = new Vector3(0, 6, -8);
                size = 4.1f;
            }
            if (mode == ScreenMode.Ending)
            {
                bool exterior = Now - endingTime > 12;
                focus = exterior ? FrontDoor(0) + Vector3.up * 1.7f : bench.position + Vector3.up;
                offset = new Vector3(0, 4, -8);
                size = exterior ? 4.7f : 2.6f;
                if (exterior && !leavingEnding)
                {
                    leavingEnding = true;
                    Enter(Room.Village, FrontDoor(0) + Vector3.back, false);
                }
            }
            bool projectionChanged = view.orthographic == behindPlayer;
            view.orthographic = !behindPlayer;
            bool snap = cameraOffset == Vector3.zero || projectionChanged;
            float blend = snap ? 1 : 1 - Mathf.Exp(-9 * Time.deltaTime);
            cameraFocus = Vector3.Lerp(cameraFocus, focus, blend);
            cameraOffset = Vector3.Slerp(cameraOffset, offset, mode == ScreenMode.Explore
                ? (snap ? 1 : 1 - Mathf.Exp(-28 * Time.deltaTime))
                : blend);
            Vector3 visibleOffset = behindPlayer && !outside ? ConstrainIndoorCamera(cameraFocus, cameraOffset) : cameraOffset;
            if (behindPlayer)
                view.fieldOfView = Mathf.Lerp(72, 52, Mathf.InverseLerp(.8f, 4.5f, visibleOffset.magnitude));
            view.transform.position = cameraFocus + visibleOffset;
            view.transform.LookAt(cameraFocus);
            view.orthographicSize = Mathf.Lerp(view.orthographicSize, size, blend);
            UpdateCameraWalls(view.transform.position, !behindPlayer);
        }

        private void CloseOverlay()
        {
            if (mode == ScreenMode.Baking) ClearResultModel();
            dragIngredient = -1;
            shapeStart = null;
            mode = ScreenMode.Explore;
        }

        private void Show(string text)
        {
            dialogue = text;
            mode = ScreenMode.Dialogue;
        }

        private void Notify(string text)
        {
            notice = text;
            noticeUntil = Now + 3.5f;
        }

        private void Complete()
        {
            progress.learned |= 1 << progress.quest;
            progress.quest++;
            progress.accepted = false;
            progress.pending = -1;
            progress.clues = 0;
            progress.puzzle = false;
            progress.fieldBake = false;
            Save();
        }

        private void StartBake()
        {
            bakeRecipe = progress.quest;
            ingredientMask = techniqueMask = kneads = shapes = ovenMisses = 0;
            Array.Fill(roleChoices, -1);
            feedback = "";
            mode = ScreenMode.Baking;
            SetStep(Step.Ingredients);
        }

        private void SetStep(Step next)
        {
            step = next;
            stageTime = Now;
            dragIngredient = -1;
            shapeStart = null;
        }

        private void CheckOven(bool hit)
        {
            int baked = ResolveRecipe();
            if (baked < 0 || hit)
            {
                if (baked == 7 && shapes == 2)
                {
                    shapes++;
                    feedback = "별을 따로 구웠어요. 이제 꽃 반죽을 구워요.";
                    SetStep(Step.Oven);
                    return;
                }
                Reveal(baked);
                return;
            }
            if (++ovenMisses == 1)
            {
                feedback = "조금 더 타기 전에 다시 구워요. 굽기 재도전 1회.";
                SetStep(Step.Oven);
                return;
            }
            StartBake();
            feedback = "오븐에서 두 번 실패했어요. 재료부터 다시 준비해요.";
        }

        private int ResolveRecipe()
        {
            Recipe recipe = Recipes[bakeRecipe];
            if (ingredientMask == recipe.Ingredients)
            {
                if (techniqueMask == recipe.Techniques) return bakeRecipe;
                for (int i = 0; i < Recipes.Length; i++)
                {
                    Recipe alternative = Recipes[i];
                    if ((progress.learned & (1 << i)) != 0 &&
                        alternative.Ingredients == ingredientMask && alternative.Techniques == techniqueMask)
                        return i;
                }
            }
            return -1 - (ingredientMask + techniqueMask) % FailedBreads.Length;
        }

        private void Reveal(int baked)
        {
            result = baked;
            if (baked < 0) progress.failures |= 1 << (-1 - baked);
            else
            {
                progress.pending = baked;
                if (OnMission && baked == bakeRecipe) progress.fieldBake = true;
            }
            Save();
            MakeResultModel(baked);
            SetStep(Step.Result);
        }

        private void EndCredits()
        {
            if (!leavingEnding) Enter(Room.Village, FrontDoor(0) + Vector3.back);
            mode = ScreenMode.Explore;
            Notify("별꽃 빵집이 문을 열었어요!");
            Save();
        }
    }
}
