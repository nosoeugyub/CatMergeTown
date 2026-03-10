using UnityEngine;
using static GlobalEnum;
using RPGStatSystem;

[RequireComponent(typeof(SimpleMovement))]
public class Enemy : Combatant, IConditionListener, IHitResponse
{
    [field: SerializeField] public EnemyType enemyType { get; protected set; } = EnemyType.Normal;

    protected EnemyRootState enemyRootState;
    public EnemyRootState EnemyRootState => enemyRootState;


    //현재 적 상태 (공격, 피격, 사망, 정지 등등)
    [field: SerializeField] public EnemyCondition CurrentCondition { get; protected set; } = EnemyCondition.None;


    //����
    private GameObject weaponObj;
    private IEnemyWeapon currentWeapon;
    public IEnemyWeapon CurrentWeapon => currentWeapon;

    protected IAttackStrategy attackStrategy;
    public IAttackStrategy AttackStrategy => attackStrategy;

    public HitContext LastHitContext { get; private set; }

    protected SimpleMovement movement; //�̵�����

    //�����ʿ��� ������ ����
    protected Transform target;
    public Transform Target => target;

    public float CurrentAttackRange => characterStats.GetStatValue(StatType.AttackRange);
    public float CurrentAttackCoolTime => characterStats.GetStatValue(StatType.AttackCoolDown);

    public float CurrentDeathDuration => characterStats.GetStatValue(StatType.DeathDuration);


    protected override void Awake()
    {
        base.Awake();

        animator ??= GetComponentInChildren<Animator>();
        movement = GetComponent<SimpleMovement>();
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

        //속도 설정
        if (movement != null && characterStats != null)
        {
            movement.ChangeSpeed(characterStats.GetStatValue(StatType.MoveSpeed));
        }
    }

    //풀링 오브젝트라서 활성화가 된 경우에 기본적인 셋팅 값 적용
    protected override void OnEnable()
    {
        isDead = false;
        isAttacked = false;
        CurrentCondition = EnemyCondition.None;

        //무기를 착용했을 경우 무기 스테이터스 적용(추가)
        RefreshWeaponStats();

        //공격 전략 초기화(쿨타임 등)
        InitAttackStrategy();

        //체력 설정
        currentHP = characterStats.GetStatValue(StatType.MaxHealth);

       

        //FSM 시작
        enemyRootState.Enter();
    }

    protected override void OnDisable()
    {
        enemyRootState.Exit();
        //오브젝트 풀링으로 인해 증가된 수치 초기화
        characterStats.RemoveAllModifiersFromSource(this);
    }


    protected override void Update()
    {
        base.Update();
        UpdateAI();
    }

    public void EnemyInitialize(CharacterStats status, Transform target)
    {
        //��Ÿ ���� ������ �־���

        enemyType = EnemyType.Normal;
        this.target = target;

    }
    public void SetTartget(Transform target)
    {
        isDead = false;
        this.target = target;
        ChaseTarget(target);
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
        //stateMachine.Update();
    }

    public virtual void InitAttackStrategy()
    {
        float coolTime = characterStats.GetStatValue(StatType.AttackCoolDown);

        Debug.Log(coolTime);

        attackStrategy = new NormalAttackStrategy(coolTime);
    }


    public override void Attack()
    {
        CharacterAnimator.SetTrigger("Attack");

        // 무기가 있으면 무기 공격
        if (currentWeapon != null)
        {
            currentWeapon.Attack();
            return;
        }

        // 데미지 + 피격 효과 처리(무기가 없는 경우)
        if (target.TryGetComponent<IHitReceiver>(out var hitReceiver))
        {
            HitEffectData hitEffectData = new HitEffectData();

            HitContext hitContext = new HitContext { damage = characterStats.GetStatValue(StatType.AttackPower), effectData = hitEffectData, hitPoint = target.transform.position };
            hitReceiver.OnHit(hitContext);
        }

        BattleEventBus.Instance.Publish(new CameraShakeEvent(this.transform.position, ShakePriority.Low, 0.3f, 0.2f));

    }

    public void ChaseTarget(Transform _target)
    {
        //���� ���� ���¿����� ���� �б�
        //StateMachine.ChangeState(new MoveState());
    }

    public override void BeAttacked(float damage)
    {
        //넉백 + 색변환
        isAttacked = true;

        //ServiceLocator.Get<EnemyConditionChecker>().ApplyTimedCondition(this, EnemyCondition.Hit, characterStats.GetStatValue(StatType.InvicibleTime));
    }
    public override void Die()
    {
        if (isDead) { return; }
        isDead = true;

        //인게임 데이터 저장소에 킬 수 추가
        ServiceLocator.Get<InGameDataStorage>().AddData(InGameDataKeys.TotalKills, 1);

        GetCondition(EnemyCondition.Dead);
    }

    public override void Move()
    {
       

        if (!isAttacked)

            movement.MoveTo(target.transform.position);
    }

    public void StopMove()
    {
            movement.Stop();
    }


    public void IncreaseCurrentStatus(StatType type, StatModifier modifier)
    {
        Debug.Log("캐릭터 스테이터스 증가\n" + "증가량 : " + modifier.Value);
        characterStats.AddStatModifier(type, modifier);
    }


    //FSM 상태 전환 메서드
    //======================================================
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

        // 1. 데이터 저장 (넉백 등에 사용)
        this.LastHitContext = context;
        this.isAttacked = true;

        // 2. HSM을 위한 상태 플래그 설정
        GetCondition(EnemyCondition.Hit);
        Debug.Log("적이 피격 상태가 되었습니다. CurrentCondition: " + CurrentCondition);
    }
}