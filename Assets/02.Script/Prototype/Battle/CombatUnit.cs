using System;
using System.Collections;
using UnityEngine;

namespace IdleRpg
{
    public enum Team
    {
        Hero,
        Enemy,
    }

    /// <summary>
    /// 영웅/적 공용 전투 유닛. 이동·평타·피격·사망만 처리하고,
    /// 타겟 지정·스킬·웨이브 진행은 BattleController가 한다.
    /// </summary>
    public sealed class CombatUnit : MonoBehaviour
    {
        private const float CritChance = 0.12f;
        private const float CritMultiplier = 1.8f;

        [SerializeField] private UnitAnimator unitAnimator;

        private float attackTimer;
        private float busyTimer;
        private Vector3 baseScale;
        private Coroutine punch;

        public Team Team { get; private set; }
        public string DisplayName { get; private set; }
        public HeroDefinition Hero { get; private set; }
        public bool IsBoss { get; private set; }

        public float MaxHp { get; private set; }
        public float Hp { get; private set; }
        public float Attack { get; private set; }
        public float Shield { get; private set; }
        public float AttackInterval { get; private set; }
        public float Range { get; private set; }
        public float MoveSpeed { get; private set; }
        public bool Ranged { get; private set; }
        public float Height { get; private set; }
        public Color ProjectileColor { get; set; } = new Color(0.95f, 0.9f, 0.7f);
        public bool ProjectileIsOrb { get; set; }

        public float SkillCooldown { get; set; }
        public float TauntTimer { get; set; }

        /// <summary>BattleController가 매 프레임 지정</summary>
        public CombatUnit Target { get; set; }
        /// <summary>타겟이 없을 때 이동할 위치 (진형 자리)</summary>
        public Vector3? MoveGoal { get; set; }
        /// <summary>근접 유닛이 겹치지 않도록 접근 시 z 오프셋</summary>
        public float LaneOffset { get; set; }

        public bool IsAlive => Hp > 0f;
        public Vector3 HitPoint => transform.position + Vector3.up * Height * 0.55f;
        public Vector3 HeadPoint => transform.position + Vector3.up * (Height + 0.25f);
        public UnitAnimator Animator => unitAnimator;

        /// <summary>(유닛, 데미지, 치명타)</summary>
        public event Action<CombatUnit, float, bool> Damaged;
        public event Action<CombatUnit, float> Healed;
        public event Action<CombatUnit> Died;

        public void Init(Team team, string displayName, float maxHp, float attack, float interval, float range, float moveSpeed, bool ranged, float height, UnitAnimator anim)
        {
            Team = team;
            DisplayName = displayName;
            MaxHp = Mathf.Max(1f, maxHp);
            Hp = MaxHp;
            Attack = attack;
            AttackInterval = interval;
            Range = range;
            MoveSpeed = moveSpeed;
            Ranged = ranged;
            Height = height;
            unitAnimator = anim;
            baseScale = transform.localScale;
            attackTimer = UnityEngine.Random.Range(0f, interval * 0.5f);
        }

        public void SetHero(HeroDefinition hero) => Hero = hero;
        public void SetBoss(bool boss) => IsBoss = boss;

        /// <summary>레벨업 시 체력 비율을 유지하며 능력치 갱신</summary>
        public void SetStats(float maxHp, float attack)
        {
            float ratio = MaxHp > 0f ? Hp / MaxHp : 1f;
            MaxHp = Mathf.Max(1f, maxHp);
            Attack = attack;
            if (IsAlive) Hp = Mathf.Max(1f, MaxHp * ratio);
        }

        public void Tick(float dt)
        {
            if (!IsAlive) return;
            if (SkillCooldown > 0f) SkillCooldown -= dt;
            if (TauntTimer > 0f) TauntTimer -= dt;
            if (busyTimer > 0f) busyTimer -= dt;

            if (Target != null && Target.IsAlive)
            {
                Vector3 to = Target.transform.position - transform.position;
                to.z = 0f;
                float dist = to.magnitude;
                if (dist > Range)
                {
                    if (busyTimer <= 0f)
                    {
                        Vector3 goal = Target.transform.position - to.normalized * Range * 0.85f + Vector3.up * LaneOffset;
                        MoveTowards(goal, dt);
                    }
                }
                else
                {
                    Stop();
                    Face(Target.transform.position);
                    attackTimer += dt;
                    if (attackTimer >= AttackInterval && busyTimer <= 0f)
                    {
                        attackTimer = 0f;
                        BasicAttack(Target);
                    }
                }
                return;
            }

            if (MoveGoal.HasValue && busyTimer <= 0f) MoveTowards(MoveGoal.Value, dt);
            else Stop();
        }

