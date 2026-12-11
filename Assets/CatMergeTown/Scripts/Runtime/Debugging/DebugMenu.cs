using CatMergeTown.Audio;
using CatMergeTown.Playtest;
using CatMergeTown.Timing;
using UnityEngine;

namespace CatMergeTown.Debugging
{
    /// <summary>
    /// 개발·QA 빌드 전용 디버그 메뉴 (볼륨 §2 "시간 배율 + 디버그 메뉴").
    /// - 화면 왼쪽 아래 구석 반투명 점(12-11, 예전 오른쪽 위 "DBG") 또는 F1 키로 연다.
    /// - 시간 배율을 MinScale~MaxScale(1~60) 정수로 지정한다. 지정한 값은 GameTime 하나에 적용되므로
    ///   에너지 회복과 생산기 쿨타임에 함께 반영된다.
    /// - 출시 빌드(Development Build 꺼짐 또는 CMT_RELEASE)에서는 만들어지지 않고 열리지 않는다.
    ///   CMT_RELEASE 가 정의되면 화면 코드 자체가 빌드에서 빠진다.
    /// 씬 편집 없이 실행 시 자동으로 생성된다.
    /// </summary>
    public sealed class DebugMenu : MonoBehaviour
    {
        /// <summary>이 빌드 종류에서 디버그 메뉴를 열 수 있는가.</summary>
        public static bool CanOpen(bool isDevOrQa)
        {
#if CMT_RELEASE
            return false;
#else
            return isDevOrQa;
#endif
        }

        public static DebugMenu Instance { get; private set; }

        public bool IsOpen { get; private set; }

        /// <summary>메뉴를 연다. 출시 빌드면 false.</summary>
        public bool Open()
        {
            if (!CanOpen(GameTime.Service.IsDevOrQa)) return false;
            IsOpen = true;
            return true;
        }

        public void Close()
        {
            IsOpen = false;
        }

#if !CMT_RELEASE
        // IMGUI 를 1080×1920 기준 크기로 그린다 (해상도별로 같은 비율).
        private const float RefHeight = 1920f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (Instance != null) return;
            if (!CanOpen(GameTime.Service.IsDevOrQa)) return;

            var go = new GameObject("[CatMergeTown] DebugMenu");
            DontDestroyOnLoad(go);
            go.AddComponent<DebugMenu>();
        }

        private void Awake()
        {
            if ((Instance != null && Instance != this) || !CanOpen(GameTime.Service.IsDevOrQa))
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private GUIStyle _label;
        private GUIStyle _button;
        private float _styleScale = -1f;

        private void EnsureStyles(float scale)
        {
            if (_label != null && Mathf.Approximately(_styleScale, scale)) return;
            _styleScale = scale;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 34, wordWrap = true };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 34 };
        }

        private void OnGUI()
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.F1)
            {
                if (IsOpen) Close(); else Open();
                e.Use();
            }

            float scale = Screen.height / RefHeight;
            var oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            EnsureStyles(scale);

            // GUI 좌표(위가 0)로 바꾼 안전 영역
            Rect safe = Screen.safeArea;
            float left = safe.xMin / scale;
            float top = (Screen.height - safe.yMax) / scale;
            float width = safe.width / scale;

            var service = GameTime.Service;
            // 12-11 아트 A02: 오른쪽 위 "DBG x1" 버튼이 다이아 칸을 가렸다 → 왼쪽 아래 구석 작은 반투명 점 (열려 있으면 또렷하게)
            float height = safe.height / scale;
            var oldColor = GUI.color;
            if (!IsOpen) GUI.color = new Color(1f, 1f, 1f, 0.35f);
            if (GUI.Button(new Rect(left + 4f, top + height - 58f, 54f, 54f), service.Scale > 1f ? $"x{service.Scale:0}" : "·", _button))
            {
                if (IsOpen) Close(); else Open();
            }
            GUI.color = oldColor;

            if (IsOpen) DrawPanel(service, new Rect(left + 20f, top + 100f, width - 40f, 1500f));

            GUI.matrix = oldMatrix;
        }

        private void DrawPanel(GameTimeService service, Rect area)
        {
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 20f, area.y + 20f, area.width - 40f, area.height - 40f));

            GUILayout.Label($"Time scale: x{service.Scale:0}  (range {service.MinScale:0}~{service.MaxScale:0})", _label);
            GUILayout.Label($"Game time (UTC): {service.NowUtc:yyyy-MM-dd HH:mm:ss}", _label);
            GUILayout.Space(20f);

            float slider = GUILayout.HorizontalSlider(service.Scale, service.MinScale, service.MaxScale,
                GUILayout.Height(60f));
            float rounded = Mathf.Round(slider);
            if (!Mathf.Approximately(rounded, service.Scale)) service.TrySetScale(rounded);

            GUILayout.Space(20f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-1", _button, GUILayout.Height(90f))) service.TrySetScale(service.Scale - 1f);
            if (GUILayout.Button("+1", _button, GUILayout.Height(90f))) service.TrySetScale(service.Scale + 1f);
            if (GUILayout.Button("Min", _button, GUILayout.Height(90f))) service.TrySetScale(service.MinScale);
            if (GUILayout.Button("Default", _button, GUILayout.Height(90f))) service.ResetScaleToDefault();
            if (GUILayout.Button("Max", _button, GUILayout.Height(90f))) service.TrySetScale(service.MaxScale);
            GUILayout.EndHorizontal();

            // 테스트 로그 (T-027)
            GUILayout.Space(20f);
            var log = PlaytestLogger.Shared;
            GUILayout.Label("Playtest log: " + (log != null ? PlaytestLogExporter.Summary(log.Current) : "(off)"), _label);
            if (!string.IsNullOrEmpty(_lastExport)) GUILayout.Label(_lastExport, _label);
            GUILayout.BeginHorizontal();
            GUI.enabled = log != null;
            if (GUILayout.Button("Export Log", _button, GUILayout.Height(90f))) ExportLog(log);
            if (GUILayout.Button("Clear Log", _button, GUILayout.Height(90f)))
            {
                log.ClearAll();
                _lastExport = "Log cleared";
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            // 소리 점검 (T-075): 테스트 효과음 · 볼륨·음소거·Listener 상태
            GUILayout.Space(20f);
            GUILayout.Label(AudioDiagnostics.Capture().ToString(), _label);
            if (!string.IsNullOrEmpty(_lastSound)) GUILayout.Label(_lastSound, _label);
            if (GUILayout.Button("Play Test SFX", _button, GUILayout.Height(90f)))
                _lastSound = AudioDiagnostics.PlayTestSfx() ? "Test SFX requested" : "No GameAudioDirector in scene";

            GUILayout.Space(20f);
            if (GUILayout.Button("Close", _button, GUILayout.Height(90f))) Close();

            GUILayout.EndArea();
        }

        private string _lastExport;
        private string _lastSound;

        private void ExportLog(PlaytestLogger log)
        {
            try
            {
                var result = PlaytestLogExporter.Export(log.Data, null, System.DateTime.UtcNow);
                _lastExport = "Exported: " + result.Directory;
                Debug.Log($"[CatMergeTown] 테스트 로그 내보냄: {result.JsonPath}\n{result.RunsCsvPath}\n{result.AugmentsCsvPath}");
            }
            catch (System.Exception e)
            {
                _lastExport = "Export failed: " + e.Message;
                Debug.LogWarning("[CatMergeTown] 테스트 로그 내보내기 실패: " + e);
            }
        }
#endif
    }
}
