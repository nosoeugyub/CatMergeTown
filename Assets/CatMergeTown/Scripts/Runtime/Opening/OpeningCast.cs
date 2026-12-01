using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Opening
{
    /// <summary>캐릭터 등장·퇴장 방식 (T-062).</summary>
    public enum CharacterEntrance
    {
        None = 0,
        Fade = 1,
        SlideLeft = 2,  // 왼쪽 밖에서 들어온다 / 왼쪽으로 나간다
        SlideRight = 3, // 오른쪽 밖에서 들어온다 / 오른쪽으로 나간다
        Pop = 4,        // 작게 시작해 통 튀어나온다 / 작아지며 사라진다
    }

    /// <summary>캐릭터 기본 동작 (T-062): 대기 = 숨쉬기, 말할 때 = 통통 튀기.</summary>
    public enum CharacterAction
    {
        Idle = 0,
        Talk = 1,
    }

    /// <summary>등장·퇴장 단계 (T-062).</summary>
    public enum CharacterPhase
    {
        Hidden = 0,
        Entering = 1,
        Shown = 2,
        Exiting = 3,
    }

    /// <summary>컷 하나에 나오는 캐릭터 한 명 (T-062 컷 데이터 칸).</summary>
    [Serializable]
    public sealed class CastMember
    {
        [Tooltip("캐릭터 id (CharacterSpriteSet: PC01 모카, N01 보리 …)")]
        public string characterId;

        [Tooltip("컷 시작 표정. 대사 줄(speakerId·expression)이 바꿀 수 있다")]
        public CharacterExpression expression = CharacterExpression.Normal;

        [Tooltip("가로 위치 (화면 너비 비율, 0 = 왼쪽 끝, 1 = 오른쪽 끝)")]
        [Range(0f, 1f)] public float x = 0.5f;

        [Tooltip("컷 시작에 등장하는 방식 (None = 처음부터 서 있음)")]
        public CharacterEntrance enter = CharacterEntrance.None;

        [Tooltip("컷 끝에 퇴장하는 방식 (None = 끝까지 서 있음)")]
        public CharacterEntrance exit = CharacterEntrance.None;
    }

    /// <summary>
    /// 캐릭터 애니메이션 값 (T-062). 기획서에 수치가 없어 가장 단순한 기본값을 두고 대본 에셋(OpeningScript.characterMotion)에서 바꾼다.
    /// 길이는 초, 거리는 기준 화면(1080x1920) px.
    /// </summary>
    [Serializable]
    public sealed class CharacterMotionSettings
    {
        [Header("배치")]
        [Tooltip("캐릭터를 세우는 영역 (화면 비율). 아래 y = 반신 잘림선(허리, 대사 상자 바로 위). " +
                 "T-093: 캐릭터 크기·보이는 높이는 반신 규칙(HalfBodyPortrait, 주문 카드 손님과 같은 값)을 따르므로 areaMax·width 는 쓰지 않는다")]
        public Vector2 areaMin = new Vector2(0f, 0.17f); // = OpeningView.BoxTop (대사 상자 위 끝)
        public Vector2 areaMax = new Vector2(1f, 0.66f);

        [Tooltip("T-093 이후 쓰지 않음 (반신 규칙 HalfBodyPortrait.Size 를 쓴다). 예전 값 호환용")]
        [Range(0.05f, 1f)] public float width = 0.46f;

        [Header("대기: 숨쉬기")]
        [Tooltip("세로로 늘었다 줄어드는 정도 (0.02 = ±2%)")]
        [Min(0f)] public float breatheAmount = 0.015f;

        [Tooltip("숨 한 번 길이 (초)")]
        [Min(0.01f)] public float breathePeriod = 2.4f;

        [Header("말할 때: 통통")]
        [Tooltip("튀어 오르는 높이 (px)")]
        [Min(0f)] public float talkBounceHeight = 18f;

        [Tooltip("한 번 튀는 길이 (초)")]
        [Min(0.01f)] public float talkBouncePeriod = 0.32f;

        [Tooltip("착지할 때 납작해지는 정도 (0.05 = 5%)")]
        [Min(0f)] public float talkSquash = 0.04f;

        [Header("등장·퇴장")]
        [Tooltip("등장 길이 (초). 컷 길이의 절반을 넘으면 절반으로 줄인다")]
        [Min(0f)] public float enterSec = 0.4f;

        [Tooltip("퇴장 길이 (초). 컷 길이의 절반을 넘으면 절반으로 줄인다")]
        [Min(0f)] public float exitSec = 0.4f;

        [Tooltip("Slide 등장·퇴장 이동 거리 (px)")]
        [Min(0f)] public float slideDistance = 360f;

        [Tooltip("Pop 등장 시작 크기 (1 = 원래 크기)")]
        [Min(0f)] public float popFromScale = 0.6f;
    }

    /// <summary>한 순간 캐릭터 한 명의 모습 (T-062, 순수 값).</summary>
    public readonly struct CharacterPose
    {
        public readonly string CharacterId;
        public readonly CharacterExpression Expression;
        public readonly CharacterAction Action;
        public readonly CharacterPhase Phase;
        public readonly float Alpha;
        public readonly Vector2 Offset;
        public readonly Vector2 Scale;
        public readonly float X;

        public CharacterPose(string id, CharacterExpression expression, CharacterAction action, CharacterPhase phase,
            float alpha, Vector2 offset, Vector2 scale, float x)
        {
            CharacterId = id;
            Expression = expression;
            Action = action;
            Phase = phase;
            Alpha = alpha;
            Offset = offset;
            Scale = scale;
            X = x;
        }

        public bool IsVisible => Phase != CharacterPhase.Hidden && Alpha > 0f;
    }

    /// <summary>
    /// 컷 캐릭터 애니메이션 계산 (T-062, 순수 로직 — EditMode 테스트용).
    /// 모든 값은 (컷, 대사 줄, 컷 안 시간) 으로만 정해진다 → 따로 도는 트윈이 없어 스킵·컷 넘김 때 남는 움직임이 없다.
    /// - 말하는 캐릭터 = 지금 대사 줄의 speakerId. 그 캐릭터만 Talk(통통), 나머지는 Idle(숨쉬기).
    /// - 표정 = 컷 시작 표정 → 이 컷에서 지금 줄까지 그 캐릭터가 말한 줄의 expression(Keep 제외) 중 마지막 값.
    /// - 등장은 컷 시작부터 enterSec, 퇴장은 컷 끝 exitSec 전부터.
    /// </summary>
    public static class OpeningCast
    {
        public static bool IsSpeaker(OpeningScript.Line line, string characterId) =>
            line != null && !string.IsNullOrEmpty(characterId) && line.speakerId == characterId;

        /// <summary>컷 page 의 lineIndex 줄에서 그 캐릭터의 표정.</summary>
        public static CharacterExpression ExpressionAt(OpeningScript.Page page, CastMember member, int lineIndex)
        {
            if (member == null) return CharacterExpression.Normal;
            var e = member.expression;
            if (page == null) return e;
            int last = Mathf.Min(lineIndex, page.LineCount - 1);
            for (int i = 0; i <= last; i++)
            {
                var line = page.GetLine(i);
                if (IsSpeaker(line, member.characterId) && CharacterExpressions.TryGet(line.expression, out var cue)) e = cue;
            }
            return e;
        }

        private static float EnterLength(CastMember m, float cutLength, CharacterMotionSettings s) =>
            m.enter == CharacterEntrance.None ? 0f : Mathf.Min(s.enterSec, cutLength * 0.5f);

        private static float ExitLength(CastMember m, float cutLength, CharacterMotionSettings s) =>
            m.exit == CharacterEntrance.None ? 0f : Mathf.Min(s.exitSec, cutLength * 0.5f);

        /// <summary>
        /// 캐릭터 한 명의 모습. local = 컷 시작 뒤 초, cutLength = 컷 길이(초), lineElapsed = 지금 대사 줄 시작 뒤 초.
        /// </summary>
        public static CharacterPose Evaluate(OpeningScript.Page page, CastMember member, int lineIndex, float local,
            float cutLength, float lineElapsed, CharacterMotionSettings s)
        {
            s ??= DefaultSettings;
            var line = page?.GetLine(lineIndex);
            var action = IsSpeaker(line, member.characterId) ? CharacterAction.Talk : CharacterAction.Idle;
            var expression = ExpressionAt(page, member, lineIndex);

            // 등장·퇴장 단계와 진행 (shown: 0 = 안 보임, 1 = 다 보임)
            float enterLen = EnterLength(member, cutLength, s);
            float exitLen = ExitLength(member, cutLength, s);
            var phase = CharacterPhase.Shown;
            var style = CharacterEntrance.None;
            float shown = 1f;
            if (exitLen > 0f && local >= cutLength)
            {
                phase = CharacterPhase.Hidden;
                shown = 0f;
                style = member.exit;
            }
            else if (exitLen > 0f && local >= cutLength - exitLen)
            {
                phase = CharacterPhase.Exiting;
                shown = Mathf.Clamp01((cutLength - local) / exitLen);
                style = member.exit;
            }
            else if (enterLen > 0f && local < enterLen)
            {
                phase = CharacterPhase.Entering;
                shown = Mathf.Clamp01(local / enterLen);
                style = member.enter;
            }

            var offset = Vector2.zero;
            var scale = Vector2.one;
            float alpha = 1f;
            ApplyEntrance(style, shown, s, ref offset, ref scale, ref alpha);

            // 기본 동작: 대기 = 숨쉬기(세로로 살짝 늘었다 줄어듦), 말할 때 = 통통(위로 튀고 착지 때 납작)
            if (phase != CharacterPhase.Hidden)
            {
                if (action == CharacterAction.Talk)
                {
                    float p = Mathf.Max(0f, lineElapsed) / s.talkBouncePeriod;
                    float hop = Mathf.Abs(Mathf.Sin(p * Mathf.PI));
                    offset.y += hop * s.talkBounceHeight;
                    float squash = (1f - hop) * (1f - hop) * s.talkSquash;
                    scale.x *= 1f + squash;
                    scale.y *= 1f - squash;
                }
                else
                {
                    float b = Mathf.Sin(Mathf.Max(0f, local) / s.breathePeriod * Mathf.PI * 2f) * s.breatheAmount;
                    scale.x *= 1f - b * 0.5f;
                    scale.y *= 1f + b;
                }
            }

            return new CharacterPose(member.characterId, expression, action, phase, alpha, offset, scale, member.x);
        }

        private static void ApplyEntrance(CharacterEntrance style, float shown, CharacterMotionSettings s,
            ref Vector2 offset, ref Vector2 scale, ref float alpha)
        {
            if (shown >= 1f || style == CharacterEntrance.None)
            {
                if (shown <= 0f) alpha = 0f;
                return;
            }
            float e = 1f - (1f - shown) * (1f - shown) * (1f - shown); // OutCubic
            switch (style)
            {
                case CharacterEntrance.Fade:
                    alpha = shown;
                    break;
                case CharacterEntrance.SlideLeft:
                    offset.x -= (1f - e) * s.slideDistance;
                    alpha = shown;
                    break;
                case CharacterEntrance.SlideRight:
                    offset.x += (1f - e) * s.slideDistance;
                    alpha = shown;
                    break;
                case CharacterEntrance.Pop:
                    float k = Mathf.LerpUnclamped(s.popFromScale, 1f, CatMergeTown.UI.UiTween.OutBack(shown));
                    scale *= k;
                    alpha = Mathf.Clamp01(shown * 2f);
                    break;
            }
        }

        /// <summary>컷의 모든 캐릭터 모습.</summary>
        public static List<CharacterPose> EvaluateAll(OpeningScript.Page page, int lineIndex, float local, float cutLength,
            float lineElapsed, CharacterMotionSettings s)
        {
            var list = new List<CharacterPose>();
            if (page == null || !page.HasCast) return list;
            foreach (var m in page.cast)
                if (m != null && !string.IsNullOrEmpty(m.characterId))
                    list.Add(Evaluate(page, m, lineIndex, local, cutLength, lineElapsed, s));
            return list;
        }

        /// <summary>
        /// 컷 데이터에 적힌 (캐릭터, 표정) 전부: 컷 시작 표정 + 대사 줄이 바꾸는 표정 (T-062 연결 검사용).
        /// 말하는 사람(speakerId)이 그 컷 캐릭터 목록에 없으면 missingSpeakers 에 넣는다.
        /// </summary>
        public static List<(int cut, string characterId, CharacterExpression expression)> ReferencedFaces(
            IReadOnlyList<OpeningScript.Page> pages, List<string> missingSpeakers = null)
        {
            var list = new List<(int, string, CharacterExpression)>();
            if (pages == null) return list;
            for (int i = 0; i < pages.Count; i++)
            {
                var page = pages[i];
                if (page == null) continue;
                var ids = new HashSet<string>();
                if (page.HasCast)
                    foreach (var m in page.cast)
                        if (m != null && !string.IsNullOrEmpty(m.characterId))
                        {
                            ids.Add(m.characterId);
                            list.Add((i, m.characterId, m.expression));
                        }
                for (int l = 0; l < page.LineCount; l++)
                {
                    var line = page.GetLine(l);
                    if (line == null || string.IsNullOrEmpty(line.speakerId)) continue;
                    if (!ids.Contains(line.speakerId)) missingSpeakers?.Add($"컷 {i + 1} 줄 {l + 1}: {line.speakerId}");
                    if (CharacterExpressions.TryGet(line.expression, out var e)) list.Add((i, line.speakerId, e));
                }
            }
            return list;
        }

        public static readonly CharacterMotionSettings DefaultSettings = new CharacterMotionSettings();
    }
}
