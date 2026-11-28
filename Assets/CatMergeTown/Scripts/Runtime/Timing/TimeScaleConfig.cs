using UnityEngine;

namespace CatMergeTown.Timing
{
    /// <summary>
    /// 시간 배율 설정 (메커닉 §3 time_scale, 조정 주체 = 빌드 설정).
    /// - 개발·QA 빌드: 처음 실행 시 devDefaultScale(10), 디버그 메뉴에서 minScale~maxScale(1~60).
    /// - 출시 빌드: 항상 1 (실제 시간 그대로). 이 에셋 값과 무관하게 고정된다.
    /// 에셋 위치: Assets/CatMergeTown/Resources/CatMergeTown/TimeScaleConfig.asset
    /// (메뉴 CatMergeTown/Setup/Create Time Scale Config 또는 에디터 로드 시 자동 생성)
    /// </summary>
    [CreateAssetMenu(fileName = "TimeScaleConfig", menuName = "CatMergeTown/Time Scale Config")]
    public class TimeScaleConfig : ScriptableObject
    {
        [Tooltip("개발·QA 빌드를 처음 실행했을 때의 시간 배율")]
        public float devDefaultScale = 10f;

        [Tooltip("디버그 메뉴에서 지정할 수 있는 최소 배율")]
        public float minScale = 1f;

        [Tooltip("디버그 메뉴에서 지정할 수 있는 최대 배율")]
        public float maxScale = 60f;

        public float Clamp(float scale)
        {
            if (float.IsNaN(scale)) return devDefaultScale;
            return Mathf.Clamp(scale, minScale, maxScale);
        }

        private void OnValidate()
        {
            if (minScale < 1f) minScale = 1f;
            if (maxScale < minScale) maxScale = minScale;
            devDefaultScale = Mathf.Clamp(devDefaultScale, minScale, maxScale);
        }
    }
}
