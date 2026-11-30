using System;
using CatMergeTown.Hud;
using CatMergeTown.UI;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 세로 화면 비율 1개 (T-049): 화면 픽셀 크기 + 안전 영역(픽셀, 노치·홈 바를 흉내 낸 값).
    /// 기획서(컨셉 §3)는 "1080×1920 시안 기준, 다양한 화면 비율·안전 영역 대응" 이고 기기 목록은 미정이므로
    /// 작업 정의의 16:9 ~ 20:9 를 대표하는 4가지로 둔다. 안전 영역 값은 흔한 기기 형태(펀치홀·노치+홈 바)를 흉내 낸 것.
    /// </summary>
    public sealed class LayoutRatio
    {
        public readonly string Name;
        public readonly Vector2 Screen;
        public readonly Rect SafeArea;

        public LayoutRatio(string name, Vector2 screen, Rect safeArea)
        {
            Name = name;
            Screen = screen;
            SafeArea = safeArea;
        }

        /// <summary>CanvasScaler(ScreenLayoutConfig) 가 만드는 캔버스 크기 (캔버스 단위).</summary>
        public Vector2 CanvasSize(ScreenLayoutConfig config) =>
            config != null
                ? BoardScreenLayout.CanvasSize(Screen, config.referenceResolution, config.matchWidthOrHeight)
                : Screen;

        /// <summary>안전 영역을 캔버스 단위로.</summary>
        public Rect SafeAreaInCanvas(ScreenLayoutConfig config)
        {
            var c = CanvasSize(config);
            var k = new Vector2(c.x / Screen.x, c.y / Screen.y);
            return Rect.MinMaxRect(SafeArea.xMin * k.x, SafeArea.yMin * k.y, SafeArea.xMax * k.x, SafeArea.yMax * k.y);
        }

        public override string ToString() => Name;

        /// <summary>16:9 · 18:9 · 19.5:9 · 20:9 (가로 1080).</summary>
        public static readonly LayoutRatio[] All =
        {
            new LayoutRatio("16x9", new Vector2(1080, 1920), new Rect(0, 0, 1080, 1920)),          // 노치 없음
            new LayoutRatio("18x9", new Vector2(1080, 2160), new Rect(0, 0, 1080, 2160 - 80)),      // 위 펀치홀 80
            new LayoutRatio("19_5x9", new Vector2(1080, 2340), new Rect(0, 66, 1080, 2340 - 66 - 110)), // 위 110 · 아래 홈 바 66
            new LayoutRatio("20x9", new Vector2(1080, 2400), new Rect(0, 96, 1080, 2400 - 96 - 130)),   // 위 130 · 아래 홈 바 96
        };
    }

    /// <summary>
    /// 화면 하나를 비율별로 올려 보는 임시 캔버스 (T-049 레이아웃 테스트). 그리지 않으므로 -nographics 에서도 같은 값이 나온다.
    /// World Space Canvas 를 캔버스 크기 그대로 두어(CanvasScaler 결과와 같은 크기) Game 뷰 크기와 상관없이 같은 값이 나온다.
    /// 화면 루트는 메인 씬과 같이 캔버스 바로 아래 + SafeAreaFitter(흉내 낸 안전 영역).
    /// </summary>
    public sealed class LayoutStage : IDisposable
    {
        public readonly LayoutRatio Ratio;
        public readonly GameObject CanvasObject;
        public readonly RectTransform Canvas;
        public readonly Vector2 CanvasSize;

        /// <summary>안전 영역 (캔버스 단위, 왼쪽 아래 원점).</summary>
        public readonly Rect SafeArea;

        public Rect FullScreen => new Rect(Vector2.zero, CanvasSize);

        public LayoutStage(LayoutRatio ratio, ScreenLayoutConfig config = null)
        {
            Ratio = ratio;
            if (config == null) config = AssetDatabase.LoadAssetAtPath<ScreenLayoutConfig>(CatMergeTownSceneBuilder.ConfigPath);
            CanvasSize = ratio.CanvasSize(config);
            SafeArea = ratio.SafeAreaInCanvas(config);

            CanvasObject = new GameObject("LayoutStageCanvas_" + ratio.Name, typeof(RectTransform), typeof(Canvas));
            CanvasObject.layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 0;
            var canvas = CanvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace; // 크기를 직접 정한다 (Overlay 는 Game 뷰 크기로 덮어쓴다)
            Canvas = (RectTransform)CanvasObject.transform;
            Canvas.pivot = Vector2.zero;
            Canvas.anchorMin = Canvas.anchorMax = Vector2.zero;
            Canvas.sizeDelta = CanvasSize;
            Canvas.position = Vector3.zero;
            Canvas.localScale = Vector3.one;
        }

        /// <summary>캔버스 바로 아래에 화면 루트(전체 화면 + SafeAreaFitter)를 만든다.</summary>
        public RectTransform AddScreenRoot(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = CanvasObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(Canvas, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            FitSafeArea(go.AddComponent<SafeAreaFitter>());
            return rt;
        }

        /// <summary>프리팹·씬 오브젝트를 화면 루트로 올린다 (SafeAreaFitter 가 있으면 흉내 낸 안전 영역으로 맞춘다).</summary>
        public RectTransform AddScreenRoot(GameObject source)
        {
            var go = UnityEngine.Object.Instantiate(source);
            go.name = source.name;
            go.layer = CanvasObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(Canvas, false);
            var fitter = go.GetComponent<SafeAreaFitter>();
            if (fitter == null) fitter = go.AddComponent<SafeAreaFitter>();
            FitSafeArea(fitter);
            return rt;
        }

        private void FitSafeArea(SafeAreaFitter fitter) => fitter.ApplySafeArea(Ratio.SafeArea, Ratio.Screen);

        /// <summary>t 의 사각형 (캔버스 왼쪽 아래 원점, 캔버스 단위).</summary>
        public Rect RectOf(RectTransform t) => SafeAreaMath.RectIn(t, Canvas);

        /// <summary>전체 화면 배경·덮개(FullBleedRect)를 지금 안전 영역 기준으로 다시 맞춘다.</summary>
        public void ApplyFullBleed() => FullBleedRect.ApplyAll(Canvas);

        public void Dispose()
        {
            if (CanvasObject != null) UnityEngine.Object.DestroyImmediate(CanvasObject);
        }
    }
}
