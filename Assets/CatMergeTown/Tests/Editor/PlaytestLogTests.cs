using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// T-027 완료 기준: 테스트 로그 (생산 횟수·에너지 0·쿨타임 대기).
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
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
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
            public GeneratorService Gen;
            public OrderService Orders;
            public RestoreService Restore;
            public PlaytestLogger Log;
            public MemoryPlaytestLogStore Store = new MemoryPlaytestLogStore();

            // 시뮬레이션이 따로 센 값
            public int SuccessfulTaps;
            public readonly Dictionary<string, int> TapsByGen = new Dictionary<string, int>();
            public double ExpectedEnergyZeroSec;
            public readonly List<(string gen, double start, double end)> Cooldowns = new List<(string, double, double)>();
            public double CompletedAt = -1d;

            public void Advance(double dt)
            {
                if (dt <= 0d) dt = 1e-3;
                if (Energy.Current <= 0) ExpectedEnergyZeroSec += Math.Min(dt, Energy.SecondsUntilNextRegen);
                Now += dt;
                Log.Tick(); // 화면 갱신 프레임 역할
            }

            /// <summary>열린 주문을 하나씩 채워 모든 주문을 한 번씩 끝내고, 섬 홈 해금 건물을 고친 것으로 마을을 끝낸다 (12-04).</summary>
            public void PlayToEnd()
            {
                for (int guard = 0; guard < 20000; guard++)
                {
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
            sim.Board = TestBoards.Ready(_db);
            sim.Energy = new EnergyService(_config, () => sim.Now, new MemoryEnergyStateStore());
            sim.Board.MergeRules = new MergeRules(_db);
            sim.Gen = new GeneratorService(_db, sim.Board, sim.Energy, () => sim.Now, village, new MemoryGeneratorStateStore())
            {
                Random = new SeededRandom(6),
            };
            sim.Orders = new OrderService(_db, village, sim.Board, sim.Energy, new GoldWallet());
            sim.Restore = new RestoreService(_db, sim.Orders);
            sim.Orders.OrderCompleted += e =>
            {
                if (e.HasUnlock) sim.Gen.OnOrderCompleted(e.OrderNo);
                // 12-04: 주문 2 무렵 섬 홈 집(목공소·재봉소)을 고친 셈 → 집 생산기 해금
                if (e.OrderNo == 2) foreach (var g in _db.Homes.AllHouseGenerators(village)) sim.Gen.Unlock(g);
            };

            sim.Log = new PlaytestLogger(sim.Store, () => sim.Now, () => new DateTime(2026, 11, 29, 0, 0, 0, DateTimeKind.Utc));
            sim.Log.BeginVillage(village);
            sim.Log.AttachGenerators(sim.Gen);
            sim.Log.AttachEnergy(sim.Energy);
            sim.Log.AttachRestore(sim.Restore);

            sim.Orders.StartVillage();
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

        // ───────── 완료 기준 3: 에너지 0 지속 시간·쿨타임 대기 시간 (초) ─────────

        [Test]
        public void Village1_PlayToEnd_EnergyZeroAndCooldownWaitSeconds()
        {
            // Stress telemetry with a constrained test-only economy, independent of generous live V01 pacing.
            foreach (var order in _db.GetOrders("V01")) order.Energy = 0;
            _db.GetGenerator("wheat_basket").Capacity = 4;
            var sim = Start("V01");
            Assert.IsTrue(sim.Energy.TrySpend(sim.Energy.Current));
            sim.Advance(sim.Energy.SecondsUntilNextRegen);
            sim.PlayToEnd();
            var run = sim.Log.Current;

            Assert.Greater(sim.ExpectedEnergyZeroSec, 0d, "에너지 대기가 생긴다");
            Assert.AreEqual(sim.ExpectedEnergyZeroSec, run.energyZeroSec, Tolerance, "에너지 0 지속 시간(초)");
            Assert.Greater(run.energyZeroCount, 0);
            Assert.IsFalse(run.IsEnergyZeroOpen, "완료 시 열린 구간을 닫는다");

            Assert.Greater(sim.Cooldowns.Count, 0, "constrained test generator enters cooldown");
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
