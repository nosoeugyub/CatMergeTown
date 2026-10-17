using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace IdleRpg
{
    /// <summary>머리 위 데미지/회복 숫자, 스킬 이름. Screen Space Overlay 캔버스 하위에 두고 풀링한다.</summary>
    public sealed class DamagePopupSpawner : MonoBehaviour
    {
        [SerializeField] private Font font;
        [SerializeField] private int fontSize = 36;
        [SerializeField] private float lifetime = 0.8f;
        [SerializeField] private float riseDistance = 90f;

        private sealed class Popup
        {
            public RectTransform rect;
            public Text text;
            public Vector3 world;
            public float age;
            public Color color;
        }

        private readonly List<Popup> active = new List<Popup>();
        private readonly Stack<Popup> pool = new Stack<Popup>();
        private Camera cam;

        public void SetFont(Font value) => font = value;

        private void Awake() => cam = Camera.main;

        public void Show(Vector3 worldPosition, string value, Color color, bool big)
        {
            Popup popup = pool.Count > 0 ? pool.Pop() : Create();
            popup.rect.gameObject.SetActive(true);
            popup.world = worldPosition + new Vector3(Random.Range(-0.3f, 0.3f), 0f, 0f);
            popup.age = 0f;
            popup.color = color;
            popup.text.text = value;
            popup.text.fontSize = big ? Mathf.RoundToInt(fontSize * 1.35f) : fontSize;
            active.Add(popup);
            Place(popup);
        }

        private void LateUpdate()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Popup p = active[i];
                p.age += Time.deltaTime;
                if (p.age >= lifetime)
                {
                    p.rect.gameObject.SetActive(false);
                    active.RemoveAt(i);
                    pool.Push(p);
                    continue;
                }
                Place(p);
            }
        }

        private void Place(Popup p)
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            float t = p.age / lifetime;
            Vector3 screen = cam.WorldToScreenPoint(p.world);
            // Overlay 캔버스에서는 position이 화면 픽셀 좌표와 같다
            p.rect.position = screen + Vector3.up * riseDistance * t * transform.lossyScale.y;
            Color c = p.color;
            c.a = 1f - t * t;
            p.text.color = c;
        }

        private Popup Create()
        {
            GameObject go = new GameObject("Popup", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(transform, false);
            Text text = go.GetComponent<Text>();
            text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            go.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(300f, 60f);
            return new Popup { rect = rect, text = text };
        }
    }
}
