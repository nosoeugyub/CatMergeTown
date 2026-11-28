using System;
using System.Collections.Generic;
using UnityEngine;

namespace IdleRpg
{
    public enum BattlePhase
    {
        /// <summary>파티가 다음 웨이브를 향해 전진</summary>
        Advancing,
        /// <summary>일반 웨이브 전투</summary>
        Fighting,
        /// <summary>보스 도전 (제한 시간)</summary>
        Boss,
        /// <summary>전멸 후 재정비</summary>
        Regrouping,
    }

    /// <summary>
    /// 세븐나이츠 키우기식 자동 전투 루프.
    /// 전진 → 웨이브 조우 → 전투 → (처치 게이지가 차면) 보스 도전 → 다음 스테이지.
    /// </summary>
    public sealed class BattleController : MonoBehaviour
    {
        private static readonly Vector3[] FormationOffsets =
        {
            new Vector3(1.4f, 0f, 0f),      // 0 전열 중앙
            new Vector3(0.5f, 1.25f, 0f),   // 1 전열 위
            new Vector3(-0.6f, -1.25f, 0f), // 2 중열 아래
            new Vector3(-1.4f, 0.65f, 0f),  // 3 후열 위
            new Vector3(-2.1f, -0.55f, 0f), // 4 최후열
        };

        [Header("씬 참조")]
        [SerializeField] private Transform partyAnchor;
        [SerializeField] private Transform heroRoot;
        [SerializeField] private Transform enemyRoot;

        [Header("적 데이터")]
        [SerializeField] private List<EnemyDefinition> enemies = new List<EnemyDefinition>();
        [SerializeField] private EnemyDefinition boss = new EnemyDefinition { displayName = "경비대장", height = 2.6f };
        [SerializeField] private int bossAdds = 2;

        [Header("애니메이터")]
        [SerializeField] private RuntimeAnimatorController heroController;
        [SerializeField] private RuntimeAnimatorController enemyController;

        [Header("연출")]
        [SerializeField] private float heroHeight = 1.5f;
        [SerializeField] private float engageDistance = 6f;
        [SerializeField] private float enemyAggroDistance = 8f;

        private IdleGameManager game;
        private readonly List<CombatUnit> heroes = new List<CombatUnit>();
        private readonly List<CombatUnit> foes = new List<CombatUnit>();
        private float waveX;
        private float phaseTimer;
        private bool wantBoss;

        public BattlePhase Phase { get; private set; }
        public CombatUnit BossUnit { get; private set; }
        public float BossTimeRemaining => Phase == BattlePhase.Boss ? Mathf.Max(0f, phaseTimer) : 0f;
        public IReadOnlyList<CombatUnit> Heroes => heroes;
        public Vector3 FocusPoint => partyAnchor != null ? partyAnchor.position + Vector3.right * 2.2f : Vector3.zero;

        /// <summary>
        /// 카메라가 담아야 할 x 범위. 살아있는 영웅 + 전투 중이면 화면에 들어온 적까지.
        /// 아직 화면 밖에서 걸어오는 적은 넣지 않아 카메라가 미리 당겨지지 않게 한다.
        /// </summary>
        public bool TryGetCombatBounds(out float minX, out float maxX)
        {
            minX = float.MaxValue;
            maxX = float.MinValue;
            foreach (CombatUnit h in heroes)
            {
                if (h == null || !h.IsAlive) continue;
                minX = Mathf.Min(minX, h.transform.position.x);
                maxX = Mathf.Max(maxX, h.transform.position.x);
            }
            if (minX > maxX) return false;

            bool combat = Phase == BattlePhase.Fighting || Phase == BattlePhase.Boss;
            if (combat)
            {
                float heroFront = maxX;
                foreach (CombatUnit f in foes)
                {
                    if (f == null || !f.IsAlive) continue;
                    float x = f.transform.position.x;
                    if (x - heroFront > enemyAggroDistance + 2f) continue;
                    minX = Mathf.Min(minX, x);
                    maxX = Mathf.Max(maxX, x);
                }
            }
            return true;
        }

        public event Action<CombatUnit> UnitSpawned;
        public event Action<CombatUnit, float, bool> UnitDamaged;
        public event Action<CombatUnit, float> UnitHealed;
        public event Action<CombatUnit, SkillDefinition> SkillCast;
        public event Action<CombatUnit> BossStarted;
        /// <summary>true = 보스 처치, false = 실패</summary>
        public event Action<bool> BossEnded;
        public event Action<BattlePhase> PhaseChanged;

