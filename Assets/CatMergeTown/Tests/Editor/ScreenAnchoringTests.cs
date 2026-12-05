using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Ads;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Editor;
using CatMergeTown.Energy;
using CatMergeTown.Hud;
using CatMergeTown.Lobby;
using CatMergeTown.Opening;
using CatMergeTown.Orders;
using CatMergeTown.Tutorial;
using CatMergeTown.UI;
using CatMergeTown.Villages;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-049 완료 기준: 보드 화면을 뺀 화면(타이틀·로비·증강·마을 완료·광고 팝업 2종·가짜 광고·튜토리얼·오프닝)이
    /// 16:9 · 18:9 · 19.5:9 · 20:9 (LayoutRatio.All, 노치·홈 바 안전 영역 포함)에서
    ///   - 버튼·카드·대사 창이 안전 영역 안에 있고 서로 겹치지 않는다
    ///   - 증강 카드 3장(테두리 포함)이 화면 가로 안에 다 들어간다
    ///   - 배경·덮개(FullBleedRect)와 배경 그림(Envelope)이 화면 전체를 빈 여백 없이 덮는다
    /// main 의 T-087(타이틀 "화면을 터치하여 시작" 숨쉬기 문구)·T-090(튜토리얼 상자 위치 규칙) 위에서 확인한다.
    /// 사각형은 앵커·오프셋으로 계산한다 (SafeAreaMath.RectIn) — Game 뷰 크기·Canvas 갱신·그래픽 장치(-nographics)와 상관없이 같은 값.
    /// </summary>
    public class ScreenAnchoringTests
    {
        private const float Eps = 0.5f;

        private readonly List<Object> _cleanup = new List<Object>();
        private LayoutStage _stage;

        public static IEnumerable<TestCaseData> Ratios() =>
            LayoutRatio.All.Select(r => new TestCaseData(r).SetName("{m}_" + r.Name));

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _stage = null;
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private LayoutStage Stage(LayoutRatio ratio)
        {
            _stage = new LayoutStage(ratio);
            return _stage;
        }

        // ───────── 검사 도우미 ─────────

        private static RectTransform Find(Transform root, string path)
        {
            var t = root.Find(path);
            Assert.IsNotNull(t, $"{root.name}/{path} 없음");
            return (RectTransform)t;
        }

        private static string Describe(Rect r) => $"({r.xMin:0},{r.yMin:0})~({r.xMax:0},{r.yMax:0})";

        /// <summary>모두 안전 영역 안에 있고 서로 겹치지 않는다.</summary>
        private static void AssertInsideSafeAndApart(LayoutStage s, string screen, params (string name, RectTransform rt)[] items)
        {
            var problems = new List<string>();
            var rects = items.Select(i => (i.name, rect: s.RectOf(i.rt))).ToList();
            foreach (var (name, rect) in rects)
            {
                if (rect.width <= 0f || rect.height <= 0f) problems.Add($"{name}: 크기 없음 {Describe(rect)}");
                if (!SafeAreaMath.Contains(s.SafeArea, rect, Eps))
                    problems.Add($"{name} {Describe(rect)} 가 안전 영역 {Describe(s.SafeArea)} 밖");
            }
            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                    if (SafeAreaMath.Overlaps(rects[i].rect, rects[j].rect, Eps))
                        problems.Add($"{rects[i].name} {Describe(rects[i].rect)} ↔ {rects[j].name} {Describe(rects[j].rect)} 겹침");
            Assert.IsEmpty(problems, $"[{s.Ratio.Name}] {screen}:\n" + string.Join("\n", problems));
        }

        /// <summary>화면 전체(노치·홈 바 아래 포함)를 덮는다.</summary>
        private static void AssertCoversScreen(LayoutStage s, string name, RectTransform rt)
        {
            var r = s.RectOf(rt);
            Assert.IsTrue(SafeAreaMath.Contains(r, s.FullScreen, Eps),
                $"[{s.Ratio.Name}] {name} {Describe(r)} 가 화면 {Describe(s.FullScreen)} 을 다 덮지 못한다 (빈 여백)");
        }

        private Sprite NewSprite(int w, int h)
        {
            var tex = new Texture2D(w, h);
            _cleanup.Add(tex);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.one * 0.5f);
            _cleanup.Add(sprite);
            return sprite;
        }

        // ───────── 공용 계산 ─────────

        [Test]
        public void Ratios_CoverSixteenToTwentyByNine_WithSafeAreaInsideScreen()
        {
            var ratios = LayoutRatio.All.Select(r => r.Screen.y / r.Screen.x).ToList();
            Assert.AreEqual(4, ratios.Count);
            Assert.AreEqual(16f / 9f, ratios.Min(), 0.01f, "가장 낮은 비율 16:9");
            Assert.AreEqual(20f / 9f, ratios.Max(), 0.01f, "가장 긴 비율 20:9");
            foreach (var r in LayoutRatio.All)
                Assert.IsTrue(SafeAreaMath.Contains(new Rect(Vector2.zero, r.Screen), r.SafeArea), r.Name);
        }

        [TestCaseSource(nameof(Ratios))]
        public void FullBleedRect_UnderSafeAreaRoot_CoversWholeScreen_AndKeepsAnchoredPosition(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var root = s.AddScreenRoot("Screen");
            var inner = new GameObject("Inner", typeof(RectTransform)).GetComponent<RectTransform>();
            inner.SetParent(root, false);
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;
            inner.offsetMin = inner.offsetMax = Vector2.zero;
            var bleed = new GameObject("Bleed", typeof(RectTransform)).GetComponent<RectTransform>();
            bleed.SetParent(inner, false);
            FullBleedRect.Attach(bleed);

            Assert.AreEqual(s.SafeArea.size.y, s.RectOf(root).height, 0.5f, "화면 루트 = 안전 영역");
            AssertCoversScreen(s, "Bleed", bleed);
            Assert.AreEqual(s.CanvasSize.x, s.RectOf(bleed).width, 0.5f);
            Assert.AreEqual(s.CanvasSize.y, s.RectOf(bleed).height, 0.5f);

            // 흔들림 같은 위치 연출(anchoredPosition)은 다시 맞춰도 그대로 남는다.
            bleed.anchoredPosition = new Vector2(12f, -7f);
            FullBleedRect.ApplyAll(s.Canvas);
            Assert.AreEqual(new Vector2(12f, -7f), bleed.anchoredPosition);
        }

        // ───────── 타이틀 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void Title_TitleAndTapHint_InsideSafeArea_BackgroundFillsScreen(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var root = s.AddScreenRoot("Title");
            var layout = ScriptableObject.CreateInstance<LobbyLayout>();
            _cleanup.Add(layout);
            layout.titleBackground = NewSprite(9, 16); // 1080×1920 그림 비율
            var view = root.gameObject.AddComponent<TitleScreenView>();
            view.Layout = layout;
            view.Show();

            var t = Find(root, TitleScreenView.RootName);
            AssertInsideSafeAndApart(s, "타이틀",
                ("Title", Find(t, "Title")), ("TapToStart", Find(t, TitleScreenView.TapHintName)));
            Assert.IsNotNull(Find(t, TitleScreenView.TapHintName).GetComponent<BreathingGraphic>(), "T-087 숨쉬기 문구 유지");
            AssertCoversScreen(s, "타이틀 바탕", Find(t, TitleScreenView.BackgroundName));
            AssertCoversScreen(s, "타이틀 배경 그림(Envelope)", Find(t, TitleScreenView.BackgroundName + "/Art"));
            Assert.AreSame(Find(t, TitleScreenView.BackgroundName).gameObject, view.TapArea.gameObject,
                "화면 아무 곳 터치(T-066) = 노치·홈 바 아래까지 덮는 배경");
        }

        // ───────── 로비 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void Lobby_GuideBubbleComingSoon_InsideSafeArea_NotOverlapping_MapFillsScreen(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var root = s.AddScreenRoot("Lobby");
            var view = root.gameObject.AddComponent<LobbyScreenView>();
            var shipped = AssetDatabase.LoadAssetAtPath<LobbyLayout>(CatMergeTownLobbySceneSetup.LayoutPath);
            if (shipped != null) view.Layout = shipped;

            view.ShowLayoutPreview("V01");
            var l = Find(root, LobbyScreenView.RootName);
            bool guideOnMap = shipped != null && shipped.guideMapPosition.x >= 0f;
            if (guideOnMap)
            {
                // 나비·말풍선은 섬 위(지도 안)에 서 있어 지도와 함께 움직인다 → 화면 안전 영역 고정 검사 대상이 아니다
                Assert.IsNotNull(l.Find("MapViewport/MapContent/Standees/Guide"), "섬 위 나비");
                Assert.IsNotNull(l.Find("MapViewport/MapContent/Standees/Guide/Bubble"), "나비 머리 위 말풍선");
                AssertInsideSafeAndApart(s, "로비 (다음 마을 준비 중)", ("ComingSoon", Find(l, "ComingSoon")));
            }
            else
            {
                AssertInsideSafeAndApart(s, "로비 (다음 마을 말풍선)", ("Guide", Find(l, "Guide")), ("Bubble", Find(l, "Bubble")));
                AssertInsideSafeAndApart(s, "로비 (나비 이름표)", ("NameTag", Find(l, "Guide/NameTag")), ("Bubble", Find(l, "Bubble")));
                AssertInsideSafeAndApart(s, "로비 (다음 마을 준비 중)",
                    ("Guide", Find(l, "Guide")), ("ComingSoon", Find(l, "ComingSoon")));
                AssertInsideSafeAndApart(s, "로비 (말풍선·준비 중 띠)", ("Bubble", Find(l, "Bubble")), ("ComingSoon", Find(l, "ComingSoon")));
            }

            AssertCoversScreen(s, "로비 바탕", Find(l, LobbyScreenView.BackdropName));
            AssertCoversScreen(s, "로비 지도 창", Find(l, "MapViewport"));
            AssertCoversScreen(s, "로비 스킵 탭 영역", Find(l, "LobbySkipOverlay"));
            AssertCoversScreen(s, "로비 지도 그림", view.MapRect);
        }

        [TestCaseSource(nameof(Ratios))]
        public void Lobby_MapSize_CoversScreen_ForShippedZoomAndMapAspect(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var layout = AssetDatabase.LoadAssetAtPath<LobbyLayout>(CatMergeTownLobbySceneSetup.LayoutPath);
            float zoom = layout != null ? layout.mapZoom : 2f;
            var aspects = new List<float> { 1f, 0.75f, 1.5f };
            if (layout != null && layout.mapSprite != null) aspects.Add(layout.mapSprite.rect.height / layout.mapSprite.rect.width);
            foreach (float aspect in aspects)
            {
                var size = LobbyScreenView.MapSizeFor(s.CanvasSize, zoom, aspect);
                Assert.GreaterOrEqual(size.x, s.CanvasSize.x - Eps, $"[{ratio.Name}] 지도 너비 (aspect {aspect})");
                Assert.GreaterOrEqual(size.y, s.CanvasSize.y - Eps, $"[{ratio.Name}] 지도 높이 (aspect {aspect}) — 위아래 빈 바탕");
                Assert.AreEqual(aspect, size.y / size.x, 0.001f, "지도 비율 유지");
            }
        }

        // ───────── 마을 완료 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void VillageComplete_PanelButtonsRows_InsideSafeArea_NotOverlapping_DimFillsScreen(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var root = s.AddScreenRoot("VillageComplete");
            var view = root.gameObject.AddComponent<VillageCompleteScreenView>();
            view.ShowLayoutPreview("마을", "골드 100", "에너지 10", "광고 보고 받기", "오늘 남은 횟수 3/3", null);

            var v = Find(root, VillageCompleteScreenView.RootName);
            var panel = Find(v, "Panel");
            AssertInsideSafeAndApart(s, "마을 완료 패널", ("Panel", panel));
            AssertInsideSafeAndApart(s, "마을 완료 (2배 받기 전)",
                ("Title", Find(panel, "Title")), ("VillageName", Find(panel, "VillageName")), ("RewardHeader", Find(panel, "RewardHeader")),
                ("GoldRow", Find(panel, "GoldRow")), ("EnergyRow", Find(panel, "EnergyRow")),
                ("DoubleRewardButton", Find(panel, "DoubleRewardButton")), ("Remaining", Find(panel, "Remaining")),
                ("ConfirmButton", Find(panel, "ConfirmButton")));
            AssertInsideSafeAndApart(s, "마을 완료 (2배 받은 뒤)",
                ("GoldRow", Find(panel, "GoldRow")), ("EnergyRow", Find(panel, "EnergyRow")),
                ("Claimed", Find(panel, "Claimed")), ("ConfirmButton", Find(panel, "ConfirmButton")));
            AssertCoversScreen(s, "마을 완료 덮개", Find(v, VillageCompleteScreenView.DimName));
        }

        // ───────── 광고 팝업 2종 · 가짜 광고 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void AdPopups_ButtonsInsideSafeArea_NotOverlapping_DimAndFakeAdFillScreen(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var root = s.AddScreenRoot("AdPopups");
            var view = root.gameObject.AddComponent<AdPopupController>();
            view.BuildUi();

            var dim = Find(root, AdPopupController.DimObjectName);
            var shortage = Find(dim, AdPopupController.EnergyShortagePopupName);
            var confirm = Find(dim, AdPopupController.ConfirmPopupName);
            AssertInsideSafeAndApart(s, "에너지 부족 팝업", ("Popup", shortage));
            AssertInsideSafeAndApart(s, "에너지 부족 팝업 안",
                ("Title", Find(shortage, "Title")), ("Timer", Find(shortage, "Timer")), ("Remaining", Find(shortage, "Remaining")),
                ("WaitButton", Find(shortage, "WaitButton")), ("AdButton", Find(shortage, "AdButton")));
            AssertInsideSafeAndApart(s, "광고 확인 팝업", ("Popup", confirm));
            AssertInsideSafeAndApart(s, "광고 확인 팝업 안",
                ("Title", Find(confirm, "Title")), ("Body", Find(confirm, "Body")), ("Remaining", Find(confirm, "Remaining")),
                ("CloseButton", Find(confirm, "CloseButton")), ("WatchButton", Find(confirm, "WatchButton")));
            AssertCoversScreen(s, "광고 팝업 덮개", dim);

            var fake = Find(root, AdPopupController.FakeAdObjectName);
            AssertInsideSafeAndApart(s, "가짜 광고 화면", ("Text", Find(fake, "Text")), ("CloseButton", Find(fake, "CloseButton")));
            AssertCoversScreen(s, "가짜 광고 바탕", Find(fake, AdPopupController.BackdropObjectName));
        }

        // ───────── 증강 선택 ─────────

        private AugmentSelectionView OpenEntryAugment(RectTransform root, string village)
        {
            var config = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(config);
            string Table(string f) => File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", f));
            var db = GameDatabase.FromCsv(config, Table("items.csv"), Table("generators.csv"), Table("villages.csv"), Table("orders.csv"),
                Table("augments.csv"), Table("start_board.csv"));
            CollectionAssert.IsEmpty(db.LoadIssues, string.Join("\n", db.LoadIssues));

            var board = new BoardModel(config.BoardSize);
            double now = 1_800_000_000d;
            var energy = new EnergyService(config, () => now, new MemoryEnergyStateStore());
            var augments = new AugmentService(db, village, new MemoryAugmentStateStore());
            var orders = new OrderService(db, village, board, energy, new GoldWallet())
            {
                RewardModifiers = augments,
                RequirementModifiers = augments,
                ReturnModifiers = augments,
            };
            orders.StartVillage();
            var triggers = new AugmentTriggerService(db, orders, augments);
            var view = root.gameObject.AddComponent<AugmentSelectionView>();
            view.Bind(db, orders, augments, triggers, new SeededRandom(7));
            triggers.RequestOpened += view.HandleRequest;
            // 12-06: 입장 증강 삭제 → 마을 2 증강 화면은 증강 건물(재봉소) 1개를 고친 상태로 연다
            var prevCounter = AugmentTriggerService.SpecialRepairCounter;
            AugmentTriggerService.SpecialRepairCounter = _ => 1;
            triggers.EnterVillage();
            AugmentTriggerService.SpecialRepairCounter = prevCounter;
            Assert.IsTrue(view.IsOpen, "입장 증강 화면이 열린다");
            return view;
        }

        private static void AssertAugmentScreen(LayoutStage s, AugmentSelectionView view, RectTransform root, string label, bool guide)
        {
            var screen = Find(root, AugmentSelectionView.ScreenObjectName);
            var panel = Find(screen, "Panel");
            AssertInsideSafeAndApart(s, label + " 패널", ("Panel", panel));
            var items = new List<(string, RectTransform)>
            {
                ("Title", Find(panel, "Title")), ("Cards", Find(panel, "Cards")), ("RerollButton", Find(panel, "RerollButton")),
            };
            if (view.IsPreviewVisible) items.Add(("EntryPreview", view.PreviewRoot));
            if (guide) items.Add(("Guide", (RectTransform)view.GuideText.transform));
            AssertInsideSafeAndApart(s, label, items.ToArray());

            var cards = view.CardViews.Where(c => c.Root.gameObject.activeSelf)
                .Select((c, i) => ("Card" + i, c.Root)).ToArray();
            Assert.AreEqual(3, cards.Length, "카드 3장");
            AssertInsideSafeAndApart(s, label + " 카드 3장", cards);
            AssertCoversScreen(s, label + " 덮개", Find(screen, AugmentSelectionView.DimObjectName));
        }

        [TestCaseSource(nameof(Ratios))]
        public void Augment_PanelCardsReroll_InsideSafeArea_NotOverlapping_WithAndWithoutGuide(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var root = s.AddScreenRoot(CatMergeTownAugmentScreenSetup.ObjectName);
            var view = OpenEntryAugment(root, "V02");
            Assert.IsFalse(view.IsPreviewVisible, "12-06: 입장 미리보기 삭제");
            AssertAugmentScreen(s, view, root, "증강 선택 (입장 미리보기)", guide: false);

            view.SetGuide("증강은 3칸까지 장착해요. 칸이 차면 바꿔 끼울 수 있어요.");
            AssertAugmentScreen(s, view, root, "증강 선택 (입장 미리보기 + 안내 문구)", guide: true);
        }

        [TestCaseSource(nameof(Ratios))]
        public void Augment_ThreeCards_FitInsideScreenWidth_IncludingBorder(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var root = s.AddScreenRoot(CatMergeTownAugmentScreenSetup.ObjectName);
            var view = OpenEntryAugment(root, "V02");
            var border = AugmentSelectionView.CardBorderDistance;

            var cards = view.CardViews.Where(c => c.Root.gameObject.activeSelf).ToList();
            Assert.AreEqual(3, cards.Count, "카드 3장");
            float totalWidth = 0f;
            foreach (var c in cards)
            {
                var r = s.RectOf(c.Root);
                // Outline 은 effectDistance 만큼 한쪽으로 번진다 → 그만큼 넓혀서 본다.
                var drawn = Rect.MinMaxRect(r.xMin + Mathf.Min(0f, border.x), r.yMin + Mathf.Min(0f, border.y),
                    r.xMax + Mathf.Max(0f, border.x), r.yMax + Mathf.Max(0f, border.y));
                Assert.GreaterOrEqual(drawn.xMin, Mathf.Max(0f, s.SafeArea.xMin) - Eps, $"[{ratio.Name}] {c.Root.name} 왼쪽이 화면 밖");
                Assert.LessOrEqual(drawn.xMax, Mathf.Min(s.CanvasSize.x, s.SafeArea.xMax) + Eps, $"[{ratio.Name}] {c.Root.name} 오른쪽이 화면 밖");
                Assert.Greater(r.width, 0f);
                totalWidth += drawn.width;
            }
            Assert.LessOrEqual(totalWidth, s.SafeArea.width + Eps, "카드 3장 너비 합 ≤ 화면 가로");
        }

        // ───────── 오프닝 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void Opening_TextBoxAndSkip_InsideSafeArea_CutAndBackdropFillScreen(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var root = s.AddScreenRoot("Opening");
            var script = ScriptableObject.CreateInstance<OpeningScript>();
            _cleanup.Add(script);
            script.pages = new List<OpeningScript.Page>
            {
                new OpeningScript.Page { text = "그날 밤, 큰 태풍이 지나갔어요.", cut = NewSprite(9, 16) },
                new OpeningScript.Page { text = "가로로 긴 컷", cut = NewSprite(16, 9) },
            };
            var config = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(config);
            var view = root.gameObject.AddComponent<OpeningView>();
            view.Script = script;
            view.Config = config;
            view.Play();
            Assert.IsTrue(view.IsShowingCut);
            // T-085 SKIP 버튼은 자체 SafeAreaFitter 안에 있다. 화면 루트(안전 영역) 안에서 한 번 더 줄어드는 경우(가장 안쪽)로 맞춘다.
            view.SkipSafeArea.ApplySafeArea(ratio.SafeArea, ratio.Screen);

            var o = Find(root, OpeningView.RootName);
            AssertInsideSafeAndApart(s, "오프닝", ("TextBox", view.TextBoxRect), ("SkipButton", view.SkipButtonRect));
            AssertCoversScreen(s, "오프닝 검은 바탕", Find(o, OpeningView.BackdropName));
            AssertCoversScreen(s, "오프닝 컷 무대", Find(o, "Stage"));
            AssertCoversScreen(s, "번개 흰 화면", Find(o, "LightningFlash"));
            AssertCoversScreen(s, "비", Find(o, "Rain"));

            Assert.IsTrue(view.IsCutEnvelope, "컷 그림은 비율 유지 + 꽉 채움");
            AssertCoversScreen(s, "세로 컷 그림", view.CurrentCutRect);
            view.Advance();
            Assert.IsTrue(view.IsCutEnvelope);
            AssertCoversScreen(s, "가로 컷 그림", view.CurrentCutRect);
        }

        // ───────── 튜토리얼 ─────────

        private static TutorialScript ShippedTutorialScript(List<Object> cleanup)
        {
            var asset = AssetDatabase.LoadAssetAtPath<TutorialScript>(CatMergeTownTutorialSetup.ScriptPath);
            if (asset != null) return asset;
            var s = ScriptableObject.CreateInstance<TutorialScript>();
            cleanup.Add(s);
            return s;
        }

        private static BoardScreenLayoutConfig ShippedBoardLayout(List<Object> cleanup)
        {
            var asset = AssetDatabase.LoadAssetAtPath<BoardScreenLayoutConfig>(CatMergeTownBoardScreenSetup.LayoutConfigPath);
            if (asset != null) return asset;
            var c = ScriptableObject.CreateInstance<BoardScreenLayoutConfig>();
            cleanup.Add(c);
            return c;
        }

        /// <summary>
        /// 단계별 튜토리얼 대상 (T-088 보드 화면 배치 기준): 주문 소개·납품 = 주문 카드 줄, 생산기 탭·머지 = 보드 칸 전부, 복구율 = HUD 복구율.
        /// </summary>
        private static IEnumerable<(TutorialStep step, string name, Rect rect)> TutorialTargets(BoardScreenLayoutConfig layout, Vector2 safe,
            Vector2Int boardSize)
        {
            var orders = BoardScreenLayout.GetRect(layout, BoardScreenRegion.Orders, safe);
            yield return (TutorialStep.OrderIntro, "주문 카드", orders);
            yield return (TutorialStep.Deliver, "납품 버튼(주문 카드 줄)", orders);
            var grid = BoardScreenLayout.GetBoardGridRect(layout, safe, boardSize.x, boardSize.y);
            var cell = new Vector2(grid.width / boardSize.x, grid.height / boardSize.y);
            for (int x = 0; x < boardSize.x; x++)
                for (int y = 0; y < boardSize.y; y++)
                {
                    var r = new Rect(grid.min + new Vector2(x * cell.x, y * cell.y), cell);
                    yield return (TutorialStep.TapGenerator, $"생산기 칸 ({x},{y})", r);
                    yield return (TutorialStep.Merge, $"머지 칸 ({x},{y})", r);
                }
            yield return (TutorialStep.RestoreFx, "복구율", BoardScreenLayout.GetHudItemRect(layout, layout.hudRestoreX, safe));
        }

        [TestCaseSource(nameof(Ratios))]
        public void Tutorial_GuideBox_InsideSafeArea_NeverCoversTargetOrFinger(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var script = ShippedTutorialScript(_cleanup);
            var layout = ShippedBoardLayout(_cleanup);
            var gameConfig = AssetDatabase.LoadAssetAtPath<GameConfig>(CatMergeTownDataAssets.GameConfigPath);
            var boardSize = gameConfig != null ? gameConfig.BoardSize : new Vector2Int(7, 7);
            var safe = s.SafeArea.size;
            var safeRect = new Rect(Vector2.zero, safe);

            var problems = new List<string>();
            foreach (var (step, name, target) in TutorialTargets(layout, safe, boardSize))
            {
                bool finger = step != TutorialStep.RestoreFx;
                bool namePlate = step == TutorialStep.OrderIntro; // 이름표는 말하는 사람이 있는 주문 소개에서만 보인다
                var highlightMax = TutorialBoxLayout.HighlightRect(target);
                var fingerRect = TutorialBoxLayout.FingerRect(target);

                // 강조 테두리는 맥박친다 → 가장 작을 때·클 때 고른 자리 모두 확인한다.
                foreach (float pulse in new[] { -1f, 1f })
                {
                    var size = target.size * (1f + pulse * TutorialBoxLayout.HighlightPulse) + TutorialBoxLayout.HighlightPadding;
                    float highlightBottom01 = (target.center.y - size.y * 0.5f) / safe.y;
                    float ordersBottom01 = BoardScreenLayout.GetRect(layout, BoardScreenRegion.Orders, safe).yMin / safe.y;
                    float y = TutorialBoxLayout.ChooseY(script, step, highlightBottom01, ordersBottom01);

                    var parts = new List<(string, Rect)> { ("상자", TutorialBoxLayout.BoxRect(script, y, safe)) };
                    if (namePlate) parts.Add(("이름표", TutorialBoxLayout.NamePlateRect(script, y, safe)));
                    foreach (var (part, r) in parts)
                    {
                        if (!SafeAreaMath.Contains(safeRect, r, Eps)) problems.Add($"{step} {name}: {part} {Describe(r)} 가 안전 영역 밖");
                        if (SafeAreaMath.Overlaps(r, highlightMax, Eps))
                            problems.Add($"{step} {name}: {part} {Describe(r)} 가 강조 대상 {Describe(highlightMax)} 을 가린다");
                        if (finger && SafeAreaMath.Overlaps(r, fingerRect, Eps))
                            problems.Add($"{step} {name}: {part} {Describe(r)} 가 손가락 {Describe(fingerRect)} 을 가린다");
                    }
                }
            }
            Assert.IsEmpty(problems, $"[{ratio.Name}] 튜토리얼 안내 상자:\n" + string.Join("\n", problems));
        }

        [Test]
        public void Tutorial_BoxPositions_KeepMainT090Values()
        {
            // T-090 (main, 성엽님): 주문 소개 = 주문 카드 바로 아래 0.44, 보드 단계 = 보드 맨 아래 0.10 (강조 칸이 걸리면 0.44),
            // 복구율 = 0.58, 상자 높이 0.1, 가로 0.06~0.94.
            var script = ScriptableObject.CreateInstance<TutorialScript>();
            _cleanup.Add(script);
            Assert.AreEqual(0.44f, TutorialBoxLayout.ChooseY(script, TutorialStep.OrderIntro, 0.6f), 1e-5f);
            Assert.AreEqual(0.10f, TutorialBoxLayout.ChooseY(script, TutorialStep.Merge, 0.5f), 1e-5f);
            Assert.AreEqual(0.10f, TutorialBoxLayout.ChooseY(script, TutorialStep.TapGenerator, null), 1e-5f);
            Assert.AreEqual(0.44f, TutorialBoxLayout.ChooseY(script, TutorialStep.Merge, 0.15f), 1e-5f, "강조 칸이 보드 맨 아래");
            Assert.AreEqual(0.44f, TutorialBoxLayout.ChooseY(script, TutorialStep.Deliver, 0.205f), 1e-5f, "0.10 + 0.1 + 0.01 보다 낮음");
            Assert.AreEqual(0.58f, TutorialBoxLayout.ChooseY(script, TutorialStep.RestoreFx, 0.05f), 1e-5f);
            TutorialBoxLayout.BoxAnchors(script, 0.10f, out var min, out var max);
            Assert.AreEqual(new Vector2(0.06f, 0.10f), min);
            Assert.AreEqual(new Vector2(0.94f, 0.20f), max);

            var shipped = AssetDatabase.LoadAssetAtPath<TutorialScript>(CatMergeTownTutorialSetup.ScriptPath);
            if (shipped != null)
            {
                Assert.AreEqual(0.10f, shipped.boxBottomY, 1e-5f, "출시 대본 에셋도 T-090 값");
                Assert.AreEqual(0.44f, shipped.boxUnderOrdersY, 1e-5f);
                Assert.AreEqual(0.58f, shipped.boxRestoreY, 1e-5f);
                Assert.AreEqual(0.1f, shipped.boxHeight, 1e-5f);
            }
        }

        /// <summary>보드 화면(SafeAreaRoot) 위에 대상 사각형(안전 영역 왼쪽 아래 기준)을 만든다.</summary>
        private static RectTransform AddTarget(RectTransform boardRoot, string name, Rect rect)
        {
            var target = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            target.SetParent(boardRoot, false);
            target.anchorMin = target.anchorMax = Vector2.zero;
            target.pivot = Vector2.zero;
            target.anchoredPosition = rect.position;
            target.sizeDelta = rect.size;
            return target;
        }

        [TestCaseSource(nameof(Ratios))]
        public void Tutorial_View_BoxAndNamePlate_InsideSafeArea_NotCoveringTargetOrFinger_TapCatcherFillsScreen(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var script = ShippedTutorialScript(_cleanup);
            var layout = ShippedBoardLayout(_cleanup);
            var gameConfig = AssetDatabase.LoadAssetAtPath<GameConfig>(CatMergeTownDataAssets.GameConfigPath);
            var boardSize = gameConfig != null ? gameConfig.BoardSize : new Vector2Int(7, 7);
            var safe = s.SafeArea.size;

            var boardRoot = s.AddScreenRoot("SafeAreaRoot");
            var grid = BoardScreenLayout.GetBoardGridRect(layout, safe, boardSize.x, boardSize.y);
            var cell = new Vector2(grid.width / boardSize.x, grid.height / boardSize.y);
            var cases = new (TutorialStep step, string speaker, RectTransform target)[]
            {
                (TutorialStep.OrderIntro, "빵집 주인", AddTarget(boardRoot, "OrderCard", BoardScreenLayout.GetRect(layout, BoardScreenRegion.Orders, safe))),
                (TutorialStep.Merge, "", AddTarget(boardRoot, "BottomCell", new Rect(grid.min, cell))),                       // 보드 맨 아래 칸 → 상자는 주문 카드 아래
                (TutorialStep.TapGenerator, "", AddTarget(boardRoot, "MiddleCell", new Rect(grid.center - cell * 0.5f, cell))), // 가운데 칸 → 상자는 보드 맨 아래
                (TutorialStep.RestoreFx, "", AddTarget(boardRoot, "Restore", BoardScreenLayout.GetHudItemRect(layout, layout.hudRestoreX, safe))),
            };

            var guideRoot = s.AddScreenRoot(CatMergeTownTutorialSetup.ObjectName);
            var view = guideRoot.gameObject.AddComponent<TutorialGuideView>();
            view.Script = script;
            foreach (var (step, speaker, target) in cases)
            {
                view.ShowLayoutPreview(step, speaker, "안내 문구", target);
                // 강조 테두리는 대상보다 조금 크게 그려져 안전 영역 밖으로 나갈 수 있다 → 상자·이름표만 안전 영역 검사, 강조·손가락과는 겹침 검사.
                var parts = new List<(string name, RectTransform rt)> { ("Box", view.BoxRect) };
                if (view.NamePlateRect.gameObject.activeSelf) parts.Add(("NamePlate", view.NamePlateRect));
                foreach (var (name, rt) in parts)
                {
                    AssertInsideSafeAndApart(s, $"튜토리얼 {step} {name}", (name, rt));
                    var r = s.RectOf(rt);
                    Assert.IsFalse(SafeAreaMath.Overlaps(r, s.RectOf(view.HighlightRect), Eps), $"[{ratio.Name}] {step}: {name} 가 강조 대상을 가린다");
                    if (view.FingerRect.gameObject.activeSelf)
                        Assert.IsFalse(SafeAreaMath.Overlaps(r, s.RectOf(view.FingerRect), Eps), $"[{ratio.Name}] {step}: {name} 가 손가락을 가린다");
                }
            }
            Assert.IsFalse(view.NamePlateRect.gameObject.activeSelf, "마지막(복구율) 단계는 이름표 없음");
            AssertCoversScreen(s, "튜토리얼 탭 덮개", Find(guideRoot, TutorialGuideView.OverlayObjectName + "/TapCatcher"));
        }
    }
}
