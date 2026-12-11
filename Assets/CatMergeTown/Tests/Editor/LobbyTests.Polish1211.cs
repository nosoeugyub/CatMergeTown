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
            Assert.AreEqual(LobbyQuestLayer.CardLift + LobbyQuestLayer.CardHeight, bubble.sizeDelta.y, 0.01f, "카드 + 꼬리 높이");
            Assert.LessOrEqual(bubble.sizeDelta.x, LobbyQuestLayer.CardMaxTitleWidth + LobbyQuestLayer.CardPad * 2f + 0.01f, "건물을 덜 가리게 좁게");
            // 12-11 아트 A09: 받은 말풍선 카드 하나 안에 [망치][코인 알약] + 제목
            Assert.AreSame(CatMergeTown.Board.BoardBadgeIcons.Hammer(), bubble.Find("Card/Badge").GetComponent<Image>().sprite, "망치 배지");
            Assert.IsNotNull(bubble.Find("Card/Pill/Cost"), "비용 알약은 카드 안");
            Assert.IsNotNull(bubble.Find("Card/Title/Text"), "제목은 카드 안 한 줄");

            var gold = s.Boot.Screen.Gold;
            if (gold.Amount >= task.cost) gold.TrySpend(gold.Amount);
            Assert.IsFalse(s.Lobby.IsRepairHighlighted(Village1, task.taskId), "골드가 모자라면 펄스 없음");
            gold.Add(task.cost);
            Assert.IsTrue(s.Lobby.IsRepairHighlighted(Village1, task.taskId), "고칠 수 있으면 건물 밝기 펄스");
        }

        [Test]
        public void SortKey_ResidentOnFrontGroundOfBuilding_IsDrawnInFront()
        {
            // 건물 그림 칸: 가로 0.2~0.6, 세로 0.5~0.8 (아래 끝 가운데 x=0.4 가 바닥 앞 꼭짓점)
            var house = new[] { Rect.MinMaxRect(0.2f, 0.5f, 0.6f, 0.8f) };
            // 앞 꼭짓점 옆 땅(세모 안): 아래 끝보다 위지만 건물 앞에 선다
            float side = LobbyScreenView.SortKey(new Vector2(0.28f, 0.53f), house);
            Assert.Less(side, 0.5f, "바닥 앞 세모에 선 주민은 건물(아래 끝 0.5)보다 앞");
            // 건물 몸통 쪽(세모 위): 건물 뒤
            Assert.AreEqual(0.62f, LobbyScreenView.SortKey(new Vector2(0.4f, 0.62f), house), 1e-5f, "몸통 쪽은 발 y 그대로 → 건물 뒤");
            // 건물 칸 밖: 발 y 그대로
            Assert.AreEqual(0.53f, LobbyScreenView.SortKey(new Vector2(0.1f, 0.53f), house), 1e-5f);
        }

        [Test]
        public void V01Residents_StandingBesideBuildings_AreNotHiddenBehindThem()
        {
            // 12-11 성엽님 캡처: N01(빨간 지붕 집 앞)·N03(목수 집 앞)·N04(회관 앞)이 건물에 가려졌다. 실제 V01 배치 값.
            var roof = Rect.MinMaxRect(0.2029f, 0.5688f, 0.7571f, 0.8833f);
            var carp = Rect.MinMaxRect(0.6533f, 0.4653f, 0.9512f, 0.7378f);
            var hall = Rect.MinMaxRect(0.0016f, 0.4854f, 0.3005f, 0.7847f);
            var objs = new[] { roof, carp, hall };
            Assert.Less(LobbyScreenView.SortKey(new Vector2(0.3729f, 0.5931f), objs), roof.yMin, "N01 은 빨간 지붕 집 앞");
            Assert.Less(LobbyScreenView.SortKey(new Vector2(0.6907f, 0.5068f), objs), carp.yMin, "N03 은 목수 집 앞");
            Assert.Less(LobbyScreenView.SortKey(new Vector2(0.0714f, 0.5046f), objs), hall.yMin, "N04 는 회관 앞");
        }
    }
}
