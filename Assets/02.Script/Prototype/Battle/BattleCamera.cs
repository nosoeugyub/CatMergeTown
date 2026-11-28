using UnityEngine;

namespace IdleRpg
{
    /// <summary>2D 횡스크롤 전장을 따라가며 세로 화면에 전투 범위를 맞춘다.</summary>
    public sealed class BattleCamera : MonoBehaviour
    {
        [SerializeField] private BattleController battle;
        [SerializeField] private Vector3 offset = new Vector3(0f, 0f, -20f);
        [SerializeField] private float followSharpness = 3f;
        [Tooltip("화면 좌우 여백 (월드 단위)")]
        [SerializeField] private float margin = 1.4f;
        [SerializeField] private float minSize = 8f;
        [SerializeField] private float maxSize = 15f;

        private Camera cam;
        private float viewSize = 9.5f;

        public void Setup(BattleController target, Vector3 cameraOffset)
        {
            battle = target;
            offset = cameraOffset;
        }

        private void Awake() => cam = GetComponent<Camera>();

        private void LateUpdate()
        {
            if (battle == null) return;
            if (cam == null) cam = GetComponent<Camera>();
            if (cam == null) return;
            cam.orthographic = true;

            float centerX = battle.FocusPoint.x;
            float targetSize = minSize;
            if (battle.TryGetCombatBounds(out float minX, out float maxX))
            {
                centerX = (minX + maxX) * 0.5f;
                float halfWidth = (maxX - minX) * 0.5f + margin;
                targetSize = Mathf.Clamp(halfWidth / Mathf.Max(0.2f, cam.aspect) + 1f, minSize, maxSize);
            }

            float k = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            viewSize = Mathf.Lerp(viewSize, targetSize, k);
            cam.orthographicSize = viewSize;
            Vector3 goal = new Vector3(centerX, battle.FocusPoint.y - 4.5f, offset.z);
            transform.position = Vector3.Lerp(transform.position, goal, k);
            transform.rotation = Quaternion.identity;
        }
    }
}
