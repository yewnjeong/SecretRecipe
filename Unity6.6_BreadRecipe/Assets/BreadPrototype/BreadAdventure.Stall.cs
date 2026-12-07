using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BreadPrototype
{
    // 판매대: once 몽실's 식빵 chapter is done, the WoodenCounter in front of the home (내 빵집 · 외관/WoodenCounter,
    // placed in the scene) appears. Baked breads (시식용 빵) go on display there; opening for business during the
    // day brings village walkers over one by one to buy them. Each walker comes with a craving: having that bread
    // on display earns a tip and village goodwill. One business per in-game day.
    // Optional children of the counter: "손님 자리" (where a customer stands to buy), "손님 입구" (where they come from)
    // and "진열 자리 1-4" (where each displayed bread sits; a bread model under a slot previews it in the editor).
    public sealed partial class BreadAdventure
    {
        private const int StallUnlockQuest = 1, StallSlots = 4, CravingTip = 2;
        private const float StallSeconds = 100, QuestionSeconds = .9f, OrderSeconds = 2.6f, ReplySeconds = 2.8f, CustomerSpeed = 1.6f;
        private static readonly int[] BreadPrices = { 3, 4, 5, 5, 6, 7, 8, 10 };
        private const string StallCounterPath = "내 빵집 · 외관/WoodenCounter";

        private enum CustomerStep { Arriving, Ordering, Leaving }

        [Tooltip("판매대에 진열할 빵 모델, 레시피 순서(식빵, 바게트, 깜빠뉴, 크루아상, 버터 결 식빵, 케이크, 딸기 크림 크루아상, 별꽃빵). " +
                 "비워 두면 기본 도형 빵. 원점이 빵 바닥이고 크기 약 1m인 모델 기준(진열 시 0.3배).")]
        [SerializeField] private GameObject[] stallBreadPrefabs = new GameObject[8];

        private Transform stallCounter;
        private readonly List<Transform> stallBreadModels = new();
        private bool stallOpen;
        private float stallLeft, nextCustomerIn;
        private int stallSold, stallEarned, stallGoodwill;
        private VillageWalker customerOf;
        private Transform customer;
        private CustomerStep customerStep;
        private float customerWait;
        // The customer's speech bubble: "?" first, then their order, then their reply as they leave.
        private int customerCraving = -1;
        private string customerLine;
        private float customerLineUntil, customerQuestionUntil;
        private Vector3 customerFrom;
        [System.NonSerialized] private GUIStyle stallTitle, stallLine, stallNote, stallSmall, stallSlot, stallBeam, stallButton, stallButtonHover;

        private bool StallUnlocked => progress.quest >= StallUnlockQuest;
        private bool StallSoldToday => progress.stallDay == (dayCycle != null ? dayCycle.Day : progress.dayNumber);
        private bool StallNight => dayCycle != null && dayCycle.Current == DayCycle.Phase.Night;
        private static int BreadPrice(int bread) => bread >= 0 && bread < BreadPrices.Length ? BreadPrices[bread] : 3;
        private static string BreadName(int bread) => bread >= 0 && bread < Recipes.Length ? Recipes[bread].Name : "빵";

        // Called by Enter once the village is laid out: shows the counter when it's unlocked and adds its spot.
        private void SetupStall()
        {
            stallCounter = null;
            stallBreadModels.Clear();
            if (room != Room.Village || area == null) return;
            stallCounter = area.Find(StallCounterPath);
            if (stallCounter == null) return;
            stallCounter.gameObject.SetActive(StallUnlocked);
            if (!StallUnlocked) { stallCounter = null; return; }
            // The breads placed under the display slots are only there to arrange them in the editor.
            for (int i = 1; i <= StallSlots; i++)
                if (stallCounter.Find($"진열 자리 {i}") is Transform mark)
                    foreach (Transform preview in mark) preview.gameObject.SetActive(false);
            spots.Add(new Spot(stallCounter.position, "판매대", UseStall, 0));
            ShowStallBreads();
        }

        // Leaving the village closes the stall for the day; a customer on the way gives their walker back.
        private void LeaveStall()
        {
            ReleaseCustomer();
            if (stallOpen) CloseStall();
        }

        private void UseStall()
        {
            if (stallOpen) { Notify("영업 중이에요! 손님을 기다려요."); return; }
            stallMessage = "";
            stallRowOffset = 0;
            mode = ScreenMode.Stall;
        }

        private void PutOnDisplay(int bread)
        {
            if (progress.displayBreads.Count >= StallSlots) return;
            int at = progress.sampleBreads.IndexOf(bread);
            if (at < 0) return;
            progress.sampleBreads.RemoveAt(at);
            progress.samples--;
            progress.displayBreads.Add(bread);
            ShowStallBreads();
            Save();
        }

        private void TakeFromDisplay(int slot)
        {
            if (slot < 0 || slot >= progress.displayBreads.Count) return;
            GainSample(progress.displayBreads[slot]);
            progress.displayBreads.RemoveAt(slot);
            ShowStallBreads();
            Save();
        }

        private string stallMessage = "";
        // The first bread kind shown in the bag's four rows; the rest scroll with the wheel or ▲▼.
        private int stallRowOffset;

        private void OpenStall()
        {
            if (progress.displayBreads.Count == 0) { stallMessage = "먼저 진열대에 빵을 올려요."; return; }
            if (StallSoldToday) { stallMessage = "오늘 영업은 끝났어요. 내일 다시 열어요."; return; }
            if (StallNight) { stallMessage = "밤에는 손님이 없어요. 아침에 열어요."; return; }
            stallOpen = true;
            stallLeft = StallSeconds;
            nextCustomerIn = 2;
            stallSold = stallEarned = stallGoodwill = 0;
            progress.stallDay = dayCycle != null ? dayCycle.Day : progress.dayNumber;
            Save();
            mode = ScreenMode.Explore;
            Notify("영업 시작! 손님이 찾아올 거예요.");
        }

        private void CloseStall()
        {
            stallOpen = false;
            string summary = stallSold == 0 ? "오늘 영업 끝! 아쉽게도 손님이 없었어요."
                : $"오늘 영업 끝! 빵 {stallSold}개 · 코인 +{stallEarned}" + (stallGoodwill > 0 ? $" · 호감도 +{stallGoodwill}" : "");
            Notify(summary);
            Save();
        }

        // Runs while exploring the village: the business clock, and the one customer at a time.
        private void UpdateStall(float dt)
        {
            if (!stallOpen || stallCounter == null) return;
            if (customer != null) { UpdateCustomer(dt); return; }
            stallLeft -= dt;
            if (stallLeft <= 0 || progress.displayBreads.Count == 0 || StallNight) { CloseStall(); return; }
            nextCustomerIn -= dt;
            if (nextCustomerIn <= 0) SendCustomer();
        }

        private Vector3 CustomerSpot()
        {
            if (stallCounter.Find("손님 자리") is Transform spot) return spot.position;
            StallAxes(out _, out _, out Vector3 away, out float depth);
            return stallCounter.position + away * (depth * .5f + .6f);
        }

        private Vector3 StallAway()
        {
            StallAxes(out _, out _, out Vector3 away, out _);
            return away;
        }

        // The counter's long side (where the breads line up) and the short direction pointing away from the home's
        // door: customers stand on that far side facing the shop, the player behind it on the door's side.
        private void StallAxes(out Vector3 along, out float length, out Vector3 away, out float depth)
        {
            Renderer top = null;
            foreach (Renderer r in stallCounter.GetComponentsInChildren<Renderer>())
                if (top == null || r.bounds.size.x * r.bounds.size.z > top.bounds.size.x * top.bounds.size.z) top = r;
            Vector3 size = top != null ? top.bounds.size : new Vector3(1.6f, 1, .8f);
            bool wide = size.x >= size.z;
            along = wide ? Vector3.right : Vector3.forward;
            length = wide ? size.x : size.z;
            depth = wide ? size.z : size.x;
            away = wide ? Vector3.forward : Vector3.right;
            Vector3 fromDoor = Flat(stallCounter.position - FrontDoor(0));
            if (fromDoor.sqrMagnitude < .01f) fromDoor = FrontDoorOutward(0);
            if (Vector3.Dot(away, fromDoor) < 0) away = -away;
        }

        private Vector3 CustomerEntry()
        {
            if (stallCounter.Find("손님 입구") is Transform entry) return entry.position;
            Vector3 away = StallAway(), side = Vector3.Cross(Vector3.up, away);
            return CustomerSpot() + away * 4.5f + side * (Random.value < .5f ? -2.5f : 2.5f);
        }

        // A walker steps out of their stroll: they're hidden, and a copy walks to the counter and back.
        private void SendCustomer()
        {
            var choices = new List<VillageWalker>();
            foreach (VillageWalker walker in walkers)
                if (!walker.Animal && walker != baitTarget && walker.Body != null && walker.Body.gameObject.activeInHierarchy &&
                    Flat(walker.Body.position - hero.position).sqrMagnitude > 4)
                    choices.Add(walker);
            if (choices.Count == 0) { nextCustomerIn = 3; return; }
            customerOf = choices[Random.Range(0, choices.Count)];
            customerFrom = CustomerEntry();
            customerFrom.y = GroundHeight(customerFrom, stallCounter.position.y + 1);
            customer = Instantiate(customerOf.Body.gameObject, roomProps).transform;
            customer.name = customerOf.Body.name;
            customer.position = customerFrom;
            customerOf.Body.gameObject.SetActive(false);
            customerStep = CustomerStep.Arriving;
        }

        private void UpdateCustomer(float dt)
        {
            Vector3 target = customerStep == CustomerStep.Leaving ? customerFrom : CustomerSpot();
            if (customerStep == CustomerStep.Ordering)
            {
                Vector3 face = Flat(stallCounter.position - customer.position);
                if (face.sqrMagnitude > .01f) customer.rotation = Quaternion.LookRotation(face);
                if ((customerWait -= dt) <= 0) Buy();
                return;
            }
            Vector3 delta = Flat(target - customer.position);
            if (delta.sqrMagnitude < .02f)
            {
                if (customerStep == CustomerStep.Leaving) { ReleaseCustomer(); nextCustomerIn = Random.Range(5f, 9f); return; }
                customerStep = CustomerStep.Ordering;
                customerWait = OrderSeconds;
                customerCraving = PickCraving();
                customerQuestionUntil = Now + QuestionSeconds;
                customerLine = customerCraving >= 0 ? Josa(BreadName(customerCraving), "은", "는") + " 있어요?" : "빵 하나 주세요!";
                customerLineUntil = Now + OrderSeconds + 1;
                return;
            }
            customer.rotation = Quaternion.LookRotation(delta);
            Vector3 next = customer.position + delta.normalized * Mathf.Min(delta.magnitude, CustomerSpeed * dt);
            next.y = GroundHeight(next, customer.position.y + StepHeight);
            customer.position = next;
        }

        // The customer names a bread they'd like (one the player has learned); if it's on display they take it
        // happily (tip + goodwill), otherwise they settle for the first bread on the counter.
        private void Buy()
        {
            customerStep = CustomerStep.Leaving;
            if (progress.displayBreads.Count == 0) return;
            int craving = customerCraving;
            int slot = progress.displayBreads.IndexOf(craving);
            bool wanted = slot >= 0;
            if (!wanted) slot = 0;
            int bread = progress.displayBreads[slot];
            progress.displayBreads.RemoveAt(slot);
            int price = BreadPrice(bread) + (wanted ? CravingTip : 0);
            progress.salesCoins += price;
            progress.breadsSold++;
            stallSold++;
            stallEarned += price;
            if (wanted)
            {
                progress.goodwill++;
                stallGoodwill++;
                customerLine = $"와, {Josa(BreadName(bread), "이다", "다")}! 딱 먹고 싶었어!";
                Notify($"{customer.name}에게 {BreadName(bread)} 판매 · +{price}코인 · 호감도 +1");
            }
            else
            {
                customerLine = $"{Josa(BreadName(craving), "은", "는")} 없네… 그럼 {BreadName(bread)} 주세요!";
                Notify($"{customer.name}에게 {BreadName(bread)} 판매 · +{price}코인");
            }
            customerLineUntil = Now + ReplySeconds;
            WorldFx("반짝", stallCounter.position + Vector3.up);
            ShowStallBreads();
            Save();
        }

        // A bread the player has learned, picked at random (-1 before any).
        private int PickCraving()
        {
            var known = new List<int>();
            for (int i = 0; i < Recipes.Length; i++)
                if ((progress.learned & (1 << i)) != 0) known.Add(i);
            return known.Count > 0 ? known[Random.Range(0, known.Count)] : -1;
        }

        private void ReleaseCustomer()
        {
            customerLine = null;
            if (customerOf?.Body != null) customerOf.Body.gameObject.SetActive(true);
            if (customer != null) Destroy(customer.gameObject);
            customer = null;
            customerOf = null;
        }

        // Little breads along the counter's top, one per display slot.
        private void ShowStallBreads()
        {
            foreach (Transform model in stallBreadModels)
                if (model != null) Destroy(model.gameObject);
            stallBreadModels.Clear();
            if (stallCounter == null || roomProps == null) return;
            Vector3 surface = StationTop(stallCounter);
            StallAxes(out Vector3 along, out float length, out _, out _);
            for (int i = 0; i < progress.displayBreads.Count; i++)
            {
                int bread = progress.displayBreads[i];
                GameObject prefab = bread >= 0 && stallBreadPrefabs != null && bread < stallBreadPrefabs.Length ? stallBreadPrefabs[bread] : null;
                Transform model;
                if (prefab != null)
                {
                    model = Instantiate(prefab, roomProps).transform;
                    // Display only: the player and customers walk around the counter, not the breads.
                    foreach (Collider part in model.GetComponentsInChildren<Collider>(true)) part.enabled = false;
                }
                else
                {
                    model = new GameObject().transform;
                    model.SetParent(roomProps, false);
                    BuildBreadShape(bread, model);
                }
                model.name = "진열 · " + BreadName(bread);
                // "진열 자리 1-4" under the counter place each bread. The bread model under a slot (an editor preview,
                // hidden in play) is copied exactly: position (the bread's bottom), turn and size. A slot without one
                // uses its own position and turn, with scale 1 as the usual size.
                Transform mark = stallCounter.Find($"진열 자리 {i + 1}");
                Transform look = mark != null && mark.childCount > 0 ? mark.GetChild(0) : null;
                if (look != null)
                {
                    model.SetPositionAndRotation(look.position, look.rotation);
                    model.localScale = look.lossyScale;
                }
                else
                {
                    Vector3 bottom = mark != null ? mark.position
                        : surface + along * ((i - (StallSlots - 1) * .5f) * length * .8f / StallSlots);
                    model.SetPositionAndRotation(bottom, mark != null ? mark.rotation : Quaternion.identity);
                    model.localScale = (mark != null ? mark.localScale : Vector3.one) * .3f;
                }
                // The stand-in bread is built around its centre, so it sits half its height higher.
                if (prefab == null) model.position += Vector3.up * .075f * model.localScale.y / .3f;
                stallBreadModels.Add(model);
            }
        }

        // ---------- 손님 말풍선 ----------

        // Laid out in the UI layout editor (screen "손님 말풍선", key "stall_bubble"): the bubble and its words are
        // placed relative to the "head" marker, which stands for the top of the customer's head on screen.
        private const string BubbleScreen = "stall_bubble";
        [System.NonSerialized] private GUIStyle bubbleText, bubbleQuestion;

        private void DrawCustomerBubble(float scale, Vector2 padding)
        {
            if (customer == null || string.IsNullOrEmpty(customerLine) || Now > customerLineUntil || view == null) return;
            Vector3 screen = view.WorldToScreenPoint(HeadOf(customer, .1f));
            if (screen.z <= 0) return;
            Vector2 head = new((screen.x - padding.x) / scale, (Screen.height - screen.y - padding.y) / scale);
            if (bubbleText == null)
            {
                Font bold = Resources.Load<Font>("Fonts/Gaegu-Bold") ?? koreanFont;
                bubbleText = HudStyle(bold, 22, TextAnchor.MiddleCenter, HudInk);
                bubbleQuestion = HudStyle(bold, 60, TextAnchor.MiddleCenter, C("#EF8C1F"));
            }
            UiLayout.Layer marker = UiLayout.Find(BubbleScreen, "head");
            Vector2 anchor = marker != null ? marker.Rect.center : new Vector2(640, 330);
            Vector2 shift = head - anchor;
            Rect Moved(Rect r) => new(r.x + shift.x, r.y + shift.y, r.width, r.height);
            // Defaults: the bubble's tail (76% across its bottom) on the head.
            Rect bubbleRect = new(640 - 210 * .76f, 330 - 147, 210, 147);
            UiLayout.Layer bubble = UiLayout.Find(BubbleScreen, "bubble");
            Rect drawn = Moved(bubble?.Rect ?? bubbleRect);
            if (bubble == null || !bubble.hidden) WithOpacity(bubble, () => Art("dialogue_bubble", drawn));
            bool asking = Now < customerQuestionUntil;
            string id = asking ? "question" : "text";
            Rect fallback = asking ? new Rect(bubbleRect.x, bubbleRect.y + 8, bubbleRect.width, bubbleRect.height * .7f)
                : new Rect(bubbleRect.x + 20, bubbleRect.y + 14, bubbleRect.width - 40, bubbleRect.height * .66f);
            UiLayout.Layer words = UiLayout.Find(BubbleScreen, id);
            GUIStyle style = asking ? bubbleQuestion : bubbleText;
            if (words == null) FitText(Moved(fallback), asking ? "?" : customerLine, style);
            // The "?" layer is hidden in the editor only, so it doesn't cover the words there.
            else if (!words.hidden || asking)
            {
                bool hidden = words.hidden;
                words.hidden = false;
                LayerLabel(Moved(words.Rect), asking ? "?" : customerLine, style, words, 1);
                words.hidden = hidden;
            }
        }

        // ---------- 판매대 화면 ----------

        private void SetupStallStyles()
        {
            Font bold = Resources.Load<Font>("Fonts/Gaegu-Bold"), regular = Resources.Load<Font>("Fonts/Gaegu-Regular");
            if (bold == null) bold = koreanFont;
            if (regular == null) regular = bold;
            stallTitle = HudStyle(bold, 30, TextAnchor.MiddleCenter, HudInk);
            stallLine = HudStyle(bold, 22, TextAnchor.MiddleLeft, HudInk);
            stallNote = HudStyle(regular, 18, TextAnchor.MiddleCenter, HudInk);
            stallSmall = HudStyle(regular, 16, TextAnchor.MiddleLeft, HudInk);
            stallSlot = HudStyle(bold, 17, TextAnchor.MiddleCenter, HudInk);
            stallBeam = HudStyle(bold, 17, TextAnchor.MiddleCenter, ShopCream);
            stallButton = HudStyle(bold, 20, TextAnchor.MiddleCenter, HudInk);
            stallButtonHover = HudStyle(bold, 20, TextAnchor.MiddleCenter, ContinueInk);
        }

        // Laid out in the UI layout editor (UI_Editor/layout.json, screen "판매대", key "stall"). Without the screen
        // (or a layer) the same places on the wooden board art (board_panel, 751x661 at 0.908 scale) are used.
        private const string StallScreen = "stall";
        private const float StallArtScale = .908f;
        private static Rect StallRect(float x, float y, float w, float h) =>
            new(299 + x * StallArtScale, 60 + y * StallArtScale, w * StallArtScale, h * StallArtScale);
        private static readonly float[] StallRowTops = { 232, 301, 369, 437 };
        private static Rect StallRowPlate(int row) => StallRect(107, StallRowTops[row], 248, 64);
        private static Rect StallSlotRect(int i) => StallRect(390 + i % 2 * 130, 296 + i / 2 * 102, 120, 94);

        private static Rect StallLayout(string id, Rect fallback) => UiLayout.Rect(StallScreen, id, fallback);

        // A text layer of the screen: the editor's place and lettering (ink turned to the hover colour when lit),
        // or the fallback rect and style.
        // alwaysShown: a layer hidden in the editor only so it doesn't cover others there (the empty-bag note).
        private void StallText(string id, Rect fallback, string text, GUIStyle style, bool lit = false, bool alwaysShown = false)
        {
            UiLayout.Layer layer = UiLayout.Find(StallScreen, id);
            if (layer == null) { FitText(fallback, text, lit ? stallButtonHover : style); return; }
            if (layer.hidden && !alwaysShown) return;
            if (layer.hidden)
            {
                layer.hidden = false;
                LayerLabel(layer.Rect, text, style, layer, 1);
                layer.hidden = true;
                return;
            }
            if (!lit) { LayerLabel(layer.Rect, text, style, layer, 1); return; }
            string ink = layer.color;
            layer.color = "#" + ColorUtility.ToHtmlStringRGB(ContinueInk);
            LayerLabel(layer.Rect, text, style, layer, 1);
            layer.color = ink;
        }

        // A picture layer drawn with the given art (the bread on display, ...); returns where it went.
        private Rect StallPicture(string id, Rect fallback, Texture2D art, ScaleMode fit = ScaleMode.ScaleToFit)
        {
            UiLayout.Layer layer = UiLayout.Find(StallScreen, id);
            Rect rect = layer?.Rect ?? fallback;
            if (art == null || layer is { hidden: true }) return rect;
            WithOpacity(layer, () => GUI.DrawTexture(rect, art, fit));
            return rect;
        }

        private static void StallRowRects(int row, out Rect icon, out Rect name, out Rect note)
        {
            Rect plate = StallRowPlate(row);
            icon = StallLayout($"row_icon_{row}", new Rect(plate.x + 10, plate.y + 8, 42, plate.height - 16));
            name = StallLayout($"row_name_{row}", new Rect(plate.x + 58, plate.y + 4, plate.width - 66, plate.height * .55f));
            note = StallLayout($"row_note_{row}", new Rect(plate.x + 58, plate.y + plate.height * .5f, plate.width - 66, plate.height * .45f));
        }

        // A bag row is clicked anywhere around its picture and words.
        private static Rect StallRowHit(int row)
        {
            StallRowRects(row, out Rect icon, out Rect name, out Rect note);
            return Rect.MinMaxRect(Mathf.Min(icon.xMin, name.xMin, note.xMin) - 8, Mathf.Min(icon.yMin, name.yMin, note.yMin) - 6,
                Mathf.Max(icon.xMax, name.xMax, note.xMax) + 8, Mathf.Max(icon.yMax, name.yMax, note.yMax) + 6);
        }

        // ▲/▼ for the bag rows: lit on hover, faded at the end of the list.
        private bool StallArrow(string id, Rect fallback, string glyph, bool enabled)
        {
            Rect rect = StallLayout(id, fallback);
            bool hovered = enabled && rect.Contains(pointer);
            Color previous = GUI.color;
            if (!enabled) GUI.color = new Color(1, 1, 1, .35f);
            StallText(id, rect, glyph, stallBeam, hovered);
            GUI.color = previous;
            return enabled && Clicked(rect, hovered);
        }

        private void DrawStall()
        {
            if (stallTitle == null) SetupStallStyles();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), MenuDim);
            UiLayout.Layer panel = UiLayout.Find(StallScreen, "panel");
            if (panel == null || !panel.hidden)
                WithOpacity(panel, () => Art("board_panel", panel?.Rect ?? new Rect(299, 60, 751 * StallArtScale, 661 * StallArtScale)));
            StallText("title", StallRect(262, 118, 226, 54), HomeName + " 판매대", stallTitle);

            // Left rows: the breads in the bag, one row per kind; click a row to put one on display.
            var counts = new SortedDictionary<int, int>();
            foreach (int bread in progress.sampleBreads)
                if (bread >= 0) counts[bread] = counts.TryGetValue(bread, out int n) ? n + 1 : 1;
            bool full = progress.displayBreads.Count >= StallSlots;
            var kinds = new List<KeyValuePair<int, int>>(counts);
            int rows = StallRowTops.Length, maxOffset = Mathf.Max(0, kinds.Count - rows);
            Rect area = default;
            for (int r = 0; r < rows; r++) area = r == 0 ? StallRowHit(r) : Rect.MinMaxRect(Mathf.Min(area.xMin, StallRowHit(r).xMin),
                Mathf.Min(area.yMin, StallRowHit(r).yMin), Mathf.Max(area.xMax, StallRowHit(r).xMax), Mathf.Max(area.yMax, StallRowHit(r).yMax));
            if (area.Contains(pointer) && Mouse.current != null)
            {
                float wheel = Mouse.current.scroll.ReadValue().y;
                if (wheel != 0) stallRowOffset -= (int)Mathf.Sign(wheel);
            }
            if (maxOffset > 0)
            {
                if (StallArrow("row_up", StallRect(48, 262, 40, 40), "▲", stallRowOffset > 0)) stallRowOffset--;
                if (StallArrow("row_down", StallRect(48, 420, 40, 40), "▼", stallRowOffset < maxOffset)) stallRowOffset++;
            }
            stallRowOffset = Mathf.Clamp(stallRowOffset, 0, maxOffset);
            if (counts.Count == 0)
                StallText("empty_note", StallRect(115, 236, 232, 56), "연습테이블에서 빵을 구워 와요.", stallNote, alwaysShown: true);
            for (int row = 0; row < rows && stallRowOffset + row < kinds.Count; row++)
            {
                KeyValuePair<int, int> pair = kinds[stallRowOffset + row];
                StallRowRects(row, out Rect icon, out Rect name, out Rect note);
                Rect hit = StallRowHit(row);
                bool hovered = !full && hit.Contains(pointer);
                StallPicture($"row_icon_{row}", icon, BookArt(BookBreadArt[pair.Key]));
                StallText($"row_name_{row}", name, $"{BreadName(pair.Key)} ×{pair.Value}", stallLine, hovered);
                StallText($"row_note_{row}", note, full ? "진열대가 가득 찼어요" : $"{BreadPrice(pair.Key)}코인 · 눌러서 진열", stallSmall);
                if (!full && Clicked(hit, hovered)) PutOnDisplay(pair.Key);
            }

            // Right panel: the counter's slots under the little plaque; click one to take the bread back.
            StallText("count", StallRect(432, 246, 168, 36), $"진열대 {progress.displayBreads.Count}/{StallSlots}", stallButton);
            for (int i = 0; i < StallSlots; i++)
            {
                Rect slotFallback = StallSlotRect(i);
                UiLayout.Layer slotLayer = UiLayout.Find(StallScreen, $"slot_{i}");
                Rect slot = slotLayer?.Rect ?? slotFallback;
                if (slotLayer == null) Fill(slot, new Color(.55f, .36f, .2f, .12f));
                else if (!slotLayer.hidden) WithOpacity(slotLayer, () => GUI.DrawTexture(slot, BookArt(slotLayer.asset)));
                if (i >= progress.displayBreads.Count) continue;
                int bread = progress.displayBreads[i];
                bool hovered = slot.Contains(pointer);
                StallPicture($"slot_icon_{i}", new Rect(slot.x + 18, slot.y + 4, slot.width - 36, slot.height * .62f),
                    BookArt(BookBreadArt[Mathf.Clamp(bread, 0, BookBreadArt.Length - 1)]));
                StallText($"slot_name_{i}", new Rect(slot.x + 4, slot.y + slot.height * .66f, slot.width - 8, slot.height * .32f),
                    hovered ? "가방에 넣기" : BreadName(bread), stallSlot, hovered);
                if (Clicked(slot, hovered)) TakeFromDisplay(i);
            }

            // The beam along the bottom: how things stand, and the plaque that opens for business.
            string status = stallMessage.Length > 0 ? stallMessage
                : StallSoldToday ? "오늘 영업은 끝났어요. 내일 다시 열어요."
                : StallNight ? "밤에는 손님이 없어요. 아침에 열어요."
                : "손님이 먹고 싶은 빵이 있으면 팁과 호감도를 받아요.";
            StallText("status", StallRect(104, 514, 418, 36), status, stallBeam);
            bool canOpen = progress.displayBreads.Count > 0 && !StallSoldToday && !StallNight;
            Rect open = StallLayout("open", StallRect(533, 512, 134, 38));
            bool openHovered = canOpen && open.Contains(pointer);
            Color previous = GUI.color;
            if (!canOpen) GUI.color = new Color(1, 1, 1, .45f);
            StallText("open", open, "영업 시작", stallButton, openHovered);
            GUI.color = previous;
            if (canOpen && Clicked(open, openHovered)) OpenStall();

            Rect close = StallPicture("close", StallRect(676, 196, 48, 48), BookArt("book_close"), ScaleMode.StretchToFill);
            if (Clicked(close, close.Contains(pointer))) CloseOverlay();
        }
    }
}
