using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.UI
{
    /// <summary>
    /// ScreenLayoutConfig 값을 CanvasScaler 에 적용한다 (Scale With Screen Size, 1080×1920 기준).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasScaler))]
    public class ScreenLayoutApplier : MonoBehaviour
    {
        [SerializeField] private ScreenLayoutConfig config;

        public ScreenLayoutConfig Config
        {
            get => config;
            set { config = value; Apply(); }
        }

        private void Awake()
        {
            Apply();
            if (Application.isPlaying && config != null && config.forcePortrait)
            {
                Screen.orientation = ScreenOrientation.Portrait;
            }
        }

        private void OnValidate()
        {
            Apply();
        }

        public void Apply()
        {
            if (config == null) return;
            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null) return;
            ApplyTo(scaler, config);
        }

        public static void ApplyTo(CanvasScaler scaler, ScreenLayoutConfig cfg)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.referenceResolution = cfg.referenceResolution;
            scaler.matchWidthOrHeight = cfg.matchWidthOrHeight;
            scaler.referencePixelsPerUnit = cfg.referencePixelsPerUnit;
        }
    }
}
