using UnityEngine;

namespace IdleRpg
{
    /// <summary>카메라 뒤로 지나간 지형 조각을 앞쪽으로 옮겨 무한히 이어지는 길을 만든다.</summary>
    public sealed class ScrollingGround : MonoBehaviour
    {
        [SerializeField] private Transform[] segments;
        [SerializeField] private float segmentLength = 20f;
        [SerializeField] private Transform viewer;

        public void Setup(Transform[] parts, float length, Transform target)
        {
            segments = parts;
            segmentLength = length;
            viewer = target;
        }

        private void LateUpdate()
        {
            if (viewer == null || segments == null || segments.Length == 0) return;
            float total = segmentLength * segments.Length;
            foreach (Transform seg in segments)
            {
                if (seg == null) continue;
                // 조각 끝이 카메라보다 한 조각 이상 뒤에 있으면 맨 앞으로 이동
                if (seg.position.x + segmentLength < viewer.position.x - segmentLength)
                    seg.position += Vector3.right * total;
            }
        }
    }
}
