using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Orders;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-016 완료 기준: 증강 선택 화면 — 카드(이름·효과·영향받는 주문·갈래 색), 리롤 남은 횟수/비활성,
    /// 마을 2 입장 미리보기(생산기 2개·실타래 잠김·대표 주문 4·6), 마을 1 첫 증강 A2·A4 "공구 상자 해금 후 적용",
    /// 카드 선택 → 1초 획득 연출 → 닫힘 + 효과 적용. 실제 데이터 테이블을 읽는다.
    /// </summary>
    public class AugmentScreenTests
    {
        private GameConfig _config;
        private GameDatabase _db;
        private readonly List<Object> _cleanup = new List<Object>();

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(_config);
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));
            _db.Homes = HomeTable.FromCsv(_db, ReadTable("homes.csv")); // 12-04: 공구 상자·실타래 = 섬 홈 집 생산기
            HomeProgress.BoardSource = null;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private sealed class Run
        {
            public string Village;
            public BoardModel Board;
            public OrderService Orders;
            public AugmentService Augments;
            public AugmentTriggerService Triggers;
            public AugmentSelectionView View;
        }

        private Run Start(string village, int seed = 7)
        {
            var board = new BoardModel(_config.BoardSize);
            double now = 1_800_000_000d;
            var energy = new EnergyService(_config, () => now, new MemoryEnergyStateStore());
            var augments = new AugmentService(_db, village, new MemoryAugmentStateStore());
            var orders = new OrderService(_db, village, board, energy, new GoldWallet())
            {
                RewardModifiers = augments,
                RequirementModifiers = augments,
                ReturnModifiers = augments,
            };
            orders.StartVillage();
            var triggers = new AugmentTriggerService(_db, orders, augments);

            var go = new GameObject("AugmentScreenTest", typeof(RectTransform));
            _cleanup.Add(go);
            var view = go.AddComponent<AugmentSelectionView>();
            view.Bind(_db, orders, augments, triggers, new SeededRandom(seed));
            triggers.RequestOpened += view.HandleRequest;
            triggers.EnterVillage();
            return new Run { Village = village, Board = board, Orders = orders, Augments = augments, Triggers = triggers, View = view };
        }

        private void Deliver(Run run, int orderNo)
        {
            var order = _db.GetOrder(run.Village, orderNo);
            foreach (var r in order.Req)
                for (int i = 0; i < r.Count; i++)
                {
                    Assert.IsTrue(run.Board.TryFindNearestEmpty(Vector2Int.zero, out var cell));
                    Assert.IsTrue(run.Board.TryPlace(BoardPiece.CreateItem(r.Item), cell));
                }
            Assert.AreEqual(DeliverResult.Delivered, run.Orders.TryDeliver(orderNo));
        }

        private static Color ExpectedColor(AugmentBranch b)
        {
            switch (b)
            {
                case AugmentBranch.Speed: return new Color(0.36f, 0.6f, 0.95f);   // 파랑
                case AugmentBranch.Profit: return new Color(1f, 0.8f, 0.2f);       // 노랑
                default: return new Color(0.42f, 0.78f, 0.38f);                    // 초록
            }
        }

        // ───────── 카드 ─────────

        [Test]
        public void Cards_ShowNameDescOrders_AndBranchBorderColor()
        {
            var run = Start("V02");
            Assert.IsTrue(run.View.IsOpen, "입장 증강 화면이 열린다");
            Assert.AreEqual(3, run.View.CardViews.Count(c => c.Root.gameObject.activeSelf));

            for (int i = 0; i < run.View.Cards.Count; i++)
            {
                var info = run.View.Cards[i];
                var cv = run.View.CardViews[i];
                var row = _db.GetAugment(info.AugId);
                Assert.AreEqual(row.Name, cv.Name.text);
                Assert.AreEqual(row.Desc, cv.Desc.text, "효과 문구 = augments.csv desc (레벨 증강 표 '효과')");
                Assert.IsNotEmpty(cv.Orders.text, "영향받는 주문 표시");
                if (!row.AllOrdersValid)
                    foreach (int no in row.ValidOrders)
                        StringAssert.Contains(no.ToString(), ExpandRange(cv.Orders.text));
                Assert.AreEqual(row.Branch, cv.Branch);
                Assert.AreEqual(ExpectedColor(row.Branch), cv.Border.effectColor, $"{row.AugId} 테두리 색 = 갈래");
            }
        }

        [Test]
        public void BranchColors_MatchContentSpec()
        {
            var go = new GameObject("v", typeof(RectTransform));
            _cleanup.Add(go);
            var view = go.AddComponent<AugmentSelectionView>();
            foreach (AugmentBranch b in System.Enum.GetValues(typeof(AugmentBranch)))
                Assert.AreEqual(ExpectedColor(b), view.GetBranchColor(b));
            Assert.Greater(view.GetBranchColor(AugmentBranch.Efficiency).g, view.GetBranchColor(AugmentBranch.Efficiency).r);
            Assert.Greater(view.GetBranchColor(AugmentBranch.Speed).b, view.GetBranchColor(AugmentBranch.Speed).r);
            Assert.Greater(view.GetBranchColor(AugmentBranch.Profit).r, view.GetBranchColor(AugmentBranch.Profit).b);
        }

        /// <summary>"주문 4~6" → "주문 4 5 6" (번호 포함 확인용).</summary>
        private static string ExpandRange(string text)
        {
            var parts = text.Replace("주문 ", "").Split(',').Select(p => p.Trim());
            var nos = new List<string>();
            foreach (var p in parts)
            {
                var ab = p.Split('~');
                if (ab.Length == 2 && int.TryParse(ab[0], out int a) && int.TryParse(ab[1], out int b))
                    for (int n = a; n <= b; n++) nos.Add(n.ToString());
                else nos.Add(p);
            }
            return string.Join(" ", nos);
        }

        [Test]
        public void FormatOrders_Ranges()
        {
            Assert.AreEqual("모든 주문", AugmentScreenModel.FormatOrders(true, new List<int>()));
            Assert.AreEqual("주문 4", AugmentScreenModel.FormatOrders(false, new List<int> { 4 }));
            Assert.AreEqual("주문 4~6", AugmentScreenModel.FormatOrders(false, new List<int> { 6, 4, 5 }));
            Assert.AreEqual("주문 1, 3~4", AugmentScreenModel.FormatOrders(false, new List<int> { 1, 3, 4 }));
        }

        // ───────── 리롤 ─────────

        [Test]
        public void Reroll_ShowsLeftCount_DisabledAtZero()
        {
            var run = Start("V02");
            int left = run.Augments.RerollsLeft;
            Assert.AreEqual(_config.rerollPerVillage, left);
            Assert.Greater(left, 0);
            StringAssert.Contains(left.ToString(), run.View.RerollLabel.text);
            Assert.IsTrue(run.View.RerollButton.interactable);

            while (run.Augments.RerollsLeft > 0) Assert.IsTrue(run.View.Reroll());

            Assert.AreEqual(0, run.Augments.RerollsLeft);
            StringAssert.Contains("0", run.View.RerollLabel.text);
            Assert.IsFalse(run.View.RerollButton.interactable, "0 이면 비활성");
            Assert.IsFalse(run.View.Reroll());
            Assert.AreEqual(3, run.View.Cards.Count, "리롤 뒤에도 카드 3장");
        }

        // ───────── 입장 미리보기 ─────────

        [Test]
        public void Village2Entry_PreviewShowsTwoGenerators_YarnLocked_Orders4And6()
        {
            var run = Start("V02");
            Assert.IsTrue(run.View.CurrentRequest.IsEntry);
            Assert.IsTrue(run.View.IsPreviewVisible, "입장 증강 화면 상단 미리보기");

            var p = run.View.Preview;
            CollectionAssert.AreEqual(new[] { "fruit_basket", "yarn" }, p.Generators.Select(g => g.GenId).ToArray());
            Assert.IsFalse(p.Generators[0].Locked);
            Assert.IsTrue(p.Generators[1].Locked, "실타래 잠금");
            Assert.AreEqual(0, p.Generators[1].UnlockOrderNo, "12-04: 주문이 아니라 섬 홈 재봉소가 연다");
            Assert.AreEqual(2, run.View.PreviewGeneratorViews.Count);
            Assert.AreEqual("과일 바구니", run.View.PreviewGeneratorViews[0].name.text);
            Assert.AreEqual("실타래", run.View.PreviewGeneratorViews[1].name.text);
            Assert.IsFalse(run.View.PreviewGeneratorViews[0].lockText.gameObject.activeSelf);
            Assert.IsTrue(run.View.PreviewGeneratorViews[1].lockText.gameObject.activeSelf);
            StringAssert.Contains("잠김", run.View.PreviewGeneratorViews[1].lockText.text);
            StringAssert.Contains("섬 홈", run.View.PreviewGeneratorViews[1].lockText.text);

            CollectionAssert.AreEqual(new[] { 4, 6 }, p.Orders.Select(o => o.OrderNo).ToArray());
            Assert.AreEqual(2, run.View.PreviewOrderViews.Count);
            StringAssert.Contains("주문 4", run.View.PreviewOrderViews[0].text);
            StringAssert.Contains("주문 6", run.View.PreviewOrderViews[1].text);
        }

        [Test]
        public void Village1FirstAugment_NoPreview()
        {
            var run = Start("V01");
            Assert.IsFalse(run.View.IsOpen, "마을 1 은 입장 증강이 없다");
            Deliver(run, 1);
            Assert.IsTrue(run.View.IsOpen, "주문 1 직후 증강 화면");
            Assert.IsFalse(run.View.CurrentRequest.IsEntry);
            Assert.IsFalse(run.View.IsPreviewVisible);
            Assert.IsNull(run.View.Preview);
        }

        // ───────── 공구 상자 해금 후 적용 ─────────

        [Test]
        public void Village1FirstAugment_A2A4_ShowToolBoxLockNote_Model()
        {
            var run = Start("V01");
            Deliver(run, 1);
            foreach (var id in new[] { "A2", "A4" })
            {
                var card = AugmentScreenModel.BuildCard(_db, "V01", _db.GetAugment(id), run.Orders.Progress);
                Assert.AreEqual("공구 상자 해금 후 적용", card.LockNote, id);
            }
            foreach (var id in new[] { "A1", "A3", "A5", "A6", "A7", "A8" })
                Assert.IsFalse(AugmentScreenModel.BuildCard(_db, "V01", _db.GetAugment(id), run.Orders.Progress).HasLockNote, id);

            // 공구 상자 해금(섬 홈 목공소 수리, 12-04) 뒤에는 표시하지 않는다.
            HomeProgress.BoardSource = v => new HashSet<string> { "roof", "crates", "carp" };
            try { Assert.IsFalse(AugmentScreenModel.BuildCard(_db, "V01", _db.GetAugment("A2"), run.Orders.Progress).HasLockNote); }
            finally { HomeProgress.BoardSource = null; }
        }

        [Test]
        public void Village1FirstAugment_A2OrA4Card_ShowsLockNoteOnScreen()
        {
            for (int seed = 1; seed <= 300; seed++)
            {
                var run = Start("V01", seed);
                Deliver(run, 1);
                for (int i = 0; i < run.View.Cards.Count; i++)
                {
                    var id = run.View.Cards[i].AugId;
                    var cv = run.View.CardViews[i];
                    bool expect = id == "A2" || id == "A4";
                    Assert.AreEqual(expect, cv.LockNote.gameObject.activeSelf, $"seed {seed} {id}");
                    if (expect)
                    {
                        Assert.AreEqual("공구 상자 해금 후 적용", cv.LockNote.text);
                        return;
                    }
                }
            }
            Assert.Fail("A2·A4 가 후보에 나오는 시드를 찾지 못했다");
        }

        // ───────── 선택·획득 연출 ─────────

        [Test]
        public void ChooseCard_PlaysOneSecondAcquire_ThenClosesAndApplies()
        {
            Assert.AreEqual(1f, _config.augmentAcquireSec, "콘텐츠 §2-5 = 1초");
            var run = Start("V02");
            string id = run.View.Cards[0].AugId;
            string closed = null;
            run.View.Closed += a => closed = a;

            Assert.AreEqual(AugmentSelectResult.Selected, run.View.ChooseCard(0));
            Assert.IsTrue(run.Augments.IsSelected(id), "효과 적용");
            Assert.IsTrue(run.View.IsPlayingAcquire);
            Assert.IsTrue(run.View.IsOpen);
            Assert.IsTrue(run.View.AcquireFx.gameObject.activeSelf);
            Assert.IsFalse(run.View.CardViews[1].Button.interactable, "연출 중 다른 카드 막기");
            Assert.AreEqual(AugmentSelectResult.NoRequest, run.View.ChooseCard(1));

            run.View.Tick(0.5f);
            Assert.IsTrue(run.View.IsOpen, "0.5초에는 아직 열려 있다");
            Assert.IsNull(closed);

            run.View.Tick(0.5f);
            Assert.IsFalse(run.View.IsOpen, "1초 뒤 닫힌다");
            Assert.IsFalse(run.View.IsPlayingAcquire);
            Assert.AreEqual(id, closed);
            Assert.AreEqual(1, run.Augments.SelectedIds.Count);
            Assert.IsFalse(run.Triggers.HasPendingRequest);
        }
    }
}
