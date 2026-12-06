using System.Collections.Generic;
using CatMergeTown.Data;
using CatMergeTown.Opening;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CatMergeTown.Tests
{
    /// <summary>T-082 오프닝 타임라인: 컷 경계·줌·흔들림·Fade/Dissolve 알파·대사 줄과 표정, 자동 재생 기본.</summary>
    public class OpeningTimelineTests
    {
        private const float Eps = 0.0001f;
        private readonly List<Object> _cleanup = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private static OpeningTimeline Default() => new OpeningTimeline(OpeningScript.DefaultPages(), 30f);

        private Sprite NewSprite(string name)
        {
            var tex = new Texture2D(4, 4);
            _cleanup.Add(tex);
            var s = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            s.name = name;
            _cleanup.Add(s);
            return s;
        }

        // ───────── 컷 경계 ─────────

        [Test]
        public void Cuts_ChangeAt_4_9_14_20_AndFinishAt23()
        {
            var tl = Default();
            Assert.AreEqual(23f, tl.Duration, Eps);

            var expected = new List<int>();
            var actual = new List<int>();
            for (int step = 0; step <= 2300; step++)
            {
                float t = step * 0.01f;
                if (tl.IsFinishedAt(t)) break;
                int cut = tl.CutIndexAt(t);
                if (actual.Count == 0 || actual[actual.Count - 1] != cut) actual.Add(cut);
            }
            expected.AddRange(new[] { 0, 1, 2, 3, 4 });
            CollectionAssert.AreEqual(expected, actual, "0→1→2→3→4 차례");

            float[] bounds = { 4f, 9f, 14f, 20f };
            for (int i = 0; i < bounds.Length; i++)
            {
                Assert.AreEqual(i, tl.CutIndexAt(bounds[i] - 0.001f), $"{bounds[i]}초 직전");
                Assert.AreEqual(i + 1, tl.CutIndexAt(bounds[i]), $"{bounds[i]}초 경계");
                Assert.IsFalse(tl.IsFinishedAt(bounds[i]));
            }
            Assert.AreEqual(0, tl.CutIndexAt(0f));
            Assert.IsFalse(tl.IsFinishedAt(22.999f), "23초 직전은 아직 컷 5");
            Assert.AreEqual(4, tl.CutIndexAt(22.999f));
            Assert.IsTrue(tl.IsFinishedAt(23f), "23초 = 끝남");
            Assert.IsTrue(tl.IsFinishedAt(30f), "23초 뒤 = 끝남");
            Assert.IsTrue(tl.Evaluate(25f).IsFinished);
        }

        [Test]
        public void Player_Ticking_FollowsTimelineBoundaries_AndFinishesAt23()
        {
            var player = new OpeningPlayer(OpeningScript.DefaultPages(), 30f, true);
            player.Tick(3.999f);
            Assert.AreEqual(0, player.PageIndex);
            player.Tick(0.001f); // 4
            Assert.AreEqual(1, player.PageIndex);
            player.Tick(5f); // 9
            Assert.AreEqual(2, player.PageIndex);
            player.Tick(5f); // 14
            Assert.AreEqual(3, player.PageIndex);
            player.Tick(6f); // 20
            Assert.AreEqual(4, player.PageIndex);
            Assert.IsFalse(player.IsFinished);
            player.Tick(3f); // 23
            Assert.IsTrue(player.IsFinished, "23초에 끝남");
        }

        // ───────── 줌 ─────────

        [Test]
        public void Cut2_ZoomOut_StartsAtZoomFrom_EndsAtZoomTo_InBetweenMidway()
        {
            var tl = Default();
            var page = tl.Pages[1];
            Assert.Greater(page.zoomFrom, page.zoomTo, "컷 2 줌아웃");
            float start = tl.StartOf(1), len = tl.LengthOf(1);

            Assert.AreEqual(page.zoomFrom, tl.Evaluate(start).Scale, Eps, "시작 = zoomFrom");
            Assert.AreEqual(page.zoomTo, tl.Evaluate(start + len - 0.00001f).Scale, 0.001f, "끝 = zoomTo");
            Assert.AreEqual(page.zoomTo, OpeningTimeline.ScaleOf(page, 1f), Eps, "진행 1 = zoomTo");

            float prev = float.MaxValue;
            for (int i = 1; i < 10; i++)
            {
                float s = tl.Evaluate(start + len * i / 10f).Scale;
                Assert.Less(s, page.zoomFrom, "zoomFrom 보다 작다");
                Assert.Greater(s, page.zoomTo, "zoomTo 보다 크다");
                Assert.Less(s, prev, "점점 작아진다");
                prev = s;
            }
        }

        [Test]
        public void CutWithoutZoom_StaysAtScale1()
        {
            var tl = Default();
            for (float t = 0f; t < 4f; t += 0.25f) Assert.AreEqual(1f, tl.Evaluate(t).Scale, Eps);
        }

        // ───────── 전환 ─────────

        [Test]
        public void DissolveCut_StartWindow_PrevAlpha1To0_NewAlpha0To1()
        {
            var tl = Default();
            Assert.AreEqual(OpeningTransition.Dissolve, tl.Pages[4].transitionIn);
            float start = tl.StartOf(4);
            float window = Mathf.Min(tl.Settings.transitionSec, tl.LengthOf(4));
            Assert.Greater(window, 0f);

            var f0 = tl.Evaluate(start);
            Assert.AreEqual(4, f0.CutIndex);
            Assert.AreEqual(3, f0.PrevCutIndex, "앞 컷 = 컷 4");
            Assert.AreEqual(1f, f0.PrevCutAlpha, Eps, "앞 컷 1 에서 시작");
            Assert.AreEqual(0f, f0.CutAlpha, Eps, "새 컷 0 에서 시작");

            float lastPrev = 1f, lastCur = 0f;
            for (int i = 1; i < 10; i++)
            {
                var f = tl.Evaluate(start + window * i / 10f);
                Assert.Less(f.PrevCutAlpha, lastPrev, "앞 컷 알파 줄어듦");
                Assert.Greater(f.CutAlpha, lastCur, "새 컷 알파 늘어남");
                Assert.AreEqual(1f, f.PrevCutAlpha + f.CutAlpha, Eps);
                lastPrev = f.PrevCutAlpha;
                lastCur = f.CutAlpha;
            }

            var after = tl.Evaluate(start + window + 0.01f);
            Assert.AreEqual(1f, after.CutAlpha, Eps, "전환 뒤 새 컷 1");
            Assert.AreEqual(0f, after.PrevCutAlpha, Eps, "전환 뒤 앞 컷 0");
            Assert.AreEqual(-1, after.PrevCutIndex);
        }

        [Test]
        public void FadeCut_FadesInFromBlack_WithoutPrevCut()
        {
            var tl = Default();
            Assert.AreEqual(OpeningTransition.Fade, tl.Pages[1].transitionIn);
            float start = tl.StartOf(1);
            float window = Mathf.Min(tl.Settings.transitionSec, tl.LengthOf(1));

            var f0 = tl.Evaluate(start);
            Assert.AreEqual(0f, f0.CutAlpha, Eps);
            Assert.AreEqual(-1, f0.PrevCutIndex, "Fade 는 앞 컷을 겹치지 않는다");
            Assert.AreEqual(0f, f0.PrevCutAlpha, Eps);
            var mid = tl.Evaluate(start + window * 0.5f);
            Assert.AreEqual(0.5f, mid.CutAlpha, 0.001f);
            Assert.AreEqual(1f, tl.Evaluate(start + window + 0.01f).CutAlpha, Eps);
        }

        [Test]
        public void NoTransitionCut_IsFullyVisibleFromStart()
        {
            var tl = Default();
            var f = tl.Evaluate(tl.StartOf(2)); // 컷 3: 전환 없음
            Assert.AreEqual(1f, f.CutAlpha, Eps);
            Assert.AreEqual(0f, f.PrevCutAlpha, Eps);
        }

        [Test]
        public void TransitionLength_ComesFromSettings()
        {
            var settings = new OpeningScript.Playback { transitionSec = 2f };
            var tl = new OpeningTimeline(OpeningScript.DefaultPages(), 30f, settings);
            Assert.AreEqual(0.5f, tl.Evaluate(tl.StartOf(4) + 1f).CutAlpha, 0.001f, "2초 전환의 절반");

            var instant = new OpeningTimeline(OpeningScript.DefaultPages(), 30f, new OpeningScript.Playback { transitionSec = 0f });
            Assert.AreEqual(1f, instant.Evaluate(instant.StartOf(4)).CutAlpha, Eps, "0 이면 바로 바뀜");
        }

        // ───────── 흔들림 ─────────

        [Test]
        public void ShakeZeroCut_OffsetIsAlwaysZero()
        {
            var tl = Default();
            for (int cut = 1; cut < tl.CutCount; cut++)
            {
                Assert.AreEqual(0f, tl.Pages[cut].shake, $"컷 {cut + 1} 흔들림 0");
                float start = tl.StartOf(cut), len = tl.LengthOf(cut);
                for (int i = 0; i <= 50; i++)
                    Assert.AreEqual(Vector2.zero, tl.Evaluate(start + len * i / 51f).ShakeOffset, $"컷 {cut + 1}");
            }
        }

        [Test]
        public void ShakeCut_OffsetMoves_WithinShakeStrength()
        {
            var tl = Default();
            var page = tl.Pages[0];
            Assert.Greater(page.shake, 0f);
            bool moved = false;
            for (int i = 0; i < 100; i++)
            {
                var o = tl.Evaluate(i * 0.04f).ShakeOffset;
                Assert.LessOrEqual(Mathf.Abs(o.x), page.shake + Eps);
                Assert.LessOrEqual(Mathf.Abs(o.y), page.shake + Eps);
                if (o != Vector2.zero) moved = true;
            }
            Assert.IsTrue(moved, "컷 1 은 흔들린다");
        }

        // ───────── 대사 줄·표정 ─────────

        [Test]
        public void Cut4_FirstHalf_Line1WithBasicFace_SecondHalf_Line2WithSmile()
        {
            var basic = NewSprite("N01_보리_기본");
            var smile = NewSprite("N01_보리_웃음");
            var pages = OpeningScript.DefaultPages();
            pages[3].lines[0].portrait = basic; // 에디터 셋업이 연결하는 표정과 같은 배치
            pages[3].lines[1].portrait = smile;
            var tl = new OpeningTimeline(pages, 30f);

            float start = tl.StartOf(3), len = tl.LengthOf(3);
            Assert.AreEqual(6f, len, Eps);
            for (int i = 0; i < 10; i++)
            {
                float t = start + len * 0.5f * i / 10f;
                var line = tl.LineAt(t);
                Assert.AreEqual(0, tl.Evaluate(t).LineIndex, $"{t}초 앞 절반");
                Assert.AreEqual("모카야, 부서진 물건 두 개를 합치면 더 좋은 물건이 돼!", line.text);
                Assert.AreSame(basic, line.portrait, "기본 표정");
            }
            for (int i = 0; i < 10; i++)
            {
                float t = start + len * 0.5f + len * 0.5f * i / 10f;
                var line = tl.LineAt(t);
                Assert.AreEqual(1, tl.Evaluate(t).LineIndex, $"{t}초 뒤 절반");
                Assert.AreEqual("같이 마을을 고쳐 줄래?", line.text);
                Assert.AreSame(smile, line.portrait, "웃음 표정");
            }
        }

        [Test]
        public void View_Cut4_ShowsBasicThenSmilePortrait_OverCut()
        {
            var basic = NewSprite("basic");
            var smile = NewSprite("smile");
            var cut = NewSprite("cut");
            var script = ScriptableObject.CreateInstance<OpeningScript>();
            _cleanup.Add(script);
            script.pages = OpeningScript.DefaultPages();
            script.pages[3].cut = cut;
            script.pages[3].lines[0].portrait = basic;
            script.pages[3].lines[1].portrait = smile;
            // T-062: 컷 4 는 캐릭터(cast)로 그린다 → 말하는 보리의 표정 그림은 캐릭터 세트에서 온다 (기본 → 웃음).
            var set = ScriptableObject.CreateInstance<CharacterSpriteSet>();
            _cleanup.Add(set);
            set.characters.Add(new CharacterSpriteSet.Entry { characterId = OpeningScript.BoriId, normal = basic, smile = smile });
            script.characters = set;

            var view = NewView(script);
            view.Play();
            view.Tick(14.5f);
            Assert.IsTrue(view.IsShowingCut);
            Assert.AreEqual("모카야, 부서진 물건 두 개를 합치면 더 좋은 물건이 돼!", view.CurrentText);
            Assert.AreSame(basic, view.CurrentPortrait, "앞 절반: 기본 표정");
            view.Tick(3f); // 17.5
            Assert.AreEqual("같이 마을을 고쳐 줄래?", view.CurrentText);
            Assert.AreSame(smile, view.CurrentPortrait, "뒤 절반: 웃음 표정");
            LogAssert.NoUnexpectedReceived();
        }

        // ───────── 화면 적용 ─────────

        [Test]
        public void View_AppliesZoomShakeAndDissolveAlpha()
        {
            var view = NewView(null);
            view.Play();
            view.Tick(0.3f);
            Assert.AreNotEqual(Vector2.zero, view.CurrentShake, "컷 1 흔들림");

            view.Tick(3.7f); // 4초: 컷 2 시작 (페이드인·줌아웃)
            Assert.AreEqual(1.15f, view.CurrentScale, 0.001f, "zoomFrom");
            Assert.AreEqual(0f, view.CurrentCutAlpha, 0.001f, "페이드인 시작");
            Assert.AreEqual(Vector2.zero, view.CurrentShake, "컷 2 흔들림 없음");

            view.Tick(16f); // 20초: 컷 5 디졸브 시작
            Assert.AreEqual(0f, view.CurrentCutAlpha, 0.001f);
            Assert.AreEqual(1f, view.PrevCutAlpha, 0.001f, "앞 컷이 겹쳐 보인다");
            LogAssert.NoUnexpectedReceived();
        }

        // ───────── 자동 재생 기본 ─────────

        [Test]
        public void TapToAdvance_IsOnByDefault()
        {
            Assert.IsTrue(new OpeningScript.Playback().tapAdvances, "12-06: 터치하면 다음 줄·컷 (자동 재생도 그대로)");
            var script = ScriptableObject.CreateInstance<OpeningScript>();
            _cleanup.Add(script);
            Assert.IsTrue(script.playback.tapAdvances);
            Assert.IsTrue(NewView(null).TapAdvances, "대본 없을 때도 터치로 넘김");
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<OpeningScript>("Assets/CatMergeTown/Data/OpeningScript.asset");
            Assert.IsTrue(asset != null && asset.playback.tapAdvances, "게임 대본 에셋도 터치로 넘김");
        }

        private OpeningView NewView(OpeningScript script)
        {
            var go = new GameObject("Opening", typeof(RectTransform));
            _cleanup.Add(go);
            var view = go.AddComponent<OpeningView>();
            view.Script = script;
            var config = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(config);
            view.Config = config;
            return view;
        }
    }
}
