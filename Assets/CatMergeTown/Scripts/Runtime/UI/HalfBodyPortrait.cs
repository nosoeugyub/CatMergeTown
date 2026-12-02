using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 캐릭터 반신(허리 위) 표시 규칙 하나 (T-093). 주문 카드 손님(OrderPanelView)·대사 창 주민(NpcDialogueView)·
    /// 인트로 캐릭터(OpeningView / OpeningCastView)가 모두 이 값과 함수를 쓴다.
    /// 전신 캐릭터 그림(규격표 §10: 512×512, 발끝 y=487)을 Size×Size 칸에 두고 위 Visible 만 보이게 한다
    /// → 잘림선(허리) 아래 Size−Visible 은 상자·카드 윗변 뒤로 가려지거나 자르기 영역(RectMask2D) 밖이다.
    /// </summary>
    public static class HalfBodyPortrait
    {
        /// <summary>캐릭터 그림 칸 크기 (정사각, 캔버스 단위).</summary>
        public const float Size = 560f;

        /// <summary>잘림선(허리) 위로 보이는 높이 (캔버스 단위).</summary>
        public const float Visible = 300f;

        /// <summary>보이는 세로 비율 (Visible / Size).</summary>
        public const float VisibleRatio = Visible / Size;

        /// <summary>잘려서 안 보이는 세로 비율 (1 − VisibleRatio). 그림 칸 아래 끝 기준 허리 높이 비율이기도 하다.</summary>
        public const float HiddenRatio = 1f - VisibleRatio;

        /// <summary>잘림선 기준 그림 칸 아래 끝 높이 (음수 = 잘림선 아래).</summary>
        public const float BottomFromCut = Visible - Size;

        public static Vector2 SizeVector => new Vector2(Size, Size);

        /// <summary>
        /// 자르기 영역(clip) 아래 끝 = 잘림선. 그림 칸을 가로 가운데에 두고 위 Visible 만 영역 안에 들어오게 놓는다.
        /// pivot 은 아래 가운데 (주문 카드 손님과 같은 배치).
        /// </summary>
        public static void PlaceInClip(RectTransform body) => PlaceInClip(body, 1f);

        /// <summary>PlaceInClip 과 같은 잘림 비율로 크기만 scale 배 (주문 손님). 자르기 영역 높이는 Visible × scale.</summary>
        public static void PlaceInClip(RectTransform body, float scale)
        {
            body.anchorMin = body.anchorMax = new Vector2(0.5f, 0f);
            body.pivot = new Vector2(0.5f, 0f);
            body.sizeDelta = SizeVector * scale;
            body.anchoredPosition = new Vector2(0f, BottomFromCut * scale);
        }

        /// <summary>
        /// 인트로용: 그림 칸 pivot 을 잘림선(허리)에 둔다 → 숨쉬기·통통·Pop 크기 변화가 허리 기준으로 일어나고
        /// anchoredPosition (0,0) 이 "허리 = 자르기 영역 아래 끝" 이다. 크기·보이는 비율은 PlaceInClip 과 같다.
        /// </summary>
        public static void PlaceInClipWaistPivot(RectTransform body, Vector2 offset)
        {
            body.anchorMin = body.anchorMax = new Vector2(0.5f, 0f);
            body.pivot = new Vector2(0.5f, HiddenRatio);
            body.sizeDelta = SizeVector;
            body.anchoredPosition = offset;
        }

        /// <summary>자르기 영역을 만든다 (RectMask2D). 크기·위치는 부르는 쪽이 정한다.</summary>
        public static RectTransform AddClip(RectTransform clip)
        {
            if (clip.GetComponent<RectMask2D>() == null) clip.gameObject.AddComponent<RectMask2D>();
            return clip;
        }

        /// <summary>
        /// 점 앵커 자르기 영역: anchor 지점이 잘림선 가운데, 너비 Size·높이 Visible (아래 가운데 pivot).
        /// </summary>
        public static void PlaceClipAt(RectTransform clip, Vector2 anchor)
        {
            clip.anchorMin = clip.anchorMax = anchor;
            clip.pivot = new Vector2(0.5f, 0f);
            clip.sizeDelta = new Vector2(Size, Visible);
            clip.anchoredPosition = Vector2.zero;
        }
    }
}
