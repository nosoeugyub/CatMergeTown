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
    /// 12-04 섬 홈 규칙 (homes.csv): 과제는 선행 과제 그래프로 열리고, 증강 건물(special:n)·해금 건물(다음 마을)이 나뉜다.
    /// 해금 건물은 모든 증강 건물을 지나야 열린다 → 증강을 다 고친 뒤에 다음 마을로 간다.
    /// </summary>
    public class SpecialRepairTimingTests
    {
        private GameConfig _config;
        private GameDatabase _db;
        private HomeTable _homes;
        private LobbyLayout _layout;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join(";", _db.LoadIssues));
            _homes = HomeTable.FromCsv(_db, ReadTable("homes.csv"));
            CollectionAssert.IsEmpty(_homes.Issues, string.Join(";", _homes.Issues));
            _layout = AssetDatabase.LoadAssetAtPath<LobbyLayout>(CatMergeTownLobbySceneSetup.LayoutPath);
            Assert.IsNotNull(_layout, "LobbyLayout 에셋");
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.DestroyImmediate(_config);
        }

        [Test]
        public void HomesCsv_MatchesShippedLayout()
        {
            foreach (var row in _homes.Rows)
            {
                var task = _layout.GetHome(row.VillageId)?.tasks.FirstOrDefault(t => t.taskId == row.TaskId);
                Assert.IsNotNull(task, $"{row.VillageId} {row.TaskId}");
                Assert.AreEqual(row.Cost, task.cost, $"{row.TaskId} 비용");
                Assert.AreEqual(row.Role == HomeTaskRole.Augment, task.special, $"{row.TaskId} 스페셜");
                Assert.AreEqual(row.Role == HomeTaskRole.Unlock, task.unlockNext, $"{row.TaskId} 다음 마을");
                CollectionAssert.AreEquivalent(row.Requires, task.requires ?? new List<string>(), $"{row.TaskId} 선행 과제");
            }
        }

        [Test]
        public void AugmentCount_MatchesSpecialThresholds_AndAllPrecedeUnlock()
        {
            foreach (var vid in new[] { "V01", "V02" })
            {
                var rows = _homes.GetVillage(vid);
                var village = _db.GetVillage(vid);
                int thresholds = village.AugmentThresholds.Count(t => t.Kind == AugmentTriggerKind.SpecialRepair);
                var augments = rows.Where(r => r.Role == HomeTaskRole.Augment).ToList();
                Assert.AreEqual(thresholds, augments.Count, $"{vid}: special:n 수 = 증강 건물 수");

                var unlock = _homes.UnlockTask(vid);
                Assert.IsNotNull(unlock, vid);
                var ancestors = new HashSet<string>();
                var stack = new Stack<string>(unlock.Requires);
                while (stack.Count > 0)
                {
                    var id = stack.Pop();
                    if (!ancestors.Add(id)) continue;
                    foreach (var r in _homes.Get(vid, id).Requires) stack.Push(r);
                }
                foreach (var a in augments)
                    Assert.IsTrue(ancestors.Contains(a.TaskId), $"{vid} 증강 {a.TaskId} 은 해금 건물 {unlock.TaskId} 보다 먼저");
                Assert.AreEqual(rows.Count - 1, ancestors.Count, $"{vid}: 해금 건물 전에 모든 과제를 고친다");
            }
        }

        [Test]
        public void OpenTasks_FollowRequiresGraph()
        {
            var home = _layout.GetHome("V01");
            var start = LobbyQuestLayer.OpenTasks(home, new HashSet<string>(), _layout.maxQuestBubbles);
            CollectionAssert.AreEquivalent(new[] { "roof" }, start.Select(t => t.taskId).ToArray(), "처음엔 지붕만");
            var next = LobbyQuestLayer.OpenTasks(home, new HashSet<string> { "roof" }, _layout.maxQuestBubbles);
            CollectionAssert.AreEquivalent(new[] { "crates", "plaza" }, next.Select(t => t.taskId).ToArray(), "지붕 뒤 상자·광장");
        }
    }
}
