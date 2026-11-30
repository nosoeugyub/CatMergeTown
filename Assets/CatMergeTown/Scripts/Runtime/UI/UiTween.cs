using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 외부 트윈 라이브러리 없이 쓰는 UI 연출 도우미 (T-087 손맛).
    /// - 실제 시간(unscaled)으로 움직인다 (일시정지·증강 화면 timeScale 과 상관없이).
    /// - 같은 대상·같은 채널(scale/move)에 새 트윈을 걸면 이전 트윈을 멈춘다.
    /// - 플레이 중이 아니면(에디트 모드 테스트) 즉시 끝 값으로 맞춘다 → 기존 테스트의 즉시 반영 기대를 깨지 않는다.
    /// </summary>
    public static class UiTween
    {
        // ───────── 이징 ─────────

        public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);
        public static float OutCubic(float t) { float u = 1f - t; return 1f - u * u * u; }
        public static float InOutSine(float t) => -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;

        /// <summary>살짝 넘쳤다가 돌아오는 이징 (팝인).</summary>
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        // ───────── 실행기 ─────────

        private sealed class Runner : MonoBehaviour { }

        private static Runner _runner;
        private static readonly Dictionary<(int, int), Coroutine> Running = new Dictionary<(int, int), Coroutine>();

        private const int ChScale = 0, ChMove = 1, ChLoop = 2, ChAlpha = 3;

        public static bool Live => Application.isPlaying;

        private static Runner GetRunner()
        {
            if (_runner != null) return _runner;
            var go = new GameObject("[UiTween]") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
            return _runner;
        }

        private static void Start(UnityEngine.Object target, int channel, IEnumerator routine)
        {
            var key = (target.GetInstanceID(), channel);
            Stop(key);
            var runner = GetRunner();
            Running[key] = runner.StartCoroutine(Wrap(key, routine));
        }

        private static IEnumerator Wrap((int, int) key, IEnumerator routine)
        {
            yield return routine;
            Running.Remove(key);
        }

        private static void Stop((int, int) key)
        {
            if (Running.TryGetValue(key, out var co))
            {
                if (co != null && _runner != null) _runner.StopCoroutine(co);
                Running.Remove(key);
            }
        }

        /// <summary>대상의 모든 트윈을 멈춘다 (값은 그 자리에서 멈춤).</summary>
        public static void Kill(UnityEngine.Object target)
        {
            if (target == null) return;
            int id = target.GetInstanceID();
            Stop((id, ChScale));
            Stop((id, ChMove));
            Stop((id, ChLoop));
            Stop((id, ChAlpha));
        }

        private static IEnumerator Timeline(float duration, float delay, Func<bool> alive, Action<float> step)
        {
            if (delay > 0f)
            {
                float d = 0f;
                while (d < delay) { if (!alive()) yield break; d += Time.unscaledDeltaTime; yield return null; }
            }
            float t = 0f;
            while (t < duration)
            {
                if (!alive()) yield break;
                step(t / duration);
                yield return null;
                t += Time.unscaledDeltaTime;
            }
            if (alive()) step(1f);
        }

        // ───────── 크기 ─────────

        public static void ScaleTo(Transform t, float to, float duration, Func<float, float> ease = null, float delay = 0f)
        {
            if (t == null) return;
            var target = new Vector3(to, to, 1f);
            if (!Live || duration <= 0f) { Kill(t); t.localScale = target; return; }
            ease ??= OutQuad;
            var from = t.localScale;
            Start(t, ChScale, Timeline(duration, delay, () => t != null,
                p => t.localScale = Vector3.LerpUnclamped(from, target, ease(p))));
        }

        /// <summary>크기를 from 에서 to 로 (팝인: from 0 → to 1, OutBack).</summary>
        public static void ScaleFromTo(Transform t, float from, float to, float duration, Func<float, float> ease = null, float delay = 0f)
        {
            if (t == null) return;
            if (!Live || duration <= 0f) { Kill(t); t.localScale = new Vector3(to, to, 1f); return; }
            t.localScale = new Vector3(from, from, 1f);
            ScaleTo(t, to, duration, ease, delay);
        }

        /// <summary>
        /// 눌렀다 튕기는 펀치 (1 → 1+amount → 1, 감쇠 진동). 머지 결과·재화 도착·버튼 떼기에 쓴다.
        /// squash 가 true 면 가로·세로를 엇갈리게 (말랑한 느낌).
        /// </summary>
        public static void Punch(Transform t, float amount = 0.2f, float duration = 0.3f, bool squash = false, float baseScale = 1f)
        {
            if (t == null) return;
            if (!Live) { t.localScale = new Vector3(baseScale, baseScale, 1f); return; }
            Start(t, ChScale, Timeline(duration, 0f, () => t != null, p =>
            {
                float decay = 1f - p;
                float wave = Mathf.Sin(p * Mathf.PI * 3f) * amount * decay * decay;
                float sx = baseScale * (1f + wave);
                float sy = baseScale * (1f + (squash ? -wave * 0.8f : wave));
                t.localScale = new Vector3(sx, sy, 1f);
            }));
        }

        /// <summary>계속 숨쉬듯 커졌다 작아진다 (납품 가능 버튼). StopLoop 로 끈다.</summary>
        public static void PulseLoop(Transform t, float amount = 0.06f, float period = 0.9f, float baseScale = 1f)
        {
            if (t == null || !Live) return;
            Start(t, ChLoop, PulseRoutine(t, amount, period, baseScale));
        }

        private static IEnumerator PulseRoutine(Transform t, float amount, float period, float baseScale)
        {
            float time = 0f;
            while (t != null)
            {
                float s = baseScale * (1f + amount * (0.5f - 0.5f * Mathf.Cos(time / period * Mathf.PI * 2f)));
                t.localScale = new Vector3(s, s, 1f);
                time += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        public static bool IsLooping(Transform t) => t != null && Running.ContainsKey((t.GetInstanceID(), ChLoop));

        public static void StopLoop(Transform t, float baseScale = 1f)
        {
            if (t == null) return;
            Stop((t.GetInstanceID(), ChLoop));
            t.localScale = new Vector3(baseScale, baseScale, 1f);
        }

        // ───────── 위치 ─────────

        public static void MoveAnchored(RectTransform rt, Vector2 to, float duration, Func<float, float> ease = null, float delay = 0f)
        {
            if (rt == null) return;
            if (!Live || duration <= 0f) { Stop((rt.GetInstanceID(), ChMove)); rt.anchoredPosition = to; return; }
            ease ??= OutCubic;
            var from = rt.anchoredPosition;
            Start(rt, ChMove, Timeline(duration, delay, () => rt != null,
                p => rt.anchoredPosition = Vector2.LerpUnclamped(from, to, ease(p))));
        }

        public static bool IsMoving(RectTransform rt) => rt != null && Running.ContainsKey((rt.GetInstanceID(), ChMove));

        /// <summary>월드 좌표 포물선 이동 (재화 날아가기). 끝나면 onArrive.</summary>
        public static void FlyArc(Transform t, Vector3 from, Vector3 to, float height, float duration, float delay, Action onArrive)
        {
            if (t == null) return;
            if (!Live) { t.position = to; onArrive?.Invoke(); return; }
            t.position = from;
            Start(t, ChMove, FlyRoutine(t, from, to, height, duration, delay, onArrive));
        }

        private static IEnumerator FlyRoutine(Transform t, Vector3 from, Vector3 to, float height, float duration, float delay, Action onArrive)
        {
            yield return Timeline(duration, delay, () => t != null, p =>
            {
                float e = InOutSine(p);
                var pos = Vector3.LerpUnclamped(from, to, e);
                pos.y += Mathf.Sin(p * Mathf.PI) * height;
                t.position = pos;
            });
            if (t != null) onArrive?.Invoke();
        }

        // ───────── 투명도 ─────────

        public static void Fade(CanvasGroup g, float to, float duration, float delay = 0f)
        {
            if (g == null) return;
            if (!Live || duration <= 0f) { g.alpha = to; return; }
            float from = g.alpha;
            Start(g, ChAlpha, Timeline(duration, delay, () => g != null, p => g.alpha = Mathf.Lerp(from, to, p)));
        }

        /// <summary>숫자를 from → to 로 세어 올린다 (재화 카운트업).</summary>
        public static void CountTo(UnityEngine.Object owner, int from, int to, float duration, float delay, Action<int> apply)
        {
            if (owner == null) return;
            if (!Live || duration <= 0f || from == to) { Stop((owner.GetInstanceID(), ChAlpha)); apply(to); return; }
            Start(owner, ChAlpha, Timeline(duration, delay, () => owner != null,
                p => apply(Mathf.RoundToInt(Mathf.Lerp(from, to, OutCubic(p))))));
        }
    }
}
