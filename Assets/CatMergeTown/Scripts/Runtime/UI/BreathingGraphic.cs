using UnityEngine;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 숨쉬기 연출 (T-087): "화면을 터치하여 시작" 같은 안내 문구가 천천히 작아지며 흐려졌다 돌아온다.
    /// 건틀렛 Chage_Alpha_Loop(0.667초, 크기 1→0.9, 투명도 1→0) 를 부드럽게 늘린 값. 실제 시간 기준.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BreathingGraphic : MonoBehaviour
    {
        [SerializeField] private float period = 1.4f;
        [SerializeField] private float minScale = 0.95f;
        [SerializeField] private float minAlpha = 0.35f;

        private CanvasGroup _group;
        private float _time;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
        }

        private void OnEnable() => _time = 0f;

        private void Update()
        {
            _time += Time.unscaledDeltaTime;
            float k = 0.5f - 0.5f * Mathf.Cos(_time / period * Mathf.PI * 2f); // 0 → 1 → 0
            float s = Mathf.Lerp(1f, minScale, k);
            transform.localScale = new Vector3(s, s, 1f);
            _group.alpha = Mathf.Lerp(1f, minAlpha, k);
        }

        private void OnDisable()
        {
            transform.localScale = Vector3.one;
            if (_group != null) _group.alpha = 1f;
        }
    }
}
