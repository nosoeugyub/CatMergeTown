using System.IO;
using System.Linq;
using CatMergeTown.Editor;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-049 완료 기준 "배경 이미지가 4가지 비율 모두에서 빈 여백 없이 화면을 채운다 (스크린샷으로 확인)".
    /// 이 테스트를 돌리면 Assets/CatMergeTown/QA/LayoutScreenshots/{화면}_{비율}.png 가 만들어지고(결과물),
    /// 같은 그림에서 바탕 자홍색(빈 여백) 픽셀이 하나도 없는지 확인한다.
    /// 튜토리얼은 보드 화면 위에 얹히는 안내 층이라 덮개 검사에서 뺀다 (안전 영역·겹침은 ScreenAnchoringTests 가 본다).
    /// </summary>
    public class LayoutScreenshotTests
    {
        private static readonly string[] Screens =
        {
            "title", "lobby", "augment", "village_complete", "popup_energy", "popup_ad_confirm", "fake_ad", "tutorial", "opening_1",
        };

        [Test]
        public void GapPixels_CountsOnlyPureMagenta()
        {
            var pixels = new[]
            {
                new Color32(255, 0, 255, 255), // 빈 여백
                new Color32(140, 0, 140, 255), // 반투명 검은 덮개 아래 → 덮인 것
                new Color32(51, 217, 255, 255), // 안전 영역 선
                new Color32(255, 255, 255, 255),
            };
            Assert.AreEqual(1, CatMergeTownLayoutCapture.CountGapPixels(pixels));
        }

        [Test]
        public void SoftwareRenderer_DrawsSolidImageInsideItsRect_AndLeavesRestAsBackground()
        {
            var go = new GameObject("SwCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                var canvas = (RectTransform)go.transform;
                canvas.pivot = Vector2.zero;
                canvas.sizeDelta = new Vector2(100, 200);
                canvas.position = Vector3.zero;
                var child = new GameObject("Half", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                var rt = (RectTransform)child.transform;
                rt.SetParent(canvas, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = new Vector2(1f, 0.5f); // 아래 절반
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                child.GetComponent<UnityEngine.UI.Image>().color = Color.white;

                var magenta = new Color32(255, 0, 255, 255);
                var px = LayoutSoftwareRenderer.Render(canvas, new Vector2(100, 200), 50, 100, magenta);
                Assert.AreEqual(50 * 100, px.Length);
                Assert.AreEqual(50 * 50, CatMergeTownLayoutCapture.CountGapPixels(px), "위 절반만 바탕이 남는다");
                Assert.AreEqual(new Color32(255, 255, 255, 255), px[10 * 50 + 10]);
                Assert.AreEqual(magenta, px[90 * 50 + 10]);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Screenshots_AllScreensAllRatios_Saved_AndBackgroundsLeaveNoGap()
        {
            // 그래픽 장치가 없으면(-nographics, 봇 검증) LayoutSoftwareRenderer 로 그린다 → 어디서 돌려도 PNG 36장이 만들어진다.
            var files = CatMergeTownLayoutCapture.CaptureAll();
            var shots = CatMergeTownLayoutCapture.LastShots;

            var missing = (from ratio in LayoutRatio.All
                           from screen in Screens
                           where !shots.Any(x => x.Screen == screen && x.Ratio == ratio.Name)
                           select $"{screen}_{ratio.Name}").ToList();
            Assert.IsEmpty(missing, "못 찍은 화면 (콘솔의 '스크린샷 실패' 로그 참고):\n" + string.Join("\n", missing));

            foreach (var f in files) Assert.IsTrue(File.Exists(f), f);
            Assert.IsTrue(File.Exists(Path.Combine(Path.GetFullPath(CatMergeTownLayoutCapture.OutputFolder), CatMergeTownLayoutCapture.IndexFileName)),
                "스크린샷 목록(_index.md)");
            TestContext.WriteLine("[T-049] 스크린샷:\n" + string.Join("\n", shots));

            var gaps = shots.Where(x => CatMergeTownLayoutCapture.ScreenMustCover(x.Screen) && x.GapPixels > 0)
                .Select(x => x.ToString()).ToList();
            Assert.IsEmpty(gaps, "배경·덮개가 화면을 다 덮지 못한 스크린샷 (자홍색 띠):\n" + string.Join("\n", gaps));
        }
    }
}
