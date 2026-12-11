using System.Collections.Generic;
using CatMergeTown.Data;
using CatMergeTown.Lobby;
using CatMergeTown.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Tests
{
    /// <summary>12-11 마을 활기 (PD 요청): 복구할수록 갈매기·배·방문객·연기가 늘고, 섬 위 것들을 터치하면 반응한다.</summary>
    public partial class LobbyTests
    {
        [Test]
        public void LifeFor_GrowsWithRestoredTasks()
        {
            var none = LobbyScreenView.LifeFor(new HashSet<string>(), 10);
            Assert.AreEqual(0, none.Gulls, "아무것도 안 고치면 조용하다");
            Assert.IsFalse(none.BoatSails);
            Assert.AreEqual(0f, none.ResidentWander);

            var some = LobbyScreenView.LifeFor(new HashSet<string> { "boat", "pier", "roof", "hall" }, 10);
            Assert.AreEqual(2, some.Gulls, "4개 고치면 갈매기 2");
            Assert.IsTrue(some.BoatSails, "배를 고치면 바다로 나간다");
            Assert.AreEqual(2, some.VisitorsMax);
            Assert.IsTrue(some.FishJump, "부두를 고치면 물고기");
            Assert.AreEqual(2, some.Smokes, "고친 집 굴뚝 연기");

            var all = LobbyScreenView.LifeFor(new HashSet<string> { "boat", "pier", "roof", "hall", "carp", "moka", "capt", "plaza", "crates", "garden" }, 10);
            Assert.AreEqual(3, all.Gulls);
            Assert.AreEqual(3, all.VisitorsMax);
            Assert.Greater(all.ResidentWander, some.ResidentWander, "많이 고칠수록 주민이 더 거닌다");
        }

        [Test]
        public void JumpHeight_IsShortHop()
        {
            Assert.AreEqual(0f, LobbyScreenView.JumpHeight(-0.1f));
            Assert.AreEqual(0.35f, LobbyScreenView.JumpHeight(0.25f), 1e-4f);
            Assert.AreEqual(0f, LobbyScreenView.JumpHeight(0.6f));
        }

        [Test]
        public void RestoredVillage_HasGullsVisitors_AndTapsReact()
        {
            var prevStore = HomeProgress.Store;
            HomeProgress.Store = new MemoryHomeProgressStore();
            try
            {
                var art = new LobbyLayout.VillageArt { villageId = Village1, mapPosition = new Vector2(0.5f, 0.5f), width = 0.4f, aspect = 1f };
                art.stages.Add(NewFrame("stage0"));
                art.objects.Add(new LobbyLayout.VillageObjectArt { taskId = "boat", broken = NewFrame("boat0"), repaired = NewFrame("boat1"), rect = Rect.MinMaxRect(0.57f, 0.1f, 0.68f, 0.27f) });
                art.objects.Add(new LobbyLayout.VillageObjectArt { taskId = "pier", broken = NewFrame("pier0"), repaired = NewFrame("pier1"), rect = Rect.MinMaxRect(0.43f, 0.07f, 0.53f, 0.26f) });
                art.objects.Add(new LobbyLayout.VillageObjectArt { taskId = "roof", broken = NewFrame("roof0"), repaired = NewFrame("roof1"), rect = Rect.MinMaxRect(0.2f, 0.57f, 0.76f, 0.88f) });
                _layout.villageArts.Add(art);
                var home = new LobbyLayout.VillageHome { villageId = Village1 };
                foreach (var id in new[] { "boat", "pier", "roof" }) home.tasks.Add(new LobbyLayout.HomeTask { taskId = id, title = id, cost = 5 });
                _layout.homes.Add(home);
                _layout.residents.Add(new LobbyLayout.Resident { npcId = "N01", villageId = Village1, mapPosition = new Vector2(0.45f, 0.6f), frames = new List<Sprite> { NewFrame("n01") } });
                _layout.residents.Add(new LobbyLayout.Resident { npcId = "N05", villageId = Village2, mapPosition = new Vector2(0.9f, 0.9f), frames = new List<Sprite> { NewFrame("n05") } });
                foreach (var id in new[] { "boat", "pier", "roof" }) HomeProgress.MarkDone(Village1, id);

                var s = Launch(new MemorySaveStorage());
                CompleteVillage(s, Village1);
                var lobby = s.Lobby;
                lobby.RefreshVillageArts();
                lobby.TickLifeForTest(1f);
                Assert.AreEqual(1, lobby.GullCount, "3개 고치면 갈매기 1");

                lobby.SpawnVisitorsForTest(1, 2f);
                Assert.AreEqual(1, lobby.VisitorCount, "배가 다른 마을 동물을 데려온다");
                Assert.IsNotNull(lobby.StandeeLayer.Find("Visitor_N05"), "아직 안 연 마을(V02) 주민이 손님");

                var roof = lobby.GetVillageObject(Village1, "roof");
                Assert.IsTrue(roof.GetComponent<Image>().raycastTarget, "고친 건물은 터치를 받는다");
                Assert.IsTrue(lobby.TapLifeForTest("Resident_N01"), "주민 터치");
                Assert.AreEqual(1, lobby.SpeechCount, "주민이 한마디 한다");
                Assert.IsTrue(lobby.TapLifeForTest("VillageObj_roof"), "건물 터치");
                lobby.TickLifeForTest(3f);
                Assert.AreEqual(0, lobby.SpeechCount, "말풍선은 잠깐 뒤 사라진다");
            }
            finally { HomeProgress.Store = prevStore; }
        }
    }
}
