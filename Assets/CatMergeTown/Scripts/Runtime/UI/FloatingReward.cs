using CatMergeTown.Ads;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 12-08 피드백: 주문을 끝내면 손님(캐릭터) 자리에서 "코인 +10", "에너지 +2" 가 나와 천천히 위로 올라가며 흐려져 사라진다.
    /// 화면 맨 위 층(루트 캔버스)에 만들고, 끝나면 스스로 지운다. 플레이 중이 아니면 만들지 않는다.
    /// </summary>
    public sealed class FloatingReward : MonoBehaviour
    {
        /// <summary>떠오르는 시간(초)과 높이(캔버스 단위).</summary>
        public const float Duration = 1.3f, Rise = 170f;

        /// <summary>줄 사이 간격 (코인 줄 아래 에너지 줄, 캔버스 단위).</summary>
        public const float LineGap = 64f;

        private RectTransform _rt;
        private CanvasGroup _group;
        private Vector2 _start;
        private float _t, _delay;

        /// <summary>
        /// worldPos(캐릭터 머리 근처)에서 [아이콘 +amount] 한 줄을 띄운다. line = 몇 번째 줄(0 = 맨 위), 줄마다 조금 늦게 나온다.
        /// </summary>
        public static FloatingReward Spawn(Transform anyUnderCanvas, Vector3 worldPos, Sprite icon, int amount, int line = 0)
        {
            if (!Application.isPlaying || anyUnderCanvas == null || amount <= 0) return null;
            var canvas = anyUnderCanvas.GetComponentInParent<Canvas>();
            if (canvas == null) return null;
            var layer = (RectTransform)canvas.rootCanvas.transform;
            var go = new GameObject("FloatingReward", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(layer, false);
            rt.SetAsLastSibling();
            rt.sizeDelta = new Vector2(260f, 60f);
            var cam = canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, RectTransformUtility.WorldToScreenPoint(cam, worldPos), cam, out var local);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = local - layer.rect.center - new Vector2(0f, line * LineGap); // 앵커 = 가운데

            var iconRt = AdUi.Rect("Icon", rt, new Vector2(0f, 0f), new Vector2(0.28f, 1f));
            var img = CmtImage.CreateIconImage(iconRt, icon, Color.clear);
            img.raycastTarget = false;
            var text = AdUi.Text(AdUi.Rect("Amount", rt, new Vector2(0.3f, 0f), new Vector2(1f, 1f)), "+" + amount, 48, Color.white, TextAnchor.MiddleLeft);
            text.fontStyle = FontStyles.Bold;
            text.outlineWidth = 0.25f;
            text.outlineColor = new Color32(90, 50, 20, 255);
            text.raycastTarget = false;

            return Attach(go, rt, line);
        }

        /// <summary>
        /// 12-10 남은작업 4-7b: 아이콘 없이 글 한 줄 ("손님이 한 명 더 왔어요!") 을 worldPos 에서 띄운다. 크기·움직임은 보상 줄과 같다.
        /// </summary>
        public static FloatingReward SpawnText(Transform anyUnderCanvas, Vector3 worldPos, string message)
        {
            if (!Application.isPlaying || anyUnderCanvas == null || string.IsNullOrEmpty(message)) return null;
            var canvas = anyUnderCanvas.GetComponentInParent<Canvas>();
            if (canvas == null) return null;
            var layer = (RectTransform)canvas.rootCanvas.transform;
            var go = new GameObject("FloatingNotice", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(layer, false);
            rt.SetAsLastSibling();
            rt.sizeDelta = new Vector2(720f, 70f);
            var cam = canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, RectTransformUtility.WorldToScreenPoint(cam, worldPos), cam, out var local);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = local - layer.rect.center;
            var text = AdUi.Text(AdUi.Rect("Text", rt, Vector2.zero, Vector2.one), message, 44, Color.white);
            text.fontStyle = FontStyles.Bold;
            text.outlineWidth = 0.25f;
            text.outlineColor = new Color32(90, 50, 20, 255);
            text.raycastTarget = false;
            return Attach(go, rt, 0);
        }

        private static FloatingReward Attach(GameObject go, RectTransform rt, int line)
        {
            var fr = go.AddComponent<FloatingReward>();
            fr._rt = rt;
            fr._group = go.AddComponent<CanvasGroup>();
            fr._group.blocksRaycasts = false;
            fr._group.alpha = 0f;
            fr._start = rt.anchoredPosition;
            fr._delay = line * 0.15f;
            return fr;
        }

        private void Update()
        {
            if (_delay > 0f) { _delay -= Time.unscaledDeltaTime; return; }
            _t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(_t / Duration);
            _rt.anchoredPosition = _start + new Vector2(0f, Rise * UiTween.OutCubic(p));
            // 0~15% 나타나고, 45% 부터 점점 투명해진다
            _group.alpha = p < 0.15f ? p / 0.15f : p < 0.45f ? 1f : 1f - (p - 0.45f) / 0.55f;
            float s = p < 0.15f ? Mathf.Lerp(0.6f, 1.1f, p / 0.15f) : Mathf.Lerp(1.1f, 1f, Mathf.Clamp01((p - 0.15f) / 0.15f));
            _rt.localScale = new Vector3(s, s, 1f);
            if (p >= 1f) Destroy(gameObject);
        }
    }
}
