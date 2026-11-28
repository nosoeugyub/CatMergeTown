using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace IdleRpg
{
    /// <summary>임시 투사체 연출(화살/마법구). 진짜 이펙트(Hovl Studio 등)로 교체 예정.</summary>
    public static class ArrowFx
    {
        private static Sprite arrowSprite;
        private static Sprite orbSprite;

        public static IEnumerator Fly(Vector3 from, Vector3 to, float duration, Color color, bool orb)
        {
            GameObject shot = new GameObject(orb ? "Orb (2D)" : "Arrow (2D)");
            SpriteRenderer renderer = shot.AddComponent<SpriteRenderer>();
            renderer.sprite = orb ? GetOrbSprite() : GetArrowSprite();
            renderer.color = color;
            renderer.sortingOrder = 50;
            shot.transform.localScale = orb ? Vector3.one * 0.32f : new Vector3(0.65f, 0.16f, 1f);
            shot.transform.position = new Vector3(from.x, from.y, -0.2f);
            // 쏜 유닛이 비행 중 파괴되면 코루틴이 끊기므로 안전하게 자동 삭제도 걸어둔다
            Object.Destroy(shot, duration + 0.5f);

            float arc = orb ? 0.2f : 0.6f;
            float t = 0f;
            Vector3 prev = from;
            while (t < 1f)
            {
                t += Time.deltaTime / Mathf.Max(0.01f, duration);
                Vector3 pos = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * arc;
                shot.transform.position = pos;
                Vector3 direction = pos - prev;
                if (direction.sqrMagnitude > 0.0001f)
                    shot.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                prev = pos;
                yield return null;
            }
            if (shot != null) Object.Destroy(shot);
        }

        private static Sprite GetArrowSprite()
        {
            if (arrowSprite != null) return arrowSprite;
            Texture2D tex = new Texture2D(24, 12, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[24 * 12];
            for (int y = 0; y < 12; y++)
                for (int x = 0; x < 24; x++)
                {
                    bool shaft = x < 18 && y >= 5 && y <= 6;
                    bool head = x >= 14 && x < 24 && Mathf.Abs(y - 5.5f) <= (23 - x) * 0.55f;
                    pixels[y * 24 + x] = shaft || head ? Color.white : new Color(1f, 1f, 1f, 0f);
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            arrowSprite = Sprite.Create(tex, new Rect(0, 0, 24, 12), new Vector2(0.5f, 0.5f), 24f);
            return arrowSprite;
        }

        private static Sprite GetOrbSprite()
        {
            if (orbSprite != null) return orbSprite;
            const int size = 24;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(11.5f, 11.5f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(12f - d)));
                }
            tex.Apply();
            orbSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return orbSprite;
        }
    }
}
