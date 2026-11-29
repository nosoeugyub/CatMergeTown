using System;
using System.Collections.Generic;
using System.IO;
using CatMergeTown.Ads;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Lobby;
using CatMergeTown.Opening;
using CatMergeTown.Orders;
using CatMergeTown.Tutorial;
using CatMergeTown.UI;
using CatMergeTown.Villages;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 화면별 4가지 비율 스크린샷 (T-049). 메뉴: CatMergeTown/QA/Capture Layout Screenshots (4 Ratios)
    /// - 보드 화면을 뺀 화면(타이틀·로비·증강·마을 완료·에너지 부족 팝업·광고 확인 팝업·가짜 광고·튜토리얼·오프닝 컷)을
    ///   LayoutRatio.All(16:9·18:9·19.5:9·20:9, 노치·홈 바 안전 영역 흉내)로 그려 PNG 로 저장한다.
    /// - 카메라 바탕은 자홍색(#FF00FF) → 배경이 화면을 다 덮지 못하면 자홍색 띠로 바로 보인다.
    ///   안전 영역 경계는 하늘색 얇은 선으로 겹쳐 그린다 (게임 화면에는 없다).
    /// - 메인 씬의 화면 오브젝트(아트 참조 포함)를 빈 임시 씬에 복사해 그린다. 메인 씬은 바꾸지 않고, 끝나면 원래 열려 있던 씬으로 돌아간다.
    /// 저장 위치: Assets/CatMergeTown/QA/LayoutScreenshots/{화면}_{비율}.png
    /// </summary>
    public static class CatMergeTownLayoutCapture
    {
        public const string OutputFolder = CatMergeTownSceneBuilder.Root + "/QA/LayoutScreenshots";

        private static readonly Color GapColor = new Color(1f, 0f, 1f, 1f);
        private static readonly Color SafeGuideColor = new Color(0.2f, 0.85f, 1f, 0.9f);
        private const float SafeGuideWidth = 4f;

        private delegate void Builder(LayoutStage stage, Scene main);

        /// <summary>찍은 한 장: 화면 이름·비율·파일·빈 여백(바탕 자홍색이 그대로 보이는) 픽셀 수.</summary>
        public sealed class Shot
        {
            public string Screen;
            public string Ratio;
            public string Path;
            public int GapPixels;
            public string Renderer; // gpu = 카메라, cpu = LayoutSoftwareRenderer (그래픽 장치 없음)
            public override string ToString() => $"{Screen}_{Ratio}: 빈 여백 {GapPixels}px ({Renderer})";
        }

        /// <summary>마지막 CaptureAll 결과 (테스트·배치 실행이 읽는다).</summary>
        public static readonly List<Shot> LastShots = new List<Shot>();

        [MenuItem("CatMergeTown/QA/Capture Layout Screenshots (4 Ratios)")]
        public static void CaptureFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var files = CaptureAll();
            Debug.Log($"[CatMergeTown] 레이아웃 스크린샷 {files.Count}장 저장: {OutputFolder}\n" + string.Join("\n", LastShots));
            if (files.Count > 0) EditorUtility.RevealInFinder(files[0]);
        }

        /// <summary>
        /// 배치 실행용: Unity.exe -batchmode -projectPath . -executeMethod CatMergeTown.Editor.CatMergeTownLayoutCapture.CaptureBatch -quit
        /// (그래픽 장치가 필요하므로 -nographics 는 붙이지 않는다). 빈 여백이 있거나 한 장도 못 찍으면 종료 코드 1.
        /// </summary>
        public static void CaptureBatch()
        {
            var files = CaptureAll();
            foreach (var shot in LastShots) Debug.Log("[CatMergeTown] " + shot);
            bool ok = files.Count > 0 && LastShots.TrueForAll(x => x.GapPixels == 0 || !ScreenMustCover(x.Screen));
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>
        /// 화면 전체를 스스로 덮어야 하는 화면인가. 튜토리얼만 아니다: 보드 화면 위에 얹히는 안내 층이고,
        /// 뒤 덮개(TapCatcher)는 탭으로 넘기는 단계에서만 켜진다.
        /// </summary>
        public static bool ScreenMustCover(string screen) => screen != "tutorial";

        /// <summary>모든 화면 × 모든 비율을 찍는다. 저장한 파일 경로 목록.</summary>
        public static List<string> CaptureAll()
        {
            LastShots.Clear();
            var saved = new List<string>();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
            {
                Debug.LogError($"[CatMergeTown] {CatMergeTownSceneBuilder.ScenePath} 가 없다. CatMergeTown/Setup/Assemble Main Scene (All Steps) 를 먼저 실행할 것");
                return saved;
            }

            string dir = Path.GetFullPath(OutputFolder);
            Directory.CreateDirectory(dir);

            var setup = EditorSceneManager.GetSceneManagerSetup();
            var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var main = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(temp);
            try
            {
                foreach (var ratio in LayoutRatio.All)
                {
                    foreach (var (name, build) in Screens())
                    {
                        try
                        {
                            Capture(ratio, main, build, name, Path.Combine(dir, $"{name}_{ratio.Name}.png"), saved);
                        }
                        catch (Exception e)
                        {
                            Debug.LogError($"[CatMergeTown] {name} ({ratio.Name}) 스크린샷 실패: {e}");
                        }
                    }
                    CaptureOpening(ratio, main, dir, saved);
                }
            }
            finally
            {
                try
                {
                    WriteIndex(dir);
                }
                catch (Exception e)
                {
                    Debug.LogError("[CatMergeTown] 스크린샷 목록 쓰기 실패: " + e);
                }
                LayoutSoftwareRenderer.ClearCache();
                if (main.IsValid()) EditorSceneManager.CloseScene(main, true);
                bool restorable = setup != null && setup.Length > 0 && Array.TrueForAll(setup, x => !string.IsNullOrEmpty(x.path));
                if (restorable) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
                AssetDatabase.Refresh();
            }
            return saved;
        }

        public const string IndexFileName = "_index.md";

        /// <summary>찍은 목록·빈 여백 픽셀 수·그린 방식·대체 그리기 경고를 {OutputFolder}/_index.md 에 쓴다.</summary>
        private static void WriteIndex(string dir)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("# T-049 화면별 4가지 비율 스크린샷");
            sb.AppendLine();
            sb.AppendLine("CatMergeTownLayoutCapture.CaptureAll 이 만든 목록 (EditMode 테스트 LayoutScreenshotTests 또는 메뉴 CatMergeTown/QA/Capture Layout Screenshots).");
            sb.AppendLine("- 바탕은 자홍색(#FF00FF): 배경이 화면을 다 덮지 못하면 자홍색 띠가 보이고 '빈 여백' 수가 0 보다 크다.");
            sb.AppendLine("- 하늘색 얇은 선 = 흉내 낸 안전 영역 경계 (게임 화면에는 없다).");
            sb.AppendLine("- 그린 방식: gpu = 에디터 카메라, cpu = 그래픽 장치 없는 배치 실행용 간이 렌더러(LayoutSoftwareRenderer: 머티리얼·외곽선·파티클·회전 없음, 레이아웃 확인용).");
            sb.AppendLine("- 튜토리얼은 보드 화면 위에 얹히는 안내 층이라 덮개 검사 대상이 아니다 (자홍색 = 그 아래 보드 화면 자리).");
            sb.AppendLine();
            sb.AppendLine("| 화면 | 비율 | 파일 | 빈 여백(px) | 덮개 검사 | 그린 방식 |");
            sb.AppendLine("|---|---|---|---|---|---|");
            foreach (var x in LastShots)
            {
                bool must = ScreenMustCover(x.Screen);
                string verdict = !must ? "대상 아님" : x.GapPixels == 0 ? "통과" : "실패";
                sb.AppendLine($"| {x.Screen} | {x.Ratio} | {Path.GetFileName(x.Path)} | {x.GapPixels} | {verdict} | {x.Renderer} |");
            }
            if (LayoutSoftwareRenderer.Warnings.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## 간이 렌더러 경고");
                foreach (var w in LayoutSoftwareRenderer.Warnings) sb.AppendLine("- " + w);
            }
            File.WriteAllText(Path.Combine(dir, IndexFileName), sb.ToString(), new System.Text.UTF8Encoding(false));
        }

        // ───────── 화면 목록 ─────────

        private static (string, Builder) S(string name, Builder build) => (name, build);

        private static IEnumerable<(string, Builder)> Screens()
        {
            yield return S("title", (s, main) =>
            {
                var view = Root<TitleScreenView>(s, main);
                view.Show();
            });
            yield return S("lobby", (s, main) =>
            {
                var view = Root<LobbyScreenView>(s, main);
                var layout = view.Layout;
                string target = layout != null && layout.pins.Count > 0 ? layout.pins[0].villageId : "V01";
                view.ShowLayoutPreview(target);
            });
            yield return S("augment", (s, main) =>
            {
                var prefab = CatMergeTownAugmentScreenSetup.EnsurePrefab();
                var root = s.AddScreenRoot(prefab);
                var view = root.GetComponent<AugmentSelectionView>();
                OpenEntryAugment(view, "V02");
                view.SetGuide("증강은 마을을 떠나면 사라져요. 이 마을의 생산기를 보고 골라 보세요.");
            });
            yield return S("village_complete", (s, main) =>
            {
                var view = Root<VillageCompleteScreenView>(s, main);
                view.ShowLayoutPreview("마을 이름", "골드 000", "에너지 00", "광고 보고 보상 받기\n(골드 +000, 에너지 +00)", "오늘 남은 횟수 0/0", null);
            });
            yield return S("popup_energy", (s, main) => ShowAdPopup(Root<AdPopupController>(s, main), AdPopupController.EnergyShortagePopupName));
            yield return S("popup_ad_confirm", (s, main) => ShowAdPopup(Root<AdPopupController>(s, main), AdPopupController.ConfirmPopupName));
            yield return S("fake_ad", (s, main) =>
            {
                var view = Root<AdPopupController>(s, main);
                view.BuildUi();
                view.transform.Find(AdPopupController.FakeAdObjectName).gameObject.SetActive(true);
            });
            yield return S("tutorial", (s, main) =>
            {
                // 보드 칸 하나를 흉내 낸 대상 (안내 상자 기본 자리와 겹치는 위치 → 상자가 비켜 간다)
                var board = s.AddScreenRoot("SafeAreaRoot");
                var target = new GameObject("TargetCell", typeof(RectTransform)).GetComponent<RectTransform>();
                target.SetParent(board, false);
                target.anchorMin = target.anchorMax = Vector2.zero;
                target.pivot = Vector2.zero;
                target.anchoredPosition = new Vector2(s.SafeArea.width * 0.45f, s.SafeArea.height * 0.45f);
                target.sizeDelta = new Vector2(150f, 150f);
                CmtImage.CreateSolidImage(target, new Color(1f, 1f, 1f, 0.5f));
                var view = Root<TutorialGuideView>(s, main);
                view.ShowLayoutPreview("빵집 주인", "밀 2개를 겹쳐서 밀가루를 만들어요.", target);
            });
        }

        private static void ShowAdPopup(AdPopupController view, string popupName)
        {
            view.BuildUi();
            var dim = view.transform.Find(AdPopupController.DimObjectName);
            dim.gameObject.SetActive(true);
            dim.Find(popupName).gameObject.SetActive(true);
        }

        /// <summary>오프닝: 컷마다 1장 (페이드가 끝난 뒤 모습).</summary>
        private static void CaptureOpening(LayoutRatio ratio, Scene main, string dir, List<string> saved)
        {
            int pages = 1;
            for (int i = 0; i < pages; i++)
            {
                int index = i;
                try
                {
                    Capture(ratio, main, (s, m) =>
                    {
                        var view = Root<OpeningView>(s, m);
                        if (view.Config == null) view.Config = AssetDatabase.LoadAssetAtPath<GameConfig>(CatMergeTownDataAssets.GameConfigPath);
                        view.Play();
                        pages = view.Player != null ? view.Player.PageCount : 1;
                        for (int k = 0; k < index; k++) view.Advance();
                        view.Tick(1.5f);
                    }, $"opening_{index + 1}", Path.Combine(dir, $"opening_{index + 1}_{ratio.Name}.png"), saved);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[CatMergeTown] 오프닝 컷 {index + 1} ({ratio.Name}) 스크린샷 실패: {e}");
                    return;
                }
            }
        }

        // ───────── 그리기 ─────────

        /// <summary>메인 씬의 T 화면 오브젝트를 복사해 화면 루트로 올린다. 없으면 빈 화면 루트에 새로 붙인다.</summary>
        private static T Root<T>(LayoutStage s, Scene main) where T : Component
        {
            T source = null;
            if (main.IsValid())
                foreach (var go in main.GetRootGameObjects())
                {
                    source = go.GetComponentInChildren<T>(true);
                    if (source != null) break;
                }
            if (source == null) return s.AddScreenRoot(typeof(T).Name).gameObject.AddComponent<T>();
            var root = s.AddScreenRoot(source.gameObject);
            // 복사본 안에 남은 런타임 UI 가 있으면 지운다 (씬에는 빈 오브젝트만 저장하지만 혹시 모를 경우).
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
            return root.GetComponent<T>();
        }

        private static void Capture(LayoutRatio ratio, Scene main, Builder build, string screen, string path, List<string> saved)
        {
            using (var stage = new LayoutStage(ratio))
            {
                build(stage, main);
                stage.ApplyFullBleed();
                AddSafeAreaGuide(stage);
                int gaps = RenderToPng(stage, path, out string renderer);
                saved.Add(path);
                LastShots.Add(new Shot { Screen = screen, Ratio = ratio.Name, Path = path, GapPixels = gaps, Renderer = renderer });
            }
        }

        /// <summary>바탕 자홍색이 그대로 남은 픽셀 수 (반투명 덮개 아래는 색이 섞여 세지 않는다).</summary>
        public static int CountGapPixels(Color32[] pixels)
        {
            int count = 0;
            foreach (var p in pixels)
                if (p.r >= 250 && p.g <= 5 && p.b >= 250) count++;
            return count;
        }

        /// <summary>안전 영역 경계선 (캡처에만, 맨 위).</summary>
        private static void AddSafeAreaGuide(LayoutStage s)
        {
            var go = new GameObject("SafeAreaGuide", typeof(RectTransform), typeof(Canvas));
            go.layer = s.CanvasObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(s.Canvas, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32000;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = s.SafeArea.position;
            rt.sizeDelta = s.SafeArea.size;
            Line(rt, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -SafeGuideWidth), Vector2.zero);
            Line(rt, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, SafeGuideWidth));
            Line(rt, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(SafeGuideWidth, 0));
            Line(rt, new Vector2(1, 0), Vector2.one, new Vector2(-SafeGuideWidth, 0), Vector2.zero);
        }

        private static void Line(RectTransform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject("Line", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            CmtImage.CreateSolidImage(rt, SafeGuideColor).raycastTarget = false;
        }

        /// <summary>그래픽 장치가 있으면 카메라로, 없으면(-nographics, 봇 검증) LayoutSoftwareRenderer 로 그린다.</summary>
        private static int RenderToPng(LayoutStage s, string path, out string renderer)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                renderer = "cpu";
                int w = Mathf.RoundToInt(s.Ratio.Screen.x), h = Mathf.RoundToInt(s.Ratio.Screen.y);
                var pixels = LayoutSoftwareRenderer.Render(s.Canvas, s.CanvasSize, w, h, GapColor);
                LayoutSoftwareRenderer.SavePng(pixels, w, h, path);
                return CountGapPixels(pixels);
            }
            renderer = "gpu";
            return RenderWithCamera(s, path);
        }

        private static int RenderWithCamera(LayoutStage s, string path)
        {
            int w = Mathf.RoundToInt(s.Ratio.Screen.x), h = Mathf.RoundToInt(s.Ratio.Screen.y);
            var camGo = new GameObject("LayoutCaptureCamera");
            var rtex = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            try
            {
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = s.CanvasSize.y * 0.5f;
                cam.aspect = (float)w / h;
                cam.transform.position = new Vector3(s.CanvasSize.x * 0.5f, s.CanvasSize.y * 0.5f, -100f);
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 1000f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = GapColor;
                cam.cullingMask = ~0;
                cam.targetTexture = rtex;
                s.CanvasObject.GetComponent<Canvas>().worldCamera = cam;

                Canvas.ForceUpdateCanvases();
                cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rtex;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(path, tex.EncodeToPNG());
                return CountGapPixels(tex.GetPixels32());
            }
            finally
            {
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(tex);
                rtex.Release();
                Object.DestroyImmediate(rtex);
            }
        }

        // ───────── 증강 화면 데이터 ─────────

        private static void OpenEntryAugment(AugmentSelectionView view, string village)
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(CatMergeTownDataAssets.GameConfigPath);
            if (config == null) config = ScriptableObject.CreateInstance<GameConfig>();
            string Table(string path) => File.ReadAllText(Path.GetFullPath(path));
            var db = GameDatabase.FromCsv(config, Table(CatMergeTownDataAssets.ItemsPath), Table(CatMergeTownDataAssets.GeneratorsPath),
                Table(CatMergeTownDataAssets.VillagesPath), Table(CatMergeTownDataAssets.OrdersPath), Table(CatMergeTownDataAssets.AugmentsPath));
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
            view.Bind(db, orders, augments, triggers, new SeededRandom(7));
            triggers.RequestOpened += view.HandleRequest;
            triggers.EnterVillage();
        }
    }
}
