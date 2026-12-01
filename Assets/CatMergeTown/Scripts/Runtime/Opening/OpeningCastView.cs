using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Opening
{
    /// <summary>
    /// 컷 한 층의 캐릭터 스탠딩 (T-062). OpeningView 의 컷 층마다 하나씩 있다.
    /// 매 프레임 OpeningCast.Evaluate 값(컷·줄·컷 안 시간)으로 위치·크기·알파·표정 그림을 맞춘다.
    /// 코루틴·트윈을 쓰지 않으므로 Clear() 한 번이면 남는 움직임이 없다 (스킵·컷 넘김·오프닝 끝).
    /// T-093: 캐릭터는 주문 카드 손님·대사 창과 같은 반신(HalfBodyPortrait)으로 그린다. 칸마다 자르기 영역(RectMask2D,
    /// 아래 끝 = 잘림선 = 캐릭터 영역 아래 areaMin.y, 대사 상자 위 끝)을 두고 그 안에 Size×Size 그림을 허리 pivot 으로 놓는다
    /// → 허리 위 Visible 만 보이고 발끝은 어느 동작(통통·숨쉬기·등장)에서도 보이지 않는다.
    /// 등장·퇴장 가로 이동(Offset.x)은 자르기 영역째, 통통(Offset.y)·숨쉬기·Pop 크기는 그림만 움직인다.
    /// </summary>
    public sealed class OpeningCastView
    {
        public const string RootName = "Cast";

        private sealed class Slot
        {
            public RectTransform Rt;   // 자르기 영역 (반신 잘림, 가로 이동)
            public RectTransform Body; // 캐릭터 그림 (허리 pivot, 통통·숨쉬기)
            public Image Image;
            public CharacterPose Pose;
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private readonly List<CharacterPose> _poses = new List<CharacterPose>();

        public RectTransform Root { get; }

        public OpeningCastView(RectTransform parent)
        {
            Root = AdUi.Stretch(RootName, parent);
        }

        /// <summary>지금 그린 캐릭터 모습 (보이는 캐릭터만).</summary>
        public IReadOnlyList<CharacterPose> Poses => _poses;

        /// <summary>화면에 켜진 캐릭터 수.</summary>
        public int VisibleCount
        {
            get
            {
                int n = 0;
                foreach (var s in _slots) if (s.Rt.gameObject.activeSelf) n++;
                return n;
            }
        }

        /// <summary>
        /// 기본 자세가 아닌(움직이는 중) 캐릭터 칸 수. Clear() 뒤에는 0 이어야 한다 (남는 애니메이션 없음).
        /// </summary>
        public int DirtySlotCount
        {
            get
            {
                int n = 0;
                foreach (var s in _slots)
                    if (s.Rt.gameObject.activeSelf || s.Rt.anchoredPosition != Vector2.zero || s.Rt.localScale != Vector3.one
                        || s.Body.anchoredPosition != Vector2.zero || s.Body.localScale != Vector3.one
                        || UiTween.IsMoving(s.Rt) || UiTween.IsLooping(s.Rt) || UiTween.IsMoving(s.Body) || UiTween.IsLooping(s.Body))
                        n++;
                return n;
            }
        }

        public int SlotCount => _slots.Count;

        /// <summary>캐릭터 칸(반신 자르기 영역) RectTransform (없거나 안 보이면 null).</summary>
        public RectTransform RectOf(string characterId) => FindSlot(characterId)?.Rt;

        /// <summary>캐릭터 그림 RectTransform (자르기 영역 안, 없거나 안 보이면 null).</summary>
        public RectTransform BodyOf(string characterId) => FindSlot(characterId)?.Body;

        /// <summary>그 캐릭터에 지금 그린 그림 (없거나 안 보이면 null).</summary>
        public Sprite SpriteOf(string characterId) => FindSlot(characterId)?.Image.sprite;

        private Slot FindSlot(string characterId)
        {
            foreach (var s in _slots)
                if (s.Rt.gameObject.activeSelf && s.Pose.CharacterId == characterId) return s;
            return null;
        }

        public bool TryGetPose(string characterId, out CharacterPose pose)
        {
            foreach (var p in _poses)
                if (p.CharacterId == characterId)
                {
                    pose = p;
                    return true;
                }
            pose = default;
            return false;
        }

        /// <summary>컷 page 의 캐릭터를 지금 시간 값대로 그린다. 그림이 없는 캐릭터는 그리지 않는다.</summary>
        public void Apply(OpeningScript.Page page, int lineIndex, float local, float cutLength, float lineElapsed,
            CharacterSpriteSet set, CharacterMotionSettings settings)
        {
            settings ??= OpeningCast.DefaultSettings;
            _poses.Clear();
            int used = 0;
            if (page != null && page.HasCast && set != null)
            {
                foreach (var pose in OpeningCast.EvaluateAll(page, lineIndex, local, cutLength, lineElapsed, settings))
                {
                    var sprite = set.Resolve(pose.CharacterId, pose.Expression);
                    if (sprite == null || !pose.IsVisible) continue;
                    var slot = GetSlot(used++);
                    Place(slot, pose, sprite, settings);
                    _poses.Add(pose);
                }
            }
            for (int i = used; i < _slots.Count; i++) ResetSlot(_slots[i]);
        }

        /// <summary>모든 캐릭터를 끄고 기본 자세로 되돌린다.</summary>
        public void Clear()
        {
            _poses.Clear();
            foreach (var s in _slots) ResetSlot(s);
        }

        private Slot GetSlot(int i)
        {
            while (_slots.Count <= i)
            {
                var rt = AdUi.Rect("Character" + _slots.Count, Root, Vector2.zero, Vector2.zero);
                HalfBodyPortrait.AddClip(rt);
                var body = AdUi.Rect("Body", rt, Vector2.zero, Vector2.zero);
                HalfBodyPortrait.PlaceInClipWaistPivot(body, Vector2.zero);
                var img = CmtImage.CreateIconImage(body);
                img.raycastTarget = false;
                rt.gameObject.SetActive(false);
                _slots.Add(new Slot { Rt = rt, Body = body, Image = img });
            }
            return _slots[i];
        }

        private static void Place(Slot slot, CharacterPose pose, Sprite sprite, CharacterMotionSettings s)
        {
            var rt = slot.Rt;
            slot.Pose = pose;
            rt.gameObject.SetActive(true);
            // 반신 (T-093): 잘림선 = 캐릭터 영역 아래 끝(대사 상자 위 끝). 크기·보이는 높이는 주문 카드 손님과 같은 값.
            HalfBodyPortrait.PlaceClipAt(rt, new Vector2(pose.X, s.areaMin.y));
            rt.anchoredPosition = new Vector2(pose.Offset.x, 0f);
            HalfBodyPortrait.PlaceInClipWaistPivot(slot.Body, new Vector2(0f, pose.Offset.y)); // 허리 기준으로 숨쉬기·통통
            slot.Body.localScale = new Vector3(pose.Scale.x, pose.Scale.y, 1f);
            if (slot.Image.sprite != sprite) CmtImage.ApplyIcon(slot.Image, sprite);
            slot.Image.enabled = true;
            slot.Image.color = new Color(1f, 1f, 1f, Mathf.Clamp01(pose.Alpha));
        }

        private static void ResetSlot(Slot slot)
        {
            UiTween.Kill(slot.Rt);
            UiTween.Kill(slot.Body);
            slot.Rt.anchoredPosition = Vector2.zero;
            slot.Rt.localScale = Vector3.one;
            slot.Body.anchoredPosition = Vector2.zero;
            slot.Body.localScale = Vector3.one;
            slot.Image.color = Color.white;
            slot.Pose = default;
            if (slot.Rt.gameObject.activeSelf) slot.Rt.gameObject.SetActive(false);
        }
    }
}
