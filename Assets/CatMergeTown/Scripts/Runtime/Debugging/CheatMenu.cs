using CatMergeTown.Ads;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatMergeTown.Debugging
{
    /// <summary>
    /// 12-14 치트 드롭다운: 화면 왼쪽 [치트 ▼] 를 누르면 아래로 치트 버튼이 나열된다 (Cheats.All).
    /// 에디터·개발 빌드에서만 자동 생성. CMT_NO_CHEATS / CMT_RELEASE 빌드에서는 코드째 빠진다.
    /// </summary>
    public sealed class CheatMenu : MonoBehaviour
    {
        public const int SortingOrder = 30000;
        public static CheatMenu Instance { get; private set; }

        private RectTransform _list;
        private TMP_Text _toggleLabel;
        private TMP_Text _status;

        public bool IsOpen => _list != null && _list.gameObject.activeSelf;

#if !CMT_RELEASE && !CMT_NO_CHEATS
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (Instance != null || !Cheats.Available) return;
            var go = new GameObject("[CatMergeTown] CheatMenu");
            DontDestroyOnLoad(go);
            go.AddComponent<CheatMenu>();
        }
#endif

        private void Awake()
        {
            if ((Instance != null && Instance != this) || !Cheats.Available)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Build();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 2400f);
            scaler.matchWidthOrHeight = 0f;
            gameObject.AddComponent<GraphicRaycaster>();
            if (FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                DontDestroyOnLoad(es);
            }

            var root = AdUi.Stretch("Safe", transform);
            // 왼쪽 가운데보다 조금 위 (상단 재화 바·하단 버튼·왼쪽 아래 디버그 점을 가리지 않게)
            var toggle = AdUi.Button("CheatToggle", root, new Vector2(0f, 0.70f), new Vector2(0f, 0.70f), null,
                new Color(0.15f, 0.15f, 0.2f, 0.75f), "치트 ▼", 30, Toggle, out _toggleLabel);
            var trt = (RectTransform)toggle.transform;
            trt.pivot = new Vector2(0f, 1f);
            trt.sizeDelta = new Vector2(150f, 64f);
            trt.anchoredPosition = new Vector2(8f, 0f);
            _toggleLabel.color = Color.white;

            _list = AdUi.Rect("CheatList", root, new Vector2(0f, 0.70f), new Vector2(0f, 0.70f));
            _list.pivot = new Vector2(0f, 1f);
            _list.anchoredPosition = new Vector2(8f, -70f);
            const float rowH = 76f, width = 440f;
            int n = Cheats.All.Count;
            _list.sizeDelta = new Vector2(width, rowH * n + 70f);
            AdUi.Image(_list, null, new Color(0f, 0f, 0f, 0.7f));
            for (int i = 0; i < n; i++)
            {
                var cheat = Cheats.All[i];
                var b = AdUi.Button("Cheat_" + i, _list, new Vector2(0f, 1f), new Vector2(1f, 1f), null,
                    new Color(1f, 0.93f, 0.75f), cheat.Label, 28, () => Run(cheat), out _);
                var brt = (RectTransform)b.transform;
                brt.pivot = new Vector2(0.5f, 1f);
                brt.offsetMin = new Vector2(8f, -(rowH * (i + 1)) + 4f);
                brt.offsetMax = new Vector2(-8f, -(rowH * i) - 4f);
            }
            _status = AdUi.Text(AdUi.Rect("Status", _list, new Vector2(0f, 0f), new Vector2(1f, 0f)), "", 24, Color.white);
            ((RectTransform)_status.transform).offsetMax = new Vector2(-8f, 66f);
            ((RectTransform)_status.transform).offsetMin = new Vector2(8f, 4f);
            _list.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            if (_list == null) return;
            bool open = !_list.gameObject.activeSelf;
            _list.gameObject.SetActive(open);
            _toggleLabel.text = open ? "치트 ▲" : "치트 ▼";
        }

        private void Run(Cheats.Cheat cheat)
        {
            string msg;
            try { msg = cheat.Run(); }
            catch (System.Exception e) { msg = "실패: " + e.Message; Debug.LogWarning("[CatMergeTown] 치트 실패: " + e); }
            if (_status != null) _status.text = msg;
            Debug.Log($"[CatMergeTown] 치트 {cheat.Label} → {msg}");
        }
    }
}
