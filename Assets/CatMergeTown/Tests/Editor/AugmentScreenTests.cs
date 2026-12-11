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
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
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
            // 12-06: 입장 증강 삭제 → 마을 2 증강 화면은 증강 건물(재봉소) 1개를 고친 상태로 연다
            var prevCounter = AugmentTriggerService.SpecialRepairCounter;
            AugmentTriggerService.SpecialRepairCounter = v => village == "V02" ? 1 : 0;
            triggers.EnterVillage();
            AugmentTriggerService.SpecialRepairCounter = prevCounter;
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
                Assert.AreEqual(!row.AllOrdersValid, cv.Orders.gameObject.activeSelf, "12-06: 모든 주문이면 주문 줄을 숨긴다");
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
        public void Reroll_ShowsLeftCount_ThenDiamondCost_DisabledWithoutDiamonds()
        {
            var store = new CatMergeTown.Economy.MemoryDiamondStore();
            CatMergeTown.Economy.Diamonds.Store = store;
            try
            {
                store.Save(0);
                var run = Start("V02");
                int left = run.Augments.RerollsLeft;
                Assert.AreEqual(_config.rerollPerVillage, left);
                Assert.Greater(left, 0);
                StringAssert.Contains(left.ToString(), run.View.RerollLabel.text);
                Assert.IsTrue(run.View.RerollButton.interactable);

                while (run.Augments.RerollsLeft > 0) Assert.IsTrue(run.View.Reroll());

                // 12-08: 무료 리롤을 다 쓰면 다이아 리롤. 다이아가 없으면 비활성.
                Assert.AreEqual(0, run.Augments.RerollsLeft);
                int cost = run.View.RerollDiamondCost;
                StringAssert.Contains(CatMergeTown.Hud.CurrencyIcons.DiamondAmount(cost), run.View.RerollLabel.text, "다이아 아이콘+숫자 (12-11 A33)");
                Assert.IsFalse(run.View.RerollButton.interactable, "다이아가 없으면 비활성");
                Assert.IsFalse(run.View.Reroll());
                Assert.AreEqual(3, run.View.Cards.Count, "리롤 뒤에도 카드 3장");

                store.Save(cost + 1);
                Assert.IsTrue(run.View.Reroll(), "다이아가 있으면 리롤");
                Assert.AreEqual(1, CatMergeTown.Economy.Diamonds.Amount, "리롤 1번 = 다이아 cost");
                Assert.AreEqual(0, run.Augments.RerollsLeft, "무료 횟수는 그대로 0");
                Assert.IsFalse(run.View.RerollButton.interactable, "남은 다이아 1 < cost");
                Assert.AreEqual(3, run.View.Cards.Count);
            }
            finally { CatMergeTown.Economy.Diamonds.Store = null; }
        }

        // ───────── 입장 미리보기 ─────────

        // 12-06: 마을 2 입장 증강 미리보기 삭제 (입장 증강 없음 — 보드는 게임 전체 1개)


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
            foreach (var id in new[] { "A2", "A3", "A4", "A7" }) // 12-06: 판자·공구 상자 증강은 공구 상자가 있어야
            {
                var card = AugmentScreenModel.BuildCard(_db, "V01", _db.GetAugment(id), run.Orders.Progress);
                Assert.AreEqual("공구 상자 해금 후 적용", card.LockNote, id);
            }
            foreach (var id in new[] { "A1", "A5", "A6", "A8" })
                Assert.IsFalse(AugmentScreenModel.BuildCard(_db, "V01", _db.GetAugment(id), run.Orders.Progress).HasLockNote, id);

            // 공구 상자 해금(섬 홈 목공소 수리, 12-04) 뒤에는 표시하지 않는다.
            HomeProgress.BoardSource = v => new HashSet<string> { "roof", "crates", "carp" };
            try { Assert.IsFalse(AugmentScreenModel.BuildCard(_db, "V01", _db.GetAugment("A2"), run.Orders.Progress).HasLockNote); }
            finally { HomeProgress.BoardSource = null; }
        }

        [Test]
        public void Village1FirstAugment_A2OrA4Card_LockNoteHiddenOnScreen()
        {
            for (int seed = 1; seed <= 300; seed++)
            {
                var run = Start("V01", seed);
                Deliver(run, 1);
                for (int i = 0; i < run.View.Cards.Count; i++)
                {
                    var id = run.View.Cards[i].AugId;
                    var cv = run.View.CardViews[i];
                    bool expect = id == "A2" || id == "A3" || id == "A4" || id == "A7";
                    // 12-08 피드백: "공구 상자 해금 후 적용" 문구는 헷갈려서 화면에서 뺐다 (글자는 모델에 남아 있다)
                    Assert.IsFalse(cv.LockNote.gameObject.activeSelf, $"seed {seed} {id}");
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
        public void ChooseCard_PlaysAcquire_ThenClosesAndApplies()
        {
            Assert.AreEqual(2.5f, _config.augmentAcquireSec, "12-08 피드백: 획득 팝업 2.5초");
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
            Assert.IsFalse(run.View.TapAcquire(), "0.6초 전 탭은 무시 (고르던 손가락에 바로 닫히지 않게)");
            Assert.IsTrue(run.View.IsOpen, "0.5초에는 아직 열려 있다");
            Assert.IsNull(closed);

            run.View.Tick(1.5f);
            Assert.IsTrue(run.View.IsOpen, "2초에도 아직 열려 있다 (읽을 시간)");
            run.View.Tick(0.5f);
            Assert.IsFalse(run.View.IsOpen, "2.5초 뒤 닫힌다");
            Assert.IsFalse(run.View.IsPlayingAcquire);
            Assert.AreEqual(id, closed);
            Assert.AreEqual(1, run.Augments.SelectedIds.Count);
            Assert.IsFalse(run.Triggers.HasPendingRequest);
        }

        [Test]
        public void AcquirePopup_TapAfterGuard_ClosesEarly()
        {
            var run = Start("V02");
            string closed = null;
            run.View.Closed += a => closed = a;
            run.View.ChooseCard(0);
            run.View.Tick(0.7f);
            Assert.IsTrue(run.View.TapAcquire(), "0.6초 뒤 탭 → 바로 닫기");
            Assert.IsFalse(run.View.IsOpen);
            Assert.IsNotNull(closed);
        }
    }
}
