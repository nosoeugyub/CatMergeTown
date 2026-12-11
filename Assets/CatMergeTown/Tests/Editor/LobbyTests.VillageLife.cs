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
            Assert.IsTrue(some.GullSits, "부두를 고치면 갈매기가 앉아 쉰다");
            Assert.AreEqual(0, some.Butterflies, "꽃밭을 안 고쳤으면 나비 없음");

            var all = LobbyScreenView.LifeFor(new HashSet<string> { "boat", "pier", "roof", "hall", "carp", "moka", "capt", "plaza", "crates", "garden" }, 10);
            Assert.AreEqual(3, all.Gulls);
            Assert.AreEqual(3, all.VisitorsMax);
            Assert.Greater(all.ResidentWander, some.ResidentWander, "많이 고칠수록 주민이 더 거닌다");
            Assert.AreEqual(3, all.Butterflies, "꽃밭을 고치면 나비 (다 고치면 3)");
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
                art.objects.Add(new LobbyLayout.VillageObjectArt { taskId = "garden", broken = NewFrame("garden0"), repaired = NewFrame("garden1"), rect = Rect.MinMaxRect(0.1f, 0.3f, 0.3f, 0.45f) });
                _layout.villageArts.Add(art);
                var home = new LobbyLayout.VillageHome { villageId = Village1 };
                foreach (var id in new[] { "boat", "pier", "roof", "garden" }) home.tasks.Add(new LobbyLayout.HomeTask { taskId = id, title = id, cost = 5 });
                _layout.homes.Add(home);
                _layout.residents.Add(new LobbyLayout.Resident { npcId = "N01", villageId = Village1, mapPosition = new Vector2(0.45f, 0.6f), frames = new List<Sprite> { NewFrame("n01") } });
                _layout.residents.Add(new LobbyLayout.Resident { npcId = "N05", villageId = Village2, mapPosition = new Vector2(0.9f, 0.9f), frames = new List<Sprite> { NewFrame("n05") } });
                foreach (var id in new[] { "boat", "pier", "roof", "garden" }) HomeProgress.MarkDone(Village1, id);

                var s = Launch(new MemorySaveStorage());
                CompleteVillage(s, Village1);
                var lobby = s.Lobby;
                lobby.RefreshVillageArts();
                lobby.TickLifeForTest(1f);
                Assert.AreEqual(2, lobby.GullCount, "4개 고치면 갈매기 2");
                Assert.AreEqual(2, lobby.ButterflyCount, "고친 꽃밭 위 나비 (Art/Effects/fx_butterfly)");
                Assert.AreEqual(1, lobby.SitGullCount, "고친 부두에 앉은 갈매기 (Art/Effects/fx_gull_sit)");
                Assert.IsTrue(lobby.TapLifeForTest("GullSit"), "앉은 갈매기 터치");
                Assert.AreEqual(0, lobby.SitGullCount, "터치하면 날아간다");
                Assert.IsTrue(lobby.TapLifeForTest("Butterfly"), "나비 터치");

                lobby.SpawnVisitorsForTest(1, 2f);
                Assert.AreEqual(1, lobby.VisitorCount, "배가 다른 마을 동물을 데려온다");
                Assert.IsNotNull(lobby.StandeeLayer.Find("Visitor_N05"), "아직 안 연 마을(V02) 주민이 손님");
                Assert.IsNotNull(CatMergeTown.AssetLoading.AddressableAssetStore.Find<Sprite>("walk_N05_07"), "손님 걷기 8장 (Art/Characters/Anim/N05/walk_N05_*)");

                var roof = lobby.GetVillageObject(Village1, "roof");
                Assert.IsTrue(roof.GetComponent<Image>().raycastTarget, "고친 건물은 터치를 받는다");
                Assert.IsTrue(lobby.TapLifeForTest("Resident_N01"), "주민 터치");
                Assert.AreEqual(1, lobby.SpeechCount, "주민이 한마디 한다");
                var speech = lobby.GetComponentsInChildren<RectTransform>(true);
                Assert.IsTrue(System.Array.Exists(speech, r => r.name == "BubbleL" && r.GetComponent<Image>().sprite != null), "말풍선은 ui_bubble_speech 그림 (꼬리 모양 유지용 두 쪽)");
                Assert.IsTrue(lobby.TapLifeForTest("VillageObj_roof"), "건물 터치");
                lobby.TickLifeForTest(3f);
                Assert.AreEqual(0, lobby.SpeechCount, "말풍선은 잠깐 뒤 사라진다");
            }
            finally { HomeProgress.Store = prevStore; }
        }
    }
}
