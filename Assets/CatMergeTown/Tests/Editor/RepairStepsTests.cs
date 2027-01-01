using System.Linq;
using CatMergeTown.Data;
using CatMergeTown.Lobby;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>12-14: 건물 한 채를 3번(치우기 → 고치기 → 꾸미기)에 나눠 고친다.</summary>
    public class RepairStepsTests
    {
        private IHomeProgressStore _old;

        [SetUp]
        public void SetUp()
        {
            _old = HomeProgress.Store;
            HomeProgress.Store = new MemoryHomeProgressStore();
        }

        [TearDown]
        public void TearDown() => HomeProgress.Store = _old;

        [Test]
        public void StepCosts_AddUpToTotal_AndGrow()
        {
            for (int total = 3; total <= 6000; total++)
            {
                int a = RepairSteps.Cost(total, 0), b = RepairSteps.Cost(total, 1), c = RepairSteps.Cost(total, 2);
                Assert.AreEqual(total, a + b + c, $"총비용 {total}");
                Assert.IsTrue(a >= 1 && b >= 1 && c >= 1, $"총비용 {total}: 공짜 단계 없음");
                if (total >= 20) Assert.IsTrue(a <= b && b <= c, $"총비용 {total}: 갈수록 비싸다 ({a}/{b}/{c})");
            }
        }

        [Test]
        public void MarkStep_OnlyThirdStepCompletes()
        {
            int doneEvents = 0;
            void OnDone(string v, string t) => doneEvents++;
            HomeProgress.TaskDone += OnDone;
            try
            {
                Assert.IsFalse(HomeProgress.AnyProgress("V01"));
                Assert.IsFalse(HomeProgress.MarkStep("V01", "roof"));
                Assert.AreEqual(1, HomeProgress.StepsDone("V01", "roof"));
                Assert.IsTrue(HomeProgress.AnyProgress("V01"), "첫 복구 안내는 한 단계만 해도 끝");
                Assert.IsFalse(HomeProgress.MarkStep("V01", "roof"));
                Assert.AreEqual(2, HomeProgress.StepsDone("V01", "roof"));
                CollectionAssert.IsEmpty(HomeProgress.Done("V01"), "고치는 중인 집은 다 고친 목록에 없다 (주민·생산기 없음)");
                Assert.AreEqual(0, doneEvents);
                Assert.IsTrue(HomeProgress.MarkStep("V01", "roof"), "세 번째에 다 고침");
                Assert.IsTrue(HomeProgress.IsDone("V01", "roof"));
                Assert.AreEqual(1, doneEvents);
                Assert.IsFalse(HomeProgress.MarkStep("V01", "roof"), "다 고친 집은 더 못 고친다");
                CollectionAssert.AreEquivalent(new[] { "roof" }, HomeProgress.Store.Load("V01").ToArray(), "중간 기록은 남지 않는다");
            }
            finally { HomeProgress.TaskDone -= OnDone; }
        }

        [TestCase("V01", "roof", HomeTaskRole.None, 15)]
        [TestCase("V01", "crates", HomeTaskRole.None, 5)]
        [TestCase("V02", "apple", HomeTaskRole.None, 5)]
        [TestCase("V01", "hall", HomeTaskRole.Chest, 0)]
        [TestCase("V01", "capt", HomeTaskRole.Unlock, 0)]
        public void CompletionEnergy_OnlyOrdinaryBuildings(string vid, string id, HomeTaskRole role, int amount)
        {
            var row = new HomeTaskRow { VillageId = vid, TaskId = id, Role = role };
            Assert.AreEqual(amount, row.CompletionEnergy);
            var config = ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                var service = new CatMergeTown.Energy.EnergyService(config, () => 0,
                    new CatMergeTown.Energy.MemoryEnergyStateStore());
                int initial = service.Current;
                for (int step = 0; step < 4; step++)
                    if (HomeProgress.MarkStep(vid, id)) service.Grant(row.CompletionEnergy);
                Assert.AreEqual(initial + amount, service.Current, "Only new full completion, never a partial or repeated repair");
            }
            finally { Object.DestroyImmediate(config); }
        }

        [Test]
        public void StepsOfOneBuilding_DoNotTouchOthers()
        {
            HomeProgress.MarkStep("V01", "roof");
            HomeProgress.MarkStep("V01", "roof");
            HomeProgress.MarkStep("V01", "crates");
            HomeProgress.MarkDone("V01", "plaza");
            Assert.AreEqual(2, HomeProgress.StepsDone("V01", "roof"));
            Assert.AreEqual(1, HomeProgress.StepsDone("V01", "crates"));
            Assert.AreEqual(3, HomeProgress.StepsDone("V01", "plaza"));
            Assert.AreEqual(0, HomeProgress.StepsDone("V02", "roof"));
            CollectionAssert.AreEquivalent(new[] { "plaza" }, HomeProgress.Done("V01").ToArray());
        }

        [Test]
        public void OldSave_DoneBuildings_StayDone()
        {
            const string vid = "V_STEP_TEST";
            string key = PlayerPrefsHomeProgressStore.Key(vid);
            HomeProgress.Store = new PlayerPrefsHomeProgressStore();
            try
            {
                PlayerPrefs.SetString(key, "roof,crates"); // 12-14 앞 저장본
                Assert.AreEqual(RepairSteps.Count, HomeProgress.StepsDone(vid, "roof"));
                Assert.AreEqual(2, HomeProgress.Done(vid).Count);
                HomeProgress.MarkStep(vid, "plaza");
                Assert.AreEqual(1, HomeProgress.StepsDone(vid, "plaza"), "기기에 저장된다");
                Assert.AreEqual(2, HomeProgress.Done(vid).Count);
            }
            finally { PlayerPrefs.DeleteKey(key); }
        }

        [Test]
        public void ShippedFirstStep_Is3Gold_AndBakeryLookChangesEachStep()
        {
            var layout = AssetDatabase.LoadAssetAtPath<LobbyLayout>("Assets/CatMergeTown/Data/LobbyLayout.asset");
            var roof = layout.GetHome("V01").tasks.First(t => t.taskId == "roof");
            Assert.AreEqual(10, roof.cost, "First order funds the whole bakery");
            Assert.AreEqual(3, LobbyQuestLayer.StepCost("V01", roof), "First clean-up now costs 3 gold");
            for (int s = 0; s < RepairSteps.Count; s++)
            {
                Assert.AreEqual(RepairSteps.Cost(roof.cost, s), LobbyQuestLayer.StepCost("V01", roof));
                HomeProgress.MarkStep("V01", "roof");
            }
            Assert.AreEqual(0, LobbyQuestLayer.StepCost("V01", roof), "다 고치면 낼 것이 없다");
            Assert.AreNotEqual(LobbyScreenView.StepTint(0), LobbyScreenView.StepTint(1), "치우면 밝아진다");
            Assert.AreNotEqual(LobbyScreenView.StepTint(2), LobbyScreenView.StepTint(3), "꾸미면 밝아진다");
            Assert.AreEqual(Color.white, LobbyScreenView.StepTint(3));
        }
    }
}
