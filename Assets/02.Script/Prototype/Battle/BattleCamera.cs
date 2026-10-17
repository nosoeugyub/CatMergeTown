using UnityEngine;

namespace IdleRpg
{
    /// <summary>파티 진행 방향(x)으로만 따라가는 카메라.</summary>
    public sealed class BattleCamera : MonoBehaviour
    {
        [SerializeField] private BattleController battle;
        [SerializeField] private Vector3 offset = new Vector3(0f, 9f, -22f);
        [SerializeField] private float followSharpness = 3f;

        public void Setup(BattleController target, Vector3 cameraOffset)
        {
            battle = target;
            offset = cameraOffset;
        }

        private void LateUpdate()
        {
            if (battle == null) return;
            Vector3 goal = new Vector3(battle.FocusPoint.x, 0f, 0f) + offset;
            transform.position = Vector3.Lerp(transform.position, goal, 1f - Mathf.Exp(-followSharpness * Time.deltaTime));
        }
    }
}
