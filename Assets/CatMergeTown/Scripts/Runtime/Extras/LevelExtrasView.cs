using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Generators;
using CatMergeTown.Timing;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Extras
{
    /// <summary>
    /// 레벨 부가 요소 화면 (12-03): 보드 위쪽 미션 칩, 버블 덮개·남은 시간, 소멸형 생산기 남은 횟수.
    /// 버블·소멸형 생산기 탭은 BoardView.PieceTapped 로 받는다. 생산 수는 GeneratorService.Produced 로 받는다.
    /// BoardScreenController 가 마을 연결 때 Bind, 떠날 때 Unbind 한다.
    /// </summary>
    public class LevelExtrasView : MonoBehaviour
    {
        public const string MissionChipName = "MissionChip";
        public const string BubbleOverlayName = "BubbleOverlay";
        public const string UsesBadgeName = "UsesBadge";

        private BoardView _board;
        private BoardGeneratorController _generators;
        private GeneratorService _boundGenerators;
        private RectTransform _chip;
        private TMP_Text _chipText;
        private TMP_Text _toast;
        private float _toastHideAt;
        private float _nextOverlay;

        public LevelExtrasService Service { get; private set; }
        public RectTransform MissionChip => _chip;
        public string MissionChipText => _chipText != null ? _chipText.text : "";

        public void Bind(LevelExtrasService service, BoardView board, BoardGeneratorController generators)
        {
            Unbind();
            Service = service;
            _board = board;
            _generators = generators;
            if (Service == null || _board == null) return;
            _board.PieceTapped += OnPieceTapped;
            Service.MissionChanged += RefreshChip;
            Service.MissionCompleted += OnMissionCompleted;
            Service.BoardFull += ShowToast;
            AttachGenerators();
            EnsureChip();
            RefreshChip();
            RefreshOverlays();
        }

        public void Unbind()
        {
            if (_board != null) _board.PieceTapped -= OnPieceTapped;
            if (Service != null)
            {
                Service.MissionChanged -= RefreshChip;
                Service.MissionCompleted -= OnMissionCompleted;
                Service.BoardFull -= ShowToast;
            }
            if (_boundGenerators != null) _boundGenerators.Produced -= OnProduced;
            _boundGenerators = null;
            Service = null;
            if (_chip != null) _chip.gameObject.SetActive(false);
        }

        private void OnDestroy() => Unbind();

        /// <summary>생산기 서비스는 이 화면보다 늦게 생길 수 있어 매 프레임 확인한다 (같은 인스턴스면 무시).</summary>
        private void AttachGenerators()
        {
            var gs = _generators != null ? _generators.Service : null;
            if (ReferenceEquals(gs, _boundGenerators)) return;
            if (_boundGenerators != null) _boundGenerators.Produced -= OnProduced;
            _boundGenerators = gs;
            if (_boundGenerators != null) _boundGenerators.Produced += OnProduced;
        }

        private void OnProduced(string genId, Vector2Int cell, ItemRef item) => Service?.OnProduced(genId, item);

        private void OnPieceTapped(BoardPiece piece)
        {
            if (Service == null || piece == null) return;
            if (piece.IsTempGenerator)
            {
                if (Service.TapTempGenerator(piece)) Haptics.Light();
            }
            else if (piece.IsBubble)
            {
                if (Service.TryPopBubble(piece)) Haptics.Medium();
                else ShowToast($"골드 {Service.BubblePopCost} 이 있으면 꺼낼 수 있어요");
            }
        }

        private void OnMissionCompleted(MissionRow m)
        {
            var reward = new List<string>();
            if (m.RewardGold > 0) reward.Add($"골드 +{m.RewardGold}");
            if (m.RewardEnergy > 0) reward.Add($"에너지 +{m.RewardEnergy}");
            ShowToast($"미션 완료! {m.Name}  ({string.Join(", ", reward)})");
        }

        private void Update()
        {
            if (Service == null) return;
            AttachGenerators();
            Service.Tick();
            if (_toast != null && _toast.gameObject.activeSelf && Time.unscaledTime >= _toastHideAt) _toast.transform.parent.gameObject.SetActive(false);
            if (Time.unscaledTime >= _nextOverlay)
            {
                _nextOverlay = Time.unscaledTime + 0.2f;
                RefreshOverlays();
                LayoutChip();
            }
        }

        // ───────── 미션 칩 ─────────

        private void EnsureChip()
        {
            if (_chip != null) { _chip.gameObject.SetActive(true); return; }
            var parent = _board.BoardRect;
            _chip = AdUi.Rect(MissionChipName, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _chip.pivot = new Vector2(0.5f, 1f);
            var bar = FindObjectOfType<CatMergeTown.Inventory.VillageInventoryPanel>(true);
            CmtImage.CreateSlicedImage(_chip, bar != null ? bar.SlotSprite : null, new Color(1f, 0.97f, 0.88f)).raycastTarget = false;
            LayoutChip();
            _chipText = AdUi.Text(AdUi.Stretch("Text", _chip), "", 28, new Color(0.3f, 0.17f, 0.08f));
            _chipText.fontStyle = FontStyles.Bold;
            CmtText.SetTruncate(_chipText);
            _chipText.raycastTarget = false;
        }

        public const float ChipGap = 8f;
        public const float ChipHeight = 64f;
        /// <summary>칩 너비 = 격자 너비의 비율. 하단 바 양 끝 [인벤토리]·[홈] 버튼 사이에 들어간다.</summary>
        public const float ChipWidthFrac = 0.7f;

        /// <summary>
        /// 미션 칩 자리 (보드 영역 가운데 기준, 위쪽 가운데 피벗): 격자 바로 아래.
        /// 12-03: 예전엔 보드 영역 위에 붙어 주문 카드의 진행 숫자(0/1)를 가렸다.
        /// </summary>
        public static Vector2 ChipPosition(BoardGridLayout layout) => new Vector2(0f, -layout.GridSize.y * 0.5f - ChipGap);

        private void LayoutChip()
        {
            if (_chip == null || _board == null) return;
            var layout = _board.Layout;
            float w = layout.GridSize.x > 0f ? layout.GridSize.x * ChipWidthFrac : _board.BoardRect.rect.width * ChipWidthFrac;
            _chip.anchoredPosition = ChipPosition(layout);
            _chip.sizeDelta = new Vector2(w, ChipHeight);
        }

        /// <summary>미션 칩 글자: "미션 이름 진행/목표 · 보상". 열린 미션이 없으면 칩을 숨긴다.</summary>
        public static string MissionLabel(MissionRow m, int progress)
        {
            if (m == null) return "";
            var reward = new List<string>();
            if (m.RewardGold > 0) reward.Add($"골드 {m.RewardGold}");
            if (m.RewardEnergy > 0) reward.Add($"에너지 {m.RewardEnergy}");
            return $"미션  {m.Name}  {progress}/{m.Count}  ·  {string.Join(" ", reward)}";
        }

        private void RefreshChip()
        {
            if (_chip == null || Service == null) return;
            var m = Service.CurrentMission;
            _chip.gameObject.SetActive(m != null);
            if (m != null) _chipText.text = MissionLabel(m, Service.MissionProgress);
            LayoutChip();
        }

        // ───────── 버블·소멸형 생산기 표시 ─────────

        public void RefreshOverlays()
        {
            if (_board == null || Service == null) return;
            double now = GameTime.Now;
            foreach (var kv in _board.PieceViews)
            {
                var view = kv.Value;
                if (view == null || view.Piece == null) continue;
                var rt = (RectTransform)view.transform;
                var piece = view.Piece;

                var bubble = rt.Find(BubbleOverlayName);
                if (piece.IsBubble)
                {
                    if (bubble == null) bubble = CreateBubbleOverlay(rt);
                    var t = bubble.GetComponentInChildren<TMP_Text>();
                    if (t != null) t.text = AdUi.FormatTime(System.Math.Max(0d, piece.BubbleExpireAt - now));
                }
                else if (bubble != null) Destroy(bubble.gameObject);

                var badge = rt.Find(UsesBadgeName);
                if (piece.IsTempGenerator)
                {
                    if (badge == null) badge = CreateUsesBadge(rt);
                    var t = badge.GetComponentInChildren<TMP_Text>();
                    if (t != null) t.text = "×" + piece.UsesLeft;
                }
                else if (badge != null) Destroy(badge.gameObject);
            }
        }

        private static Transform CreateBubbleOverlay(RectTransform piece)
        {
            var rt = AdUi.Stretch(BubbleOverlayName, piece);
            var img = CmtImage.CreateSolidImage(rt.gameObject, new Color(0.6f, 0.85f, 1f, 0.45f));
            img.raycastTarget = false;
            var timer = AdUi.Rect("Timer", rt, new Vector2(0.1f, 0f), new Vector2(0.9f, 0.3f));
            var t = AdUi.Text(timer, "", 22, new Color(0.1f, 0.3f, 0.55f));
            t.raycastTarget = false;
            return rt;
        }

        private static Transform CreateUsesBadge(RectTransform piece)
        {
            var rt = AdUi.Rect(UsesBadgeName, piece, new Vector2(0.55f, 0.72f), new Vector2(1f, 1f));
            var img = CmtImage.CreateSolidImage(rt.gameObject, new Color(0.95f, 0.45f, 0.3f, 0.95f));
            img.raycastTarget = false;
            var t = AdUi.Text(AdUi.Stretch("Text", rt), "", 22, Color.white);
            t.raycastTarget = false;
            return rt;
        }

        // ───────── 알림 ─────────

        private void ShowToast(string message)
        {
            if (_board == null || string.IsNullOrEmpty(message)) return;
            if (_toast == null)
            {
                var box = AdUi.Rect("ExtrasToast", _board.BoardRect, new Vector2(0.1f, 0.42f), new Vector2(0.9f, 0.58f));
                CmtImage.CreateSolidImage(box.gameObject, new Color(0f, 0f, 0f, 0.7f)).raycastTarget = false;
                _toast = AdUi.Text(AdUi.Stretch("Text", box), "", 24, Color.white);
                _toast.raycastTarget = false;
            }
            _toast.text = message;
            _toast.transform.parent.gameObject.SetActive(true);
            _toast.transform.parent.SetAsLastSibling();
            _toastHideAt = Time.unscaledTime + 2f;
        }
    }
}
