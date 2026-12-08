using System;
using System.Collections;
using Coffee.UIEffects;
using Coffee.UIExtensions;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 셰이더·파티클 UI 연출 (12-03, 깃 조사 1순위 도구 적용).
    /// - UIEffect (mob-sakai, MIT): 아이템 등장 디졸브, 머지 결과·보상 광택(샤이니).
    /// - ParticleEffectForUGUI (mob-sakai, MIT): 캔버스 안에서 그리는 반짝이 파티클 (카메라·렌더텍스처 없이).
    /// 규칙은 UiTween 과 같다: 실제 시간(unscaled)으로 돌고, 플레이 중이 아니면(에디트 모드 테스트) 아무것도 하지 않는다.
    /// 텍스처(디졸브 노이즈·광택 그라데이션·반짝이 점)는 리소스 없이 코드로 만든다.
    /// </summary>
    public static class UiFx
    {
        /// <summary>디졸브 가장자리 색 (크레용 톤 따뜻한 노랑).</summary>
        public static readonly Color DissolveEdge = new Color(1f, 0.82f, 0.35f, 1f);

        /// <summary>광택 색.</summary>
        public static readonly Color ShineColor = new Color(1f, 0.97f, 0.8f, 1f);

        /// <summary>반짝이 기본 색 (금빛).</summary>
        public static readonly Color SparkleGold = new Color(1f, 0.86f, 0.4f, 1f);

        /// <summary>UIParticle.scale. 파티클 크기·속도는 캔버스 단위 ÷ 이 값으로 넣는다 (픽셀 단위로 넣으면 최대 크기 제한에 걸려 안 보인다).</summary>
        public const float ParticleScale = 100f;

        private static Texture2D _noise, _gradient, _dot;
        private static Material _particleMat;

        private static bool Live => UiTween.Live;

        // ───────── UIEffect: 디졸브 등장 ─────────

        /// <summary>그림이 노이즈 모양으로 녹아 나타난다 (가장자리는 노랗게 빛남). 끝나면 효과를 떼어 원래 재질로 돌아간다.</summary>
        public static void DissolveIn(Graphic g, float duration = 0.35f, float delay = 0f)
        {
            if (!Live || g == null) return;
            var fx = Ensure(g);
            ConfigureDissolve(fx);
            fx.transitionRate = 1f;
            Run(g, Animate(fx, delay, duration, t => fx.transitionRate = 1f - UiTween.OutQuad(t)));
        }

        // ───────── UIEffect: 광택 ─────────

        /// <summary>대각선 빛줄기가 한 번 훑고 지나간다 (머지 결과·보상 아이콘).</summary>
        public static void ShineOnce(Graphic g, float duration = 0.5f, float delay = 0f)
        {
            if (!Live || g == null) return;
            var fx = SetupShine(g);
            fx.transitionRate = 0f;
            Run(g, Animate(fx, delay, duration, t => fx.transitionRate = Mathf.Lerp(0f, 1f, UiTween.InOutSine(t))));
        }

        /// <summary>
        /// 광택이 interval 마다 훑고 지나가길 되풀이한다 (납품 버튼처럼 "눌러 줘" 표시). StopShine 으로 멈춘다.
        /// </summary>
        public static void ShineLoop(Graphic g, float sweep = 0.6f, float interval = 1.4f)
        {
            if (!Live || g == null) return;
            var fx = SetupShine(g);
            fx.transitionRate = 0f;
            Run(g, LoopShine(fx, sweep, interval));
        }

        /// <summary>광택(또는 진행 중인 UIEffect 연출)을 멈추고 효과를 뗀다.</summary>
        public static void StopShine(Graphic g)
        {
            if (g == null) return;
            Stop(g);
            var fx = g.GetComponent<UIEffect>();
            if (fx != null) DestroySafe(fx);
        }

        /// <summary>디졸브 설정 (에디터의 셰이더 변형 등록도 같은 설정을 쓴다).</summary>
        public static void ConfigureDissolve(UIEffect fx)
        {
            fx.transitionFilter = TransitionFilter.Dissolve;
            fx.transitionTexture = Noise();
            fx.transitionWidth = 0.12f;
            fx.transitionSoftness = 0.5f;
            fx.transitionColorFilter = ColorFilter.Additive;
            fx.transitionColor = DissolveEdge;
        }

        private static UIEffect SetupShine(Graphic g)
        {
            var fx = Ensure(g);
            ConfigureShine(fx);
            return fx;
        }

        /// <summary>광택 설정 (에디터의 셰이더 변형 등록도 같은 설정을 쓴다).</summary>
        public static void ConfigureShine(UIEffect fx)
        {
            fx.transitionFilter = TransitionFilter.Shiny;
            fx.transitionTexture = Gradient();
            fx.transitionRotation = 30f;
            fx.transitionWidth = 0.18f;
            fx.transitionSoftness = 0.8f;
            fx.transitionColorFilter = ColorFilter.Additive;
            fx.transitionColor = ShineColor;
        }

        private static IEnumerator LoopShine(UIEffect fx, float sweep, float interval)
        {
            while (fx != null)
            {
                float t = 0f;
                while (t < sweep && fx != null)
                {
                    t += Time.unscaledDeltaTime;
                    fx.transitionRate = UiTween.InOutSine(Mathf.Clamp01(t / sweep));
                    yield return null;
                }
                if (fx == null) yield break;
                fx.transitionRate = 0f;
                yield return new WaitForSecondsRealtime(interval);
            }
        }

        // ───────── ParticleEffectForUGUI: 반짝이 ─────────

        /// <summary>
        /// worldPos 에서 금빛 점들이 사방으로 튀었다 사라진다 (머지 결과·코인 도착). size = 기준 크기(캔버스 단위, 보통 칸 크기).
        /// 끝나면 스스로 지워진다.
        /// </summary>
        public static UIParticle SparkleBurst(Transform layer, Vector3 worldPos, float size, Color color, int count = 14)
        {
            if (!Live || layer == null) return null;
            var p = NewParticle("FxSparkle", layer, worldPos, out var ps);
            size /= ParticleScale; // 파티클은 작은 월드 단위로 만들고 UIParticle.scale 로 키운다 (패키지 권장)
            var main = ps.main;
            main.duration = 0.6f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(size * 1.2f, size * 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.12f, size * 0.26f);
            main.startColor = color;
            main.gravityModifier = 0f;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = size * 0.15f;
            Shrink(ps);
            ps.Play();
            UnityEngine.Object.Destroy(p.gameObject, 1.2f);
            return p;
        }

        /// <summary>
        /// target 을 따라다니며 반짝이 꼬리를 남긴다 (날아가는 코인). target 이 지워지면 남은 점이 사라진 뒤 함께 지워진다.
        /// </summary>
        public static UIParticle AttachTrail(RectTransform target, float size, Color color)
        {
            if (!Live || target == null) return null;
            var layer = target.parent;
            var p = NewParticle("FxTrail", layer, target.position, out var ps);
            size /= ParticleScale;
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World; // 지나간 자리에 남는다
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, size * 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.15f, size * 0.3f);
            main.startColor = color;
            var emission = ps.emission;
            emission.rateOverTime = 28f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = size * 0.2f;
            Shrink(ps);
            p.positionMode = UIParticle.PositionMode.Absolute;
            ps.Play();
            p.gameObject.AddComponent<FollowThenFade>().Init(target, ps);
            return p;
        }

        private static UIParticle NewParticle(string name, Transform layer, Vector3 worldPos, out ParticleSystem ps)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layer.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(layer, false);
            rt.SetAsLastSibling();
            rt.position = worldPos;
            rt.localScale = Vector3.one;

            var psGo = new GameObject("PS");
            psGo.layer = go.layer;
            psGo.transform.SetParent(rt, false);
            ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 64;
            var renderer = psGo.GetComponent<ParticleSystemRenderer>();
            renderer.material = ParticleMaterial();
            renderer.maxParticleSize = 5f; // 기본 0.5(굽는 카메라 화면 비율)면 점이 잘려 안 보일 수 있다
            // UIParticle 은 텍스처를 스프라이트 시트에서 읽는다 (재질 텍스처가 아니라)
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Sprites;
            tsa.AddSprite(DotSprite());

            var p = go.AddComponent<UIParticle>();
            p.raycastTarget = false;
            p.scale = ParticleScale;
            p.RefreshParticles();
            return p;
        }

        /// <summary>점이 수명 끝으로 갈수록 작아지고 투명해진다.</summary>
        private static void Shrink(ParticleSystem ps)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new UnityEngine.Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
        }

        /// <summary>코인을 따라가다가 코인이 사라지면 방출을 멈추고 남은 점이 사라진 뒤 지운다.</summary>
        private sealed class FollowThenFade : MonoBehaviour
        {
            private Transform _target;
            private ParticleSystem _ps;
            private bool _stopped;

            public void Init(Transform target, ParticleSystem ps) { _target = target; _ps = ps; }

            private void LateUpdate()
            {
                if (_target != null)
                {
                    transform.position = _target.position;
                    return;
                }
                if (_stopped) return;
                _stopped = true;
                if (_ps != null) _ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(gameObject, 0.5f);
            }
        }

        // ───────── 내부 ─────────

        private static UIEffect Ensure(Graphic g)
        {
            Stop(g);
            var fx = g.GetComponent<UIEffect>();
            if (fx == null) fx = g.gameObject.AddComponent<UIEffect>();
            fx.enabled = true;
            return fx;
        }

        private sealed class Runner : MonoBehaviour { }

        private static Runner _runner;

        private static Runner GetRunner()
        {
            if (_runner != null) return _runner;
            var go = new GameObject("[UiFx]") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
            return _runner;
        }

        private static readonly System.Collections.Generic.Dictionary<int, Coroutine> Running =
            new System.Collections.Generic.Dictionary<int, Coroutine>();

        private static void Run(Graphic g, IEnumerator routine)
        {
            int id = g.GetInstanceID();
            Stop(g);
            Running[id] = GetRunner().StartCoroutine(Wrap(id, routine));
        }

        private static IEnumerator Wrap(int id, IEnumerator routine)
        {
            yield return routine;
            Running.Remove(id);
        }

        private static void Stop(Graphic g)
        {
            int id = g.GetInstanceID();
            if (Running.TryGetValue(id, out var co))
            {
                if (co != null && _runner != null) _runner.StopCoroutine(co);
                Running.Remove(id);
            }
        }

        /// <summary>delay 뒤 duration 동안 apply(0→1)를 부르고, 끝나면 효과를 떼어 원래 재질(배칭)로 돌아간다.</summary>
        private static IEnumerator Animate(UIEffect fx, float delay, float duration, Action<float> apply)
        {
            apply(0f);
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            float t = 0f;
            while (t < duration && fx != null)
            {
                t += Time.unscaledDeltaTime;
                apply(Mathf.Clamp01(t / duration));
                yield return null;
            }
            if (fx != null) DestroySafe(fx);
        }

        private static void DestroySafe(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        // ───────── 코드로 만드는 텍스처 ─────────

        /// <summary>디졸브 모양 (부드러운 값 노이즈, 알파 채널).</summary>
        public static Texture2D Noise()
        {
            if (_noise != null) return _noise;
            const int n = 128;
            _noise = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "UiFx_Noise" };
            var px = new Color32[n * n];
            var rnd = new System.Random(1203);
            const int g = 8; // 격자
            var lattice = new float[g * g];
            for (int i = 0; i < lattice.Length; i++) lattice[i] = (float)rnd.NextDouble();
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float v = 0f, amp = 0.6f, freq = 1f;
                for (int o = 0; o < 3; o++)
                {
                    float fx = x * g * freq / n, fy = y * g * freq / n;
                    int x0 = (int)fx, y0 = (int)fy;
                    float tx = fx - x0, ty = fy - y0;
                    tx = tx * tx * (3 - 2 * tx);
                    ty = ty * ty * (3 - 2 * ty);
                    float a = lattice[(y0 % g) * g + x0 % g], b = lattice[(y0 % g) * g + (x0 + 1) % g];
                    float c = lattice[((y0 + 1) % g) * g + x0 % g], d = lattice[((y0 + 1) % g) * g + (x0 + 1) % g];
                    v += amp * Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
                    amp *= 0.5f;
                    freq *= 2f;
                }
                byte al = (byte)Mathf.Clamp(v / 1.05f * 255f, 0f, 255f);
                px[y * n + x] = new Color32(255, 255, 255, al);
            }
            _noise.SetPixels32(px);
            _noise.Apply();
            return _noise;
        }

        /// <summary>광택이 훑는 방향 (왼쪽 0 → 오른쪽 1, 알파 채널).</summary>
        public static Texture2D Gradient()
        {
            if (_gradient != null) return _gradient;
            const int n = 64;
            _gradient = new Texture2D(n, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "UiFx_Gradient" };
            var px = new Color32[n * 4];
            for (int y = 0; y < 4; y++)
            for (int x = 0; x < n; x++)
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * x / (n - 1)));
            _gradient.SetPixels32(px);
            _gradient.Apply();
            return _gradient;
        }

        /// <summary>반짝이 점 (가운데가 밝은 부드러운 별빛).</summary>
        public static Texture2D Dot()
        {
            if (_dot != null) return _dot;
            const int n = 64;
            _dot = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "UiFx_Dot" };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float core = Mathf.Clamp01(1f - d);
                core *= core;
                // 가는 십자 빛 (별 반짝임)
                float cross = Mathf.Clamp01(1f - Mathf.Abs(dx) * 8f) * Mathf.Clamp01(1f - Mathf.Abs(dy)) +
                              Mathf.Clamp01(1f - Mathf.Abs(dy) * 8f) * Mathf.Clamp01(1f - Mathf.Abs(dx));
                float a = Mathf.Clamp01(core + cross * 0.6f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            _dot.SetPixels32(px);
            _dot.Apply();
            return _dot;
        }

        private static Sprite _raysSprite;

        /// <summary>
        /// 축하 빛줄기 (가운데에서 사방으로 뻗는 12줄, 바깥으로 갈수록 흐려짐). 완료 팝업 뒤에서 천천히 돈다 (12-08).
        /// </summary>
        public static Sprite RaysSprite()
        {
            if (_raysSprite != null) return _raysSprite;
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "UiFx_Rays" };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float ray = Mathf.Clamp01((Mathf.Cos(ang * 12f) - 0.35f) / 0.65f); // 12줄
                float fade = Mathf.Clamp01(1f - d);
                float core = Mathf.Clamp01(1f - d * 2.2f);
                float a = Mathf.Clamp01(ray * fade * fade * 0.9f + core * core * 0.8f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(px);
            t.Apply();
            _raysSprite = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            _raysSprite.name = "UiFx_Rays";
            return _raysSprite;
        }

        private static Sprite _dotSprite;

        /// <summary>반짝이 점 스프라이트 (UIParticle 스프라이트 시트용).</summary>
        public static Sprite DotSprite()
        {
            if (_dotSprite != null) return _dotSprite;
            var t = Dot();
            _dotSprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
            _dotSprite.name = "UiFx_Dot";
            return _dotSprite;
        }

        /// <summary>반짝이 재질: 기본 UI 셰이더(빌드에 항상 포함) + 점 텍스처.</summary>
        public static Material ParticleMaterial()
        {
            if (_particleMat != null) return _particleMat;
            _particleMat = new Material(Canvas.GetDefaultCanvasMaterial()) { name = "UiFx_Particle", mainTexture = Dot() };
            return _particleMat;
        }
    }
}
