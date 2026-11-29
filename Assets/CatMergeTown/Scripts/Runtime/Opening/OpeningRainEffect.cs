using System.Collections.Generic;
using CatMergeTown.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Opening
{
    /// <summary>
    /// 오프닝 비 (T-083). UI 위에 그리는 빗줄기 파티클 — 화면 캔버스(Screen Space Overlay)에서도 보이도록
    /// ParticleSystem 대신 가는 Image 여러 개를 코드로 움직인다 (T-026 FxBurstPlayer 와 같은 UI 이미지 방식).
    /// - 담는 영역(container, 오프닝 전체 화면)을 빈틈없이 덮도록 빗줄기를 흩뿌리고, 화면 아래로 나가면 위에서 다시 떨어진다.
    /// - 수·속도·길이·굵기·기울기·색은 OpeningScript.Playback 에서 읽는다.
    /// - 시간은 Tick 으로 흘린다 (OpeningView 가 실제 시간으로, 테스트는 직접). 탭·드래그를 막지 않는다.
    /// </summary>
    public sealed class OpeningRainEffect
    {
        /// <summary>영역 크기를 아직 모를 때(에디터 테스트 등) 쓰는 기준 화면 (UI 시안 1080x1920).</summary>
        public static readonly Vector2 ReferenceSize = new Vector2(1080f, 1920f);

        private sealed class Drop
        {
            public RectTransform Rt;
            public Vector2 Pos01;   // 영역 안 위치 (0~1, 왼쪽 아래 기준)
            public float Speed;     // 속도 배율
        }

        private readonly OpeningScript.Playback _settings;
        private readonly List<Drop> _drops = new List<Drop>();
        private readonly System.Random _rng;

        public RectTransform Root { get; }

        public int DropCount => _drops.Count;

        public bool IsVisible => Root != null && Root.gameObject.activeSelf;

        public OpeningRainEffect(RectTransform container, OpeningScript.Playback settings, int seed = 8301)
        {
            _settings = settings ?? new OpeningScript.Playback();
            _rng = new System.Random(seed);

            var go = new GameObject("Rain", typeof(RectTransform));
            go.layer = container.gameObject.layer;
            Root = (RectTransform)go.transform;
            Root.SetParent(container, false);
            Root.anchorMin = Vector2.zero;
            Root.anchorMax = Vector2.one;
            Root.offsetMin = Root.offsetMax = Vector2.zero;
            Root.pivot = new Vector2(0.5f, 0.5f);

            int count = Mathf.Max(0, _settings.rainDropCount);
            for (int i = 0; i < count; i++)
            {
                var dropGo = new GameObject("Drop", typeof(RectTransform));
                dropGo.layer = go.layer;
                var rt = (RectTransform)dropGo.transform;
                rt.SetParent(Root, false);
                rt.anchorMin = rt.anchorMax = Vector2.zero; // 왼쪽 아래 기준 px 위치
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(_settings.rainDropWidth, _settings.rainDropLength);
                rt.localEulerAngles = new Vector3(0f, 0f, _settings.rainAngleDeg);
                var img = CmtImage.CreateSolidImage(dropGo, _settings.rainColor); // 빗줄기 단색 (예외 목록: Rain/Drop)
                img.raycastTarget = false;

                // 처음부터 화면 전체에 고르게 흩어 둔다 (세로를 count 칸으로 나눠 칸마다 1개 → 위아래 빈 곳 없음).
                float y = count > 0 ? (i + (float)_rng.NextDouble()) / count : 0f;
                var drop = new Drop { Rt = rt, Pos01 = new Vector2(Rand01(), y), Speed = 0.8f + 0.4f * Rand01() };
                _drops.Add(drop);
            }
            Layout();
            Root.gameObject.SetActive(false);
        }

        private float Rand01() => (float)_rng.NextDouble();

        public void SetVisible(bool visible)
        {
            if (Root != null && Root.gameObject.activeSelf != visible) Root.gameObject.SetActive(visible);
        }

        /// <summary>담는 영역 크기 (px). 아직 레이아웃 전(0)이면 기준 화면 크기.</summary>
        public Vector2 AreaSize
        {
            get
            {
                var size = Root != null ? Root.rect.size : Vector2.zero;
                return size.x > 1f && size.y > 1f ? size : ReferenceSize;
            }
        }

        /// <summary>빗줄기를 흐른 시간만큼 떨어뜨린다. 꺼져 있으면 움직이지 않는다.</summary>
        public void Tick(float deltaSec)
        {
            if (!IsVisible || _drops.Count == 0) return;
            var size = AreaSize;
            float dt = Mathf.Max(0f, deltaSec);
            float rad = _settings.rainAngleDeg * Mathf.Deg2Rad;
            // 기울기(z 회전 +) 방향으로 떨어진다: 위쪽 끝이 왼쪽으로 기울면 아래로 갈수록 오른쪽.
            var dir = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad));
            float margin = _settings.rainDropLength / size.y;
            foreach (var d in _drops)
            {
                float step = _settings.rainSpeed * d.Speed * dt;
                d.Pos01 += new Vector2(dir.x * step / size.x, dir.y * step / size.y);
                if (d.Pos01.y < -margin)
                {
                    d.Pos01.y += 1f + 2f * margin;
                    d.Pos01.x = Rand01();
                }
                if (d.Pos01.x < 0f) d.Pos01.x += 1f;
                else if (d.Pos01.x > 1f) d.Pos01.x -= 1f;
            }
            Layout();
        }

        private void Layout()
        {
            var size = AreaSize;
            foreach (var d in _drops)
                if (d.Rt != null) d.Rt.anchoredPosition = new Vector2(d.Pos01.x * size.x, d.Pos01.y * size.y);
        }

        /// <summary>빗줄기가 덮는 범위 (영역 비율 0~1 의 최소·최대, 테스트·디버그용).</summary>
        public Rect CoverageBounds01()
        {
            if (_drops.Count == 0) return Rect.zero;
            float minX = 1f, minY = 1f, maxX = 0f, maxY = 0f;
            foreach (var d in _drops)
            {
                minX = Mathf.Min(minX, d.Pos01.x);
                minY = Mathf.Min(minY, d.Pos01.y);
                maxX = Mathf.Max(maxX, d.Pos01.x);
                maxY = Mathf.Max(maxY, d.Pos01.y);
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }
    }
}
