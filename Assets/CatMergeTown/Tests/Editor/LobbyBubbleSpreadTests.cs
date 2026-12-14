using System.Collections.Generic;
using CatMergeTown.Lobby;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>12-14 성엽님: 마을 수리 팻말 두 개가 겹친다 → 모든 마을에서 팻말끼리 간격을 띄운다.</summary>
    public class LobbyBubbleSpreadTests
    {
        private const float W = 284f, H = 168f; // 카드 최소 너비(CardRowWidth + 패딩)·높이(들림 + 카드)

        private static void AssertNoOverlap(IList<Rect> rects, Vector2[] off, float gap)
        {
            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                {
                    var a = new Rect(rects[i].position + off[i], rects[i].size);
                    var b = new Rect(rects[j].position + off[j], rects[j].size);
                    bool apart = a.xMax + gap - 0.5f <= b.xMin || b.xMax + gap - 0.5f <= a.xMin
                              || a.yMax + gap - 0.5f <= b.yMin || b.yMax + gap - 0.5f <= a.yMin;
                    Assert.IsTrue(apart, $"{i}·{j} 겹침: {a} / {b}");
                }
        }

        [Test]
        public void TwoBubblesSideBySide_ArePushedApart_KeepingOrder()
        {
            // 스크린샷: "빵 상자 정리"(왼쪽)와 "광장 잔해 치우기"(오른쪽)가 반쯤 겹친 자리
            var rects = new List<Rect> { new Rect(300, 1000, W, H), new Rect(450, 1010, 330, H) };
            var off = LobbyQuestLayer.Spread(rects, LobbyQuestLayer.BubbleGap);
            AssertNoOverlap(rects, off, LobbyQuestLayer.BubbleGap);
            Assert.Less(rects[0].x + off[0].x, rects[1].x + off[1].x, "왼쪽 팻말은 계속 왼쪽");
        }

        [Test]
        public void SameSpot_AndCrowdedCluster_AllSeparated()
        {
            var rnd = new System.Random(14);
            for (int round = 0; round < 30; round++)
            {
                var rects = new List<Rect>();
                int n = 2 + round % 4; // 마을당 한 번에 최대 3~5개
                for (int i = 0; i < n; i++)
                    rects.Add(new Rect(500 + rnd.Next(-120, 120), 900 + rnd.Next(-80, 80), W + rnd.Next(0, 60), H));
                if (round == 0) rects[1] = rects[0]; // 완전히 같은 자리
                var off = LobbyQuestLayer.Spread(rects, LobbyQuestLayer.BubbleGap, 200);
                AssertNoOverlap(rects, off, LobbyQuestLayer.BubbleGap);
            }
        }

        [Test]
        public void FarApartBubbles_DoNotMove()
        {
            var rects = new List<Rect> { new Rect(0, 0, W, H), new Rect(800, 0, W, H) };
            var off = LobbyQuestLayer.Spread(rects, LobbyQuestLayer.BubbleGap);
            Assert.AreEqual(Vector2.zero, off[0]);
            Assert.AreEqual(Vector2.zero, off[1]);
        }
    }
}
