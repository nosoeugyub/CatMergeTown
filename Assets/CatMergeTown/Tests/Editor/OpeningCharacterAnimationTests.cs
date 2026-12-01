using System.Collections.Generic;
using System.IO;
using CatMergeTown.Data;
using CatMergeTown.Editor;
using CatMergeTown.Opening;
using CatMergeTown.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-062 인트로 캐릭터 애니메이션 (모카·주민) 완료 기준.
    /// 1) 컷 데이터에 적힌 캐릭터·표정이 모두 실제 스프라이트(Art/Characters)로 연결된다.
    /// 2) 화자가 바뀌면 말하는 캐릭터만 '말할 때'(Talk) 동작이고 나머지는 대기(Idle) 동작이다.
    /// 3) 스킵·컷 넘김 때 애니메이션이 정리되어 남는 트윈(움직임)이 없다.
    /// </summary>
    public class OpeningCharacterAnimationTests
    {
        private const float Eps = 0.0001f;
        private const string A = "PC01"; // 모카
        private const string B = "N01";  // 보리
        private readonly List<Object> _cleanup = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        // ───────── 도우미 ─────────

        private Sprite NewSprite(string name)
        {
            var tex = new Texture2D(4, 4);
            _cleanup.Add(tex);
            var s = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            s.name = name;
            _cleanup.Add(s);
            return s;
        }

        /// <summary>모카 4표정·보리 2표정 가짜 그림 세트.</summary>
        private CharacterSpriteSet NewSet()
        {
            var set = ScriptableObject.CreateInstance<CharacterSpriteSet>();
            _cleanup.Add(set);
            var moka = new CharacterSpriteSet.Entry { characterId = A, displayName = "모카" };
            foreach (CharacterExpression e in System.Enum.GetValues(typeof(CharacterExpression)))
                moka.Set(e, NewSprite("PC01_모카_" + CharacterExpressions.FileSuffix(e)));
            set.characters.Add(moka);
            set.characters.Add(new CharacterSpriteSet.Entry
            {
                characterId = B, displayName = "보리", normal = NewSprite("N01_보리_기본"), smile = NewSprite("N01_보리_웃음"),
            });
            return set;
        }

        private OpeningScript NewScript(List<OpeningScript.Page> pages, CharacterSpriteSet set)
        {
            var script = ScriptableObject.CreateInstance<OpeningScript>();
            _cleanup.Add(script);
            script.pages = pages;
            script.characters = set;
            script.characterMotion = new CharacterMotionSettings();
            return script;
        }

        private OpeningView NewView(OpeningScript script)
        {
            var go = new GameObject("Opening", typeof(RectTransform));
            _cleanup.Add(go);
            var view = go.AddComponent<OpeningView>();
            view.Script = script;
            var config = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(config);
            config.openingMaxSec = 30f;
            config.openingSkippable = true;
            view.Config = config;
            return view;
        }

        /// <summary>A·B 가 서 있고 화자가 A → B → 내레이션 → A 로 바뀌는 8초 컷 (줄당 2초).</summary>
        private static OpeningScript.Page TwoSpeakerPage() => new OpeningScript.Page
        {
            duration = 8f,
            cast = new List<CastMember>
            {
                new CastMember { characterId = A, x = 0.27f },
                new CastMember { characterId = B, x = 0.73f },
            },
            lines = new List<OpeningScript.Line>
            {
                new OpeningScript.Line { speaker = "모카", speakerId = A, text = "1" },
                new OpeningScript.Line { speaker = "보리", speakerId = B, text = "2", expression = ExpressionCue.Smile },
                new OpeningScript.Line { speaker = "", speakerId = "", text = "3" },
                new OpeningScript.Line { speaker = "모카", speakerId = A, text = "4", expression = ExpressionCue.Troubled },
            },
        };

        // ───────── 1) 캐릭터·표정 → 실제 스프라이트 ─────────

        private static void AssertAllFacesLinked(IReadOnlyList<OpeningScript.Page> pages, CharacterSpriteSet set, string label)
        {
            Assert.IsNotNull(set, label + ": 캐릭터 그림 세트");
            var missingSpeakers = new List<string>();
            var faces = OpeningCast.ReferencedFaces(pages, missingSpeakers);
            Assert.IsNotEmpty(faces, label + ": 컷 데이터에 캐릭터가 있다");
            CollectionAssert.IsEmpty(missingSpeakers, label + ": 말하는 캐릭터는 그 컷 cast 에 있어야 한다");
            foreach (var (cut, id, expression) in faces)
            {
                string at = $"{label} 컷 {cut + 1} {id} {expression}";
                var sprite = set.GetExact(id, expression);
                Assert.IsNotNull(sprite, at + ": 그림 연결 없음");
                string path = AssetDatabase.GetAssetPath(sprite);
                StringAssert.StartsWith(CatMergeTownOpeningSetup.CharactersFolder + "/", path, at + ": Art/Characters 그림");
                string file = Path.GetFileNameWithoutExtension(path);
                StringAssert.StartsWith(id + "_", file, at + ": 그 캐릭터 그림");
                StringAssert.EndsWith("_" + CharacterExpressions.FileSuffix(expression), file, at + ": 그 표정 그림");
            }
        }

        [Test]
        public void CutData_EveryCharacterAndExpression_LinksToRealSprite()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterSpriteSet>(CatMergeTownOpeningSetup.CharacterSetPath);
            if (set == null) set = CatMergeTownOpeningSetup.EnsureCharacterSet();

            // 기본 대본 (모카 컷 3·4, 보리 컷 4)
            var pages = OpeningScript.DefaultPages();
            AssertAllFacesLinked(pages, set, "기본 대본");
            var faces = OpeningCast.ReferencedFaces(pages);
            Assert.IsTrue(faces.Exists(f => f.characterId == OpeningScript.MokaId), "모카가 나온다");
            Assert.IsTrue(faces.Exists(f => f.characterId == OpeningScript.BoriId), "주민(보리)이 나온다");

            // 출시 대본 에셋 (에디터를 열면 셋업이 최신 판으로 바꾼다 — 아직이면 여기서 같은 셋업을 부른다)
            var asset = AssetDatabase.LoadAssetAtPath<OpeningScript>(CatMergeTownOpeningSetup.ScriptPath);
            if (asset == null) Assert.Ignore("OpeningScript.asset 없음 (에디터 셋업이 만든다)");
            if (asset.scriptVersion < OpeningScript.CurrentScriptVersion) CatMergeTownOpeningSetup.UpgradeScriptIfOld();
            Assert.AreEqual(OpeningScript.CurrentScriptVersion, asset.scriptVersion);
            AssertAllFacesLinked(asset.pages, asset.characters, "OpeningScript.asset");
            Assert.AreEqual(CatMergeTownOpeningSetup.CharacterSetPath, AssetDatabase.GetAssetPath(asset.characters));
        }

        [Test]
        public void CharacterSet_HasMoka4Faces_AndNpcs2Faces_FromArtCharacters()
        {
            var set = CatMergeTownOpeningSetup.EnsureCharacterSet();
            // 콘텐츠 §2-2: 모카 표정 4 (기본·웃음·놀람·곤란)
            foreach (CharacterExpression e in System.Enum.GetValues(typeof(CharacterExpression)))
                Assert.IsNotNull(set.GetExact(OpeningScript.MokaId, e), "모카 " + CharacterExpressions.FileSuffix(e));
            // 주민 N01~N09 표정 2 (기본·웃음)
            for (int i = 1; i <= 9; i++)
            {
                string id = "N" + i.ToString("00");
                Assert.IsNotNull(set.GetExact(id, CharacterExpression.Normal), id + " 기본");
                Assert.IsNotNull(set.GetExact(id, CharacterExpression.Smile), id + " 웃음");
            }
        }

        [Test]
        public void MissingFace_IsNotSilentlyLinked()
        {
            var set = ScriptableObject.CreateInstance<CharacterSpriteSet>();
            _cleanup.Add(set);
            var normal = NewSprite("N01_보리_기본");
            set.characters.Add(new CharacterSpriteSet.Entry { characterId = B, normal = normal });
            Assert.IsNull(set.GetExact(B, CharacterExpression.Smile), "연결 검사는 대체하지 않는다");
            Assert.AreSame(normal, set.Resolve(B, CharacterExpression.Smile), "화면은 기본 표정으로 대체");
            Assert.IsNull(set.GetExact("N99", CharacterExpression.Normal), "없는 캐릭터");

            var missing = new List<string>();
            OpeningCast.ReferencedFaces(new List<OpeningScript.Page>
            {
                new OpeningScript.Page { lines = new List<OpeningScript.Line> { new OpeningScript.Line { speakerId = "N09", text = "x" } } },
            }, missing);
            Assert.AreEqual(1, missing.Count, "cast 에 없는 화자를 잡는다");
        }

        // ───────── 2) 화자 바뀜 → 말하는 캐릭터만 Talk ─────────

        [Test]
        public void SpeakerChange_OnlySpeakerTalks_OthersIdle()
        {
            var page = TwoSpeakerPage();
            string[] speakers = { A, B, null, A };
            for (int line = 0; line < speakers.Length; line++)
            {
                var poses = OpeningCast.EvaluateAll(page, line, line * 2f + 1f, 8f, 1f, null);
                Assert.AreEqual(2, poses.Count);
                foreach (var p in poses)
                {
                    var expected = p.CharacterId == speakers[line] ? CharacterAction.Talk : CharacterAction.Idle;
                    Assert.AreEqual(expected, p.Action, $"줄 {line + 1} {p.CharacterId}");
                }
            }
        }

        [Test]
        public void Talk_Bounces_Idle_Breathes()
        {
            var page = TwoSpeakerPage();
            var s = new CharacterMotionSettings();
            bool bounced = false, breathed = false;
            for (int i = 1; i < 40; i++)
            {
                float t = i * 0.05f;
                var talk = OpeningCast.Evaluate(page, page.cast[0], 0, t, 8f, t, s); // A 가 말함
                var idle = OpeningCast.Evaluate(page, page.cast[1], 0, t, 8f, t, s);
                Assert.AreEqual(CharacterAction.Talk, talk.Action);
                Assert.AreEqual(CharacterAction.Idle, idle.Action);
                Assert.GreaterOrEqual(talk.Offset.y, -Eps);
                Assert.LessOrEqual(talk.Offset.y, s.talkBounceHeight + Eps);
                if (talk.Offset.y > 1f) bounced = true;
                Assert.AreEqual(0f, idle.Offset.y, Eps, "대기는 제자리");
                Assert.LessOrEqual(Mathf.Abs(idle.Scale.y - 1f), s.breatheAmount + Eps);
                if (Mathf.Abs(idle.Scale.y - 1f) > Eps) breathed = true;
            }
            Assert.IsTrue(bounced, "말할 때 통통 튄다");
            Assert.IsTrue(breathed, "대기는 숨쉰다");
        }

        [Test]
        public void View_SpeakerChange_SwitchesTalkingCharacter_AndExpression()
        {
            var set = NewSet();
            var view = NewView(NewScript(new List<OpeningScript.Page> { TwoSpeakerPage() }, set));
            view.Play();

            view.Tick(1f); // 줄 1: A
            Assert.AreEqual(2, view.CurrentCast.Count);
            Assert.AreEqual(CharacterAction.Talk, view.CharacterActionOf(A));
            Assert.AreEqual(CharacterAction.Idle, view.CharacterActionOf(B));
            Assert.AreSame(set.GetExact(B, CharacterExpression.Normal), view.CharacterSpriteOf(B));
            Assert.AreSame(view.CharacterSpriteOf(A), view.CurrentPortrait, "말하는 캐릭터 그림");

            view.Tick(2f); // 3초 줄 2: B (웃음으로 바뀜)
            Assert.AreEqual(CharacterAction.Idle, view.CharacterActionOf(A));
            Assert.AreEqual(CharacterAction.Talk, view.CharacterActionOf(B));
            Assert.AreSame(set.GetExact(B, CharacterExpression.Smile), view.CharacterSpriteOf(B), "표정 바꾸기");

            view.Tick(2f); // 5초 줄 3: 내레이션 → 모두 대기
            Assert.AreEqual(CharacterAction.Idle, view.CharacterActionOf(A));
            Assert.AreEqual(CharacterAction.Idle, view.CharacterActionOf(B));
            Assert.IsNull(view.CurrentPortrait);
            Assert.AreSame(set.GetExact(B, CharacterExpression.Smile), view.CharacterSpriteOf(B), "바뀐 표정 유지");

            view.Tick(2f); // 7초 줄 4: A (곤란)
            Assert.AreEqual(CharacterAction.Talk, view.CharacterActionOf(A));
            Assert.AreEqual(CharacterAction.Idle, view.CharacterActionOf(B));
            Assert.AreSame(set.GetExact(A, CharacterExpression.Troubled), view.CharacterSpriteOf(A));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void DefaultScript_Cut3MokaSurprised_Cut4BoriTalksNormalThenSmile_MokaIdle()
        {
            var set = NewSet();
            var view = NewView(NewScript(OpeningScript.DefaultPages(), set));
            view.Play();

            view.Tick(11f); // 컷 3
            Assert.AreEqual(CharacterAction.Talk, view.CharacterActionOf(OpeningScript.MokaId));
            Assert.AreSame(set.GetExact(A, CharacterExpression.Surprised), view.CharacterSpriteOf(A), "모카 놀람");
            Assert.IsNull(view.CharacterActionOf(OpeningScript.BoriId), "컷 3 에 보리 없음");

            view.Tick(4f); // 15초 컷 4 줄 1
            Assert.AreEqual(CharacterAction.Idle, view.CharacterActionOf(A), "화자가 보리로 바뀜 → 모카 대기");
            Assert.AreEqual(CharacterAction.Talk, view.CharacterActionOf(B));
            Assert.AreSame(set.GetExact(B, CharacterExpression.Normal), view.CharacterSpriteOf(B));
            Assert.AreSame(set.GetExact(A, CharacterExpression.Normal), view.CharacterSpriteOf(A));

            view.Tick(3f); // 18초 줄 2
            Assert.AreSame(set.GetExact(B, CharacterExpression.Smile), view.CharacterSpriteOf(B), "보리 웃음");
            LogAssert.NoUnexpectedReceived();
        }

        // ───────── 등장·퇴장 ─────────

        [Test]
        public void EnterAndExit_Phases()
        {
            var s = new CharacterMotionSettings();
            var m = new CastMember { characterId = A, enter = CharacterEntrance.SlideLeft, exit = CharacterEntrance.Fade };
            var page = new OpeningScript.Page { duration = 4f, cast = new List<CastMember> { m } };

            var p0 = OpeningCast.Evaluate(page, m, 0, 0f, 4f, 0f, s);
            Assert.AreEqual(CharacterPhase.Entering, p0.Phase);
            Assert.AreEqual(-s.slideDistance, p0.Offset.x, Eps, "왼쪽 밖에서 시작");
            Assert.AreEqual(0f, p0.Alpha, Eps);

            var p1 = OpeningCast.Evaluate(page, m, 0, 2f, 4f, 2f, s);
            Assert.AreEqual(CharacterPhase.Shown, p1.Phase);
            Assert.AreEqual(0f, p1.Offset.x, Eps);
            Assert.AreEqual(1f, p1.Alpha, Eps);

            var p2 = OpeningCast.Evaluate(page, m, 0, 4f - s.exitSec * 0.5f, 4f, 3f, s);
            Assert.AreEqual(CharacterPhase.Exiting, p2.Phase);
            Assert.AreEqual(0.5f, p2.Alpha, 0.01f);

            var p3 = OpeningCast.Evaluate(page, m, 0, 4f, 4f, 4f, s);
            Assert.AreEqual(CharacterPhase.Hidden, p3.Phase);
            Assert.IsFalse(p3.IsVisible);

            var pop = new CastMember { characterId = A, enter = CharacterEntrance.Pop };
            Assert.AreEqual(s.popFromScale, OpeningCast.Evaluate(page, pop, 0, 0f, 4f, 0f, s).Scale.y, 0.05f, "작게 시작");
        }

        // ───────── 3) 스킵·컷 넘김 정리 ─────────

        [Test]
        public void Skip_ClearsCharacters_NoLeftoverMotion([Values(9.1f, 11f, 14.1f, 17f)] float skipAt)
        {
            var view = NewView(NewScript(OpeningScript.DefaultPages(), NewSet()));
            view.Play();
            view.Tick(skipAt);
            Assert.Greater(view.VisibleCharacterCount, 0, $"{skipAt}초: 캐릭터가 움직이는 중");
            Assert.Greater(view.AnimatingCharacterSlotCount, 0);

            Assert.IsTrue(view.Skip());
            Assert.IsFalse(view.IsPlaying);
            Assert.AreEqual(0, view.VisibleCharacterCount, "스킵 → 캐릭터 꺼짐");
            Assert.AreEqual(0, view.AnimatingCharacterSlotCount, "스킵 → 기본 자세, 남는 트윈 없음");
            Assert.AreEqual(0, view.CurrentCast.Count);

            view.Tick(1f); // 끝난 뒤 시간이 흘러도 다시 움직이지 않는다
            Assert.AreEqual(0, view.AnimatingCharacterSlotCount);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void CutChange_OldCutCharactersCleared_NoLeftoverMotion()
        {
            var view = NewView(NewScript(OpeningScript.DefaultPages(), NewSet()));
            view.Play();

            view.Tick(11f); // 컷 3: 모카 1명
            Assert.AreEqual(1, view.VisibleCharacterCount);

            view.Tick(3.5f); // 14.5초 컷 4: 모카·보리 (컷 3 은 전환 없이 바뀜 → 앞 층 없음)
            Assert.AreEqual(2, view.CurrentCast.Count);
            Assert.AreEqual(2, view.VisibleCharacterCount, "컷 3 의 모카가 겹쳐 남지 않는다");

            view.Tick(6.0f); // 20.5초 컷 5 디졸브 중: 앞 층에 컷 4 끝 모습만, 지금 컷은 캐릭터 없음
            Assert.AreEqual(0, view.CurrentCast.Count);
            Assert.AreEqual(2, view.PrevCast.Count, "디졸브 동안 앞 컷 캐릭터는 컷 끝 모습으로 겹쳐 보인다");

            view.Tick(1.0f); // 21.5초 디졸브 끝 → 캐릭터 정리
            Assert.AreEqual(0, view.VisibleCharacterCount, "컷 넘김 뒤 캐릭터 없음");
            Assert.AreEqual(0, view.AnimatingCharacterSlotCount, "컷 넘김 뒤 남는 움직임 없음");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void TapAdvance_ToNextCut_ResetsCharacters()
        {
            var view = NewView(NewScript(OpeningScript.DefaultPages(), NewSet()));
            view.Play();
            view.Tick(16f); // 컷 4 줄 1
            Assert.AreEqual(2, view.VisibleCharacterCount);
            view.Advance(); // 줄 2
            view.Advance(); // 컷 5
            Assert.AreEqual(4, view.Player.PageIndex, "컷 5");
            view.Tick(1.5f); // 전환 끝
            Assert.AreEqual(0, view.VisibleCharacterCount);
            Assert.AreEqual(0, view.AnimatingCharacterSlotCount);
        }

        [Test]
        public void NoUiTween_IsUsedForCharacters()
        {
            var view = NewView(NewScript(OpeningScript.DefaultPages(), NewSet()));
            view.Play();
            view.Tick(15f);
            var rt = view.CharacterRectOf(B);
            Assert.IsNotNull(rt);
            Assert.IsFalse(UiTween.IsMoving(rt));
            Assert.IsFalse(UiTween.IsLooping(rt));
        }
    }
}
