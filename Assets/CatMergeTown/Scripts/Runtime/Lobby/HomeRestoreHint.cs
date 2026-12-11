using CatMergeTown.Ads;
using CatMergeTown.Inventory;
using CatMergeTown.Tutorial;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;

namespace CatMergeTown.Lobby
{
    /// <summary>
    /// 보드 화면 안내: 섬 홈에서 고칠 수 있을 만큼 골드가 모이면 [홈] 버튼에 "!" 를 달고,
    /// 못 고치다가 고칠 수 있게 된 순간에만 몇 초 동안 말풍선으로 알려 준다 (입력은 막지 않는다).
    /// LobbyScreenView 가 LobbyQuestLayer 와 함께 붙인다.
    /// </summary>
    public sealed class HomeRestoreHint : MonoBehaviour
    {
        public const string BadgeName = "RestoreBadge", BubbleName = "RestoreHint";
        public const string Message = "골드가 모였어요! [홈]에서 고쳐요";
        private const float ShowSec = 5f, CheckSec = 0.3f;

        private LobbyScreenView _lobby;
        private VillageInventoryPanel _panel;
        private TutorialGuideView _guide;
        private FirstRepairGuide _firstRepair;
        private RectTransform _badge, _bubble;
        private float _next, _hideAt;
        private bool _ready, _pending;

        public bool IsBadgeShown => _badge != null && _badge.gameObject.activeInHierarchy;
        public bool IsBubbleShown => _bubble != null && _bubble.gameObject.activeInHierarchy;

        public void Init(LobbyScreenView lobby, VillageInventoryPanel panel)
        {
            _lobby = lobby;
            _panel = panel;
        }

        private void Update()
        {
            if (_lobby == null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + CheckSec;
            Refresh();
        }

        public void Refresh()
        {
            var screen = _lobby != null ? _lobby.Screen : null;
            if (screen == null || screen.Gold == null || screen.Board == null || !Build()) return;
            bool onBoard = !_lobby.IsShown;
            if (onBoard)
            {
                bool ready = LobbyQuestLayer.CanRestoreAny(_lobby.Layout, screen.Board.VillageId, screen.Gold.Amount);
                if (ready && !_ready) _pending = true;
                if (!ready) _pending = false;
                _ready = ready;
            }
            else _pending = false; // 이미 섬 홈에 왔다
            _badge.gameObject.SetActive(_ready);

            if (_guide == null) _guide = FindObjectOfType<TutorialGuideView>(true);
            if (_firstRepair == null) _firstRepair = GetComponent<FirstRepairGuide>();
            bool busy = !onBoard || (_guide != null && _guide.IsOverlayVisible) || (screen.Dialogue != null && screen.Dialogue.IsShowing)
                        || (_firstRepair != null && _firstRepair.IsVisible); // 12-06 첫 복구 안내가 같은 말을 한다
            // 12-11 아트 A23 (한 화면 한 메시지): 튜토리얼·첫 복구 안내가 이미 같은 말을 했으면 끝난 뒤에 다시 띄우지 않는다
            bool guided = (_guide != null && _guide.IsOverlayVisible) || (_firstRepair != null && _firstRepair.IsVisible);
            if (_pending && onBoard && guided) _pending = false;
            if (_pending && !busy)
            {
                _pending = false;
                _hideAt = Time.unscaledTime + ShowSec;
                _bubble.gameObject.SetActive(true);
                UiTween.ScaleFromTo(_bubble, 0.7f, 1f, 0.25f, UiTween.OutBack);
                UiTween.Punch(_badge, 0.35f, 0.4f);
            }
            else if (_bubble.gameObject.activeSelf && (!_ready || busy || Time.unscaledTime >= _hideAt)) _bubble.gameObject.SetActive(false);
        }

        private static Sprite _circle;

        /// <summary>흰 테두리 빨간 동그라미 (알림 배지).</summary>
        /// <summary>빨간 알림 점 그림 (섬 홈 복구 말풍선 빨간 점도 같이 쓴다).</summary>
        public static Sprite BadgeCircle() => Circle();

        private static Sprite Circle()
        {
            if (_circle != null) return _circle;
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "RestoreBadge" };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                Color col = Color.Lerp(new Color(0.9f, 0.27f, 0.22f), Color.white, Mathf.Clamp01(d - (c - 10f)));
                col.a = Mathf.Clamp01(c - d);
                px[y * n + x] = col;
            }
            tex.SetPixels32(px);
            tex.Apply();
            _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _circle;
        }

        /// <summary>[홈] 버튼은 보드 데이터가 붙은 뒤에 생긴다 → 생길 때까지 기다린다.</summary>
        private bool Build()
        {
            if (_badge != null) return true;
            var home = _panel != null && _panel.BottomBar != null ? _panel.BottomBar.Find("HomeButton") : null;
            if (home == null) return false;

            _bubble = AdUi.Rect(BubbleName, home, Vector2.zero, Vector2.zero);
            _bubble.pivot = new Vector2(1f, 0f);
            _bubble.sizeDelta = new Vector2(500f, 60f);
            _bubble.anchoredPosition = new Vector2(-14f, -16f); // 미션 칩 아래, [홈] 왼쪽
            var layout = _lobby.Layout;
            CmtImage.CreateSlicedImage(_bubble, layout != null ? layout.panelSprite : null, new Color(1f, 0.97f, 0.88f)).raycastTarget = false;
            // 12-11 아트 A24: 붉은 글자 + 고정 폭(양끝 잘림) → 진갈색 28pt, 글자 폭에 맞춘 크림 알약
            var text = AdUi.Text(AdUi.Stretch("Text", _bubble), Message, 28, new Color(0.3f, 0.17f, 0.08f));
            text.fontStyle = FontStyles.Bold;
            text.raycastTarget = false;
            text.margin = new Vector4(22f, 0f, 22f, 0f);
            _bubble.sizeDelta = new Vector2(Mathf.Min(text.preferredWidth + 8f, 620f), 60f);
            _bubble.gameObject.SetActive(false);

            _badge = AdUi.Rect(BadgeName, home, new Vector2(1f, 1f), new Vector2(1f, 1f));
            _badge.sizeDelta = new Vector2(48f, 48f);
            _badge.anchoredPosition = new Vector2(-8f, -8f);
            var dot = CmtImage.CreateIconImage(_badge, Circle(), Color.clear);
            dot.raycastTarget = false;
            var mark = AdUi.Text(AdUi.Stretch("Mark", _badge), "!", 32, Color.white);
            mark.fontStyle = FontStyles.Bold;
            mark.raycastTarget = false;
            _badge.gameObject.SetActive(false);
            return true;
        }
    }
}