        public void Init(IdleGameManager owner)
        {
            game = owner;
            if (partyAnchor == null) partyAnchor = new GameObject("PartyAnchor").transform;
            foreach (HeroDefinition def in game.Database.heroes)
                if (game.Data.GetHero(def.id).unlocked) SpawnHero(def);
            SpawnWave();
        }

        // =====================================================================
        // 루프
        // =====================================================================

        private void Update()
        {
            if (game == null) return;
            float dt = Time.deltaTime;

            switch (Phase)
            {
                case BattlePhase.Advancing:
                    partyAnchor.position += Vector3.right * game.Balance.advanceSpeed * dt;
                    if (waveX - partyAnchor.position.x <= engageDistance) SetPhase(BattlePhase.Fighting);
                    break;
                case BattlePhase.Boss:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f) FailBoss("제한 시간 초과! 보스 도전 실패");
                    break;
                case BattlePhase.Regrouping:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f) Regroup();
                    break;
            }

            AssignTargets();
            for (int i = 0; i < heroes.Count; i++) heroes[i].Tick(dt);
            for (int i = 0; i < foes.Count; i++) if (foes[i] != null) foes[i].Tick(dt);
            Separate(heroes);
            Separate(foes);
            if (game.Data.autoSkill) AutoCastSkills();
        }

        private void AssignTargets()
        {
            bool combat = Phase == BattlePhase.Fighting || Phase == BattlePhase.Boss;
            CombatUnit taunter = null;
            foreach (CombatUnit h in heroes)
                if (h.IsAlive && h.TauntTimer > 0f) taunter = h;

            for (int i = 0; i < heroes.Count; i++)
            {
                CombatUnit hero = heroes[i];
                hero.MoveGoal = partyAnchor.position + FormationOffsets[Mathf.Clamp(hero.Hero.formationSlot, 0, FormationOffsets.Length - 1)];
                hero.Target = combat ? Nearest(hero, foes) : null;
            }

            float frontX = float.MinValue;
            foreach (CombatUnit h in heroes)
                if (h.IsAlive) frontX = Mathf.Max(frontX, h.transform.position.x);

            foreach (CombatUnit foe in foes)
            {
                if (foe == null || !foe.IsAlive) continue;
                bool aggro = combat && foe.transform.position.x - frontX <= enemyAggroDistance;
                foe.Target = aggro ? (taunter != null ? taunter : Nearest(foe, heroes)) : null;
            }
        }

        private static CombatUnit Nearest(CombatUnit from, List<CombatUnit> candidates)
        {
            CombatUnit best = null;
            float bestDist = float.MaxValue;
            foreach (CombatUnit c in candidates)
            {
                if (c == null || !c.IsAlive) continue;
                float d = (c.transform.position - from.transform.position).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>같은 팀끼리 겹치지 않게 살짝 밀어낸다</summary>
        private static void Separate(List<CombatUnit> units)
        {
            const float minDist = 0.75f;
            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit a = units[i];
                if (a == null || !a.IsAlive) continue;
                for (int j = i + 1; j < units.Count; j++)
                {
                    CombatUnit b = units[j];
                    if (b == null || !b.IsAlive) continue;
                    Vector3 d = a.transform.position - b.transform.position;
                    d.z = 0f;
                    float m = d.magnitude;
                    if (m >= minDist || m < 0.0001f) continue;
                    Vector3 push = d / m * (minDist - m) * 0.5f;
                    a.transform.position += push;
                    b.transform.position -= push;
                }
            }
        }

        private void SetPhase(BattlePhase phase)
        {
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }

        // =====================================================================
        // 웨이브 / 보스
        // =====================================================================

        private void SpawnWave()
        {
            int stage = game.Data.stage;
            // 파티 규모에 맞춰 웨이브 크기를 정한다 (1마리로 시작하므로 초반엔 1~2마리)
            int count = Mathf.Clamp(heroes.Count + UnityEngine.Random.Range(0, 2), game.Balance.minEnemiesPerWave, game.Balance.maxEnemiesPerWave);
            waveX = partyAnchor.position.x + engageDistance + game.Balance.waveSpacing * 0.5f;
            for (int i = 0; i < count; i++)
            {
                EnemyDefinition def = enemies.Count > 0 ? enemies[UnityEngine.Random.Range(0, enemies.Count)] : new EnemyDefinition();
                float lane = (i - (count - 1) * 0.5f) * 1.2f;
                float x = waveX + (def.ranged ? 1.6f : 0f) + UnityEngine.Random.Range(-0.3f, 0.3f);
                SpawnEnemy(def, new Vector3(x, partyAnchor.position.y + lane, 0f), stage, false);
            }
            SetPhase(BattlePhase.Advancing);
        }

        public bool CanChallengeBoss => game.Data.killProgress >= game.Balance.killsToBoss && Phase != BattlePhase.Boss && Phase != BattlePhase.Regrouping;

        /// <summary>보스 도전 버튼</summary>
        public void RequestBoss()
        {
            if (!CanChallengeBoss) return;
            wantBoss = false;
            ClearFoes();
            StartBoss();
        }

        private void StartBoss()
        {
            int stage = game.Data.stage;
            foreach (CombatUnit h in heroes)
            {
                h.Revive(1f);
                h.Heal(h.MaxHp);
                h.SkillCooldown = Mathf.Min(h.SkillCooldown, 1.5f);
            }
            waveX = partyAnchor.position.x + engageDistance - 1f;
            BossUnit = SpawnEnemy(boss, new Vector3(waveX + 1f, partyAnchor.position.y, 0f), stage, true);
            int adds = Mathf.Min(bossAdds, heroes.Count - 1);
            for (int i = 0; i < adds && enemies.Count > 0; i++)
                SpawnEnemy(enemies[i % enemies.Count], new Vector3(waveX, partyAnchor.position.y + (i == 0 ? 1.6f : -1.6f), 0f), stage, false);
            phaseTimer = game.Balance.bossTimeLimit;
            SetPhase(BattlePhase.Boss);
            BossStarted?.Invoke(BossUnit);
        }

        private void FailBoss(string reason)
        {
            BossUnit = null;
            game.HandleBossFailed(reason);
            BossEnded?.Invoke(false);
            ClearFoes();
            ReviveAll(1f);
            SpawnWave();
        }

        private CombatUnit SpawnEnemy(EnemyDefinition def, Vector3 pos, int stage, bool isBoss)
        {
            GameObject go = def.sprite != null ? MakeSpriteUnit(def.sprite, pos, enemyRoot, def.height, true) : def.prefab != null
                ? Instantiate(def.prefab, pos, Quaternion.LookRotation(Vector3.left), enemyRoot)
                : PrototypeVisuals.MakeFallbackUnit(def.displayName, def.fallbackColor, def.height);
            go.transform.SetParent(enemyRoot, true);
            if (def.sprite == null) go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Vector3.left));
            go.name = (isBoss ? "Boss - " : "Enemy - ") + def.displayName;
            if (def.sprite == null) PrototypeVisuals.FitToHeight(go, def.height);

            UnitAnimator anim = AttachAnimator(go, enemyController);
            CombatUnit unit = go.AddComponent<CombatUnit>();
            float hp = def.maxHp * game.Balance.EnemyHpScale(stage) * (isBoss ? game.Balance.bossHpMultiplier : 1f);
            float atk = def.attack * game.Balance.EnemyAtkScale(stage) * (isBoss ? game.Balance.bossAtkMultiplier : 1f);
            unit.Init(Team.Enemy, isBoss ? "[보스] " + def.displayName : def.displayName, hp, atk, def.attackInterval, def.range * (isBoss ? 1.3f : 1f), def.moveSpeed, def.ranged, def.height, anim);
            unit.SetBoss(isBoss);
            unit.ProjectileColor = new Color(0.8f, 0.8f, 0.85f);
            unit.LaneOffset = UnityEngine.Random.Range(-0.6f, 0.6f);
            unit.Damaged += (u, dmg, crit) => UnitDamaged?.Invoke(u, dmg, crit);
            unit.Died += OnFoeDied;
            foes.Add(unit);
            UnitSpawned?.Invoke(unit);
            return unit;
        }

        private void OnFoeDied(CombatUnit foe)
        {
            foe.FadeOut(1.1f, true);
            if (foe.IsBoss)
            {
                BossUnit = null;
                game.HandleBossKilled();
                BossEnded?.Invoke(true);
                // 보스가 쓰러지면 졸개도 쓰러진다 (OnFoeDied가 재귀로 불리므로 복사본으로 순회)
                foreach (CombatUnit f in foes.ToArray())
                    if (f != null && f.IsAlive) f.TakeDamage(f.Hp + f.Shield, false);
                foreach (CombatUnit h in heroes) h.PlayVictory();
                ReviveAll(1f);
                foes.Clear();
                SpawnWave();
                return;
            }

            if (Phase != BattlePhase.Boss) game.HandleEnemyKilled(foe);
            foes.RemoveAll(f => f == null || !f.IsAlive);
            if (foes.Count == 0 && Phase == BattlePhase.Fighting) OnWaveCleared();
        }

        private void OnWaveCleared()
        {
            foreach (CombatUnit h in heroes)
            {
                if (h.IsAlive) h.Heal(h.MaxHp * game.Balance.waveClearHeal);
                else h.Revive(game.Balance.waveClearRevive);
            }
            // 파티 기준점을 현재 전열 위치까지 당겨서 뒤로 걸어가지 않게 한다
            float frontX = partyAnchor.position.x;
            foreach (CombatUnit h in heroes) frontX = Mathf.Max(frontX, h.transform.position.x - FormationOffsets[0].x);
            partyAnchor.position = new Vector3(frontX, partyAnchor.position.y, partyAnchor.position.z);

            if (game.Data.killProgress >= game.Balance.killsToBoss && (game.Data.autoBoss || wantBoss))
            {
                wantBoss = false;
                StartBoss();
            }
            else
            {
                SpawnWave();
            }
        }

        private void OnHeroDied(CombatUnit hero)
        {
            hero.FadeOut(1.4f, false);
            foreach (CombatUnit h in heroes)
                if (h.IsAlive) return;

            // 전멸
            phaseTimer = game.Balance.wipeRetryDelay;
            bool wasBoss = Phase == BattlePhase.Boss;
            SetPhase(BattlePhase.Regrouping);
            if (wasBoss)
            {
                BossUnit = null;
                game.HandleBossFailed("파티 전멸! 보스 도전 실패");
                BossEnded?.Invoke(false);
            }
            else
            {
                game.HandlePartyWiped();
            }
        }

        private void Regroup()
        {
            ClearFoes();
            ReviveAll(1f);
            SpawnWave();
        }

        private void ReviveAll(float ratio)
        {
            foreach (CombatUnit h in heroes)
            {
                if (!h.IsAlive) h.Revive(ratio);
                else h.Heal(h.MaxHp * ratio);
            }
        }

        private void ClearFoes()
        {
            foreach (CombatUnit f in foes)
                if (f != null) Destroy(f.gameObject);
            foes.Clear();
            BossUnit = null;
        }

        // =====================================================================
        // 영웅
        // =====================================================================

        public void SpawnHero(HeroDefinition def)
        {
            if (heroes.Exists(h => h.Hero == def)) return;
            Vector3 pos = partyAnchor.position + FormationOffsets[Mathf.Clamp(def.formationSlot, 0, FormationOffsets.Length - 1)] - Vector3.right * 3f;
            GameObject go = def.sprite != null ? MakeSpriteUnit(def.sprite, pos, heroRoot, heroHeight, false) : def.prefab != null
                ? Instantiate(def.prefab, pos, Quaternion.LookRotation(Vector3.right), heroRoot)
                : PrototypeVisuals.MakeFallbackUnit(def.displayName, def.themeColor, heroHeight);
            go.transform.SetParent(heroRoot, true);
            if (def.sprite == null) go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Vector3.right));
            go.name = "Hero - " + def.displayName;
            if (def.sprite == null) PrototypeVisuals.FitToHeight(go, heroHeight);

            UnitAnimator anim = AttachAnimator(go, heroController);
            if (def.sprite == null) AttachWeapon(go, def.weaponPrefab);

            CombatUnit unit = go.AddComponent<CombatUnit>();
            unit.Init(Team.Hero, def.displayName, game.GetHeroMaxHp(def), game.GetHeroAttack(def), def.attackInterval, def.range, def.moveSpeed, def.ranged, heroHeight, anim);
            unit.SetHero(def);
            unit.ProjectileColor = def.themeColor;
            unit.ProjectileIsOrb = def.heroClass == HeroClass.Mage || def.heroClass == HeroClass.Healer;
            unit.SkillCooldown = def.skill.cooldown * 0.5f;
            unit.LaneOffset = FormationOffsets[Mathf.Clamp(def.formationSlot, 0, FormationOffsets.Length - 1)].y * 0.5f;
            unit.Damaged += (u, dmg, crit) => UnitDamaged?.Invoke(u, dmg, crit);
            unit.Healed += (u, amount) => UnitHealed?.Invoke(u, amount);
            unit.Died += OnHeroDied;
            heroes.Add(unit);
            heroes.Sort((a, b) => game.Database.heroes.IndexOf(a.Hero).CompareTo(game.Database.heroes.IndexOf(b.Hero)));
            UnitSpawned?.Invoke(unit);
        }

        public CombatUnit GetHeroUnit(HeroDefinition def) => heroes.Find(h => h.Hero == def);

        public void RefreshHeroStats(HeroDefinition def)
        {
            CombatUnit unit = GetHeroUnit(def);
            if (unit != null) unit.SetStats(game.GetHeroMaxHp(def), game.GetHeroAttack(def));
        }

        // =====================================================================
        // 스킬
        // =====================================================================

        public bool CanCast(CombatUnit hero)
        {
            if (hero == null || !hero.IsAlive || hero.SkillCooldown > 0f) return false;
            if (Phase != BattlePhase.Fighting && Phase != BattlePhase.Boss) return false;
            return foes.Exists(f => f != null && f.IsAlive);
        }

        private void AutoCastSkills()
        {
            foreach (CombatUnit hero in heroes)
            {
                if (!CanCast(hero)) continue;
                SkillDefinition skill = hero.Hero.skill;
                // 힐은 누군가 다쳤을 때만, 공격 스킬은 적이 사거리 근처일 때만
                if (skill.type == SkillType.HealAll && !heroes.Exists(h => h.IsAlive && h.Hp < h.MaxHp * 0.75f)) continue;
                if (skill.type != SkillType.HealAll && (hero.Target == null || Vector3.Distance(hero.transform.position, hero.Target.transform.position) > hero.Range + 1.5f)) continue;
                CastSkill(hero);
            }
        }

        public bool CastSkill(CombatUnit hero)
        {
            if (!CanCast(hero)) return false;
            SkillDefinition skill = hero.Hero.skill;
            hero.SkillCooldown = skill.cooldown;
            hero.SetBusy(0.6f);
            if (hero.Animator != null) hero.Animator.Play(UnitAnimator.Skill);

            float power = hero.Attack * skill.power;
            switch (skill.type)
            {
                case SkillType.Strike:
                {
                    CombatUnit target = hero.Target != null && hero.Target.IsAlive ? hero.Target : Nearest(hero, foes);
                    hero.DeliverHit(target, power, true, 0.3f);
                    break;
                }
                case SkillType.AreaBlast:
                    foreach (CombatUnit f in foes)
                        if (f != null && f.IsAlive) hero.DeliverHit(f, power, false, 0.45f, forceProjectile: true);
                    break;
                case SkillType.HealAll:
                    foreach (CombatUnit h in heroes) h.Heal(power);
                    break;
                case SkillType.Guard:
                    hero.AddShield(power);
                    hero.TauntTimer = 5f;
                    break;
            }
            SkillCast?.Invoke(hero, skill);
            return true;
        }

        // =====================================================================
        // 유틸
        // =====================================================================

        private static UnitAnimator AttachAnimator(GameObject go, RuntimeAnimatorController controller)
        {
            Animator animator = go.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                // 화면 가장자리에서 걸어 들어올 때도 멈춰 보이지 않게
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (controller != null) animator.runtimeAnimatorController = controller;
            }
            UnitAnimator anim = go.AddComponent<UnitAnimator>();
            anim.SetAnimator(animator);
            anim.Desync();
            return anim;
        }

        private static GameObject MakeSpriteUnit(Sprite sprite, Vector3 position, Transform parent, float height, bool enemy)
        {
            GameObject go = new GameObject("2D Unit");
            go.transform.SetParent(parent, true);
            go.transform.position = position;
            GameObject visual = new GameObject("Sprite Visual");
            visual.transform.SetParent(go.transform, false);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = Mathf.RoundToInt(-position.y * 10f) + (enemy ? 1 : 0);
            float spriteHeight = sprite.bounds.size.y;
            go.transform.localScale = Vector3.one * (height / Mathf.Max(0.01f, spriteHeight));
            renderer.flipX = enemy;
            return go;
        }

        private static void AttachWeapon(GameObject go, GameObject weaponPrefab)
        {
            if (weaponPrefab == null) return;
            Animator animator = go.GetComponentInChildren<Animator>();
            Transform hand = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (hand == null) return;
            GameObject weapon = Instantiate(weaponPrefab, hand);
            weapon.transform.localPosition = Vector3.zero;
            weapon.transform.localRotation = Quaternion.identity;
            PrototypeVisuals.FitToHeight(weapon, 0.55f);
            foreach (Collider c in weapon.GetComponentsInChildren<Collider>()) Destroy(c);
        }
    }
}
