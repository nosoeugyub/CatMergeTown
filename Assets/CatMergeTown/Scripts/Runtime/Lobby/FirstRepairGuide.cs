using System.Linq;
using CatMergeTown.Ads;
using CatMergeTown.Data;
using CatMergeTown.Inventory;
using CatMergeTown.Tutorial;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Lobby
{
    /// <summary>첫 건물 복구 안내 단계 (12-06).</summary>
    public enum FirstRepairPhase
    {
        /// <summary>안내 없음 (조건이 안 됨·이미 고침·다른 안내 중).</summary>
        None,

        /// <summary>보드: 골드가 모였다 → [홈] 을 누르게.</summary>
        PressHome,

        /// <summary>섬 홈: 첫 복구 말풍선을 누르게.</summary>
        PressBubble,

        /// <summary>사연 창: [고쳐 주기] 를 누르게.</summary>
        PressFix,
    }

    /// <summary>
    /// 12-06 튜토리얼 연장: 마을 1 보드 튜토리얼이 끝난 뒤, 첫 건물(가장 싼 복구 과제)을 고칠 골드가 모이면
    /// [홈] → 섬 홈 복구 말풍선 → 사연 창 [고쳐 주기] 까지 손가락으로 안내한다. 첫 복구가 끝나면 다시 나오지 않는다.
    /// 보드·섬 홈 단계는 화면을 어둡게 덮고 누를 곳만 덮개 위로 올린다 (섬 홈 [머지] 안내와 같은 방식).
    /// </summary>
    public sealed class FirstRepairGuide : MonoBehaviour
    {
        public const string OverlayName = "FirstRepairGuide";

        /// <summary>손가락(세모) 가운데 ~ 대상 윗변 거리. 세모 아래 끝이 대상에 닿는다 (110 칸 안 96pt ▼).</summary>
        public const float FingerGapNear = 36f;

        /// <summary>화면 아래 끝 대상일 때 안내 상자 높이 (안전 영역 비율, 보드 위 주문 영역).</summary>
        public const float BoxYForBottomTarget = 0.66f;
        public const string HomeText = "골드가 모였어요! [홈]을 눌러 마을을 고치러 가요";
        public const string BubbleText = "말풍선을 눌러 첫 건물을 고쳐 봐요";
        public const string FixText = "[치워 주기]를 눌러요";
        public static string FixTextForStep(int step) => step <= 0 ? FixText : step == 1 ? "[고쳐 주기]를 눌러요" : "[꾸며 주기]를 눌러요";
        /// <summary>안내 캔버스 정렬: 보드(0)·로비(50)·마을 완료(60) 위, 가짜 광고(90)·인트로(95) 아래. 누를 곳은 그 위(+1).</summary>
        public const int SortingOrder = 85;
        private static readonly Color Dim = new Color(0f, 0f, 0f, 0.55f);

        private LobbyScreenView _lobby;
        private VillageInventoryPanel _panel;
        private TutorialGuideView _guide;
        private IslandHomeTutorialView _island;

        private RectTransform _root, _finger, _box;
        private Image _blocker;
        private TMP_Text _text;
        private Transform _raised;
        private Canvas _raisedCanvas;
        private GraphicRaycaster _raisedRaycaster;
        private bool _addedCanvas, _addedRaycaster;
        private float _time;

        /// <summary>지금 단계 (Update 가 매 프레임 정한다).</summary>
        public FirstRepairPhase Phase { get; private set; }

        public bool IsVisible => _root != null && _root.gameObject.activeSelf;
        public string ShownText => IsVisible && _text != null ? _text.text : "";

        /// <summary>손가락이 가리키는 대상 (없으면 null).</summary>
        public RectTransform Target { get; private set; }

        public void Init(LobbyScreenView lobby, VillageInventoryPanel panel)
        {
            _lobby = lobby;
            _panel = panel;
        }

        /// <summary>
        /// 단계 판정 (순수 → 테스트). boardTutorialDone = 마을 1 보드 튜토리얼 끝, repairedAny = 첫 마을에서 이미 고친 곳이 있다,
        /// busy = 다른 안내·대사 화면이 떠 있다.
        /// </summary>
        public static FirstRepairPhase Decide(bool boardTutorialDone, bool repairedAny, bool firstVillage, int gold, int cost,
            bool lobbyShown, bool islandTutorialRunning, bool storyOpen, bool storyPlaying, bool busy)
        {
            if (!boardTutorialDone || repairedAny || !firstVillage || cost <= 0 || busy) return FirstRepairPhase.None;
            if (storyPlaying) return FirstRepairPhase.None;
            if (lobbyShown)
            {
                if (islandTutorialRunning) return FirstRepairPhase.None;
                if (storyOpen) return gold >= cost ? FirstRepairPhase.PressFix : FirstRepairPhase.None;
                return gold >= cost ? FirstRepairPhase.PressBubble : FirstRepairPhase.None;
            }
            return gold >= cost ? FirstRepairPhase.PressHome : FirstRepairPhase.None;
        }

        private LobbyLayout.HomeTask FirstTask(out string vid)
        {
            vid = null;
            var layout = _lobby != null ? _lobby.Layout : null;
            if (layout == null || layout.homes == null || layout.homes.Count == 0) return null;
            var home = layout.homes[0];
            if (home == null) return null;
            vid = home.villageId;
            var open = LobbyQuestLayer.OpenTasks(home, HomeProgress.Done(vid), layout.maxQuestBubbles);
            return open.OrderBy(t => t.cost).FirstOrDefault();
        }

        private void Update()
        {
            _time += Time.unscaledDeltaTime;
            Refresh();
        }

        public void Refresh()
        {
            var screen = _lobby != null ? _lobby.Screen : null;
            if (screen == null || screen.Gold == null || screen.Board == null)
            {
                Apply(FirstRepairPhase.None, null);
                return;
            }
            if (_guide == null) _guide = FindObjectOfType<TutorialGuideView>(true);
            if (_island == null) _island = _lobby.GetComponent<IslandHomeTutorialView>();

            var task = FirstTask(out string vid);
            bool boardDone = _guide == null || _guide.Flow == null || _guide.Flow.Step == TutorialStep.Done;
            var quest = _lobby.GetComponent<LobbyQuestLayer>();
            var story = quest != null ? quest.Story : null;
            bool lobbyShown = _lobby.IsShown;
            bool busy = (!lobbyShown && _guide != null && _guide.IsOverlayVisible)
                        || (!lobbyShown && screen.Dialogue != null && screen.Dialogue.IsShowing)
                        || (!lobbyShown && _panel != null && _panel.IsOpen);
            bool firstVillage = vid != null && (lobbyShown ? _lobby.CurrentVillageId == vid : screen.Board.VillageId == vid);
            var phase = Decide(boardDone, HomeProgress.Done(vid).Count > 0, firstVillage, screen.Gold.Amount, task != null ? LobbyQuestLayer.StepCost(vid, task) : 0,
                lobbyShown, _island != null && _island.Step != IslandHomeStep.Done && _island.Step != IslandHomeStep.NotStarted,
                story != null && story.IsOpen, story != null && story.IsPlaying, busy);

            RectTransform target = null;
            switch (phase)
            {
                case FirstRepairPhase.PressHome:
                    var home = _panel != null && _panel.BottomBar != null ? _panel.BottomBar.Find("HomeButton") : null;
                    target = home as RectTransform;
                    break;
                case FirstRepairPhase.PressBubble:
                    target = quest != null && task != null ? quest.BubbleOf(task.taskId) : null;
                    break;
                case FirstRepairPhase.PressFix:
                    target = story.FixButton != null ? (RectTransform)story.FixButton.transform : null;
                    break;
            }
            if (target == null || !target.gameObject.activeInHierarchy) phase = FirstRepairPhase.None;
            Apply(phase, target, FixTextForStep(HomeProgress.StepsDone(vid, task?.taskId)));
        }

        private void Apply(FirstRepairPhase phase, RectTransform target, string fixText = FixText)
        {
            Phase = phase;
            Target = phase == FirstRepairPhase.None ? null : target;
            if (phase == FirstRepairPhase.None)
            {
                Lower();
                if (_root != null) _root.gameObject.SetActive(false);
                return;
            }

            var canvas = target.GetComponentInParent<Canvas>();
            var rootCanvas = canvas != null ? canvas.rootCanvas : null;
            if (rootCanvas == null) return;
            Build((RectTransform)rootCanvas.transform);
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            var cv = _root.GetComponent<Canvas>();
            cv.overrideSorting = true; // 꺼졌다 켜지면 풀릴 수 있어 매번 다시
            cv.sortingOrder = SortingOrder;

            bool dim = phase != FirstRepairPhase.PressFix; // 사연 창은 이미 화면을 덮는다
            _blocker.color = dim ? Dim : Color.clear;
            _blocker.raycastTarget = dim;
            if (dim) Raise(target, SortingOrder + 1);
            else Lower();
            _text.text = phase == FirstRepairPhase.PressHome ? HomeText : phase == FirstRepairPhase.PressBubble ? BubbleText : fixText;
            PlaceFinger(target);
        }

        private void Build(RectTransform parent)
        {
            if (_root != null && _root.parent == parent) return;
            if (_root != null) Destroy(_root.gameObject);
            _root = AdUi.Stretch(OverlayName, parent);
            // 자체 캔버스: 보드·섬 지도 안의 다른 캔버스(말풍선 층 등)보다 위에 그린다
            var cv = _root.gameObject.AddComponent<Canvas>();
            cv.overrideSorting = true;
            cv.sortingOrder = SortingOrder;
            _root.gameObject.AddComponent<GraphicRaycaster>();
            var blockRt = AdUi.Stretch("Blocker", _root);
            FullBleedRect.Attach(blockRt);
            _blocker = CmtImage.CreateSolidImage(blockRt, Dim);
            _blocker.raycastTarget = true; // 덮개 = 다른 입력 막기 (누를 곳만 위로 올린다)

            var script = _guide != null ? _guide.Script : TutorialScript.DefaultInstance;
            _finger = AdUi.Rect("Finger", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _finger.sizeDelta = TutorialBoxLayout.FingerSize;
            if (script != null && script.fingerSprite != null) CmtImage.CreateIconImage(_finger, script.fingerSprite, Color.white).raycastTarget = false;
            else AdUi.Text(AdUi.Stretch("Arrow", _finger), "▼", 96, new Color(1f, 0.85f, 0.2f)).raycastTarget = false;

            _box = AdUi.Rect("Box", _root, new Vector2(0.06f, 0.5f), new Vector2(0.94f, 0.5f));
            _box.sizeDelta = new Vector2(0f, 120f);
            CmtImage.CreateSlicedImage(_box, script != null ? script.boxSprite : null, new Color(1f, 0.97f, 0.9f, 0.96f)).raycastTarget = false;
            _text = AdUi.Text(AdUi.Rect("Text", _box, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f)), "", 34, new Color(0.25f, 0.18f, 0.14f));
            DialogueStyle.Body(_text);
            _text.raycastTarget = false;
        }

        /// <summary>손가락은 대상 위에서 통통, 안내 상자는 대상과 겹치지 않게 화면 가운데 쪽.</summary>
        private void PlaceFinger(RectTransform target)
        {
            var c = new Vector3[4];
            target.GetWorldCorners(c);
            Vector2 min = _root.InverseTransformPoint(c[0]);
            Vector2 max = _root.InverseTransformPoint(c[2]);
            var center = (min + max) * 0.5f;
            float bob = TutorialBoxLayout.FingerBob * Mathf.Sin(_time * 5f);
            // 12-11 아트 A25: 화면 아래 끝 [홈] 위 60px 에 띄우면 세모가 그 위 보드 칸을 가리키는 것처럼 보였다 → 세모 끝이 대상 윗변에 닿게
            bool fix = Phase == FirstRepairPhase.PressFix;
            // 사연 창에서는 대사와 초상화를 피하고 버튼 아래에서 위로 가리킨다.
            _finger.localRotation = fix ? Quaternion.Euler(0f, 0f, 180f) : Quaternion.identity;
            float arrowY = fix ? min.y - FingerGapNear - bob : max.y + FingerGapNear + bob;
            _finger.anchoredPosition = new Vector2(center.x, arrowY) - _root.rect.center;
            float h = _root.rect.height;
            float y01 = h > 1f ? (center.y - _root.rect.yMin) / h : 0.5f;
            // 아래쪽 대상([홈])이면 안내 상자는 보드 위(주문 영역 높이)로 — 보드 가운데(빵 바구니)를 가리지 않게
            float boxY = fix ? 0.83f : y01 > 0.5f ? Mathf.Clamp(y01 - 0.22f, 0.12f, 0.8f) : y01 < 0.2f ? BoxYForBottomTarget : Mathf.Clamp(y01 + 0.28f, 0.2f, 0.85f);
            _box.anchorMin = new Vector2(0.06f, boxY);
            _box.anchorMax = new Vector2(0.94f, boxY);
            _box.anchoredPosition = Vector2.zero;
        }

        private void Raise(Transform target, int order)
        {
            if (_raised != target) Lower();
            _raised = target;
            if (_raisedCanvas == null)
            {
                _raisedCanvas = target.GetComponent<Canvas>();
                _addedCanvas = _raisedCanvas == null;
                if (_addedCanvas) _raisedCanvas = target.gameObject.AddComponent<Canvas>();
                _raisedRaycaster = target.GetComponent<GraphicRaycaster>();
                _addedRaycaster = _raisedRaycaster == null;
                if (_addedRaycaster) _raisedRaycaster = target.gameObject.AddComponent<GraphicRaycaster>();
            }
            _raisedCanvas.overrideSorting = true;
            _raisedCanvas.sortingOrder = order;
        }

        /// <summary>올렸던 대상을 원래대로 (붙였던 Canvas 를 떼어 낸다 — 끄기만 하면 그 아래 그래픽이 안 그려진다).</summary>
        private void Lower()
        {
            if (_raised == null) return;
            if (_raisedRaycaster != null && _addedRaycaster) DestroyComponent(_raisedRaycaster);
            if (_raisedCanvas != null && _addedCanvas) DestroyComponent(_raisedCanvas);
            else if (_raisedCanvas != null) _raisedCanvas.overrideSorting = false;
            _raisedRaycaster = null;
            _raisedCanvas = null;
            _raised = null;
        }

        private void OnDisable() => Lower();

        private static void DestroyComponent(Component c)
        {
            if (c == null) return;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }
    }
}
