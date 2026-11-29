using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Audio
{
    /// <summary>
    /// UI 위에 짧은 그림 이펙트(팝·반짝임·하트 등)를 띄웠다가 사라지게 한다 (T-026, ART-13 이펙트).
    /// 크기는 시작→끝 배율로 커지고, 투명도는 1→0 으로 줄며, 설정한 만큼 돈다. 길이가 끝나면 오브젝트를 지운다.
    /// 시간은 Tick 으로 흘린다 (디렉터가 실제 시간으로, 테스트는 직접).
    /// </summary>
    public sealed class FxBurstPlayer
    {
        public sealed class Burst
        {
            public FxEvent Event;
            public RectTransform Root;
            public readonly List<Image> Images = new List<Image>();
            public AudioFxConfig.FxEntry Entry;
            public float Elapsed;

            public bool IsFinished => Entry == null || Elapsed >= Entry.durationSec;
        }

        private readonly List<Burst> _active = new List<Burst>();

        public IReadOnlyList<Burst> Active => _active;

        /// <summary>지금까지 띄운 횟수 (이벤트별, 테스트용).</summary>
        private readonly Dictionary<FxEvent, int> _counts = new Dictionary<FxEvent, int>();

        public int SpawnCount(FxEvent evt) => _counts.TryGetValue(evt, out var n) ? n : 0;

        /// <summary>
        /// parent 안(가운데 원점 기준 anchoredPosition)에 이펙트를 띄운다. 그림이 하나도 없으면 null.
        /// baseSize × entry.sizeScale 이 한 변 크기다.
        /// </summary>
        public Burst Spawn(AudioFxConfig.FxEntry entry, RectTransform parent, Vector2 anchoredPosition, float baseSize)
        {
            if (entry == null || parent == null || entry.sprites == null) return null;
            bool any = false;
            foreach (var s in entry.sprites)
                if (s != null) any = true;
            if (!any) return null;

            var go = new GameObject($"Fx_{entry.evt}", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var root = (RectTransform)go.transform;
            root.SetParent(parent, false);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            float size = Mathf.Max(1f, baseSize * entry.sizeScale);
            root.sizeDelta = new Vector2(size, size);
            root.anchoredPosition = anchoredPosition;
            root.SetAsLastSibling();

            var burst = new Burst { Event = entry.evt, Root = root, Entry = entry };
            foreach (var sprite in entry.sprites)
            {
                if (sprite == null) continue;
                var imgGo = new GameObject(sprite.name, typeof(RectTransform), typeof(Image));
                imgGo.layer = go.layer;
                var rt = (RectTransform)imgGo.transform;
                rt.SetParent(root, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                var img = imgGo.GetComponent<Image>();
                img.sprite = sprite;
                img.preserveAspect = true;
                img.raycastTarget = false; // 이펙트가 탭·드래그를 막지 않는다
                img.color = entry.tint;
                burst.Images.Add(img);
            }
            _active.Add(burst);
            _counts[entry.evt] = SpawnCount(entry.evt) + 1;
            Apply(burst);
            if (entry.durationSec <= 0f) Tick(0f);
            return burst;
        }

        public void Tick(float deltaSec)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var b = _active[i];
                if (b.Root == null)
                {
                    _active.RemoveAt(i);
                    continue;
                }
                b.Elapsed += Mathf.Max(0f, deltaSec);
                if (b.IsFinished)
                {
                    DestroySafe(b.Root.gameObject);
                    _active.RemoveAt(i);
                    continue;
                }
                Apply(b);
            }
        }

        public void Clear()
        {
            foreach (var b in _active)
                if (b.Root != null) DestroySafe(b.Root.gameObject);
            _active.Clear();
        }

        private static void Apply(Burst b)
        {
            var e = b.Entry;
            float t = e.durationSec > 0f ? Mathf.Clamp01(b.Elapsed / e.durationSec) : 1f;
            float ease = 1f - (1f - t) * (1f - t); // 빠르게 커졌다가 느려짐
            float scale = Mathf.Lerp(e.startScale, e.endScale, ease);
            b.Root.localScale = new Vector3(scale, scale, 1f);
            b.Root.localEulerAngles = new Vector3(0f, 0f, -e.spinDeg * t);
            foreach (var img in b.Images)
            {
                if (img == null) continue;
                var c = e.tint;
                c.a *= 1f - t;
                img.color = c;
            }
        }

        private static void DestroySafe(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
