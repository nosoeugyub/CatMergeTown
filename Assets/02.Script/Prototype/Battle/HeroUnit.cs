using System.Collections;
using UnityEngine;

namespace IdleRpg
{
    public enum HeroRole
    {
        Knight,
        Archer,
    }

    /// <summary>용병 한 명. 공격 타이밍/연출만 담당하고 데미지 수치는 BattleController가 정한다.</summary>
    public sealed class HeroUnit : MonoBehaviour
    {
        [SerializeField] private HeroRole role;
        [SerializeField] private UnitAnimator unitAnimator;
        [Tooltip("공격 애니메이션 시작 후 실제 타격까지의 지연")]
        [SerializeField] private float hitDelay = 0.25f;
        [Tooltip("공격 주기 배율 (궁수는 약간 빠르게 등)")]
        [SerializeField] private float intervalScale = 1f;
        [SerializeField] private Transform projectileOrigin;

        private float attackTimer;

        public HeroRole Role => role;
        public float IntervalScale => intervalScale;

        public void Setup(HeroRole heroRole, UnitAnimator anim, float delay, float scale)
        {
            role = heroRole;
            unitAnimator = anim;
            hitDelay = delay;
            intervalScale = scale;
        }

        /// <summary>매 프레임 호출. 공격할 때가 되면 true.</summary>
        public bool TickAttack(float deltaTime, float interval)
        {
            attackTimer += deltaTime;
            if (attackTimer < interval * intervalScale) return false;
            attackTimer = 0f;
            return true;
        }

        public void ResetTimer(float normalized = 0f) => attackTimer = normalized;

        public void Face(Vector3 worldPosition)
        {
            Vector3 dir = worldPosition - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(dir);
        }

        /// <summary>공격 모션 후 hitDelay 뒤 onHit 콜백.</summary>
        public void PerformAttack(EnemyUnit target, System.Action onHit, bool skill = false)
        {
            if (target == null) return;
            Face(target.transform.position);
            if (unitAnimator != null)
                unitAnimator.Play(skill ? UnitAnimator.Skill : role == HeroRole.Archer ? UnitAnimator.Shoot : UnitAnimator.Attack);
            StartCoroutine(HitAfterDelay(target, onHit));
        }

        public void PlayVictory()
        {
            if (unitAnimator != null) unitAnimator.Play(UnitAnimator.Victory);
        }

        private IEnumerator HitAfterDelay(EnemyUnit target, System.Action onHit)
        {
            if (role == HeroRole.Archer && target != null)
            {
                Vector3 from = projectileOrigin != null ? projectileOrigin.position : transform.position + Vector3.up * 0.8f;
                yield return ArrowFx.Fly(from, target.HitPoint, hitDelay);
            }
            else
            {
                yield return new WaitForSeconds(hitDelay);
            }
            if (target != null && target.IsAlive) onHit?.Invoke();
        }
    }
}
