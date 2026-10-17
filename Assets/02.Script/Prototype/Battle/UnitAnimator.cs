using UnityEngine;

namespace IdleRpg
{
    /// <summary>
    /// 빌더가 생성한 IdleCat / IdleSD 컨트롤러를 상태 이름으로 재생한다.
    /// 이동은 Moving 파라미터(Idle↔Run), 공격 등은 원샷 상태로 재생 후 Idle로 복귀한다.
    /// 컨트롤러가 없으면 조용히 무시하므로 Animator 없는 임시 모델에도 붙일 수 있다.
    /// </summary>
    public sealed class UnitAnimator : MonoBehaviour
    {
        public const string Idle = "Idle";
        public const string Run = "Run";
        public const string Attack = "Attack";
        public const string Shoot = "Shoot";
        public const string Skill = "Skill";
        public const string Hit = "Hit";
        public const string Die = "Die";
        public const string Victory = "Victory";
        public const string MovingParam = "Moving";

        private static readonly int MovingHash = Animator.StringToHash(MovingParam);

        [SerializeField] private Animator animator;
        [SerializeField] private float crossFade = 0.08f;

        private bool moving;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        public void SetAnimator(Animator target) => animator = target;

        public void Play(string state)
        {
            if (!IsReady) return;
            int hash = Animator.StringToHash(state);
            if (!animator.HasState(0, hash)) return;
            animator.CrossFadeInFixedTime(hash, crossFade, 0, 0f);
        }

        public void SetMoving(bool value)
        {
            if (moving == value || !IsReady) return;
            moving = value;
            // IdleCat/IdleSD 컨트롤러에는 항상 Moving 파라미터가 있다 (IdleRpgSceneBuilder.CreateController)
            animator.SetBool(MovingHash, value);
        }

        private bool IsReady => animator != null && animator.runtimeAnimatorController != null && animator.isActiveAndEnabled;
    }
}
