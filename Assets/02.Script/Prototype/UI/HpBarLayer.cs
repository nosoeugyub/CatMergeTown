using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace IdleRpg
{
    /// <summary>유닛 머리 위 HP바. Overlay 캔버스에서 월드 좌표를 따라가며 풀링한다. 보스는 상단 보스바를 쓰므로 제외.</summary>
    public sealed class HpBarLayer : MonoBehaviour
    {
        [SerializeField] private Sprite sprite;
        [SerializeField] private Vector2 size = new Vector2(90f, 12f);

        private sealed class Bar
        {
            public CombatUnit unit;
            public RectTransform root;
            public Image fill;
            public Image shield;
        }

        private readonly List<Bar> bars = new List<Bar>();
        private readonly Stack<Bar> pool = new Stack<Bar>();
        private Camera cam;

        public void SetSprite(Sprite value) => sprite = value;

        private void Awake() => cam = Camera.main;

        public void Track(CombatUnit unit)
        {
            if (unit.IsBoss) return;
            Bar bar = pool.Count > 0 ? pool.Pop() : Create();
            bar.unit = unit;
            bar.fill.color = unit.Team == Team.Hero ? new Color(0.35f, 0.85f, 0.35f) : new Color(0.9f, 0.25f, 0.2f);
            bar.root.gameObject.SetActive(true);
            bars.Add(bar);
        }

        private void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            for (int i = bars.Count - 1; i >= 0; i--)
            {
                Bar bar = bars[i];
                if (bar.unit == null)
                {
                    bar.root.gameObject.SetActive(false);
                    bars.RemoveAt(i);
                    pool.Push(bar);
                    continue;
                }
                bool visible = bar.unit.IsAlive && bar.unit.gameObject.activeInHierarchy;
                bar.root.gameObject.SetActive(visible);
                if (!visible) continue;
                bar.root.position = cam.WorldToScreenPoint(bar.unit.HeadPoint);
                bar.fill.fillAmount = bar.unit.Hp / bar.unit.MaxHp;
                bar.shield.fillAmount = Mathf.Clamp01(bar.unit.Shield / bar.unit.MaxHp);
            }
        }

        private Bar Create()
        {
            RectTransform root = NewImage("HpBar", transform, new Color(0f, 0f, 0f, 0.7f)).rectTransform;
            root.sizeDelta = size;
            Image fill = NewImage("Fill", root, Color.green);
            Stretch(fill.rectTransform, 2f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            Image shield = NewImage("Shield", root, new Color(0.7f, 0.85f, 1f, 0.85f));
            Stretch(shield.rectTransform, 2f);
            shield.type = Image.Type.Filled;
            shield.fillMethod = Image.FillMethod.Horizontal;
            shield.fillAmount = 0f;
            return new Bar { root = root, fill = fill, shield = shield };
        }

        private Image NewImage(string name, Transform parent, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
