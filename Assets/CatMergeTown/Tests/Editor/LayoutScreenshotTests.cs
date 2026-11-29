using System.IO;
using System.Linq;
using CatMergeTown.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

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
        public void Screenshots_AllScreensAllRatios_Saved_AndBackgroundsLeaveNoGap()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("그래픽 장치 없음 (-nographics) — 스크린샷을 그릴 수 없다");

            var files = CatMergeTownLayoutCapture.CaptureAll();
            var shots = CatMergeTownLayoutCapture.LastShots;

            var missing = (from ratio in LayoutRatio.All
                           from screen in Screens
                           where !shots.Any(x => x.Screen == screen && x.Ratio == ratio.Name)
                           select $"{screen}_{ratio.Name}").ToList();
            Assert.IsEmpty(missing, "못 찍은 화면 (콘솔의 '스크린샷 실패' 로그 참고):\n" + string.Join("\n", missing));

            foreach (var f in files) Assert.IsTrue(File.Exists(f), f);

            var gaps = shots.Where(x => CatMergeTownLayoutCapture.ScreenMustCover(x.Screen) && x.GapPixels > 0)
                .Select(x => x.ToString()).ToList();
            Assert.IsEmpty(gaps, "배경·덮개가 화면을 다 덮지 못한 스크린샷 (자홍색 띠):\n" + string.Join("\n", gaps));
        }
    }
}
