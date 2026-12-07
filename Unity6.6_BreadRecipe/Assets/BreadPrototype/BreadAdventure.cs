using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BreadPrototype
{
    public sealed partial class BreadAdventure : MonoBehaviour
    {
        private enum Room { Village, Home, Bread, Baguette, Cafe, Dessert }
        private enum ScreenMode { Explore, Dialogue, Book, Puzzle, Baking, Ending, NoticeBoard, Shop, Practice, Pause, Restart, Daily, Bag, Storage, Naming, PetNaming, Stamp, Photo, Album, Title, Stall }
        private enum Step { Ingredients, Knead, Shape, Technique, Oven, Result }

        private sealed class Recipe
        {
            public readonly string Name, Hint, Shape;
            public readonly Room Kitchen;
            public readonly int Ingredients, Techniques;
            public readonly int KneadChecks, OvenChecks;

            public Recipe(string name, Room kitchen, int ingredients, int techniques, string hint, string shape, int kneadChecks, int ovenChecks)
            {
                Name = name;
                Kitchen = kitchen;
                Ingredients = ingredients;
                Techniques = techniques;
                Hint = hint;
                Shape = shape;
                KneadChecks = kneadChecks;
                OvenChecks = ovenChecks;
            }
        }

        // Ingredients: flour, water, yeast, butter, strawberry cream, salt.
        // Techniques: fermentation, crisp baking, butter folds, filling.
        private static readonly Recipe[] Recipes =
        {
            new("식빵", Room.Bread, 7, 0, "몽실: 달거나 기름지지 않은 기본 빵이야. 반죽을 부풀려 폭신하게 만들어 봐.", "식빵 틀 잡기", 2, 3),
            new("바게트", Room.Baguette, 39, 0, "쪽지: 달지 않고 살짝 짭짤하다. 길게 빚어서 겉을 바삭하게 굽는다.", "바게트 길게 밀기", 4, 5),
            new("깜빠뉴", Room.Home, 39, 3, "속은 폭신하고 겉은 깨물면 바삭한 빵을 만들어 줘. 담백하고 끝맛은 살짝 짭짤하게.", "깜빠뉴 반죽 말기", 3, 4),
            new("크루아상", Room.Cafe, 15, 0, "라떼: 고소한 향과 겹겹이 갈라지는 얇은 결이 포인트야.", "크루아상 반죽 말기", 6, 7),
            new("버터 결 식빵", Room.Home, 15, 5, "폭신한 식빵을 찢었을 때 고소한 향이 나는 얇은 결이 보이면 좋겠어.", "반죽에 겹 만들기", 5, 6),
            new("케이크", Room.Dessert, 25, 0, "쪽지: 발효하지 않은 고소한 시트에 달콤하고 상큼한 속을 채운다.", "케이크 크림 두르기", 8, 9),
            new("딸기 크림 크루아상", Room.Home, 31, 12, "겉은 고소하고 바삭하게, 속은 상큼한 과일 맛이 나게 해 줘.", "크림을 넣어 말기", 7, 8),
            new("별꽃빵", Room.Home, 63, 15, "도감: 폭신한 반죽과 고소한 결, 상큼한 속, 짭짤하고 바삭한 별을 한데 모아 보자.", "꽃잎 빚기", 9, 10)
        };

        private static readonly string[] ShopNames =
            { "별가루 마을", "내 빵집", "몽글공방", "그믐화덕", "구름카페", "비밀정원" };
        // {0} is the player's shop name.
        private static readonly string[] Targets =
        {
            "몽글공방의 몽실을 도와 식빵을 굽자.",
            "그믐화덕에 들키지 않고 들어갈 방법을 찾자.",
            "두두를 찾아 깜빠뉴 의뢰를 듣자.",
            "구름카페의 시식 행사에서 접기 기술을 배우자.",
            "와앙을 찾아 버터 결 식빵 의뢰를 듣자.",
            "비밀정원에 들키지 않고 들어갈 방법을 찾자.",
            "밤톨을 찾아 딸기 크림 크루아상 의뢰를 듣자.",
            "{0}에서 별꽃빵을 완성해 진열하자."
        };
        private static readonly string[] PetKinds = { "새싹", "꽃새싹" };
        private const int NameLimit = 5, BaitsToBefriend = 3, PetBondStart = 10, PetBondPerTreat = 10;
        private const float HungryLevel = 25, FullnessLossPerSecond = 100f / 600;
        private static readonly string[] Ingredients = { "밀가루", "물", "이스트", "버터", "딸기 크림", "소금", "설탕", "기름" };
        private static readonly string[] Techniques = { "부드러운 발효", "바삭한 굽기", "버터 층 접기", "달콤한 필링" };
        private static readonly string[] Roles = { "폭신한 반죽", "바삭한 별 장식", "버터 결", "딸기 필링" };
        private static readonly int[] BasicRecipes = { 0, 1, 3, 5 };
        private static readonly string[] FailedBreads = { "돌멩이 번", "꼬불 반죽", "보랏빛 빵" };
        // A failure made while baking a known bread is named after it: "돌멩이 깜빠뉴", "꼬불 크루아상" …
        private static readonly string[] FailedKinds = { "돌멩이", "꼬불", "보랏빛" };
        private static string FailedName(int kind, int recipe) =>
            recipe >= 0 && recipe < Recipes.Length ? FailedKinds[kind] + " " + Recipes[recipe].Name : FailedBreads[kind];
        private const float MouseLookSensitivity = .11f;
        private const string SaveKey = "BreadPrototype.Save.v1";

        [Serializable]
        private sealed class Progress
        {
            public bool prologue, accepted, puzzle, fieldBake, evidenceDisposed, sampleStolen, publicVisit, scarfEquipped, planterPlaced;
            public int quest, learned, failures, clues, room, errand, finds, purchases, coinsSpent, treats, treatsFed;
            public int pending = -1;
            public int samples, goodwill, dailyDate, dailyKind, dailyState, dailyScore, dailyCoins, promotedToday, befriendedToday;
            public int baitDishes;
            // Which bread each 시식용 빵 is (recipe index, -1 if unknown), oldest first; its length follows samples.
            public System.Collections.Generic.List<int> sampleBreads = new();
            public bool sampleAttempted;
            // Bit per fallen chair stood back up for the plaza clean-up errand.
            public int chairsFixed;
            public int[] practiceSuccesses = new int[8];
            public Vector3 position;
            public string playerName = "", shopName = "";
            // Bit per PetKinds entry; activePet is the one following the player.
            public int pets, activePet = -1;
            public string[] petNames = new string[2];
            // Breads eaten before a wild friend agrees to come home, and each pet's fullness (0-100).
            public int[] petAffinity = new int[2];
            // A pet's 애정도 (percent): 10 when it comes home, +10 per 펫 간식, up to 100.
            public int[] petBond = new int[2];
            // For each 실패작 kind, the bread that was being made when it came out (-1: not known), so the
            // collection shows that bread's burnt picture.
            public int[] failedFrom = { -1, -1, -1 };
            public float[] petFullness = { 100, 100 };
            // 하루 흐름: 0..1 through the current day (see DayCycle) and which day it is.
            public float dayClock;
            public int dayNumber = 1;
            // 판매대: breads on the counter (recipe index), coins earned selling, and the day it last opened.
            public System.Collections.Generic.List<int> displayBreads = new();
            public int salesCoins, breadsSold, stallDay;
            // 호감도 spent at 덜컹상회; progress.goodwill counts everything ever earned.
            public int goodwillSpent;
        }

        private Progress progress = new();
        private Room room;
        private ScreenMode mode;
        private Step step;
        [SerializeField] private Camera view;
        [SerializeField] private Transform hero;
        private Transform area, guard, bench, resultModel;
        private Transform practiceBench;
        private bool practicing;
        private Transform BakeStation => practicing ? practiceBench : bench;
        private Vector3 cameraFocus, cameraOffset;
        private float cameraYaw, cameraPitch = 18;
        private bool cameraReleased, cameraCursorLocked;
        private bool scolding;
        // Notes picked up since the siren last rang; a guard who catches the thief takes them back.
        private int alarmClues;
        private readonly System.Collections.Generic.HashSet<RoomSpot> silencedSirens = new();
        private const float SirenHoldSeconds = 2f;
        // The hold spot E is being held at, and for how long.
        private Spot heldSpot;
        private float held;
        private Vector3[] patrol;
        private int hiding, puzzleIndex;
        private float caughtUntil, noticeUntil;
        private bool leavingEnding;
        private string dialogue, notice, feedback;
        private int ingredientMask, techniqueMask, kneads, shapes, shapeCheckpoint, ovenHits, stageMisses, result, bakeRecipe;
        private readonly int[] roleChoices = { -1, -1, -1, -1 };
        private float stageTime, endingTime, lastSaved;
        private int dragIngredient = -1;
        private Vector2? shapeStart;
        private float shapeOutsideSince;
        private const int Fermentation = 1 << 0, CrispBake = 1 << 1, ButterFold = 1 << 2, SweetFilling = 1 << 3;
        // Technique mini-games run in this order after shaping.
        private static readonly int[] TechniqueOrder = { Fermentation, ButterFold, SweetFilling, CrispBake };
        private int pendingTechniqueGames;
        private int SelectedTechniqueGames => bakeRecipe switch
        {
            0 => Fermentation,
            1 => CrispBake,
            3 => ButterFold,
            5 => SweetFilling,
            _ => techniqueMask
        };
        private Font koreanFont;

        private Recipe Current => Recipes[Mathf.Min(progress.quest, Recipes.Length - 1)];
        private bool Finished => progress.quest == Recipes.Length;
        private bool Infiltration => room is Room.Baguette or Room.Dessert;
        private bool OnMission => !Finished && room == Current.Kitchen && Infiltration && !progress.publicVisit;
        // Shift walks slowly anywhere (and sneaks past guards on a mission). There is no run key; only the
        // trailer director still runs.
        private bool Walking => TrailerWalking || Keyboard.current?.shiftKey.isPressed == true;
        private bool Running => !Walking && TrailerRunning;
        private bool Sneaking => OnMission && Walking;
        // The star garnish and flower dough are baked separately.
        private int OvenChecks => bakeRecipe == 7 ? Recipes[bakeRecipe].OvenChecks / 2 : Recipes[bakeRecipe].OvenChecks;
        private int RequiredClues => room == Room.Baguette ? 2 : 3;
        private Vector3 Entrance => OnMission ? VentPoint(room) : Arrival(room);
        private static float Now => Time.unscaledTime;
        private string HomeName => string.IsNullOrEmpty(progress.shopName) ? ShopNames[(int)Room.Home] : progress.shopName;
        private string PlayerName => string.IsNullOrEmpty(progress.playerName) ? "빵도둑" : progress.playerName;
        private string PetName => progress.activePet >= 0 ? progress.petNames[progress.activePet] : "펫";
        private string RoomName(Room target) => target == Room.Home ? HomeName : ShopNames[(int)target];

        // Appends the particle that matches the last syllable, e.g. Josa(name, "이", "가").
        private static string Josa(string word, string afterConsonant, string afterVowel)
        {
            char last = string.IsNullOrEmpty(word) ? ' ' : word[^1];
            bool consonant = last >= '가' && last <= '힣' && (last - '가') % 28 != 0;
            return word + (consonant ? afterConsonant : afterVowel);
        }

        private void Start()
        {
            Application.targetFrameRate = 60;
            // The scene keeps the bait dish's original for editing; only copies of it appear in play.
            if (baitDishTemplate != null) baitDishTemplate.SetActive(false);
            Load();
            RefreshAlbum();
            CreateWorld();
            InitDayCycle();
            AddCreatureBody(hero);
            Room initialRoom = (Room)progress.room;
            Enter(initialRoom, PlayerPrefs.HasKey(SaveKey) ? progress.position : Arrival(initialRoom));
            ShowTitle(); // naming or the intro follow once the player presses 시작하기
        }

        private void ShowIntro()
            => Show($"오래 비어 있던 작은 빵집, {HomeName}. 연습테이블에 몽글공방의 편지가 놓여 있다.\n\n가까이 가서 E 키로 편지를 읽어 보자.");

        private void BeginNaming(string player, string shop)
        {
            BeginTextInput(player, shop);
            mode = ScreenMode.Naming;
        }

        // Naming happens in two steps: the player's name first, then the shop's.
        private void ConfirmNaming()
        {
            string player = nameInputs[0].Trim(), shop = nameInputs[1].Trim();
            if (nameField == 0)
            {
                if (player.Length == 0) return;
                nameInputs[0] = player;
                nameField = 1;
                imeComposition = "";
                return;
            }
            if (player.Length == 0 || shop.Length == 0) return;
            progress.playerName = player;
            progress.shopName = shop;
            EndTextInput();
            mode = ScreenMode.Explore;
            if (room == Room.Village) Enter(room, hero.position);
            Save();
            if (!progress.prologue) ShowIntro();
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
            if (progress.baitDishes == 0 && (progress.purchases & (1 << 3)) != 0)
            {
                progress.baitDishes = 1;
                progress.purchases &= ~(1 << 3);
            }
            // Older saves only counted samples; those breads show the generic picture.
            progress.sampleBreads ??= new();
            progress.displayBreads ??= new();
            while (progress.sampleBreads.Count > progress.samples) progress.sampleBreads.RemoveAt(progress.sampleBreads.Count - 1);
            while (progress.sampleBreads.Count < progress.samples) progress.sampleBreads.Add(-1);
            progress.quest = Mathf.Clamp(progress.quest, 0, Recipes.Length);
            progress.room = Mathf.Clamp(progress.room, 0, ShopNames.Length - 1);
            progress.errand = Mathf.Clamp(progress.errand, 0, ErrandsDone);
            if (progress.practiceSuccesses == null || progress.practiceSuccesses.Length != Recipes.Length)
                Array.Resize(ref progress.practiceSuccesses, Recipes.Length);
            progress.playerName ??= "";
            progress.shopName ??= "";
            if (progress.petNames == null || progress.petNames.Length != PetKinds.Length)
                Array.Resize(ref progress.petNames, PetKinds.Length);
            if (progress.petAffinity == null || progress.petAffinity.Length != PetKinds.Length)
                Array.Resize(ref progress.petAffinity, PetKinds.Length);
            if (progress.petFullness == null || progress.petFullness.Length != PetKinds.Length)
                progress.petFullness = new float[] { 100, 100 };
            if (progress.failedFrom == null || progress.failedFrom.Length != FailedBreads.Length)
            {
                int[] known = progress.failedFrom ?? Array.Empty<int>();
                progress.failedFrom = new int[FailedBreads.Length];
                for (int i = 0; i < FailedBreads.Length; i++) progress.failedFrom[i] = i < known.Length ? known[i] : -1;
            }
            if (progress.petBond == null || progress.petBond.Length != PetKinds.Length)
                Array.Resize(ref progress.petBond, PetKinds.Length);
            // Pets adopted before 애정도 existed start where a new one does.
            for (int i = 0; i < PetKinds.Length; i++)
                if ((progress.pets & (1 << i)) != 0) progress.petBond[i] = Mathf.Clamp(progress.petBond[i], PetBondStart, 100);
            progress.dayClock = Mathf.Repeat(progress.dayClock, 1);
            progress.dayNumber = Mathf.Max(1, progress.dayNumber);
            if (progress.activePet >= PetKinds.Length || (progress.activePet >= 0 && (progress.pets & (1 << progress.activePet)) == 0))
                progress.activePet = -1;
        }

        private void Save()
        {
            if (hero == null) return;
#if UNITY_EDITOR
            // A test playthrough never touches the player's save, not even when play mode stops afterwards.
            if (autoplaySaveLocked) return;
#endif
            progress.room = (int)room;
            progress.position = OnMission ? Entrance : hero.position;
            SaveDayCycle();
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(progress));
            PlayerPrefs.Save();
            lastSaved = Now;
        }

        private void OnApplicationQuit() => Save();

        private void Update()
        {
            if (hero == null) return;
            SyncDayCycle();
            IdlePetPreviews();
            UpdateAudio();
            UpdateHeroPose();
            Keyboard keys = Keyboard.current;
            CaptureUIInput();
#if UNITY_EDITOR
            if (keys?.f7Key.wasPressedThisFrame == true) TryStall();
#endif
            HideWorldUnderTitle();
            if (mode == ScreenMode.Title)
            {
                UpdateTitle(keys);
                return;
            }
            if (mode is ScreenMode.Naming or ScreenMode.PetNaming)
            {
                UpdateNameInput(keys);
                return;
            }
            if (mode == ScreenMode.Photo)
            {
                UpdatePhotoMode(keys);
                return;
            }
            bool escape = keys?.escapeKey.wasPressedThisFrame == true;
            if (mode == ScreenMode.Ending)
            {
                if (Now - endingTime >= 24 || escape) EndCredits();
                return;
            }
            if (escape)
            {
                if (mode == ScreenMode.Explore) { mode = ScreenMode.Pause; pauseHelp = false; }
                else if (mode == ScreenMode.Restart) mode = ScreenMode.Pause;
                else if (mode == ScreenMode.Pause && pauseHelp) pauseHelp = false;
                else CloseOverlay();
                return;
            }
            // Tab opens one notebook whose pages are the bag, the recipe book and the photo album.
            bool notebook = mode is ScreenMode.Book or ScreenMode.Bag or ScreenMode.Album;
            if (keys?.tabKey.wasPressedThisFrame == true && (notebook || mode == ScreenMode.Explore))
                mode = mode == ScreenMode.Explore ? notebookPage : ScreenMode.Explore;
            else if (notebook && keys != null)
            {
                if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) TurnNotebookPage(-1);
                else if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) TurnNotebookPage(1);
            }
            if (mode == ScreenMode.Stamp)
            {
                UpdateStampGame(keys);
                return;
            }
            if (mode == ScreenMode.Dialogue && keys?.eKey.wasPressedThisFrame == true)
                AdvanceDialogue();
            else if (mode == ScreenMode.Explore && Now >= caughtUntil)
            {
                UpdateCameraInput();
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
                        float speed = Walking ? 1.95f : Running ? 7.2f : 4.6f;
                        MoveHero(movement * (speed * Time.deltaTime));
                    }
                }
                UpdateHeldInteraction(keys);
                if (mode == ScreenMode.Explore && hiding == 0 && keys?.f2Key.wasPressedThisFrame == true) EnterPhotoMode();
                if (mode == ScreenMode.Explore && room == Room.Village) UpdateVillageWalkers(Time.deltaTime);
                if (mode == ScreenMode.Explore && room == Room.Village) UpdateStall(Time.deltaTime);
                if (mode == ScreenMode.Explore && OnMission) UpdateGuard(Time.deltaTime);
                if (mode == ScreenMode.Explore && progress.publicVisit) UpdateGuestOwner(Time.deltaTime);
                if (mode == ScreenMode.Explore && !OnMission) UpdateStroll(Time.deltaTime);
                UpdateCompanion(Time.deltaTime);
                if (Now - lastSaved > 8) Save();
            }
        }

        // Most spots run on the E press; a hold spot (switching off a siren) fills while E stays down
        // at the same spot, and starts over when E is let go or the thief walks away. The guards keep watching meanwhile.
        private void UpdateHeldInteraction(Keyboard keys)
        {
            // Hidden in a basket or seated as a guest, E always comes back out: the thief has been moved into the
            // basket (or onto the chair), which can be out of reach of the spot they hid from.
            if (hiding != 0)
            {
                heldSpot = null;
                if (keys?.eKey.wasPressedThisFrame == true) ToggleHide();
                return;
            }
            Spot nearest = Nearest();
            if (nearest == null || nearest.HoldSeconds <= 0)
            {
                heldSpot = null;
                if (keys?.eKey.wasPressedThisFrame == true) Interact();
                return;
            }
            if (keys?.eKey.isPressed != true || (heldSpot != nearest && keys.eKey.wasPressedThisFrame == false))
            {
                heldSpot = null;
                return;
            }
            if (heldSpot != nearest) { heldSpot = nearest; held = 0; }
            held += Time.deltaTime;
            if (held < nearest.HoldSeconds) return;
            heldSpot = null;
            Interact();
        }

        private static float Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        private void UpdateCameraInput()
        {
            Mouse mouse = Mouse.current;
            if (cameraCursorLocked && Cursor.lockState != CursorLockMode.Locked)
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
            cameraPitch = Mathf.Clamp(cameraPitch - delta.y * MouseLookSensitivity, 10, 27);
        }

        private void SetCameraCursor(bool locked)
        {
            if (cameraCursorLocked == locked) return;
            cameraCursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void OnDisable()
        {
            SetCameraCursor(false);
            EndTextInput();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused || !cameraCursorLocked) return;
            cameraReleased = true;
            SetCameraCursor(false);
        }

        private void LateUpdate()
        {
            if (hero == null) return;
            SetCameraCursor(mode is ScreenMode.Explore or ScreenMode.Photo && !cameraReleased && Application.isFocused && Mouse.current != null);
            bool outside = room == Room.Village;
            bool behindPlayer = mode is not (ScreenMode.Baking or ScreenMode.Ending or ScreenMode.Puzzle);
            Vector3 focus = hero.position + Vector3.up * (behindPlayer ? .9f : .65f);
            float pitch = behindPlayer ? 14 + (cameraPitch - 22) * .75f : cameraPitch;
            float distance = behindPlayer ? 4.5f : outside ? 13 : 10;
            Vector3 offset = Quaternion.Euler(pitch, cameraYaw, 0) * (Vector3.back * distance);
            float size = outside ? 3.8f : 3.3f;
            if (mode == ScreenMode.Photo)
            {
                focus = photoFocus;
                offset = Quaternion.Euler(photoPitch, photoYaw, 0) * (Vector3.back * photoDistance);
            }
            // Baking and the fold lesson show the shop itself behind the notebook, filling the screen like the ending.
            if (mode is ScreenMode.Baking or ScreenMode.Puzzle)
            {
                // Baking centres on the work bench; the fold lesson on the middle of the shop.
                focus = (mode == ScreenMode.Baking && BakeStation != null ? BakeStation.position
                    : !outside && area != null ? area.position + new Vector3((roomMin.x + roomMax.x) * .5f, 0, (roomMin.y + roomMax.y) * .5f)
                    : hero.position) + Vector3.up;
                offset = new Vector3(0, 4, -8);
                size = 2.6f;
                if (!outside) FitRoomView(ref focus, ref size);
            }
            if (mode == ScreenMode.Ending)
            {
                bool exterior = Now - endingTime > 12;
                focus = exterior ? FrontDoor(0) + Vector3.up * 1.7f : bench.position + Vector3.up;
                offset = exterior ? FrontDoorOutward(0) * 8 + Vector3.up * 4 : new Vector3(0, 4, -8);
                size = exterior ? 4.7f : 2.6f;
                if (!exterior) FitRoomView(ref focus, ref size);
                if (exterior && !leavingEnding)
                {
                    leavingEnding = true;
                    Enter(Room.Village, FrontDoor(0) + FrontDoorOutward(0), false);
                }
            }
            bool projectionChanged = view.orthographic == behindPlayer;
            view.orthographic = !behindPlayer;
            bool snap = cameraOffset == Vector3.zero || projectionChanged;
            float blend = snap ? 1 : 1 - Mathf.Exp(-9 * Time.deltaTime);
            cameraFocus = Vector3.Lerp(cameraFocus, focus, blend);
            cameraOffset = Vector3.Slerp(cameraOffset, offset, mode is ScreenMode.Explore or ScreenMode.Photo
                ? (snap ? 1 : 1 - Mathf.Exp(-28 * Time.deltaTime))
                : blend);
            Vector3 visibleOffset = behindPlayer && !outside ? ConstrainIndoorCamera(cameraFocus, cameraOffset) : cameraOffset;
            if (behindPlayer) visibleOffset = AvoidCameraObstacles(cameraFocus, visibleOffset, snap);
            if (behindPlayer)
            {
                view.fieldOfView = Mathf.Lerp(72, 52, Mathf.InverseLerp(.8f, 4.5f, visibleOffset.magnitude));
                // Well inside CameraRadius, so the corners of the view never reach through a wall the camera is pressed against.
                view.nearClipPlane = .05f;
            }
            view.transform.position = cameraFocus + visibleOffset;
            view.transform.LookAt(cameraFocus);
            view.orthographicSize = Mathf.Lerp(view.orthographicSize, size, blend);
            UpdateCameraWalls(view.transform.position, !behindPlayer);
            HideHeroAroundCamera(view.transform.position, behindPlayer ? visibleOffset.magnitude : float.MaxValue);
        }

        // Inside a shop, the fixed (orthographic) view fills the whole screen with the shop: no wider than the room
        // between its side walls, and slid sideways (and front to back) to stay within them. The room is measured
        // from its walls in the scene, so resizing a shop keeps this working.
        private void FitRoomView(ref Vector3 focus, ref float size)
        {
            if (area == null || room == Room.Village) return;
            float left = area.position.x + roomMin.x, right = area.position.x + roomMax.x;
            float near = area.position.z + roomMin.y, far = area.position.z + roomMax.y;
            size = Mathf.Min(size, (right - left) * .5f / Mathf.Max(view.aspect, .1f) * .97f);
            float halfWidth = size * view.aspect;
            focus.x = Mathf.Clamp(focus.x, left + halfWidth, Mathf.Max(left + halfWidth, right - halfWidth));
            // The view looks down at ~27°: its lower edge lands about size / sin(27°) in front of the focus.
            float reach = size / Mathf.Sin(27 * Mathf.Deg2Rad) * .55f;
            focus.z = Mathf.Clamp(focus.z, near + reach, Mathf.Max(near + reach, far - reach * .5f));
        }

        // The camera may come right up to the player (who is then hidden, see HideHeroAroundCamera) rather than
        // stopping short of a wall and ending up inside it.
        private const float CameraRadius = .3f, MinCameraDistance = .2f;
        // Scene colliders plus the camera-only "카메라 충돌" shapes on the Ignore Raycast layer,
        // which follow building and roof meshes exactly without affecting where the player can walk.
        private static readonly int CameraBlockers = Physics.DefaultRaycastLayers | 1 << 2;
        private float cameraReach = float.MaxValue;

        // Keeps the follow camera in front of walls, buildings and props (their scene colliders) so it never
        // ends up inside a shop or a fountain. The camera never turns on its own: it only slides closer along
        // the direction the player is looking, quickly when blocked and gently back out when clear.
        private Vector3 AvoidCameraObstacles(Vector3 focus, Vector3 offset, bool snap)
        {
            float length = offset.magnitude;
            if (length < .01f) return offset;
            Vector3 direction = offset / length;
            float allowed = ClearDistance(focus, direction, length);
            float rate = allowed < cameraReach ? 18 : 3;
            cameraReach = snap || cameraReach == float.MaxValue ? allowed : Mathf.Lerp(cameraReach, allowed, 1 - Mathf.Exp(-rate * Time.deltaTime));
            return direction * Mathf.Min(length, cameraReach);
        }

        // How far the camera can go from the focus along a direction before touching a scene collider.
        private static float ClearDistance(Vector3 focus, Vector3 direction, float length)
        {
            float allowed = length;
            if (Physics.SphereCast(focus, CameraRadius, direction, out RaycastHit hit, length,
                    CameraBlockers, QueryTriggerInteraction.Ignore))
                allowed = Mathf.Max(MinCameraDistance, hit.distance);
            // A sphere already touching a wall (player pressed against it) misses that wall, so check the line too.
            if (Physics.Raycast(focus, direction, out RaycastHit line, length, CameraBlockers, QueryTriggerInteraction.Ignore))
                allowed = Mathf.Min(allowed, Mathf.Max(MinCameraDistance, line.distance - CameraRadius));
            return allowed;
        }

        private void CloseOverlay()
        {
            if (mode == ScreenMode.Baking)
            {
                ClearResultModel();
                bool restoreDisplay = practicing && Finished;
                practicing = false;
                if (restoreDisplay) MakeResultModel(7);
            }
            dragIngredient = -1;
            shapeStart = null;
            viewedBoardRow = -1; // the notice board reopens on the current errand
            shopSelected = -1;   // the shop reopens with nothing chosen
            // A greeting can lead straight into the screen it introduces (the shop, 대굴's daily request).
            bool talking = mode == ScreenMode.Dialogue;
            ScreenMode next = talking ? afterDialogue : ScreenMode.Explore;
            afterDialogue = ScreenMode.Explore;
            mode = next;
            // Something that happens once the line has been read (a scolded thief being sent out).
            Action then = talking ? afterDialogueAction : null;
            if (talking) afterDialogueAction = null;
            then?.Invoke();
        }

        private ScreenMode afterDialogue = ScreenMode.Explore;
        private Action afterDialogueAction;

        private void RestartStory()
        {
            string player = progress.playerName, shop = progress.shopName;
            progress = new Progress();
            InitDayCycle();
            practicing = false;
            stallOpen = false;
            Array.Clear(shopVisits,0,shopVisits.Length);
            cameraYaw = 0;
            cameraPitch = 18;
            Enter(Room.Home,Arrival(Room.Home));
            BeginNaming(player, shop);
        }

        private void Show(string text)
        {
            // "이름: 대사" puts the name in the bubble's heading instead of in front of the line.
            lineSpeaker = null;
            int colon = text.IndexOf(": ", System.StringComparison.Ordinal);
            if (colon > 0 && colon <= 12 && text.IndexOf('\n', 0, colon) < 0)
            {
                lineSpeaker = text.Substring(0, colon);
                text = text.Substring(colon + 2);
            }
            dialogue = text;
            mode = ScreenMode.Dialogue;
            // Each line types out from the start; a talk shows its NPC right after this (see Interact).
            dialogueStart = Now;
            // A named line shows that NPC's portrait, not the player's.
            SetSpeaker(null, lineSpeaker != null ? SpeciesNamed(lineSpeaker) : null);
        }

        private void Notify(string text)
        {
            notice = text;
            noticeUntil = Now + 3.5f;
            notifyFrame = Time.frameCount;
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
            progress.evidenceDisposed = progress.sampleStolen = false;
            if (room == Room.Village) SpawnHiddenEntrance();
            Save();
        }

        private void StartBake()
        {
            practicing = false;
            bakeRecipe = progress.quest;
            ResetBake();
        }

        private void StartPractice(int recipe)
        {
            if (practiceBench == null || (progress.learned & (1 << recipe)) == 0) return;
            practicing = true;
            bakeRecipe = recipe;
            ResetBake();
        }

        private void ResetBake()
        {
            ingredientMask = techniqueMask = kneads = shapes = ovenHits = stageMisses = 0;
            pendingTechniqueGames = 0;
            Array.Fill(roleChoices, -1);
            feedback = "";
            mode = ScreenMode.Baking;
            SetStep(Step.Ingredients);
        }

        private void SetStep(Step next)
        {
            if (step != next) stageMisses = 0;
            step = next;
            stageTime = Now;
            dragIngredient = -1;
            shapeStart = null;
            shapeCheckpoint = 0;
            shapeOutsideSince = -1;
        }

        private void FinishShaping()
        {
            pendingTechniqueGames = SelectedTechniqueGames;
            feedback = "";
            SetStep(pendingTechniqueGames != 0 ? Step.Technique : Step.Oven);
        }

        private void FinishTechnique(int technique)
        {
            pendingTechniqueGames &= ~technique;
            feedback = "";
            SetStep(pendingTechniqueGames != 0 ? Step.Technique : Step.Oven);
        }

        private void CheckOven(bool hit)
        {
            if (hit)
            {
                if (++ovenHits < OvenChecks)
                {
                    feedback = "온도 안정! 다음 구간에 맞춰요.";
                    SetStep(Step.Oven);
                    return;
                }
                if (bakeRecipe == 7 && shapes == 2)
                {
                    shapes++;
                    ovenHits = 0;
                    feedback = "별을 따로 구웠어요. 이제 꽃 반죽을 구워요.";
                    SetStep(Step.Oven);
                    return;
                }
                Reveal(ResolveRecipe());
                return;
            }
            FailBakeStage("온도를 놓쳤어요.");
        }

        private void FailBakeStage(string reason)
        {
            if (++stageMisses == 2)
            {
                ResetBake();
                feedback = reason + " 두 번 실패했어요. 재료 선택부터 다시 시작해요.";
                return;
            }
            if (step == Step.Knead) kneads = 0;
            if (step == Step.Shape) shapes = 0;
            if (step == Step.Oven) ovenHits = 0;
            SetStep(step);
            feedback = reason + " 이 단계의 남은 기회 1회.";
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

        private void GainSample(int recipe)
        {
            progress.samples++;
            progress.sampleBreads.Add(recipe);
        }

        // Gives away the oldest 시식용 빵.
        private void UseSample()
        {
            progress.samples--;
            if (progress.sampleBreads.Count > 0) progress.sampleBreads.RemoveAt(0);
        }

        private void Reveal(int baked)
        {
            result = baked;
            if (practicing)
            {
                if (baked == bakeRecipe)
                {
                    progress.practiceSuccesses[bakeRecipe]++;
                    GainSample(bakeRecipe);
                    Save();
                }
                MakeResultModel(baked);
                SetStep(Step.Result);
                return;
            }
            if (baked < 0)
            {
                progress.failures |= 1 << (-1 - baked);
                progress.failedFrom[-1 - baked] = bakeRecipe;
            }
            else
            {
                progress.pending = baked;
                if (baked == bakeRecipe) GainSample(baked);
                if (OnMission && baked == bakeRecipe) progress.fieldBake = true;
            }
            Save();
            MakeResultModel(baked);
            SetStep(Step.Result);
        }

        private void EndCredits()
        {
            if (!leavingEnding) Enter(Room.Village, FrontDoor(0) + FrontDoorOutward(0));
            mode = ScreenMode.Explore;
            Notify(Josa(HomeName, "이", "가") + " 문을 열었어요!");
            Save();
        }
    }
}
