using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Orders;
using CatMergeTown.Playtest;
using CatMergeTown.Restore;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-027 완료 기준: 테스트 로그 (생산 횟수·에너지 0·쿨타임 대기·증강 후보/리롤/선택).
    /// 실제 데이터 테이블과 GameConfig 기본값으로 마을 1을 처음부터 끝까지 자동 플레이(생산기 탭·머지·납품·시간 대기)하고
    /// 로그 값을 시뮬레이션이 따로 센 값과 비교한다.
    /// </summary>
    public class PlaytestLogTests
    {
        private const double Tolerance = 1e-6;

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
            // 로그 기록 확인용: 보드 안에서 증강 화면이 2번 열리도록 12-03 이전 기준(복구율 50%)을 쓴다.
            // (지금 규칙의 두 번째 증강은 섬 홈 스페셜 수리 뒤 보드 입장 때 열리며, 로그 형식은 같다.)
            string villages = ReadTable("villages.csv")
                .Replace("V01,after_order:1;special:1,", "V01,after_order:1;after_order:3,");
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                villages, ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            _db.Homes = HomeTable.FromCsv(_db, ReadTable("homes.csv")); // 12-04: 공구 상자·실타래 = 섬 홈 집 생산기
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        // ───────── 마을 자동 플레이 ─────────

        private sealed class Sim
        {
            public double Now = 1_800_000_000d;
            public GameDatabase Db;
            public string Village;
            public BoardModel Board;
            public EnergyService Energy;
            public AugmentService Augments;
            public GeneratorService Gen;
            public OrderService Orders;
            public RestoreService Restore;
            public AugmentTriggerService Triggers;
            public PlaytestLogger Log;
            public MemoryPlaytestLogStore Store = new MemoryPlaytestLogStore();
            public IRandomSource AugRandom = new SeededRandom(11);

            // 시뮬레이션이 따로 센 값
            public int SuccessfulTaps;
            public readonly Dictionary<string, int> TapsByGen = new Dictionary<string, int>();
            public double ExpectedEnergyZeroSec;
            public readonly List<(string gen, double start, double end)> Cooldowns = new List<(string, double, double)>();
            public double CompletedAt = -1d;

            /// <summary>증강 화면마다 (처음 후보, 리롤 후보 또는 null, 선택 ID).</summary>
            public readonly List<(List<string> first, List<string> rerolled, string chosen)> Screens =
                new List<(List<string>, List<string>, string)>();

            public Func<int, bool> RerollOnScreen = seq => seq == 1;

            public void Advance(double dt)
            {
                if (dt <= 0d) dt = 1e-3;
                if (Energy.Current <= 0) ExpectedEnergyZeroSec += Math.Min(dt, Energy.SecondsUntilNextRegen);
                Now += dt;
                Log.Tick(); // 화면 갱신 프레임 역할
            }

            public void HandleAugments()
            {
                int guard = 0;
                while (Triggers.HasPendingRequest && guard++ < 10)
                {
                    Triggers.TryGetCurrent(out var req);
                    var first = Triggers.OpenCurrent(AugRandom).Select(a => a.AugId).ToList();
                    Assert.IsNotEmpty(first);
                    List<string> rerolled = null;
                    var final = first;
                    if (RerollOnScreen(req.Sequence) && Triggers.TryReroll(AugRandom, out var r))
                    {
                        rerolled = r.Select(a => a.AugId).ToList();
                        final = rerolled;
                    }
                    string chosen = final[0];
                    Assert.AreEqual(AugmentSelectResult.Selected, Triggers.Choose(chosen));
                    Screens.Add((first, rerolled, chosen));
                }
            }

            /// <summary>열린 주문을 하나씩 채워 모든 주문을 한 번씩 끝내고, 섬 홈 해금 건물을 고친 것으로 마을을 끝낸다 (12-04).</summary>
            public void PlayToEnd()
            {
                for (int guard = 0; guard < 20000; guard++)
                {
                    HandleAugments();
                    if (Orders.Progress.AllCompleted) return;
                    bool delivered = false;
                    // 아직 납품 안 한 주문만 (12-04: 주문은 다시 열린다 — 다시 열린 쉬운 주문이 만든 아이템을 가로채지 않게, 12-06)
                    foreach (int no in Orders.Progress.OpenOrderNos.Where(n => !Orders.Progress.CompletedOrderNos.Contains(n)))
                    {
                        if (!Orders.CanDeliver(no)) continue;
                        Assert.AreEqual(DeliverResult.Delivered, Orders.TryDeliver(no));
                        if (Orders.Progress.AllCompleted)
                        {
                            CompletedAt = Now;
                            Restore.CompleteVillage();
                        }
                        delivered = true;
                        break;
                    }
                    if (delivered) continue;
                    Assert.IsTrue(Step(), "할 수 있는 행동이 없다 (보드 상태 확인)");
                }
                Assert.Fail($"마을을 끝내지 못했다 (완료 {string.Join(",", Orders.Progress.CompletedOrderNos)} · 열림 {string.Join(",", Orders.Progress.OpenOrderNos)} · 선호 {Orders.Progress.PreferredOpenOrder?.OrderNo} · 보드 {string.Join(" ", Board.Pieces().Select(p => p.Value.IsItem ? p.Value.Item.ToString() : p.Value.GenId))})");
            }

            private Dictionary<ItemRef, int> Demand()
            {
                var d = new Dictionary<ItemRef, int>();
                // 12-04: 주문은 다시 열린다 → 아직 납품 안 한 주문 하나만 노린다 (다시 열린 쉬운 주문만 돌지 않게)
                var order = Orders.Progress.PreferredOpenOrder;
                if (order != null)
                foreach (var r in Orders.GetRequirements(order))
                    d[r.Item] = (d.TryGetValue(r.Item, out var n) ? n : 0) + r.Count;
                return d;
            }

            private bool Step()
            {
                var demand = Demand();
                foreach (var pair in demand)
                {
                    if (Orders.CountOnBoard(pair.Key) >= pair.Value) continue;
                    if (Make(pair.Key, demand)) return true;
                }
                return false;
            }

            private bool Make(ItemRef item, Dictionary<ItemRef, int> demand)
            {
                if (item.Tier <= GeneratorService.OutputTier) return TapFor(item.ChainId);
                var lower = new ItemRef(item.ChainId, item.Tier - 1);
                int free = Orders.CountOnBoard(lower) - (demand.TryGetValue(lower, out var n) ? n : 0);
                if (free >= 2)
                {
                    var cells = Board.Pieces().Where(p => p.Value.IsItem && p.Value.Item.Equals(lower)).Select(p => p.Key).Take(2).ToList();
                    Assert.AreEqual(BoardMoveResult.Merged, Board.Drop(cells[0], cells[1]));
                    return true;
                }
                return Make(lower, demand);
            }

            private bool TapFor(string chain)
            {
                string genId = Gen.GeneratorIds.FirstOrDefault(g => Gen.IsUnlocked(g) && Db.GetGenerator(g).ChainId == chain);
                if (genId == null) return false; // 아직 잠김 → 다른 요구 아이템부터
                var result = Gen.Tap(genId);
                switch (result)
                {
                    case ProduceResult.Produced:
                        SuccessfulTaps++;
                        TapsByGen[genId] = (TapsByGen.TryGetValue(genId, out var t) ? t : 0) + 1;
                        if (Gen.IsCoolingDown(genId)) Cooldowns.Add((genId, Now, Now + Gen.GetCooldownRemainingSec(genId)));
                        return true;
                    case ProduceResult.Cooldown:
                        Advance(Gen.GetCooldownRemainingSec(genId));
                        return true;
                    case ProduceResult.NoEnergy:
                        Advance(Energy.SecondsUntilNextRegen);
                        return true;
                    default:
                        Assert.Fail($"생산기 탭 결과 {result} ({genId})");
                        return false;
                }
            }

            public double ExpectedCooldownSec(string genId) =>
                Cooldowns.Where(c => c.gen == genId).Sum(c => Math.Min(c.end, CompletedAt) - c.start);
        }

        private Sim Start(string village, MemoryPlaytestLogStore store = null)
        {
            var sim = new Sim { Db = _db, Village = village };
            if (store != null) sim.Store = store;
            sim.Board = BoardSetup.CreateStartBoard(_db);
            sim.Energy = new EnergyService(_config, () => sim.Now, new MemoryEnergyStateStore());
            sim.Augments = new AugmentService(_db, village, new MemoryAugmentStateStore());
            sim.Board.MergeRules = new MergeRules(_db) { Modifiers = sim.Augments, Random = new SeededRandom(5) };
            sim.Gen = new GeneratorService(_db, sim.Board, sim.Energy, () => sim.Now, village, new MemoryGeneratorStateStore(), sim.Augments)
            {
                Random = new SeededRandom(6),
            };
            sim.Orders = new OrderService(_db, village, sim.Board, sim.Energy, new GoldWallet())
            {
                RewardModifiers = sim.Augments,
                RequirementModifiers = sim.Augments,
                ReturnModifiers = sim.Augments,
            };
            sim.Restore = new RestoreService(_db, sim.Orders) { StageRewardModifiers = sim.Augments };
            sim.Orders.OrderCompleted += e =>
            {
                if (e.HasUnlock) sim.Gen.OnOrderCompleted(e.OrderNo);
                // 12-04: 주문 2 무렵 섬 홈 집(목공소·재봉소)을 고친 셈 → 집 생산기 해금
                if (e.OrderNo == 2) foreach (var g in _db.Homes.AllHouseGenerators(village)) sim.Gen.Unlock(g);
            };
            sim.Triggers = new AugmentTriggerService(_db, sim.Orders, sim.Augments);

            sim.Log = new PlaytestLogger(sim.Store, () => sim.Now, () => new DateTime(2026, 11, 29, 0, 0, 0, DateTimeKind.Utc));
            sim.Log.BeginVillage(village);
            sim.Log.AttachGenerators(sim.Gen);
            sim.Log.AttachEnergy(sim.Energy);
            sim.Log.AttachAugments(sim.Triggers);
            sim.Log.AttachRestore(sim.Restore);

            sim.Orders.StartVillage();
            sim.Triggers.EnterVillage();
            return sim;
        }

        // ───────── 완료 기준 1: 생산 횟수 합 = 생산기 탭 성공 횟수 ─────────

        [Test]
        public void Village1_PlayToEnd_ProductionSumEqualsSuccessfulTaps()
        {
            var sim = Start("V01");
            sim.PlayToEnd();

            var run = sim.Log.Current;
            Assert.IsTrue(run.completed, "마을 완료가 기록된다");
            Assert.Greater(sim.SuccessfulTaps, 0);
            Assert.AreEqual(sim.SuccessfulTaps, run.TotalProductions, "로그 생산 횟수 합 = 실제 탭 성공 횟수");
            foreach (var pair in sim.TapsByGen)
                Assert.AreEqual(pair.Value, run.GetProductions(pair.Key), pair.Key);
            Assert.AreEqual(sim.TapsByGen.Count, run.productions.Count(p => p.count > 0));
            Assert.Greater(run.GetProductions("tool_box"), 0, "주문 3 뒤 해금된 공구 상자도 센다");

            // 저장된 JSON 에도 같은 값
            Assert.IsTrue(sim.Store.TryLoad(out var saved));
            Assert.AreEqual(sim.SuccessfulTaps, saved.runs.Single().TotalProductions);
        }

        [Test]
        public void ProductionsAfterVillageCompleted_AreNotCounted_AndNextStartIsNewRun()
        {
            var sim = Start("V01");
            sim.PlayToEnd();
            int total = sim.Log.Current.TotalProductions;
            sim.Advance(10_000d);
            if (sim.Gen.Tap("wheat_basket") == ProduceResult.Produced)
                Assert.AreEqual(total, sim.Log.Current.TotalProductions, "완료 뒤 생산은 이 기록에 넣지 않는다");

            var next = sim.Log.BeginVillage("V01");
            Assert.AreEqual(2, next.runNo, "끝난 마을을 다시 시작하면 새 기록");
            Assert.AreEqual(2, sim.Log.Data.runs.Count);
        }

        // ───────── 완료 기준 2: 증강 화면마다 후보 3개·리롤 여부·선택 ID ─────────

        [Test]
        public void Village1_EachAugmentScreen_RecordsCandidatesRerollAndChoice()
        {
            var sim = Start("V01");
            sim.PlayToEnd();

            var screens = sim.Log.Current.augmentScreens;
            Assert.AreEqual(2, screens.Count, "마을 1 증강 화면 2번");
            Assert.AreEqual(sim.Screens.Count, screens.Count);
            for (int i = 0; i < screens.Count; i++)
            {
                var log = screens[i];
                var expected = sim.Screens[i];
                Assert.AreEqual(i + 1, log.sequence);
                Assert.AreEqual(_config.augmentCandidateCount, log.candidateIds.Count, "후보 ID 3개");
                CollectionAssert.AreEqual(expected.first, log.candidateIds, "처음 제시된 후보");
                Assert.AreEqual(expected.rerolled != null, log.rerolled, "리롤 여부");
                if (expected.rerolled != null)
                {
                    Assert.AreEqual(1, log.rerollCount);
                    CollectionAssert.AreEqual(expected.rerolled, log.rerolls.Single().candidateIds, "리롤 후보");
                }
                else
                {
                    CollectionAssert.IsEmpty(log.rerolls);
                }
                Assert.AreEqual(expected.chosen, log.selectedId, "선택한 ID");
                Assert.IsTrue(log.resolved);
                CollectionAssert.Contains(log.FinalCandidateIds, log.selectedId);
            }
            Assert.AreEqual("after_order:1", screens[0].trigger);
            Assert.AreEqual("after_order:3", screens[1].trigger);
            Assert.IsTrue(screens[0].rerolled);
            Assert.IsFalse(screens[1].rerolled);
            CollectionAssert.AreEqual(sim.Augments.SelectedIds.ToList(), sim.Log.Current.SelectedAugmentIds);
        }

        [Test]
        public void ReopeningSameScreen_DoesNotDuplicate()
        {
            // 12-06: 입장 증강 삭제 → 증강 건물(재봉소) 수리 1번으로 연다
            var prev = AugmentTriggerService.SpecialRepairCounter;
            AugmentTriggerService.SpecialRepairCounter = v => v == "V02" ? 1 : 0;
            Sim sim;
            try { sim = Start("V02"); }
            finally { AugmentTriggerService.SpecialRepairCounter = prev; }
            var first = sim.Triggers.OpenCurrent(sim.AugRandom).Select(a => a.AugId).ToList();
            var again = sim.Triggers.OpenCurrent(sim.AugRandom).Select(a => a.AugId).ToList(); // 앱 재시작 복원
            CollectionAssert.AreEqual(first, again);

            var screens = sim.Log.Current.augmentScreens;
            Assert.AreEqual(1, screens.Count);
            Assert.IsFalse(screens[0].isEntry);
            Assert.AreEqual("special:1", screens[0].trigger);
            CollectionAssert.AreEqual(first, screens[0].candidateIds);
            Assert.IsFalse(screens[0].rerolled);
            Assert.IsEmpty(screens[0].selectedId, "아직 고르지 않음");
        }

        [Test]
        public void BoardScreenController_RecordsEntryAugmentScreen()
        {
            var root = new GameObject("SafeAreaRoot", typeof(RectTransform));
            _cleanup.Add(root);
            var viewGo = new GameObject("MergeBoard", typeof(RectTransform));
            viewGo.transform.SetParent(root.transform, false);
            var view = viewGo.AddComponent<BoardView>();
            var generators = viewGo.AddComponent<BoardGeneratorController>();
            double now = 1_800_000_000d;
            generators.Energy = new EnergyService(_config, () => now, new MemoryEnergyStateStore());
            view.VillageId = "V02";
            view.Bind(_db, BoardSetup.CreateStartBoard(_db));

            var log = new PlaytestLogger(new MemoryPlaytestLogStore(), () => now);
            var controller = root.AddComponent<BoardScreenController>();
            controller.Board = view;
            controller.AugmentStore = new MemoryAugmentStateStore();
            controller.PlaytestLog = log;
            controller.AugmentSelectionRequested += _ => { };
            var prev = AugmentTriggerService.SpecialRepairCounter;
            AugmentTriggerService.SpecialRepairCounter = v => v == "V02" ? 1 : 0; // 12-06: 증강 건물 수리 뒤
            try { controller.Connect(); }
            finally { AugmentTriggerService.SpecialRepairCounter = prev; }

            Assert.IsNotNull(log.Current);
            Assert.AreEqual("V02", log.Current.villageId);
            var c = controller.AugmentTriggers.OpenCurrent(new SeededRandom(3)).Select(a => a.AugId).ToList();
            Assert.AreEqual(AugmentSelectResult.Selected, controller.AugmentTriggers.Choose(c[1]));
            var screen = log.Current.augmentScreens.Single();
            Assert.IsFalse(screen.isEntry);
            CollectionAssert.AreEqual(c, screen.candidateIds);
            Assert.AreEqual(c[1], screen.selectedId);
        }

        // ───────── 완료 기준 3: 에너지 0 지속 시간·쿨타임 대기 시간 (초) ─────────

        [Test]
        public void Village1_PlayToEnd_EnergyZeroAndCooldownWaitSeconds()
        {
            var sim = Start("V01");
            // 12-06: 이야기 주문이 4개로 줄어 에너지를 다 쓰기 전에 끝날 수 있다 → 에너지를 조금만 남기고 시작해 대기를 만든다
            Assert.IsTrue(sim.Energy.TrySpend(sim.Energy.Current - 3));
            sim.PlayToEnd();
            var run = sim.Log.Current;

            Assert.Greater(sim.ExpectedEnergyZeroSec, 0d, "에너지 대기가 생긴다");
            Assert.AreEqual(sim.ExpectedEnergyZeroSec, run.energyZeroSec, Tolerance, "에너지 0 지속 시간(초)");
            Assert.Greater(run.energyZeroCount, 0);
            Assert.IsFalse(run.IsEnergyZeroOpen, "완료 시 열린 구간을 닫는다");

            Assert.Greater(sim.Cooldowns.Count, 0, "생산량 10을 다 쓰면 쿨타임");
            foreach (var genId in sim.Cooldowns.Select(c => c.gen).Distinct())
            {
                var log = run.GetCooldown(genId);
                Assert.IsNotNull(log, genId);
                Assert.AreEqual(sim.ExpectedCooldownSec(genId), log.totalSec, Tolerance, $"{genId} 쿨타임 대기(초)");
                Assert.AreEqual(sim.Cooldowns.Count(c => c.gen == genId), log.count);
                Assert.IsFalse(log.IsOpen);
            }
        }

        [Test]
        public void EnergyZero_EndsAtRegenTime_EvenIfReadLate()
        {
            var sim = Start("V01");
            Assert.AreEqual(ProduceResult.Produced, sim.Gen.Tap("wheat_basket"));
            sim.Now += 5d;
            Assert.IsTrue(sim.Energy.TrySpend(sim.Energy.Current)); // 에너지 0
            double regenIn = sim.Energy.SecondsUntilNextRegen;
            Assert.IsTrue(sim.Log.Current.IsEnergyZeroOpen);

            sim.Now += regenIn * 3.5; // 화면이 한참 뒤에 값을 읽음
            sim.Log.Tick();
            Assert.IsFalse(sim.Log.Current.IsEnergyZeroOpen);
            Assert.AreEqual(regenIn, sim.Log.Current.energyZeroSec, Tolerance, "자연 회복 시각에 끝난 것으로 센다");
        }

        [Test]
        public void EnergyZero_EndedByGrant_CountsUntilGrant()
        {
            var sim = Start("V01");
            Assert.IsTrue(sim.Energy.TrySpend(sim.Energy.Current)); // 에너지 0
            Assert.AreEqual(ProduceResult.NoEnergy, sim.Gen.Tap("wheat_basket"));
            Assert.AreEqual(1, sim.Log.Current.noEnergyTaps);
            Assert.Greater(sim.Energy.SecondsUntilNextRegen, 7d);
            sim.Now += 7d;
            sim.Energy.Grant(5); // 광고·주문 보상
            Assert.AreEqual(7d, sim.Log.Current.energyZeroSec, Tolerance);
            Assert.AreEqual(1, sim.Log.Current.energyZeroCount);
        }

        [Test]
        public void Cooldown_AdRefill_CountsUntilAd()
        {
            var sim = Start("V01");
            while (!sim.Gen.IsCoolingDown("wheat_basket")) Assert.AreEqual(ProduceResult.Produced, sim.Gen.Tap("wheat_basket"));
            sim.Now += 42d;
            Assert.IsTrue(sim.Gen.RefillNow("wheat_basket"));
            var log = sim.Log.Current.GetCooldown("wheat_basket");
            Assert.AreEqual(42d, log.totalSec, Tolerance);
            Assert.AreEqual(1, log.count);
            Assert.AreEqual(1, log.adSkipCount);
        }

        [Test]
        public void AppRestart_OpenSpansContinueFromSavedLog()
        {
            var store = new MemoryPlaytestLogStore();
            var sim = Start("V01", store);
            while (!sim.Gen.IsCoolingDown("wheat_basket")) Assert.AreEqual(ProduceResult.Produced, sim.Gen.Tap("wheat_basket"));
            double cd = sim.Gen.GetCooldownRemainingSec("wheat_basket");
            int produced = sim.Log.Current.TotalProductions;
            sim.Log.DetachAll(); // 앱 종료

            // 앱을 켬: 같은 저장소에서 기록을 읽고, 쿨타임이 끝난 뒤의 시각
            sim.Now += cd + 100d;
            var log2 = new PlaytestLogger(store, () => sim.Now);
            var run = log2.BeginVillage("V01");
            Assert.AreEqual(1, run.runNo, "끝나지 않은 기록을 이어 쓴다");
            Assert.AreEqual(produced, run.TotalProductions);
            log2.AttachGenerators(sim.Gen);
            var c = run.GetCooldown("wheat_basket");
            Assert.IsFalse(c.IsOpen);
            Assert.AreEqual(cd, c.totalSec, Tolerance, "꺼져 있던 동안 끝난 쿨타임은 종료 시각까지만 센다");
        }

        // ───────── 내보내기 ─────────

        [Test]
        public void Export_WritesJsonAndCsv()
        {
            var sim = Start("V01");
            sim.PlayToEnd();
            string dir = Path.Combine(Path.GetTempPath(), "CatMergeTownPlaytestTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                var result = PlaytestLogExporter.Export(sim.Log.Data, dir, new DateTime(2026, 11, 29, 1, 2, 3, DateTimeKind.Utc));
                Assert.IsTrue(File.Exists(result.JsonPath));
                StringAssert.EndsWith("playtest_20261129_010203.json", result.JsonPath);

                var json = JsonUtility.FromJson<PlaytestLogData>(File.ReadAllText(result.JsonPath));
                Assert.AreEqual(sim.SuccessfulTaps, json.runs.Single().TotalProductions);

                var runs = File.ReadAllLines(result.RunsCsvPath);
                Assert.AreEqual(2, runs.Length);
                StringAssert.StartsWith("village_id,", runs[0].TrimStart('﻿'));
                StringAssert.Contains($",{sim.SuccessfulTaps},", runs[1]);

                var aug = File.ReadAllLines(result.AugmentsCsvPath);
                Assert.AreEqual(3, aug.Length, "헤더 + 증강 화면 2줄");
                StringAssert.Contains(string.Join(" ", sim.Screens[0].first), aug[1]);
                StringAssert.Contains(sim.Screens[1].chosen, aug[2]);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void ClearAll_RestartsCurrentVillageRun()
        {
            var sim = Start("V01");
            Assert.AreEqual(ProduceResult.Produced, sim.Gen.Tap("wheat_basket"));
            sim.Log.ClearAll();
            Assert.AreEqual(1, sim.Log.Data.runs.Count);
            Assert.AreEqual(0, sim.Log.Current.TotalProductions);
            Assert.AreEqual(ProduceResult.Produced, sim.Gen.Tap("wheat_basket"));
            Assert.AreEqual(1, sim.Log.Current.TotalProductions, "지운 뒤에도 계속 기록한다");
        }
    }
}
