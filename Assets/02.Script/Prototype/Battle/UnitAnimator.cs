using UnityEngine;

namespace IdleRpg
{
    /// <summary>
    /// IdleUnit.controller(빌더가 생성) 상태 이름으로 애니메이션을 재생한다.
    /// 상태가 없으면 조용히 무시하므로 Animator 없는 임시 모델에도 붙일 수 있다.
    /// </summary>
    public sealed class UnitAnimator : MonoBehaviour
    {
        public const string Idle = "Idle";
        public const string Attack = "Attack";
        public const string Shoot = "Shoot";
        public const string Skill = "Skill";
        public const string Hit = "Hit";
        public const string Die = "Die";
        public const string Victory = "Victory";

        [SerializeField] private Animator animator;
        [SerializeField] private float crossFade = 0.08f;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        public void Play(string state)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            int hash = Animator.StringToHash(state);
            if (!animator.HasState(0, hash)) return;
            animator.CrossFadeInFixedTime(hash, crossFade, 0, 0f);
        }

        public void SetAnimator(Animator target) => animator = target;
    }
}
