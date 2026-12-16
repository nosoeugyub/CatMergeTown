using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Hud;
using CatMergeTown.Lobby;
using CatMergeTown.Opening;
using CatMergeTown.Save;
using CatMergeTown.Tutorial;
using CatMergeTown.UI;
using CatMergeTown.Villages;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// T-048 결과물: 머지 보드 화면을 4가지 세로 비율(1080×1920·1080×2160·1080×2340·1080×2400)로 찍는다.
    /// 메뉴: CatMergeTown/QA/Capture Board Screen 4 Aspect Ratios (T-048)
    /// 배치 실행: Unity.exe -batchmode -projectPath . -executeMethod CatMergeTown.Editor.CatMergeTownBoardAspectCapture.RunBatch
    ///   (-nographics 없이. 끝나면 스스로 종료한다)
    ///
    /// 방법: 메인 씬을 플레이 → 보드 화면을 가리는 화면(타이틀·로비·오프닝·튜토리얼·마을 완료)을 끈다 →
    ///   해상도마다 RenderTexture 카메라로 모든 Overlay 캔버스를 Screen Space - Camera 로 바꿔 Game 뷰와 같은 배치로 그린다.
    ///   SafeAreaFitter 는 끄고 안전 영역 = 화면 전체로 맞춘다 (Game 뷰 해상도 변경과 같은 결과).
    /// 결과: Assets/CatMergeTown/QA/Screenshots/T-048_board_{W}x{H}.png
    /// 기기 저장 파일은 플레이 전에 임시 폴더로 복사해 두었다가 끝나면 되돌린다 (개발 저장본 보호).
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownBoardAspectCapture
    {
        public const string OutputFolder = CatMergeTownSceneBuilder.Root + "/QA/Screenshots";

        public static readonly Vector2Int[] Resolutions =
        {
            new Vector2Int(1080, 1920), new Vector2Int(1080, 2160), new Vector2Int(1080, 2340), new Vector2Int(1080, 2400),
        };

        /// <summary>
        /// T-091: 해상도마다 실제 폰처럼 위(상태 바·노치)·아래(제스처 바) 안전 영역을 뺀다 (픽셀, x = 위, y = 아래).
        /// 16:9 는 노치 없는 폰, 그 밖은 흔한 안드로이드 노치·펀치홀 폰 값.
        /// </summary>
        public static readonly Vector2Int[] Insets =
        {
            new Vector2Int(0, 0), new Vector2Int(80, 0), new Vector2Int(110, 66), new Vector2Int(130, 66),
        };

        public static Rect SafeAreaFor(int index, Vector2Int res)
        {
            var i = index < Insets.Length ? Insets[index] : Vector2Int.zero;
            return new Rect(0f, i.y, res.x, res.y - i.x - i.y);
        }

        private const string ActiveKey = "CatMergeTown.T048Capture.Active";
        private const string BatchKey = "CatMergeTown.T048Capture.Batch";
        private const string CountKey = "CatMergeTown.T048Capture.Count";
        private const int WarmupFrames = 120;
        private const int SettleFrames = 6;
        private const int TimeoutFrames = 6000;

        private static int _frame;
        private static int _index;
        private static int _settle;
        private static bool _prepared;
        private static Camera _cam;
        private static RenderTexture _rt;
        private static readonly List<(Canvas canvas, RenderMode mode, Camera cam)> Canvases = new List<(Canvas, RenderMode, Camera)>();
        private static readonly List<string> Written = new List<string>();

        static CatMergeTownBoardAspectCapture()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            // 도메인 리로드 뒤 이미 플레이 중이면 이어서 진행한다
            if (SessionState.GetBool(ActiveKey, false) && EditorApplication.isPlaying) Begin();
        }

        [MenuItem("CatMergeTown/QA/Capture Board Screen 4 Aspect Ratios (T-048)")]
        public static void CaptureFromMenu() => Start(batch: false);

        /// <summary>-executeMethod 진입점.</summary>
        public static void RunBatch() => Start(batch: true);

        private static void Start(bool batch)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[CatMergeTown] T-048 캡처: 플레이 중에는 시작할 수 없다");
                return;
            }
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                // -nographics 로 열면 화면을 그릴 수 없어 검은 PNG 만 남는다 → 찍지 않고 실패로 끝낸다
                Debug.LogError("[CatMergeTown] T-048 캡처: 그래픽 장치가 없다 (-nographics 없이 실행해야 한다)");
                if (batch) EditorApplication.Exit(1);
                return;
            }
            if (!batch && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BackupSave();
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(BatchKey, batch);
            EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode) Begin();
            else if (change == PlayModeStateChange.EnteredEditMode) Finish();
        }

        private static void Begin()
        {
            _frame = 0;
            _index = 0;
            _settle = 0;
            _prepared = false;
            Written.Clear();
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            _frame++;
            if (_frame > TimeoutFrames)
            {
                Debug.LogError("[CatMergeTown] T-048 캡처: 시간 초과로 멈춘다");
                Stop();
                return;
            }
            if (_frame < WarmupFrames) return;

            try
            {
                if (!_prepared)
                {
                    PrepareScreen();
                    _prepared = true;
                }

                if (_index >= Resolutions.Length)
                {
                    if (StatsPath != null && !StatsStep()) return; // 12-16 배칭 측정: 몇 프레임 더 그려 숫자를 읽는다
                    Stop();
                    return;
                }

                var res = Resolutions[_index];
                if (_settle == 0) SetupResolution(res, SafeAreaFor(_index, res));
                if (++_settle < SettleFrames) return; // CanvasScaler·SafeArea·배치·BoardView 가 새 크기를 반영할 시간

                if (IsTutorialCapture) ShowTutorialPreview(); // 해상도마다 강조·딤 구멍을 다시 맞춘다
                Written.Add(Capture(res));
                if (IsLobbyCapture && _index == Resolutions.Length - 1) CaptureFilm(res);
                _index++;
                _settle = 0;
            }
            catch (Exception e)
            {
                Debug.LogError("[CatMergeTown] T-048 캡처 실패: " + e);
                Stop();
            }
        }

        // ───────── 12-16 배칭(드로우콜) 측정 ─────────
        // CMT_CAPTURE_STATS=파일경로 이면 캡처가 끝난 뒤 (마지막 해상도 그대로) 캡처 카메라만 켜서 몇 프레임 그리고
        // 프로파일러 렌더 카운터(Batches·SetPass·Draw Calls)와 캔버스에 보이는 그림 수·서로 다른 텍스처 수를 파일에 적는다.
        private static string StatsPath => Environment.GetEnvironmentVariable("CMT_CAPTURE_STATS") is string s && s.Length > 0 ? s : null;
        private static int _statsFrame;
        private static readonly List<Camera> StatsDisabled = new List<Camera>();
        private static Unity.Profiling.ProfilerRecorder _recBatches, _recSetPass, _recDraws;
        private static readonly List<string> StatsRows = new List<string>();

        /// <summary>측정이 끝나면 true.</summary>
        private static bool StatsStep()
        {
            if (_statsFrame == 0)
            {
                StatsDisabled.Clear();
                foreach (var c in UnityEngine.Object.FindObjectsOfType<Camera>())
                    if (c != _cam && c.enabled) { c.enabled = false; StatsDisabled.Add(c); }
                _cam.enabled = true; // 매 프레임 캡처 카메라만 그린다
                _recBatches = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Batches Count");
                _recSetPass = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
                _recDraws = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
                StatsRows.Clear();
            }
            _statsFrame++;
            if (_statsFrame >= 4 && _statsFrame < 10)
                StatsRows.Add($"frame{_statsFrame},batches={_recBatches.LastValue},setpass={_recSetPass.LastValue},draws={_recDraws.LastValue},editorBatches={UnityStats.batches},editorSetPass={UnityStats.setPassCalls},editorDraws={UnityStats.drawCalls}");
            if (_statsFrame < 10) return false;

            var graphics = UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Graphic>()
                .Where(g => g.isActiveAndEnabled && g.canvas != null && g.canvasRenderer != null && !g.canvasRenderer.cull && g.color.a > 0f).ToList();
            var textures = graphics.Select(g => g.mainTexture).Where(t => t != null).Distinct().ToList();
            var lines = new List<string>
            {
                $"screen={(IsLobbyCapture ? "lobby" : "board")},res={_rt.width}x{_rt.height}",
                $"graphics={graphics.Count},distinctTextures={textures.Count},canvases={UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.isActiveAndEnabled)}",
            };
            lines.AddRange(StatsRows);
            lines.Add("textures:");
            lines.AddRange(textures.Select(t => $"  {t.name} {t.width}x{t.height} x{graphics.Count(g => g.mainTexture == t)}"));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(StatsPath)));
            File.WriteAllLines(StatsPath, lines);
            Debug.Log("[CatMergeTown] 배칭 측정: " + string.Join(" | ", lines.Take(4)));
            _recBatches.Dispose(); _recSetPass.Dispose(); _recDraws.Dispose();
            _cam.enabled = false;
            foreach (var c in StatsDisabled) if (c != null) c.enabled = true;
            _statsFrame = 0;
            return true;
        }

        /// <summary>보드 화면만 보이게 한다. 보드가 아직 없으면 마을 1을 연다.</summary>
        private static void PrepareScreen()
        {
            // 12-11: CMT_CAPTURE_LOBBY=1 이면 보드 대신 섬 홈(마을 화면)을 마을 1 그림에 맞춰 찍는다 (주민·건물 앞뒤 확인용)
            if (IsLobbyCapture)
            {
                PrepareLobby();
                SetupCaptureCamera();
                return;
            }
            HideAll<TitleScreenView>();
            HideAll<LobbyScreenView>();
            HideAll<OpeningView>();
            HideAll<TutorialGuideView>();
            HideAll<VillageCompleteScreenView>();

            var board = UnityEngine.Object.FindObjectOfType<BoardView>(true);
            if (board == null) throw new InvalidOperationException("BoardView 가 씬에 없다");
            if (!board.gameObject.activeInHierarchy)
                for (var t = board.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
            if (board.Model == null && board.DataSource != null)
                board.StartVillage(GameDatabase.Load(board.DataSource), string.IsNullOrEmpty(board.VillageId) ? "V01" : board.VillageId);

            foreach (var f in UnityEngine.Object.FindObjectsOfType<SafeAreaFitter>(true)) f.enabled = false;

            // 12-10: CMT_CAPTURE_FRESH=1 이면 저장된 보드 대신 처음 시작 보드(start_board.csv)로 찍는다 (첫 화면 확인용)
            if (Environment.GetEnvironmentVariable("CMT_CAPTURE_FRESH") == "1" && board.DataSource != null)
            {
                var freshDb = GameDatabase.Load(board.DataSource);
                board.Bind(freshDb, BoardSetup.CreateStartBoard(freshDb));
            }

            // 12-12: CMT_CAPTURE_VILLAGE=V02 면 그 마을 보드로 찍는다 (마을이 바뀌어도 보드가 같은지 확인용)
            var boardVillage = Environment.GetEnvironmentVariable("CMT_CAPTURE_VILLAGE");
            if (!string.IsNullOrEmpty(boardVillage) && board.DataSource != null)
            {
                var villageDb = GameDatabase.Load(board.DataSource);
                // 12-13: CMT_CAPTURE_ORDER=4 면 그 마을 4번 이야기 주문부터 열고 생산기·아이템을 보드에 놓는다 (주문 카드 칸 수·새 아이템 그림 확인용)
                if (int.TryParse(Environment.GetEnvironmentVariable("CMT_CAPTURE_ORDER"), out int orderNo) && board.Model != null)
                {
                    MarkCaptureDone();
                    var gens = villageDb.Orders.Where(o => o.VillageId == boardVillage).SelectMany(o => o.Req).Select(r => r.Item.ChainId).Distinct().ToList();
                    villageDb.Orders.RemoveAll(o => o.VillageId == boardVillage && o.OrderNo < orderNo);
                    var put = villageDb.Generators.Where(g => gens.Contains(g.ChainId)).Select(g => BoardPiece.CreateGenerator(g.GenId))
                        .Concat(villageDb.Items.Where(i => i.ChainId == gens.Last()).Select(i => BoardPiece.CreateItem(i.Ref))).ToList();
                    for (int y = 0; y < board.Model.Height && put.Count > 0; y++)
                        for (int x = 0; x < board.Model.Width && put.Count > 0; x++)
                            if (board.Model.TryPlace(put[0], new Vector2Int(x, y))) put.RemoveAt(0);
                }
                // 12-14: CMT_CAPTURE_ITEMS=J:1,J:2,gen:cacao_basket 면 보드의 빈칸에 그 아이템·생산기를 놓는다 (새 아이콘 검수용)
                var itemsEnv = Environment.GetEnvironmentVariable("CMT_CAPTURE_ITEMS");
                if (!string.IsNullOrEmpty(itemsEnv) && board.Model != null)
                {
                    var put = new List<BoardPiece>();
                    foreach (var s in itemsEnv.Split(','))
                    {
                        var id = s.Trim();
                        if (id.StartsWith("gen:")) put.Add(BoardPiece.CreateGenerator(id.Substring(4)));
                        else if (ItemRef.TryParse(id, out var r)) put.Add(BoardPiece.CreateItem(r));
                    }
                    // 놓을 칸에 생산기가 아닌 아이템이 있으면 치운다 (메모리만 바꾸고 저장하지 않는다). 잠긴 칸은 건너뛴다
                    for (int y = 0; y < board.Model.Height && put.Count > 0; y++)
                        for (int x = 0; x < board.Model.Width && put.Count > 0; x++)
                        {
                            var cell = new Vector2Int(x, y);
                            board.Model.Unhide(cell); // 천 덮인 칸도 연다
                            var old = board.Model.Get(cell);
                            if (old != null && old.IsGenerator) continue;
                            if (old != null) board.Model.Remove(cell);
                            if (board.Model.TryPlace(put[0], cell)) put.RemoveAt(0);
                            else if (old != null) board.Model.TryPlace(old, cell);
                        }
                    if (put.Count > 0) Debug.LogWarning($"[CMT] 빈칸이 모자라 {put.Count}개를 못 놓았다");
                }
                board.StartVillage(villageDb, boardVillage);
            }

            MarkCaptureDone(); // 12-12 A27: 고친 과제에 따라 보드 배경이 바뀌는지 확인용

            // 12-14: CMT_CAPTURE_DELIVERED=12 면 치트(첫 주문 바로 납품)로 그만큼 납품해 손님 줄이 늘어난 모습을 찍는다 (메모리만)
            if (int.TryParse(Environment.GetEnvironmentVariable("CMT_CAPTURE_DELIVERED"), out int deliveredN))
            {
                for (int i = 0; i < deliveredN; i++)
                {
                    Debug.Log("[CMT] 캡처 납품 " + CatMergeTown.Debugging.Cheats.MakeOrderItems(true));
                    var model = UnityEngine.Object.FindObjectOfType<CatMergeTown.Hud.BoardScreenController>(true)?.Board?.Model;
                    if (model != null && model.Pieces().Count(p => p.Value.IsItem) > 30) // 보드가 차지 않게 아이템만 치운다
                        foreach (var c in model.Pieces().Where(p => p.Value.IsItem).Select(p => p.Key).ToList()) model.Remove(c);
                }
            }
            if (Environment.GetEnvironmentVariable("CMT_CAPTURE_READY") == "1") // 12-14: 첫 주문 재료를 채워 납품 체크를 찍는다
                Debug.Log("[CMT] 캡처 재료 " + CatMergeTown.Debugging.Cheats.MakeOrderItems(false));

            // 12-10: 환경 변수 CMT_CAPTURE_INVENTORY=1 이면 선반형 인벤토리를 열고 아이템 몇 개를 넣은 채 찍는다 (모양 확인용)
            if (Environment.GetEnvironmentVariable("CMT_CAPTURE_INVENTORY") == "1")
            {
                var panel = UnityEngine.Object.FindObjectOfType<CatMergeTown.Inventory.VillageInventoryPanel>(true);
                if (panel != null && panel.Inventory != null)
                {
                    panel.BuildUi();
                    foreach (var item in new[] { "A:1", "A:2", "B:3" })
                        if (ItemRef.TryParse(item, out var r)) panel.Inventory.TryAdd(BoardPiece.CreateItem(r));
                    panel.Open();
                }
            }

            // 12-12: CMT_CAPTURE_POPUP=energy 면 에너지 부족 창을 띄워 찍는다 (창 틀·닫기 배지 확인용, 아트 A30·A31)
            if (Environment.GetEnvironmentVariable("CMT_CAPTURE_POPUP") == "energy")
            {
                var popups = UnityEngine.Object.FindObjectOfType<CatMergeTown.Ads.AdPopupController>(true);
                if (popups != null) popups.OpenEnergyShortage();
            }

            if (Environment.GetEnvironmentVariable("CMT_CAPTURE_POPUP") == "daily") // 출석 창: 3일째를 받을 차례
            {
                var popups = UnityEngine.Object.FindObjectOfType<CatMergeTown.Ads.AdPopupController>(true);
                var store = new CatMergeTown.Economy.MemoryDailyRewardStore();
                store.Save(new CatMergeTown.Economy.DailyRewardState { nextDay = 2, lastClaimDate = "2000-01-01", totalClaims = 2 });
                var daily = popups.GetComponent<CatMergeTown.Economy.DailyRewardView>();
                if (daily == null) daily = popups.gameObject.AddComponent<CatMergeTown.Economy.DailyRewardView>();
                daily.Service = new CatMergeTown.Economy.DailyRewardService(() => DateTime.Now, store);
                daily.Open();
            }
            if (Environment.GetEnvironmentVariable("CMT_CAPTURE_POPUP") == "shop")
            {
                var shop = UnityEngine.Object.FindObjectOfType<CatMergeTown.Economy.ShopView>(true);
                if (shop != null) shop.Open();
                else Debug.LogWarning("[CatMergeTown] 상점 창 캡처: ShopView 가 없다");
            }

            SetupCaptureCamera();
        }

        // 12-11: CMT_CAPTURE_TUTORIAL=1 이면 보드 위에 튜토리얼 첫 안내(주문 소개: 주문 카드 강조 + 딤 + 안내 상자)를 띄워 찍는다 (아트 A25·A26 확인용)
        private static bool IsTutorialCapture => Environment.GetEnvironmentVariable("CMT_CAPTURE_TUTORIAL") == "1";

        private static void ShowTutorialPreview()
        {
            var guide = UnityEngine.Object.FindObjectOfType<TutorialGuideView>(true);
            var orders = UnityEngine.Object.FindObjectOfType<CatMergeTown.Hud.OrderPanelView>(true);
            if (guide == null) return;
            RectTransform target = null;
            if (orders != null)
                foreach (var card in orders.Cards)
                    if (card != null && card.Root != null && card.Root.activeInHierarchy) { target = (RectTransform)card.Root.transform; break; }
            guide.gameObject.SetActive(true);
            guide.enabled = false; // 실제 진행 상태로 되돌리는 Refresh 를 막는다
            Canvas.ForceUpdateCanvases();
            guide.ShowLayoutPreview(TutorialStep.OrderIntro, "곰 요리사", "밀가루가 필요해요! 밀 바구니를 눌러 밀을 모아 봐요", target);
            Canvas.ForceUpdateCanvases();
        }

        private static bool IsLobbyCapture => Environment.GetEnvironmentVariable("CMT_CAPTURE_LOBBY") == "1";

        /// <summary>CMT_CAPTURE_DONE 의 과제를 고친 것으로 기록한다 (메모리 기록이라 저장은 그대로).</summary>
        private static void MarkCaptureDone()
        {
            var doneEnv = Environment.GetEnvironmentVariable("CMT_CAPTURE_DONE");
            if (string.IsNullOrEmpty(doneEnv)) return;
            CatMergeTown.Data.HomeProgress.Store = new CatMergeTown.Data.MemoryHomeProgressStore();
            var cv = Environment.GetEnvironmentVariable("CMT_CAPTURE_VILLAGE");
            foreach (var id in doneEnv.Split(','))
            {
                var at = id.Trim().Split(':'); // V03:seed 처럼 적으면 다른 마을 과제
                string inVillage = at.Length > 1 ? at[0] : string.IsNullOrEmpty(cv) ? "V01" : cv;
                var step = at[at.Length - 1].Split('#'); // roof#1 = 1단계(치우기)까지만 (12-14)
                if (step.Length < 2) { CatMergeTown.Data.HomeProgress.MarkDone(inVillage, step[0]); continue; }
                for (int s = 0; s < int.Parse(step[1]); s++) CatMergeTown.Data.HomeProgress.MarkStep(inVillage, step[0]);
            }
        }

        /// <summary>12-13: 찍을 마을이 잠겨 있으면 주민·연기가 숨는다 → 그 마을까지 열린 것으로 본다 (메모리만 바꾸고 기기에 저장하지 않는다).</summary>
        private static void OpenVillageForCapture(string villageId)
        {
            var progress = UnityEngine.Object.FindObjectOfType<CatMergeTown.Hud.BoardScreenController>(true)?.VillageProgress;
            if (string.IsNullOrEmpty(villageId) || !(progress?.UnlockedVillageIds is List<string> open) || open.Contains(villageId)) return;
            open.Add(villageId);
        }

        private static void PrepareLobby()
        {
            HideAll<TitleScreenView>();
            HideAll<OpeningView>();
            HideAll<TutorialGuideView>();
            HideAll<VillageCompleteScreenView>();
            var lobby = UnityEngine.Object.FindObjectOfType<LobbyScreenView>(true);
            if (lobby == null) throw new InvalidOperationException("LobbyScreenView 가 씬에 없다");
            for (var t = lobby.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
            // 12-11: CMT_CAPTURE_DONE=roof,hall,boat… 면 그 과제를 고친 상태로 찍는다 (마을 활기 확인용, 메모리 기록이라 저장은 그대로)
            var doneEnv = Environment.GetEnvironmentVariable("CMT_CAPTURE_DONE");
            MarkCaptureDone();
            OpenVillageForCapture(Environment.GetEnvironmentVariable("CMT_CAPTURE_VILLAGE"));
            lobby.ShowOnStart();
            // 섬 홈 튜토리얼은 로비와 같은 오브젝트에 붙어 있다 → 컴포넌트만 끄고 안내 층만 숨긴다 (오브젝트를 끄면 로비도 꺼진다)
            foreach (var t in UnityEngine.Object.FindObjectsOfType<IslandHomeTutorialView>(true))
            {
                t.enabled = false;
                var overlay = lobby.RootRect != null ? lobby.RootRect.Find(IslandHomeTutorialView.OverlayName) : null;
                if (overlay != null) overlay.gameObject.SetActive(false);
            }
            // 첫 복구 안내(띠·손가락)도 주민을 덮으니 끈다 (안내는 매 프레임 다시 켤 수 있어 컴포넌트까지 끈다)
            foreach (var g in UnityEngine.Object.FindObjectsOfType<FirstRepairGuide>(true)) g.enabled = false;
            foreach (var t in UnityEngine.Object.FindObjectsOfType<RectTransform>(true))
                if (t.name == FirstRepairGuide.OverlayName) t.gameObject.SetActive(false); // 로비·보드 어느 캔버스에 있든
            var village = Environment.GetEnvironmentVariable("CMT_CAPTURE_VILLAGE");
            if (string.IsNullOrEmpty(village)) village = "V01";
            var art = lobby.Layout != null && lobby.Layout.villageArts != null ? lobby.Layout.villageArts.Find(a => a != null && a.villageId == village) : null;
            var focus = art != null ? art.mapPosition : lobby.GetPinPosition(village);
            // 12-13: CMT_CAPTURE_FOCUS=0.41,0.28 이면 그 지도 자리를 본다 (마을이 커서 한 화면에 다 안 들어온다)
            var at = (Environment.GetEnvironmentVariable("CMT_CAPTURE_FOCUS") ?? "").Split(',');
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (at.Length == 2 && float.TryParse(at[0], System.Globalization.NumberStyles.Float, inv, out float fx) && float.TryParse(at[1], System.Globalization.NumberStyles.Float, inv, out float fy)) focus = new Vector2(fx, fy);
            lobby.FocusCamera(focus);
            if (!string.IsNullOrEmpty(doneEnv))
            {
                lobby.RefreshVillageArts();
                lobby.SpawnVisitorsForTest(2, 3f); // 배가 데려온 손님이 걸어 들어오는 중
                lobby.TickLifeForTest(4f);          // 갈매기·연기가 화면에 나온 뒤
                if (Environment.GetEnvironmentVariable("CMT_CAPTURE_SAIL") == "1" && lobby.TapLifeForTest("VillageObj_boat"))
                    lobby.TickLifeForTest(2.2f);    // 12-11: 배가 나가는 중 (물살)
                lobby.TapLifeForTest("Resident_N01"); // 12-11: 한마디 말풍선
                Debug.Log($"[CatMergeTown] 마을 활기 캡처: 갈매기 {lobby.GullCount}, 앉은 갈매기 {lobby.SitGullCount}, 나비 {lobby.ButterflyCount}, 방문객 {lobby.VisitorCount}, 말풍선 {lobby.SpeechCount}");
            }
            // 12-12: CMT_CAPTURE_STORY=roof 면 그 과제의 사연 창(편지지·봉인)을 띄워 찍는다
            var storyEnv = Environment.GetEnvironmentVariable("CMT_CAPTURE_STORY");
            if (!string.IsNullOrEmpty(storyEnv))
            {
                var quest = lobby.GetComponent<LobbyQuestLayer>();
                var home = lobby.Layout != null ? lobby.Layout.GetHome(village) : null;
                var task = home != null && home.tasks != null ? home.tasks.Find(t => t != null && t.taskId == storyEnv) : null;
                if (quest != null && task != null) quest.OpenStory(village, task);
                else Debug.LogWarning($"[CatMergeTown] 사연 창 캡처: 과제 {storyEnv} 를 못 찾음");
                Canvas.ForceUpdateCanvases();
            }
            foreach (var f in UnityEngine.Object.FindObjectsOfType<SafeAreaFitter>(true)) f.enabled = false;
        }

        private static void SetupCaptureCamera()
        {
            var src = Camera.main;
            var go = new GameObject("T048_CaptureCamera");
            _cam = go.AddComponent<Camera>();
            if (src != null) _cam.CopyFrom(src);
            else
            {
                _cam.orthographic = true;
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = Color.black;
            }
            _cam.enabled = false; // 직접 Render() 한다

            Canvases.Clear();
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>(true))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                Canvases.Add((c, c.renderMode, c.worldCamera));
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = _cam;
                c.planeDistance = Mathf.Clamp(1f, _cam.nearClipPlane + 0.01f, _cam.farClipPlane - 0.01f);
            }
        }

        private static void HideAll<T>() where T : Component
        {
            foreach (var c in UnityEngine.Object.FindObjectsOfType<T>(true))
                if (c != null) c.gameObject.SetActive(false);
        }

        private static void SetupResolution(Vector2Int res, Rect safeArea)
        {
            if (_rt != null) { _cam.targetTexture = null; _rt.Release(); UnityEngine.Object.Destroy(_rt); }
            _rt = new RenderTexture(res.x, res.y, 24, RenderTextureFormat.ARGB32);
            _cam.targetTexture = _rt;
            var screen = new Vector2(res.x, res.y);
            foreach (var f in UnityEngine.Object.FindObjectsOfType<SafeAreaFitter>(true))
                f.ApplySafeArea(safeArea, screen);
            _cam.Render(); // 캔버스가 카메라 크기를 읽도록 한 번 그린다
            Canvas.ForceUpdateCanvases();
        }

        private static string Capture(Vector2Int res)
        {
            foreach (var a in UnityEngine.Object.FindObjectsOfType<BoardScreenLayoutApplier>(true)) a.Apply();
            Canvas.ForceUpdateCanvases();
            _cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(res.x, res.y, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, res.x, res.y), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            Directory.CreateDirectory(OutputFolder);
            var path = $"{OutputFolder}/T-048_{(IsLobbyCapture ? "lobby" : "board")}_{res.x}x{res.y}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            Debug.Log($"[CatMergeTown] T-048 캡처: {path}");
            return path;
        }

        /// <summary>12-13: CMT_CAPTURE_FILM=120 이면 0.1초씩 흘리며 그만큼 이어 찍는다 → Logs/Film/####.png (걷기·연기는 멈춘 그림 한 장으로 확인할 수 없다).</summary>
        private static void CaptureFilm(Vector2Int res)
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("CMT_CAPTURE_FILM"), out int count) || count <= 0) return;
            var lobby = UnityEngine.Object.FindObjectOfType<LobbyScreenView>();
            if (lobby == null) return;
            const string dir = "Logs/Film";
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            var tex = new Texture2D(res.x, res.y, TextureFormat.RGB24, false);
            var prev = RenderTexture.active;
            for (int i = 0; i < count; i++)
            {
                lobby.TickLifeForTest(0.1f);
                lobby.AnimateStandees(Time.unscaledTime + i * 0.1f);
                Canvas.ForceUpdateCanvases();
                _cam.Render();
                RenderTexture.active = _rt;
                tex.ReadPixels(new Rect(0, 0, res.x, res.y), 0, 0);
                File.WriteAllBytes($"{dir}/{i:0000}.png", tex.EncodeToPNG());
            }
            RenderTexture.active = prev;
            UnityEngine.Object.Destroy(tex);
        }

        private static void Stop()
        {
            EditorApplication.update -= Tick;
            foreach (var (canvas, mode, cam) in Canvases)
            {
                if (canvas == null) continue;
                canvas.renderMode = mode;
                canvas.worldCamera = cam;
            }
            Canvases.Clear();
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            if (_rt != null) { _rt.Release(); UnityEngine.Object.Destroy(_rt); }
            _cam = null;
            _rt = null;
            SessionState.SetInt(CountKey, Written.Count); // 플레이 종료 시 도메인 리로드로 static 이 지워져도 남긴다
            Debug.Log($"[CatMergeTown] T-048 캡처 {Written.Count}/{Resolutions.Length} 장 완료");
            EditorApplication.ExitPlaymode();
        }

        private static void Finish()
        {
            bool batch = SessionState.GetBool(BatchKey, false);
            int count = SessionState.GetInt(CountKey, 0);
            SessionState.EraseBool(ActiveKey);
            SessionState.EraseBool(BatchKey);
            SessionState.EraseInt(CountKey);
            RestoreSave();
            AssetDatabase.Refresh();
            // 배치 실행: 4장을 모두 찍었을 때만 0, 아니면 1 로 끝내 봇이 실패를 알 수 있게 한다
            if (batch) EditorApplication.Exit(count >= Resolutions.Length ? 0 : 1);
        }

        // ───────── 기기 저장 파일 보호 ─────────

        private static string BackupFolder => Path.Combine(Path.GetTempPath(), "CatMergeTown_T048_SaveBackup");

        private static IEnumerable<string> SaveFiles()
        {
            var p = GameSaveService.DefaultPath;
            yield return p;
            yield return p + ".bak";
            yield return p + ".tmp";
        }

        private static void BackupSave()
        {
            if (Directory.Exists(BackupFolder)) Directory.Delete(BackupFolder, true);
            Directory.CreateDirectory(BackupFolder);
            foreach (var f in SaveFiles())
                if (File.Exists(f)) File.Copy(f, Path.Combine(BackupFolder, Path.GetFileName(f)), true);
            File.WriteAllText(Path.Combine(BackupFolder, "marker"), "1");
        }

        private static void RestoreSave()
        {
            if (!File.Exists(Path.Combine(BackupFolder, "marker"))) return;
            foreach (var f in SaveFiles())
            {
                var b = Path.Combine(BackupFolder, Path.GetFileName(f));
                if (File.Exists(b)) File.Copy(b, f, true);
                else if (File.Exists(f)) File.Delete(f); // 플레이 전에 없던 파일은 지운다
            }
            Directory.Delete(BackupFolder, true);
        }
    }
}
