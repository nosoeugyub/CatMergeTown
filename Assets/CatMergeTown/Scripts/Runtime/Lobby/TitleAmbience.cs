using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Lobby
{
    /// <summary>
    /// 12-08 피드백 "첫 화면이 굳어 있어 심심하다" → 타이틀 그림 위에 움직임을 얹는다 (그림 한 장이라 부분을 따로 움직일 수 없어서):
    /// - 그림 전체가 아주 천천히 숨쉬듯 확대·이동 (켄 번스)
    /// - 하늘에 반투명 구름이 천천히 흘러간다 (화면 밖으로 나가면 반대쪽에서 다시)
    /// - 오른쪽 위 햇살 빛줄기가 천천히 돈다
    /// - 작은 빛 알갱이가 둥실 떠오른다
    /// 구름·배·로고를 따로 움직이려면 그림을 층으로 나눈 아트가 필요하다 (그 전까지는 이 연출).
    /// </summary>
    public sealed class TitleAmbience : MonoBehaviour
    {
        public const string CloudName = "AmbienceCloud", MoteName = "AmbienceMote", SunName = "AmbienceSun";

        private RectTransform _art;
        private RectTransform _sun;
        private readonly List<(RectTransform rt, float speed, float y)> _clouds = new List<(RectTransform, float, float)>();
        private readonly List<(RectTransform rt, float phase, float x, float speed)> _motes = new List<(RectTransform, float, float, float)>();
        private RectTransform _area;

        /// <summary>area = 화면 전체(배경), art = 타이틀 그림(없으면 null).</summary>
        public void Build(RectTransform area, RectTransform art)
        {
            _area = area;
            _art = art;
            _sun = AdUi.Rect(SunName, area, new Vector2(0.92f, 0.95f), new Vector2(0.92f, 0.95f));
            _sun.sizeDelta = new Vector2(1100f, 1100f);
            var sun = CmtImage.CreateIconImage(_sun, UiFx.RaysSprite(), Color.clear);
            sun.color = new Color(1f, 0.95f, 0.75f, 0.28f);
            sun.raycastTarget = false;

            var cloud = CloudSprite();
            float[] ys = { 0.9f, 0.82f, 0.95f };
            float[] speeds = { 18f, 11f, 25f };
            for (int i = 0; i < ys.Length; i++)
            {
                var rt = AdUi.Rect(CloudName, area, new Vector2(0f, ys[i]), new Vector2(0f, ys[i]));
                rt.sizeDelta = new Vector2(360f + 80f * i, 160f + 30f * i);
                rt.anchoredPosition = new Vector2(250f + 380f * i, 0f);
                var img = CmtImage.CreateIconImage(rt, cloud, Color.clear);
                img.color = new Color(1f, 1f, 1f, 0.55f - 0.1f * i);
                img.raycastTarget = false;
                _clouds.Add((rt, speeds[i], ys[i]));
            }

            var dot = UiFx.DotSprite();
            for (int i = 0; i < 12; i++)
            {
                float x = (i + 0.5f) / 12f;
                var rt = AdUi.Rect(MoteName, area, new Vector2(x, 0f), new Vector2(x, 0f));
                rt.sizeDelta = new Vector2(26f, 26f);
                var img = CmtImage.CreateIconImage(rt, dot, Color.clear);
                img.color = new Color(1f, 0.95f, 0.7f, 0.8f);
                img.raycastTarget = false;
                _motes.Add((rt, i * 0.613f % 1f, x, 0.05f + 0.03f * (i % 3)));
            }
        }

        private void Update()
        {
            if (_area == null) return;
            float t = Time.unscaledTime;
            if (_art != null)
            {
                float s = 1.03f + 0.025f * Mathf.Sin(t * 0.25f);
                _art.localScale = new Vector3(s, s, 1f);
                _art.anchoredPosition = new Vector2(Mathf.Sin(t * 0.17f) * 12f, Mathf.Sin(t * 0.21f) * 8f);
            }
            if (_sun != null) _sun.localEulerAngles = new Vector3(0f, 0f, -t * 6f);
            float w = _area.rect.width;
            foreach (var (rt, speed, _) in _clouds)
            {
                var p = rt.anchoredPosition;
                p.x += speed * Time.unscaledDeltaTime;
                if (p.x - rt.sizeDelta.x * 0.5f > w) p.x = -rt.sizeDelta.x * 0.5f;
                rt.anchoredPosition = p;
            }
            float h = _area.rect.height;
            foreach (var (rt, phase, x, speed) in _motes)
            {
                float k = Mathf.Repeat(phase + t * speed, 1f); // 0 아래 → 1 위
                rt.anchoredPosition = new Vector2(Mathf.Sin(t * 0.8f + phase * 10f) * 30f, h * (0.05f + 0.7f * k));
                var img = rt.GetComponent<Image>();
                if (img != null) { var c = img.color; c.a = 0.8f * Mathf.Sin(k * Mathf.PI); img.color = c; }
            }
        }

        private static Sprite _cloud;

        /// <summary>부드러운 구름 (겹친 원 몇 개 + 흐린 가장자리, 흰색).</summary>
        public static Sprite CloudSprite()
        {
            if (_cloud != null) return _cloud;
            const int w = 256, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "Title_Cloud" };
            var blobs = new[] { new Vector3(0.28f, 0.42f, 0.26f), new Vector3(0.5f, 0.55f, 0.34f), new Vector3(0.72f, 0.42f, 0.25f), new Vector3(0.5f, 0.35f, 0.3f) };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1), v = y / (float)(h - 1);
                float a = 0f;
                foreach (var b in blobs)
                {
                    float dx = (u - b.x) / b.z, dy = (v - b.y) / (b.z * 2f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    a = Mathf.Max(a, Mathf.Clamp01((1f - d) * 3f));
                }
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            _cloud = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            _cloud.name = "Title_Cloud";
            return _cloud;
        }
    }
}
