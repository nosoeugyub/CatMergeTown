using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 그래픽 장치 없이(-batchmode -nographics, 봇 검증) UI 를 CPU 로 그리는 간이 렌더러 (T-049 스크린샷용).
    /// - 그리는 것: Image(Simple·Sliced·Filled 가로/세로·Preserve Aspect·색), RawImage, TextMeshProUGUI(글리프 SDF).
    /// - 순서: 덮어쓰는 정렬 순서(Canvas.overrideSorting) → 계층 순서. CanvasGroup 알파, RectMask2D·Mask 사각형 자르기 반영.
    /// - 근사: 회전은 무시(외곽 사각형), 머티리얼·외곽선·파티클은 그리지 않는다. 안티에일리어싱 없음(최근접 표본).
    ///   레이아웃(위치·크기·잘림·겹침)과 "배경이 화면을 다 덮는가" 를 보기 위한 그림이다.
    /// 텍스처를 읽을 수 없으면(내장 리소스 등) 그 사각형을 색(Image.color)으로 채우고 Warnings 에 남긴다.
    /// </summary>
    public static class LayoutSoftwareRenderer
    {
        private sealed class Pixels
        {
            public Color32[] Data;
            public int W, H;
            public float SX, SY; // 읽은 그림 픽셀 / 임포트된 텍스처 픽셀
        }

        private static readonly Dictionary<Texture, Pixels> SpriteCache = new Dictionary<Texture, Pixels>();
        private static readonly Dictionary<Texture, Pixels> AtlasCache = new Dictionary<Texture, Pixels>();

        /// <summary>대체 그리기를 한 텍스처 등 (중복 없이).</summary>
        public static readonly List<string> Warnings = new List<string>();

        public static void ClearCache()
        {
            SpriteCache.Clear();
            AtlasCache.Clear();
            Warnings.Clear();
        }

        private sealed class Ctx
        {
            public Color32[] Buf;
            public int W, H;
            public float KX, KY; // 캔버스 단위 → 픽셀
            public Rect Full;
            public RectTransform Root;
        }

        /// <summary>canvas(왼쪽 아래 원점, 월드 = 캔버스 단위) 를 w×h 픽셀로 그린다. 결과는 아래 줄부터 (Texture2D 와 같은 순서).</summary>
        public static Color32[] Render(RectTransform canvas, Vector2 canvasSize, int w, int h, Color32 background)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(canvas);
            Canvas.ForceUpdateCanvases();
            AtlasCache.Clear(); // 동적 폰트 아틀라스는 글자가 늘 때마다 바뀐다

            var c = new Ctx
            {
                Buf = new Color32[w * h],
                W = w,
                H = h,
                KX = w / canvasSize.x,
                KY = h / canvasSize.y,
                Full = new Rect(Vector2.zero, canvasSize),
                Root = canvas,
            };
            for (int i = 0; i < c.Buf.Length; i++) c.Buf[i] = background;

            var graphics = canvas.GetComponentsInChildren<Graphic>(false)
                .Select((g, i) => (g, i))
                .OrderBy(x => SortKey(x.g, canvas))
                .ThenBy(x => x.i)
                .Select(x => x.g);
            foreach (var g in graphics)
            {
                try
                {
                    Draw(g, c);
                }
                catch (Exception e)
                {
                    Warn($"{Path(g.transform)} 그리기 실패: {e.Message}");
                }
            }
            return c.Buf;
        }

        public static void SavePng(Color32[] pixels, int w, int h, string path)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                tex.SetPixels32(pixels);
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        // ───────── 순서·알파·자르기 ─────────

        private static int SortKey(Graphic g, RectTransform root)
        {
            for (var t = g.transform; t != null && t != root.parent; t = t.parent)
            {
                var cv = t.GetComponent<Canvas>();
                if (cv != null && cv.enabled && cv.overrideSorting && t != root) return cv.sortingOrder;
            }
            return 0;
        }

        private static float GroupAlpha(Transform from)
        {
            float a = 1f;
            for (var t = from; t != null; t = t.parent)
                foreach (var cg in t.GetComponents<CanvasGroup>())
                {
                    if (!cg.enabled) continue;
                    a *= cg.alpha;
                    if (cg.ignoreParentGroups) return a;
                }
            return a;
        }

        private static Rect ClipRect(Transform from, Ctx c)
        {
            var clip = c.Full;
            for (var t = from; t != null && t != c.Root; t = t.parent)
            {
                bool clips = false;
                var rm = t.GetComponent<RectMask2D>();
                if (rm != null && rm.enabled) clips = true;
                var m = t.GetComponent<Mask>();
                if (m != null && m.enabled && t != from) clips = true;
                if (clips) clip = Intersect(clip, WorldRect((RectTransform)t));
            }
            return clip;
        }

        private static Rect Intersect(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Max(a.xMin, b.xMin), Mathf.Max(a.yMin, b.yMin), Mathf.Min(a.xMax, b.xMax), Mathf.Min(a.yMax, b.yMax));

        private static readonly Vector3[] Corners = new Vector3[4];

        private static Rect WorldRect(RectTransform rt)
        {
            rt.GetWorldCorners(Corners);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var p in Corners)
            {
                x0 = Mathf.Min(x0, p.x);
                y0 = Mathf.Min(y0, p.y);
                x1 = Mathf.Max(x1, p.x);
                y1 = Mathf.Max(y1, p.y);
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        // ───────── 그래픽 종류별 ─────────

        private static void Draw(Graphic g, Ctx c)
        {
            if (!g.isActiveAndEnabled || g.canvasRenderer.cull) return;
            var mask = g.GetComponent<Mask>();
            if (mask != null && mask.enabled && !mask.showMaskGraphic) return;
            float alpha = GroupAlpha(g.transform) * g.canvasRenderer.GetAlpha();
            if (alpha <= 0.002f) return;
            var clip = ClipRect(g.transform, c);
            if (clip.width <= 0 || clip.height <= 0) return;

            switch (g)
            {
                case TMP_SubMeshUI _:
                    return; // 대체 폰트 글자는 부모 TextMeshProUGUI 의 characterInfo 로 함께 그린다
                case TextMeshProUGUI text:
                    DrawText(text, alpha, clip, c);
                    return;
                case Image img:
                    DrawImage(img, alpha, clip, c);
                    return;
                case RawImage raw:
                    DrawRaw(raw, alpha, clip, c);
                    return;
            }
        }

        private static void DrawImage(Image img, float alpha, Rect clip, Ctx c)
        {
            var r = WorldRect(img.rectTransform);
            var tint = img.color;
            tint.a *= alpha;
            var sprite = img.overrideSprite;
            if (sprite == null)
            {
                Blit(c, r, clip, null, default, Vector4.zero, Vector4.zero, tint, true);
                return;
            }

            var px = LoadSprite(sprite.texture);
            if (px == null)
            {
                Warn($"텍스처를 읽지 못해 색으로 채움: {AssetDatabase.GetAssetPath(sprite.texture)} ({Path(img.transform)})");
                Blit(c, r, clip, null, default, Vector4.zero, Vector4.zero, tint, true);
                return;
            }

            var sr = sprite.rect;
            var src = new Rect(sr.x * px.SX, sr.y * px.SY, sr.width * px.SX, sr.height * px.SY);
            var sb = sprite.border; // L, B, R, T (텍스처 픽셀)
            var srcBorder = new Vector4(sb.x * px.SX, sb.y * px.SY, sb.z * px.SX, sb.w * px.SY);

            if (img.type == Image.Type.Sliced && sb.sqrMagnitude > 0f)
            {
                float ppu = Mathf.Max(0.0001f, img.pixelsPerUnit * img.pixelsPerUnitMultiplier);
                var db = sb / ppu;
                for (int axis = 0; axis < 2; axis++)
                {
                    float size = axis == 0 ? r.width : r.height;
                    float sum = db[axis] + db[axis + 2];
                    if (sum > size && sum > 0f)
                    {
                        float k = size / sum;
                        db[axis] *= k;
                        db[axis + 2] *= k;
                    }
                }
                Blit(c, r, clip, px, src, db, srcBorder, tint, img.fillCenter);
                return;
            }

            if (img.preserveAspect && (img.type == Image.Type.Simple || img.type == Image.Type.Filled) && sr.height > 0 && r.height > 0)
            {
                float spriteRatio = sr.width / sr.height, rectRatio = r.width / r.height;
                var pivot = img.rectTransform.pivot;
                if (spriteRatio > rectRatio)
                {
                    float old = r.height;
                    r.height = r.width / spriteRatio;
                    r.y += (old - r.height) * pivot.y;
                }
                else
                {
                    float old = r.width;
                    r.width = r.height * spriteRatio;
                    r.x += (old - r.width) * pivot.x;
                }
            }

            if (img.type == Image.Type.Filled)
            {
                float f = Mathf.Clamp01(img.fillAmount);
                if (img.fillMethod == Image.FillMethod.Horizontal)
                {
                    bool fromRight = img.fillOrigin == 1;
                    float dw = r.width * (1 - f), sw = src.width * (1 - f);
                    r.width -= dw;
                    src.width -= sw;
                    if (fromRight)
                    {
                        r.x += dw;
                        src.x += sw;
                    }
                }
                else if (img.fillMethod == Image.FillMethod.Vertical)
                {
                    bool fromTop = img.fillOrigin == 1;
                    float dh = r.height * (1 - f), sh = src.height * (1 - f);
                    r.height -= dh;
                    src.height -= sh;
                    if (fromTop)
                    {
                        r.y += dh;
                        src.y += sh;
                    }
                }
                // 원형 채우기는 다 찬 모습으로 그린다 (근사)
            }

            Blit(c, r, clip, px, src, Vector4.zero, Vector4.zero, tint, true);
        }

        private static void DrawRaw(RawImage raw, float alpha, Rect clip, Ctx c)
        {
            var r = WorldRect(raw.rectTransform);
            var tint = raw.color;
            tint.a *= alpha;
            var px = raw.texture != null ? LoadSprite(raw.texture) : null;
            if (px == null)
            {
                if (raw.texture != null) Warn($"텍스처를 읽지 못해 색으로 채움: {raw.texture.name} ({Path(raw.transform)})");
                Blit(c, r, clip, null, default, Vector4.zero, Vector4.zero, tint, true);
                return;
            }
            var uv = raw.uvRect;
            var src = new Rect(uv.x * px.W, uv.y * px.H, uv.width * px.W, uv.height * px.H);
            Blit(c, r, clip, px, src, Vector4.zero, Vector4.zero, tint, true);
        }

        private static void DrawText(TextMeshProUGUI text, float alpha, Rect clip, Ctx c)
        {
            text.ForceMeshUpdate(true);
            var info = text.textInfo;
            if (info == null) return;
            var rt = text.rectTransform;
            for (int i = 0; i < info.characterCount && i < info.characterInfo.Length; i++)
            {
                var ch = info.characterInfo[i];
                if (!ch.isVisible || ch.elementType != TMP_TextElementType.Character) continue;
                var fa = ch.fontAsset;
                var glyph = ch.textElement != null ? ch.textElement.glyph : null;
                if (fa == null || glyph == null) continue;

                Vector3 bl = rt.TransformPoint(ch.vertex_BL.position), tr = rt.TransformPoint(ch.vertex_TR.position);
                var q = Rect.MinMaxRect(Mathf.Min(bl.x, tr.x), Mathf.Min(bl.y, tr.y), Mathf.Max(bl.x, tr.x), Mathf.Max(bl.y, tr.y));
                Color32 cc = ch.color;
                var tint = new Color(cc.r / 255f, cc.g / 255f, cc.b / 255f, cc.a / 255f * alpha);

                var atlases = fa.atlasTextures;
                var atlas = atlases != null && glyph.atlasIndex >= 0 && glyph.atlasIndex < atlases.Length ? atlases[glyph.atlasIndex] : null;
                var px = atlas != null ? LoadAtlas(atlas) : null;
                if (px == null)
                {
                    tint.a *= 0.35f; // 글리프를 못 읽으면 글자 상자만 옅게
                    Blit(c, q, clip, null, default, Vector4.zero, Vector4.zero, tint, true);
                    continue;
                }

                // 사각형(패딩 포함)에 맞는 아틀라스 영역: 글리프 사각형 + 패딩 (패딩 = 사각형 크기 / 글자 배율 - 글리프 크기)
                float localW = Mathf.Abs(ch.vertex_TR.position.x - ch.vertex_BL.position.x);
                float localH = Mathf.Abs(ch.vertex_TR.position.y - ch.vertex_BL.position.y);
                float padX = 0f, padY = 0f;
                if (ch.scale > 0f)
                {
                    padX = Mathf.Clamp((localW / ch.scale - glyph.metrics.width) * 0.5f, 0f, 64f);
                    padY = Mathf.Clamp((localH / ch.scale - glyph.metrics.height) * 0.5f, 0f, 64f);
                }
                var gr = glyph.glyphRect;
                var src = new Rect(gr.x - padX, gr.y - padY, gr.width + 2 * padX, gr.height + 2 * padY);
                float screenPerAtlas = src.width > 0 ? q.width * c.KX / src.width : 1f;
                float sharp = Mathf.Max(1f, 2f * Mathf.Max(1, fa.atlasPadding) * screenPerAtlas);
                BlitSdf(c, q, clip, px, src, tint, sharp);
            }
        }

        // ───────── 텍스처 읽기 ─────────

        private static Pixels LoadSprite(Texture tex)
        {
            if (tex == null) return null;
            if (SpriteCache.TryGetValue(tex, out var cached)) return cached;
            Pixels result = null;
            if (tex is Texture2D t2 && t2.isReadable)
                result = FromTexture(t2, tex);
            else
            {
                string path = AssetDatabase.GetAssetPath(tex);
                string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
                if (!string.IsNullOrEmpty(path) && (ext == ".png" || ext == ".jpg" || ext == ".jpeg") && File.Exists(path))
                {
                    var tmp = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    try
                    {
                        if (tmp.LoadImage(File.ReadAllBytes(path), false)) result = FromTexture(tmp, tex);
                    }
                    finally
                    {
                        Object.DestroyImmediate(tmp);
                    }
                }
            }
            SpriteCache[tex] = result;
            return result;
        }

        private static Pixels LoadAtlas(Texture2D atlas)
        {
            if (AtlasCache.TryGetValue(atlas, out var cached)) return cached;
            Pixels result = null;
            try
            {
                if (atlas.isReadable) result = FromTexture(atlas, atlas);
            }
            catch (Exception e)
            {
                Warn($"폰트 아틀라스를 읽지 못함: {atlas.name} ({e.Message})");
            }
            if (result == null) Warn($"폰트 아틀라스를 읽지 못해 글자 상자로 그림: {atlas.name}");
            AtlasCache[atlas] = result;
            return result;
        }

        private static Pixels FromTexture(Texture2D readable, Texture imported) => new Pixels
        {
            Data = readable.GetPixels32(),
            W = readable.width,
            H = readable.height,
            SX = imported.width > 0 ? (float)readable.width / imported.width : 1f,
            SY = imported.height > 0 ? (float)readable.height / imported.height : 1f,
        };

        // ───────── 래스터 ─────────

        /// <summary>d(목적 좌표)를 원본 좌표로 (9-slice: 양 끝 테두리는 그대로, 가운데는 늘인다).</summary>
        private static float MapAxis(float d, float d0, float d1, float bd0, float bd1, float s0, float s1, float bs0, float bs1)
        {
            if (bd0 > 0f && d < d0 + bd0) return s0 + (d - d0) / bd0 * bs0;
            if (bd1 > 0f && d > d1 - bd1) return s1 - (d1 - d) / bd1 * bs1;
            float cd0 = d0 + bd0, cd1 = d1 - bd1, cs0 = s0 + bs0, cs1 = s1 - bs1;
            if (cd1 - cd0 <= 1e-4f) return (cs0 + cs1) * 0.5f;
            return cs0 + (d - cd0) / (cd1 - cd0) * (cs1 - cs0);
        }

        private static bool PixelRange(Ctx c, Rect r, Rect clip, out int x0, out int y0, out int x1, out int y1)
        {
            var a = Intersect(r, clip);
            // 픽셀 중심이 [min, max) 안이면 그린다
            x0 = Mathf.Max(0, Mathf.CeilToInt(a.xMin * c.KX - 0.5f));
            x1 = Mathf.Min(c.W - 1, Mathf.CeilToInt(a.xMax * c.KX - 0.5f) - 1);
            y0 = Mathf.Max(0, Mathf.CeilToInt(a.yMin * c.KY - 0.5f));
            y1 = Mathf.Min(c.H - 1, Mathf.CeilToInt(a.yMax * c.KY - 0.5f) - 1);
            return x1 >= x0 && y1 >= y0 && r.width > 0 && r.height > 0;
        }

        /// <param name="db">목적 테두리 L,B,R,T (캔버스 단위)</param>
        /// <param name="sbd">원본 테두리 L,B,R,T (원본 픽셀)</param>
        private static void Blit(Ctx c, Rect r, Rect clip, Pixels px, Rect src, Vector4 db, Vector4 sbd, Color tint, bool fillCenter)
        {
            if (tint.a <= 0.002f) return;
            if (!PixelRange(c, r, clip, out int x0, out int y0, out int x1, out int y1)) return;
            int tr = Mathf.RoundToInt(Mathf.Clamp01(tint.r) * 255), tg = Mathf.RoundToInt(Mathf.Clamp01(tint.g) * 255);
            int tb = Mathf.RoundToInt(Mathf.Clamp01(tint.b) * 255), ta = Mathf.RoundToInt(Mathf.Clamp01(tint.a) * 255);

            int nx = x1 - x0 + 1;
            var col = new int[nx];
            var colCenter = new bool[nx];
            if (px != null)
                for (int i = 0; i < nx; i++)
                {
                    float d = (x0 + i + 0.5f) / c.KX;
                    float u = MapAxis(d, r.xMin, r.xMax, db.x, db.z, src.xMin, src.xMax, sbd.x, sbd.z);
                    col[i] = Mathf.Clamp((int)u, 0, px.W - 1);
                    colCenter[i] = d >= r.xMin + db.x && d <= r.xMax - db.z;
                }

            var buf = c.Buf;
            for (int y = y0; y <= y1; y++)
            {
                int row = y * c.W;
                int srow = 0;
                bool rowCenter = true;
                if (px != null)
                {
                    float d = (y + 0.5f) / c.KY;
                    float v = MapAxis(d, r.yMin, r.yMax, db.y, db.w, src.yMin, src.yMax, sbd.y, sbd.w);
                    srow = Mathf.Clamp((int)v, 0, px.H - 1) * px.W;
                    rowCenter = d >= r.yMin + db.y && d <= r.yMax - db.w;
                }
                for (int i = 0; i < nx; i++)
                {
                    int sr = 255, sg = 255, sb = 255, sa = 255;
                    if (px != null)
                    {
                        if (!fillCenter && rowCenter && colCenter[i]) continue;
                        var s = px.Data[srow + col[i]];
                        if (s.a == 0) continue;
                        sr = s.r;
                        sg = s.g;
                        sb = s.b;
                        sa = s.a;
                    }
                    BlendAt(buf, row + x0 + i, sr * tr / 255, sg * tg / 255, sb * tb / 255, sa * ta / 255);
                }
            }
        }

        private static void BlitSdf(Ctx c, Rect r, Rect clip, Pixels px, Rect src, Color tint, float sharp)
        {
            if (tint.a <= 0.002f) return;
            if (!PixelRange(c, r, clip, out int x0, out int y0, out int x1, out int y1)) return;
            int tr = Mathf.RoundToInt(Mathf.Clamp01(tint.r) * 255), tg = Mathf.RoundToInt(Mathf.Clamp01(tint.g) * 255);
            int tb = Mathf.RoundToInt(Mathf.Clamp01(tint.b) * 255);
            float ta = Mathf.Clamp01(tint.a);
            var buf = c.Buf;
            for (int y = y0; y <= y1; y++)
            {
                float v = src.yMin + ((y + 0.5f) / c.KY - r.yMin) / r.height * src.height;
                int sy = (int)v;
                if (sy < 0 || sy >= px.H) continue;
                for (int x = x0; x <= x1; x++)
                {
                    float u = src.xMin + ((x + 0.5f) / c.KX - r.xMin) / r.width * src.width;
                    int sx = (int)u;
                    if (sx < 0 || sx >= px.W) continue;
                    float dist = px.Data[sy * px.W + sx].a / 255f;
                    float cover = Mathf.Clamp01((dist - 0.5f) * sharp + 0.5f) * ta;
                    if (cover <= 0.004f) continue;
                    BlendAt(buf, y * c.W + x, tr, tg, tb, Mathf.RoundToInt(cover * 255));
                }
            }
        }

        private static void BlendAt(Color32[] buf, int i, int r, int g, int b, int a)
        {
            if (a <= 0) return;
            var d = buf[i];
            if (a >= 255)
            {
                buf[i] = new Color32((byte)r, (byte)g, (byte)b, 255);
                return;
            }
            int ia = 255 - a;
            buf[i] = new Color32((byte)((r * a + d.r * ia) / 255), (byte)((g * a + d.g * ia) / 255), (byte)((b * a + d.b * ia) / 255), 255);
        }

        // ───────── 기타 ─────────

        private static void Warn(string message)
        {
            if (!Warnings.Contains(message)) Warnings.Add(message);
        }

        private static string Path(Transform t)
        {
            var names = new List<string>();
            for (; t != null; t = t.parent) names.Add(t.name);
            names.Reverse();
            return string.Join("/", names);
        }
    }
}
