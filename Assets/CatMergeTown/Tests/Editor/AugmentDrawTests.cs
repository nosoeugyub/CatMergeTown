using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Augments;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Orders;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-014 완료 기준: 증강 후보 추첨(제외·유효성·대체 풀·갈래 분산)과 리롤(마을당 1회, 전체 재추첨).
    /// 실제 데이터 테이블(augments.csv = 레벨 §2 증강 표)을 읽는다.
    /// </summary>
    public class AugmentDrawTests
    {
        private const int Trials = 1000;
        private static readonly int[] AllOrders = { 1, 2, 3, 4, 5, 6 };

        private GameConfig _config;
        private GameDatabase _db;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = Load(ReadTable("augments.csv"));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        /// <summary>
        /// 주문 번호 제한(valid_orders) 규칙 시험용: 12-06 이전 데이터 값 (지금 augments.csv 는 모두 "*" — 체인 기준).
        /// 규칙 자체는 남아 있어 새 마을 데이터에서 다시 쓸 수 있다.
        /// </summary>
        private static string OrderBoundAugments()
        {
            var old = new Dictionary<string, string>
            {
                { "A1", "1-6" }, { "A2", "4-6" }, { "A3", "4" }, { "A4", "4-6" }, { "A5", "1-6" }, { "A6", "1-6" }, { "A7", "4-6" }, { "A8", "*" },
                { "B1", "1-6" }, { "B2", "3-6" }, { "B3", "3" }, { "B4", "1-6" }, { "B5", "3-6" }, { "B6", "3-6" }, { "B7", "1-6" }, { "B8", "6" },
            };
            var lines = ReadTable("augments.csv").Replace("\r\n", "\n").Split('\n');
            for (int i = 1; i < lines.Length; i++)
            {
                var cols = lines[i].Split(',');
                if (cols.Length > 9 && old.TryGetValue(cols[0], out var v)) { cols[6] = v; cols[9] = ""; lines[i] = string.Join(",", cols); }
            }
            return string.Join("\n", lines);
        }

        private GameDatabase Load(string augmentsCsv)
        {
            var db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), augmentsCsv, ReadTable("start_board.csv"));
            CollectionAssert.IsEmpty(db.LoadIssues, string.Join("\n", db.LoadIssues));
            return db;
        }

        private AugmentService NewAugments(string village, IAugmentStateStore store = null) =>
            new AugmentService(_db, village, store ?? new MemoryAugmentStateStore());

        private List<AugmentRow> Draw(AugmentService aug, IEnumerable<int> remaining, IRandomSource rnd) =>
            AugmentDraw.Draw(_db, aug, remaining, rnd, _config.augmentCandidateCount);

        /// <summary>Trials 회 뽑아 나온 ID 전체 집합과 매 회 결과를 검사한다.</summary>
        private HashSet<string> DrawMany(AugmentService aug, IEnumerable<int> remaining, System.Action<List<AugmentRow>> check = null)
        {
            var rnd = new SeededRandom(1234);
            var seen = new HashSet<string>();
            var rem = remaining.ToList();
            for (int i = 0; i < Trials; i++)
            {
                var c = Draw(aug, rem, rnd);
                Assert.AreEqual(c.Count, c.Select(a => a.AugId).Distinct().Count(), "한 번의 후보에 같은 증강이 두 번 나오면 안 된다");
                foreach (var a in c) seen.Add(a.AugId);
                check?.Invoke(c);
            }
            return seen;
        }

        // ───────── 기본 ─────────

        [Test]
        public void Draw_ReturnsConfiguredCount()
        {
            Assert.AreEqual(3, _config.augmentCandidateCount, "M7 후보 3장");
            var aug = NewAugments("V01");
            DrawMany(aug, AllOrders, c => Assert.AreEqual(3, c.Count));
        }

        // ───────── 완료 기준 1: 이미 고른 증강 제외 ─────────

        [Test]
        public void Draw_ExcludesAlreadySelected()
        {
            var aug = NewAugments("V01");
            aug.Select("A6");
            aug.Select("A8");
            aug.Select("F4");
            var seen = DrawMany(aug, AllOrders);
            CollectionAssert.DoesNotContain(seen, "A6");
            CollectionAssert.DoesNotContain(seen, "A8");
            CollectionAssert.DoesNotContain(seen, "F4");
        }

        // ───────── 완료 기준 2: 상한 증강 제외 ─────────

        [Test]
        public void Draw_ExcludesCapped()
        {
            _config.capCooldownDownPct = 20f; // A6(20) 하나로 밀 바구니 상한
            _db = Load(ReadTable("augments.csv").TrimEnd('\r', '\n') +
                       "\nX6,V01,cooldown_down,wheat_basket,10,cooldown_down,1-6,시험용,밀 바구니 쿨타임 -10%\n");
            var aug = NewAugments("V01");
            Assert.IsTrue(aug.HasEffect("X6"));
            Assert.IsTrue(DrawMany(aug, AllOrders).Contains("X6"), "상한 전에는 나올 수 있다");

            aug.Select("A6");
            Assert.IsTrue(aug.IsCapped("X6"));
            var seen = DrawMany(aug, AllOrders);
            CollectionAssert.DoesNotContain(seen, "X6", "상한에 걸린 증강은 후보에 나오지 않는다");
        }

        // ───────── 완료 기준 3: 마을 전용 후보 유효성 ─────────

        [Test]
        public void Draw_VillageCandidate_OnlyWhenValidForRemainingOrders()
        {
            _db = Load(OrderBoundAugments());
            var aug = NewAugments("V01");
            // 주문 1~4 완료 → 남은 5·6. A3 (valid 4) 는 나오면 안 된다.
            var seen = DrawMany(aug, new[] { 5, 6 });
            CollectionAssert.DoesNotContain(seen, "A3");

            // 남은 1~3: valid 4-6 인 A2·A4·A7, valid 4 인 A3 는 안 나온다.
            seen = DrawMany(aug, new[] { 1, 2, 3 });
            CollectionAssert.DoesNotContain(seen, "A2");
            CollectionAssert.DoesNotContain(seen, "A3");
            CollectionAssert.DoesNotContain(seen, "A4");
            CollectionAssert.DoesNotContain(seen, "A7");

            // 주문 4 가 남아 있으면 A3 도 나올 수 있다.
            seen = DrawMany(aug, new[] { 4, 5, 6 });
            CollectionAssert.Contains(seen, "A3");
        }

        [Test]
        public void IsValidForRemainingOrders_Rules()
        {
            _db = Load(OrderBoundAugments());
            var a3 = _db.GetAugment("A3"); // valid 4
            var a8 = _db.GetAugment("A8"); // valid *
            var f1 = _db.GetAugment("F1");
            Assert.IsTrue(AugmentDraw.IsValidForRemainingOrders(a3, new[] { 4, 5 }));
            Assert.IsFalse(AugmentDraw.IsValidForRemainingOrders(a3, new[] { 5, 6 }));
            Assert.IsTrue(AugmentDraw.IsValidForRemainingOrders(a8, new[] { 6 }));
            Assert.IsFalse(AugmentDraw.IsValidForRemainingOrders(a8, new int[0]), "남은 주문이 없으면 마을 전용 후보는 효과가 없다");
            Assert.IsTrue(AugmentDraw.IsValidForRemainingOrders(f1, new int[0]), "대체 증강은 검사하지 않는다");
        }

        [Test]
        public void RemainingOrderNos_FromOrderProgress_ExcludesCompleted()
        {
            var progress = new OrderProgress(_config, "V01", _db.GetOrders("V01"));
            progress.Restore(new[] { 1, 2 }, new[] { 3, 4 });
            var story = new[] { 1, 2, 3, 4 }; // 12-06: 이야기 주문 4개
            CollectionAssert.AreEqual(story, AugmentDraw.RemainingOrderNos(_db, "V01", progress), "12-04: 주문은 다시 열리므로 모든 주문이 남은 주문");
            CollectionAssert.AreEqual(story, AugmentDraw.RemainingOrderNos(_db, "V01", null));
        }

        // ───────── 완료 기준 4: 부족분은 대체 풀 ─────────

        [Test]
        public void Draw_FillsShortageFromFallback()
        {
            _db = Load(OrderBoundAugments());
            // 마을 2, 남은 주문 1·2: 유효한 마을 전용 = B1·B4·B7 (valid 1-6) 뿐.
            var aug = NewAugments("V02");
            DrawMany(aug, new[] { 1, 2 }, c =>
            {
                CollectionAssert.AreEquivalent(new[] { "B1", "B4", "B7" }, c.Select(a => a.AugId),
                    "마을 전용 후보가 3장이면 대체 풀을 쓰지 않는다");
            });

            // B1 을 고르면 유효한 마을 전용 2장 → 1자리를 대체 풀에서.
            aug.Select("B1");
            DrawMany(aug, new[] { 1, 2 }, c =>
            {
                Assert.AreEqual(3, c.Count);
                Assert.AreEqual(2, c.Count(a => !a.IsFallback));
                Assert.AreEqual(1, c.Count(a => a.IsFallback));
                // B4 효율 · B7 속도 → 대체 풀에서는 남은 갈래(수익) F5.
                Assert.AreEqual("F5", c.Single(a => a.IsFallback).AugId);
            });
        }

        [Test]
        public void Draw_NoValidVillageCandidates_AllFromFallback()
        {
            var aug = NewAugments("V01");
            DrawMany(aug, new int[0], c =>
            {
                Assert.AreEqual(3, c.Count);
                Assert.IsTrue(c.All(a => a.IsFallback));
                Assert.AreEqual(3, c.Select(a => a.Branch).Distinct().Count(), "F1~F5 에 세 갈래가 다 있다");
            });
        }

        [Test]
        public void Draw_ReturnsFewerWhenEverythingExhausted()
        {
            var aug = NewAugments("V01");
            foreach (var id in new[] { "F1", "F2", "F3", "F4" }) aug.Select(id);
            var c = Draw(aug, new int[0], new SeededRandom(1));
            CollectionAssert.AreEqual(new[] { "F5" }, c.Select(a => a.AugId));
        }

        // ───────── 완료 기준 5: 갈래 분산 ─────────

        [TestCase("V01")]
        [TestCase("V02")]
        public void Draw_BranchesAllDifferent_WhenEachBranchAvailable(string village)
        {
            var aug = NewAugments(village);
            DrawMany(aug, AllOrders, c =>
            {
                Assert.AreEqual(3, c.Count);
                Assert.AreEqual(3, c.Select(a => a.Branch).Distinct().Count(),
                    string.Join(",", c.Select(a => a.AugId + ":" + a.Branch)));
            });
        }

        [Test]
        public void Draw_SameBranchAllowed_WhenPoolLacksBranches()
        {
            _db = Load(OrderBoundAugments());
            // V01 남은 주문 1~3: 효율 A1·A5, 속도 A6, 수익 A8 → 그래도 서로 다름.
            // 속도 A6·수익 A8 을 고르면 마을 전용은 효율 A1·A5 뿐 → 효율 2장 + 대체 1장(효율 아닌 갈래).
            var aug = NewAugments("V01");
            aug.Select("A6");
            aug.Select("A8");
            DrawMany(aug, new[] { 1, 2, 3 }, c =>
            {
                CollectionAssert.IsSubsetOf(new[] { "A1", "A5" }, c.Select(a => a.AugId).ToList());
                var fb = c.Single(a => a.IsFallback);
                Assert.AreNotEqual(AugmentBranch.Efficiency, fb.Branch, "대체 풀에서는 아직 없는 갈래를 우선");
            });
        }

        // ───────── 연속 선택 ─────────

        [Test]
        public void ConsecutiveSelection_DrawsAfterApplyingPrevious()
        {
            var aug = NewAugments("V01");
            var rnd = new SeededRandom(7);
            var first = aug.DrawCandidates(AllOrders, rnd);
            Assert.AreEqual(3, first.Count);
            string picked = first[0].AugId;
            aug.Select(picked);
            Assert.IsFalse(aug.HasPendingCandidates, "고르면 화면이 닫힌다");

            for (int i = 0; i < 200; i++)
            {
                aug.ClearPendingCandidates();
                var next = aug.DrawCandidates(AllOrders, rnd);
                CollectionAssert.DoesNotContain(next.Select(a => a.AugId).ToList(), picked);
            }
        }

        // ───────── 완료 기준 6: 리롤 ─────────

        /// <summary>Next 호출 수를 센다.</summary>
        private sealed class CountingRandom : IRandomSource
        {
            private readonly SeededRandom _inner;
            public int NextCalls;
            public CountingRandom(int seed) { _inner = new SeededRandom(seed); }
            public double NextDouble() => _inner.NextDouble();
            public int Next(int maxExclusive) { NextCalls++; return _inner.Next(maxExclusive); }
        }

        [Test]
        public void Reroll_RedrawsAllThree_OncePerVillage()
        {
            var aug = NewAugments("V01");
            var rnd = new CountingRandom(42);
            var before = aug.DrawCandidates(AllOrders, rnd).Select(a => a.AugId).ToList();
            Assert.AreEqual(1, aug.RerollsLeft);

            int calls = rnd.NextCalls;
            Assert.IsTrue(aug.TryReroll(AllOrders, rnd, out var after));
            Assert.AreEqual(0, aug.RerollsLeft, "리롤 1회 차감");
            Assert.AreEqual(3, after.Count);
            Assert.AreEqual(calls + 3, rnd.NextCalls, "3장 모두 새로 뽑는다");
            CollectionAssert.AreEqual(after.Select(a => a.AugId), aug.PendingCandidateIds);
            Assert.AreEqual(3, after.Select(a => a.Branch).Distinct().Count());

            var pending = aug.PendingCandidateIds.ToList();
            Assert.IsFalse(aug.TryReroll(AllOrders, rnd, out var third), "두 번째 리롤은 할 수 없다");
            CollectionAssert.AreEqual(pending, third.Select(a => a.AugId));
            CollectionAssert.AreEqual(pending, aug.PendingCandidateIds, "실패한 리롤은 후보를 바꾸지 않는다");
            Assert.AreEqual(0, aug.RerollsLeft);
            Assert.IsNotNull(before);
        }

        [Test]
        public void Reroll_PreviousCandidatesMayReappear()
        {
            _db = Load(OrderBoundAugments());
            // 직전 후보도 다시 나올 수 있다 — 유효 후보가 정확히 3장이면 리롤 후에도 같은 3장.
            var aug = NewAugments("V02");
            var rnd = new SeededRandom(3);
            var before = aug.DrawCandidates(new[] { 1, 2 }, rnd).Select(a => a.AugId).ToList();
            Assert.IsTrue(aug.TryReroll(new[] { 1, 2 }, rnd, out var after));
            CollectionAssert.AreEquivalent(before, after.Select(a => a.AugId));
        }

        [Test]
        public void Reroll_WithoutPendingCandidates_DoesNothing()
        {
            var aug = NewAugments("V01");
            Assert.IsFalse(aug.TryReroll(AllOrders, new SeededRandom(1), out _));
            Assert.AreEqual(1, aug.RerollsLeft);
        }

        // ───────── 저장·복원 ─────────

        [Test]
        public void PendingCandidates_PersistAndRestore_WithoutRedraw()
        {
            var store = new MemoryAugmentStateStore();
            var aug = NewAugments("V01", store);
            var rnd = new CountingRandom(9);
            var drawn = aug.DrawCandidates(AllOrders, rnd).Select(a => a.AugId).ToList();
            aug.TryReroll(AllOrders, rnd, out var rerolled);

            var restored = NewAugments("V01", store);
            CollectionAssert.AreEqual(rerolled.Select(a => a.AugId), restored.PendingCandidateIds);
            Assert.AreEqual(0, restored.RerollsLeft);

            int calls = rnd.NextCalls;
            var again = restored.DrawCandidates(AllOrders, rnd);
            Assert.AreEqual(calls, rnd.NextCalls, "다시 켜면 다시 뽑지 않는다");
            CollectionAssert.AreEqual(rerolled.Select(a => a.AugId), again.Select(a => a.AugId));
            Assert.IsNotNull(drawn);
        }
    }
}
