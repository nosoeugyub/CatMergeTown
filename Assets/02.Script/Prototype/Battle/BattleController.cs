using System;
using System.Collections.Generic;
using UnityEngine;

namespace IdleRpg
{
    [Serializable]
    public sealed class EnemyDefinition
    {
        public string displayName = "숲 도적";
        public GameObject prefab;
        public float height = 1.4f;
        public Color fallbackColor = new Color(0.55f, 0.23f, 0.62f);
    }

    /// <summary>자동 전투 루프: 적 스폰 → 영웅 자동 공격 → 처치 보상 → 다음 스테이지.</summary>
    public sealed class BattleController : MonoBehaviour
    {
        [Header("씬 참조")]
        [SerializeField] private List<HeroUnit> heroes = new List<HeroUnit>();
        [SerializeField] private Transform enemySpawnPoint;
        [SerializeField] private Transform enemyRoot;

        [Header("적 데이터")]
        [SerializeField] private List<EnemyDefinition> enemies = new List<EnemyDefinition>();
        [SerializeField] private EnemyDefinition boss = new EnemyDefinition { displayName = "도적 두목", height = 2.1f };
        [SerializeField] private RuntimeAnimatorController unitController;

        private IdleGameManager game;
        private float respawnTimer = -1f;
        private float skillCooldown;

        public EnemyUnit CurrentEnemy { get; private set; }
        public float SkillCooldownRemaining => Mathf.Max(0f, skillCooldown);
        public IReadOnlyList<HeroUnit> Heroes => heroes;

        public event Action<EnemyUnit> EnemySpawned;
        public event Action<EnemyUnit, int> EnemyDamaged;
        public event Action<EnemyUnit> EnemyKilled;

        public void Init(IdleGameManager owner)
        {
            game = owner;
            SpawnEnemy();
        }

        private void Update()
        {
            if (game == null) return;
            if (skillCooldown > 0f) skillCooldown -= Time.deltaTime;

            if (CurrentEnemy == null || !CurrentEnemy.IsAlive)
            {
                if (respawnTimer >= 0f)
                {
                    respawnTimer -= Time.deltaTime;
                    if (respawnTimer < 0f) SpawnEnemy();
                }
                return;
            }

            float interval = game.Balance.heroAttackInterval / game.AttackSpeedMultiplier;
            foreach (HeroUnit hero in heroes)
            {
                if (hero == null || !hero.TickAttack(Time.deltaTime, interval)) continue;
                EnemyUnit target = CurrentEnemy;
                int damage = game.Balance.HeroDamage(game.GetHeroLevel(hero.Role));
                hero.PerformAttack(target, () => target.TakeDamage(damage));
            }
        }

        public bool TryUseSkill()
        {
            if (skillCooldown > 0f || CurrentEnemy == null || !CurrentEnemy.IsAlive) return false;
            skillCooldown = game.Balance.skillCooldown;
            EnemyUnit target = CurrentEnemy;
            int totalLevel = game.Data.knightLevel + game.Data.archerLevel;
            int damage = game.Balance.SkillDamage(totalLevel);
            // 연계 공격: 기사가 스킬 모션, 궁수는 일반 사격으로 동시에 들어간다
            HeroUnit leader = heroes.Count > 0 ? heroes[0] : null;
            if (leader != null) leader.PerformAttack(target, () => target.TakeDamage(damage), skill: true);
            else target.TakeDamage(damage);
            return true;
        }

        private void SpawnEnemy()
        {
            respawnTimer = -1f;
            int stage = game.Data.stage;
            bool isBoss = game.Balance.IsBossStage(stage);
            EnemyDefinition def = isBoss ? boss : PickEnemy(stage);

            Vector3 pos = enemySpawnPoint != null ? enemySpawnPoint.position : new Vector3(3f, 0f, 0f);
            GameObject go = def.prefab != null
                ? Instantiate(def.prefab, pos, Quaternion.identity, enemyRoot)
                : PrototypeVisuals.MakeFallbackUnit(def.displayName, def.fallbackColor, def.height);
            go.transform.SetParent(enemyRoot, true);
            go.transform.position = pos;
            go.name = "Enemy - " + def.displayName;
            PrototypeVisuals.FitToHeight(go, def.height);

            Animator animator = go.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                if (unitController != null) animator.runtimeAnimatorController = unitController;
            }
            UnitAnimator anim = go.AddComponent<UnitAnimator>();
            anim.SetAnimator(animator);

            EnemyUnit enemy = go.AddComponent<EnemyUnit>();
            string label = isBoss ? "[보스] " + def.displayName : def.displayName;
            enemy.Init(label, game.Balance.EnemyHp(stage), isBoss, anim, def.height);
            enemy.Damaged += (e, dmg) => EnemyDamaged?.Invoke(e, dmg);
            enemy.Died += OnEnemyDied;

            if (heroes.Count > 0 && heroes[0] != null)
            {
                Vector3 look = heroes[0].transform.position - pos;
                look.y = 0f;
                if (look.sqrMagnitude > 0.001f) go.transform.rotation = Quaternion.LookRotation(look);
            }

            CurrentEnemy = enemy;
            // 스폰 직후 바로 때리지 않도록 영웅 타이머를 살짝 엇갈리게 초기화
            for (int i = 0; i < heroes.Count; i++)
                if (heroes[i] != null) heroes[i].ResetTimer(-0.3f - i * 0.25f);
            EnemySpawned?.Invoke(enemy);
        }

        private EnemyDefinition PickEnemy(int stage)
        {
            if (enemies.Count == 0) return new EnemyDefinition();
            return enemies[(stage - 1) % enemies.Count];
        }

        private void OnEnemyDied(EnemyUnit enemy)
        {
            game.HandleEnemyKilled(enemy);
            EnemyKilled?.Invoke(enemy);
            if (enemy.IsBoss)
                foreach (HeroUnit hero in heroes)
                    if (hero != null) hero.PlayVictory();
            respawnTimer = game.Balance.respawnDelay;
        }
    }
}
