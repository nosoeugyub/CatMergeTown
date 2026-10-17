using UnityEngine;

namespace IdleRpg
{
    /// <summary>
    /// 전투에 참여한 영웅과 적이 모두 화면 안에 들어오도록 x 중심과 거리(줌)를 맞추는 카메라.
    /// 세로 화면은 가로 시야가 좁아서, 적이 멀리 서 있으면 조금 뒤로 빠진다.
    /// </summary>
    public sealed class BattleCamera : MonoBehaviour
    {
        [SerializeField] private BattleController battle;
        [SerializeField] private Vector3 offset = new Vector3(0f, 9f, -22f);
        [SerializeField] private float followSharpness = 3f;
        [Tooltip("화면 좌우 여백 (월드 단위)")]
        [SerializeField] private float margin = 1.4f;
        [Tooltip("offset 길이 대비 최소/최대 거리 배율")]
        [SerializeField] private float minZoom = 0.85f;
        [SerializeField] private float maxZoom = 1.5f;

        private Camera cam;
        private float zoom = 1f;

        public void Setup(BattleController target, Vector3 cameraOffset)
        {
            battle = target;
            offset = cameraOffset;
        }

        private void Awake() => cam = GetComponent<Camera>();

        private void LateUpdate()
        {
            if (battle == null) return;

            float centerX = battle.FocusPoint.x;
            float targetZoom = 1f;
            if (battle.TryGetCombatBounds(out float minX, out float maxX) && cam != null)
            {
                centerX = (minX + maxX) * 0.5f;
                float halfWidth = (maxX - minX) * 0.5f + margin;
                // 전장 라인(z=0)에서 halfWidth를 보여주려면 필요한 거리
                float tanHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
                float needed = halfWidth / Mathf.Max(0.01f, tanHalf);
                targetZoom = Mathf.Clamp(needed / offset.magnitude, minZoom, maxZoom);
            }

            float k = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            zoom = Mathf.Lerp(zoom, targetZoom, k);
            Vector3 goal = new Vector3(centerX, 0f, 0f) + offset * zoom;
            transform.position = Vector3.Lerp(transform.position, goal, k);
        }
    }
}
