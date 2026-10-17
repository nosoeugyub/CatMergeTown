using System;
using System.Collections;
using UnityEngine;

namespace IdleRpg
{
    /// <summary>전장에 나오는 적 한 마리. BattleController가 생성/초기화한다.</summary>
    public sealed class EnemyUnit : MonoBehaviour
    {
        [SerializeField] private UnitAnimator unitAnimator;
        [SerializeField] private float hitPointHeight = 0.8f;
        [SerializeField] private float corpseDuration = 1.2f;

        private Vector3 baseScale;
        private Coroutine punch;

        public string DisplayName { get; private set; }
        public int MaxHp { get; private set; }
        public int Hp { get; private set; }
        public bool IsBoss { get; private set; }
        public bool IsAlive => Hp > 0;
        public Vector3 HitPoint => transform.position + Vector3.up * hitPointHeight;

        public event Action<EnemyUnit, int> Damaged;
        public event Action<EnemyUnit> Died;

        public void Init(string displayName, int maxHp, bool boss, UnitAnimator anim, float height)
        {
            DisplayName = displayName;
            MaxHp = Mathf.Max(1, maxHp);
            Hp = MaxHp;
            IsBoss = boss;
            unitAnimator = anim;
            hitPointHeight = height * 0.6f;
            baseScale = transform.localScale;
        }

        public void TakeDamage(int amount)
        {
            if (!IsAlive) return;
            Hp = Mathf.Max(0, Hp - amount);
            Damaged?.Invoke(this, amount);

            if (Hp == 0)
            {
                if (unitAnimator != null) unitAnimator.Play(UnitAnimator.Die);
                Died?.Invoke(this);
                StartCoroutine(DespawnAfterDelay());
                return;
            }

            if (unitAnimator != null) unitAnimator.Play(UnitAnimator.Hit);
            if (punch != null) StopCoroutine(punch);
            punch = StartCoroutine(PunchScale());
        }

        private IEnumerator PunchScale()
        {
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.15f;
                float s = 1f + Mathf.Sin(t * Mathf.PI) * 0.08f;
                transform.localScale = baseScale * s;
                yield return null;
            }
            transform.localScale = baseScale;
        }

        private IEnumerator DespawnAfterDelay()
        {
            yield return new WaitForSeconds(corpseDuration);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.25f;
                transform.localScale = baseScale * (1f - t);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