        private void MoveTowards(Vector3 goal, float dt)
        {
            goal.z = transform.position.z;
            Vector3 delta = goal - transform.position;
            if (delta.sqrMagnitude < 0.0025f)
            {
                Stop();
                // 자리에 도착하면 진행 방향(적 쪽)을 바라본다
                Face(transform.position + (Team == Team.Hero ? Vector3.right : Vector3.left));
                return;
            }
            Vector3 step = Vector3.ClampMagnitude(delta, MoveSpeed * dt);
            transform.position += step;
            Face(transform.position + step);
            if (unitAnimator != null) unitAnimator.SetMoving(true);
        }

        private void Stop()
        {
            if (unitAnimator != null) unitAnimator.SetMoving(false);
        }

        public void Face(Vector3 worldPosition)
        {
            Vector3 dir = worldPosition - transform.position;
            dir.z = 0f;
            SpriteRenderer sprite = GetComponentInChildren<SpriteRenderer>();
            if (sprite != null)
            {
                if (Mathf.Abs(dir.x) > 0.001f) sprite.flipX = dir.x < 0f;
                return;
            }
            if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 0.35f);
        }

        /// <summary>외부에서 연출 동안 이동/평타를 막는다</summary>
        public void SetBusy(float seconds) => busyTimer = Mathf.Max(busyTimer, seconds);

        private void BasicAttack(CombatUnit target)
        {
            if (unitAnimator != null) unitAnimator.Play(Ranged ? UnitAnimator.Shoot : UnitAnimator.Attack);
            bool crit = UnityEngine.Random.value < CritChance;
            float damage = Attack * UnityEngine.Random.Range(0.9f, 1.1f) * (crit ? CritMultiplier : 1f);
            DeliverHit(target, damage, crit, Ranged ? 0.35f : 0.22f);
        }

        /// <summary>delay 뒤 타겟에 피해. 원거리면 투사체가 날아간다.</summary>
        public void DeliverHit(CombatUnit target, float damage, bool crit, float delay, bool forceProjectile = false)
        {
            if (target == null) return;
            StartCoroutine(HitRoutine(target, damage, crit, delay, Ranged || forceProjectile));
        }

        private IEnumerator HitRoutine(CombatUnit target, float damage, bool crit, float delay, bool projectile)
        {
            if (projectile)
            {
                Vector3 from = transform.position + Vector3.up * Height * 0.6f + transform.forward * 0.3f;
                yield return ArrowFx.Fly(from, target.HitPoint, delay, ProjectileColor, ProjectileIsOrb);
            }
            else
            {
                yield return new WaitForSeconds(delay);
            }
            if (target != null && target.IsAlive && IsAlive) target.TakeDamage(damage, crit);
        }

        public void TakeDamage(float amount, bool crit)
        {
            if (!IsAlive) return;
            if (Shield > 0f)
            {
                float absorbed = Mathf.Min(Shield, amount);
                Shield -= absorbed;
                amount -= absorbed;
            }
            Hp = Mathf.Max(0f, Hp - amount);
            Damaged?.Invoke(this, amount, crit);

            if (Hp <= 0f)
            {
                Die();
                return;
            }
            // 영웅은 피격 모션으로 끊기면 답답해서 적만 재생
            if (Team == Team.Enemy && unitAnimator != null && busyTimer <= 0f) unitAnimator.Play(UnitAnimator.Hit);
            if (punch != null) StopCoroutine(punch);
            punch = StartCoroutine(PunchScale());
        }

        public void AddShield(float amount) => Shield += amount;

        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f) return;
            float before = Hp;
            Hp = Mathf.Min(MaxHp, Hp + amount);
            if (Hp > before) Healed?.Invoke(this, Hp - before);
        }

        public void Revive(float ratio)
        {
            if (IsAlive) return;
            StopAllCoroutines();
            punch = null;
            Hp = Mathf.Max(1f, MaxHp * ratio);
            Shield = 0f;
            gameObject.SetActive(true);
            transform.localScale = baseScale;
            if (unitAnimator != null) unitAnimator.Play(UnitAnimator.Idle);
        }

        private void Die()
        {
            Target = null;
            Shield = 0f;
            Stop();
            if (unitAnimator != null) unitAnimator.Play(UnitAnimator.Die);
            Died?.Invoke(this);
        }

        public void PlayVictory()
        {
            if (IsAlive && unitAnimator != null) unitAnimator.Play(UnitAnimator.Victory);
        }

        /// <summary>쓰러진 뒤 작아지며 사라진다. destroy=false면 비활성화만(영웅 부활용).</summary>
        public void FadeOut(float delay, bool destroy)
        {
            StartCoroutine(FadeRoutine(delay, destroy));
        }

        private IEnumerator FadeRoutine(float delay, bool destroy)
        {
            yield return new WaitForSeconds(delay);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.25f;
                transform.localScale = baseScale * Mathf.Max(0.01f, 1f - t);
                yield return null;
            }
            if (destroy) Destroy(gameObject);
            else if (!IsAlive) gameObject.SetActive(false);
        }

        private IEnumerator PunchScale()
        {
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.15f;
                transform.localScale = baseScale * (1f + Mathf.Sin(t * Mathf.PI) * 0.08f);
                yield return null;
            }
            transform.localScale = baseScale;
        }
    }
}
