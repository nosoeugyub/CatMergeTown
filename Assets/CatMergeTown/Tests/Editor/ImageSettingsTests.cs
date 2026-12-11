using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using CatMergeTown.Ads;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Editor;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Lobby;
using CatMergeTown.Opening;
using CatMergeTown.Orders;
using CatMergeTown.UI;
using CatMergeTown.Villages;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-073 완료 기준: 프리팹·씬 Image 설정 (규격표 Art/README_ResourceSpec.md §3).
    ///   - 조립된 씬과 프리팹(+ 런타임에 만드는 화면)의 Image 중 Border 가 있는 스프라이트를 쓰는 것은 Sliced
    ///   - 아이템·생산기·증강 아이콘(Art/Items · Art/Augments)을 표시하는 Image 는 Simple + Preserve Aspect
    ///   - sprite 가 null 인(그려지는) Image 가 없다. 의도적인 단색 덮개는 아래 <see cref="SolidFillExceptions"/> 로 관리한다
    ///   - 씬 조립 코드를 다시 실행해도 그대로 통과한다 (저장하지 않고 조립 단계를 다시 돌려 확인)
    /// 꺼진(enabled=false) Image 는 그려지지 않으므로 null 검사에서 뺀다 (예: 아직 채우지 않은 아이콘 칸).
    /// </summary>
    public class ImageSettingsTests
    {
        private const string SetupHint = "메뉴 CatMergeTown/Setup/Assemble Main Scene (All Steps) 를 먼저 실행할 것.";

        /// <summary>
        /// 의도적인 단색 덮개 예외 목록 — 오브젝트 경로(루트/…/이름) 끝에 맞춘다.
        /// 새 단색 Image(CmtImage.CreateSolidImage)를 만들면 여기에 이름과 이유를 함께 올린다.
        /// </summary>
        public static readonly (Regex Path, string Reason)[] SolidFillExceptions =
        {
            (P("AdPopupDim"), "광고 팝업 뒤 어둡게 깔기 (탭 막기)"),
            (P(AdPopupController.FakeAdObjectName + "/" + AdPopupController.BackdropObjectName), "가짜 광고 화면 바탕 (화면 전체, T-049)"),
            (P("SettingsPanel"), "설정 화면 뒤 어둡게 깔기"),
            (P(AugmentSelectionView.ScreenObjectName + "/" + AugmentSelectionView.DimObjectName), "증강 화면 뒤 어둡게 깔기 (화면 전체, T-049)"),
            (P(AugmentSelectionView.ScreenObjectName + "/" + AugmentSelectionView.AcquireFxObjectName), "증강 획득 연출 뒤 어둡게 + 탭하면 닫기 (12-08)"),
            (P(AugmentSelectionView.PreviewObjectName), "입장 미리보기 구역 옅은 바탕"),
            (new Regex(@"(^|/)Cell_\d+_\d+$"), "보드 바둑판 칸 (칸 그림 없음)"),
            (P(CatMergeTown.Board.BoardView.BoardBaseObjectName), "보드 칸 뒤 나무 바탕 (칸 사이 줄·위아래 틀, 12-11 아트 A22)"),
            (P("DialoguePanel"), "대사 넘기기 탭 영역 (거의 투명)"),
            (P("DialoguePanel/Portrait"), "스탠딩이 없을 때 실루엣 판"),
            (P("NamePlate"), "대사·튜토리얼 이름표 띠"),
            (P(BoardGeneratorController.ToastObjectName), "생산기 안내 바탕 (반투명)"),
            (P(GeneratorStatusOverlay.BadgeObjectName), "생산기 상태 띠 (쿨타임이면 색이 바뀜)"),
            (P("DiamondBackground"), "상단 다이아 칸 바탕 (12-08, 다이아 칸 아트 전 임시 단색)"),
            (P(GeneratorStatusOverlay.LockDimObjectName), "잠긴 생산기 덮개 (12-05)"),
            (P("Track"), "복구율 막대 트랙 (채움 막대는 그림에 넣지 않음, 규격표 §3)"),
            (P("Track/Fill"), "복구율 막대 채움"),
            (P(CatMergeTownBoardBackgroundSetup.BackgroundObjectName + "/" + BoardBackgroundView.DimObjectName), "보드 배경 위 반투명 덮개"),
            (P(CatMergeTownRestoreSceneSetup.SkipOverlayName), "복구 연출 스킵 탭 영역 (투명)"),
            (P("DiscardConfirmPopup"), "버리기 확인 팝업 뒤 어둡게 깔기"),
            (P(CatMergeTown.Inventory.VillageInventoryPanel.ShelfPopupName), "선반형 인벤토리 뒤 어둡게 깔기 + 누르면 닫기 (12-10)"),
            (P(CatMergeTown.Inventory.VillageInventoryPanel.ShelfBackName), "인벤토리 선반 바탕 (선반 그림 전 임시 단색, 12-10)"),
            (P(CatMergeTown.Inventory.VillageInventoryPanel.ShelfBoardName), "인벤토리 선반 판자 (선반 그림 전 임시 단색, 12-10)"),
            (new Regex(@"(^|/)Slots/Slot_\d+$"), "인벤토리 선반 칸 (투명 터치 영역, 12-10)"),
            (P(LobbyScreenView.RootName + "/" + LobbyScreenView.BackdropName), "로비 지도 밖 바탕색 (화면 전체, T-049)"),
            (P("NameTag"), "로비 나비 이름표 띠"),
            (P("Bubble"), "로비 말풍선 (말풍선 그림 없음)"),
            (P("ComingSoon"), "다음 마을 준비 중 띠"),
            (P("LobbySkipOverlay"), "카메라 이동 스킵 탭 영역 (투명)"),
            (P(OpeningView.RootName + "/" + OpeningView.BackdropName), "오프닝 맨 뒤 검은 화면 (Fade 페이드인 바탕·탭 영역, 화면 전체 T-049)"),
            (new Regex(@"(^|/)OpeningRoot/Stage/(PrevCut|CurrentCut)$"), "텍스트 오프닝 컷 층 바탕색 (컷 그림이 없을 때)"),
            (new Regex(@"(^|/)OpeningRoot/Stage/(PrevCut|CurrentCut)/Dim$"), "보드 배경 컷 위 덮개 (BoardBackgroundView.Dim 과 같은 색, T-084)"),
            (P("OpeningRoot/LightningFlash"), "번개 흰 화면 (T-083)"),
            (P("Rain/Drop"), "비 빗줄기 (가는 단색 막대, T-083)"),
            (P(TitleScreenView.RootName + "/" + TitleScreenView.BackgroundName), "타이틀 바탕색 (T-087 반투명, 배경 그림 밖·그림 미지정) + 화면 전체 터치 영역 (T-049)"),
            (P("TitleRoot"), "타이틀 배경 그림 미지정(LobbyLayout.titleBackground 없음) → 바탕색"),
            (P("StartupPopup"), "로딩 씬 시작 검증 안내 팝업 뒤 어둡게 깔기 (탭 막기, T-066)"),
            (P("TapCatcher"), "튜토리얼 소개 반투명 덮개"),
            (new Regex(@"(^|/)TapCatcher/Dim(Top|Bottom|Left|Right)$"), "튜토리얼 대상 둘레 딤 4장 (12-11 아트 A26)"),
            (P(IslandHomeTutorialView.OverlayName + "/Blocker"), "섬 홈 튜토리얼 반투명 덮개 (다른 입력 막기·대사 넘기기, T-097)"),
            (new Regex(@"(^|/)Highlight/(Top|Bottom|Left|Right)$"), "튜토리얼 강조 테두리 막대"),
            (P(VillageCompleteScreenView.RootName + "/" + VillageCompleteScreenView.DimName), "마을 완료 화면 뒤 어둡게 깔기 (화면 전체, T-049)"),
            (new Regex(@"(^|/)(GoldRow|EnergyRow)/Icon$"), "골드·에너지 단독 아이콘 아트 없음 → 색 칸 (T-039 메모)"),
        };

        private static Regex P(string pathTail) => new Regex("(^|/)" + Regex.Escape(pathTail) + "$");

        private readonly List<Object> _cleanup = new List<Object>();
        private System.Action _restoreConfig;

        [TearDown]
        public void TearDown()
        {
            _restoreConfig?.Invoke();
            _restoreConfig = null;
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        // ───────── 검사 ─────────

        private static string HierarchyPath(Transform t) => t.parent == null ? t.name : HierarchyPath(t.parent) + "/" + t.name;

        public static bool IsSolidFillException(Image img)
        {
            var path = HierarchyPath(img.transform);
            return SolidFillExceptions.Any(e => e.Path.IsMatch(path));
        }

        private sealed class Report
        {
            public readonly List<string> NotSliced = new List<string>();
            public readonly List<string> IconNotPreserved = new List<string>();
            public readonly List<string> NullSprite = new List<string>();
            public int Checked;

            public void Check(IEnumerable<Image> images, string where)
            {
                foreach (var img in images)
                {
                    Checked++;
                    var label = $"{where}: {HierarchyPath(img.transform)}";
                    var sprite = img.sprite;
                    if (sprite == null)
                    {
                        if (img.enabled && !IsSolidFillException(img)) NullSprite.Add(label);
                        continue;
                    }
                    if (CatMergeTownImageSettings.IsIconSprite(sprite))
                    {
                        if (!img.preserveAspect || img.type != Image.Type.Simple)
                            IconNotPreserved.Add($"{label} ({sprite.name}: type={img.type}, preserveAspect={img.preserveAspect})");
                    }
                    else if (CmtImage.HasBorder(sprite) && img.type != Image.Type.Sliced)
                        NotSliced.Add($"{label} ({sprite.name}: type={img.type}, border={sprite.border})");
                }
            }

            public void Check(GameObject root, string where) => Check(root.GetComponentsInChildren<Image>(true), where);

            public void AssertClean()
            {
                Assert.IsEmpty(NotSliced, "Border 가 있는 스프라이트인데 Sliced 가 아닌 Image:\n" + string.Join("\n", NotSliced));
                Assert.IsEmpty(IconNotPreserved, "아이템·생산기·증강 아이콘인데 Simple + Preserve Aspect 가 아닌 Image:\n" + string.Join("\n", IconNotPreserved));
                Assert.IsEmpty(NullSprite,
                    "sprite 가 null 인 Image (의도적인 단색이면 ImageSettingsTests.SolidFillExceptions 에 올릴 것):\n" + string.Join("\n", NullSprite));
            }
        }

        /// <summary>조립 코드·런타임 화면이 UI 를 만드는 함수 (인자 없음). 에디트 모드에서 직접 불러 화면을 만든다.</summary>
        private static readonly string[] BuildMethodNames = { "BuildUi", "EnsureParts", "EnsureBuilt", "EnsureChildren" };

        /// <summary>root 아래 CatMergeTown 화면 컴포넌트의 UI 만들기 함수를 부른다. 만든 화면 수.</summary>
        private static int BuildRuntimeUi(IEnumerable<GameObject> roots, List<string> failures)
        {
            int built = 0;
            bool ignore = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true; // 런타임 서비스 없이 만드는 중의 경고·오류 로그는 이 검사의 대상이 아니다
            try
            {
                var behaviours = roots.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true))
                    .Where(b => b != null && b.GetType().Namespace != null && b.GetType().Namespace.StartsWith("CatMergeTown", StringComparison.Ordinal))
                    .ToList();
                foreach (var b in behaviours)
                    foreach (var name in BuildMethodNames)
                    {
                        var m = b.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                        if (m == null) continue;
                        try
                        {
                            m.Invoke(b, null);
                            built++;
                        }
                        catch (TargetInvocationException e)
                        {
                            failures.Add($"{b.GetType().Name}.{name}: {e.InnerException?.GetType().Name} {e.InnerException?.Message}");
                        }
                    }
            }
            finally
            {
                LogAssert.ignoreFailingMessages = ignore;
            }
            return built;
        }

        private static Scene OpenMainScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                Assert.Inconclusive("메인 씬이 없다. " + SetupHint);
            return EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);
        }

        private static void CloseWithoutSaving(Scene scene)
        {
            if (scene.IsValid() && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        private static void CheckSceneWithRuntimeUi(Scene scene, Report report)
        {
            var roots = scene.GetRootGameObjects();
            foreach (var root in roots) report.Check(root, "씬(저장된 상태)");

            var failures = new List<string>();
            int built = BuildRuntimeUi(roots, failures);
            if (failures.Count > 0)
                Debug.LogWarning("[ImageSettingsTests] 에디트 모드에서 만들지 못한 화면 (런타임 서비스 필요):\n" + string.Join("\n", failures));
            Assert.GreaterOrEqual(built, 8, "씬의 화면(광고·HUD·인벤토리·증강·로비·타이틀·오프닝·튜토리얼·마을 완료 등)을 만들어 검사해야 한다");

            foreach (var root in scene.GetRootGameObjects()) report.Check(root, "씬(+런타임 화면)");
        }

        // ───────── 공용 헬퍼 ─────────

        private Sprite MakeSprite(Vector4 border, int w = 64, int h = 64)
        {
            var tex = new Texture2D(w, h);
            _cleanup.Add(tex);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            _cleanup.Add(sprite);
            return sprite;
        }

        private GameObject NewUi(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            _cleanup.Add(go);
            return go;
        }

        [Test]
        public void Helper_CreateSlicedImage_SlicesBorderedSprite_AndPreservesBorderlessArt()
        {
            var framed = MakeSprite(new Vector4(8, 8, 8, 8));
            var img = CmtImage.CreateSlicedImage(NewUi("Frame"), framed, Color.red);
            Assert.AreEqual(Image.Type.Sliced, img.type);
            Assert.IsFalse(img.preserveAspect);
            Assert.AreSame(framed, img.sprite);
            Assert.AreEqual(Color.white, img.color, "그림이 있으면 흰색 (원본 색)");

            // 닫기 버튼처럼 Border 없는 단독 그림 → Simple + Preserve Aspect (규격표 §3)
            var round = MakeSprite(Vector4.zero);
            CmtImage.ApplySliced(img, round, Color.red);
            Assert.AreEqual(Image.Type.Simple, img.type);
            Assert.IsTrue(img.preserveAspect);

            // 그림이 없으면 대체 색 단색
            CmtImage.ApplySliced(img, null, Color.red);
            Assert.IsNull(img.sprite);
            Assert.AreEqual(Color.red, img.color);
            Assert.AreEqual(Image.Type.Simple, img.type);
        }

        [Test]
        public void Helper_CreateIconImage_IsSimplePreserveAspect_AndHiddenWhenEmpty()
        {
            var icon = MakeSprite(Vector4.zero, 64, 32);
            var img = CmtImage.CreateIconImage(NewUi("Icon"), icon, Color.clear);
            Assert.AreEqual(Image.Type.Simple, img.type);
            Assert.IsTrue(img.preserveAspect);
            Assert.IsTrue(img.enabled);

            // 아이콘 그림이 9-slice 여도 아이콘 칸은 Simple 로 둔다
            CmtImage.ApplyIcon(img, MakeSprite(new Vector4(4, 4, 4, 4)));
            Assert.AreEqual(Image.Type.Simple, img.type);
            Assert.IsTrue(img.preserveAspect);

            var empty = CmtImage.CreateIconImage(NewUi("Empty").transform);
            Assert.IsNull(empty.sprite);
            Assert.IsFalse(empty.enabled, "채우기 전 아이콘 칸은 꺼 둔다 (null sprite 를 그리지 않음)");
            CmtImage.ApplyIcon(empty, icon);
            Assert.IsTrue(empty.enabled);
            Assert.IsTrue(empty.preserveAspect);

            var withFallback = CmtImage.CreateIconImage(NewUi("Fallback"), null, Color.gray);
            Assert.IsTrue(withFallback.enabled, "대체 색이 있으면 색 칸으로 보인다");
            Assert.AreEqual(Color.gray, withFallback.color);
        }

        [Test]
        public void Helper_CreateSolidImage_HasNoSprite()
        {
            var img = CmtImage.CreateSolidImage(NewUi("Dim"), new Color(0f, 0f, 0f, 0.5f));
            Assert.IsNull(img.sprite);
            Assert.AreEqual(Image.Type.Simple, img.type);
            Assert.AreEqual(0.5f, img.color.a, 1e-4f);
            Assert.AreSame(img, CmtImage.CreateSolidImage(img.gameObject, Color.black), "이미 있으면 같은 Image 를 다시 맞춘다");
        }

        [Test]
        public void EditorTool_Fix_SlicesBorderedSprite_AndIsIdempotent()
        {
            var framed = AssetDatabase.LoadAssetAtPath<Sprite>(CatMergeTownSceneBuilder.Root + "/Art/UI/ui_panel.png");
            if (framed == null) Assert.Inconclusive("ui_panel.png 가 없다");
            Assert.IsTrue(CmtImage.HasBorder(framed), "ui_panel 은 9-slice Border 가 있다 (T-070)");

            var go = NewUi("Panel");
            var img = go.AddComponent<Image>(); // 일부러 잘못 만든 Image (Simple)
            img.sprite = framed;
            img.type = Image.Type.Simple;
            Assert.AreEqual(1, CatMergeTownImageSettings.ApplyTo(go));
            Assert.AreEqual(Image.Type.Sliced, img.type);
            Assert.AreEqual(0, CatMergeTownImageSettings.ApplyTo(go), "두 번째 실행은 바꿀 것이 없다");
        }

        [Test]
        public void IconFolders_ClassifyItemAndAugmentSprites()
        {
            var item = AssetDatabase.FindAssets("t:Sprite", new[] { CatMergeTownSceneBuilder.Root + "/Art/Items" })
                .Select(g => AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(s => s != null);
            var aug = AssetDatabase.FindAssets("t:Sprite", new[] { CatMergeTownSceneBuilder.Root + "/Art/Augments" })
                .Select(g => AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(s => s != null);
            var ui = AssetDatabase.LoadAssetAtPath<Sprite>(CatMergeTownSceneBuilder.Root + "/Art/UI/ui_btn_primary.png");
            Assert.IsNotNull(item, "Art/Items 스프라이트");
            Assert.IsNotNull(aug, "Art/Augments 스프라이트");
            Assert.IsTrue(CatMergeTownImageSettings.IsIconSprite(item));
            Assert.IsTrue(CatMergeTownImageSettings.IsIconSprite(aug));
            if (ui != null) Assert.IsFalse(CatMergeTownImageSettings.IsIconSprite(ui));
        }

        // ───────── 코드: Image 는 공용 헬퍼로만 만든다 ─────────

        [Test]
        public void Sources_CreateImagesOnlyThroughCmtImage()
        {
            var create = new Regex(@"AddComponent<(UnityEngine\.UI\.)?Image>|typeof\((UnityEngine\.UI\.)?Image\)");
            string root = Path.Combine(Application.dataPath, "CatMergeTown", "Scripts");
            var hits = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(p => !p.EndsWith("CmtImage.cs", StringComparison.OrdinalIgnoreCase))
                .SelectMany(p => File.ReadAllLines(p).Select((line, i) => (p, i, line)))
                .Where(t => !t.line.TrimStart().StartsWith("//") && create.IsMatch(t.line))
                .Select(t => $"{t.p}:{t.i + 1}: {t.line.Trim()}")
                .ToList();
            Assert.IsEmpty(hits, "CmtImage(CreateSlicedImage/CreateIconImage/CreateSolidImage)를 거치지 않고 Image 를 만든다:\n" + string.Join("\n", hits));
        }

        // ───────── 씬 ─────────

        [Test]
        public void MainScene_AndRuntimeScreens_ImagesFollowSpec()
        {
            var scene = OpenMainScene();
            try
            {
                var report = new Report();
                CheckSceneWithRuntimeUi(scene, report);
                Assert.Greater(report.Checked, 30, "검사한 Image 수");
                report.AssertClean();
            }
            finally
            {
                CloseWithoutSaving(scene);
            }
        }

        /// <summary>씬·에셋을 만드는 준비 단계와 마지막 검사 단계 — 씬 오브젝트(Image)를 만들지 않으므로 다시 조립 테스트에서 뺀다.</summary>
        private static readonly string[] NonSceneAssemblerSteps = { "씬·폴더", "시간 배율 설정", "데이터 에셋", "대사 에셋", "UI 셰이더 연출", "Image 설정" }; // UI 셰이더 연출: 프로젝트 설정의 셰이더 변형만 등록

        /// <summary>
        /// 씬 조립(CatMergeTownSceneAssembler.Steps)의 각 단계를 저장 없이 다시 실행하는 방법. 이름은 Steps 와 같다.
        /// 메뉴 함수는 씬을 Single 로 열고 저장하므로, 같은 일을 하는 AddToScene(scene, …) 을 열린 씬에 직접 부른다.
        /// 프리팹 단계는 저장 전 내용(BuildPrefabContents)을 만들어 돌려준다 — 부른 쪽이 검사하고 지운다.
        /// </summary>
        private const string PrefabStep = "증강 화면 프리팹";

        private static (string name, Func<Scene, Object> run)[] ReassembleSteps() => new (string, Func<Scene, Object>)[]
        {
            ("머지 보드", s => CatMergeTownBoardSceneSetup.AddToScene(s, CatMergeTownDataAssets.EnsureAssets())),
            ("보드 화면 HUD", s => CatMergeTownBoardScreenSetup.AddToScene(s)),
            ("마을 인벤토리", s => CatMergeTownInventorySceneSetup.AddToScene(s)),
            ("광고·에너지 바", s => CatMergeTownAdSceneSetup.AddToScene(s)),
            (PrefabStep, s => CatMergeTownAugmentScreenSetup.BuildPrefabContents()),
            ("증강 화면", s => CatMergeTownAugmentScreenSetup.AddToScene(s)),
            ("복구 장면", s => CatMergeTownRestoreSceneSetup.AddToScene(s, CatMergeTownRestoreSceneSetup.EnsureArtSet(false))),
            ("기기 저장", s => CatMergeTownSaveSetup.AddToScene(s)),
            ("타이틀·로비", s => CatMergeTownLobbySceneSetup.AddToScene(s, CatMergeTownLobbySceneSetup.EnsureLayout(false))),
            ("마을 완료 화면", s => CatMergeTownVillageCompleteSetup.AddToScene(s)),
            ("오프닝", s => CatMergeTownOpeningSetup.AddToScene(s, CatMergeTownOpeningSetup.EnsureScript(false))),
            ("주민 대사", s => CatMergeTownDialogueAssets.AddToScene(s, CatMergeTownDialogueAssets.EnsureAssets())),
            ("튜토리얼", s => CatMergeTownTutorialSetup.AddToScene(s, CatMergeTownTutorialSetup.EnsureScript(false))),
            ("사운드·이펙트", s => CatMergeTownAudioSetup.AddToScene(s)),
            ("보드 화면 배경", s => CatMergeTownBoardBackgroundSetup.AddToScene(s)),
        };

        private static string[] AssemblerStepNames()
        {
            var field = typeof(CatMergeTownSceneAssembler).GetField("Steps", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "CatMergeTownSceneAssembler.Steps");
            var steps = (Array)field.GetValue(null);
            return steps.Cast<object>().Select(s => (string)s.GetType().GetField("Item1").GetValue(s)).ToArray();
        }

        [Test]
        public void ReassembleTest_CoversEveryAssemblerSceneStep()
        {
            var expected = AssemblerStepNames().Except(NonSceneAssemblerSteps).ToList();
            var covered = ReassembleSteps().Select(s => s.name).ToList();
            CollectionAssert.AreEqual(expected, covered,
                "씬 조립에 단계를 더하거나 바꾸면 ImageSettingsTests.ReassembleSteps 에도 같은 순서로 넣는다 (다시 조립 테스트 범위)");
        }

        [Test]
        public void MainScene_ReassembleSteps_StillFollowSpec()
        {
            var scene = OpenMainScene();
            var report = new Report();
            try
            {
                // 씬 조립 단계 전체를 조립과 같은 순서로 다시 실행한다 (저장하지 않음 — 닫을 때 버린다)
                foreach (var (name, run) in ReassembleSteps())
                {
                    var result = run(scene);
                    Assert.IsNotNull(result, $"조립 단계 '{name}' 실패");
                    if (name == PrefabStep && result is GameObject loose)
                    {
                        // 프리팹 다시 만들기: 저장할 내용과 그 내용이 만드는 화면을 검사하고 지운다
                        _cleanup.Add(loose);
                        Assert.AreEqual(0, CatMergeTownImageSettings.ApplyTo(loose), $"'{name}': 'Image 설정' 단계가 바꿀 것이 없어야 한다");
                        report.Check(loose, $"다시 만든 프리팹({name})");
                        BuildRuntimeUi(new[] { loose }, new List<string>());
                        report.Check(loose, $"다시 만든 프리팹({name}, 만든 화면)");
                    }
                }

                Assert.AreEqual(0, CatMergeTownImageSettings.ApplyTo(scene),
                    "조립 코드가 이미 규격대로 만들었으므로 마지막 'Image 설정' 단계가 바꿀 것이 없어야 한다");

                CheckSceneWithRuntimeUi(scene, report);
                // 두 번 만들어도 (이미 있으면 그대로) 같은 결과
                BuildRuntimeUi(scene.GetRootGameObjects(), new List<string>());
                foreach (var root in scene.GetRootGameObjects()) report.Check(root, "씬(다시 조립 후 2회 생성)");
                report.AssertClean();
            }
            finally
            {
                CloseWithoutSaving(scene);
            }
        }

        [Test]
        public void Assembler_EndsWithImageSettingsStep()
        {
            var names = AssemblerStepNames();
            Assert.AreEqual("Image 설정", names[names.Length - 1], "씬 조립 마지막 단계에서 저장된 Image 를 다시 맞춘다");
        }

        // ───────── 프리팹 ─────────

        [Test]
        public void Prefabs_AndTheirBuiltUi_ImagesFollowSpec()
        {
            var paths = CatMergeTownImageSettings.PrefabPaths();
            Assert.IsNotEmpty(paths, "UI 프리팹 (증강 선택 화면 등). " + SetupHint);
            var report = new Report();
            var failures = new List<string>();
            foreach (var path in paths)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                report.Check(asset, path);

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                _cleanup.Add(instance);
                BuildRuntimeUi(new[] { instance }, failures);
                report.Check(instance, path + " (만든 화면)");
            }
            if (failures.Count > 0) Debug.LogWarning("[ImageSettingsTests] 프리팹 화면 만들기 실패:\n" + string.Join("\n", failures));
            report.AssertClean();
        }

        // ───────── 아이콘을 실제로 채운 화면 ─────────

        private static GameDatabase LoadProjectDatabase()
        {
            var source = CatMergeTownDataAssets.EnsureAssets();
            Assert.IsNotNull(source, "GameDataSource.asset 없음. " + SetupHint);
            var db = GameDatabase.Load(source);
            Assert.IsNotNull(db.Icons, "IconCatalog");
            return db;
        }

        [Test]
        public void BoardPieces_ItemAndGeneratorIcons_ArePreserveAspect()
        {
            var db = LoadProjectDatabase();
            var model = BoardSetup.CreateStartBoard(db, new List<DataIssue>());
            var go = NewUi("ImageBoardTest");
            ((RectTransform)go.transform).sizeDelta = new Vector2(700f, 900f);
            var view = go.AddComponent<BoardView>();
            view.Bind(db, model);

            Assert.Greater(view.PieceViews.Count, 0, "마을 1 시작 조각");
            foreach (var pv in view.PieceViews.Values)
            {
                var img = pv.GetComponent<Image>();
                Assert.IsNotNull(img.sprite, pv.name);
                Assert.AreEqual(Image.Type.Simple, img.type, pv.name);
                Assert.IsTrue(img.preserveAspect, $"{pv.name}: 아이템·생산기 아이콘은 Preserve Aspect");
            }
            var report = new Report();
            report.Check(go, "BoardView");
            report.AssertClean();
        }

        [Test]
        public void AugmentScreenPrefab_CardsAndPreview_IconsArePreserveAspect_FramesSliced()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(CatMergeTownAugmentScreenSetup.PrefabPath);
            if (asset == null) Assert.Inconclusive("증강 선택 화면 프리팹이 없다. " + SetupHint);

            var db = LoadProjectDatabase();
            var config = db.Config;
            // 12-10: 출시 설정은 행운 카드를 껐다 (AugmentOffTests). 프리팹 모양 검사는 켜고 한다 (메모리에서만, 끝나면 되돌림).
            bool wasOn = config.augmentsEnabled;
            config.augmentsEnabled = true;
            _restoreConfig = () => config.augmentsEnabled = wasOn;
            var board = new BoardModel(config.BoardSize);
            double now = 1_800_000_000d;
            var energy = new EnergyService(config, () => now, new MemoryEnergyStateStore());
            var augments = new AugmentService(db, "V02", new MemoryAugmentStateStore());
            var orders = new OrderService(db, "V02", board, energy, new GoldWallet())
            {
                RewardModifiers = augments,
                RequirementModifiers = augments,
                ReturnModifiers = augments,
            };
            orders.StartVillage();
            var triggers = new AugmentTriggerService(db, orders, augments);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            _cleanup.Add(instance);
            var view = instance.GetComponentInChildren<AugmentSelectionView>(true);
            Assert.IsNotNull(view, "프리팹의 AugmentSelectionView");
            view.Bind(db, orders, augments, triggers, new SeededRandom(7));
            triggers.RequestOpened += view.HandleRequest;
            // 12-06: 입장 증강 삭제 → 마을 2 증강 화면은 증강 건물(재봉소) 1개를 고친 상태로 연다
            var prevCounter = AugmentTriggerService.SpecialRepairCounter;
            AugmentTriggerService.SpecialRepairCounter = _ => 1;
            triggers.EnterVillage();
            AugmentTriggerService.SpecialRepairCounter = prevCounter;
            Assert.IsTrue(view.IsOpen, "마을 2 입장 증강 화면");

            int cards = 0;
            foreach (var cv in view.CardViews.Where(c => c.Root.gameObject.activeSelf))
            {
                cards++;
                Assert.IsNotNull(cv.Icon.sprite, $"{cv.AugId} 증강 아이콘");
                Assert.IsTrue(cv.Icon.enabled);
                Assert.IsTrue(cv.Icon.preserveAspect, $"{cv.AugId} 증강 아이콘 Preserve Aspect");
                Assert.AreEqual(Image.Type.Simple, cv.Icon.type);
                Assert.IsTrue(cv.Frame.preserveAspect, $"{cv.AugId} 카드 틀(card_*) Preserve Aspect");
            }
            Assert.Greater(cards, 0, "카드");
            foreach (var (icon, _, _) in view.PreviewGeneratorViews)
                Assert.IsTrue(icon.preserveAspect, "미리보기 생산기 아이콘 Preserve Aspect");

            var report = new Report();
            report.Check(instance, "증강 화면 (카드·미리보기 채움)");
            report.AssertClean();
        }
    }
}
