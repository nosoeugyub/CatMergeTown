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
        private static readonly int IdleHash = Animator.StringToHash(Idle);
        private static readonly int RunHash = Animator.StringToHash(Run);

        [SerializeField] private Animator animator;
        [SerializeField] private float crossFade = 0.08f;
        [SerializeField] private SpriteRenderer spriteRenderer;

        private bool moving;
        private bool dead;
        private float actionTimer;
        private string action = Idle;
        private Vector3 initialScale;
        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private float phase;
        private Transform visualTransform;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            visualTransform = spriteRenderer != null ? spriteRenderer.transform : transform;
            initialScale = visualTransform.localScale;
            initialPosition = visualTransform.localPosition;
            initialRotation = visualTransform.localRotation;
            phase = Random.value * Mathf.PI * 2f;
        }

        public void SetAnimator(Animator target) => animator = target;

        public void Play(string state)
        {
            action = state;
            actionTimer = state == Die ? 999f : state == Victory ? 0.7f : state == Hit ? 0.2f : 0.32f;
            if (state == Die) dead = true;
            if (state == Idle) dead = false;
            if (!IsReady) return;
            int hash = Animator.StringToHash(state);
            if (!animator.HasState(0, hash)) return;
            animator.CrossFadeInFixedTime(hash, crossFade, 0, 0f);
        }

        public void SetMoving(bool value)
        {
            if (moving == value) return;
            moving = value;
            if (!IsReady) return;
            // IdleCat/IdleSD 컨트롤러에는 항상 Moving 파라미터가 있다 (IdleRpgSceneBuilder.CreateController)
            animator.SetBool(MovingHash, value);

            // 여러 유닛이 같은 프레임에 멈추거나 달리기 시작해도 박자가 맞지 않도록 무작위 위치에서 시작
            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
            if (!animator.IsInTransition(0) && (current.shortNameHash == IdleHash || current.shortNameHash == RunHash))
                animator.CrossFade(value ? RunHash : IdleHash, 0.12f, 0, Random.value);
        }

        /// <summary>유닛마다 재생 속도와 시작 위치를 다르게 해서 모두 똑같이 움직이지 않게 한다.</summary>
        public void Desync()
        {
            phase = Random.value * Mathf.PI * 2f;
            if (!IsReady) return;
            animator.speed = Random.Range(0.9f, 1.1f);
            if (animator.HasState(0, IdleHash)) animator.Play(IdleHash, 0, Random.value);
        }

        /// <summary>Sprite 캐릭터는 프레임 애니메이션 대신 가벼운 2D 모션으로 상태를 표현한다.</summary>
        private void Update()
        {
            if (spriteRenderer == null) return;
            float dt = Time.deltaTime;
            phase += dt * (moving ? 13f : 3f);
            if (!dead) actionTimer = Mathf.Max(0f, actionTimer - dt);
            float bob = moving ? Mathf.Abs(Mathf.Sin(phase)) * 0.12f : Mathf.Sin(phase) * 0.035f;
            float pulse = actionTimer > 0f && action != Die ? Mathf.Sin((1f - actionTimer) * 22f) * 0.09f : 0f;
            visualTransform.localPosition = initialPosition + Vector3.up * bob;
            if (!dead) visualTransform.localScale = initialScale * (1f + pulse);
            visualTransform.localRotation = dead
                ? Quaternion.Euler(0f, 0f, -78f)
                : initialRotation;
            spriteRenderer.color = action == Hit && actionTimer > 0f && Mathf.FloorToInt(actionTimer * 24f) % 2 == 0
                ? new Color(1f, 0.55f, 0.55f, 1f)
                : Color.white;
        }

        private bool IsReady => animator != null && animator.runtimeAnimatorController != null && animator.isActiveAndEnabled;
    }
}
