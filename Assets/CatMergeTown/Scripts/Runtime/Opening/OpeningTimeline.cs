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

        /// <summary>지금 컷에 비가 내린다 (rain, T-083). 끝났으면 false.</summary>
        public readonly bool Rain;

        /// <summary>번개 흰 화면 알파 0~1 (T-083). 번개가 없으면 0.</summary>
        public readonly float FlashAlpha;

        /// <summary>
        /// 오프닝 화면 전체(컷·검은 바탕) 알파 (T-084). 1 = 오프닝이 화면을 덮음, 0 = 아래 보드 화면이 다 드러남.
        /// revealBoard 컷의 revealBoardAt 뒤 boardRevealSec 동안 1→0.
        /// </summary>
        public readonly float CoverAlpha;

        /// <summary>첫 생산기 반짝임 진행 0~1 (T-084). 재생 중이 아니면 -1.</summary>
        public readonly float SparkleProgress;

        public bool IsSparkling => SparkleProgress >= 0f;

        public OpeningFrame(int cut, int prev, bool finished, float local, float progress, float scale,
            Vector2 shake, float cutAlpha, float prevAlpha, int line, bool rain = false, float flashAlpha = 0f,
            float coverAlpha = 1f, float sparkleProgress = -1f)
        {
            CoverAlpha = coverAlpha;
            SparkleProgress = sparkleProgress;
            Rain = rain;
            FlashAlpha = flashAlpha;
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
    /// - T-083 비: 지금 컷의 rain. 번개: lightningTimes 마다 흰 화면 알파를 lightningRiseSec 동안 올렸다가 lightningFallSec 동안 내린다.
    /// - T-084 보드 드러남: revealBoard 컷의 revealBoardAt 뒤 boardRevealSec 동안 CoverAlpha 1→0.
    ///   반짝임: sparkle 컷의 sparkleAt 뒤 sparkleDurationSec 동안 SparkleProgress 0→1 (그 밖에는 -1).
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

        /// <summary>
        /// 흔들림(축마다 최대 ±shake px)으로 무대가 옮겨져도 화면 가장자리가 비지 않게 컷 층을 키울 배율 (T-086).
        /// 반쪽 여유 (배율 − 1) × 변 / 2 가 shake 이상이 되도록 짧은 변 기준으로 잡는다. 흔들림이 없거나 크기를 모르면 1.
        /// </summary>
        public static float ShakeCoverScale(OpeningScript.Page page, Vector2 stageSize)
        {
            if (page == null || page.shake <= 0f) return 1f;
            float minSide = Mathf.Min(stageSize.x, stageSize.y);
            if (minSide <= 0f) return 1f;
            return 1f + 2f * page.shake / minSide;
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

            bool rain = !finished && page != null && page.rain;
            float flash = finished ? 0f : FlashAlphaAt(cut, local);
            float cover = CoverAlphaAt(cut, local);
            float sparkle = finished ? -1f : SparkleProgressAt(cut, local);
            return new OpeningFrame(cut, prev, finished, local, progress, ScaleOf(page, progress),
                ShakeOf(page, local), cutAlpha, prevAlpha, LineIndexAt(cut, local), rain, flash, cover, sparkle);
        }

        /// <summary>컷 길이가 duration 보다 줄었을 때 컷 안 시각 t 를 같은 비율로 당긴 값 (번개·보드 드러남·반짝임 공용).</summary>
        private float ScaledLocal(int cut, float t)
        {
            var page = Pages[cut];
            float len = _lengths[cut];
            float ratio = page != null && page.duration > 0f ? len / page.duration : 1f;
            return Mathf.Max(0f, t) * ratio;
        }

        /// <summary>
        /// 컷 cut 안 local 초의 오프닝 화면 알파 (T-084). revealBoard 컷에서 revealBoardAt(비율 보정) 뒤
        /// boardRevealSec 동안 1→0, 그 뒤 0. 다른 컷은 1.
        /// </summary>
        public float CoverAlphaAt(int cut, float local)
        {
            var page = cut >= 0 && cut < CutCount ? Pages[cut] : null;
            if (page == null || !page.revealBoard) return 1f;
            float start = ScaledLocal(cut, page.revealBoardAt);
            if (local < start) return 1f;
            float len = Mathf.Max(0f, Settings.boardRevealSec);
            if (len <= 0f) return 0f;
            return Mathf.Clamp01(1f - (local - start) / len);
        }

        /// <summary>반짝임 시작 시각 (컷 시작 뒤 초, 비율 보정). 반짝임이 없거나 컷 길이 밖이면 -1.</summary>
        public float SparkleStartOf(int cut)
        {
            var page = cut >= 0 && cut < CutCount ? Pages[cut] : null;
            if (page == null || !page.sparkle) return -1f;
            float s = ScaledLocal(cut, page.sparkleAt);
            return s < _lengths[cut] ? s : -1f;
        }

        /// <summary>컷 cut 안 local 초의 반짝임 진행 0~1 (T-084). 재생 전·후이면 -1.</summary>
        public float SparkleProgressAt(int cut, float local)
        {
            float start = SparkleStartOf(cut);
            if (start < 0f || local < start) return -1f;
            float dur = Mathf.Max(0f, Settings.sparkleDurationSec);
            if (dur <= 0f) return -1f;
            float p = (local - start) / dur;
            return p < 1f ? p : -1f;
        }

        /// <summary>
        /// 컷 cut 의 번개 시각 (컷 시작 뒤 초, T-083). 컷 길이가 duration 보다 줄었으면 같은 비율로 당기고,
        /// 컷 길이 안(0 이상, 길이 미만)에 드는 것만 오름차순으로 돌려준다.
        /// </summary>
        public List<float> LightningTimesOf(int cut)
        {
            var result = new List<float>();
            var page = cut >= 0 && cut < CutCount ? Pages[cut] : null;
            if (page == null || !page.HasLightning) return result;
            float len = _lengths[cut];
            float ratio = page.duration > 0f ? len / page.duration : 1f;
            foreach (var t in page.lightningTimes)
            {
                float s = t * ratio;
                if (s >= 0f && s < len) result.Add(s);
            }
            result.Sort();
            return result;
        }

        /// <summary>
        /// 컷 cut 안 local 초의 번개 흰 화면 알파. 번개 시각마다 lightningRiseSec 동안 0→최대, lightningFallSec 동안 최대→0.
        /// 여러 번개가 겹치면 큰 값.
        /// </summary>
        public float FlashAlphaAt(int cut, float local)
        {
            var page = cut >= 0 && cut < CutCount ? Pages[cut] : null;
            if (page == null || !page.HasLightning) return 0f;
            float max = Mathf.Clamp01(Settings.lightningMaxAlpha);
            float rise = Mathf.Max(0f, Settings.lightningRiseSec);
            float fall = Mathf.Max(0f, Settings.lightningFallSec);
            float best = 0f;
            foreach (var s in LightningTimesOf(cut))
            {
                float dt = local - s;
                float a;
                if (dt < 0f) continue;
                if (dt < rise) a = dt / rise;
                else if (dt <= rise + fall) a = fall > 0f ? 1f - (dt - rise) / fall : (dt <= rise ? 1f : 0f);
                else continue;
                if (a > best) best = a;
            }
            return best * max;
        }

        /// <summary>시간 time 에 보여 줄 대사 줄 (말하는 사람·문구·표정).</summary>
        public OpeningScript.Line LineAt(float time)
        {
            var f = Evaluate(time);
            return f.CutIndex >= 0 ? Pages[f.CutIndex]?.GetLine(f.LineIndex) : null;
        }
    }
}
