using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Generators;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 보드 위 생산기 조각마다 상태 띠를 붙인다 (메커닉 §5): 남은 생산량, 쿨타임 중이면 시계 아이콘 + 남은 시간.
    /// BoardView·BoardGeneratorController 와 같은 오브젝트에 붙는다. 남은 시간이 매초 줄어드므로 매 프레임 갱신한다
    /// (생산기는 마을당 몇 개뿐이라 비용이 작다).
    /// </summary>
    [RequireComponent(typeof(BoardView))]
    [RequireComponent(typeof(BoardGeneratorController))]
    public class GeneratorStatusOverlay : MonoBehaviour
    {
        public const string BadgeObjectName = "GeneratorStatus";
        public const string LockDimObjectName = "GeneratorLockDim";

        [SerializeField] private BoardScreenLayoutConfig layout;

        [Header("UI 아트 (T-038) — 비어 있으면 단색")]
        [SerializeField] private Sprite clockSprite;

        [Header("임시 표시 (아트 연결 전)")]
        [SerializeField] private Color badgeColor = new Color(0f, 0f, 0f, 0.6f);
        [SerializeField] private Color cooldownBadgeColor = new Color(0.15f, 0.25f, 0.5f, 0.8f);
        [SerializeField] private Color lockedBadgeColor = new Color(0.35f, 0.3f, 0.28f, 0.9f);
        [SerializeField] private Color lockDimColor = new Color(0.2f, 0.17f, 0.15f, 0.55f);
        [SerializeField] private Color clockFallbackColor = new Color(1f, 1f, 1f, 0.9f);

        /// <summary>생산기 조각 1개의 상태 띠.</summary>
        public sealed class Badge
        {
            public RectTransform Root;
            public Image Background;
            public Image Clock;
            public TMP_Text Label;
            public Image LockDim;
        }

        private BoardView _view;
        private BoardGeneratorController _generators;
        private readonly Dictionary<int, Badge> _badges = new Dictionary<int, Badge>();

        public BoardScreenLayoutConfig Layout
        {
            get => layout;
            set => layout = value;
        }

        public Sprite ClockSprite
        {
            get => clockSprite;
            set => clockSprite = value;
        }

        private GeneratorService _serviceOverride;

        /// <summary>표시할 생산기 서비스. 지정하지 않으면 같은 오브젝트의 BoardGeneratorController.Service (테스트에서 직접 넣는다).</summary>
        public GeneratorService Service
        {
            get => _serviceOverride ?? (_generators != null ? _generators.Service : null);
            set => _serviceOverride = value;
        }

        /// <summary>조각 ID → 상태 띠 (테스트용).</summary>
        public IReadOnlyDictionary<int, Badge> Badges => _badges;

        private void Awake()
        {
            _view = GetComponent<BoardView>();
            _generators = GetComponent<BoardGeneratorController>();
        }

        private void LateUpdate() => Refresh(); // BoardView 가 조각을 만든 뒤

        /// <summary>보드 위 생산기 조각의 상태 띠를 만들고 값을 맞춘다.</summary>
        public void Refresh()
        {
            if (_view == null) Awake();
            var service = Service;
            var alive = new HashSet<int>();

            foreach (var kv in _view.PieceViews)
            {
                var pieceView = kv.Value;
                if (pieceView == null || pieceView.Piece == null || !pieceView.Piece.IsGenerator) continue;
                if (pieceView.Piece.IsTempGenerator) continue; // 소멸형 생산기는 LevelExtrasView 가 남은 횟수를 그린다
                alive.Add(kv.Key);
                if (!_badges.TryGetValue(kv.Key, out var badge) || badge.Root == null)
                {
                    badge = CreateBadge((RectTransform)pieceView.transform);
                    _badges[kv.Key] = badge;
                }
                Apply(badge, GeneratorStatus.From(service, pieceView.Piece.GenId), service != null);
            }

            if (alive.Count == _badges.Count) return;
            var dead = new List<int>();
            foreach (var id in _badges.Keys)
                if (!alive.Contains(id)) dead.Add(id);
            foreach (var id in dead) _badges.Remove(id); // 조각과 함께 지워진다
        }

        private void Apply(Badge badge, GeneratorStatus status, bool hasService)
        {
            badge.Root.gameObject.SetActive(hasService);
            if (!hasService) return;
            badge.Background.color = status.IsLocked ? lockedBadgeColor : status.IsCoolingDown ? cooldownBadgeColor : badgeColor;
            if (badge.LockDim != null) badge.LockDim.gameObject.SetActive(status.IsLocked); // 12-05: 잠긴 생산기는 어둡게
            badge.Clock.gameObject.SetActive(status.ShowClock);
            var lrt = badge.Label.rectTransform;
            lrt.anchorMin = new Vector2(status.ShowClock ? 0.36f : 0f, 0f);
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            badge.Label.text = status.Label;
        }

        private Badge CreateBadge(RectTransform piece)
        {
            float h = layout != null ? layout.generatorBadgeHeight : 0.34f;
            var root = AdUi.Rect(BadgeObjectName, piece, new Vector2(0f, 0f), new Vector2(1f, h));
            root.SetAsLastSibling();
            var badge = new Badge { Root = root };
            // 12-05: 잠긴 생산기 덮개 (조각 전체를 어둡게). 상태 띠보다 아래(먼저) 그린다
            var dim = AdUi.Rect(LockDimObjectName, piece, Vector2.zero, Vector2.one);
            dim.SetSiblingIndex(root.GetSiblingIndex());
            badge.LockDim = CmtImage.CreateSolidImage(dim, lockDimColor); // 잠금 덮개 (반투명 단색)
            badge.LockDim.raycastTarget = false;
            dim.gameObject.SetActive(false);
            badge.Background = CmtImage.CreateSolidImage(root, badgeColor); // 상태 띠 (쿨타임이면 색이 바뀌는 단색)
            badge.Background.raycastTarget = false; // 생산기 탭·드래그를 막지 않는다

            var clock = AdUi.Rect("Clock", root, new Vector2(0.04f, 0.08f), new Vector2(0.34f, 0.92f));
            badge.Clock = CmtImage.CreateIconImage(clock, clockSprite, clockFallbackColor); // ui_badge_timer: Simple + Preserve
            badge.Clock.raycastTarget = false;

            badge.Label = AdUi.Text(AdUi.Stretch("Label", root), "", 28, Color.white);
            badge.Label.fontStyle = FontStyles.Bold;
            CmtText.Fit(badge.Label, TextSlots.GeneratorBadge);
            return badge;
        }
    }
}
