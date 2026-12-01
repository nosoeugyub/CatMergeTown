using CatMergeTown.Opening;
using CatMergeTown.Save;
using CatMergeTown.Tutorial;
using CatMergeTown.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-085 완료 기준: 오프닝 SKIP 버튼 — 0초부터 보임(openingSkippable), 세이프에어리어 안 오른쪽 위(1,1) 앵커,
    /// ui_btn_secondary Sliced, 아무 때나 스킵해도 끝까지 봤을 때와 같은 다음 화면 (T-095: 로비).
    /// 화면 묶음(Launch)은 OpeningBoardHandoffTests.cs 의 것을 쓴다.
    /// </summary>
    public partial class OpeningBoardHandoffTests
    {
        private const string SecondaryButtonPath = "Assets/CatMergeTown/Art/UI/ui_btn_secondary.png";

        /// <summary>출시 대본처럼 스킵 버튼 틀을 ui_btn_secondary 로 연결한 대본.</summary>
        private OpeningScript NewScriptWithButton()
        {
            var script = NewScript(LoadShippedBackgrounds());
            script.buttonSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SecondaryButtonPath);
            Assert.IsNotNull(script.buttonSprite, "ui_btn_secondary (T-070)");
            return script;
        }

        /// <summary>스킵 뒤(또는 끝까지 본 뒤) 화면 상태 요약.</summary>
        private static string ExitState(Session s) =>
            $"exit={s.Opening.ExitScreen} shown={s.Opening.IsShown} lobby={s.Lobby.IsShown} village={s.View.VillageId} " +
            $"board={(s.View.Model != null)} tutorialActive={s.Guide.Flow != null && s.Guide.Flow.IsActive} " +
            $"step={(s.Guide.Flow != null ? s.Guide.Flow.Step : TutorialStep.NotStarted)}";

        [Test]
        public void SkipButton_VisibleAtTimeZero_WhenSkippable()
        {
            _config.openingSkippable = true;
            var s = Launch(new MemorySaveStorage(), NewScriptWithButton());
            Assert.IsTrue(s.Opening.TryAutoPlay());
            Assert.AreEqual(0f, s.Opening.Player.Elapsed, 1e-6f, "재생 시간 0초");
            Assert.IsTrue(s.Opening.IsSkipButtonVisible, "0초부터 SKIP 버튼이 보인다");
            Assert.IsTrue(s.Opening.SkipButton.interactable, "누를 수 있다");
            Assert.AreEqual(s.Opening.SkipButton.transform.parent.childCount - 1,
                s.Opening.SkipButton.transform.GetSiblingIndex(), "세이프에어리어 안 맨 위");
            Assert.AreEqual(s.Opening.SkipSafeArea.transform.parent.childCount - 1,
                s.Opening.SkipSafeArea.transform.GetSiblingIndex(), "오프닝 화면 맨 위 층 (대사·비·번개보다 위)");
            Quit(s);
        }

        [Test]
        public void SkipButton_Hidden_WhenNotSkippable()
        {
            _config.openingSkippable = false;
            var s = Launch(new MemorySaveStorage(), NewScriptWithButton());
            Assert.IsTrue(s.Opening.TryAutoPlay());
            Assert.IsFalse(s.Opening.IsSkipButtonVisible, "openingSkippable=false → 버튼 없음");
            Assert.IsFalse(s.Opening.Skip(), "스킵 불가");
            Quit(s);
        }

        [Test]
        public void SkipButton_ParentIsSafeArea_AnchoredTopRight()
        {
            var script = NewScriptWithButton();
            var s = Launch(new MemorySaveStorage(), script);
            Assert.IsTrue(s.Opening.TryAutoPlay());

            var rt = (RectTransform)s.Opening.SkipButton.transform;
            var fitter = rt.parent.GetComponent<SafeAreaFitter>();
            Assert.IsNotNull(fitter, "SKIP 버튼의 부모 = 세이프에어리어 컴포넌트(SafeAreaFitter, T-047)");
            Assert.AreSame(s.Opening.SkipSafeArea, fitter);
            Assert.AreEqual(Vector2.one, rt.anchorMin, "앵커 = 오른쪽 위 (1,1)");
            Assert.AreEqual(Vector2.one, rt.anchorMax, "앵커 = 오른쪽 위 (1,1)");
            Assert.AreEqual(Vector2.one, rt.pivot, "피벗도 오른쪽 위 → 여백만큼 안쪽에 붙는다");
            Assert.AreEqual(script.skipButtonSize, rt.sizeDelta, "크기는 대본 에셋 값");
            Assert.AreEqual(-script.skipButtonMargin, rt.anchoredPosition, "여백은 대본 에셋 값 (안쪽으로)");
            Assert.GreaterOrEqual(rt.sizeDelta.y, 64f, "규격표: 버튼 최소 화면 높이 64");

            // 노치 기기 (1080x2400, 위 노치 120px · 아래 제스처 바 60px): 세이프에어리어가 노치 아래로 줄고, 버튼은 그 안에 있다.
            var screen = new Vector2(1080f, 2400f);
            var safe = new Rect(0f, 60f, 1080f, 2400f - 60f - 120f);
            fitter.ApplySafeArea(safe, screen);
            var areaRt = (RectTransform)fitter.transform;
            Assert.AreEqual(safe.yMax / screen.y, areaRt.anchorMax.y, 1e-5f, "세이프에어리어 위 = 노치 아래");
            Assert.AreEqual(Vector2.one, rt.anchorMin, "세이프에어리어가 바뀌어도 버튼 앵커는 (1,1)");
            Quit(s);
        }

        [Test]
        public void SkipButton_ImageIsSlicedSecondaryButton()
        {
            var s = Launch(new MemorySaveStorage(), NewScriptWithButton());
            Assert.IsTrue(s.Opening.TryAutoPlay());
            var img = s.Opening.SkipButton.GetComponent<Image>();
            Assert.IsNotNull(img);
            Assert.AreSame(img, s.Opening.SkipButton.targetGraphic);
            Assert.AreEqual(Image.Type.Sliced, img.type, "Image.type = Sliced (9-slice Border)");
            Assert.IsNotNull(img.sprite);
            Assert.AreEqual("ui_btn_secondary", img.sprite.name, "스프라이트 = ui_btn_secondary");
            Quit(s);
        }

        [Test]
        public void ShippedOpeningScript_SkipButtonSpriteIsSecondary()
        {
            var asset = AssetDatabase.LoadAssetAtPath<OpeningScript>(OpeningScriptPath);
            if (asset == null) Assert.Ignore("OpeningScript.asset 아직 없음 (에디터를 열면 셋업이 만든다)");
            Assert.IsNotNull(asset.buttonSprite, "출시 대본의 스킵 버튼 틀");
            Assert.AreEqual(SecondaryButtonPath, AssetDatabase.GetAssetPath(asset.buttonSprite));
            Assert.Greater(asset.buttonSprite.border.sqrMagnitude, 0f, "9-slice Border 있음 → Sliced");
        }

        [Test]
        public void SkipAtAnyTime_NextScreenEqualsWatchingToEnd()
        {
            // 기준: 끝까지 본 다음 화면
            var full = Launch(new MemorySaveStorage(), NewScriptWithButton());
            Assert.IsTrue(full.Opening.TryAutoPlay());
            PlayToEnd(full.Opening);
            string expected = ExitState(full);
            Assert.AreEqual(OpeningExitScreen.Lobby, full.Opening.ExitScreen, "끝까지 보면 로비 (T-095)");
            Assert.IsTrue(full.Lobby.IsShown);
            Assert.AreEqual(TutorialStep.OrderIntro, full.Guide.Flow.Step, "뒤의 마을 1 보드는 튜토리얼 1단계에서 기다린다");
            Quit(full);

            // 0초, 컷 1(비·흔들림) 중, 컷 경계, 디졸브 중, 컷 5 보드 드러남·반짝임 중, 끝 직전
            float[] times = { 0f, 1.3f, 4f, 9.6f, 14.2f, 20.4f, Cut5Start + 1.7f, Cut5Start + 2.3f, Cut5Start + 2.95f };
            foreach (float t in times)
            {
                var s = Launch(new MemorySaveStorage(), NewScriptWithButton());
                bool? skippedArg = null;
                s.Opening.Finished += skipped => skippedArg = skipped;
                Assert.IsTrue(s.Opening.TryAutoPlay());
                if (t > 0f) TickUntil(s.Opening, t);
                Assert.IsTrue(s.Opening.IsPlaying, $"{t}초: 아직 재생 중");
                Assert.IsTrue(s.Opening.IsSkipButtonVisible, $"{t}초: SKIP 버튼 보임");

                s.Opening.SkipButton.onClick.Invoke(); // 버튼 누르기

                Assert.AreEqual(true, skippedArg, $"{t}초: 스킵으로 끝남");
                Assert.IsFalse(s.Opening.IsPlaying, $"{t}초: 남은 컷 건너뜀");
                Assert.AreEqual(expected, ExitState(s), $"{t}초에 스킵 → 끝까지 봤을 때와 같은 다음 화면");
                Quit(s);
            }
        }

        [Test]
        public void Skip_StopsRainShakeFlashSparkle()
        {
            var s = Launch(new MemorySaveStorage(), NewScriptWithButton());
            Assert.IsTrue(s.Opening.TryAutoPlay());
            TickUntil(s.Opening, 1.3f); // 컷 1: 비 + 흔들림
            Assert.IsTrue(s.Opening.IsRainVisible, "컷 1 비 파티클 재생 중");

            Assert.IsTrue(s.Opening.Skip());
            Assert.IsFalse(s.Opening.IsRainVisible, "비 파티클 멈춤");
            Assert.AreEqual(Vector2.zero, s.Opening.CurrentShake, "흔들림 멈춤");
            Assert.AreEqual(0f, s.Opening.FlashAlpha, "번개 꺼짐");
            Assert.IsFalse(s.Opening.IsSparkleVisible, "반짝임 꺼짐");
            Assert.IsFalse(s.Opening.IsThunderPlaying, "천둥 소리 멈춤");
            Assert.IsFalse(s.Opening.IsShown, "오프닝 화면 닫힘");

            // 스킵 뒤 시간이 흘러도 연출이 다시 돌지 않는다.
            int lightning = s.Opening.Player.LightningCount;
            s.Opening.Tick(5f);
            Assert.AreEqual(lightning, s.Opening.Player.LightningCount, "스킵 뒤 번개 없음");
            Assert.AreEqual(0, s.Opening.SparklePlayCount, "스킵 뒤 반짝임 없음");
            Quit(s);
        }
    }
}
