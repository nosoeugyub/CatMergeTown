using RPGStatSystem;
using System;
using System.Collections.Generic;
using UnityEngine;
using static GlobalEnum;

[RequireComponent(typeof(SimpleMovement))]
[RequireComponent(typeof(TargetScanner))]
public class Enemy : Combatant, IConditionListener, IHitResponse, ITargetable, IDependencyInjectable
{
    // 의존성 주입을 통해 관리할 서비스
    private InGameDataStorage _ingameDataStorage;

    #region FSM
    protected EnemyRootState enemyRootState;
    public EnemyRootState EnemyRootState => enemyRootState;
    #endregion

    [field: SerializeField] public EnemyType enemyType { get; protected set; } = EnemyType.Normal;
    [field: SerializeField] public EnemyCondition CurrentCondition { get; protected set; } = EnemyCondition.None;

    #region 무기/공격/이동 참조
    private GameObject weaponObj;
    private IEnemyWeapon currentWeapon;
    public IEnemyWeapon CurrentWeapon => currentWeapon;

    protected IAttackStrategy attackStrategy;
    public IAttackStrategy AttackStrategy => attackStrategy;

    public HitContext LastHitContext { get; private set; }
    protected SimpleMovement movement;
    protected TargetScanner targetScanner;
    #endregion

    #region 타겟
    [SerializeField] protected Transform defaultTarget;
    public Transform Target => targetScanner?.Target ?? defaultTarget;
    #endregion

    #region ITargetable 구현부
    public Transform TargetTransform => transform;
    public Faction TargetFaction => Faction.Enemy;
    public bool IsAlive => !isDead;
    public bool IsStructure => false;
    public bool IsBoss => enemyType == EnemyType.Boss;
    public bool IsForcedTarget => false;
    public float CurrentHealth => currentHP;

    public event Action<ITargetable> OnDeath;
    #endregion

    #region 참조용 스텟정보
    public float CurrentAttackRange => characterStats.GetStatValue(StatType.AttackRange);
    public float CurrentAttackCoolTime => characterStats.GetStatValue(StatType.AttackCoolDown);
    public float CurrentDeathDuration => characterStats.GetStatValue(StatType.DeathDuration);
    #endregion

    // 1. 의존성 주입 (IServiceResolver 활용)
    public void InjectDependencies(IServiceResolver resolver)
    {
        _ingameDataStorage = resolver.Get<InGameDataStorage>();

        // 만약 TargetScanner나 SimpleMovement도 주입이 필요하다면 
        // 여기서 그들에게 주입을 전파하거나, Bootstrapper가 직접 그들에게 주입하도록 설계합니다.
    }

    protected override void Awake()
    {
        base.Awake();

        animator ??= GetComponentInChildren<Animator>();
        movement = GetComponent<SimpleMovement>();
        targetScanner = GetComponent<TargetScanner>();

        enemyRootState = new EnemyRootState(this);

        if (weaponPrefab != null && weaponObj == null)
        {
            weaponObj = Instantiate(weaponPrefab, weaponObj_Parent);
            currentWeapon = weaponObj.GetComponent<IEnemyWeapon>();
        }
    }

    protected override void Start()
    {
        base.Start();

        if (movement != null && characterStats != null)
        {
            movement.ChangeSpeed(characterStats.GetStatValue(StatType.MoveSpeed));
        }
    }

    protected override void OnEnable()
    {
        isDead = false;
        isAttacked = false;
        CurrentCondition = EnemyCondition.None;

        RefreshWeaponStats();
        InitAttackStrategy();

        currentHP = characterStats.GetStatValue(StatType.MaxHealth);

        if (targetScanner != null)
        {
            targetScanner.OnEnableScanner();
        }

        enemyRootState.Enter();
    }

    protected override void OnDisable()
    {
        enemyRootState.Exit();

        if (targetScanner != null)
        {
            targetScanner.OnDisableScanner();
        }

        characterStats.RemoveAllModifiersFromSource(this);
    }

    protected override void Update()
    {
        base.Update();
        UpdateAI();
    }

    public void EnemyInitialize(CharacterStats status)
    {
        enemyType = EnemyType.Normal;
    }

    public void SetDefaultTarget(Transform newDefaultTarget)
    {
        this.defaultTarget = newDefaultTarget;
    }

    protected virtual void RefreshWeaponStats()
    {
        if (currentWeapon == null) return;

        var status = currentWeapon.GetStatus();
        characterStats.SetBaseStatValue(StatType.AttackPower, status.Attack);
        characterStats.SetBaseStatValue(StatType.AttackRange, status.AttackRange);
        characterStats.SetBaseStatValue(StatType.AttackCoolDown, status.AttackCoolTime);
    }

    protected virtual void UpdateAI()
    {
        enemyRootState.Execute();
    }

    public virtual void InitAttackStrategy()
    {
        float coolTime = characterStats.GetStatValue(StatType.AttackCoolDown);
        attackStrategy = new NormalAttackStrategy(coolTime);
    }

    public override void Attack()
    {
        CharacterAnimator.SetTrigger("Attack");

        if (currentWeapon != null)
        {
            currentWeapon.Attack();
            return;
        }

        if (targetScanner.CurrentTarget != null && targetScanner.Target.TryGetComponent<IHitReceiver>(out var hitReceiver))
        {
            HitContext hitContext = new HitContext
            {
                damage = characterStats.GetStatValue(StatType.AttackPower),
                effectData = new HitEffectData(),
                hitPoint = targetScanner.Target.position
            };
            hitReceiver.OnHit(hitContext);
        }

        BattleEventBus.Instance.Publish(new CameraShakeEvent(this.transform.position, ShakePriority.Low, 0.3f, 0.2f));
    }

    public override void BeAttacked(float damage)
    {
        isAttacked = true;
    }

    public override void Die()
    {
        if (isDead) { return; }
        isDead = true;

        OnDeath?.Invoke(this);

        // 2. 주입받은 필드 참조를 사용하여 데이터 기록
        _ingameDataStorage?.AddData(InGameDataKeys.TotalKills, 1);

        GetCondition(EnemyCondition.Dead);
    }

    public override void Move()
    {
        if (!isAttacked && targetScanner.Target != null && targetScanner.CurrentTarget.IsAlive)
        {
            movement.MoveTo(targetScanner.Target.position);
        }
    }

    public void StopMove()
    {
        movement.Stop();
    }

    public void IncreaseCurrentStatus(StatType type, StatModifier modifier)
    {
        characterStats.AddStatModifier(type, modifier);
    }

    public void GetCondition(EnemyCondition condition)
    {
        CurrentCondition |= condition;
    }

    public void LoseCondition(EnemyCondition condition)
    {
        CurrentCondition &= ~condition;
        if (condition == EnemyCondition.Hit)
        {
            isAttacked = false;
        }
    }

    public void RespondToHit(HitContext context)
    {
        if (isDead) return;
        this.LastHitContext = context;
        this.isAttacked = true;
        GetCondition(EnemyCondition.Hit);
    }
}