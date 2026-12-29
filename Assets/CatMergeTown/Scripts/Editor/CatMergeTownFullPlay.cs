using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Dialogue;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Loading;
using CatMergeTown.Lobby;
using CatMergeTown.Opening;
using CatMergeTown.Save;
using CatMergeTown.Tutorial;
using CatMergeTown.UI;
using CatMergeTown.Villages;
using TMPro;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build.DataBuilders;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 전체 플레이 TC 자동 실행 (QA/TC_전체플레이.md). 새 저장으로 로딩 화면부터 마을 1 완료 → 마을 2 입장까지 실제 화면 버튼·보드 조작으로 플레이한다.
    /// 장면마다 1080×2340(노치) 그림을 프로젝트의 Logs/FullPlay 에 남기고, 그때 떠 있는 글자의 넘침·빠진 글자를 검사한다.
    /// 배치: Unity.exe -batchmode -projectPath . -executeMethod CatMergeTown.Editor.CatMergeTownFullPlay.RunBatch (-nographics 없이, -quit 없이)
    /// 주의: 저장 파일과 이 프로젝트의 PlayerPrefs 를 지운다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownFullPlay
    {
        public const string OutputFolder = "Logs/FullPlay";
        private const string Tag = "[FullPlay]";
        private const string KActive = "cmt.fullplay.active", KBatch = "cmt.fullplay.batch", KLog = "cmt.fullplay.log", KFail = "cmt.fullplay.fail", KDone = "cmt.fullplay.done";
        private static readonly Vector2Int Res = new Vector2Int(1080, 2340);
        private static readonly Rect Safe = new Rect(0f, 66f, 1080f, 2340f - 66f - 110f);

        private static readonly Stack<IEnumerator> Routine = new Stack<IEnumerator>();
        private static readonly HashSet<string> TextProblems = new HashSet<string>();
        private static Camera _cam;
        private static RenderTexture _rt;
        private static int _shot;
        private static bool _ok;

        static CatMergeTownFullPlay()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += OnUpdate;
            Application.logMessageReceived += OnLog;
        }

        private static bool Active => SessionState.GetBool(KActive, false);

        [MenuItem("CatMergeTown/QA/Full Play TC (deletes save)")]
        private static void RunFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorUtility.DisplayDialog("전체 플레이 TC", "저장 파일과 이 프로젝트의 PlayerPrefs 를 지우고 처음부터 자동으로 플레이합니다.", "시작", "취소")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Begin(false);
        }

        public static void RunBatch() => Begin(true);

        private static void Begin(bool batch)
        {
            if (Directory.Exists(OutputFolder)) Directory.Delete(OutputFolder, true);
            Directory.CreateDirectory(OutputFolder);
            UseAssetDatabasePlayMode();
            SessionState.SetBool(KActive, true);
            SessionState.SetBool(KBatch, batch);
            SessionState.SetString(KLog, "");
            SessionState.SetInt(KFail, 0);
            SessionState.SetBool(KDone, false);
            CatMergeTownFirstFlowQaMenu.ResetToNewSave();
            EditorSceneManager.OpenScene(CatMergeTownSceneAssembler.LoadingScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        /// <summary>그림을 Addressables 빌드 없이 에셋에서 바로 읽게 한다 (이 PC 의 에디터 설정만 바뀐다).</summary>
        private static void UseAssetDatabasePlayMode()
        {
            var s = AddressableAssetSettingsDefaultObject.Settings;
            if (s == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/AddressableAssetsData")) AssetDatabase.CreateFolder("Assets", "AddressableAssetsData");
                s = AssetDatabase.LoadAssetAtPath<AddressableAssetSettings>("Assets/CatMergeTown/AddressableAssetsData/AddressableAssetSettings.asset");
                AddressableAssetSettingsDefaultObject.Settings = s;
            }
            for (int i = 0; s != null && i < s.DataBuilders.Count; i++)
                if (s.DataBuilders[i] is BuildScriptFastMode) s.ActivePlayModeDataBuilderIndex = i;
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (!Active) return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                Routine.Clear();
                TextProblems.Clear();
                _shot = 0;
                Routine.Push(Play());
            }
            else if (change == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += Finish;
        }

        private static void OnUpdate()
        {
            if (!Active || !EditorApplication.isPlaying || Routine.Count == 0) return;
            while (Routine.Count > 0)
            {
                var top = Routine.Peek();
                bool moved;
                try { moved = top.MoveNext(); }
                catch (Exception e)
                {
                    Check("중단", false, e.GetType().Name + " " + e.Message);
                    Debug.Log(Tag + " " + e.StackTrace);
                    try { Snap("중단"); } catch (Exception) { /* 그림 없이 끝낸다 */ }
                    Routine.Clear();
                    EditorApplication.ExitPlaymode();
                    return;
                }
                if (!moved) { Routine.Pop(); continue; }
                if (top.Current is IEnumerator nested) { Routine.Push(nested); continue; }
                return;
            }
            SessionState.SetBool(KDone, true);
            EditorApplication.ExitPlaymode();
        }

        private static void OnLog(string msg, string stack, LogType type)
        {
            if (!Active || !EditorApplication.isPlaying || (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)) return;
            if (msg != null && msg.StartsWith(Tag, StringComparison.Ordinal)) return;
            if (stack != null && stack.Contains("UnityEditor.Search.SearchDatabase")) return; // 유니티 6 편집기 검색 기능의 오류 (게임과 무관)
            Check("TC-12", false, "콘솔 " + type + ": " + (msg ?? "").Split('\n')[0]);
        }

        private static void Finish()
        {
            if (!Active) return;
            bool done = SessionState.GetBool(KDone, false);
            int fail = SessionState.GetInt(KFail, 0);
            bool batch = SessionState.GetBool(KBatch, false);
            SessionState.EraseBool(KActive);
            string text = $"# 전체 플레이 TC 결과 {DateTime.Now:yyyy-MM-dd HH:mm}\n\n끝까지 진행: {(done ? "예" : "아니오")} · 실패 {fail}개\n\n```\n{SessionState.GetString(KLog, "")}```\n";
            File.WriteAllText(OutputFolder + "/result.md", text, new UTF8Encoding(false));
            Debug.Log($"{Tag} 끝. 완료={done} 실패={fail} → {OutputFolder}/result.md");
            if (batch) EditorApplication.Exit(done && fail == 0 ? 0 : 1);
        }

        private static void Log(string line)
        {
            Debug.Log(Tag + " " + line);
            SessionState.SetString(KLog, SessionState.GetString(KLog, "") + line.Replace('\n', ' ') + "\n");
        }

        private static bool Check(string id, bool ok, string what)
        {
            Log($"{(ok ? "O" : "X")} {id} {what}");
            if (!ok) SessionState.SetInt(KFail, SessionState.GetInt(KFail, 0) + 1);
            return ok;
        }

        private static void Require(string id, bool ok, string what)
        {
            if (!Check(id, ok, what)) throw new InvalidOperationException("진행 불가: " + id + " " + what);
        }

        private static IEnumerator WaitUntil(Func<bool> cond, float sec)
        {
            float end = Time.realtimeSinceStartup + sec;
            while (true)
            {
                if (cond()) { _ok = true; yield break; }
                if (Time.realtimeSinceStartup > end) { _ok = false; yield break; }
                yield return null;
            }
        }

        private static IEnumerator Wait(float sec)
        {
            float end = Time.realtimeSinceStartup + sec;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        private static T Find<T>() where T : Component => UnityEngine.Object.FindObjectOfType<T>(true);

        private static void Click(GameObject go)
        {
            ExecuteEvents.Execute(go, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        }

        private static Button ButtonNamed(string name) =>
            UnityEngine.Object.FindObjectsOfType<Button>().FirstOrDefault(b => b.name == name && b.isActiveAndEnabled);

        // ───────── 화면 그림·글자 검사 ─────────

        /// <summary>모든 Overlay 캔버스를 1080×2340 그림에 그리도록 바꾼다 (배치 모드의 640×480 창과 상관없이 폰 화면으로 본다).</summary>
        private static void PhoneScreen()
        {
            if (_cam == null)
            {
                var go = new GameObject("FullPlayCamera");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _cam = go.AddComponent<Camera>();
                _cam.orthographic = true;
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = Color.black;
                _cam.enabled = false;
                _rt = new RenderTexture(Res.x, Res.y, 24, RenderTextureFormat.ARGB32);
                _cam.targetTexture = _rt;
            }
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>(true))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = _cam;
                c.planeDistance = 1f;
            }
            foreach (var f in UnityEngine.Object.FindObjectsOfType<SafeAreaFitter>(true))
            {
                f.enabled = false;
                f.ApplySafeArea(Safe, new Vector2(Res.x, Res.y));
            }
            Canvas.ForceUpdateCanvases();
        }

        private static void Snap(string name)
        {
            PhoneScreen();
            _cam.Render();
            Canvas.ForceUpdateCanvases();
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(Res.x, Res.y, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Res.x, Res.y), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes($"{OutputFolder}/{++_shot:00}_{name}.png", tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);

            foreach (var t in UnityEngine.Object.FindObjectsOfType<TMP_Text>())
            {
                if (string.IsNullOrEmpty(t.text) || t.text.Length == 1 || !t.isActiveAndEnabled || t.color.a < 0.05f) continue;
                string shown = t.textPreprocessor != null ? t.textPreprocessor.PreprocessText(t.text) : t.text;
                string why = null;
                if (t.isTextOverflowing) why = "칸을 넘친다";
                else if (t.font != null && !t.font.HasCharacters(shown.Replace("\n", "").Replace("\r", ""), out List<char> missing) && !shown.Contains("<"))
                    why = "폰트에 없는 글자 " + string.Join("", missing);
                if (Loc.IsActive && t.transform.parent?.name != "CheatToggle" && LocTable.HasHangul(shown) && TextProblems.Add("ko" + t.text))
                    Check("TC-19", false, $"[{name}] 번역 안 됨 \"{t.text}\" ({t.transform.parent?.name}/{t.name})");
                if (why != null && TextProblems.Add(t.name + t.text)) Check("TC-13", false, $"[{name}] \"{t.text}\" ({t.transform.parent?.name}/{t.name}) {why}");
            }
        }

        // ───────── 플레이 ─────────

        private static BoardScreenController Ctl => Find<BoardScreenController>();
        private static LobbyScreenView Lobby => Find<LobbyScreenView>();

        private static IEnumerator Play()
        {
            // TC-01 로딩 → 터치 → 인트로 → SKIP → 섬 홈
            LoadingFlowController loading = null;
            yield return WaitUntil(() => (loading = Find<LoadingFlowController>()) != null && loading.Flow != null && loading.Flow.State == LoadingFlowState.WaitingForTouch, 30f);
            Require("TC-01", _ok, "로딩이 끝나고 터치를 기다린다");
            PhoneScreen();
            yield return Wait(0.6f);
            Snap("로딩");
            yield return Wait(0.5f);
            Snap("로딩2");
            var prompt = loading.View.TouchPrompt;
            Check("TC-01", prompt != null && prompt.isActiveAndEnabled && prompt.text.Length > 0, $"터치 문구 \"{(prompt != null ? prompt.text : "")}\" 투명도 {(prompt != null ? prompt.alpha : 0f):0.00}");
            loading.OnScreenTouched();
            yield return WaitUntil(() => SceneManager.GetActiveScene().buildIndex == 1 && Lobby != null && Find<OpeningView>() != null && Find<OpeningView>().IsPlaying, 20f);
            Require("TC-01", _ok, "터치 → 인트로 재생");
            PhoneScreen();
            yield return Wait(5f);
            Snap("인트로");
            // 12-06: 인트로 캐릭터(모카·보리) 등장 컷
            yield return Wait(5f);
            Snap("인트로_모카");
            Check("TC-01", Find<OpeningView>().CurrentPortrait != null || !Find<OpeningView>().IsPlaying || Find<OpeningView>().Player.CurrentLine == null, "인트로 컷 3 캐릭터");
            yield return Wait(5.5f);
            Snap("인트로_보리");
            Find<OpeningView>().Skip();
            yield return WaitUntil(() => Lobby.IsShown && !Find<OpeningView>().IsPlaying, 5f);
            Require("TC-01", _ok, "SKIP → 섬 홈");

            // TC-02 섬 홈 안내 → [머지]
            var isl = Lobby.GetComponent<IslandHomeTutorialView>();
            yield return WaitUntil(() => isl.IsOverlayVisible && !isl.IsCovered && isl.IsTextComplete, 15f);
            Require("TC-02", _ok, "섬 홈 대사가 나온다");
            Snap("섬홈_대사");
            Check("TC-02", isl.ShownPortrait != null, $"섬 홈 대사에 말하는 캐릭터 그림 ({isl.ShownSpeaker})");
            for (int i = 0; i < 12 && isl.Step == IslandHomeStep.Dialogue; i++) { isl.Tap(); yield return Wait(0.15f); }
            Require("TC-02", isl.Step == IslandHomeStep.PressMerge, "대사 뒤 [머지] 안내");
            yield return Wait(1.5f);
            Snap("섬홈_머지안내");
            Click(Lobby.MergeButton.gameObject);
            yield return WaitUntil(() => !Lobby.IsShown && isl.Step == IslandHomeStep.Done, 10f);
            Require("TC-02", _ok, "[머지] → 보드");

            // TC-03 튜토리얼: 주문 소개 → 생산기 → 머지 → ✓ 납품
            var guide = Find<TutorialGuideView>();
            yield return DialogueShot("주문대사");
            yield return WaitUntil(() => guide.IsOverlayVisible && guide.IsTextComplete, 15f);
            Require("TC-03", _ok, "튜토리얼 안내가 뜬다");
            Snap("튜토리얼_주문소개");
            guide.Tap();
            var seen = new HashSet<TutorialStep>();
            float end = Time.realtimeSinceStartup + 60f;
            var ctl = Ctl;
            while (guide.Flow.IsActive && Time.realtimeSinceStartup < end && ctl.Orders.Progress.CompletedCount == 0)
            {
                if (guide.IsOverlayVisible && seen.Add(guide.Flow.Step)) { yield return Wait(1.2f); Snap("튜토리얼_" + guide.Flow.Step); }
                yield return BoardStep(true);
            }
            Require("TC-03", ctl.Orders.Progress.CompletedCount > 0, "주문 1 을 만들어 ✓ 로 납품했다");
            Check("TC-03", guide.Script.deliverText.Contains("✓"), "납품 안내 문구가 ✓ 버튼을 말한다");
            for (int i = 0; i < 40 && !guide.Flow.IsFinished; i++) { yield return Pass(); yield return Wait(0.3f); }
            Require("TC-04", guide.Flow.IsFinished, "주문 1 뒤 튜토리얼이 끝난다");

            var hint = Lobby.GetComponent<HomeRestoreHint>();
            for (int i = 0; i < 30 && !hint.IsBubbleShown; i++) { yield return Pass(); yield return Wait(0.3f); }
            var frg = Lobby.GetComponent<FirstRepairGuide>();
            for (int i = 0; i < 10 && !hint.IsBubbleShown && !frg.IsVisible && ctl.Gold.Amount >= 20; i++) { yield return Pass(); yield return Wait(0.3f); }
            if (Check("TC-15", hint.IsBubbleShown || frg.IsVisible || ctl.Gold.Amount < 20, $"고칠 골드({ctl.Gold.Amount})가 모이면 [홈] 안내 말풍선 (지붕 20)")) { yield return Wait(0.5f); Snap("보드_홈안내말풍선"); }

            // TC-05 주문 진행 (주문 3개까지)
            yield return PlayOrders(3, 400f);
            yield return Wait(1.5f);
            yield return Pass();
            Snap("보드_주문2개");

            // TC-06 에너지 부족 팝업 → 골드 충전
            var ads = Find<AdPopupController>();
            // 시험용 골드: 충전(50)과 빵집 지붕(26)을 둘 다 해 볼 수 있게 채운다
            if (ctl.Gold.Amount < 90) { Log($"시험용 골드 {ctl.Gold.Amount} → 90"); ctl.Gold.Add(90 - ctl.Gold.Amount); }
            int had = ctl.Energy.Current;
            if (had > 0) ctl.Energy.TrySpend(had);
            // 12-06: 밀 바구니가 쿨타임이면 (공구 상자는 아직 잠김) 쿨타임을 채우고 시험한다
            if (!ctl.Board.Model.Pieces().Any(p => p.Value.IsGenerator && !p.Value.IsFragment && Gens.CanProduceIgnoringEnergy(p.Value.GenId)))
                Gens.Svc.RefillNow("wheat_basket");
            var gen = ctl.Board.Model.Pieces().First(p => p.Value.IsGenerator && !p.Value.IsFragment && Gens.CanProduceIgnoringEnergy(p.Value.GenId)).Value;
            ctl.Board.TapPiece(gen);
            yield return Wait(0.6f);
            if (Check("TC-06", ads.IsEnergyShortageOpen, "에너지 0 에서 생산기 탭 → 부족 팝업"))
            {
                Snap("에너지부족");
                int gold = ctl.Gold.Amount;
                int price = ads.GoldRefillPrice; // 12-14: 사고 나면 두 배
                bool can = gold >= price;
                if (can) Click(ads.ShortageGoldButton.gameObject);
                else ads.CloseAll();
                yield return null;
                Check("TC-06", !can || (ctl.Energy.Current >= ads.GoldRefillEnergy && ctl.Gold.Amount == gold - price && ads.GoldRefillPrice == price * 2), can ? "골드로 충전 (골드 차감·에너지 증가·다음 값 두 배)" : $"골드 {gold} < {price} 라 버튼을 누르지 않음");
                ads.OpenEnergyShortage();
                yield return null;
                Snap("에너지부족_두번째값");
                ads.CloseAll();
                var shop = Find<CatMergeTown.Economy.ShopView>();
                if (shop != null)
                {
                    shop.Open();
                    yield return null;
                    Snap("상점");
                    shop.Close();
                }
                var settings = Find<CatMergeTown.Audio.SettingsScreenView>();
                if (settings != null)
                {
                    settings.Open();
                    yield return null;
                    Snap("설정");
                    Check("TC-06", settings.ShowsLogin == CatMergeTown.Auth.AuthService.LoginEnabled, "설정 창 로그인 칸 = 로그인 기능 켜짐 여부");
                    settings.Close();
                }
            }
            ctl.Energy.Grant(Mathf.Max(0, had - ctl.Energy.Current)); // 시험하려고 비운 만큼 되돌린다

            // TC-07 인벤토리
            var inv = ButtonNamed("InventoryButton");
            if (Check("TC-07", inv != null, "[인벤토리] 버튼"))
            {
                Click(inv.gameObject);
                yield return Wait(0.6f);
                Snap("인벤토리");
                Find<CatMergeTown.Inventory.VillageInventoryPanel>().Close();
            }

            // TC-15 고칠 골드가 모이면 [홈] 안내
            yield return Pass();
            yield return Wait(0.5f);
            Check("TC-15", hint.IsBadgeShown, "[홈] 버튼에 ! 표시");
            Snap("보드_홈안내표시");
            // TC-18 (12-06) 튜토리얼 연장: 첫 건물 복구까지 손가락 안내
            Check("TC-18", frg.Phase == FirstRepairPhase.PressHome, $"골드가 모이면 [홈] 을 가리킨다 ({frg.Phase})");
            Snap("첫복구_홈");

            // TC-08 [홈] → 복구 과제 → TC-09 [머지]
            var home = ButtonNamed("HomeButton");
            Require("TC-08", home != null, "[홈] 버튼");
            Click(home.gameObject);
            yield return WaitUntil(() => Lobby.IsShown, 3f);
            Require("TC-08", _ok, "[홈] → 섬 홈");
            yield return Wait(0.8f);
            var quest = Lobby.GetComponent<LobbyQuestLayer>();
            frg.Refresh();
            yield return Wait(0.3f);
            Snap("섬홈_과제");
            Check("TC-18", frg.Phase == FirstRepairPhase.PressBubble && quest.IsRedDotShown("roof"), $"섬 홈: 빵집 말풍선을 가리키고 빨간 점 ({frg.Phase})");
            string vid = Lobby.CurrentVillageId;
            var task = Lobby.Layout.GetHome(vid).tasks.First(t => t.taskId == "roof");
            int goldBefore = ctl.Gold.Amount;
            int firstCost = LobbyQuestLayer.StepCost(vid, task); // 12-14: 한 채를 3번에 나눠 고친다 — 첫 단계(치우기)
            // 쓴 골드만 센다 (연출 중 방울이 시간이 다 돼 사라지면 expire_gold 를 받는다 — 12-05)
            int goldSpent = 0, goldLast = goldBefore;
            System.Action<int> onGold = g => { if (g < goldLast) goldSpent += goldLast - g; goldLast = g; };
            ctl.Gold.Changed += onGold;
            var bubble = ButtonNamed("Quest_roof");
            Check("TC-08", bubble != null && bubble.interactable, "빵집 과제 말풍선을 누를 수 있다");
            if (bubble != null) Click(bubble.gameObject);
            yield return Wait(0.4f);
            Check("TC-08", quest.Story.IsOpen && quest.Story.StoryText.Length > 5, "사연 창이 뜬다");
            Snap("사연창");
            frg.Refresh();
            Check("TC-18", frg.Phase == FirstRepairPhase.PressFix, $"사연 창: [고쳐 주기] 를 가리킨다 ({frg.Phase})");
            Click(quest.Story.FixButton.gameObject);
            yield return Wait(1.2f);
            Check("TC-08", quest.Story.IsPlaying && Lobby.IsInputLocked && Lobby.IsMergeLocked, "복구 연출 중에는 다른 입력이 막힌다");
            Check("TC-08", Lobby.MapRect.Find("QuestFx") != null, "먼지 그림이 나온다");
            Snap("복구연출_먼지");
            yield return Wait(0.75f);
            Snap("복구연출_완성");
            yield return Wait(0.9f);
            Snap("복구연출_감사");
            yield return WaitUntil(() => !quest.Story.IsPlaying, 8f);
            Check("TC-08", _ok, "복구 연출이 끝난다");
            yield return Wait(0.3f); // 버튼 색이 돌아오는 시간
            Check("TC-08", Lobby.MergeButton.interactable, "연출 뒤 [머지] 가 다시 눌린다");
            ctl.Gold.Changed -= onGold;
            Check("TC-08", HomeProgress.StepsDone(vid, "roof") == 1 && goldSpent == firstCost, $"1단계 치우기: 골드 {goldBefore} → {ctl.Gold.Amount} (쓴 골드 {goldSpent}, 비용 {firstCost})");
            Check("TC-08", ButtonNamed("Quest_roof") != null, "다 고치기 전엔 말풍선이 남는다 (2/3)");
            Snap("섬홈_지붕복구");
            frg.Refresh();
            Check("TC-18", frg.Phase == FirstRepairPhase.None && !frg.IsVisible, "첫 복구 뒤 안내 끝");
            Lobby.PanBy(new Vector2(-500f, -300f));
            yield return Wait(0.2f);
            Snap("섬홈_끌기");
            Check("TC-09", Lobby.MergeButton != null && Lobby.MergeButton.isActiveAndEnabled, "[머지] 가 그대로 보인다");
            Click(Lobby.MergeButton.gameObject);
            yield return WaitUntil(() => !Lobby.IsShown, 3f);
            Require("TC-09", _ok, "[머지] → 이어서 보드");
            Check("TC-09", ctl.Orders.Progress.CompletedCount >= 3, "주문 진행이 그대로");

            // TC-10 마을 1 완료 = 섬 홈 해금 건물(선장집) 수리 (12-04: 주문은 끝나지 않는다)
            // 골드를 모아 열린 과제 중 가장 싼 것부터 고친다.
            var home1 = Lobby.Layout.GetHome(vid);
            var completeView = Find<VillageCompleteScreenView>();
            float end10 = Time.realtimeSinceStartup + 1500f;
            int repairs = 0;
            bool randomShot = false;
            int randomDelivered = 0;
            while (!completeView.IsShown && Time.realtimeSinceStartup < end10)
            {
                var next = LobbyQuestLayer.OpenTasks(home1, HomeProgress.Done(vid), Lobby.Layout.maxQuestBubbles).OrderBy(t => t.cost).FirstOrDefault();
                if (next == null) break;
                // 12-14: 마을 1 이 하루 분량이라 끝까지 벌면 너무 오래 걸린다 → 3단계 고치고 랜덤 주문까지 본 뒤에는 모자란 골드를 채워 준다 (QA 전용)
                int need = LobbyQuestLayer.StepCost(vid, next) - ctl.Gold.Amount;
                if (repairs >= 3 && randomDelivered > 0 && need > 0) ctl.Gold.Add(need);
                while (ctl.Gold.Amount < LobbyQuestLayer.StepCost(vid, next) && Time.realtimeSinceStartup < end10)
                {
                    // TC-17 랜덤 주문 (12-06): 이야기 주문 4개 뒤 주민 랜덤 주문. 납품 뒤 주문 대사는 없어야 한다 (대사가 나오면 찍어 둔다)
                    for (int i = 0; !randomShot && i < 10 && ctl.Orders != null && ctl.Dialogue != null && ctl.Dialogue.IsShowing; i++)
                    {
                        var line = ctl.Dialogue.CurrentLine;
                        if (line.Kind == DialogueLineKind.Request && ctl.Orders.Progress.RandomOpenOrders.Any(o => o.OrderNo == line.OrderNo))
                        {
                            randomShot = true;
                            yield return DialogueShot("랜덤주문_대사");
                            yield return Wait(0.5f);
                            Snap("랜덤주문_보드");
                            break;
                        }
                        ctl.Dialogue.Tap();
                        yield return null;
                        for (int k = 0; k < 30 && ctl.Dialogue.IsShowing && !ctl.Dialogue.IsLineComplete; k++) { ctl.Dialogue.Tap(); yield return null; }
                    }
                    yield return Pass();
                    yield return BoardStep(false);
                    if (ctl.Orders != null) randomDelivered = Math.Max(randomDelivered, ctl.Orders.Progress.RandomDelivered);
                }
                if (!Lobby.IsShown)
                {
                    var hb = ButtonNamed("HomeButton");
                    if (hb != null) Click(hb.gameObject);
                    yield return WaitUntil(() => Lobby.IsShown, 3f);
                    yield return Wait(0.5f);
                }
                if (!quest.TryRestore(vid, next)) { Check("TC-10", false, $"섬 홈 {next.taskId} 수리 (골드 {ctl.Gold.Amount}/{LobbyQuestLayer.StepCost(vid, next)})"); break; }
                repairs++;
                if (next.unlockNext && HomeProgress.IsDone(vid, next.taskId)) { yield return Wait(0.5f); Snap("해금건물_수리"); break; }
                yield return Wait(0.3f);
                Click(Lobby.MergeButton.gameObject);
                yield return WaitUntil(() => !Lobby.IsShown, 3f);
                yield return Wait(0.5f);
            }
            Check("TC-17", randomDelivered > 0 && !randomShot, $"이야기 주문 뒤 랜덤 주문 납품 {randomDelivered}번, 납품 뒤 주문 대사 없음 {!randomShot} (12-06)");
            Check("TC-10", LobbyQuestLayer.IsDone(vid, "capt"), $"섬 홈 복구 {repairs}단계를 고쳐 해금 건물(선장집)까지 (주문 {(ctl.Orders != null ? ctl.Orders.Progress.DeliveredCount : -1)}번 납품)");
            yield return Wait(1f);
            Snap("복구완료연출");
            var complete = Find<VillageCompleteScreenView>();
            yield return WaitUntil(() => complete.IsShown, 20f);
            Require("TC-10", _ok, "마을 완료 화면");
            yield return Wait(1f);
            Snap("마을완료");
            complete.Confirm();
            yield return WaitUntil(() => Lobby.IsShown, 5f);
            Require("TC-11", _ok, "완료 → 섬 홈");
            yield return WaitUntil(() => !Lobby.IsCameraMoving, 10f);
            yield return Wait(0.5f);
            Check("TC-11", Lobby.CurrentVillageId == "V02", "다음 마을 = V02");
            Snap("섬홈_마을2");
            // TC-14 마을 2 복구 과제 (산사태로 무너진 과수원)
            var quest2 = Lobby.GetComponent<LobbyQuestLayer>();
            var home2 = Lobby.Layout.GetHome("V02");
            Check("TC-14", ButtonNamed("Quest_apple") != null && home2.tasks.Where(t => t.special).All(t => ButtonNamed("Quest_" + t.taskId) == null), "처음엔 사과 할멈 집만 열린다 (스페셜은 선행 과제 뒤, 12-04)");
            var apple = home2.tasks.First(t => t.taskId == "apple");
            int gold2 = Ctl.Gold.Amount;
            var bubble2 = ButtonNamed("Quest_apple");
            // 과일 바구니(사과 할멈 집)를 다 고치게 골드를 채워 준다 (값이 커서 한 번에 못 모은다, QA 전용)
            int appleLeft = apple.cost - gold2;
            if (appleLeft > 0) { Ctl.Gold.Add(appleLeft); gold2 = Ctl.Gold.Amount; }
            int apple1 = LobbyQuestLayer.StepCost("V02", apple);
            if (Check("TC-14", bubble2 != null && gold2 >= apple.cost, $"사과 할멈 집을 고칠 수 있다 (골드 {gold2})"))
            {
                Click(bubble2.gameObject);
                yield return Wait(0.4f);
                Snap("마을2_사연창");
                Click(quest2.Story.FixButton.gameObject);
                yield return WaitUntil(() => quest2.Story.IsPlaying, 2f);
                yield return Wait(3f);
                Snap("마을2_복구연출");
                yield return WaitUntil(() => !quest2.Story.IsPlaying, 8f);
                yield return Wait(0.3f);
                Check("TC-14", HomeProgress.StepsDone("V02", "apple") == 1 && Ctl.Gold.Amount == gold2 - apple1, $"1단계: 골드 {gold2} → {Ctl.Gold.Amount}");
                Snap("마을2_치운뒤");
                Check("TC-14", quest2.TryRestore("V02", apple) && !LobbyQuestLayer.IsDone("V02", "apple"), "2단계 고치기");
                yield return Wait(0.5f);
                Snap("마을2_고친뒤");
                Check("TC-14", quest2.TryRestore("V02", apple) && LobbyQuestLayer.IsDone("V02", "apple") && Ctl.Gold.Amount == gold2 - apple.cost, $"3단계 꾸미기 → 다 고침 (골드 {Ctl.Gold.Amount})");
                yield return Wait(0.5f);
                Snap("마을2_복구후");
            }
            Click(Lobby.MergeButton.gameObject);
            yield return WaitUntil(() => !Lobby.IsShown && Ctl.Board.VillageId == "V02", 5f);
            Require("TC-11", _ok, "[머지] → 마을 2 보드");
            yield return Pass();
            yield return Wait(0.8f);
            Snap("마을2_보드");
            // 12-06: 보드는 게임 전체 1개 — 마을 1 보드가 그대로 이어지고, 사과 할멈 집을 고쳐 과일 바구니가 생겼다
            var gens2 = Ctl.Board.Model.Pieces().Where(p => p.Value.IsGenerator && !p.Value.IsFragment).GroupBy(p => p.Value.GenId).Select(g => g.First()).ToDictionary(p => p.Value.GenId, p => p.Key);
            Check("TC-11", gens2.ContainsKey("wheat_basket") && gens2.ContainsKey("tool_box"), "마을 1 생산기가 그대로 있다 (보드 이어짐)");
            Check("TC-11", gens2.TryGetValue("fruit_basket", out var fb), $"과일 바구니가 생겼다 {fb} (자리 (6,2), 안개·아이템이 있으면 가까운 빈칸)");
            Check("TC-11", !gens2.ContainsKey("yarn"), "실타래는 재봉소를 고치기 전엔 없다");
            Log("플레이 끝");
        }

        private static IEnumerator DialogueShot(string name)
        {
            var d = Ctl.Dialogue;
            if (d == null || !d.IsShowing) yield break;
            yield return WaitUntil(() => d.IsLineComplete, 10f);
            Snap(name);
            yield return Pass();
        }

        /// <summary>떠 있는 주민 대사·눌러서 넘기는 안내를 넘긴다.</summary>
        private static IEnumerator Pass()
        {
            var d = Ctl.Dialogue;
            for (int i = 0; i < 30 && d != null && d.IsShowing; i++) { d.Tap(); yield return null; }
            var g = Find<TutorialGuideView>();
            for (int i = 0; i < 4 && g != null && g.IsTapCatcherActive; i++) { g.Tap(); yield return null; }
        }

        private static IEnumerator PlayOrders(int target, float sec)
        {
            var ctl = Ctl;
            float end = Time.realtimeSinceStartup + sec;
            while (ctl.Orders != null && ctl.Orders.Progress.CompletedCount < target && Time.realtimeSinceStartup < end)
            {
                yield return Pass();
                yield return BoardStep(false);
                if (Find<VillageCompleteScreenView>().IsShown || ctl.IsAwaitingLeave) break;
            }
            int now = ctl.Orders != null ? ctl.Orders.Progress.CompletedCount : target;
            Require("TC-05", now >= target || ctl.IsAwaitingLeave || Find<VillageCompleteScreenView>().IsShown, $"주문 {target}개까지 진행 (지금 {now})");
        }

        private static class Gens
        {
            public static GeneratorService Svc => Ctl.Board.GetComponent<BoardGeneratorController>().Service;
            public static bool CanProduceIgnoringEnergy(string gen) => Svc.IsUnlocked(gen) && Svc.GetRemaining(gen) > 0;
        }

        /// <summary>납품 → 머지 → 생산 순서로 한 번 조작한다.</summary>
        private static IEnumerator BoardStep(bool tutorial)
        {
            yield return Wait(tutorial ? 0.35f : 0.06f);
            var ctl = Ctl;
            if (ctl.Orders == null || ctl.IsAwaitingLeave) yield break;
            var model = ctl.Board.Model;
            // 12-04: 주문은 다시 열린다 → 아직 납품 안 한 주문을 먼저 노린다 (다시 열린 쉬운 주문만 돌지 않게)
            var progress = ctl.Orders.Progress;
            var preferred = progress.PreferredOpenOrder;
            var open = preferred != null ? new List<OrderRow> { preferred } : ctl.Orders.OpenOrders;
            bool hasNew = preferred != null && !progress.CompletedOrderNos.Contains(preferred.OrderNo);

            // 납품: 화면의 ✓ 버튼
            foreach (var card in ctl.OrderPanel.Cards)
            {
                if (!card.Root.activeSelf || !card.DeliverButton.gameObject.activeInHierarchy || !card.DeliverButton.interactable) continue;
                if (Find<TutorialGuideView>().IsOrderPanelBlocked) continue;
                // 새 주문 재료를 아낀다 (12-14: 손님이 10명이면 같은 체인을 쓰는 다른 손님이 재료를 다 가져간다)
                if (hasNew && card.OrderNo != preferred.OrderNo &&
                    progress.GetOrder(card.OrderNo)?.Req.Any(r => preferred.Req.Any(q => q.Item.ChainId == r.Item.ChainId)) != false) continue;
                if (!SnapOnce.Contains("납품가능")) { SnapOnce.Add("납품가능"); yield return Wait(0.5f); Snap("납품가능"); }
                Click(card.DeliverButton.gameObject);
                yield return Wait(0.5f);
                yield break;
            }

            // 12-10: 생산기 조각 2개는 겹쳐서 조립한다
            var part = model.Pieces().Where(p => p.Value.IsFragment).GroupBy(p => p.Value.GenId).FirstOrDefault(g => g.Count() >= 2);
            if (part != null)
            {
                var pair = part.Take(2).ToList();
                ctl.Board.DropPiece(pair[0].Value, ctl.Board.Layout.CellCenter(pair[1].Key));
                yield return Wait(0.6f);
                yield break;
            }

            // 필요한 것: 체인별 (단계, 개수)
            var needs = open.SelectMany(o => ctl.Orders.GetRequirements(o)).ToList();
            var items = model.Pieces().Where(p => p.Value.IsItem).ToList();
            foreach (var g in items.GroupBy(p => p.Value.Item).OrderByDescending(g => g.Key.Tier))
            {
                int keep = needs.Where(n => n.Item.Equals(g.Key)).Sum(n => n.Count);
                bool higher = needs.Any(n => n.Item.ChainId == g.Key.ChainId && n.Item.Tier > g.Key.Tier);
                if (!higher || g.Count() - keep < 2) continue;
                var two = g.Take(2).ToList();
                ctl.Board.DropPiece(two[0].Value, ctl.Board.Layout.CellCenter(two[1].Key));
                yield break;
            }

            // 생산: 모자란 체인의 생산기
            var db = ctl.Board.Database;
            // 튜토리얼 "바구니를 눌러요" 전에 밀을 먼저 합쳐 버린 경우: 안내대로 바구니를 누르면 이어져야 한다
            if (tutorial && Find<TutorialGuideView>().Flow.Step == TutorialStep.TapGenerator)
            {
                ctl.Board.TapPiece(model.Pieces().First(p => p.Value.IsGenerator && !p.Value.IsFragment).Value);
                yield break;
            }
            foreach (var p in model.Pieces().Where(p => p.Value.IsGenerator && !p.Value.IsFragment).ToList())
            {
                var row = db.GetGenerator(p.Value.GenId);
                if (row == null || !needs.Any(n => n.Item.ChainId == row.ChainId && ctl.Orders.CountOnBoard(n.Item) < n.Count)) continue;
                if (!Gens.CanProduceIgnoringEnergy(p.Value.GenId) || ctl.Energy.Current <= 0) continue;
                ctl.Board.TapPiece(p.Value);
                yield break;
            }
            yield return Wait(0.5f); // 쿨타임·에너지 회복 기다리기
        }

        private static readonly HashSet<string> SnapOnce = new HashSet<string>();
    }
}
