using CatMergeTown.Lobby;
using CatMergeTown.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-11 마을 화면 폴리싱 1주차 (Docs/폴리싱목록_12-11_마을화면_가십하버벤치.md 2-1·2-2·2-3·2-4·2-6·3-3).
    /// </summary>
    public partial class LobbyTests
    {
        [Test]
        public void IslandResidents_SortByFoot_WithShadow_AndFrontIsBigger()
        {
            _layout.residentSizeFactor = 0.6f;
            _layout.residentDepthScale = 0.3f;
            var art = new LobbyLayout.VillageArt { villageId = Village1, mapPosition = new Vector2(0.5f, 0.5f), width = 0.4f, aspect = 1f };
            art.stages.Add(NewFrame("stage0"));
            _layout.villageArts.Add(art);
            // 위쪽(멀리) N01, 아래쪽(가까이) N02 — 데이터 순서는 앞이 먼저
            _layout.residents.Add(new LobbyLayout.Resident { npcId = "N02", villageId = Village1, mapPosition = new Vector2(0.5f, 0.32f), sprite = NewFrame("front") });
            _layout.residents.Add(new LobbyLayout.Resident { npcId = "N01", villageId = Village1, mapPosition = new Vector2(0.5f, 0.68f), sprite = NewFrame("back") });

            var s = Launch(new MemorySaveStorage());
            CompleteVillage(s, Village1);
            var layer = s.Lobby.StandeeLayer;
            var back = layer.Find("Resident_N01");
            var front = layer.Find("Resident_N02");
            Assert.Less(back.GetSiblingIndex(), front.GetSiblingIndex(), "위쪽(먼) 주민을 먼저 그려 아래쪽(가까운) 주민이 앞에 겹친다");

            var shadow = layer.Find("Resident_N02_Shadow");
            Assert.IsNotNull(shadow, "발밑 그림자");
            Assert.AreEqual(front.GetSiblingIndex() - 1, shadow.GetSiblingIndex(), "그림자는 주인 바로 뒤");
            Assert.AreSame(LobbyScreenView.FootShadowSprite(), shadow.GetComponent<Image>().sprite);

            var f = s.Lobby.StandeeSizeAndDepth("Resident_N02");
            var b = s.Lobby.StandeeSizeAndDepth("Resident_N01");
            Assert.Greater(f.z, 1f, "앞쪽은 1보다 크게");
            Assert.Less(b.z, 1f, "뒤쪽은 1보다 작게");
            Assert.AreEqual(1f + 0.3f * (0.5f - 0.05f), f.z, 1e-3f, "그림 아래에서 5% = 1+d(0.5-0.05)");
        }

        [Test]
        public void DepthScale_FrontBigger_BackSmaller()
        {
            Assert.AreEqual(1.15f, LobbyScreenView.DepthScale(0f, 0.3f), 1e-4f);
            Assert.AreEqual(1f, LobbyScreenView.DepthScale(0.5f, 0.3f), 1e-4f);
            Assert.AreEqual(0.85f, LobbyScreenView.DepthScale(1f, 0.3f), 1e-4f);
            Assert.AreEqual(1f, LobbyScreenView.DepthScale(0.2f, 0f), 1e-4f, "0 이면 원근 없음");
        }

        [Test]
        public void RepairPulse_StaysBetweenLowAndOne()
        {
            Assert.AreEqual(1f, LobbyScreenView.RepairPulse(0f), 1e-4f);
            Assert.AreEqual(LobbyScreenView.RepairPulseLow, LobbyScreenView.RepairPulse(LobbyScreenView.RepairPulsePeriod * 0.5f), 1e-4f);
            for (float t = 0f; t < 4f; t += 0.13f)
            {
                float v = LobbyScreenView.RepairPulse(t);
                Assert.GreaterOrEqual(v, LobbyScreenView.RepairPulseLow - 1e-4f);
                Assert.LessOrEqual(v, 1f + 1e-4f);
            }
        }

        [Test]
        public void QuestBubble_IsSmallHammerBadge_AndHighlightsBuildingWhenAffordable()
        {
            var s = Launch(new MemorySaveStorage());
            if (_layout.GetHome(Village1) == null)
            {
                var home = new LobbyLayout.VillageHome { villageId = Village1 };
                home.tasks.Add(new LobbyLayout.HomeTask { taskId = TestTaskId, title = "집터", cost = 5, mapPosition = Pin1 });
                _layout.homes.Add(home);
            }
            var quest = OpenIslandHome(s, NotchSafeArea);
            var task = _layout.GetHome(Village1).tasks[0];
            var bubble = quest.BubbleOf(task.taskId);
            Assert.IsNotNull(bubble);
            Assert.AreEqual(new Vector2(LobbyQuestLayer.BubbleSize, LobbyQuestLayer.BubbleSize), bubble.sizeDelta, "작은 배지 (예전 140x124 패널)");
            Assert.AreSame(CatMergeTown.Board.BoardBadgeIcons.Hammer(), bubble.Find("Badge").GetComponent<Image>().sprite, "망치 배지");
            Assert.IsNotNull(bubble.Find("Title/Text"), "이름은 어두운 이름표 안");

            var gold = s.Boot.Screen.Gold;
            if (gold.Amount >= task.cost) gold.TrySpend(gold.Amount);
            Assert.IsFalse(s.Lobby.IsRepairHighlighted(Village1, task.taskId), "골드가 모자라면 펄스 없음");
            gold.Add(task.cost);
            Assert.IsTrue(s.Lobby.IsRepairHighlighted(Village1, task.taskId), "고칠 수 있으면 건물 밝기 펄스");
        }
    }
}
