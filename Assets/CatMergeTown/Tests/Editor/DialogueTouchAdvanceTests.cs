using System.Collections.Generic;
using System.IO;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Dialogue;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Orders;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-098 완료 기준: 대화 다이얼로그를 시간 대신 터치로 넘긴다.
    /// - 대사가 표시된 뒤 시간을 아무리 흘려도 다음 줄로 넘어가지 않는다.
    /// - 글자 출력 중 터치 1회 → 전체 표시, 한 번 더 터치 → 다음 줄. 다 보이면 ▼ 표시.
    /// (마지막 줄 터치 → 닫힘 → 튜토리얼 다음 단계는 TutorialTests.T098_* 에서 확인)
    /// </summary>
    public class DialogueTouchAdvanceTests
    {
        private GameConfig _config;
        private GameDatabase _game;
        private DialogueDatabase _dialogue;
        private readonly List<Object> _cleanup = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(_config);
            _game = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            _dialogue = DialogueDatabase.FromCsv(ReadTable("npcs.csv"), ReadTable("order_dialogues.csv"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup)
                if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        // ───────── 순수 규칙 ─────────

        [Test]
        public void Typewriter_TimeOnlyRevealsChars_NeverAdvances()
        {
            var t = new DialogueTypewriter(10f);
            t.Begin("가나다라마바사아자차"); // 10글자
            Assert.IsTrue(t.IsTyping);
            Assert.AreEqual(0, t.VisibleChars);

            t.Tick(0.5f);
            Assert.AreEqual(5, t.VisibleChars, "초당 10글자");
            Assert.IsTrue(t.IsTyping);

            for (int i = 0; i < 1000; i++) t.Tick(100f);
            Assert.IsTrue(t.IsComplete);
            Assert.AreEqual("가나다라마바사아자차", t.Text, "시간이 흘러도 같은 줄");
            Assert.AreEqual(DialogueTypewriter.AllVisible, t.MaxVisibleCharacters);
            Assert.AreEqual(DialogueTapResult.Advance, t.Tap(), "넘김은 터치로만");
        }

        [Test]
        public void Typewriter_TapWhileTyping_RevealsAll_ThenTapAdvances()
        {
            var t = new DialogueTypewriter(30f);
            t.Begin("밀가루가 하나도 없어.");
            t.Tick(0.1f);
            Assert.IsTrue(t.IsTyping);
            Assert.AreEqual(DialogueTapResult.RevealedAll, t.Tap());
            Assert.IsTrue(t.IsComplete);
            Assert.AreEqual(t.TotalChars, t.VisibleChars);
            Assert.AreEqual(DialogueTapResult.Advance, t.Tap());

            t.Clear();
            Assert.AreEqual(DialogueTapResult.None, t.Tap(), "줄이 없으면 무시");
        }

        [Test]
        public void Typewriter_ZeroSpeed_ShowsAllAtOnce()
        {
            var t = new DialogueTypewriter(0f);
            t.Begin("바로 전부");
            Assert.IsTrue(t.IsComplete);
            Assert.AreEqual(DialogueTapResult.Advance, t.Tap());
        }

        // ───────── 주민 대사 창 ─────────

        [Test]
        public void View_AfterLineShown_TimeNeverAdvancesToNextLine()
        {
            var view = NewView();
            var (orders, board) = NewOrders("V01");
            view.Bind(orders);
            view.Director.ShowRequestAfterDeliver = true; // 여러 줄 넘기기 확인용 (게임은 납품 뒤 대사 꺼짐, 12-06)
            orders.StartVillage();
            Put(board, new ItemRef("A", 2));
            Assert.AreEqual(DeliverResult.Delivered, orders.TryDeliver(1)); // 다음 요청 대사가 대기열에 쌓인다 (12-06 감사 대사 없음)
            Assert.IsTrue(view.Director.HasPending);

            var first = view.CurrentLine;
            int pending = view.Director.Pending.Count;
            for (int i = 0; i < 1000; i++) view.Tick(60f); // 1000분
            Assert.IsTrue(view.IsShowing);
            Assert.AreEqual(first.Text, view.CurrentLine.Text, "시간이 흘러도 같은 줄");
            Assert.AreEqual(pending, view.Director.Pending.Count, "대기열을 꺼내지 않았다");
            Assert.IsTrue(view.IsLineComplete, "글자는 다 보인다");
            Assert.IsTrue(view.IsAdvanceMarkVisible, "다 보이면 ▼ 표시");
        }

        [Test]
        public void View_TapWhileTyping_ShowsAll_SecondTapShowsNextLine()
        {
            var view = NewView();
            var (orders, board) = NewOrders("V01");
            view.Bind(orders);
            view.Director.ShowRequestAfterDeliver = true; // 여러 줄 넘기기 확인용 (게임은 납품 뒤 대사 꺼짐, 12-06)
            orders.StartVillage();
            Put(board, new ItemRef("A", 2));
            Assert.AreEqual(DeliverResult.Delivered, orders.TryDeliver(1));

            // 1줄째 (주문 1 요청): 출력 중
            var first = view.CurrentLine;
            view.Tick(0.05f);
            Assert.IsTrue(view.IsTyping);
            Assert.Less(view.VisibleChars, first.Text.Length, "아직 일부만 보인다");
            Assert.IsFalse(view.IsAdvanceMarkVisible, "출력 중에는 ▼ 없음");

            // 터치 1회 → 전체 표시 (같은 줄)
            Assert.AreEqual(DialogueTapResult.RevealedAll, view.Tap());
            Assert.AreEqual(first.Text, view.CurrentLine.Text);
            Assert.AreEqual(first.Text.Length, view.VisibleChars);
            Assert.IsTrue(view.IsAdvanceMarkVisible);

            // 한 번 더 → 다음 줄 (새로 열린 주문 요청, 12-06 감사 대사 없음), 새 줄은 다시 한 글자씩
            Assert.AreEqual(DialogueTapResult.Advance, view.Tap());
            Assert.IsTrue(view.IsShowing);
            Assert.AreEqual(DialogueLineKind.Request, view.CurrentLine.Kind);
            Assert.AreNotEqual(1, view.CurrentLine.OrderNo);
            Assert.IsTrue(view.IsTyping);
            Assert.AreEqual(0, view.VisibleChars);
            Assert.IsFalse(view.IsAdvanceMarkVisible);
        }

        [Test]
        public void View_LastLine_TapCloses()
        {
            var view = NewView();
            var (orders, _) = NewOrders("V01");
            view.Bind(orders);
            orders.StartVillage();
            Assert.IsFalse(view.Director.HasPending, "주문 1 요청 1줄뿐");

            Assert.AreEqual(DialogueTapResult.RevealedAll, view.Tap());
            Assert.IsTrue(view.IsShowing, "전체 표시 터치로는 닫히지 않는다");
            Assert.AreEqual(DialogueTapResult.Advance, view.Tap());
            Assert.IsFalse(view.IsShowing, "마지막 줄 터치 → 닫힘");
            Assert.IsFalse(view.IsAdvanceMarkVisible);
            Assert.AreEqual(DialogueTapResult.None, view.Tap(), "닫힌 뒤 터치는 무시");
        }

        [Test]
        public void View_UsesCharsPerSecondFromDataSource()
        {
            var source = ScriptableObject.CreateInstance<DialogueDataSource>();
            _cleanup.Add(source);
            Assert.AreEqual(DialogueDataSource.DefaultCharsPerSecond, source.charsPerSecond);
            source.charsPerSecond = 10f;
            var view = NewView(source);
            var (orders, _) = NewOrders("V01");
            view.Bind(orders);
            orders.StartVillage();
            view.Tick(0.35f);
            Assert.AreEqual(3, view.VisibleChars, "초당 10글자 × 0.35초 → 3글자");
        }

        // ───────── 도우미 ─────────

        private (OrderService, BoardModel) NewOrders(string villageId)
        {
            var board = new BoardModel(_config.BoardSize);
            var energy = new EnergyService(_config, () => 1_800_000_000d, new MemoryEnergyStateStore());
            return (new OrderService(_game, villageId, board, energy, new GoldWallet()), board);
        }

        private static void Put(BoardModel board, ItemRef item)
        {
            Assert.IsTrue(board.TryFindNearestEmpty(Vector2Int.zero, out var cell), "보드에 빈칸이 없다");
            Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(item), cell));
        }

        private NpcDialogueView NewView(DialogueDataSource source = null)
        {
            var canvasGo = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            _cleanup.Add(canvasGo);
            var go = new GameObject("NpcDialogue", typeof(RectTransform));
            go.transform.SetParent(canvasGo.transform, false);
            var view = go.AddComponent<NpcDialogueView>();
            view.DataSource = source;
            view.SetDatabase(_dialogue);
            return view;
        }
    }
}
