using UnityEngine;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 세로 화면 기준값 (컨셉 §3: 1080×1920 시안 기준, 다양한 비율·안전 영역 대응).
    /// 수치는 코드에 두지 않고 이 에셋(Assets/CatMergeTown/Data/ScreenLayoutConfig.asset)에서 읽는다.
    /// </summary>
    [CreateAssetMenu(fileName = "ScreenLayoutConfig", menuName = "CatMergeTown/Screen Layout Config")]
    public class ScreenLayoutConfig : ScriptableObject
    {
        [Tooltip("UI 시안 기준 해상도 (CanvasScaler.referenceResolution)")]
        public Vector2 referenceResolution = new Vector2(1080f, 1920f);

        [Tooltip("CanvasScaler.matchWidthOrHeight. 0 = 가로 기준, 1 = 세로 기준")]
        [Range(0f, 1f)]
        public float matchWidthOrHeight = 0f;

        [Tooltip("CanvasScaler.referencePixelsPerUnit")]
        public float referencePixelsPerUnit = 100f;

        [Tooltip("씬 진입 시 화면 방향을 세로로 고정할지")]
        public bool forcePortrait = true;
    }
}
