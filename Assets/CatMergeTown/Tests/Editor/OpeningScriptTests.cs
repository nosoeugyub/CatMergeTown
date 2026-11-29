using System.Collections.Generic;
using CatMergeTown.Data;
using CatMergeTown.Opening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace CatMergeTown.Tests
{
    /// <summary>T-081 OpeningScript 컷별 연출 필드와 안 A 5컷·23초 대본.</summary>
    public class OpeningScriptTests
    {
        private const string AssetPath = "Assets/CatMergeTown/Data/OpeningScript.asset";
        private readonly List<Object> _cleanup = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private T New<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _cleanup.Add(o);
            return o;
        }

        [Test]
        public void DefaultPages_HasFiveCuts_WithDurations_4_5_5_6_3()
        {
            var pages = OpeningScript.DefaultPages();
            Assert.AreEqual(5, pages.Count, "컷 5개");
            var expected = new[] { 4f, 5f, 5f, 6f, 3f };
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], pages[i].duration, 0.0001f, $"컷 {i + 1} 길이");
        }

        [Test]
        public void TotalDuration_Is23Seconds_AndWithinOpeningMaxSec()
        {
            var script = New<OpeningScript>();
            script.pages = OpeningScript.DefaultPages();
            Assert.AreEqual(23f, script.TotalDuration, 0.0001f);

            var config = New<GameConfig>();
            Assert.LessOrEqual(script.TotalDuration, config.openingMaxSec, "GameConfig 기본값");
            Assert.LessOrEqual(script.TotalDuration, 30f);

            var shipped = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CatMergeTown/Data/GameConfig.asset");
            if (shipped != null) Assert.LessOrEqual(script.TotalDuration, shipped.openingMaxSec, "GameConfig.asset");
        }

        [Test]
        public void Cut1_ShakesAndRains_Cut2_FadesInAndZoomsOut_Cut5_Dissolves()
        {
            var pages = OpeningScript.DefaultPages();
            Assert.Greater(pages[0].shake, 0f, "컷 1 흔들림");
            Assert.IsTrue(pages[0].rain, "컷 1 비");
            Assert.AreEqual(OpeningTransition.Fade, pages[1].transitionIn, "컷 2 페이드인");
            Assert.Greater(pages[1].zoomFrom, pages[1].zoomTo, "컷 2 줌아웃");
            Assert.AreEqual(OpeningTransition.Dissolve, pages[4].transitionIn, "컷 5 디졸브");
        }

        [Test]
        public void Cut4_HasTwoLines_BothSpokenByBori()
        {
            var page = OpeningScript.DefaultPages()[3];
            Assert.IsTrue(page.HasLines);
            Assert.AreEqual(2, page.lines.Count, "대사 2줄");
            foreach (var line in page.lines) Assert.AreEqual("보리", line.speaker);
        }

        [Test]
        public void EachCutText_MatchesRequestTableExactly()
        {
            var pages = OpeningScript.DefaultPages();
            Assert.AreEqual("그날 밤, 큰 태풍이 지나갔어요.", pages[0].text);
            Assert.AreEqual("아침이 되자… 마을은 엉망이 되었어요.", pages[1].text);
            Assert.AreEqual("여기가… 할머니가 말한 마을?", pages[2].text);
            Assert.AreEqual("모카야, 부서진 물건 두 개를 합치면 더 좋은 물건이 돼!", pages[3].lines[0].text);
            Assert.AreEqual("같이 마을을 고쳐 줄래?", pages[3].lines[1].text);
            Assert.AreEqual("", pages[4].text, "컷 5 는 문구 없음 (보드 배경 디졸브)");
            Assert.IsFalse(pages[4].HasLines);
        }

        [Test]
        public void Page_WithoutLines_FallsBackToSpeakerAndText()
        {
            var page = OpeningScript.DefaultPages()[2];
            Assert.AreEqual(1, page.LineCount);
            var line = page.GetLine(0);
            Assert.AreEqual("모카", line.speaker);
            Assert.AreEqual("여기가… 할머니가 말한 마을?", line.text);
        }

        [Test]
        public void OldFormatData_WithoutNewFields_LoadsWithDefaults()
        {
            // T-023 시절 에셋과 같은 모양 (새 필드 없음)
            const string oldJson = "{\"pages\":[{\"speaker\":\"\",\"text\":\"a\"},{\"speaker\":\"모카\",\"text\":\"b\"}],\"skipLabel\":\"스킵\"}";
            var script = New<OpeningScript>();
            // 에디터의 CreateInstance 는 Reset() 을 불러 5컷 대본·scriptVersion 을 미리 채울 수 있다.
            // FromJsonOverwrite 는 JSON 에 없는 필드와 기존 목록 원소를 그대로 두므로, 디스크에서 막 읽은 예전 에셋처럼 비운다.
            script.pages = new List<OpeningScript.Page>();
            script.scriptVersion = 0;
            JsonUtility.FromJsonOverwrite(oldJson, script);

            Assert.AreEqual(2, script.pages.Count);
            Assert.AreEqual(0, script.scriptVersion, "예전 대본 판");
            foreach (var p in script.pages)
            {
                Assert.AreEqual(0f, p.duration);
                Assert.AreEqual(1f, p.ZoomFromOrOne);
                Assert.AreEqual(1f, p.ZoomToOrOne);
                Assert.AreEqual(0f, p.shake);
                Assert.AreEqual(OpeningTransition.None, p.transitionIn);
                Assert.IsFalse(p.rain);
                Assert.AreEqual(1, p.LineCount, "lines 가 비면 한 줄");
            }
            Assert.AreEqual(0f, script.TotalDuration);

            // 길이가 없는 예전 대본은 openingMaxSec 를 컷 수로 나눠 재생한다
            var player = new OpeningPlayer(script.pages, 30f, true);
            Assert.AreEqual(30f, player.Duration, 0.001f);
            Assert.AreEqual("b", new OpeningPlayer(script.pages, 30f, true).Pages[1].GetLine(0).text);
        }

        [Test]
        public void ShippedAsset_OpensWithoutErrors_AndNewFieldsHaveValidValues()
        {
            var asset = AssetDatabase.LoadAssetAtPath<OpeningScript>(AssetPath);
            if (asset == null) Assert.Ignore("OpeningScript.asset 아직 없음 (에디터를 열면 셋업이 만든다)");
            Assert.IsNotNull(asset.pages);
            Assert.Greater(asset.pages.Count, 0);
            foreach (var p in asset.pages)
            {
                Assert.IsNotNull(p);
                Assert.GreaterOrEqual(p.duration, 0f);
                Assert.Greater(p.ZoomFromOrOne, 0f);
                Assert.Greater(p.ZoomToOrOne, 0f);
                Assert.GreaterOrEqual(p.shake, 0f);
                Assert.GreaterOrEqual(p.LineCount, 1);
            }
            var player = new OpeningPlayer(asset.pages, 30f, true);
            Assert.LessOrEqual(player.Duration, 30f);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
