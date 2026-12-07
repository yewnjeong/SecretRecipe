#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BreadPrototype
{
    // Editor-only playthrough bot: plays a fresh story from naming to the ending credits and logs every step
    // ("[AUTO]" in the console, Temp/autoplay.log). In the world it stands on each interaction point and presses E
    // (Interact); the baking and fold screens are played through their real pointer / Space input, aimed with the
    // same geometry the screens draw with. Nothing is saved from the moment it starts until play mode stops,
    // so the player's own save stays as it was.
    public partial class BreadAdventure
    {
        private bool autoplay;
        // Set for the rest of the play session once a test playthrough starts (see Save).
        private bool autoplaySaveLocked;
        private string autoplayFailure;
        private readonly List<string> autoplayLog = new();

        [ContextMenu("자동 플레이 · 처음부터 엔딩까지")]
        private void StartAutoplay()
        {
            if (!Application.isPlaying || autoplay) return;
            StartCoroutine(Autoplay());
        }

        // Opens one screen for a look (MCP checks): a recipe's ingredient step, or the ending. Saving stays off.
        private void AutoPreview(int recipe)
        {
            autoplaySaveLocked = true;
            if (recipe < 0) { mode = ScreenMode.Ending; endingTime = Now; leavingEnding = false; return; }
            practicing = false;
            bakeRecipe = recipe;
            ResetBake();
        }

        // MCP check of the 판매대: unlocks it with three breads on display in daylight, opens for business
        // in front of the home and logs each sale. Saving stays off.
        [ContextMenu("자동 테스트 · 판매대 영업")]
        private void AutoStallTest()
        {
            if (!Application.isPlaying) return;
            autoplaySaveLocked = true;
            progress.prologue = true;
            progress.quest = Mathf.Max(progress.quest, 3);
            progress.learned |= 0b111;
            progress.stallDay = 0;
            progress.displayBreads.Clear();
            for (int i = 0; i < 3; i++) GainSample(i);
            if (dayCycle != null) dayCycle.Clock = .1f;
            mode = ScreenMode.Explore;
            Enter(Room.Village, FrontDoor(0) + FrontDoorOutward(0) * 1.2f, false);
            for (int i = 0; i < 3; i++) PutOnDisplay(i);
            OpenStall();
            StartCoroutine(LogStall());
        }

        // F7 in the editor (or this menu): try the 판매대 by hand. Unlocked, every recipe known so customers crave
        // anything, a bag of mixed breads, morning light, standing at the counter. Nothing opens by itself and saving stays off.
        [ContextMenu("테스트 · 판매대 직접 해보기 (F7)")]
        private void TryStall()
        {
            if (!Application.isPlaying) return;
            autoplaySaveLocked = true;
            if (string.IsNullOrEmpty(progress.playerName)) progress.playerName = "빵도둑";
            if (string.IsNullOrEmpty(progress.shopName)) progress.shopName = "테스트빵집";
            progress.prologue = true;
            progress.quest = Mathf.Max(progress.quest, StallUnlockQuest);
            progress.learned |= (1 << Recipes.Length) - 1;
            progress.stallDay = 0;
            foreach (int bread in new[] { 0, 0, 1, 1, 2, 3, 3, 4, 5, 6, 7 }) GainSample(bread);
            if (dayCycle != null) dayCycle.Clock = .05f;
            mode = ScreenMode.Explore;
            Enter(Room.Village, FrontDoor(0) + FrontDoorOutward(0) * 1.2f, false);
            Notify("판매대 테스트: 카운터에서 E를 눌러 빵을 진열하고 영업을 시작해 보세요. (저장 안 됨)");
        }

        // MCP look at 덜컹상회 with the bait dish chosen, some coins and 호감도 to spend. Saving stays off.
        private void AutoShopPreview()
        {
            if (!Application.isPlaying) return;
            autoplaySaveLocked = true;
            progress.salesCoins += 4;
            progress.goodwill += 20;
            shopSelected = ShopBait;
            mode = ScreenMode.Shop;
        }

        // MCP look at the 판매대 screen: a few breads in the bag, one on display, ready to open. Saving stays off.
        private void AutoStallPanel()
        {
            if (!Application.isPlaying) return;
            autoplaySaveLocked = true;
            progress.prologue = true;
            progress.quest = Mathf.Max(progress.quest, 4);
            progress.learned |= 0b1111;
            progress.stallDay = 0;
            progress.displayBreads.Clear();
            foreach (int bread in new[] { 0, 0, 1, 2, 3, 3, 3 }) GainSample(bread);
            if (dayCycle != null) dayCycle.Clock = .1f;
            mode = ScreenMode.Explore;
            Enter(Room.Village, FrontDoor(0) + FrontDoorOutward(0) * 1.2f, false);
            PutOnDisplay(3);
            UseStall();
        }

        private IEnumerator LogStall()
        {
            int sold = -1;
            while (stallOpen || customer != null)
            {
                if (progress.breadsSold != sold)
                {
                    sold = progress.breadsSold;
                    Debug.Log($"[STALL] sold {sold} coins {progress.salesCoins} goodwill {progress.goodwill} display {progress.displayBreads.Count} customer {(customer != null ? customer.name + " " + customerStep : "-")} notice {notice}");
                }
                yield return new WaitForSeconds(.5f);
            }
            Debug.Log($"[STALL] closed · sold {progress.breadsSold} coins {progress.salesCoins} notice {notice}");
        }

        internal bool AutoplayRunning => autoplay;
        internal string AutoplayReport => string.Join("\n", autoplayLog);

        private void AutoLog(string line)
        {
            line = $"[{Time.unscaledTime:0.0}] q{progress.quest} {room} {mode}: {line}";
            autoplayLog.Add(line);
            Debug.Log("[AUTO] " + line);
        }

        private void AutoFail(string line)
        {
            autoplayFailure ??= line;
            AutoLog("실패 · " + line);
        }

        private IEnumerator Autoplay()
        {
            autoplay = true;
            autoplayFailure = null;
            autoplayLog.Clear();
            autoplaySaveLocked = true;
            try
            {
                AutoLog("새 게임 시작");
                RestartStory();
                yield return null;
                if (mode != ScreenMode.Naming) AutoFail("이름 짓기 화면이 안 열림: " + mode);
                nameInputs[0] = "자동";
                ConfirmNaming();
                nameInputs[1] = "자동빵집";
                ConfirmNaming();
                yield return AutoDialogues();

                for (int quest = 0; quest < Recipes.Length && autoplayFailure == null; quest++)
                {
                    if (progress.quest != quest) { AutoFail($"퀘스트 번호 불일치 (기대 {quest})"); break; }
                    AutoLog($"=== 퀘스트 {quest} · {Recipes[quest].Name} · 목표: {Objective()}");
                    yield return AutoQuest(quest);
                    yield return AutoDialogues();
                    if (autoplayFailure == null && quest < 7 && progress.quest != quest + 1)
                        AutoFail($"퀘스트 {quest} 끝났는데 다음으로 안 넘어감 (quest {progress.quest}, pending {progress.pending}, accepted {progress.accepted})");
                }
                if (autoplayFailure == null) yield return AutoSideSystems();
                AutoLog(autoplayFailure == null ? "완료 · 엔딩까지 진행됨" : "중단 · " + autoplayFailure);
            }
            finally
            {
                autoplay = false;
                autoGesture = null;
                System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "../Temp/autoplay.log"), AutoplayReport);
            }
        }

        private IEnumerator AutoQuest(int quest)
        {
            Room kitchen = Recipes[quest].Kitchen;
            if (quest == 0)
            {
                yield return AutoGoTo(Room.Home);
                yield return AutoUse(AutoAnchor(Interaction.Book), "연습테이블 편지");
                yield return AutoDialogues();
                if (!progress.prologue) { AutoFail("편지를 읽었는데 prologue가 안 켜짐"); yield break; }
            }
            switch (kitchen)
            {
                case Room.Bread:
                case Room.Cafe:
                    yield return AutoGoTo(kitchen);
                    yield return AutoUse(AutoAnchor(Interaction.Baker), "제빵사와 대화");
                    if (kitchen == Room.Cafe)
                    {
                        if (mode != ScreenMode.Puzzle) { AutoFail("구름카페 시식 행사(접기)가 안 열림: " + mode); yield break; }
                        yield return AutoUntil(() => mode != ScreenMode.Puzzle, 90, "접기 레슨 완료");
                        if (!progress.puzzle) AutoFail("접기 레슨을 끝냈는데 puzzle 플래그가 꺼져 있음");
                    }
                    yield return AutoDialogues();
                    if (!progress.accepted) { AutoFail("의뢰 수락이 안 됨"); yield break; }
                    yield return AutoBench(quest);
                    yield return AutoUse(AutoAnchor(Interaction.Baker), "제빵사에게 빵 전달");
                    break;
                case Room.Baguette:
                case Room.Dessert:
                    yield return AutoBreakIn(quest, kitchen);
                    break;
                default:
                    if (quest == 7)
                    {
                        yield return AutoGoTo(Room.Home);
                        yield return AutoBench(quest);
                        yield return AutoUse(AutoAnchor(Interaction.Workbench), "별꽃빵 진열");
                        if (mode != ScreenMode.Ending) { AutoFail("진열했는데 엔딩이 안 나옴: " + mode); yield break; }
                        AutoLog("엔딩 시작 · 크레딧 기다리는 중");
                        yield return AutoUntil(() => mode != ScreenMode.Ending, 40, "엔딩 크레딧");
                        if (room != Room.Village || !Finished) AutoFail($"엔딩 뒤 상태 이상 (room {room}, finished {Finished})");
                        yield return AutoDialogues();
                        yield break;
                    }
                    int resident = Array.IndexOf(StoryRequestChapters, quest);
                    string name = StoryResidents[resident];
                    yield return AutoGoTo(Room.Village);
                    yield return AutoUse(AutoText(name + " · 이야기"), name + "에게 의뢰 듣기");
                    yield return AutoDialogues();
                    if (!progress.accepted) { AutoFail(name + " 의뢰 수락이 안 됨"); yield break; }
                    yield return AutoGoTo(Room.Home);
                    yield return AutoBench(quest);
                    yield return AutoGoTo(Room.Village);
                    yield return AutoUse(AutoText(name + " · 이야기"), name + "에게 빵 전달");
                    break;
            }
        }

        // After the ending: practice bench, every notebook / overlay screen, 대굴's daily request and a bread bait.
        private IEnumerator AutoSideSystems()
        {
            AutoLog("=== 부가 시스템");
            yield return AutoGoTo(Room.Home);
            yield return AutoUse(AutoAnchor(Interaction.Book), "연습테이블");
            if (mode != ScreenMode.Practice) AutoFail("연습테이블에서 연습 화면이 안 열림: " + mode);
            else
            {
                int before = progress.practiceSuccesses[0], samples = progress.samples;
                StartPractice(0);
                yield return AutoUntil(() => mode != ScreenMode.Baking, 120, "식빵 연습");
                AutoLog($"연습 성공 {before} → {progress.practiceSuccesses[0]}, 시식용 빵 {samples} → {progress.samples}");
                if (progress.practiceSuccesses[0] != before + 1) AutoFail("연습 성공이 기록 안 됨");
            }
            foreach (ScreenMode screen in new[] { ScreenMode.Bag, ScreenMode.Book, ScreenMode.Album, ScreenMode.Storage, ScreenMode.Shop,
                         ScreenMode.NoticeBoard, ScreenMode.Daily, ScreenMode.Pause, ScreenMode.Photo })
            {
                mode = screen;
                for (int i = 0; i < 4; i++) yield return null;
                AutoLog("화면 열어 보기 · " + screen + (mode == screen ? "" : " → " + mode));
                if (mode == screen) CloseOverlay();
                yield return null;
                if (mode != ScreenMode.Explore) { AutoLog("닫은 뒤 화면 · " + mode); mode = ScreenMode.Explore; }
            }
            yield return AutoGoTo(Room.Village);
            yield return AutoUse(AutoAnchor(Interaction.Resident) ?? spots.Find(s => s.Text.StartsWith("대굴")), "대굴 일일 의뢰");
            yield return AutoDialogues();
            yield return AutoUntil(() => mode == ScreenMode.Explore, 5, "일일 의뢰 닫기");

            progress.baitDishes = Mathf.Max(progress.baitDishes, 1);
            AutoLog($"빵 미끼 시험 (접시 {progress.baitDishes}, 시식용 빵 {progress.samples}, 펫 {progress.pets})");
            int affinity = progress.petAffinity[0] + progress.petAffinity[1], pets = progress.pets;
            Spot bait = AutoText("빵 미끼 놓기");
            yield return AutoUse(bait, "빵 미끼 놓기");
            if (autoplayFailure != null) yield break;
            // Placed right beside the friend, the bait may be eaten at once.
            if (baitDish == null && progress.petAffinity[0] + progress.petAffinity[1] == affinity && progress.pets == pets)
            { AutoFail("미끼 접시가 안 놓임 (알림: " + notice + ")"); yield break; }
            yield return AutoUntil(() => baitDish == null, 60, "식물 친구가 미끼 먹기");
            yield return AutoDialogues();
            AutoLog($"미끼 결과 · 친밀도 합 {affinity} → {progress.petAffinity[0] + progress.petAffinity[1]}, 펫 {pets} → {progress.pets}, 알림: {notice}");
            if (mode == ScreenMode.PetNaming) { AutoLog("펫 이름 짓기 화면이 열림"); }
        }

        private IEnumerator AutoBreakIn(int quest, Room kitchen)
        {
            yield return AutoGoTo(Room.Village);
            string label = kitchen == Room.Baguette ? "책장 밀어 열기" : "창문으로 몰래 들어가기";
            Spot way = AutoText(label) ?? AutoText("좁은 틈으로 들어가기");
            yield return AutoUse(way, "몰래 들어가기");
            yield return AutoUntil(() => room == kitchen && transitionAlpha <= 0, 10, "잠입 진입");
            if (!OnMission) { AutoFail("몰래 들어왔는데 OnMission이 아님"); yield break; }
            AutoLog("목표: " + Objective());

            // Hide and come back out (E twice).
            Spot hide = AutoAnchor(Interaction.Hide);
            if (hide == null) AutoFail("숨기 지점 없음");
            else
            {
                yield return AutoUse(hide, "숨기");
                if (hiding != 1) AutoFail("숨기가 안 됨");
                ToggleHide();
                yield return null;
                if (hiding != 0) AutoFail("E로 숨기에서 안 나와짐");
            }
            // Sirens first, then every note, then the bin, the sample tray and the bench.
            foreach (Spot siren in spots.FindAll(s => s.Text == "사이렌 끄기"))
                yield return AutoUse(siren, "사이렌 끄기", hold: true);
            foreach (Spot clue in spots.FindAll(s => s.Clue != 0))
                yield return AutoUse(clue, "쪽지 줍기 " + clue.Clue);
            if (ClueCount() < RequiredClues) { AutoFail($"쪽지 {ClueCount()}/{RequiredClues}개만 모임"); yield break; }
            yield return AutoUse(AutoText("휴지통"), "쪽지 버리기");
            if (!progress.evidenceDisposed) { AutoFail("휴지통에 쪽지가 안 버려짐"); yield break; }
            yield return AutoUse(AutoText("시식용 빵 훔치기"), "시식용 빵 훔치기");
            if (!progress.sampleStolen) { AutoFail("시식용 빵을 못 훔침"); yield break; }
            yield return AutoBench(quest);
            if (!progress.fieldBake) { AutoFail("몰래 굽기 성공인데 fieldBake가 꺼져 있음"); yield break; }
            Spot exit = spots.Find(s => s.Text.EndsWith("로 빠져나가기"));
            yield return AutoUse(exit, "빠져나가기");
            yield return AutoUntil(() => room == Room.Village && transitionAlpha <= 0, 10, "탈출");
        }

        private IEnumerator AutoBench(int quest)
        {
            yield return AutoUse(AutoAnchor(Interaction.Workbench), "작업대");
            if (mode != ScreenMode.Baking) { AutoFail($"작업대에서 굽기가 안 열림 ({mode}, 알림: {notice})"); yield break; }
            float start = Time.unscaledTime;
            yield return AutoUntil(() => mode != ScreenMode.Baking, 240, "굽기");
            AutoLog($"굽기 끝 · {Time.unscaledTime - start:0}초, pending {progress.pending}");
            if (progress.pending != quest) AutoFail($"구웠는데 완성품이 의뢰 빵이 아님 (pending {progress.pending})");
        }

        private IEnumerator AutoGoTo(Room target)
        {
            if (room == target) yield break;
            if (room != Room.Village)
            {
                Spot exit = AutoAnchor(Interaction.Exit) ?? spots.Find(s => s.Text.EndsWith("로 빠져나가기"));
                yield return AutoUse(exit, "문으로 나가기");
                yield return AutoUntil(() => room == Room.Village && transitionAlpha <= 0, 10, "마을로 나가기");
                yield return AutoDialogues();
            }
            if (target == Room.Village || autoplayFailure != null) yield break;
            yield return AutoUse(AutoAnchor(Interaction.FrontDoor, (int)target - 1), ShopNames[(int)target] + " 문");
            yield return AutoUntil(() => room == target && transitionAlpha <= 0, 10, ShopNames[(int)target] + " 들어가기");
            yield return AutoDialogues();
        }

        // Stands on the point and presses E there (or holds it for hold spots).
        private IEnumerator AutoUse(Spot spot, string what, bool hold = false)
        {
            if (autoplayFailure != null) yield break;
            if (spot == null) { AutoFail(what + " · 상호작용 지점을 못 찾음"); yield break; }
            yield return AutoUntil(() => mode == ScreenMode.Explore && transitionAlpha <= 0, 10, what + " 전 대기");
            if (autoplayFailure != null) yield break;
            hero.position = spot.Position;
            Spot nearest = Nearest();
            AutoLog($"{what} · E ({spot.Text})");
            if (nearest != spot)
            {
                AutoLog($"경고 · 그 자리에서 E를 누르면 다른 것이 잡힘: {nearest?.Text ?? "없음"}");
                spot.Action();
            }
            else if (hold || spot.HoldSeconds > 0) spot.Action();
            else Interact();
            yield return null;
        }

        private IEnumerator AutoDialogues()
        {
            for (int i = 0; i < 20 && mode == ScreenMode.Dialogue; i++)
            {
                AutoLog("대사 · " + (lineSpeaker != null ? lineSpeaker + ": " : "") + dialogue.Replace("\n", " / "));
                AdvanceDialogue();
                yield return null;
                if (mode == ScreenMode.Dialogue) { AdvanceDialogue(); yield return null; }
                yield return AutoUntil(() => transitionAlpha <= 0, 10, "대사 뒤 전환");
            }
            if (mode is ScreenMode.Daily or ScreenMode.Shop or ScreenMode.NoticeBoard)
            {
                AutoLog("대사 뒤 열린 화면 · " + mode);
                CloseOverlay();
            }
        }

        private IEnumerator AutoUntil(Func<bool> done, float seconds, string what)
        {
            float end = Time.unscaledTime + seconds;
            while (!done())
            {
                if (Time.unscaledTime > end) { AutoFail($"{what} · {seconds}초 안에 안 끝남 (mode {mode}, step {step}, 피드백 \"{feedback}\", 알림 \"{notice}\")"); yield break; }
                yield return null;
            }
        }

        private Spot AutoText(string text) => spots.Find(s => s.Text == text);

        private Spot AutoAnchor(Interaction kind, int argument = -1)
        {
            if (!HasLayout || layouts[(int)room]?.anchors == null) return null;
            foreach (Anchor anchor in layouts[(int)room].anchors)
            {
                if (anchor.interaction != kind || (argument >= 0 && anchor.argument != argument) || anchor.point == null) continue;
                Spot spot = spots.Find(s => (s.Position - anchor.point.position).sqrMagnitude < .0004f);
                if (spot != null) return spot;
            }
            return null;
        }

        // ---------- screen input ----------
        private sealed class AutoStep
        {
            public Vector2 at;
            public bool down, up, timing;
            public float wait;
        }
        private List<AutoStep> autoGesture;
        private int autoGestureAt;
        private float autoGestureNext;
        private bool autoGestureFold;
        private int autoMisses, autoStage = -1;
        private float autoRollDirection = 1, autoRollX;

        // Called from OnGUI right after the mouse is read: replaces this frame's pointer, clicks and Space.
        private void AutoplayGUI()
        {
            if (!autoplay) return;
            if (mode == ScreenMode.Baking && (int)step != autoStage)
            {
                autoStage = (int)step;
                autoGesture = null;
                AutoLog($"굽기 단계 → {step}");
                return; // the new step's screen (and its editor guide) is only known after this frame's draw
            }
            if (mode == ScreenMode.Baking && stageMisses != autoMisses)
            {
                if (stageMisses > autoMisses) AutoLog($"단계 실패 ({step}): {feedback}");
                autoMisses = stageMisses;
            }
            if (autoGesture != null)
            {
                if (Time.unscaledTime < autoGestureNext) { pointer = AutoCanvas(autoGesture[Mathf.Max(0, autoGestureAt - 1)].at); return; }
                AutoStep s = autoGesture[autoGestureAt++];
                pointer = AutoCanvas(s.at);
                pointerDown = s.down;
                pointerUp = s.up;
                timingPressed = s.timing;
                autoGestureNext = Time.unscaledTime + s.wait;
                if (autoGestureAt >= autoGesture.Count) autoGesture = null;
                return;
            }
            if (mode == ScreenMode.Baking) AutoBake();
            else if (mode == ScreenMode.Puzzle) AutoFold();
        }

        private Vector2 AutoCanvas(Vector2 local) =>
            autoGestureFold ? local * FoldScale + FoldOffset : local * bakeScale + bakeOffset;

        private void AutoPlay(bool fold, params AutoStep[] steps)
        {
            autoGestureFold = fold;
            autoGesture = new List<AutoStep>(steps);
            autoGestureAt = 0;
            autoGestureNext = 0;
        }

        private static AutoStep Down(Vector2 at) => new() { at = at, down = true, wait = .05f };
        private static AutoStep Move(Vector2 at, float wait = 0) => new() { at = at, wait = wait };
        private static AutoStep Up(Vector2 at) => new() { at = at, up = true, wait = .1f };

        private void AutoClick(Rect rect) => AutoPlay(false, Down(rect.center), Up(rect.center), Move(rect.center, .25f));

        private void AutoDrag(bool fold, Vector2 from, IEnumerable<Vector2> through, float wait = 0)
        {
            var steps = new List<AutoStep> { Down(from) };
            Vector2 last = from;
            foreach (Vector2 p in through) { steps.Add(Move(p, wait)); last = p; }
            steps.Add(Up(last));
            steps.Add(Move(last, .2f));
            AutoPlay(fold, steps.ToArray());
        }

        private static IEnumerable<Vector2> Line(Vector2 a, Vector2 b, int count)
        {
            for (int i = 1; i <= count; i++) yield return Vector2.Lerp(a, b, i / (float)count);
        }

        private void AutoBake()
        {
            Recipe recipe = Recipes[bakeRecipe];
            switch (step)
            {
                case Step.Ingredients:
                {
                    int need = recipe.Ingredients & ~ingredientMask, extra = ingredientMask & ~recipe.Ingredients;
                    if (extra != 0) { AutoFail("엉뚱한 재료가 담김 " + extra); return; }
                    if (need != 0)
                    {
                        int i = 0;
                        while ((need & (1 << i)) == 0) i++;
                        Vector2 corner = new(34 + i % 2 * 164, 202 + i / 2 * 109);
                        Rect card = P(B("card_" + i, new Rect(corner.x - 2, corner.y - 2, 157, 105)));
                        Rect bowl = AutoBowl(recipe);
                        AutoPlay(false, Down(card.center), Move(Vector2.Lerp(card.center, bowl.center, .5f), .05f), Move(bowl.center, .05f), Up(bowl.center), Move(bowl.center, .1f));
                        return;
                    }
                    if (recipe.Techniques != 0)
                    {
                        if (bakeRecipe == 7)
                        {
                            for (int row = 0; row < Roles.Length; row++)
                                if (roleChoices[row] != row) { AutoClick(P(B("chip_" + row, new Rect(505, 466 + row * 24, 265, 22)))); return; }
                        }
                        else if (techniqueMask != recipe.Techniques)
                        {
                            int i = 0;
                            while (((techniqueMask ^ recipe.Techniques) & (1 << i)) == 0) i++;
                            AutoClick(P(B("chip_" + i, new Rect(412 + i % 2 * 170, 474 + i / 2 * 38, 160, 30))));
                            return;
                        }
                        if (techniqueMask != recipe.Techniques) return;
                    }
                    AutoClick(P(B("button", new Rect(382, 572, 387, 66))));
                    return;
                }
                case Step.Knead:
                {
                    float speed = .84f + bakeRecipe * .022f + kneads * .10f;
                    float phase = Mathf.PingPong((Now - stageTime) * speed, 1);
                    float target = .23f + (kneads * 5 + bakeRecipe) % 7 * .085f;
                    float tolerance = .109f - bakeRecipe * .0015f - kneads * .0062f;
                    if (Mathf.Abs(phase - target) <= tolerance * .7f) timingPressed = true;
                    return;
                }
                case Step.Shape:
                {
                    Vector2[] path = ShapePath(ShapeGarnish);
                    var through = new List<Vector2>();
                    for (int i = 1; i < path.Length; i++) through.Add(path[i]);
                    AutoDrag(false, path[0], through);
                    return;
                }
                case Step.Technique:
                    AutoTechnique();
                    return;
                case Step.Oven:
                {
                    float roundProgress = ovenHits / (OvenChecks - 1f);
                    float speed = (.39f + bakeRecipe * .018f + ovenHits * .072f) * Mathf.Lerp(1f, .65f, roundProgress);
                    float phase = Mathf.Repeat((Now - stageTime) * speed, 1);
                    float target = .28f + (ovenHits * 3 + stageMisses + shapes) % 6 * .085f;
                    float tolerance = .083f - bakeRecipe * .0014f - ovenHits * .004f;
                    if (Mathf.Abs(phase - target) <= tolerance * .7f) timingPressed = true;
                    return;
                }
                case Step.Result:
                    AutoLog(result == bakeRecipe ? "결과 · 성공" : $"결과 · 실패작/다른 빵 ({result})");
                    if (result != bakeRecipe) AutoFail("정답대로 만들었는데 결과가 다름: " + result);
                    AutoClick(P(B("button", new Rect(31, 602, 738, 50))));
                    return;
            }
        }

        private Rect AutoBowl(Recipe recipe)
        {
            bool choosesTechniques = recipe.Techniques != 0;
            Rect bowlArea = B("bowl", choosesTechniques ? new Rect(479, 240, 196, 196) : new Rect(394, 191, 355, 355));
            if (choosesTechniques)
            {
                float top = BakeHidden("recipe_hint") ? bowlArea.y : B("recipe_hint", new Rect(385, 190, 385, 50)).yMax + 4;
                float bottom = B("tech_title", new Rect(385, 440, 385, 24)).y - 4;
                float side = Mathf.Min(bowlArea.width, bowlArea.height, bottom - top);
                if ((bowlArea.y < top || bowlArea.yMax > bottom) && side > 40)
                    bowlArea = new Rect(bowlArea.center.x - side / 2, top + (bottom - top - side) / 2, side, side);
            }
            return P(bowlArea);
        }

        private void AutoTechnique()
        {
            switch (CurrentTechniqueGame)
            {
                case Fermentation:
                {
                    float rise = (Now - stageTime) * (.2f + bakeRecipe * .01f);
                    if (rise >= .72f && rise <= .8f) timingPressed = true;
                    return;
                }
                case ButterFold:
                {
                    const float lineY = 381, left = 183, right = 614;
                    Vector2 a = Follow("art", ButterArt, P(left, lineY)), b = Follow("art", ButterArt, P(right, lineY)), handle = Follow("art", ButterArt, P(171, lineY));
                    GuideLine(ref a, ref b, ref handle);
                    AutoDrag(false, handle, Line(handle, new Vector2(Mathf.Lerp(a.x, b.x, .66f), a.y), 10));
                    return;
                }
                case SweetFilling:
                {
                    const float lineY = 396, left = 161, right = 626;
                    Vector2 a = Follow("art", FillingArt, P(left, lineY)), b = Follow("art", FillingArt, P(right, lineY)), handle = Follow("art", FillingArt, P(148, lineY));
                    GuideLine(ref a, ref b, ref handle);
                    var through = new List<Vector2> { a };
                    through.AddRange(Line(a, new Vector2(b.x - 4, a.y), 40));
                    AutoDrag(false, handle, through);
                    return;
                }
                default:
                {
                    int art = CrispPicture;
                    Rect bread = art switch { 1 => new Rect(192, 336, 403, 120), 7 => new Rect(274, 286, 250, 232), _ => new Rect(276, 276, 294, 265) };
                    (float left, float right, float lineY, float startX) = art switch { 1 => (185f, 602f, 396f, 176f), 7 => (237f, 560f, 408f, 228f), _ => (240f, 601f, 408f, 239f) };
                    bool own = OnOwnScreen("bake_crisp");
                    Rect artStart = own ? bread : CrispArt;
                    Vector2 offset = new(-91, -127);
                    Rect rest = new(new Vector2(startX, lineY) + offset, new Vector2(190, 121));
                    Vector2 a = Follow("art", artStart, P(left, lineY)), b = Follow("art", artStart, P(right, lineY));
                    if (EditorGuide() is Vector2[] g) { a = g[0]; b = new Vector2(g[^1].x, a.y); }
                    Rect resting = P(Follow("sprayer", own ? rest : SprayerRest, rest));
                    var through = new List<Vector2>();
                    for (int k = 0; k <= 10; k++) through.Add(new Vector2(a.x + (b.x - 6 - a.x) * (k + .5f) / 10, a.y));
                    AutoDrag(false, resting.center, through, .14f);
                    return;
                }
            }
        }

        private void AutoFold()
        {
            switch (puzzleIndex)
            {
                case 0:
                {
                    Rect resting = FL("butter", F(221, 179, 88, 172));
                    Vector2[] box = FoldGuide("target", F(423, 231), F(519, 231), F(519, 293), F(423, 293), F(423, 231));
                    Vector2 low = box[0], high = box[0];
                    foreach (Vector2 corner in box) { low = Vector2.Min(low, corner); high = Vector2.Max(high, corner); }
                    Rect target = Rect.MinMaxRect(low.x, low.y, high.x, high.y);
                    Vector2 middle = new(resting.width * .5f, resting.height * 84 / 172);
                    Rect grab = new(resting.x, resting.y + resting.height * 36 / 172, resting.width, resting.height * 96 / 172);
                    Vector2 drop = target.center - middle + (grab.center - resting.position);
                    AutoDrag(true, grab.center, Line(grab.center, drop, 8));
                    return;
                }
                case 1:
                case 2:
                {
                    Vector2[] line = puzzleIndex == 1 ? FoldGuide("fold_line", F(286, 265), F(404, 265)) : FoldGuide("fold_line", F(522, 265), F(406, 265));
                    AutoDrag(true, line[0], Line(line[0], line[^1], 10));
                    return;
                }
                case 3:
                case 4:
                {
                    int stage = puzzleIndex;
                    Rect sheet = FL("sheet", F(FoldStageArt[stage]));
                    Vector2[] path = FoldGuide("pin_path", F(stage == 3 ? 328 : 308, 265), F(stage == 3 ? 483 : 502, 265));
                    float left = Mathf.Min(path[0].x, path[^1].x), right = Mathf.Max(path[0].x, path[^1].x);
                    autoGestureFold = true;
                    if (!shapeStart.HasValue)
                    {
                        float x = foldPinX < left || foldPinX > right ? (left + right) * .5f : foldPinX;
                        autoRollX = x;
                        pointer = AutoCanvas(new Vector2(x, sheet.center.y));
                        pointerDown = true;
                        return;
                    }
                    autoRollX += autoRollDirection * 430 * Mathf.Max(Time.unscaledDeltaTime, .001f);
                    if (autoRollX > right - 2) { autoRollX = right - 2; autoRollDirection = -1; }
                    if (autoRollX < left + 2) { autoRollX = left + 2; autoRollDirection = 1; }
                    pointer = AutoCanvas(new Vector2(autoRollX, sheet.center.y));
                    return;
                }
            }
        }
    }
}
#endif
