using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Opening
{
    /// <summary>
    /// 오프닝 한 순간의 화면 상태 (OpeningTimeline.Evaluate 결과).
    /// </summary>
    public readonly struct OpeningFrame
    {
        /// <summary>지금 컷 번호. 끝났으면 마지막 컷 번호.</summary>
        public readonly int CutIndex;

        /// <summary>전환 중에 함께 그릴 앞 컷 번호. 없으면 -1.</summary>
        public readonly int PrevCutIndex;

        public readonly bool IsFinished;

        /// <summary>지금 컷이 시작된 뒤 지난 시간 (초).</summary>
        public readonly float LocalTime;

        /// <summary>지금 컷 진행 0~1.</summary>
        public readonly float Progress;

        /// <summary>지금 컷 그림 확대 배율 (zoomFrom → zoomTo).</summary>
        public readonly float Scale;

        /// <summary>화면 흔들림 오프셋 (기준 화면 px). shake 0 이면 (0,0).</summary>
        public readonly Vector2 ShakeOffset;

        /// <summary>지금 컷 알파 (Fade·Dissolve 시작 구간에서 0→1, 그 밖에는 1).</summary>
        public readonly float CutAlpha;

        /// <summary>앞 컷 알파 (Dissolve 시작 구간에서 1→0, 그 밖에는 0).</summary>
        public readonly float PrevCutAlpha;

        /// <summary>지금 컷 안의 대사 줄 번호.</summary>
        public readonly int LineIndex;

        public OpeningFrame(int cut, int prev, bool finished, float local, float progress, float scale,
            Vector2 shake, float cutAlpha, float prevAlpha, int line)
        {
            CutIndex = cut;
            PrevCutIndex = prev;
            IsFinished = finished;
            LocalTime = local;
            Progress = progress;
            Scale = scale;
            ShakeOffset = shake;
            CutAlpha = cutAlpha;
            PrevCutAlpha = prevAlpha;
            LineIndex = line;
        }
    }

    /// <summary>
    /// 오프닝 타임라인 (T-082, 순수 로직 — 시간을 넣으면 그 순간의 화면 상태를 돌려준다).
    /// - 컷 길이: 모든 컷에 duration 이 있으면 그 길이(합이 maxDuration 을 넘으면 비율대로 줄임),
    ///   길이가 없는 컷이 하나라도 있으면(예전 에셋) maxDuration 을 컷 수로 똑같이 나눈다.
    /// - 컷 경계 시각에는 새 컷이 시작된다. 시간이 Duration 이상이면 끝남.
    /// - 줌: zoomFrom → zoomTo 를 컷 진행에 맞춰 선형 보간.
    /// - 흔들림: shake 세기 × Perlin 노이즈(-1~1). shake 0 이면 항상 (0,0).
    /// - 전환: 컷 시작 transitionSec 동안 Fade = 새 컷 0→1 (앞 컷 안 보임), Dissolve = 앞 컷 1→0·새 컷 0→1.
    /// - 대사 줄: 컷 길이를 줄 수로 똑같이 나눠 차례로 넘긴다.
    /// </summary>
    public sealed class OpeningTimeline
    {
        public IReadOnlyList<OpeningScript.Page> Pages { get; }
        public OpeningScript.Playback Settings { get; }

        /// <summary>전체 길이 (초).</summary>
        public float Duration { get; }

        private readonly float[] _starts;
        private readonly float[] _lengths;

        public OpeningTimeline(IReadOnlyList<OpeningScript.Page> pages, float maxDuration, OpeningScript.Playback settings = null)
        {
            Pages = pages ?? Array.Empty<OpeningScript.Page>();
            Settings = settings ?? new OpeningScript.Playback();
            float max = Mathf.Max(0f, maxDuration);
            int n = Pages.Count;
            _starts = new float[n];
            _lengths = new float[n];

            bool allTimed = n > 0;
            foreach (var p in Pages) if (p == null || p.duration <= 0f) allTimed = false;

            if (allTimed)
            {
                float sum = OpeningScript.TotalDurationOf(Pages);
                float scale = sum > max && sum > 0f ? max / sum : 1f;
                for (int i = 0; i < n; i++) _lengths[i] = Pages[i].duration * scale;
            }
            else
            {
                for (int i = 0; i < n; i++) _lengths[i] = max / n;
            }

            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                _starts[i] = total;
                total += _lengths[i];
            }
            Duration = n == 0 ? 0f : allTimed ? Mathf.Min(total, max) : max;
        }

        public int CutCount => Pages.Count;

        public float StartOf(int i) => i >= 0 && i < CutCount ? _starts[i] : 0f;
        public float LengthOf(int i) => i >= 0 && i < CutCount ? _lengths[i] : 0f;

        public bool IsFinishedAt(float time) => CutCount == 0 || Duration <= 0f || time >= Duration;

        /// <summary>시간 time 의 컷 번호. 끝났으면 마지막 컷 번호 (컷이 없으면 -1).</summary>
        public int CutIndexAt(float time)
        {
            if (CutCount == 0) return -1;
            int cut = 0;
            while (cut < CutCount - 1 && time >= _starts[cut + 1]) cut++;
            return cut;
        }

        /// <summary>컷 cut 안에서 local 초가 지났을 때의 대사 줄 번호.</summary>
        public int LineIndexAt(int cut, float local)
        {
            var page = cut >= 0 && cut < CutCount ? Pages[cut] : null;
            if (page == null) return 0;
            int lines = page.LineCount;
            float len = _lengths[cut];
            if (lines <= 1 || len <= 0f) return 0;
            return Mathf.Clamp(Mathf.FloorToInt(local / (len / lines)), 0, lines - 1);
        }

        /// <summary>컷 cut 안의 줄 line 이 시작되는 시각 (전체 시간 기준).</summary>
        public float LineStart(int cut, int line)
        {
            var page = cut >= 0 && cut < CutCount ? Pages[cut] : null;
            if (page == null) return 0f;
            int lines = page.LineCount;
            return _starts[cut] + Mathf.Clamp(line, 0, lines - 1) * (_lengths[cut] / lines);
        }

        /// <summary>컷 진행 progress(0~1) 의 확대 배율.</summary>
        public static float ScaleOf(OpeningScript.Page page, float progress)
        {
            if (page == null) return 1f;
            return Mathf.Lerp(page.ZoomFromOrOne, page.ZoomToOrOne, Mathf.Clamp01(progress));
        }

        /// <summary>흔들림 오프셋. shake 가 0 이하이면 (0,0).</summary>
        public Vector2 ShakeOf(OpeningScript.Page page, float local)
        {
            if (page == null || page.shake <= 0f) return Vector2.zero;
            float f = Mathf.Max(0f, Settings.shakeFrequency);
            float x = Mathf.Clamp(Mathf.PerlinNoise(local * f, 0.37f) * 2f - 1f, -1f, 1f);
            float y = Mathf.Clamp(Mathf.PerlinNoise(0.71f, local * f + 10f) * 2f - 1f, -1f, 1f);
            return new Vector2(x, y) * page.shake;
        }

        /// <summary>시간 time 의 화면 상태.</summary>
        public OpeningFrame Evaluate(float time)
        {
            if (CutCount == 0)
                return new OpeningFrame(-1, -1, true, 0f, 1f, 1f, Vector2.zero, 1f, 0f, 0);

            bool finished = IsFinishedAt(time);
            float t = Mathf.Clamp(time, 0f, Duration);
            int cut = CutIndexAt(t);
            var page = Pages[cut];
            float len = _lengths[cut];
            float local = Mathf.Clamp(t - _starts[cut], 0f, len);
            float progress = len > 0f ? local / len : 1f;

            float cutAlpha = 1f, prevAlpha = 0f;
            int prev = -1;
            var transition = page != null ? page.transitionIn : OpeningTransition.None;
            float tlen = Mathf.Min(Mathf.Max(0f, Settings.transitionSec), len);
            if (transition != OpeningTransition.None && tlen > 0f && local < tlen)
            {
                float p = local / tlen;
                cutAlpha = p;
                if (transition == OpeningTransition.Dissolve && cut > 0)
                {
                    prev = cut - 1;
                    prevAlpha = 1f - p;
                }
            }

            return new OpeningFrame(cut, prev, finished, local, progress, ScaleOf(page, progress),
                ShakeOf(page, local), cutAlpha, prevAlpha, LineIndexAt(cut, local));
        }

        /// <summary>시간 time 에 보여 줄 대사 줄 (말하는 사람·문구·표정).</summary>
        public OpeningScript.Line LineAt(float time)
        {
            var f = Evaluate(time);
            return f.CutIndex >= 0 ? Pages[f.CutIndex]?.GetLine(f.LineIndex) : null;
        }
    }
}
