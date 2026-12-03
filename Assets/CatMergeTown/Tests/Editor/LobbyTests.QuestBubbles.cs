using CatMergeTown.Lobby;
using CatMergeTown.Save;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-03 폰 깜빡임: 섬 지도 "복구하기" 말풍선은 지도와 다른 자체 캔버스에 있고, 말풍선 자체는 크기가 변하지 않는다 (코인만 정수 단위로 튄다).
    /// </summary>
    public partial class LobbyTests
    {
        [Test]
        public void IslandHome_QuestBubbles_LiveInOwnCanvas_OverMap()
        {
            var s = Launch(new MemorySaveStorage());
            if (_layout.GetHome(Village1) == null)
            {
                var home = new LobbyLayout.VillageHome { villageId = Village1 };
                home.tasks.Add(new LobbyLayout.HomeTask { taskId = TestTaskId, title = "집터", cost = 5, mapPosition = Pin1 });
                _layout.homes.Add(home);
            }
            var quest = OpenIslandHome(s, NotchSafeArea);

            var layer = quest.BubbleLayer;
            Assert.IsNotNull(layer, "말풍선 층");
            Assert.AreSame(s.Lobby.MapRect, layer.parent, "지도 내용 아래 (같은 좌표)");
            Assert.IsNotNull(layer.GetComponent<Canvas>(), "자체 캔버스: 말풍선이 움직여도 지도 캔버스를 다시 만들지 않는다");
            Assert.IsNotNull(layer.GetComponent<UnityEngine.UI.GraphicRaycaster>(), "말풍선 버튼이 눌린다");
            Assert.AreEqual(layer.parent.childCount - 1, layer.GetSiblingIndex(), "지도 그림·주민 위");
            var bubble = layer.Find("Quest_" + TestTaskId);
            Assert.IsNotNull(bubble, "퀘스트 말풍선이 층 안에 있다");
            Assert.AreEqual(Vector3.one, bubble.localScale, "말풍선 자체는 크기가 변하지 않는다");
        }

        [Test]
        public void QuestTitle_StaysOnScreen_NearEdges()
        {
            Assert.AreEqual(0f, LobbyQuestLayer.TitleShift(0f, 140f, 540f), "가운데는 그대로");
            Assert.AreEqual(112f, LobbyQuestLayer.TitleShift(-500f, 140f, 540f), "왼쪽 끝이면 오른쪽으로");
            Assert.AreEqual(-112f, LobbyQuestLayer.TitleShift(500f, 140f, 540f));
            Assert.AreEqual(0f, LobbyQuestLayer.TitleShift(-700f, 140f, 540f), "화면 밖 말풍선은 건드리지 않는다");
        }

        [Test]
        public void HomeHint_CanRestoreAny_FollowsCheapestOpenTask()
        {
            const string vid = "V_HINT_TEST";
            var layout = ScriptableObject.CreateInstance<LobbyLayout>();
            try
            {
                PlayerPrefs.DeleteKey("cmt.home." + vid);
                var home = new LobbyLayout.VillageHome { villageId = vid };
                home.tasks.Add(new LobbyLayout.HomeTask { taskId = "a", cost = 20 });
                home.tasks.Add(new LobbyLayout.HomeTask { taskId = "b", cost = 8 });
                layout.homes.Add(home);
                layout.maxQuestBubbles = 1;
                Assert.IsFalse(LobbyQuestLayer.CanRestoreAny(layout, vid, 10), "아직 안 뜬 싼 과제는 세지 않는다");
                Assert.IsTrue(LobbyQuestLayer.CanRestoreAny(layout, vid, 20));
                PlayerPrefs.SetString("cmt.home." + vid, "a,b");
                Assert.IsFalse(LobbyQuestLayer.CanRestoreAny(layout, vid, 999), "다 고쳤으면 알리지 않는다");
                Assert.IsFalse(LobbyQuestLayer.CanRestoreAny(layout, "V99", 999), "과제 없는 마을");
            }
            finally
            {
                PlayerPrefs.DeleteKey("cmt.home." + vid);
                Object.DestroyImmediate(layout);
            }
        }

        [Test]
        public void QuestCoinHop_IsWholeUnits_AndMostlyStill()
        {
            int still = 0, n = 0;
            for (float t = 0f; t < LobbyQuestLayer.CoinHopPeriod; t += 0.01f, n++)
            {
                float y = LobbyQuestLayer.CoinHopOffset(t, 0);
                Assert.AreEqual(Mathf.Round(y), y, "정수 단위 (글자·그림이 떨리지 않게)");
                Assert.That(y, Is.InRange(0f, LobbyQuestLayer.CoinHopHeight));
                if (y == 0f) still++;
            }
            Assert.Greater(still, n / 2, "대부분은 가만히 있다");
        }
    }
}
