using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Data;
using CatMergeTown.Editor;
using CatMergeTown.Lobby;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-03 레벨 규칙: 스페셜 가구·특이 건물 수리 = 증강 (special:n).
    /// 예전 "마지막 복구율 증강 뒤 필수 주문 ≥ N" 을 대신해, 골드 흐름으로 확인한다:
    /// 주문 골드만 모아 스페셜을 싼 것부터 고친다고 할 때, 가장 늦게 버는 완료 순서에서도
    /// 스페셜 n개째를 고칠 수 있는 순간 남은 필수 주문이 minOrdersAfterLastAugment(2) 개 이상이어야 증강이 쓸모 있다.
    /// </summary>
    public class SpecialRepairTimingTests
    {
        private GameConfig _config;
        private GameDatabase _db;
        private LobbyLayout _layout;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));
            _layout = AssetDatabase.LoadAssetAtPath<LobbyLayout>(CatMergeTownLobbySceneSetup.LayoutPath);
            Assert.IsNotNull(_layout, "LobbyLayout 에셋");
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.DestroyImmediate(_config);
        }

        /// <summary>
        /// 주문 k개를 끝냈을 때 벌 수 있는 최소 골드. 주문은 번호 순으로 openMax 개씩 열리므로
        /// k개 완료 집합은 앞 (k + openMax - 1) 개 안에서 고른다 → 그중 골드가 작은 k개 합.
        /// </summary>
        public static int MinGoldAfter(IList<OrderRow> orders, int k, int openMax)
        {
            if (k <= 0) return 0;
            int window = Mathf.Min(orders.Count, k + Mathf.Max(1, openMax) - 1);
            return orders.Take(window).Select(o => o.Gold).OrderBy(g => g).Take(k).Sum();
        }

        /// <summary>스페셜 n개째(싼 것부터)를 고칠 수 있는 가장 늦은 순간의 남은 필수 주문 수. 끝까지 못 고치면 -1.</summary>
        public static List<int> OrdersLeftWhenAffordable(IList<OrderRow> orders, IEnumerable<int> specialCosts, int openMax)
        {
            var left = new List<int>();
            int cum = 0;
            foreach (int cost in specialCosts.OrderBy(c => c))
            {
                cum += cost;
                int k = 0;
                while (k <= orders.Count && MinGoldAfter(orders, k, openMax) < cum) k++;
                left.Add(k > orders.Count ? -1 : orders.Count - k);
            }
            return left;
        }

        [Test]
        public void SpecialTasks_ConstantMatchesShippedLayout()
        {
            foreach (var (vid, tid, cost) in CatMergeTownLobbySceneSetup.SpecialTasks)
            {
                var task = _layout.GetHome(vid)?.tasks.FirstOrDefault(t => t.taskId == tid);
                Assert.IsNotNull(task, $"{vid} {tid}");
                Assert.IsTrue(task.special, $"{vid} {tid} 스페셜 표시");
                Assert.AreEqual(cost, task.cost, $"{vid} {tid} 비용 (셋업 SpecialTasks 와 같다)");
            }
        }

        [Test]
        public void EverySpecialAugment_IsAffordable_WithAtLeastNOrdersLeft()
        {
            int need = _config.minOrdersAfterLastAugment;
            int openMax = _config.openOrdersMax;
            foreach (var home in _layout.homes)
            {
                var specials = home.tasks.Where(t => t != null && t.special).Select(t => t.cost).ToList();
                var village = _db.GetVillage(home.villageId);
                Assert.IsNotNull(village, home.villageId);
                int thresholds = village.AugmentThresholds.Count(t => t.Kind == AugmentTriggerKind.SpecialRepair);
                Assert.AreEqual(thresholds, specials.Count, $"{home.villageId}: special:n 기준 수 = 섬 홈 스페셜 과제 수");
                if (specials.Count == 0) continue;

                var orders = _db.GetOrders(home.villageId).OrderBy(o => o.OrderNo).ToList();
                var left = OrdersLeftWhenAffordable(orders, specials, openMax);
                Debug.Log($"[레벨] {home.villageId} 스페셜 비용 [{string.Join(",", specials.OrderBy(c => c))}] → 고칠 수 있을 때 남은 필수 주문 [{string.Join(",", left)}]");
                for (int i = 0; i < left.Count; i++)
                    Assert.GreaterOrEqual(left[i], need,
                        $"{home.villageId} 스페셜 {i + 1}개째: 주문 골드만으로 고칠 수 있을 때 남은 필수 주문 {left[i]}개 (최소 {need})");
            }
        }

        /// <summary>위 골드 계산은 "스페셜부터 살 수 있다" 는 전제다 → 처음부터 스페셜 말풍선이 모두 떠 있어야 한다 (일반은 maxQuestBubbles 개).</summary>
        [Test]
        public void SpecialTasks_AreVisibleFromStart_RegardlessOfBubbleLimit()
        {
            foreach (var home in _layout.homes)
            {
                var open = LobbyQuestLayer.OpenTasks(home, new HashSet<string>(), _layout.maxQuestBubbles);
                foreach (var t in home.tasks.Where(t => t != null && t.special))
                    Assert.IsTrue(open.Contains(t), $"{home.villageId} 스페셜 {t.taskId} 말풍선이 처음부터 보인다");
                Assert.AreEqual(Mathf.Min(_layout.maxQuestBubbles, home.tasks.Count(t => t != null && !t.special)),
                    open.Count(t => !t.special), $"{home.villageId} 일반 과제는 {_layout.maxQuestBubbles}개까지");

                var first = open.First(t => !t.special);
                var next = LobbyQuestLayer.OpenTasks(home, new HashSet<string> { first.taskId }, _layout.maxQuestBubbles);
                Assert.IsFalse(next.Contains(first), "끝낸 과제는 빠지고");
                Assert.AreEqual(open.Count, next.Count, "다음 일반 과제가 채운다");
            }
        }

        [Test]
        public void MinGoldAfter_UsesCheapestOrdersInOpenWindow()
        {
            var orders = new[] { 10, 15, 15, 20, 25, 30 }.Select((g, i) => new OrderRow { OrderNo = i + 1, Gold = g }).ToList();
            Assert.AreEqual(10, MinGoldAfter(orders, 1, 2));
            Assert.AreEqual(25, MinGoldAfter(orders, 2, 2));
            Assert.AreEqual(60, MinGoldAfter(orders, 4, 2));
            CollectionAssert.AreEqual(new[] { 4, 2 }, OrdersLeftWhenAffordable(orders, new[] { 35, 25 }, 2));
            CollectionAssert.AreEqual(new[] { 3, 1 }, OrdersLeftWhenAffordable(orders, new[] { 40, 36 }, 2), "12-03 첫 값(40·36)은 두 번째가 너무 늦다");
        }
    }
}
