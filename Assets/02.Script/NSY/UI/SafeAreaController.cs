using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public class SafeAreaController : MonoBehaviour
{
    private RectTransform _panel;
    private Rect _lastSafeArea = Rect.zero;
    private Vector2 _lastResolution = Vector2.zero;

    private const float referenceWidth = 1920f;
    private const float referenceHeight = 1080f;

    void Awake()
    {
        _panel = GetComponent<RectTransform>();
        ApplySafeArea();
    }

    private void Update()
    {
        // 해상도가 바뀌거나 SafeArea가 바뀌면 다시 적용
        if (_lastSafeArea != Screen.safeArea ||
            _lastResolution.x != Screen.width ||
            _lastResolution.y != Screen.height)
        {
            ApplySafeArea();
        }
    }

    private void ApplySafeArea()
    {
        Rect safeArea = Screen.safeArea;

        _lastSafeArea = safeArea;
        _lastResolution = new Vector2(Screen.width, Screen.height);

        // SafeArea 값 → Anchor 비율로 환산
        Vector2 anchorMin = safeArea.position;
        Vector2 anchorMax = safeArea.position + safeArea.size;

        anchorMin.x /= referenceWidth;
        anchorMin.y /= referenceHeight;
        anchorMax.x /= referenceWidth;
        anchorMax.y /= referenceHeight;

        _panel.anchorMin = anchorMin;
        _panel.anchorMax = anchorMax;

        Debug.Log($"[SafeArea] Applied: {safeArea}");
    }
}
