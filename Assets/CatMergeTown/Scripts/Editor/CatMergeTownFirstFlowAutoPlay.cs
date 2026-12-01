using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CatMergeTown.Dialogue;
using CatMergeTown.Loading;
using CatMergeTown.Lobby;
using CatMergeTown.Opening;
using CatMergeTown.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// T-099 점검표 §3-7 N-1~N-11 자동 에디터 플레이.
    /// 실제 Loading → 메인 씬을 플레이 모드로 돌리고(실제 시간·실제 컴포넌트), 터치는 UI 클릭 이벤트(ExecuteEvents)로 넣는다.
    /// 플레이 5번: ① 새 저장 끝까지(N-1~N-8) ② 새 저장 SKIP(N-9) ③ 새 저장 [머지] 안내에서 종료 ④ 재실행(N-10) ⑤ 두 번째 실행(N-11).
    /// 끝나면 RunRecords/first_flow_editor_play_latest.md 를 쓰고 점검표 §3-7 "에디터" 칸을 `자동 O`/`자동 X` 로 바꾼다.
    /// 메뉴 실행 또는 배치: Unity.exe -batchmode -projectPath . -executeMethod CatMergeTown.Editor.CatMergeTownFirstFlowAutoPlay.RunBatch -logFile ...
    /// (배치에서는 -nographics 없이, -quit 없이. 끝나면 실패 0 → 종료 코드 0, 아니면 1)
    /// 플레이 모드 진입 때 도메인이 다시 읽히므로 진행 상태는 SessionState 에 둔다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownFirstFlowAutoPlay
    {
        public const string MenuPath = "CatMergeTown/QA/First Flow - Auto Play N-1~N-11 (T-099)";
        public const string ChecklistRelPath = "CatMergeTown/QA/T-077_0.2V_통합_점검표.md";
        public const string RecordRelPath = "CatMergeTown/QA/RunRecords/first_flow_editor_play_latest.md";
        public const string BlockBegin = "<!-- QA-AUTO:T099-FIRSTFLOW -->";
        public const string BlockEnd = "<!-- /QA-AUTO:T099-FIRSTFLOW -->";
        public static readonly string[] ItemIds = { "N-1", "N-2", "N-3", "N-4", "N-5", "N-6", "N-7", "N-8", "N-9", "N-10", "N-11" };

        private const string LogTag = "[T-099 AutoPlay]";
        private const string KActive = "cmt.t099.active";
        private const string KPhase = "cmt.t099.phase";
        private const string KPhaseDone = "cmt.t099.phaseDone";
        private const string KBatch = "cmt.t099.batch";
        private const string KResults = "cmt.t099.results";
        private const string KLog = "cmt.t099.log";
        private const string KErrors = "cmt.t099.errors";
        private const string KPrevScene = "cmt.t099.prevScene";
        private const string KStarted = "cmt.t099.started";

        private enum Phase { None = 0, NewSaveFull = 1, NewSaveSkip = 2, QuitDuringGuide = 3, RelaunchAfterQuit = 4, SecondLaunch = 5 }

        private const int LastPhase = (int)Phase.SecondLaunch;

        private static readonly Stack<IEnumerator> Routine = new Stack<IEnumerator>();

        static CatMergeTownFirstFlowAutoPlay()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += OnEditorUpdate;
            Application.logMessageReceived += OnLog;
        }

        private static bool Active => SessionState.GetBool(KActive, false);
        private static Phase CurrentPhase => (Phase)SessionState.GetInt(KPhase, 0);

        // ───────── 시작 ─────────

        [MenuItem(MenuPath)]
        private static void RunFromMenu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning($"{LogTag} 플레이 중에는 실행할 수 없다. 플레이를 멈춘 뒤 다시 실행한다.");
                return;
            }
            if (!EditorUtility.DisplayDialog("CatMergeTown — 첫 실행 흐름 자동 에디터 플레이 (T-099)",
                    "저장 파일과 이 프로젝트의 PlayerPrefs 를 지우고 Loading 씬부터 5번 플레이하며 N-1~N-11 을 확인합니다 (약 2분).\n" +
                    "끝나면 점검표 §3-7 '에디터' 칸과 RunRecords 기록을 씁니다.", "시작", "취소"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Begin(false);
        }

        /// <summary>배치 실행 진입점 (-executeMethod). -quit 없이 부른다. 끝나면 스스로 종료한다.</summary>
        public static void RunBatch() => Begin(true);

        private static void Begin(bool batch)
        {
            SessionState.SetBool(KActive, true);
            SessionState.SetBool(KBatch, batch);
            SessionState.SetString(KResults, "");
            SessionState.SetString(KLog, "");
            SessionState.SetInt(KErrors, 0);
            SessionState.SetString(KStarted, DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm"));
            SessionState.SetString(KPrevScene, SceneManager.GetActiveScene().path ?? "");
            StartPhase(Phase.NewSaveFull);
        }

        private static void StartPhase(Phase phase)
        {
            SessionState.SetInt(KPhase, (int)phase);
            SessionState.SetBool(KPhaseDone, false);
            Log($"── 플레이 {(int)phase}/{LastPhase}: {PhaseTitle(phase)}");
            if (phase == Phase.NewSaveFull || phase == Phase.NewSaveSkip || phase == Phase.QuitDuringGuide)
                CatMergeTownFirstFlowQaMenu.ResetToNewSave();
            EditorSceneManager.OpenScene(CatMergeTownSceneAssembler.LoadingScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        private static string PhaseTitle(Phase p)
        {
            switch (p)
            {
                case Phase.NewSaveFull: return "새 저장 · 인트로 끝까지 (N-1~N-8)";
                case Phase.NewSaveSkip: return "새 저장 · 인트로 SKIP (N-9)";
                case Phase.QuitDuringGuide: return "새 저장 · [머지] 안내에서 종료 (N-10 앞부분)";
                case Phase.RelaunchAfterQuit: return "도중 종료 뒤 재실행 (N-10)";
                case Phase.SecondLaunch: return "튜토리얼 뒤 두 번째 실행 (N-11)";
                default: return "-";
            }
        }

        // ───────── 플레이 모드 전환 ─────────

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (!Active) return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                Routine.Clear();
                Routine.Push(RunPhase(CurrentPhase));
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                Routine.Clear();
                var phase = CurrentPhase;
                if (!SessionState.GetBool(KPhaseDone, false))
                {
                    Log($"플레이 {(int)phase} 이 끝나기 전에 플레이가 멈췄다 → 자동 플레이 중단");
                    EditorApplication.delayCall += Finish;
                    return;
                }
                if ((int)phase >= LastPhase) EditorApplication.delayCall += Finish;
                else EditorApplication.delayCall += () => StartPhase(phase + 1);
            }
        }

        private static void OnEditorUpdate()
        {
            if (!Active || !EditorApplication.isPlaying || Routine.Count == 0) return;
            while (Routine.Count > 0)
            {
                var top = Routine.Peek();
                bool moved;
                try
                {
                    moved = top.MoveNext();
                }
                catch (Exception e)
                {
                    Log($"중단: {(e is AbortPhase ? e.Message : e.GetType().Name + " " + e.Message)}");
                    Routine.Clear();
                    EndPhase();
                    return;
                }
                if (!moved)
                {
                    Routine.Pop();
                    continue;
                }
                if (top.Current is IEnumerator nested)
                {
                    Routine.Push(nested);
                    continue;
                }
                return; // 다음 업데이트까지 기다린다
            }
            EndPhase();
        }

        private static void EndPhase()
        {
            SessionState.SetBool(KPhaseDone, true);
            EditorApplication.ExitPlaymode(); // OnApplicationQuit → 저장 (앱 종료와 같다)
        }

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (!Active || !EditorApplication.isPlaying) return;
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (condition != null && condition.StartsWith(LogTag, StringComparison.Ordinal)) return;
            SessionState.SetInt(KErrors, SessionState.GetInt(KErrors, 0) + 1);
            Log($"콘솔 {type}: {FirstLine(condition)}");
        }

        // ───────── 결과 ─────────

        private sealed class AbortPhase : Exception
        {
            public AbortPhase(string msg) : base(msg) { }
        }

        /// <summary>확인 1개. 같은 항목에 하나라도 실패가 있으면 그 항목은 X.</summary>
        private static bool Check(string id, bool ok, string what)
        {
            var results = LoadResults();
            results.TryGetValue(id, out var prev);
            bool merged = (prev.count == 0 || prev.ok) && ok;
            string note = prev.note;
            if (!ok) note = string.IsNullOrEmpty(note) ? what : note + " / " + what;
            results[id] = (merged, note, prev.count + 1);
            SaveResults(results);
            Log($"{(ok ? "O" : "X")} {id} {what}");
            if (!ok) Debug.LogWarning($"{LogTag} X {id} {what}");
            return ok;
        }

        /// <summary>이후 진행이 불가능한 확인 — 실패하면 이 플레이를 멈춘다.</summary>
        private static void Require(string id, bool ok, string what)
        {
            if (!Check(id, ok, what)) throw new AbortPhase($"{id} {what}");
        }

        private static Dictionary<string, (bool ok, string note, int count)> LoadResults()
        {
            var d = new Dictionary<string, (bool, string, int)>();
            foreach (var line in SessionState.GetString(KResults, "").Split('\n'))
            {
                var p = line.Split('\t');
                if (p.Length < 4) continue;
                d[p[0]] = (p[1] == "1", p[2], int.TryParse(p[3], out var c) ? c : 0);
            }
            return d;
        }

        private static void SaveResults(Dictionary<string, (bool ok, string note, int count)> d)
        {
            var sb = new StringBuilder();
            foreach (var kv in d)
                sb.Append(kv.Key).Append('\t').Append(kv.Value.ok ? "1" : "0").Append('\t')
                  .Append((kv.Value.note ?? "").Replace('\t', ' ').Replace('\n', ' ')).Append('\t').Append(kv.Value.count).Append('\n');
            SessionState.SetString(KResults, sb.ToString());
        }

        private static void Log(string line)
        {
            Debug.Log($"{LogTag} {line}");
            SessionState.SetString(KLog, SessionState.GetString(KLog, "") + line.Replace('\n', ' ') + "\n");
        }

        private static string FirstLine(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int i = s.IndexOf('\n');
            return i < 0 ? s : s.Substring(0, i);
        }

        // ───────── 플레이별 흐름 ─────────

        private static IEnumerator RunPhase(Phase phase)
        {
            int errorsBefore = SessionState.GetInt(KErrors, 0);
            switch (phase)
            {
                case Phase.NewSaveFull:
                {
                    yield return LoadingTouch("N-1", true);
                    yield return IntroAutoPlays("N-2");
                    yield return IntroToIslandHome("N-3");
                    yield return IslandHomeStart("N-4", true);
                    yield return IslandDialogue("N-5");
                    yield return MergeGuide("N-6");
                    yield return PressMergeAndBoardTutorial("N-7", "N-8");
                    ConsoleClean("N-8", errorsBefore);
                    break;
                }
                case Phase.NewSaveSkip:
                {
                    yield return LoadingTouch("N-9", true);
                    yield return SkipIntro("N-9");
                    yield return IslandHomeStart("N-9", true);
                    yield return IslandDialogue("N-9");
                    yield return MergeGuide("N-9");
                    yield return PressMergeAndBoardTutorial("N-9", "N-9");
                    ConsoleClean("N-9", errorsBefore);
                    break;
                }
                case Phase.QuitDuringGuide:
                {
                    yield return LoadingTouch("N-10", true);
                    yield return SkipIntro("N-10");
                    yield return IslandHomeStart("N-10", true);
                    yield return IslandDialogue("N-10");
                    yield return MergeGuide("N-10");
                    Log("[머지] 안내 단계에서 앱 종료 (플레이 멈춤)");
                    break;
                }
                case Phase.RelaunchAfterQuit:
                {
                    yield return LoadingTouch("N-10", false);
                    yield return NoIntroIslandHome("N-10");
                    yield return IslandHomeStart("N-10", false);
                    yield return IslandDialogue("N-10");
                    yield return MergeGuide("N-10");
                    yield return PressMergeAndBoardTutorial("N-10", "N-10");
                    ConsoleClean("N-10", errorsBefore);
                    break;
                }
                case Phase.SecondLaunch:
                {
                    yield return LoadingTouch("N-11", false);
                    yield return NoIntroIslandHome("N-11");
                    yield return SecondLaunchMerge("N-11");
                    ConsoleClean("N-11", errorsBefore);
                    break;
                }
            }
        }

        private static void ConsoleClean(string id, int errorsBefore)
        {
            int n = SessionState.GetInt(KErrors, 0) - errorsBefore;
            Check(id, n == 0, $"플레이 중 콘솔 오류·예외 {n}개");
        }

        // ───────── 단계 ─────────

        private static bool _waitOk;

        private static IEnumerator WaitUntil(Func<bool> cond, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (true)
            {
                bool ok;
                try { ok = cond(); }
                catch (Exception) { ok = false; }
                if (ok) { _waitOk = true; yield break; }
                if (Time.realtimeSinceStartup > end) { _waitOk = false; yield break; }
                yield return null;
            }
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        private static IEnumerator NextFrames(int frames)
        {
            int target = Time.frameCount + frames;
            while (Time.frameCount < target) yield return null;
        }

        private static IEnumerator LoadingTouch(string id, bool newSave)
        {
            LoadingFlowController ctrl = null;
            yield return WaitUntil(() => (ctrl = UnityEngine.Object.FindObjectOfType<LoadingFlowController>()) != null, 10f);
            Require(id, _waitOk, "로딩 씬이 뜬다 (LoadingFlowController)");
            Check(id, SceneManager.sceneCount == 1, "터치 전에는 메인 씬(머지 보드)을 불러오지 않는다");
            yield return WaitUntil(() => ctrl.Flow.State == LoadingFlowState.WaitingForTouch, 30f);
            Require(id, _waitOk, $"검증이 끝나고 터치 대기 (상태 {ctrl.Flow.State})");
            yield return NextFrames(2);
            var prompt = ctrl.View != null ? ctrl.View.TouchPrompt : null;
            Check(id, prompt != null && prompt.gameObject.activeInHierarchy && prompt.text == ctrl.TouchPromptText,
                $"로딩 화면 위에 \"{ctrl.TouchPromptText}\" 문구");
            Check(id, SceneManager.sceneCount == 1, "터치 대기 중에도 메인 씬을 불러오지 않는다");

            int requests = 0;
            ctrl.SceneLoadRequested += _ => requests++;
            int mainIndex = ctrl.NextSceneBuildIndex;
            var tapGo = ctrl.View != null && ctrl.View.TapArea != null ? ctrl.View.TapArea.gameObject : null;
            if (tapGo != null)
            {
                Click(tapGo);
                Click(tapGo); // 빠르게 두 번
            }
            else
            {
                ctrl.OnScreenTouched();
                ctrl.OnScreenTouched();
            }
            Check(id, requests == 1, $"터치 두 번 → 메인 씬 전환 요청 {requests}번 (1번이어야 한다)");

            yield return WaitUntil(() => SceneManager.GetActiveScene().buildIndex == mainIndex
                                         && UnityEngine.Object.FindObjectOfType<LobbyScreenView>(true) != null, 20f);
            Require(id, _waitOk, "터치 → 메인 씬");
            yield return NextFrames(3);
            var title = UnityEngine.Object.FindObjectOfType<TitleScreenView>(true);
            Check(id, title == null || !title.IsShown, "메인 씬 타이틀(터치하여 시작)이 다시 뜨지 않는다");
            Log($"화면 {Screen.width}×{Screen.height}, 세이프에어리어 {Screen.safeArea}, 새 저장={newSave}");
        }

        private static IEnumerator IntroAutoPlays(string id)
        {
            var opening = UnityEngine.Object.FindObjectOfType<OpeningView>(true);
            Require(id, opening != null, "메인 씬에 인트로(OpeningView)가 있다");
            yield return WaitUntil(() => opening.IsPlaying, 3f);
            Require(id, _waitOk, "추가 터치 없이 인트로가 바로 재생된다");
            yield return NextFrames(2);
            Check(id, opening.IsSkipButtonVisible, "SKIP 이 0초부터 보인다");
            var skip = opening.SkipButtonRect;
            if (skip != null)
            {
                var r = ScreenRect(skip);
                Check(id, r.center.x > Screen.width * 0.5f && r.center.y > Screen.height * 0.5f, $"SKIP 위치 오른쪽 위 (화면 {r})");
                Check(id, Inside(Screen.safeArea, r), $"SKIP 이 세이프에어리어 안 ({r} ⊂ {Screen.safeArea})");
            }
            else Check(id, false, "SKIP 버튼 RectTransform 이 없다");
        }

        private static IEnumerator IntroToIslandHome(string id)
        {
            var opening = UnityEngine.Object.FindObjectOfType<OpeningView>(true);
            var lobby = UnityEngine.Object.FindObjectOfType<LobbyScreenView>(true);
            Require(id, lobby != null, "섬 홈(LobbyScreenView)");
            float start = Time.realtimeSinceStartup;
            bool sawCovered = false, leaked = false, tapLeaked = false;
            while (opening.IsPlaying && Time.realtimeSinceStartup - start < 90f)
            {
                var island = lobby.GetComponent<IslandHomeTutorialView>();
                if (lobby.IsShown && island != null && island.IsOverlayVisible)
                {
                    sawCovered = true;
                    if (!island.IsCovered || island.IsTextComplete) leaked = true;
                    if (island.Tap() != DialogueTapResult.None) tapLeaked = true;
                }
                yield return null;
            }
            Require(id, !opening.IsPlaying, $"인트로가 스스로 끝난다 ({Time.realtimeSinceStartup - start:0.0}초)");
            Log($"인트로 재생 시간 약 {Time.realtimeSinceStartup - start:0.0}초 (실시간)");
            Check(id, sawCovered, "컷 5 가 드러나는 동안 섬 홈이 아래에 열린다");
            Check(id, !leaked, "인트로가 덮는 동안 섬 홈 대사가 미리 출력되지 않는다");
            Check(id, !tapLeaked, "인트로가 덮는 동안 섬 홈 대사 터치가 먹히지 않는다");

            var isl = lobby.GetComponent<IslandHomeTutorialView>();
            Require(id, isl != null && lobby.IsShown, "인트로 뒤 섬 홈");
            Check(id, isl.Step == IslandHomeStep.Dialogue, $"섬 홈 대사 단계 (지금 {isl.Step})");
            string first = isl.Script.islandLines.Count > 0 ? isl.Script.islandLines[0].text : "";
            Check(id, isl.ShownText == first, "첫 줄부터");
            Check(id, !isl.IsTextComplete, "인트로가 닫힌 직후 첫 줄이 아직 다 보이지 않았다 (처음부터 한 글자씩)");
            yield return NextFrames(5);
            Check(id, !isl.IsTextComplete || first.Length <= 2, "몇 프레임 뒤에도 한 글자씩 출력 중");
            yield return WaitUntil(() => !opening.IsShown, 3f);
            Check(id, _waitOk, "인트로 화면이 완전히 닫힌다");
        }

        private static IEnumerator SkipIntro(string id)
        {
            var opening = UnityEngine.Object.FindObjectOfType<OpeningView>(true);
            Require(id, opening != null, "인트로(OpeningView)");
            yield return WaitUntil(() => opening.IsPlaying, 3f);
            Require(id, _waitOk, "새 저장 → 인트로 재생");
            yield return WaitSeconds(1f);
            Check(id, opening.IsSkipButtonVisible, "SKIP 이 보인다");
            if (opening.SkipButton != null) Click(opening.SkipButton.gameObject);
            else opening.Skip();
            yield return WaitUntil(() => !opening.IsPlaying, 3f);
            Require(id, _waitOk, "SKIP → 인트로 끝");
            var lobby = UnityEngine.Object.FindObjectOfType<LobbyScreenView>(true);
            yield return WaitUntil(() => lobby != null && lobby.IsShown, 3f);
            Require(id, _waitOk, "SKIP → 섬 홈");
            var isl = lobby.GetComponent<IslandHomeTutorialView>();
            Check(id, isl != null && !isl.IsCovered, "SKIP 뒤 섬 홈 대사가 덮여 있지 않다");
        }

        private static IEnumerator NoIntroIslandHome(string id)
        {
            var lobby = UnityEngine.Object.FindObjectOfType<LobbyScreenView>(true);
            yield return WaitUntil(() => lobby != null && lobby.IsShown, 10f);
            Require(id, _waitOk, "인트로 없이 섬 홈이 열린다");
            var opening = UnityEngine.Object.FindObjectOfType<OpeningView>(true);
            Check(id, opening == null || (!opening.IsPlaying && !opening.IsShown), "인트로가 다시 나오지 않는다");
        }

        private static IEnumerator IslandHomeStart(string id, bool newSave)
        {
            var lobby = UnityEngine.Object.FindObjectOfType<LobbyScreenView>(true);
            var isl = lobby != null ? lobby.GetComponent<IslandHomeTutorialView>() : null;
            Require(id, isl != null, "섬 홈 튜토리얼(IslandHomeTutorialView)이 붙어 있다");
            yield return WaitUntil(() => isl.IsOverlayVisible && !isl.IsCovered, 5f);
            Require(id, _waitOk, "섬 홈 대사 상자");
            string village = lobby.CurrentVillageId;
            var progress = lobby.Boot != null ? lobby.Boot.Progress : null;
            Check(id, progress == null || progress.CompletedVillageIds.Count == 0, $"완료한 마을 없음 → 첫 마을 ({village})");
            Check(id, lobby.Layout != null && lobby.Layout.GetHome(village) != null, $"{village} 에 복구 퀘스트(집터)가 있다");
            var pin = lobby.GetPinPosition(village);
            Check(id, Vector2.Distance(pin, lobby.CameraPosition) < 1e-3f, $"카메라가 첫 마을 집터를 비춘다 (카메라 {lobby.CameraPosition}, 집터 {pin})");
            Check(id, isl.IsPinpointVisible && Vector2.Distance(pin, isl.PinpointMapPosition) < 1e-3f, "집터 자리에 핀포인트");
            var quest = lobby.GetComponent<LobbyQuestLayer>();
            Check(id, quest != null, "복구 퀘스트 말풍선 층(LobbyQuestLayer)");
            if (quest != null) Check(id, !quest.AnyQuestInteractable, "대사 중 퀘스트 말풍선은 눌리지 않는다");
            Check(id, lobby.MergeButton != null, "오른쪽 아래 [머지] 버튼이 있다");
            Check(id, lobby.IsMergeLocked, "대사 중에는 [머지] 가 잠겨 있다");
            Check(id, isl.Step == IslandHomeStep.Dialogue, $"대사 단계 (지금 {isl.Step})");
            if (isl.Script.islandLines.Count > 0)
                Check(id, isl.ShownText == isl.Script.islandLines[0].text, newSave ? "첫 줄부터" : "다시 실행해도 첫 줄부터");
        }

        private static IEnumerator IslandDialogue(string id)
        {
            var lobby = UnityEngine.Object.FindObjectOfType<LobbyScreenView>(true);
            var isl = lobby.GetComponent<IslandHomeTutorialView>();
            var blocker = isl.OverlayRect != null ? isl.OverlayRect.Find("Blocker") : null;
            Require(id, blocker != null, "대사 덮개(Blocker) — 터치 받는 곳");
            int lines = isl.Script.islandLines.Count;
            int guard = 0;
            bool firstLine = true;
            while (isl.Step == IslandHomeStep.Dialogue && guard++ < lines + 3)
            {
                string text = isl.ShownText;
                if (firstLine && !isl.IsTextComplete)
                {
                    Click(blocker.gameObject); // 출력 중 터치 → 전부 보이기
                    yield return null;
                    Check(id, isl.IsTextComplete && isl.Step == IslandHomeStep.Dialogue && isl.ShownText == text,
                        "출력 중 터치 1번 → 같은 줄이 다 보인다");
                }
                else
                {
                    yield return WaitUntil(() => isl.IsTextComplete, 15f);
                    Require(id, _waitOk, "대사가 시간이 지나면 다 보인다");
                }
                if (firstLine)
                {
                    yield return WaitSeconds(3f);
                    Check(id, isl.Step == IslandHomeStep.Dialogue && isl.ShownText == text, "다 보인 뒤 3초 기다려도 저절로 넘어가지 않는다");
                    firstLine = false;
                }
                Click(blocker.gameObject); // 다 보인 뒤 터치 → 다음 줄
                yield return null;
                Check(id, isl.Step != IslandHomeStep.Dialogue || isl.ShownText != text || lines <= 1, "다 보인 뒤 터치 1번 → 다음 줄");
            }
            Require(id, isl.Step == IslandHomeStep.PressMerge, $"마지막 줄 다음 [머지] 안내 (지금 {isl.Step}, 대사 {lines}줄)");
        }

        private static IEnumerator MergeGuide(string id)
        {
            var lobby = UnityEngine.Object.FindObjectOfType<LobbyScreenView>(true);
            var isl = lobby.GetComponent<IslandHomeTutorialView>();
            yield return NextFrames(3);
            Check(id, isl.IsBlockerActive, "화면 전체 덮개(어둡게)가 입력을 막는다");
            Check(id, isl.IsFingerVisible, "손가락이 보인다");
            Check(id, isl.IsMergeButtonRaised, "[머지] 만 덮개 위로 올라와 있다");
            var merge = lobby.MergeButton;
            Require(id, merge != null, "[머지] 버튼");
            Check(id, merge.interactable && !lobby.IsMergeLocked, "[머지] 는 눌린다");
            Check(id, lobby.IsInputLocked, "지도 끌기·핀 입력이 잠겨 있다");
            Check(id, !lobby.TapPin(lobby.CurrentVillageId), "핀을 눌러도 들어가지 않는다");
            var quest = lobby.GetComponent<LobbyQuestLayer>();
            if (quest != null) Check(id, !quest.AnyQuestInteractable, "퀘스트 말풍선은 눌리지 않는다");

            var mr = ScreenRect((RectTransform)merge.transform);
            Check(id, mr.center.x > Screen.width * 0.5f && mr.center.y < Screen.height * 0.5f, $"[머지] 가 오른쪽 아래 (화면 {mr})");
            Check(id, Inside(Screen.safeArea, mr), $"[머지] 가 세이프에어리어 안 ({mr} ⊂ {Screen.safeArea})");
            var fr = isl.FingerRect != null ? ScreenRect(isl.FingerRect) : default;
            Check(id, isl.FingerRect != null && Mathf.Abs(fr.center.x - mr.center.x) < mr.width && fr.center.y > mr.center.y,
                $"손가락이 [머지] 바로 위를 가리킨다 (손가락 {fr})");

            if (EventSystem.current != null)
            {
                var hit = TopHit(mr.center);
                Check(id, hit != null && hit.transform.IsChildOf(merge.transform), $"[머지] 자리를 누르면 [머지] 가 받는다 (맨 위: {Name(hit)})");
                var probes = new[]
                {
                    // 지도 가운데·위쪽·왼쪽 아래 (오른쪽 위 [설정] 처럼 늘 떠 있는 공용 버튼 자리는 피한다)
                    new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), new Vector2(Screen.width * 0.3f, Screen.height * 0.65f),
                    new Vector2(Screen.width * 0.25f, Screen.height * 0.3f),
                };
                if (lobby.MapRect != null)
                {
                    var map = lobby.MapRect;
                    var pin = lobby.GetPinPosition(lobby.CurrentVillageId);
                    var local = new Vector2((pin.x - map.pivot.x) * map.rect.width, (pin.y - map.pivot.y) * map.rect.height);
                    probes = probes.Concat(new[] { ScreenPoint(map, map.TransformPoint(local)) }).ToArray();
                }
                foreach (var p in probes)
                {
                    var h = TopHit(p);
                    Check(id, h != null && isl.OverlayRect != null && h.transform.IsChildOf(isl.OverlayRect),
                        $"그 밖 자리({p.x:0},{p.y:0})는 덮개가 받는다 (맨 위: {Name(h)})");
                }
            }
            else Log("참고: EventSystem 이 없어 화면 누르기(레이캐스트) 확인은 건너뜀");
        }

        private static IEnumerator PressMergeAndBoardTutorial(string id7, string id8)
        {
            var lobby = UnityEngine.Object.FindObjectOfType<LobbyScreenView>(true);
            var isl = lobby.GetComponent<IslandHomeTutorialView>();
            var guide = UnityEngine.Object.FindObjectOfType<TutorialGuideView>(true);
            string village = lobby.CurrentVillageId;
            Click(lobby.MergeButton.gameObject);
            yield return null;
            Require(id7, !lobby.IsShown, "[머지] → 섬 홈이 닫힌다");
            var board = lobby.Boot != null ? lobby.Boot.Board : null;
            Check(id7, board != null && board.VillageId == village && board.gameObject.activeInHierarchy, $"{village} 보드가 열린다");
            bool appearing = isl.Step == IslandHomeStep.BoardAppearing;
            Check(id7, appearing || isl.Step == IslandHomeStep.Done, $"보드 등장 연출 (지금 {isl.Step})");
            Log($"보드 등장 연출 {isl.BoardAppearRemaining:0.00}초");
            var dialogue = lobby.Screen != null ? lobby.Screen.Dialogue : UnityEngine.Object.FindObjectOfType<NpcDialogueView>(true);
            bool guideLeaked = false, dialogueLeaked = false;
            float start = Time.realtimeSinceStartup;
            while (isl.Step == IslandHomeStep.BoardAppearing && Time.realtimeSinceStartup - start < 10f)
            {
                if (guide != null && guide.IsOverlayVisible) guideLeaked = true;
                if (dialogue != null && dialogue.IsShowing && !dialogue.IsHeld) dialogueLeaked = true;
                yield return null;
            }
            Check(id7, isl.Step == IslandHomeStep.Done, $"보드 등장이 끝난다 (지금 {isl.Step})");
            Check(id7, !guideLeaked, "등장 연출 중에는 보드 튜토리얼 안내가 나오지 않는다");
            Check(id7, !dialogueLeaked, "등장 연출 중에는 주민 대사도 잡혀 있다");

            // T-099 수정: 인트로 중 뒤에서 열린 주문 1 요청 대사 → 보드 등장 뒤 처음부터 한 글자씩 → 터치로 넘기면 1단계 안내.
            yield return null;
            if (dialogue != null && dialogue.IsShowing)
            {
                Check(id8, !dialogue.IsHeld, "보드 등장 뒤 주민 대사 잡기가 풀린다");
                Check(id8, !dialogue.IsLineComplete, "주문 요청 대사를 처음부터 한 글자씩 (섬 홈 아래에서 다 출력된 채가 아니다)");
                int lines = 0;
                while (dialogue.IsShowing && lines < 10)
                {
                    yield return WaitUntil(() => dialogue.IsLineComplete, 15f);
                    Require(id8, _waitOk, "주민 대사가 시간이 지나면 다 보인다");
                    Check(id8, guide == null || !guide.IsOverlayVisible, "주민 대사가 떠 있는 동안 보드 튜토리얼 안내는 기다린다");
                    Log($"주문 요청 대사 {lines + 1}: {dialogue.ShownName} \"{dialogue.ShownText}\"");
                    dialogue.Tap(); // 다 보인 뒤 터치 = 다음 줄 (마지막이면 닫힘)
                    lines++;
                    yield return null;
                }
                Check(id8, !dialogue.IsShowing, $"주문 요청 대사 {lines}줄을 터치로 넘겼다");
            }
            else Log("참고: 보드 등장 뒤 주민 대사 없음");

            Require(id8, guide != null, "보드 튜토리얼 안내(TutorialGuideView)");
            yield return WaitUntil(() => guide.IsOverlayVisible, 5f);
            Require(id8, _waitOk, "등장 연출 뒤 보드 튜토리얼 안내가 뜬다");
            Check(id8, guide.Flow != null && guide.Flow.IsActive && guide.Flow.Step == TutorialStep.OrderIntro,
                $"마을 1 튜토리얼 1단계 주문 소개 (지금 {(guide.Flow != null ? guide.Flow.Step.ToString() : "없음")})");
            Check(id8, guide.ShownText == guide.Script.orderIntroText, "주문 소개 문구");
            Check(id8, !guide.IsTextComplete, "처음부터 한 글자씩 (뜨자마자 다 보이지 않는다)");
            bool flicker = false;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 1.5f)
            {
                if (!guide.IsOverlayVisible || guide.Flow.Step != TutorialStep.OrderIntro) flicker = true;
                yield return null;
            }
            Check(id8, !flicker, "1.5초 동안 안내가 꺼졌다 켜지거나 단계가 바뀌지 않는다 (끊김·두 번 뜨기 없음)");
            Check(id8, lobby.IsShown == false && !isl.IsOverlayVisible, "섬 홈 안내가 남아 있지 않다");
            yield return WaitUntil(() => guide.IsTextComplete, 15f);
            Require(id8, _waitOk, "주문 소개 문구가 다 보인다");
            var r = guide.Tap();
            yield return null;
            Check(id8, r == DialogueTapResult.Advance && guide.Flow.Step != TutorialStep.OrderIntro,
                $"다 보인 뒤 터치로 다음 단계 (터치 결과 {r}, 지금 {guide.Flow.Step})");
        }

        private static IEnumerator SecondLaunchMerge(string id)
        {
            var lobby = UnityEngine.Object.FindObjectOfType<LobbyScreenView>(true);
            var isl = lobby.GetComponent<IslandHomeTutorialView>();
            yield return NextFrames(5);
            Check(id, isl == null || (!isl.IsOverlayVisible && isl.Step != IslandHomeStep.Dialogue && isl.Step != IslandHomeStep.PressMerge),
                $"섬 홈 안내가 다시 나오지 않는다 (지금 {(isl != null ? isl.Step.ToString() : "없음")})");
            var merge = lobby.MergeButton;
            Require(id, merge != null && merge.interactable && !lobby.IsMergeLocked, "[머지] 가 바로 눌린다");
            string village = lobby.CurrentVillageId;
            Click(merge.gameObject);
            yield return null;
            Check(id, !lobby.IsShown, "[머지] → 섬 홈이 닫힌다");
            var board = lobby.Boot != null ? lobby.Boot.Board : null;
            Check(id, board != null && board.VillageId == village && board.gameObject.activeInHierarchy, $"이어 하던 {village} 보드");
            yield return WaitSeconds(1f);
            Check(id, isl == null || !isl.IsOverlayVisible, "보드에서도 섬 홈 안내가 나오지 않는다");
        }

        // ───────── UI 도우미 ─────────

        private static void Click(GameObject go)
        {
            if (go == null) return;
            var ped = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerClickHandler);
        }

        private static GameObject TopHit(Vector2 screen)
        {
            var es = EventSystem.current;
            if (es == null) return null;
            var list = new List<RaycastResult>();
            es.RaycastAll(new PointerEventData(es) { position = screen }, list);
            return list.Count > 0 ? list[0].gameObject : null;
        }

        private static string Name(GameObject go) => go == null ? "없음" : go.name + (go.transform.parent != null ? " ← " + go.transform.parent.name : "");

        private static Camera CameraFor(Transform t)
        {
            var canvas = t.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas : null;
            return root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
        }

        private static Vector2 ScreenPoint(Transform space, Vector3 world) => RectTransformUtility.WorldToScreenPoint(CameraFor(space), world);

        private static Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            var a = ScreenPoint(rt, c[0]);
            var b = ScreenPoint(rt, c[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static bool Inside(Rect outer, Rect inner, float tol = 1f) =>
            inner.xMin >= outer.xMin - tol && inner.yMin >= outer.yMin - tol && inner.xMax <= outer.xMax + tol && inner.yMax <= outer.yMax + tol;

        // ───────── 마무리: 기록 쓰기 ─────────

        private static void Finish()
        {
            bool batch = SessionState.GetBool(KBatch, false);
            var results = LoadResults();
            string stamp = SessionState.GetString(KStarted, "");
            string log = SessionState.GetString(KLog, "");
            SessionState.SetBool(KActive, false);
            SessionState.SetInt(KPhase, 0);

            var summary = new Dictionary<string, (bool ok, string note)>();
            foreach (var id in ItemIds)
                summary[id] = results.TryGetValue(id, out var r) && r.count > 0 ? (r.ok, r.note) : (false, "확인까지 가지 못함 (앞 단계에서 중단)");
            bool allOk = summary.Values.All(v => v.ok);

            try
            {
                string block = BuildBlock(summary, stamp, batch);
                string recordPath = Path.Combine(Application.dataPath, RecordRelPath);
                Directory.CreateDirectory(Path.GetDirectoryName(recordPath));
                File.WriteAllText(recordPath, "# T-099 첫 실행 흐름 자동 에디터 플레이 기록\n\n" + block + "\n## 진행 기록\n\n```\n" + log + "```\n",
                    new UTF8Encoding(false));
                string checklistPath = Path.Combine(Application.dataPath, ChecklistRelPath);
                if (File.Exists(checklistPath))
                {
                    string md = File.ReadAllText(checklistPath);
                    File.WriteAllText(checklistPath, ApplyToChecklist(md, summary, stamp, block), new UTF8Encoding(false));
                }
                AssetDatabase.Refresh();
                Debug.Log($"{LogTag} 끝: {(allOk ? "모두 통과" : "실패 있음")} → {RecordRelPath}, 점검표 §3-7 갱신");
            }
            catch (Exception e)
            {
                Debug.LogError($"{LogTag} 기록 쓰기 실패: {e}");
                allOk = false;
            }

            if (batch)
            {
                EditorApplication.Exit(allOk ? 0 : 1);
                return;
            }
            string prev = SessionState.GetString(KPrevScene, "");
            if (!string.IsNullOrEmpty(prev) && File.Exists(prev)) EditorSceneManager.OpenScene(prev, OpenSceneMode.Single);
            EditorUtility.DisplayDialog("T-099 자동 에디터 플레이", allOk ? "N-1~N-11 모두 통과" : "실패가 있습니다. 점검표 §3-7 과 " + RecordRelPath + " 를 보세요.", "확인");
        }

        /// <summary>점검표 §3-7 자동 기록 칸 내용.</summary>
        public static string BuildBlock(IReadOnlyDictionary<string, (bool ok, string note)> summary, string stamp, bool batch)
        {
            var sb = new StringBuilder();
            int pass = summary.Count(kv => kv.Value.ok);
            sb.AppendLine($"**자동 에디터 플레이 결과** ({stamp} UTC · Unity {Application.unityVersion} · 배치 모드={batch} · 화면 {Screen.width}×{Screen.height})");
            sb.AppendLine();
            sb.AppendLine($"- N-1~N-11: 통과 {pass} / {summary.Count} — 판정: **{(pass == summary.Count ? "통과" : "실패 있음")}**");
            sb.AppendLine();
            sb.AppendLine("| # | 결과 | 실패 내용 |");
            sb.AppendLine("|---|---|---|");
            foreach (var kv in summary)
                sb.AppendLine($"| {kv.Key} | {(kv.Value.ok ? "자동 O" : "자동 X")} | {(kv.Value.ok ? "" : Escape(kv.Value.note))} |");
            return sb.ToString();
        }

        /// <summary>
        /// 점검표 §3-7 표의 "에디터" 칸(6번째 칸)을 `자동 O (날짜)`/`자동 X (날짜)` 로 바꾸고 QA-AUTO:T099-FIRSTFLOW 칸을 채운다.
        /// 다른 칸·다른 줄은 그대로 둔다.
        /// </summary>
        public static string ApplyToChecklist(string md, IReadOnlyDictionary<string, (bool ok, string note)> summary, string stamp, string block)
        {
            string date = stamp != null && stamp.Length >= 10 ? stamp.Substring(0, 10) : stamp;
            string nl = md.Contains("\r\n") ? "\r\n" : "\n";
            var lines = md.Split(new[] { nl }, StringSplitOptions.None);
            for (int i = 0; i < lines.Length; i++)
            {
                foreach (var kv in summary)
                {
                    if (!lines[i].StartsWith("| " + kv.Key + " |", StringComparison.Ordinal)) continue;
                    var cells = lines[i].Split('|');
                    // ["", " N-1 ", 항목, 확인 방법, 기대 결과, 자동, 에디터, 16:9, 20:9, ""]
                    if (cells.Length < 10) continue;
                    cells[6] = $" {(kv.Value.ok ? "자동 O" : "자동 X")} ({date}) ";
                    lines[i] = string.Join("|", cells);
                }
            }
            md = string.Join(nl, lines);
            int b = md.IndexOf(BlockBegin, StringComparison.Ordinal);
            int e = md.IndexOf(BlockEnd, StringComparison.Ordinal);
            if (b >= 0 && e > b)
                md = md.Substring(0, b + BlockBegin.Length) + nl + (block ?? "").Replace("\r\n", "\n").Replace("\n", nl).TrimEnd() + nl + md.Substring(e);
            return md;
        }

        private static string Escape(string s) => (s ?? "").Replace("|", "/").Replace("\n", " ");
    }
}
