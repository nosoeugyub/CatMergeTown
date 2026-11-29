using System.Collections.Generic;
using CatMergeTown.Data;
using CatMergeTown.Opening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace CatMergeTown.Tests
{
    /// <summary>T-083 오프닝 태풍 컷: rain 컷에서만 비, 컷 1 번개 번쩍임(0~4초), 천둥 클립 없이도 끝까지 재생.</summary>
    public class OpeningRainLightningTests
    {
        private const float Step = 1f / 30f;
        private readonly List<Object> _cleanup = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private GameConfig NewConfig()
        {
            var c = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(c);
            return c;
        }

        private OpeningView NewView(OpeningScript script)
        {
            var go = new GameObject("Opening", typeof(RectTransform));
            _cleanup.Add(go);
            var view = go.AddComponent<OpeningView>();
            view.Script = script;
            view.Config = NewConfig();
            return view;
        }

        private OpeningScript NewScript()
        {
            var s = ScriptableObject.CreateInstance<OpeningScript>();
            _cleanup.Add(s);
            s.pages = OpeningScript.DefaultPages();
            s.thunderClip = null;
            return s;
        }

        // ───────── 완료 기준 1: 비 켜짐/꺼짐 (플레이어 상태 값) ─────────

        [Test]
        public void Player_RainOn_InRainCut_OffWhenNextCutStarts()
        {
            var player = new OpeningPlayer(OpeningScript.DefaultPages(), 30f, true);
            Assert.IsTrue(player.Pages[0].rain, "컷 1 = 태풍 밤바다 rain");
            Assert.IsTrue(player.IsRaining, "시작 = 컷 1 → 비 켜짐");

            player.Tick(3.9f);
            Assert.AreEqual(0, player.PageIndex);
            Assert.IsTrue(player.IsRaining, "컷 1 안 → 켜짐");

            player.Tick(0.2f);
            Assert.AreEqual(1, player.PageIndex);
            Assert.IsFalse(player.IsRaining, "컷 2 로 넘어가면 꺼짐");

            while (!player.IsFinished)
            {
                player.Tick(Step);
                Assert.IsFalse(player.IsRaining, $"컷 {player.PageIndex + 1}: rain 아님 → 꺼짐");
            }
            Assert.IsFalse(player.IsRaining, "끝나면 꺼짐");
        }

        [Test]
        public void Player_RainFollowsEachCutsFlag_IncludingTapAdvance()
        {
            var pages = new List<OpeningScript.Page>
            {
                new OpeningScript.Page { text = "a", duration = 2f },
                new OpeningScript.Page { text = "b", duration = 2f, rain = true },
                new OpeningScript.Page { text = "c", duration = 2f },
            };
            var player = new OpeningPlayer(pages, 30f, true);
            Assert.IsFalse(player.IsRaining);
            player.Tick(2.1f);
            Assert.IsTrue(player.IsRaining, "rain 컷 → 켜짐");
            player.Advance();
            Assert.AreEqual(2, player.PageIndex);
            Assert.IsFalse(player.IsRaining, "탭으로 다음 컷 → 꺼짐");
        }

        [Test]
        public void View_RainVisibleOnlyInRainCut_AndCoversWholeScreen_BelowTextBox()
        {
            var view = NewView(NewScript());
            view.Play();
            Assert.IsTrue(view.IsRainVisible, "컷 1 → 비 보임");
            Assert.Greater(view.Rain.DropCount, 0);

            // 1080x1920 기준 화면 전체를 덮는다 (빗줄기가 위·아래·좌·우 끝까지 흩어져 있다).
            var b = view.Rain.CoverageBounds01();
            Assert.Less(b.xMin, 0.1f); Assert.Greater(b.xMax, 0.9f);
            Assert.Less(b.yMin, 0.1f); Assert.Greater(b.yMax, 0.9f);
            var rainRt = view.Rain.Root;
            Assert.AreEqual(Vector2.zero, rainRt.anchorMin);
            Assert.AreEqual(Vector2.one, rainRt.anchorMax);

            // 자막(대사 상자)보다 아래에 그린다 → 글자를 가리지 않는다.
            var root = rainRt.parent;
            var textBox = root.Find("TextBox");
            Assert.IsNotNull(textBox);
            Assert.Less(rainRt.GetSiblingIndex(), textBox.GetSiblingIndex(), "비는 대사 상자 아래");
            var flash = root.Find("LightningFlash");
            Assert.IsNotNull(flash);
            Assert.Less(flash.GetSiblingIndex(), textBox.GetSiblingIndex(), "번쩍임도 대사 상자 아래");
            foreach (var img in rainRt.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                Assert.IsFalse(img.raycastTarget, "빗줄기는 탭을 막지 않는다");

            // 빗줄기가 실제로 떨어진다.
            var before = view.Rain.CoverageBounds01();
            for (int i = 0; i < 30; i++) view.Tick(Step);
            Assert.IsTrue(view.IsRainVisible);
            Assert.AreNotEqual(before, view.Rain.CoverageBounds01(), "비가 움직인다");

            // 컷 2 → 꺼짐
            view.Tick(4f - 30 * Step + 0.05f);
            Assert.AreEqual(1, view.Player.PageIndex);
            Assert.IsFalse(view.IsRainVisible, "컷 2 → 비 꺼짐");
        }

        // ───────── 완료 기준 2: 컷 1 번개 시각 ─────────

        [Test]
        public void DefaultScript_Cut1_HasLightning_AllBetween0And4Sec()
        {
            var pages = OpeningScript.DefaultPages();
            var times = pages[0].lightningTimes;
            Assert.IsNotNull(times);
            Assert.That(times.Count, Is.InRange(1, 2), "컷 1 에서 1~2번");
            foreach (var t in times) Assert.That(t, Is.InRange(0f, 4f), $"번개 {t}초");

            var tl = new OpeningTimeline(pages, 30f);
            var scheduled = tl.LightningTimesOf(0);
            Assert.AreEqual(times.Count, scheduled.Count, "타임라인에 모두 잡힘");
            foreach (var t in scheduled)
            {
                Assert.That(t, Is.InRange(0f, 4f));
                Assert.Less(t, tl.LengthOf(0), "컷 1 안");
            }
            for (int i = 1; i < pages.Count; i++)
                Assert.AreEqual(0, tl.LightningTimesOf(i).Count, $"컷 {i + 1} 번개 없음");
        }

        [Test]
        public void Player_FiresLightningInCut1_AtScheduledTimes()
        {
            var player = new OpeningPlayer(OpeningScript.DefaultPages(), 30f, true);
            var at = new List<float>();
            player.Lightning += cut =>
            {
                Assert.AreEqual(0, cut);
                at.Add(player.Elapsed);
            };
            while (!player.IsFinished) player.Tick(Step);

            Assert.That(at.Count, Is.InRange(1, 2));
            Assert.AreEqual(at.Count, player.LightningCount);
            foreach (var t in at) Assert.That(t, Is.InRange(0f, 4f));
            Assert.AreEqual(0.8f, at[0], Step + 0.001f);
        }

        [Test]
        public void Timeline_FlashAlpha_RisesThenFallsBackToZero()
        {
            var settings = new OpeningScript.Playback();
            var tl = new OpeningTimeline(OpeningScript.DefaultPages(), 30f, settings);
            float s = tl.LightningTimesOf(0)[0];
            Assert.AreEqual(0f, tl.Evaluate(s - 0.1f).FlashAlpha, "번개 전 0");
            float peak = tl.Evaluate(s + settings.lightningRiseSec).FlashAlpha;
            Assert.AreEqual(settings.lightningMaxAlpha, peak, 0.001f, "최대 밝기");
            Assert.Greater(tl.Evaluate(s + settings.lightningRiseSec + settings.lightningFallSec * 0.5f).FlashAlpha, 0f);
            Assert.AreEqual(0f, tl.Evaluate(s + settings.lightningRiseSec + settings.lightningFallSec + 0.05f).FlashAlpha, "다시 0");
            Assert.IsTrue(tl.Evaluate(1f).Rain, "컷 1 = 비");
            Assert.IsFalse(tl.Evaluate(5f).Rain, "컷 2 = 비 없음");
            Assert.AreEqual(0f, tl.Evaluate(6f).FlashAlpha, "컷 2 번쩍임 없음");
        }

        [Test]
        public void Timeline_LightningTimes_ShrinkWithCut()
        {
            // 23초 대본을 11.5초 안에 넣으면 컷 1 = 2초, 번개도 같은 비율로 당겨진다.
            var tl = new OpeningTimeline(OpeningScript.DefaultPages(), 11.5f);
            Assert.AreEqual(2f, tl.LengthOf(0), 0.001f);
            CollectionAssert.AreEqual(new[] { 0.4f, 1.3f }, tl.LightningTimesOf(0), new FloatComparer(0.001f));
        }

        // ───────── 완료 기준 3: 천둥 클립 없이 끝까지 ─────────

        [Test]
        public void View_WithoutThunderClip_PlaysToEnd_NoErrors_FlashShown()
        {
            var script = NewScript();
            Assert.IsNull(script.thunderClip);
            var view = NewView(script);
            int struck = 0;
            bool? finished = null;
            view.LightningStruck += _ => struck++;
            view.Finished += skipped => finished = skipped;
            view.Play();

            float maxFlash = 0f;
            int guard = 0;
            while (view.IsPlaying && guard++ < 10000)
            {
                view.Tick(Step);
                maxFlash = Mathf.Max(maxFlash, view.FlashAlpha);
            }

            Assert.AreEqual(false, finished, "끝까지 재생 (스킵 아님)");
            Assert.IsFalse(view.IsShown);
            Assert.AreEqual(2, struck, "번개 2번");
            Assert.AreEqual(0, view.ThunderPlayCount, "클립 없음 → 소리 없이");
            Assert.Greater(maxFlash, 0.3f, "흰 화면 번쩍임");
            Assert.IsFalse(view.IsRainVisible, "끝나면 비 꺼짐");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void View_WithoutScriptAsset_PlaysDefaultPagesToEnd()
        {
            var view = NewView(null);
            view.Play();
            Assert.IsTrue(view.IsRainVisible);
            int guard = 0;
            while (view.IsPlaying && guard++ < 10000) view.Tick(Step);
            Assert.IsFalse(view.IsShown);
            LogAssert.NoUnexpectedReceived();
        }

        // ───────── 셋업된 에셋 ─────────

        [Test]
        public void ShippedOpeningScript_IfUpgraded_Cut1RainAndLightning()
        {
            var asset = AssetDatabase.LoadAssetAtPath<OpeningScript>("Assets/CatMergeTown/Data/OpeningScript.asset");
            if (asset == null) Assert.Ignore("OpeningScript.asset 아직 없음");
            if (asset.scriptVersion < OpeningScript.CurrentScriptVersion)
                Assert.Ignore("OpeningScript.asset 이 아직 예전 대본 (에디터를 열면 셋업이 판 3 으로 바꾼다)");
            var p0 = asset.pages[0];
            Assert.IsTrue(p0.rain);
            Assert.That(p0.lightningTimes.Count, Is.InRange(1, 2));
            foreach (var t in p0.lightningTimes) Assert.That(t, Is.InRange(0f, 4f));
            for (int i = 1; i < asset.pages.Count; i++) Assert.IsFalse(asset.pages[i].rain, $"컷 {i + 1} 비 없음");
        }

        private sealed class FloatComparer : System.Collections.IComparer
        {
            private readonly float _eps;
            public FloatComparer(float eps) => _eps = eps;
            public int Compare(object a, object b) => Mathf.Abs((float)a - (float)b) <= _eps ? 0 : ((float)a).CompareTo((float)b);
        }
    }
}
