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
        public const string LockIconObjectName = "GeneratorLockIcon";
        public const string LevelChipObjectName = "GeneratorLevelChip";

        /// <summary>4차: 생산기 오른쪽 위 레벨 칩을 눌렀다 (gen_id) → 업그레이드 팝업.</summary>
        public event System.Action<string> LevelChipClicked;

        private static readonly Color LevelChipColor = new Color(0.98f, 0.93f, 0.75f, 0.95f);
        private static readonly Color MaxLevelChipColor = new Color(1f, 0.8f, 0.25f, 0.95f);
        private static readonly Color DotColor = new Color(0.9f, 0.2f, 0.2f);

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
            public Image LockIcon; // 12-11 잠김 = 자물쇠 (글자 대신)
            public Image LockDim;
            public Button LevelChip;
            public TMP_Text LevelLabel;
            public Image UpgradeDot;
            public string GenId;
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
                if (pieceView.Piece.IsTempGenerator || pieceView.Piece.IsFragment) continue; // 12-10 조각은 상태 띠 없음 // 소멸형 생산기는 LevelExtrasView 가 남은 횟수를 그린다
                alive.Add(kv.Key);
                if (!_badges.TryGetValue(kv.Key, out var badge) || badge.Root == null)
                {
                    badge = CreateBadge((RectTransform)pieceView.transform);
                    _badges[kv.Key] = badge;
                }
                badge.GenId = pieceView.Piece.GenId;
                Apply(badge, GeneratorStatus.From(service, pieceView.Piece.GenId), service != null);
                ApplyLevel(badge, service);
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
            // 12-11 아트 A20·규칙 4·7: 평소엔 회색 반투명 띠 없이 외곽선 숫자만 (쿨타임·잠김만 띠로 상태를 보인다)
            // 12-11 아트 A21: 잠김은 아래 띠 대신 칸 전체 덮개 + 가운데 자물쇠 배지
            badge.Background.color = status.IsLocked ? Color.clear : status.IsCoolingDown ? cooldownBadgeColor : Color.clear;
            if (badge.LockDim != null) badge.LockDim.gameObject.SetActive(status.IsLocked); // 12-05: 잠긴 생산기는 어둡게
            badge.Clock.gameObject.SetActive(status.ShowClock);
            var lrt = badge.Label.rectTransform;
            lrt.anchorMin = new Vector2(status.ShowClock ? 0.36f : 0f, 0f);
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            badge.Label.text = status.IsLocked ? "" : status.Label; // 12-11: 잠김은 자물쇠 아이콘으로
            if (badge.LockIcon != null) badge.LockIcon.gameObject.SetActive(status.IsLocked);
        }

        /// <summary>4차: 레벨 칩 "Lv2" (최고 레벨은 금색), 조각으로 올릴 수 있으면 빨간 점. 잠긴 생산기는 숨긴다.</summary>
        private static void ApplyLevel(Badge badge, GeneratorService service)
        {
            if (badge.LevelChip == null) return;
            bool show = service != null && service.Has(badge.GenId) && service.IsUnlocked(badge.GenId);
            badge.LevelChip.gameObject.SetActive(show);
            if (!show) return;
            int level = service.GetLevel(badge.GenId);
            bool round = CatMergeTown.Board.BoardBadgeIcons.Blank() != null && ((Image)badge.LevelChip.targetGraphic).sprite != null;
            badge.LevelLabel.text = round ? level.ToString() : $"Lv{level}"; // 12-11 아트 A20: 원 배지 안 숫자
            ((Image)badge.LevelChip.targetGraphic).color = GeneratorLevels.IsMax(level) ? MaxLevelChipColor : round ? Color.white : LevelChipColor;
            badge.UpgradeDot.gameObject.SetActive(service.CanUpgrade(badge.GenId));
        }

        /// <summary>레벨 칩 누름 (버튼과 같은 동작, 테스트용 공개).</summary>
        public void ClickLevelChip(string genId) => LevelChipClicked?.Invoke(genId);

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
            CmtText.SetOutline(badge.Label, new Color32(110, 70, 32, 255), 0.3f); // 12-11 UI 규칙 2: 흰 글자 + 진갈색 외곽선 (띠 없이)
            CmtText.Fit(badge.Label, TextSlots.GeneratorBadge);

            var lockRt = AdUi.Rect(LockIconObjectName, root, new Vector2(0.28f, 0.28f / h), new Vector2(0.72f, 0.72f / h)); // 띠(아래 h) 기준 좌표 → 칸 가운데 44%
            badge.LockIcon = CmtImage.CreateIconImage(lockRt, CatMergeTown.Board.BoardBadgeIcons.Lock(), Color.white);
            badge.LockIcon.raycastTarget = false;
            lockRt.gameObject.SetActive(false);

            // 4차: 레벨 칩 (오른쪽 위). 칩만 눌림을 받고 나머지 생산기 칸은 그대로 탭·드래그된다
            var blank = CatMergeTown.Board.BoardBadgeIcons.Blank();
            // 12-11 아트 A20: "Lv1" 맨 글자 칩 → 크림 원 배지 + 숫자 (없으면 예전 단색 칩)
            var chip = blank != null
                ? AdUi.Rect(LevelChipObjectName, piece, new Vector2(0.68f, 0.68f), new Vector2(1.02f, 1.02f))
                : AdUi.Rect(LevelChipObjectName, piece, new Vector2(0.56f, 0.74f), new Vector2(1f, 1f));
            chip.SetAsLastSibling();
            Image chipBg;
            if (blank != null) chipBg = CmtImage.CreateIconImage(chip, blank, Color.white); // Simple + Preserve
            else chipBg = CmtImage.CreateSolidImage(chip, LevelChipColor); // 레벨 칩 바탕 (임시 단색)
            badge.LevelChip = chip.gameObject.AddComponent<Button>();
            badge.LevelChip.targetGraphic = chipBg;
            badge.LevelChip.onClick.AddListener(() => ClickLevelChip(badge.GenId));
            badge.LevelLabel = AdUi.Text(AdUi.Stretch("Label", chip), blank != null ? "1" : "Lv1", blank != null ? 30 : 24, new Color(0.3f, 0.17f, 0.08f));
            badge.LevelLabel.fontStyle = FontStyles.Bold;
            badge.LevelLabel.raycastTarget = false;
            var dot = AdUi.Rect("UpgradeDot", chip, new Vector2(0.82f, 0.62f), new Vector2(1.05f, 1.08f));
            badge.UpgradeDot = CmtImage.CreateIconImage(dot, CatMergeTown.Lobby.HomeRestoreHint.BadgeCircle(), DotColor); // 12-11 아트 A11: 흰 테두리 빨간 원 (섬 홈 알림과 같은 그림)
            badge.UpgradeDot.raycastTarget = false;
            dot.gameObject.SetActive(false);
            chip.gameObject.SetActive(false);
            return badge;
        }
    }
}
