using CatMergeTown.Data;
using CatMergeTown.Opening;
using CatMergeTown.Save;
using CatMergeTown.Tutorial;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-086 완료 기준: 출시 대본(Data/OpeningScript.asset) 기준 통합 확인.
    /// - 컷 1~4 그림이 모두 연결되어 있고 1080x1920 (규격표 §5 오프닝 컷, Art/Opening 임포트 규칙)
    /// - 에셋 TotalDuration 23초 ≤ 30초
    /// - 처음 실행: 23초 재생 뒤 로비 (T-095, 마을 1 핀 → 튜토리얼 1단계), 0·10·22초에 SKIP 해도 같은 화면
    /// - 컷 그림은 화면을 꽉 채운다 (Envelope) → 세로 화면 빈 띠 없음, 흔들림 컷도 가장자리가 비지 않음
    /// 화면 묶음(Launch)은 OpeningBoardHandoffTests.cs 의 것을 쓴다.
    /// </summary>
    public partial class OpeningBoardHandoffTests
    {
        private const int CutWidth = 1080;
        private const int CutHeight = 1920;
        private const string OpeningArtFolder = "Assets/CatMergeTown/Art/Opening/";

        private static OpeningScript LoadShippedOpening()
        {
            var asset = AssetDatabase.LoadAssetAtPath<OpeningScript>(OpeningScriptPath);
            Assert.IsNotNull(asset, "Data/OpeningScript.asset");
            return asset;
        }

        [Test]
        public void ShippedOpening_HasFiveCuts_Cuts1To4Are1080x1920FromArtOpening()
        {
            var asset = LoadShippedOpening();
            Assert.AreEqual(OpeningScript.CurrentScriptVersion, asset.scriptVersion, "대본 판 = 최신 (셋업이 다시 덮어쓰지 않음)");
            Assert.AreEqual(5, asset.pages.Count, "안 A 5컷");
            for (int i = 0; i < 4; i++)
            {
                var cut = asset.pages[i].cut;
                Assert.IsNotNull(cut, $"컷 {i + 1} 그림");
                string path = AssetDatabase.GetAssetPath(cut);
                StringAssert.StartsWith(OpeningArtFolder, path, $"컷 {i + 1} 은 Art/Opening 그림");
                Assert.AreEqual(CutWidth, (int)cut.rect.width, $"컷 {i + 1} 가로 ({path})");
                Assert.AreEqual(CutHeight, (int)cut.rect.height, $"컷 {i + 1} 세로 ({path})");
                Assert.AreEqual(CutWidth, cut.texture.width, $"컷 {i + 1} 텍스처가 줄지 않음 (최대 크기 ≥ 1920)");
                Assert.AreEqual(CutHeight, cut.texture.height, $"컷 {i + 1} 텍스처가 줄지 않음 (최대 크기 ≥ 1920)");

                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, $"{path} Sprite");
                Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode, $"{path} Single");
                Assert.AreEqual(200f, importer.spritePixelsPerUnit, 0.001f, $"{path} PPU 200 (규격표 §2 Art/Opening)");
                Assert.IsFalse(importer.mipmapEnabled, $"{path} Mipmap 끔");
            }
            // 컷 5 = 마을 1 보드 배경 (T-084)
            // T-054: 보드 배경은 Addressables(마을 그룹)에서 불러오므로 컷 5 는 그림을 직접 들지 않고 BoardBackgroundSet 주소로 그린다
            Assert.IsTrue(asset.pages[4].useBoardBackground);
            Assert.IsNull(asset.pages[4].cut, "컷 5 cut 은 비어 있다 (보드 배경 직접 참조 = 번들 중복 포함)");
            Assert.IsNotNull(asset.boardBackgrounds, "컷 5 는 보드 배경 세트로 그린다");
            Assert.AreEqual(Village1BackgroundPath, AssetDatabase.GetAssetPath(asset.boardBackgrounds.GetBackground(Village1)));
        }

        [Test]
        public void ShippedOpening_DirectionAndLines_MatchDefaultScript()
        {
            var asset = LoadShippedOpening();
            var expected = OpeningScript.DefaultPages();
            Assert.AreEqual(expected.Count, asset.pages.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                var a = asset.pages[i];
                var e = expected[i];
                string at = $"컷 {i + 1}";
                Assert.AreEqual(e.duration, a.duration, 1e-4f, at + " 길이");
                Assert.AreEqual(e.ZoomFromOrOne, a.ZoomFromOrOne, 1e-4f, at + " zoomFrom");
                Assert.AreEqual(e.ZoomToOrOne, a.ZoomToOrOne, 1e-4f, at + " zoomTo");
                Assert.AreEqual(e.shake, a.shake, 1e-4f, at + " 흔들림");
                Assert.AreEqual(e.transitionIn, a.transitionIn, at + " 전환");
                Assert.AreEqual(e.rain, a.rain, at + " 비");
                CollectionAssert.AreEqual(e.lightningTimes, a.lightningTimes, at + " 번개");
                Assert.AreEqual(e.useBoardBackground, a.useBoardBackground, at + " 보드 배경");
                Assert.AreEqual(e.revealBoard, a.revealBoard, at + " 보드 드러남");
                Assert.AreEqual(e.sparkle, a.sparkle, at + " 반짝임");
                Assert.AreEqual(e.LineCount, a.LineCount, at + " 대사 줄 수");
                for (int l = 0; l < e.LineCount; l++)
                {
                    Assert.AreEqual(e.GetLine(l).speaker ?? "", a.GetLine(l).speaker ?? "", $"{at} 줄 {l + 1} 말하는 사람");
                    Assert.AreEqual(e.GetLine(l).text ?? "", a.GetLine(l).text ?? "", $"{at} 줄 {l + 1} 대사");
                }
            }
            // 컷 4 보리 표정: 기본 → 웃음
            Assert.AreEqual("N01_보리_기본", asset.pages[3].lines[0].portrait.name);
            Assert.AreEqual("N01_보리_웃음", asset.pages[3].lines[1].portrait.name);
            Assert.IsNotNull(asset.sparkleSprite, "첫 생산기 반짝임 fx_sparkle");
            Assert.IsNotNull(asset.boardBackgrounds, "보드 배경 세트");
            Assert.IsNotNull(asset.textBoxSprite, "대사 상자 틀");
        }

        [Test]
        public void ShippedOpening_TotalDuration_Is23_AndAtMost30()
        {
            var asset = LoadShippedOpening();
            Assert.AreEqual(23f, asset.TotalDuration, 1e-4f, "안 A 23초");
            Assert.LessOrEqual(asset.TotalDuration, 30f, "30초 이내");
            var shipped = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CatMergeTown/Data/GameConfig.asset");
            if (shipped != null) Assert.LessOrEqual(asset.TotalDuration, shipped.openingMaxSec, "GameConfig.openingMaxSec");
            Assert.AreEqual(23f, new OpeningPlayer(asset.pages, 30f, true).Duration, 1e-3f, "재생기 길이도 23초");
        }

        [Test]
        public void ShippedOpening_FirstLaunch_Plays23Seconds_ThenLobby()
        {
            _config.openingSkippable = true;
            var s = Launch(new MemorySaveStorage(), LoadShippedOpening());
            Assert.IsTrue(s.Opening.TryAutoPlay(), "첫 실행 = 오프닝 재생");

            TickUntil(s.Opening, 22.9f);
            Assert.IsTrue(s.Opening.IsPlaying, "22.9초: 아직 재생 중");
            PlayToEnd(s.Opening);
            Assert.AreEqual(23f, s.Opening.Player.Elapsed, 0.11f, "23초 재생 뒤 끝남");

            Assert.AreEqual(OpeningExitScreen.Lobby, s.Opening.ExitScreen, "다음 화면 = 로비 (T-095)");
            Assert.IsTrue(s.Lobby.IsShown, "로비");
            Assert.IsTrue(s.Lobby.TapPin(Village1), "로비에서 마을 1 입장");
            Assert.AreEqual(Village1, s.View.VillageId);
            Assert.IsTrue(s.Guide.Flow != null && s.Guide.Flow.IsActive, "튜토리얼 진행 중");
            Assert.AreEqual(TutorialStep.OrderIntro, s.Guide.Flow.Step, "튜토리얼 1단계");
            Quit(s);
        }

        [Test]
        public void ShippedOpening_SkipAt0_10_22Seconds_SameTutorialStartAsWatchingToEnd()
        {
            _config.openingSkippable = true;
            var full = Launch(new MemorySaveStorage(), LoadShippedOpening());
            Assert.IsTrue(full.Opening.TryAutoPlay());
            PlayToEnd(full.Opening);
            string expected = ExitState(full);
            Quit(full);

            foreach (float t in new[] { 0f, 10f, 22f })
            {
                var s = Launch(new MemorySaveStorage(), LoadShippedOpening());
                Assert.IsTrue(s.Opening.TryAutoPlay());
                if (t > 0f) TickUntil(s.Opening, t);
                Assert.IsTrue(s.Opening.IsPlaying, $"{t}초: 재생 중");
                Assert.IsTrue(s.Opening.IsSkipButtonVisible, $"{t}초: SKIP 버튼 보임");
                s.Opening.SkipButton.onClick.Invoke();
                Assert.IsFalse(s.Opening.IsPlaying, $"{t}초: 스킵으로 끝남");
                Assert.AreEqual(expected, ExitState(s), $"{t}초 SKIP → 끝까지 봤을 때와 같은 화면 (로비)");
                Assert.AreEqual(OpeningExitScreen.Lobby, s.Opening.ExitScreen, $"{t}초 SKIP → 로비");
                Assert.AreEqual(TutorialStep.OrderIntro, s.Guide.Flow.Step, $"{t}초 SKIP → 튜토리얼 1단계");
                Quit(s);
            }
        }

        [Test]
        public void ShippedOpening_EveryCut_FillsScreenWithEnvelope()
        {
            var asset = LoadShippedOpening();
            var s = Launch(new MemorySaveStorage(), asset);
            Assert.IsTrue(s.Opening.TryAutoPlay());
            // 각 컷 가운데 시각 (컷 1~5: 0~4, 4~9, 9~14, 14~20, 20~23)
            float[] mids = { 2f, 6.5f, 11.5f, 17f, 21.5f };
            float elapsed = 0f;
            for (int i = 0; i < mids.Length; i++)
            {
                TickUntil(s.Opening, mids[i] - elapsed);
                elapsed = mids[i];
                Assert.IsTrue(s.Opening.IsShowingCut, $"컷 {i + 1}: 그림 표시 (텍스트 오프닝 배경색 아님)");
                Assert.IsTrue(s.Opening.IsCutEnvelope, $"컷 {i + 1}: Envelope 로 화면을 꽉 채움 → 빈 띠 없음");
                var sprite = s.Opening.CurrentCutSprite;
                Assert.AreEqual(sprite.rect.width / sprite.rect.height, s.Opening.CurrentCutAspect, 1e-4f, $"컷 {i + 1}: 그림 비율 유지");
            }
            Quit(s);
        }

        [Test]
        public void ShakeCoverScale_KeepsEdgesCovered_AtMaxShake()
        {
            var page = new OpeningScript.Page { shake = 12f };
            foreach (var stage in new[] { new Vector2(1080f, 1920f), new Vector2(1080f, 2400f), new Vector2(1440f, 1920f) })
            {
                float scale = OpeningTimeline.ShakeCoverScale(page, stage);
                Assert.GreaterOrEqual((scale - 1f) * stage.x / 2f, page.shake - 1e-4f, $"{stage} 가로 여유 ≥ 흔들림");
                Assert.GreaterOrEqual((scale - 1f) * stage.y / 2f, page.shake - 1e-4f, $"{stage} 세로 여유 ≥ 흔들림");
                Assert.Less(scale, 1.05f, "살짝만 키운다");
            }
            Assert.AreEqual(1f, OpeningTimeline.ShakeCoverScale(new OpeningScript.Page(), new Vector2(1080f, 1920f)), "흔들림 없음 = 1");
            Assert.AreEqual(1f, OpeningTimeline.ShakeCoverScale(page, Vector2.zero), "크기 모름 = 1");
        }
    }
}
