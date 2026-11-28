using System.Collections.Generic;
using CatMergeTown.UI;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 완료 기준: 1080×1920, 1080×2400, 1242×2688 에서 UI 루트가 안전 영역 밖으로 나가지 않는다.
    /// Game 뷰는 노치가 없어 safeArea = 전체 화면이므로, 노치·홈 인디케이터가 있는 안전 영역도 함께 검사한다.
    /// </summary>
    public class SafeAreaTests
    {
        private const float Tolerance = 0.01f;

        public static IEnumerable<TestCaseData> Cases()
        {
            // 노치 없는 Game 뷰 (safeArea = 전체 화면)
            yield return new TestCaseData(new Vector2(1080, 1920), new Rect(0, 0, 1080, 1920)).SetName("1080x1920_Full");
            yield return new TestCaseData(new Vector2(1080, 2400), new Rect(0, 0, 1080, 2400)).SetName("1080x2400_Full");
            yield return new TestCaseData(new Vector2(1242, 2688), new Rect(0, 0, 1242, 2688)).SetName("1242x2688_Full");

            // 노치·하단 바가 있는 기기를 흉내 낸 안전 영역
            yield return new TestCaseData(new Vector2(1080, 2400), new Rect(0, 0, 1080, 2310)).SetName("1080x2400_TopCutout");
            yield return new TestCaseData(new Vector2(1242, 2688), new Rect(0, 102, 1242, 2454)).SetName("1242x2688_Notch");
            yield return new TestCaseData(new Vector2(1080, 1920), new Rect(0, 48, 1080, 1800)).SetName("1080x1920_Bars");
        }

        [TestCaseSource(nameof(Cases))]
        public void UIRoot_StaysInsideSafeArea(Vector2 screen, Rect safeArea)
        {
            // 화면 전체 크기의 부모(Canvas 역할) 아래에 UI 루트를 둔다.
            var parentGo = new GameObject("ScreenParent", typeof(RectTransform));
            var childGo = new GameObject("SafeAreaRoot", typeof(RectTransform));
            try
            {
                var parent = parentGo.GetComponent<RectTransform>();
                parent.pivot = Vector2.zero;
                parent.anchorMin = parent.anchorMax = Vector2.zero;
                parent.sizeDelta = screen;
                parent.anchoredPosition = Vector2.zero;

                var child = childGo.GetComponent<RectTransform>();
                child.SetParent(parent, false);

                SafeAreaMath.Apply(child, safeArea, screen);

                // 부모 좌하단 = (0,0) 이므로 자식 rect 를 부모 좌표로 바꾸면 화면 픽셀 좌표가 된다.
                Rect r = child.rect;
                Vector2 pos = (Vector2)child.localPosition;
                float xMin = pos.x + r.xMin, xMax = pos.x + r.xMax;
                float yMin = pos.y + r.yMin, yMax = pos.y + r.yMax;

                Assert.GreaterOrEqual(xMin, safeArea.xMin - Tolerance, "왼쪽이 안전 영역 밖");
                Assert.GreaterOrEqual(yMin, safeArea.yMin - Tolerance, "아래가 안전 영역 밖");
                Assert.LessOrEqual(xMax, safeArea.xMax + Tolerance, "오른쪽이 안전 영역 밖");
                Assert.LessOrEqual(yMax, safeArea.yMax + Tolerance, "위가 안전 영역 밖");

                // 안전 영역을 꽉 채우는지도 확인 (너무 작아지지 않음)
                Assert.AreEqual(safeArea.width, r.width, Tolerance);
                Assert.AreEqual(safeArea.height, r.height, Tolerance);
            }
            finally
            {
                Object.DestroyImmediate(childGo);
                Object.DestroyImmediate(parentGo);
            }
        }

        [Test]
        public void ComputeAnchors_ClampsSafeAreaOutsideScreen()
        {
            SafeAreaMath.ComputeAnchors(new Rect(-50, -50, 1300, 2800), new Vector2(1242, 2688), out var min, out var max);
            Assert.AreEqual(Vector2.zero, min);
            Assert.AreEqual(Vector2.one, max);
        }

        [Test]
        public void ComputeAnchors_InvalidInput_FallsBackToFullScreen()
        {
            SafeAreaMath.ComputeAnchors(new Rect(0, 0, 0, 0), new Vector2(1080, 1920), out var min, out var max);
            Assert.AreEqual(Vector2.zero, min);
            Assert.AreEqual(Vector2.one, max);

            SafeAreaMath.ComputeAnchors(new Rect(0, 0, 100, 100), Vector2.zero, out min, out max);
            Assert.AreEqual(Vector2.zero, min);
            Assert.AreEqual(Vector2.one, max);
        }
    }
}
