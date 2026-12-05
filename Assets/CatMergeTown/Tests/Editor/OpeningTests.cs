using System.Collections.Generic;
using System.IO;
using CatMergeTown.Data;
using CatMergeTown.Opening;
using CatMergeTown.Save;
using CatMergeTown.Villages;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace CatMergeTown.Tests
{
    /// <summary>T-023 오프닝: 첫 실행 자동 재생·30초 이내·스킵·두 번째 실행부터 안 나옴·컷 그림 없이 텍스트 재생.</summary>
    public class OpeningTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private GameConfig NewConfig()
        {
            var c = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(c);
            return c;
        }

        private GameDatabase LoadDb(GameConfig config)
        {
            var db = GameDatabase.FromCsv(config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            CollectionAssert.IsEmpty(db.LoadIssues, string.Join("\n", db.LoadIssues));
            return db;
        }

        private OpeningView NewView(OpeningScript script, GameConfig config)
        {
            var go = new GameObject("Opening", typeof(RectTransform));
            _cleanup.Add(go);
            var view = go.AddComponent<OpeningView>();
            view.Script = script;
            view.Config = config;
            return view;
        }

        // ───────── 길이 (30초 이내) ─────────

        [Test]
        public void Config_OpeningLength_IsWithin30Seconds()
        {
            Assert.LessOrEqual(NewConfig().openingMaxSec, 30f, "기본값");
            Assert.IsTrue(NewConfig().openingSkippable, "기본값 스킵 가능");

            var asset = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CatMergeTown/Data/GameConfig.asset");
            if (asset != null)
            {
                Assert.LessOrEqual(asset.openingMaxSec, 30f, "GameConfig.asset");
                Assert.Greater(asset.openingMaxSec, 0f);
                Assert.IsTrue(asset.openingSkippable, "콘텐츠 §2-5 스킵 가능");
            }
        }

        [Test]
        public void Player_EndsByItselfWithinConfiguredDuration()
        {
            var config = NewConfig();
            var player = new OpeningPlayer(OpeningScript.DefaultPages(), config.openingMaxSec, true);
            int finished = 0;
            player.Finished += () => finished++;

            var seen = new List<int> { player.PageIndex };
            player.PageChanged += p => seen.Add(p);
            float t = 0f;
            while (!player.IsFinished && t < 60f)
            {
                player.Tick(0.1f);
                t += 0.1f;
            }

            Assert.IsTrue(player.IsFinished);
            Assert.LessOrEqual(t, 30f + 0.01f, "30초 이내에 끝난다");
            Assert.AreEqual(23f, player.Duration, 0.001f, "안 A 컷 길이 합 23초");
            Assert.AreEqual(1, finished, "끝 이벤트 1회");
            Assert.IsFalse(player.WasSkipped);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, seen, "5컷을 차례로 보여 준다");
        }

        [Test]
        public void Player_TapAdvancesLinesThenPages_AndLastTapFinishes()
        {
            var player = new OpeningPlayer(OpeningScript.DefaultPages(), 30f, true);
            player.Advance();
            Assert.AreEqual(1, player.PageIndex);
            player.Advance();
            Assert.AreEqual(2, player.PageIndex);
            player.Advance();
            Assert.AreEqual(3, player.PageIndex);
            Assert.AreEqual(0, player.LineIndex, "컷 4 첫 줄");
            player.Advance();
            Assert.AreEqual(3, player.PageIndex, "컷 4 둘째 줄 (같은 컷)");
            Assert.AreEqual(1, player.LineIndex);
            player.Advance();
            Assert.AreEqual(4, player.PageIndex);
            Assert.IsFalse(player.IsFinished);
            player.Advance();
            Assert.IsTrue(player.IsFinished);
        }

        [Test]
        public void Player_UsesPerPageDurations()
        {
            var player = new OpeningPlayer(OpeningScript.DefaultPages(), 30f, true);
            player.Tick(3.9f);
            Assert.AreEqual(0, player.PageIndex, "컷 1 은 4초");
            player.Tick(0.2f);
            Assert.AreEqual(1, player.PageIndex);
            player.Tick(10f); // 14.1초
            Assert.AreEqual(3, player.PageIndex, "컷 4 는 14~20초");
            Assert.AreEqual(0, player.LineIndex);
            player.Tick(3f); // 17.1초 → 컷 4 안 3.1초 (6초 / 2줄)
            Assert.AreEqual(3, player.PageIndex);
            Assert.AreEqual(1, player.LineIndex, "보리 둘째 줄");
            Assert.AreEqual("같이 마을을 고쳐 줄래?", player.CurrentLine.text);
            player.Tick(3f); // 20.1초
            Assert.AreEqual(4, player.PageIndex);
        }

        [Test]
        public void Player_ScalesDownWhenPagesExceedMax_AndSplitsEvenlyForLegacyPages()
        {
            var pages = OpeningScript.DefaultPages();
            var capped = new OpeningPlayer(pages, 11.5f, true);
            Assert.AreEqual(11.5f, capped.Duration, 0.001f, "합이 상한을 넘으면 상한까지 줄인다");
            Assert.AreEqual(2f, capped.PageDurationAt(0), 0.001f, "비율 유지 (4초 → 2초)");

            var legacy = new List<OpeningScript.Page>
            {
                new OpeningScript.Page { text = "a" }, new OpeningScript.Page { text = "b" }, new OpeningScript.Page { text = "c" },
            };
            var even = new OpeningPlayer(legacy, 30f, true);
            Assert.AreEqual(30f, even.Duration, 0.001f, "길이가 없는 예전 에셋: openingMaxSec");
            Assert.AreEqual(10f, even.PageDurationAt(1), 0.001f, "컷 수로 똑같이 나눈다");
        }

        [Test]
        public void Player_Skip_FinishesImmediately()
        {
            var player = new OpeningPlayer(OpeningScript.DefaultPages(), 30f, true);
            int finished = 0;
            player.Finished += () => finished++;
            player.Tick(1f);

            Assert.IsTrue(player.Skip());
            Assert.IsTrue(player.IsFinished);
            Assert.IsTrue(player.WasSkipped);
            Assert.AreEqual(1, finished);
            Assert.IsFalse(player.Skip(), "두 번 스킵되지 않는다");
            Assert.AreEqual(1, finished);
        }

        [Test]
        public void Player_NotSkippable_IgnoresSkip()
        {
            var player = new OpeningPlayer(OpeningScript.DefaultPages(), 30f, false);
            Assert.IsFalse(player.Skip());
            Assert.IsFalse(player.IsFinished);
        }

        // ───────── 첫 실행 기록 ─────────

        [Test]
        public void FirstLaunch_AutoPlays_IntoVillage1_ThenSecondLaunchDoesNot()
        {
            var config = NewConfig();
            var db = LoadDb(config);
            var storage = new MemorySaveStorage();

            // 첫 실행: 저장본 없음 → 첫 마을을 새로 시작하고 오프닝 자동 재생
            var save = new GameSaveService(storage);
            var plan = SaveStartup.Prepare(save, new VillageProgressService(db, save.ProgressStore));
            Assert.AreEqual(StartLocation.Village, plan.Location);
            Assert.AreEqual(db.Villages[0].VillageId, plan.VillageId, "마을 1");
            Assert.IsTrue(OpeningRules.ShouldAutoPlay(save.Data, plan), "첫 실행 → 자동 재생");

            Assert.IsTrue(save.MarkOpeningSeen());
            Assert.IsTrue(save.FlushIfDirty());

            // 두 번째 실행: 저장본에서 기록을 읽어 자동 재생하지 않는다 (마을 진행 저장이 없어도)
            var save2 = new GameSaveService(storage);
            Assert.IsTrue(save2.LoadedFromStorage);
            Assert.IsTrue(save2.Data.openingSeen);
            var plan2 = SaveStartup.Prepare(save2, new VillageProgressService(db, save2.ProgressStore));
            Assert.IsFalse(OpeningRules.ShouldAutoPlay(save2.Data, plan2), "두 번째 실행 → 자동 재생 안 함");
            Assert.IsFalse(save2.MarkOpeningSeen(), "이미 기록됨");
        }

        [Test]
        public void Rules_DoNotAutoPlay_ForRestoredVillageOrLobby()
        {
            var data = new SaveData();
            Assert.IsFalse(OpeningRules.ShouldAutoPlay(data, new StartPlan(StartLocation.Village, "V01", true, null)),
                "저장된 마을을 이어 하는 기존 플레이어");
            Assert.IsFalse(OpeningRules.ShouldAutoPlay(data, new StartPlan(StartLocation.Lobby, "V02", false, null)),
                "로비 시작");
            data.progress.completedIds.Add("V01");
            Assert.IsFalse(OpeningRules.ShouldAutoPlay(data, new StartPlan(StartLocation.Village, "V02", false, null)),
                "이미 마을을 완료한 플레이어");
            Assert.IsFalse(OpeningRules.ShouldAutoPlay(null, new StartPlan(StartLocation.Village, "V01", false, null)));
        }

        [Test]
        public void DeleteAll_ResetsOpeningRecord()
        {
            var save = new GameSaveService(new MemorySaveStorage());
            save.MarkOpeningSeen();
            save.Flush();
            save.DeleteAll();
            Assert.IsFalse(save.Data.openingSeen, "저장 삭제(디버그) 후에는 다시 첫 실행");
        }

        // ───────── 화면 ─────────

        [Test]
        public void View_WithoutScriptAndCutArt_PlaysTextOnly_WithoutErrors()
        {
            var view = NewView(null, NewConfig());
            bool? skipped = null;
            view.Finished += s => skipped = s;

            view.Play();
            Assert.IsTrue(view.IsShown);
            Assert.IsTrue(view.IsPlaying);
            Assert.IsFalse(view.IsShowingCut, "컷 그림 없음 → 텍스트");
            Assert.AreEqual("그날 밤, 큰 태풍이 지나갔어요.", view.CurrentText);

            view.Tick(30f);
            Assert.IsFalse(view.IsShown, "끝나면 닫혀 마을 1 이 보인다");
            Assert.AreEqual(false, skipped);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void View_ScriptWithMissingCuts_FallsBackToText_PerPage()
        {
            var script = ScriptableObject.CreateInstance<OpeningScript>();
            _cleanup.Add(script);
            script.pages = OpeningScript.DefaultPages();
            var tex = new Texture2D(4, 4);
            _cleanup.Add(tex);
            var sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            _cleanup.Add(sprite);
            script.pages[1].cut = sprite; // 2장면만 그림이 있다

            var view = NewView(script, NewConfig());
            view.Play();
            Assert.IsFalse(view.IsShowingCut, "1장면: 그림 없음");
            view.Advance();
            Assert.IsTrue(view.IsShowingCut, "2장면: 컷 그림 교체 표시");
            view.Advance();
            Assert.IsFalse(view.IsShowingCut, "3장면: 그림 없음");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void View_Skip_ClosesImmediately()
        {
            var view = NewView(null, NewConfig());
            bool? skipped = null;
            view.Finished += s => skipped = s;
            view.Play();
            view.Tick(2f);

            Assert.IsTrue(view.Skip());
            Assert.IsFalse(view.IsShown, "스킵 즉시 닫힘 → 마을 1");
            Assert.AreEqual(true, skipped);
        }

        [Test]
        public void ShippedOpeningScript_IfUpgraded_HasFiveTimedPages()
        {
            var asset = AssetDatabase.LoadAssetAtPath<OpeningScript>("Assets/CatMergeTown/Data/OpeningScript.asset");
            if (asset == null) Assert.Ignore("OpeningScript.asset 아직 없음 (에디터를 열면 셋업이 만든다)");
            if (asset.scriptVersion < OpeningScript.CurrentScriptVersion)
                Assert.Ignore("OpeningScript.asset 이 아직 예전 대본 (에디터를 열면 셋업이 안 A 5컷으로 바꾼다)");
            Assert.AreEqual(5, asset.pages.Count);
            Assert.AreEqual(23f, asset.TotalDuration, 0.001f);
            Assert.AreEqual(2, asset.pages[3].lines.Count, "보리 대사 2줄");
        }
    }
}
