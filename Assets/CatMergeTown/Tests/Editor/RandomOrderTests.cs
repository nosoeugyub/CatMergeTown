using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Common;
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
    /// 12-06 4단계: 마을마다 주민 8명, 이야기 주문 4개 고정 + 나머지는 주민 풀 랜덤 주문
    /// (주민별 좋아하는 체인·대사, 같은 주민 연속 금지, 앞 마을 주민이 가끔 손님으로).
    /// </summary>
    public class RandomOrderTests
    {
        private GameConfig _config;
        private GameDatabase _db;
        private readonly Dictionary<string, HashSet<string>> _done = new Dictionary<string, HashSet<string>>();

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            _db.NpcOrders = NpcOrderTable.FromCsv(_db, ReadTable("npc_pool.csv"), ReadTable("npc_lines.csv"));
            _db.Homes = HomeTable.FromCsv(_db, ReadTable("homes.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));
            CollectionAssert.IsEmpty(_db.NpcOrders.Issues, string.Join("\n", _db.NpcOrders.Issues));
            CollectionAssert.IsEmpty(_db.Homes.Issues, string.Join("\n", _db.Homes.Issues));
            _done.Clear();
            HomeProgress.BoardSource = v => Done(v);
        }

        [TearDown]
        public void TearDown()
        {
            HomeProgress.BoardSource = null;
            Object.DestroyImmediate(_config);
        }

        private HashSet<string> Done(string v)
        {
            if (!_done.TryGetValue(v, out var s)) _done[v] = s = new HashSet<string>();
            return s;
        }

        private void RepairAll(string village)
        {
            foreach (var r in _db.Homes.GetVillage(village)) Done(village).Add(r.TaskId);
        }

        private RandomOrderMaker Maker(string village, int seed) => new RandomOrderMaker(_db, village)
        {
            Random = new SeededRandom(seed),
            IsNpcHere = npc => _db.Homes.IsResidentActive(village, npc, Done(village)),
            AvailableChains = () => HomeProgress.AvailableChains(_db, village, Done(village)),
        };

        private OrderService NewOrders(string village, int seed) => NewOrders(village, seed, out _);

        private OrderService NewOrders(string village, int seed, out BoardModel board)
        {
            board = BoardSetup.CreateStartBoard(_db);
            var energy = new EnergyService(_config, () => 0d, new MemoryEnergyStateStore());
            var orders = new OrderService(_db, village, board, energy, new GoldWallet());
            orders.Progress.Eligible = o => HomeProgress.IsOrderEligible(_db, village, o, Done(village));
            orders.Progress.RandomOrders = Maker(village, seed);
            return orders;
        }

        /// <summary>요구 아이템을 보드에 만들어 놓고 납품한다.</summary>
        private static void Deliver(OrderService orders, BoardModel board, OrderRow order)
        {
            foreach (var r in orders.GetRequirements(order))
                for (int i = 0; i < r.Count; i++)
                {
                    Assert.IsTrue(board.TryFindNearestEmpty(new Vector2Int(3, 3), out var cell), "보드 빈칸");
                    Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(r.Item), cell));
                }
            Assert.AreEqual(DeliverResult.Delivered, orders.TryDeliver(order.OrderNo), order.ToString());
        }

        // ───────── 데이터 ─────────

        [Test]
        public void Data_StoryOrders_FourPerVillage()
        {
            foreach (var v in new[] { "V01", "V02" })
                Assert.AreEqual(4, _db.GetOrders(v).Count, $"{v} 이야기 주문 4개 (12-06)");
        }

        [Test]
        public void Data_EightResidentsPerVillage_GuestsFromVillage1()
        {
            foreach (var v in new[] { "V01", "V02" })
            {
                int n = _db.NpcOrders.Residents(v).Count;
                Assert.That(n, Is.InRange(6, 8), $"{v} 주민 {n}명");
            }
            CollectionAssert.IsNotEmpty(_db.NpcOrders.Guests("V02"), "마을 1 주민이 마을 2 에 손님으로 온다");
            CollectionAssert.IsEmpty(_db.NpcOrders.Guests("V01"));
            foreach (var p in _db.NpcOrders.Pool)
                Assert.GreaterOrEqual(_db.NpcOrders.LinesOf(p.NpcId).Count, 2, $"{p.NpcId} 대사 2개 이상");
        }

        [Test]
        public void Data_NewResidents_HaveNamesInNpcsTable()
        {
            var dialogue = DialogueDatabase.FromCsv(ReadTable("npcs.csv"), ReadTable("order_dialogues.csv"));
            CollectionAssert.IsEmpty(dialogue.Issues);
            CollectionAssert.IsEmpty(dialogue.ValidateAgainst(_db), string.Join("\n", dialogue.ValidateAgainst(_db)));
        }

        [Test]
        public void Josa_PicksByBatchim()
        {
            Assert.AreEqual("밀가루가 필요해", KoreanJosa.Fill("{item:이} 필요해", "밀가루"));
            Assert.AreEqual("식빵이 필요해", KoreanJosa.Fill("{item:이} 필요해", "식빵"));
            Assert.AreEqual("사과 잼을 줘", KoreanJosa.Fill("{item:을} 줘", "사과 잼"));
            Assert.AreEqual("쿠션을 줘", KoreanJosa.Fill("{item:을} 줘", "쿠션"));
            Assert.AreEqual("의자를 줘", KoreanJosa.Fill("{item:을} 줘", "의자"));
            Assert.AreEqual("판자 좀", KoreanJosa.Fill("{item} 좀", "판자"));
            Assert.IsFalse(KoreanJosa.IsValidTemplate("{thing}"));
            Assert.IsTrue(KoreanJosa.IsValidTemplate("{item:으로} 가"));
        }

        // ───────── 만들기 규칙 ─────────

        [Test]
        public void Make_UsesActiveResident_LikedProducibleChain_AndLines()
        {
            // 처음: 마을 1 주민 중 집이 없는 N01·N02 만, 만들 수 있는 체인은 A(밀)뿐
            var maker = Maker("V01", 1);
            for (int i = 0; i < 30; i++)
            {
                var o = maker.Make(100 + i, i, null, new HashSet<string>());
                Assert.IsNotNull(o);
                Assert.IsTrue(o.IsRandom);
                CollectionAssert.Contains(new[] { "N01", "N02" }, o.NpcId, "집을 고치기 전 주민은 안 나온다");
                Assert.IsTrue(o.Req.All(r => r.Item.ChainId == "A"), "공구 상자가 없으면 판자 주문 없음");
                Assert.IsTrue(o.Req.All(r => r.Item.Tier >= 2 && r.Item.Tier <= 4), "random_tiers 2-4");
                Assert.IsNotEmpty(o.RequestText);
                Assert.IsNotEmpty(o.ThanksText);
                StringAssert.DoesNotContain("{", o.RequestText);
                Assert.Greater(o.Gold, 0);
                Assert.GreaterOrEqual(o.Energy, 0); // 12-11 D1: 랜덤 주문 에너지 0 + 탭 25% → 작은 주문은 0
            }
        }

        [Test]
        public void Make_GoldFollowsVillageGoldPct_EnergyStays()
        {
            var v = _db.GetVillage("V01");
            int old = v.GoldPct;
            Assert.AreEqual(100, old, "첫 마을은 100%");
            try
            {
                var a = Maker("V01", 3); var b = Maker("V01", 3);
                for (int i = 0; i < 20; i++)
                {
                    v.GoldPct = 100; var x = a.Make(100 + i, i, null, new HashSet<string>());
                    v.GoldPct = 330; var y = b.Make(100 + i, i, null, new HashSet<string>());
                    CollectionAssert.AreEqual(x.Req.Select(r => r.ToString()), y.Req.Select(r => r.ToString()), "같은 시드면 같은 주문");
                    Assert.AreEqual((int)System.Math.Round(x.Gold * 3.3, System.MidpointRounding.AwayFromZero), y.Gold);
                    Assert.AreEqual(x.Energy, y.Energy, "에너지는 그대로");
                }
            }
            finally { v.GoldPct = old; }
        }

        [Test]
        public void Make_NeverSameNpcTwiceInARow_NorNpcAlreadyOnScreen()
        {
            RepairAll("V01");
            var maker = Maker("V01", 7);
            string last = null;
            var seen = new HashSet<string>();
            for (int i = 0; i < 200; i++)
            {
                var busy = new HashSet<string> { "N03" };
                var o = maker.Make(100 + i, i, last, busy);
                Assert.AreNotEqual(last, o.NpcId, "같은 주민 연속 금지");
                Assert.AreNotEqual("N03", o.NpcId, "이미 주문이 열린 주민은 빼고");
                last = o.NpcId;
                seen.Add(o.NpcId);
            }
            Assert.GreaterOrEqual(seen.Count, 6, $"여러 주민이 돌아가며 나온다: {string.Join(",", seen)}");
        }

        [Test]
        public void Make_PrefersLikedChains()
        {
            RepairAll("V01");
            var maker = Maker("V01", 3);
            int liked = 0, total = 0;
            for (int i = 0; i < 300; i++)
            {
                var o = maker.Make(100 + i, 0, null, null);
                var p = _db.NpcOrders.Get(o.NpcId);
                total++;
                if (p.Likes.Contains(o.Req[0].Item.ChainId)) liked++;
            }
            Assert.AreEqual(total, liked, "만들 수 있으면 좋아하는 체인 (첫 줄)");
        }

        [Test]
        public void Make_Village2_GuestsFromVillage1_Sometimes()
        {
            RepairAll("V01");
            RepairAll("V02");
            var maker = Maker("V02", 11);
            var guestIds = new HashSet<string>(_db.NpcOrders.Guests("V02").Select(p => p.NpcId));
            int guests = 0;
            for (int i = 0; i < 400; i++)
                if (guestIds.Contains(maker.Make(100 + i, i, null, null).NpcId)) guests++;
            Assert.That(guests, Is.InRange(40, 180), $"손님 {guests}/400 (약 25%)");
        }

        [Test]
        public void Make_GuestsOnlyWhenTheirChainIsOnBoard()
        {
            // 12-08: 마을 1 손님(빵·목재)은 보드에 밀 바구니·공구 상자가 없으면(하우징으로 이사) 오지 않는다
            RepairAll("V01");
            RepairAll("V02");
            var maker = Maker("V02", 11);
            maker.AvailableChains = () => new[] { "C", "D" };
            var guestIds = new HashSet<string>(_db.NpcOrders.Guests("V02").Select(p => p.NpcId));
            Assert.IsTrue(_db.NpcOrders.Guests("V02").All(p => !p.Likes.Contains("C") && !p.Likes.Contains("D")), "전제: 마을 1 손님은 A·B 만 좋아한다");
            for (int i = 0; i < 200; i++)
                Assert.IsFalse(guestIds.Contains(maker.Make(100 + i, i, null, null).NpcId), "체인이 없는 손님이 왔다");
        }

        [Test]
        public void V01_HighOrders_RespectBudgetAvailabilityAndOpenQueue()
        {
            RepairAll("V01");
            var maker = Maker("V01", 37);
            maker.AvailableChains = () => new[] { "A", "B" };
            var seen = new HashSet<string>();
            var high = new List<OrderRow>();
            for (int i = 0; i < 240; ++i)
            {
                var order = maker.Make(i + 100, i, null, null);
                var first = order.Req[0].Item;
                if (i < 4) Assert.Less(first.Tier, 4);
                if (first.Tier < 4) continue;
                seen.Add(first.ChainId + first.Tier);
                if (high.Count < 2) high.Add(order);
                int cost = RandomOrderMaker.TapsFor(order.Req);
                Assert.LessOrEqual(cost, first.Tier == 5 ? 16 : 10);
                if (first.Tier == 5) Assert.AreEqual(1, order.Req.Count);
                RandomOrderMaker.Reward(_db.Config, order.Req, out _, out int baseEnergy);
                Assert.AreEqual(baseEnergy + 1, order.Energy);
            }
            CollectionAssert.AreEquivalent(new[] { "A4", "A5", "B4", "B5" }, seen);
            for (int i = 0; i < 30; i++)
                Assert.Less(maker.Make(500+i, 13+i, null, null, high).Req[0].Item.Tier, 4);
        }

        [Test]
        public void V01_CompareSixtyOrdersAcrossTwentySeeds()
        {
            RepairAll("V01");
            var v = _db.GetVillage("V01");
            int original = v.RandomTierMax;
            try
            {
                foreach (int cap in new[] { 3, original })
                {
                    v.RandomTierMax = cap;
                    int taps = 0, refund = 0, gold = 0, pairs = 0;
                    var counts = new Dictionary<string,int>();
                    var variants = new HashSet<string>();
                    for (int seed = 1; seed <= 20; seed++)
                    {
                        var maker = Maker("V01", seed);
                        var queue = new List<OrderRow>();
                        string last = null;
                        for (int i = 0; i < 60; i++)
                        {
                            if (queue.Count == 6) queue.RemoveAt(0);
                            var o = maker.Make(100+i,i,last,queue.Select(x=>x.NpcId).ToList(),queue);
                            Assert.IsNotNull(o);
                            queue.Add(o);
                            last = o.NpcId;
                            Assert.LessOrEqual(queue.Count(x => x.Req[0].Item.Tier >= 4),2);
                            Assert.LessOrEqual(queue.Count(x => x.Req[0].Item.Tier == 5),1);
                            taps += RandomOrderMaker.TapsFor(o.Req);
                            refund += o.Energy;
                            gold += o.Gold;
                            if (o.Req.Count > 1) pairs++;
                            variants.Add(string.Join(";",o.Req.Select(x => x.Item.ChainId + x.Item.Tier + "x" + x.Count).OrderBy(x=>x)));
                            string key = o.Req[0].Item.ChainId + o.Req[0].Item.Tier;
                            counts.TryGetValue(key,out int n);
                            counts[key] = n + 1;
                        }
                    }
                    TestContext.WriteLine($"cap={cap} orders=1200 taps={taps} refund={refund} gold={gold} pairs={pairs} variants={variants.Count} " +
                        string.Join(" ",counts.OrderBy(k=>k.Key).Select(k=>k.Key+"="+k.Value)));
                    if (cap == 5)
                        foreach (string key in new[] { "A4","A5","B4","B5" })
                            Assert.IsTrue(counts.ContainsKey(key),key);
                }
            }
            finally { v.RandomTierMax = original; }
        }

        [Test]
        public void Make_TiersRiseWithRandomCount()
        {
            RepairAll("V01");
            var maker = Maker("V01", 5);
            var early = Enumerable.Range(0, 100).Select(i => maker.Make(100 + i, 0, null, null).Req[0].Item.Tier).ToList();
            var late = Enumerable.Range(0, 100).Select(i => maker.Make(300 + i, 10, null, null).Req[0].Item.Tier).ToList();
            Assert.IsTrue(early.All(t => t == 2), "첫 랜덤 주문은 가장 낮은 단계");
            Assert.Greater(late.Average(), early.Average(), "많이 할수록 높은 단계도 섞인다");
            Assert.IsTrue(late.All(t => t <= 4));
        }

        // ───────── 주문 진행 ─────────

        [Test]
        public void Progress_AfterStoryOrders_FillsWithRandom_NotReopen()
        {
            RepairAll("V01");
            var orders = NewOrders("V01", 2, out var board);
            orders.StartVillage();
            // 이야기 주문 1~4 를 먼저 다 낸다
            for (int no = 1; no <= 4; no++)
            {
                var o = orders.Progress.GetOrder(no);
                if (orders.Progress.GetStatus(no) != OrderStatus.Open) orders.Progress.Refill();
                Assert.AreEqual(OrderStatus.Open, orders.Progress.GetStatus(no), $"이야기 주문 {no} 이 열린다 (순서대로)");
                Deliver(orders, board, o);
            }
            Assert.IsTrue(orders.Progress.AllCompleted);
            Assert.AreEqual(3, orders.Progress.OpenCount, "빈자리는 랜덤 주문");
            Assert.IsTrue(orders.OpenOrders.All(o => o.IsRandom && o.OrderNo > 4));
            Assert.AreEqual(3, orders.OpenOrders.Select(o => o.NpcId).Distinct().Count(), "화면에 같은 주민 둘 없음");

            // 랜덤 주문을 계속 내도 이야기 주문은 다시 열리지 않는다
            for (int k = 0; k < 10; k++)
            {
                var o = orders.OpenOrders.First();
                Deliver(orders, board, o);
                Assert.IsNull(orders.Progress.GetOrder(o.OrderNo), "랜덤 주문은 납품하면 사라진다");
                Assert.IsTrue(orders.OpenOrders.All(x => x.IsRandom));
            }
            Assert.AreEqual(10, orders.Progress.RandomDelivered);
            Assert.AreEqual(14, orders.Progress.DeliveredCount);
        }

        [Test]
        public void Progress_RandomOrders_SaveAndRestore()
        {
            RepairAll("V01");
            var orders = NewOrders("V01", 4, out var board);
            orders.StartVillage();
            for (int no = 1; no <= 4; no++)
            {
                orders.Progress.Refill();
                Deliver(orders, board, orders.Progress.GetOrder(no));
            }
            var open = orders.OpenOrders.Select(o => (o.OrderNo, o.NpcId, string.Join(";", o.Req), o.Gold, o.RequestText)).ToList();
            var store = new MemoryOrderProgressStore();
            store.Save("V01", orders.Progress.CompletedOrderNos, orders.Progress.OpenOrderNos);
            store.SaveRandom("V01", orders.Progress.ExportRandom());

            var again = NewOrders("V01", 99);
            Assert.IsTrue(store.TryLoad("V01", out var c, out var op));
            Assert.IsTrue(store.TryLoadRandom("V01", out var rs));
            again.Progress.RestoreRandom(rs);
            again.Progress.Restore(c, op);
            var restored = again.OpenOrders.Select(o => (o.OrderNo, o.NpcId, string.Join(";", o.Req), o.Gold, o.RequestText)).ToList();
            CollectionAssert.AreEqual(open, restored, "다시 켜도 같은 랜덤 주문");
            Assert.AreEqual(orders.Progress.NextRandomNo, again.Progress.NextRandomNo);
            Assert.AreEqual(orders.Progress.LastNpcId, again.Progress.LastNpcId);

            store.Clear("V01");
            Assert.IsFalse(store.TryLoadRandom("V01", out _), "마을을 떠나면 랜덤 주문도 지운다");
        }

        [Test]
        public void Dialogue_RandomOrder_UsesOwnLines()
        {
            var dialogue = DialogueDatabase.FromCsv(ReadTable("npcs.csv"), ReadTable("order_dialogues.csv"));
            var director = new OrderDialogueDirector(dialogue);
            var o = Maker("V01", 1).Make(100, 0, null, null);
            Assert.IsTrue(director.TryMakeRequest("V01", o, out var req));
            Assert.AreEqual(o.RequestText, req.Text);
            Assert.AreEqual(o.NpcId, req.NpcId);
            Assert.AreEqual(dialogue.GetDisplayName(o.NpcId), req.SpeakerName);
            Assert.IsTrue(director.TryMakeThanks("V01", o, out var thanks));
            Assert.AreEqual(o.ThanksText, thanks.Text);
        }
    }
}
