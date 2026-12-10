using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Dialogue;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Orders;
using CatMergeTown.Save;
using CatMergeTown.Tutorial;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-025 완료 기준: 마을 1 튜토리얼 (레벨 §5) 과 마을 2 입장 안내.
    /// - 주문 1 → 밀 바구니 탭(에너지 1 안내) → 밀 머지 → 납품 버튼 강조 → 복구율 10% 연출 → 첫 증강 화면 문구 순서.
    /// - 안내한 조작 전에는 다음 단계로 넘어가지 않는다.
    /// - 첫 증강 화면에 §5 안내 문구 + 리롤 설명 1줄. 주문 2부터 안내 없음. 마을 2 입장 증강 화면에 §5 안내 1줄.
    /// 실제 데이터 테이블과 보드 화면(컨트롤러·HUD·주문 패널·증강 화면)을 EditMode 로 만든다.
    /// </summary>
    public class TutorialTests
    {
        private const string WheatBasket = "wheat_basket";

        private GameConfig _config;
        private GameDatabase _db;
        private double _now = 1_800_000_000d;
        private readonly List<Object> _cleanup = new List<Object>();

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(_config);
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup)
                if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private sealed class Screen
        {
            public BoardScreenController Controller;
            public BoardView Board;
            public TopHudView Hud;
            public OrderPanelView Panel;
            public AugmentSelectionView Augment;
            public TutorialGuideView Guide;
            public TutorialScript Script;
            public MemoryTutorialProgressStore Store;
            public GeneratorService Generators;
            public NpcDialogueView Dialogue;

            public TutorialFlow Flow => Guide.Flow;
            public TutorialStep Step => Guide.Flow.Step;
        }

        private T NewUi<T>(string name, Transform parent = null) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            else _cleanup.Add(go);
            var existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        /// <summary>메인 씬의 보드 화면 + 증강 화면 + 튜토리얼 안내를 흉내 낸다.</summary>
        private Screen NewScreen(string village, MemoryTutorialProgressStore store = null, IOrderProgressStore orderStore = null,
            bool withDialogue = false, bool assembled = true)
        {
            var s = new Screen { Store = store ?? new MemoryTutorialProgressStore() };
            var canvas = NewUi<RectTransform>("Canvas");
            var root = NewUi<RectTransform>("SafeAreaRoot", canvas);
            s.Board = NewUi<BoardView>("MergeBoard", root);
            var gens = s.Board.gameObject.AddComponent<BoardGeneratorController>();
            var energy = new EnergyService(_config, () => _now, new MemoryEnergyStateStore());
            gens.Energy = energy;
            s.Board.VillageId = village;
            var startBoard = BoardSetup.CreateStartBoard(_db);
            if (assembled) BoardSetup.AssembleAllPieces(startBoard); // 12-10 밀 바구니 조각 조립은 Village1_FullSequence 에서만 따로 본다
            s.Board.Bind(_db, startBoard);

            s.Hud = NewUi<TopHudView>("TopHud", root);
            s.Panel = NewUi<OrderPanelView>("OrderPanel", root);
            s.Controller = root.gameObject.AddComponent<BoardScreenController>();
            s.Controller.Board = s.Board;
            s.Controller.Hud = s.Hud;
            s.Controller.OrderPanel = s.Panel;
            s.Controller.AugmentStore = new MemoryAugmentStateStore();
            s.Controller.OrderStore = orderStore;
            s.Controller.TutorialStore = s.Store;
            s.Controller.PlaytestLog = null;
            if (withDialogue)
            {
                s.Dialogue = NewUi<NpcDialogueView>("Dialogue", root);
                s.Dialogue.SetDatabase(DialogueDatabase.FromCsv(ReadTable("npcs.csv"), ReadTable("order_dialogues.csv")));
                s.Controller.Dialogue = s.Dialogue;
            }
            s.Controller.Connect(); // EditMode 에서는 OnEnable 이 돌지 않는다

            // 생산기 서비스 (EditMode 에서는 BoardGeneratorController.OnEnable 이 돌지 않아 직접 만든다)
            s.Generators = new GeneratorService(_db, s.Board.Model, energy, () => _now, village, new MemoryGeneratorStateStore());

            s.Script = ScriptableObject.CreateInstance<TutorialScript>();
            _cleanup.Add(s.Script);
            s.Augment = NewUi<AugmentSelectionView>("AugmentSelection", canvas);
            s.Guide = NewUi<TutorialGuideView>("TutorialGuide", canvas);
            s.Guide.Script = s.Script;
            s.Guide.Controller = s.Controller;
            s.Guide.AugmentView = s.Augment;
            s.Guide.Subscribe();
            s.Flow.AttachGenerators(s.Generators);

            HookAugmentScreen(s);
            s.Guide.Tick(0f);
            return s;
        }

        /// <summary>AugmentSelectionView 의 컨트롤러 연결(OnEnable)을 흉내 낸다 — 미루기 중이면 열지 않는다.</summary>
        private void HookAugmentScreen(Screen s)
        {
            var c = s.Controller;
            System.Action<AugmentRequest> open = r =>
            {
                s.Augment.Bind(_db, c.Orders, c.Augments, c.AugmentTriggers, new SeededRandom(5));
                s.Augment.HandleRequest(r);
            };
            c.AugmentSelectionRequested += open;
            c.RefreshAugmentBoardBlock();
            if (!c.IsAugmentScreenHeld && c.AugmentTriggers.TryGetCurrent(out var pending)) open(pending);
        }

        private static List<Vector2Int> CellsOf(BoardModel board, ItemRef item) =>
            board.Pieces().Where(kv => kv.Value.IsItem && kv.Value.Item.Equals(item)).Select(kv => kv.Key).ToList();

        private static void MergeTwoWheat(Screen s)
        {
            var cells = CellsOf(s.Board.Model, new ItemRef("A", 1));
            Assert.GreaterOrEqual(cells.Count, 2, "밀 2개");
            Assert.AreEqual(BoardMoveResult.Merged, s.Board.Model.Drop(cells[0], cells[1]));
        }

        private static void PlaceItem(Screen s, ItemRef item)
        {
            Assert.IsTrue(s.Board.Model.TryFindNearestEmpty(Vector2Int.zero, out var cell));
            Assert.IsTrue(s.Board.Model.TryPlace(BoardPiece.CreateItem(item), cell));
        }

        private static RectTransform OrderCardRoot(Screen s, int orderNo) =>
            (RectTransform)s.Panel.Cards.First(c => c.OrderNo == orderNo && c.Root.activeSelf).Root.transform;

        // ───────── 순서 ─────────

        [Test]
        public void Village1_FullSequence_OrderTapMergeDeliverRestoreAugment()
        {
            var s = NewScreen("V01", assembled: false);
            var store = s.Store;

            // 1. 주문 1 → "밀가루를 만들어 주세요" (빵집 주인), 주문 카드 강조, 화면 탭으로 넘김
            Assert.IsTrue(s.Flow.IsActive);
            Assert.AreEqual(TutorialStep.OrderIntro, s.Step);
            Assert.IsTrue(s.Guide.IsOverlayVisible);
            Assert.AreEqual("밀가루를 만들어 주세요", s.Guide.ShownText);
            Assert.IsTrue(s.Guide.IsTapCatcherActive);
            Assert.AreSame(OrderCardRoot(s, 1), s.Guide.HighlightTarget, "주문 1 카드 강조");
            Assert.IsTrue(s.Guide.IsOrderPanelBlocked, "납품 단계 전에는 주문 패널을 막는다");
            Assert.AreEqual((int)TutorialStep.OrderIntro, store.Step, "진행 단계 기록");
            Assert.IsTrue(s.Guide.TapIntro());
            s.Guide.Tick(0f);

            // 2-0. 12-10 가십하버식: 밀 바구니 조각 2개를 겹친다 — 조각 강조, 탭해도 생산 안 됨
            Assert.AreEqual(TutorialStep.TapGenerator, s.Step);
            StringAssert.Contains("조각", s.Guide.ShownText);
            var pieceTarget = s.Guide.HighlightTarget?.GetComponent<BoardPieceView>();
            Assert.IsNotNull(pieceTarget, "조각 강조");
            Assert.IsTrue(pieceTarget.Piece.IsFragment);
            Assert.AreNotEqual(ProduceResult.Produced, s.Generators.Tap(WheatBasket), "조각은 생산하지 않는다");
            Assert.AreEqual(1, BoardSetup.AssembleAllPieces(s.Board.Model));
            s.Board.Refresh();
            s.Guide.Tick(0f);

            // 2. 밀 바구니 탭 — 손가락, 에너지 1 사용 안내
            Assert.AreEqual(TutorialStep.TapGenerator, s.Step);
            StringAssert.Contains("에너지 1", s.Guide.ShownText);
            Assert.IsTrue(s.Guide.IsFingerVisible);
            var target = s.Guide.HighlightTarget;
            Assert.IsNotNull(target, "밀 바구니 강조");
            var pv = target.GetComponent<BoardPieceView>();
            Assert.IsNotNull(pv);
            Assert.IsTrue(pv.Piece.IsGenerator && pv.Piece.GenId == WheatBasket);
            int energyBefore = s.Controller.Energy.Current;
            Assert.AreEqual(ProduceResult.Produced, s.Generators.Tap(WheatBasket));
            Assert.AreEqual(energyBefore - 1, s.Controller.Energy.Current, "탭 1번 = 에너지 1");
            s.Guide.Tick(0f);

            // 3. 밀 2개 머지 → 밀가루
            Assert.AreEqual(TutorialStep.Merge, s.Step);
            Assert.AreEqual(s.Script.mergeText, s.Guide.ShownText);
            var mergeTarget = s.Guide.HighlightTarget.GetComponent<BoardPieceView>();
            Assert.IsTrue(mergeTarget.Piece.IsItem && mergeTarget.Piece.Item.Equals(new ItemRef("A", 1)), "밀 강조");
            MergeTwoWheat(s);
            s.Guide.Tick(0f);

            // 4. 납품 버튼 강조
            Assert.AreEqual(TutorialStep.Deliver, s.Step);
            Assert.IsFalse(s.Guide.IsOrderPanelBlocked);
            var card = s.Panel.Cards.First(c => c.OrderNo == 1);
            Assert.AreSame(card.DeliverButton.transform, s.Guide.HighlightTarget, "납품 버튼 강조");
            Assert.IsFalse(s.Controller.AugmentTriggers.HasPendingRequest);
            Assert.AreEqual(DeliverResult.Delivered, s.Panel.Deliver(s.Panel.Cards.ToList().IndexOf(card)));
            s.Guide.Tick(0f);

            // 4-1. 골드 안내 (12-04: 복구율 대신 "골드 +10! [홈]에서 마을을 고쳐요") — 증강 화면은 아직 열리지 않는다
            Assert.AreEqual(TutorialStep.RestoreFx, s.Step);
            StringAssert.Contains("+" + _db.GetOrder("V01", 1).Gold, s.Guide.ShownText);
            Assert.AreSame(s.Hud.GoldText.rectTransform, s.Guide.HighlightTarget, "골드 강조");
            Assert.IsTrue(s.Controller.AugmentTriggers.HasPendingRequest, "첫 증강 요청은 큐에 있다");
            Assert.IsTrue(s.Controller.IsAugmentScreenHeld);
            Assert.IsFalse(s.Augment.IsOpen, "복구율 연출이 먼저");
            s.Guide.Tick(60f);
            Assert.AreEqual(TutorialStep.RestoreFx, s.Step, "T-098: 시간으로는 넘어가지 않는다");
            Assert.IsFalse(s.Augment.IsOpen);
            Assert.IsTrue(s.Guide.IsTapCatcherActive, "복구율 안내는 눌러서 넘긴다");
            TapGuideToNextStep(s);

            // 5. 첫 증강 화면 — §5 문구 + 리롤 설명 1줄
            Assert.AreEqual(TutorialStep.AugmentIntro, s.Step);
            Assert.IsFalse(s.Controller.IsAugmentScreenHeld);
            Assert.IsTrue(s.Augment.IsOpen, "복구율 연출 뒤 첫 증강 화면");
            Assert.IsFalse(s.Guide.IsOverlayVisible, "증강 화면 위에는 보드 안내를 그리지 않는다");
            string guide = s.Augment.ShownGuide;
            StringAssert.Contains("행운 카드 하나를 골라 보세요! 고른 카드는 계속 가지고 다녀요.", guide);
            // 12-08 피드백: 리롤 설명은 뺐고, 첫 카드만 고르게 유도한다 (리롤 버튼 숨김)
            Assert.AreEqual(0, s.Augment.ForcedPick, "첫 카드를 고르게 유도");
            Assert.IsFalse(s.Augment.RerollButton.gameObject.activeSelf, "튜토리얼 첫 카드 화면엔 리롤 버튼 없음");
            Assert.IsTrue(s.Augment.GuideText.gameObject.activeSelf);

            Assert.AreEqual(AugmentSelectResult.Selected, s.Augment.ChooseCard(0));
            s.Augment.Tick(10f);
            s.Guide.Tick(0f);

            // 6. 끝 — 주문 2부터 안내 없음
            Assert.AreEqual(TutorialStep.Done, s.Step);
            Assert.AreEqual((int)TutorialStep.Done, store.Step);
            Assert.IsFalse(s.Flow.IsActive);
            Assert.IsFalse(s.Guide.IsOverlayVisible);
            Assert.IsFalse(s.Guide.IsOrderPanelBlocked);
            Assert.IsTrue(s.Controller.Orders.Progress.GetStatus(2) == OrderStatus.Open, "주문 2 열림");
            PlaceItem(s, new ItemRef("A", 3));
            s.Guide.Tick(1f);
            Assert.IsFalse(s.Guide.IsOverlayVisible);
            Assert.AreEqual(DeliverResult.Delivered, s.Controller.Orders.TryDeliver(2));
            s.Guide.Tick(1f);
            Assert.IsFalse(s.Guide.IsOverlayVisible, "주문 2 뒤에도 안내 없음");
            Assert.AreEqual(TutorialStep.Done, s.Step);
        }

        [Test]
        public void Steps_DoNotAdvance_WithoutGuidedAction()
        {
            var s = NewScreen("V01");

            // 1단계: 시간이 흐르거나 다른 조작을 해도 그대로 (탭해야 넘어간다)
            s.Guide.Tick(60f);
            Assert.AreEqual(ProduceResult.Produced, s.Generators.Tap(WheatBasket));
            s.Guide.Tick(0f);
            Assert.AreEqual(TutorialStep.OrderIntro, s.Step, "1단계는 안내 탭 전에는 넘어가지 않는다");
            Assert.IsTrue(s.Guide.TapIntro());

            // 2단계: 머지는 안내한 조작(밀 바구니 탭)이 아니다
            Assert.IsFalse(s.Guide.TapIntro(), "1단계가 지나면 안내 탭은 무시");
            MergeTwoWheat(s);
            s.Guide.Tick(60f);
            Assert.AreEqual(TutorialStep.TapGenerator, s.Step, "탭 전에는 넘어가지 않는다");
            Assert.IsTrue(s.Guide.IsOrderPanelBlocked);

            // 탭 → 3단계. 보드에는 아직 밀가루가 1개 있으므로 (앞서 겹침) 머지 단계는 바로 끝난다.
            // 머지를 하지 않은 경우: 새 보드로 확인
            var s2 = NewScreen("V01");
            Assert.IsTrue(s2.Guide.TapIntro());
            Assert.AreEqual(ProduceResult.Produced, s2.Generators.Tap(WheatBasket));
            Assert.AreEqual(TutorialStep.Merge, s2.Step);
            Assert.AreEqual(ProduceResult.Produced, s2.Generators.Tap(WheatBasket));
            s2.Guide.Tick(60f);
            Assert.AreEqual(TutorialStep.Merge, s2.Step, "머지 전에는 넘어가지 않는다");
            MergeTwoWheat(s2);
            Assert.AreEqual(TutorialStep.Deliver, s2.Step);

            // 4단계: 납품 전에는 그대로, 증강 화면도 열리지 않는다
            s2.Guide.Tick(60f);
            Assert.AreEqual(TutorialStep.Deliver, s2.Step, "납품 전에는 넘어가지 않는다");
            Assert.IsFalse(s2.Augment.IsOpen);

            // 5단계(증강): 고르기 전에는 끝나지 않는다
            Assert.AreEqual(DeliverResult.Delivered, s2.Controller.Orders.TryDeliver(1));
            s2.Guide.Tick(60f);
            Assert.AreEqual(TutorialStep.RestoreFx, s2.Step, "복구율 안내는 터치 전에는 넘어가지 않는다");
            TapGuideToNextStep(s2);
            Assert.AreEqual(TutorialStep.AugmentIntro, s2.Step);
            Assert.IsTrue(s2.Augment.Reroll(), "리롤해도");
            s2.Guide.Tick(60f);
            Assert.AreEqual(TutorialStep.AugmentIntro, s2.Step, "증강을 고르기 전에는 끝나지 않는다");
            StringAssert.Contains("하나를 골라 보세요", s2.Augment.ShownGuide, "리롤 뒤에도 안내가 남는다");
        }

        [Test]
        public void NpcDialogue_HidesGuide_AndPausesRestoreFx()
        {
            var s = NewScreen("V01", withDialogue: true);
            s.Dialogue.Director.ShowRequestAfterDeliver = true; // 대사가 안내를 멈추는지 확인용 (게임은 납품 뒤 대사 꺼짐, 12-06)
            Assert.IsTrue(s.Dialogue.IsShowing, "주문 1 요청 대사");
            s.Guide.Tick(0f);
            Assert.IsFalse(s.Guide.IsOverlayVisible, "대사가 끝난 뒤 안내");
            s.Dialogue.Next();
            s.Guide.Tick(0f);
            Assert.IsTrue(s.Guide.IsOverlayVisible);
            Assert.AreEqual("밀가루를 만들어 주세요", s.Guide.ShownText);
            Assert.AreEqual("보리", s.Guide.ShownSpeaker, "말하는 사람 = 빵집 주인 (대사 표 이름)");

            Assert.IsTrue(s.Guide.TapIntro());
            Assert.AreEqual(ProduceResult.Produced, s.Generators.Tap(WheatBasket));
            MergeTwoWheat(s);
            Assert.AreEqual(DeliverResult.Delivered, s.Controller.Orders.TryDeliver(1));
            Assert.IsTrue(s.Dialogue.IsShowing, "다음 주문 요청 대사 (이 테스트에서만 켬)");
            s.Guide.Tick(60f);
            Assert.AreEqual(TutorialStep.RestoreFx, s.Step, "대사 중에는 복구율 안내가 넘어가지 않는다");
            Assert.AreEqual(DialogueTapResult.None, s.Guide.Tap(), "대사 중에는 안내 터치를 받지 않는다");
            while (s.Dialogue.IsShowing) s.Dialogue.Next();
            s.Guide.Tick(0f);
            TapGuideToNextStep(s);
            Assert.AreEqual(TutorialStep.AugmentIntro, s.Step);
            Assert.IsTrue(s.Augment.IsOpen);
        }

        // ───────── T-098 터치로 넘기기 ─────────

        /// <summary>안내 상자를 눌러 다음 단계로: 출력 중이면 1번(전부 보이기) + 1번(다음), 다 보였으면 1번.</summary>
        private static void TapGuideToNextStep(Screen s)
        {
            var before = s.Step;
            s.Guide.Tick(0f);
            var r = s.Guide.Tap();
            if (r == DialogueTapResult.RevealedAll)
            {
                Assert.AreEqual(before, s.Step, "전부 보이기 터치로는 넘어가지 않는다");
                r = s.Guide.Tap();
            }
            Assert.AreEqual(DialogueTapResult.Advance, r);
            s.Guide.Tick(0f);
        }

        /// <summary>대사 창을 터치로 넘긴다: 출력 중 1번(전부 보이기) + 1번(다음 줄/닫기).</summary>
        private static void TapDialogueLine(NpcDialogueView view)
        {
            Assert.IsTrue(view.IsShowing);
            Assert.IsTrue(view.IsTyping, "새 줄은 한 글자씩 나온다");
            Assert.AreEqual(DialogueTapResult.RevealedAll, view.Tap());
            Assert.IsTrue(view.IsLineComplete);
            Assert.IsTrue(view.IsAdvanceMarkVisible, "다 보이면 ▼ 표시");
            Assert.AreEqual(DialogueTapResult.Advance, view.Tap());
        }

        [Test]
        public void T098_GuideText_TapRevealsAll_ThenTapAdvances_TimeNeverAdvances()
        {
            var s = NewScreen("V01");
            Assert.AreEqual(TutorialStep.OrderIntro, s.Step);
            Assert.IsTrue(s.Guide.IsTyping, "안내 문구가 한 글자씩 나온다");
            Assert.IsFalse(s.Guide.IsAdvanceMarkVisible, "출력 중에는 ▼ 없음");

            // 시간이 아무리 흘러도 1단계 그대로 (글자만 다 보인다)
            for (int i = 0; i < 100; i++) s.Guide.Tick(10f);
            Assert.AreEqual(TutorialStep.OrderIntro, s.Step);
            Assert.IsTrue(s.Guide.IsTextComplete);
            Assert.IsTrue(s.Guide.IsAdvanceMarkVisible, "다 보이면 ▼ 표시");

            // 다시: 새 화면에서 출력 중 터치 → 전부 보이기 → 터치 → 다음 단계
            var s2 = NewScreen("V01");
            Assert.IsTrue(s2.Guide.IsTyping);
            Assert.AreEqual(DialogueTapResult.RevealedAll, s2.Guide.Tap());
            Assert.AreEqual(TutorialStep.OrderIntro, s2.Step, "첫 터치는 전부 보이기만");
            Assert.IsTrue(s2.Guide.IsTextComplete);
            Assert.AreEqual(s2.Script.orderIntroText.Length, s2.Guide.VisibleChars);
            Assert.AreEqual(DialogueTapResult.Advance, s2.Guide.Tap());
            Assert.AreEqual(TutorialStep.TapGenerator, s2.Step, "두 번째 터치로 다음 단계");
            Assert.IsFalse(s2.Guide.IsTapCatcherActive, "조작 단계는 터치로 넘기지 않는다");
            Assert.AreEqual(DialogueTapResult.None, s2.Guide.Tap());
            Assert.AreEqual(TutorialStep.TapGenerator, s2.Step);
        }

        [Test]
        public void T098_LastDialogueLine_TapClosesDialogue_AndTutorialMovesOn()
        {
            var s = NewScreen("V01", withDialogue: true);

            // 주문 1 요청 대사 (1줄) — 시간으로는 닫히지 않는다
            Assert.IsTrue(s.Dialogue.IsShowing);
            for (int i = 0; i < 100; i++)
            {
                s.Dialogue.Tick(10f);
                s.Guide.Tick(10f);
            }
            Assert.IsTrue(s.Dialogue.IsShowing, "시간이 흘러도 대사는 그대로");
            Assert.IsFalse(s.Guide.IsOverlayVisible);

            // 마지막 줄: 터치(다 보인 상태) → 닫힘 → 튜토리얼 1단계 안내가 나온다
            Assert.IsTrue(s.Dialogue.IsLineComplete);
            Assert.AreEqual(DialogueTapResult.Advance, s.Dialogue.Tap());
            Assert.IsFalse(s.Dialogue.IsShowing, "마지막 줄 터치 → 대화 닫힘");
            s.Guide.Tick(0f);
            Assert.IsTrue(s.Guide.IsOverlayVisible, "튜토리얼 안내로 이어진다");
            Assert.AreEqual(TutorialStep.OrderIntro, s.Step);
            TapGuideToNextStep(s);
            Assert.AreEqual(TutorialStep.TapGenerator, s.Step);

            // 납품 → 다음 주문 요청 대사 (12-06 감사 대사 없음). 모두 터치로 넘기면 복구율 안내 → 터치 → 첫 증강
            Assert.AreEqual(ProduceResult.Produced, s.Generators.Tap(WheatBasket));
            MergeTwoWheat(s);
            Assert.AreEqual(DeliverResult.Delivered, s.Controller.Orders.TryDeliver(1));
            Assert.AreEqual(TutorialStep.RestoreFx, s.Step);
            int guard = 0;
            while (s.Dialogue.IsShowing && guard++ < 10) TapDialogueLine(s.Dialogue);
            Assert.IsFalse(s.Dialogue.IsShowing, "마지막 줄 터치 → 대화 닫힘");
            s.Guide.Tick(0f);
            Assert.IsTrue(s.Guide.IsOverlayVisible);
            StringAssert.Contains("[홈]", s.Guide.ShownText); // 12-04: 복구율 대신 골드 안내
            TapGuideToNextStep(s);
            Assert.AreEqual(TutorialStep.AugmentIntro, s.Step, "튜토리얼 다음 단계 (첫 증강)");
            Assert.IsTrue(s.Augment.IsOpen);
        }

        // ───────── 끝난 뒤 · 다시 켬 ─────────

        [Test]
        public void TutorialDone_NoGuide_FirstAugmentOpensImmediately()
        {
            var s = NewScreen("V01", new MemoryTutorialProgressStore { Step = (int)TutorialStep.Done });
            Assert.IsFalse(s.Flow.IsActive);
            Assert.IsFalse(s.Guide.IsOverlayVisible);
            Assert.IsFalse(s.Controller.IsAugmentScreenHeld);
            Assert.IsFalse(s.Guide.IsOrderPanelBlocked);
            PlaceItem(s, new ItemRef("A", 2));
            Assert.AreEqual(DeliverResult.Delivered, s.Controller.Orders.TryDeliver(1));
            s.Guide.Tick(0f);
            Assert.IsTrue(s.Augment.IsOpen, "튜토리얼이 끝났으면 바로 연다");
            Assert.AreEqual("", s.Augment.ShownGuide, "안내 문구 없음");
        }

        [Test]
        public void Reload_MidTutorial_ResumesSavedStep()
        {
            var store = new MemoryTutorialProgressStore { Step = (int)TutorialStep.Merge };
            var s = NewScreen("V01", store);
            Assert.AreEqual(TutorialStep.Merge, s.Step, "저장된 단계에서 다시 시작");
            Assert.AreEqual(s.Script.mergeText, s.Guide.ShownText);
        }

        [Test]
        public void Reload_AfterOrder1_WithPendingAugment_ShowsAugmentGuide()
        {
            var orders = new MemoryOrderProgressStore();
            orders.Save("V01", new List<int> { 1 }, new List<int> { 2 });
            var store = new MemoryTutorialProgressStore { Step = (int)TutorialStep.RestoreFx };
            var s = NewScreen("V01", store, orders);
            Assert.AreEqual(TutorialStep.AugmentIntro, s.Step);
            Assert.IsTrue(s.Augment.IsOpen);
            StringAssert.Contains("하나를 골라 보세요", s.Augment.ShownGuide);
        }

        // ───────── 마을 2 입장 안내 ─────────

        [Test]
        public void Village2_FirstAugmentScreen_ShowsHintLine()
        {
            // 12-06: 입장 증강 삭제 → 재봉소(증강 건물) 수리로 열린 첫 증강 화면에 안내 1줄
            var prev = AugmentTriggerService.SpecialRepairCounter;
            AugmentTriggerService.SpecialRepairCounter = v => v == "V02" ? 1 : 0;
            Screen s;
            try { s = NewScreen("V02", new MemoryTutorialProgressStore { Step = (int)TutorialStep.Done }); }
            finally { AugmentTriggerService.SpecialRepairCounter = prev; }
            Assert.IsFalse(s.Flow.IsActive, "마을 2 는 튜토리얼 마을이 아니다");
            Assert.IsTrue(s.Augment.IsOpen, "증강 건물 수리 뒤 증강 화면");
            Assert.IsFalse(s.Augment.CurrentRequest.IsEntry);
            Assert.AreEqual("행운 카드는 3칸까지 장착해요. 칸이 차면 바꿔 끼울 수 있어요.", s.Augment.ShownGuide);
            Assert.AreEqual(1, s.Augment.ShownGuide.Split('\n').Length, "1줄");
            Assert.IsFalse(s.Guide.IsOverlayVisible);
        }

        [Test]
        public void Village2_SecondAugment_HasNoEntryHint()
        {
            var s = NewScreen("V02", new MemoryTutorialProgressStore { Step = (int)TutorialStep.Done });
            var req = new AugmentRequest("V02", 1, new AugmentThreshold { Kind = AugmentTriggerKind.SpecialRepair, Value = 2 }, 2);
            Assert.IsNull(s.Guide.GuideFor(req), "두 번째 증강에는 안내가 없다");
        }

        // ───────── 저장 ─────────

        [Test]
        public void SaveFile_KeepsTutorialStep()
        {
            var storage = new MemorySaveStorage();
            var save = new GameSaveService(storage);
            Assert.AreEqual(0, save.TutorialStore.LoadStep());
            save.TutorialStore.SaveStep((int)TutorialStep.Deliver);
            Assert.IsTrue(save.IsDirty);
            Assert.IsTrue(save.Flush());

            var reopened = new GameSaveService(storage);
            Assert.AreEqual((int)TutorialStep.Deliver, reopened.TutorialStore.LoadStep(), "다시 켜도 진행 단계가 남는다");

            var flow = new TutorialFlow(null, reopened.TutorialStore);
            Assert.AreEqual(TutorialStep.Deliver, flow.Step);
        }

        [Test]
        public void TutorialScript_Defaults_MatchLevelSpec()
        {
            var script = ScriptableObject.CreateInstance<TutorialScript>();
            _cleanup.Add(script);
            Assert.AreEqual("V01", script.villageId);
            Assert.AreEqual(1, script.orderNo);
            Assert.AreEqual(WheatBasket, script.generatorId);
            Assert.AreEqual("밀가루를 만들어 주세요", script.orderIntroText);
            Assert.AreEqual("행운 카드 하나를 골라 보세요! 고른 카드는 계속 가지고 다녀요.", script.augmentIntroText);
            Assert.AreEqual("행운 카드는 3칸까지 장착해요. 칸이 차면 바꿔 끼울 수 있어요.", script.GetEntryHint("V02"));
            Assert.IsNull(script.GetEntryHint("V01"));
            Assert.IsNotNull(_db.GetOrder("V01", script.orderNo), "튜토리얼 주문이 데이터에 있다");
            Assert.IsTrue(_db.Generators.Any(g => g.GenId == script.generatorId), "튜토리얼 생산기가 데이터에 있다");
        }
    }
}
