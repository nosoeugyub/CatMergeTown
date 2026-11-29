using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.UI
{
    /// <summary>
    /// UI Image 를 만들고 설정하는 공용 도우미 (T-073). 규격표 <c>Art/README_ResourceSpec.md</c> §3 "Image Type" 을 한 곳에서 맞춘다.
    /// 씬 조립 코드와 런타임 화면 코드는 Image 를 직접 AddComponent 하지 않고 여기를 거친다 (ImageSettingsTests 가 소스를 검사).
    ///
    /// | 종류 | 함수 | 설정 |
    /// |---|---|---|
    /// | 버튼·패널·팝업·카드·슬롯·HUD 바 (9-slice 틀) | <see cref="CreateSlicedImage"/> / <see cref="ApplySliced"/> | Border 가 있으면 Sliced. Border 없는 단독 그림(닫기 버튼 등)은 Simple + Preserve Aspect |
    /// | 아이템·생산기·증강 아이콘, 증강 카드 틀, 스탠딩, 배지 | <see cref="CreateIconImage"/> / <see cref="ApplyIcon"/> | Simple + Preserve Aspect. 그림이 없고 대체 색도 투명이면 Image 를 끈다 |
    /// | 화면 배경 (타이틀 등) | <see cref="CreateBackgroundImage"/> / <see cref="ApplyBackground"/> | Simple, 비율 유지 안 함 (늘려서 채움) |
    /// | 의도적인 단색 덮개 (어둡게 깔기·탭 막기·막대 채움 등) | <see cref="CreateSolidImage"/> | sprite 없음. 테스트의 예외 목록에 이름을 올린다 |
    /// </summary>
    public static class CmtImage
    {
        /// <summary>9-slice Border 가 있는 스프라이트인가.</summary>
        public static bool HasBorder(Sprite sprite) => sprite != null && sprite.border.sqrMagnitude > 0f;

        /// <summary>Image 가 있으면 그것을, 없으면 새로 붙여 돌려준다.</summary>
        public static Image GetOrAdd(GameObject go)
        {
            var img = go.GetComponent<Image>();
            return img != null ? img : go.AddComponent<Image>();
        }

        // ───────── 틀 (Sliced) ─────────

        /// <summary>버튼·패널·팝업·카드·슬롯·HUD 바. 그림이 없으면 대체 색 단색.</summary>
        public static Image CreateSlicedImage(GameObject go, Sprite sprite, Color fallback)
        {
            var img = GetOrAdd(go);
            ApplySliced(img, sprite, fallback);
            return img;
        }

        public static Image CreateSlicedImage(Component target, Sprite sprite, Color fallback) =>
            CreateSlicedImage(target.gameObject, sprite, fallback);

        /// <summary>틀 그림을 바꾼다 (버튼 켜기/끄기 등). Border 있음 → Sliced, Border 없는 단독 그림 → Simple + Preserve Aspect.</summary>
        public static void ApplySliced(Image img, Sprite sprite, Color fallback)
        {
            if (img == null) return;
            img.sprite = sprite;
            img.color = sprite != null ? Color.white : fallback;
            img.useSpriteMesh = false;
            if (HasBorder(sprite))
            {
                img.type = Image.Type.Sliced;
                img.fillCenter = true;
                img.preserveAspect = false;
            }
            else
            {
                img.type = Image.Type.Simple;
                img.preserveAspect = sprite != null; // 원형 닫기 버튼·배지처럼 늘이면 안 되는 단독 그림
            }
            img.enabled = true;
        }

        // ───────── 아이콘 (Simple + Preserve Aspect) ─────────

        /// <summary>아이템·생산기·증강 아이콘 등. 그림이 없으면 대체 색 (투명이면 Image 를 끈다).</summary>
        public static Image CreateIconImage(GameObject go, Sprite sprite, Color fallback)
        {
            var img = GetOrAdd(go);
            ApplyIcon(img, sprite, fallback);
            return img;
        }

        public static Image CreateIconImage(Component target, Sprite sprite, Color fallback) =>
            CreateIconImage(target.gameObject, sprite, fallback);

        /// <summary>나중에 그림을 채울 아이콘 칸 (처음에는 꺼져 있다).</summary>
        public static Image CreateIconImage(Component target) => CreateIconImage(target.gameObject, null, Color.clear);

        /// <summary>아이콘 그림을 바꾼다. 항상 Simple + Preserve Aspect.</summary>
        public static void ApplyIcon(Image img, Sprite sprite, Color fallback)
        {
            if (img == null) return;
            img.sprite = sprite;
            img.color = sprite != null ? Color.white : fallback;
            img.type = Image.Type.Simple;
            img.useSpriteMesh = false;
            img.preserveAspect = true;
            img.enabled = sprite != null || fallback.a > 0f;
        }

        /// <summary>대체 색 없이 아이콘을 바꾼다 (그림이 없으면 끈다).</summary>
        public static void ApplyIcon(Image img, Sprite sprite) => ApplyIcon(img, sprite, Color.clear);

        // ───────── 배경 (Simple, 늘려서 채움) ─────────

        public static Image CreateBackgroundImage(Component target, Sprite sprite, Color fallback)
        {
            var img = GetOrAdd(target.gameObject);
            ApplyBackground(img, sprite, fallback);
            return img;
        }

        public static void ApplyBackground(Image img, Sprite sprite, Color fallback)
        {
            if (img == null) return;
            img.sprite = sprite;
            img.color = sprite != null ? Color.white : fallback;
            img.type = Image.Type.Simple;
            img.useSpriteMesh = false;
            img.preserveAspect = false;
            img.enabled = true;
        }

        /// <summary>
        /// 화면을 비율 유지로 꽉 채우는 배경 그림 (T-049): parent 아래에 자식 "Art" 를 만들고 AspectRatioFitter(EnvelopeParent) 로
        /// 그림 비율을 지키며 parent 를 빈 곳 없이 덮는다 (16:9~20:9 에서 늘어나거나 위아래 띠가 생기지 않는다. 넘친 쪽은 화면 밖).
        /// parent 에 FullBleedRect 를 붙이면 노치·홈 바 아래까지 채운다.
        /// </summary>
        public static Image CreateCoverImage(RectTransform parent, Sprite sprite, string name = "Art")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var fitter = go.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = SpriteAspect(sprite);
            var img = GetOrAdd(go);
            ApplyBackground(img, sprite, Color.white);
            return img;
        }

        /// <summary>그림 가로/세로 비율 (그림이 없으면 기준 화면 1080×1920).</summary>
        public static float SpriteAspect(Sprite sprite) =>
            sprite != null && sprite.rect.height > 0f ? sprite.rect.width / sprite.rect.height : 1080f / 1920f;

        // ───────── 단색 덮개 ─────────

        /// <summary>
        /// 그림 없이 색만 칠하는 Image (뒤쪽을 어둡게 깔기·탭 막기·진행 막대 등).
        /// 새로 쓰면 ImageSettingsTests 의 단색 예외 목록에 오브젝트 이름과 이유를 함께 올린다.
        /// </summary>
        public static Image CreateSolidImage(GameObject go, Color color)
        {
            var img = GetOrAdd(go);
            img.sprite = null;
            img.color = color;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.enabled = true;
            return img;
        }

        public static Image CreateSolidImage(Component target, Color color) => CreateSolidImage(target.gameObject, color);
    }
}
