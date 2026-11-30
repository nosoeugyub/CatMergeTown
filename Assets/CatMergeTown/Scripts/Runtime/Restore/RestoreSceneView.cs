using System;
using CatMergeTown.Data;
using CatMergeTown.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Restore
{
    /// <summary>
    /// 마을 대표 장소 복구 연출 화면 (M6, 레벨 §4: 화면 위쪽). 배경 1장 위에 소품 레이어 2장(이전·다음 단계)을 두고
    /// 연출 동안 다음 단계 레이어를 서서히 드러내 교체한다.
    /// 복구 완료 연출 동안에만 전체 화면 탭 영역(skipOverlay)을 켜서 탭으로 스킵한다. 중간 전환 연출에는 스킵 영역이 없다.
    /// 길이·스킵 여부는 GameConfig (restoreStageTransitionSec·restoreCompleteSec·…Skippable).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class RestoreSceneView : MonoBehaviour
    {
        public const string BackgroundName = "Background";
        public const string LayerFromName = "LayerFrom";
        public const string LayerToName = "LayerTo";

        [SerializeField] private RestoreArtSet artSet;

        [Tooltip("Bind 전에 보여 줄 마을 (마을 흐름 작업 전 임시). 복구 전(0단계) 그림을 보여 준다.")]
        [SerializeField] private string villageId = "V01";

        [Tooltip("복구 완료 연출 중에만 켜지는 전체 화면 탭 영역 (Button). 메뉴 CatMergeTown/Setup/Add Restore Area To Main Scene 이 만든다.")]
        [SerializeField] private Button skipOverlay;

        private Image _background;
        private Image _layerFrom;
        private Image _layerTo;
        private RestoreService _service;

        public RestorePresentation Presentation { get; private set; }

        public RestoreArtSet ArtSet
        {
            get => artSet;
            set => artSet = value;
        }

        public Button SkipOverlay
        {
            get => skipOverlay;
            set => skipOverlay = value;
        }

        public string VillageId => villageId;

        /// <summary>연출 시작·끝 (효과음·이펙트·로비 이동 연결용).</summary>
        public event Action<RestoreTransition> TransitionStarted;

        public event Action<RestoreTransition> TransitionFinished;

        private void Awake()
        {
            EnsureChildren();
            if (skipOverlay != null)
            {
                skipOverlay.onClick.AddListener(() => OnSkipTapped());
                skipOverlay.gameObject.SetActive(false);
            }
        }

        private void Start()
        {
            if (Presentation == null) ShowStatic(villageId, 0);
        }

        private void OnDestroy() => Unbind();

        /// <summary>복구 서비스에 연결한다. 현재 단계 그림을 바로 보여 주고, 이후 단계 변화마다 연출을 재생한다.</summary>
        public void Bind(RestoreService service, GameConfig config)
        {
            Unbind();
            EnsureChildren();
            _service = service ?? throw new ArgumentNullException(nameof(service));
            villageId = service.VillageId;
            Presentation = new RestorePresentation(config, service.CurrentStage);
            Presentation.Started += OnStarted;
            Presentation.Finished += OnFinished;
            _service.StageChanged += Presentation.Enqueue;
            Render();
        }

        public void Unbind()
        {
            if (_service != null && Presentation != null) _service.StageChanged -= Presentation.Enqueue;
            _service = null;
            if (Presentation != null)
            {
                Presentation.Started -= OnStarted;
                Presentation.Finished -= OnFinished;
            }
            Presentation = null;
        }

        private void Update()
        {
            if (Presentation == null || !Presentation.IsPlaying) return;
            Presentation.Tick(Time.unscaledDeltaTime); // 연출은 게임 시간 배율(에너지·쿨타임용)과 무관
            Render();
        }

        /// <summary>탭 스킵 (스킵 영역 Button 이 부른다). 중간 전환 연출이면 무시된다.</summary>
        public bool OnSkipTapped() => Presentation != null && Presentation.TrySkip();

        private void OnStarted(RestoreTransition t)
        {
            Render();
            TransitionStarted?.Invoke(t);
        }

        private void OnFinished(RestoreTransition t)
        {
            Render();
            TransitionFinished?.Invoke(t);
        }

        private void ShowStatic(string village, int stage)
        {
            EnsureChildren();
            ApplyBackground(village);
            SetLayer(_layerFrom, artSet != null ? artSet.GetStageLayer(village, stage) : null, 1f);
            SetLayer(_layerTo, null, 0f);
            if (skipOverlay != null) skipOverlay.gameObject.SetActive(false);
        }

        /// <summary>현재 상태를 그림에 반영한다.</summary>
        public void Render()
        {
            if (Presentation == null) return;
            ApplyBackground(villageId);
            var t = Presentation.Current;
            if (t == null)
            {
                SetLayer(_layerFrom, Layer(Presentation.DisplayedStage), 1f);
                SetLayer(_layerTo, null, 0f);
            }
            else
            {
                SetLayer(_layerFrom, Layer(t.FromStage), 1f - t.Progress);
                SetLayer(_layerTo, Layer(t.ToStage), t.Progress);
            }
            if (skipOverlay != null) skipOverlay.gameObject.SetActive(Presentation.CanSkip);
        }

        private Sprite Layer(int stage) => artSet != null ? artSet.GetStageLayer(villageId, stage) : null;

        private void ApplyBackground(string village)
        {
            var bg = artSet != null ? artSet.Get(village)?.background : null;
            _background.sprite = bg;
            _background.color = Color.white;
            _background.enabled = bg != null;
        }

        private static void SetLayer(Image image, Sprite sprite, float alpha)
        {
            image.sprite = sprite;
            image.enabled = sprite != null && alpha > 0f;
            // 흰색 + 알파: 처음 만들 때 ApplyIcon(null) 이 넣은 Color.clear(검정 0) 가 남으면 그림이 검게 칠해진다
            image.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
        }

        private void EnsureChildren()
        {
            if (_background != null) return;
            _background = FindOrCreateImage(BackgroundName);
            _layerFrom = FindOrCreateImage(LayerFromName);
            _layerTo = FindOrCreateImage(LayerToName);
        }

        private Image FindOrCreateImage(string childName)
        {
            var child = transform.Find(childName);
            if (child == null)
            {
                var go = new GameObject(childName, typeof(RectTransform));
                go.layer = gameObject.layer;
                child = go.transform;
                child.SetParent(transform, false);
                var rt = (RectTransform)child;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            // 복구 장면 배경·소품: Simple + Preserve Aspect. 그림은 ApplyBackground/SetLayer 가 채운다 (그 전까지 꺼 둔다).
            var img = CmtImage.GetOrAdd(child.gameObject);
            if (img.sprite == null) CmtImage.ApplyIcon(img, null);
            else img.preserveAspect = true;
            img.type = Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }
    }
}
