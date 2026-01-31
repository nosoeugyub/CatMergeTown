
using Cysharp.Threading.Tasks.Triggers;
using DG.Tweening.Core.Easing;
using System.Runtime.CompilerServices;
using UnityEngine;
using static GlobalEnum;
using static UnityEditor.VersionControl.Asset;

public class Enemy : Combatant, IConditionListener
{
    //���¸ӽ�
    //protected StateMachine<Enemy> stateMachine; 
    //public StateMachine<Enemy> StateMachine => stateMachine;

    protected EnemyRootState enemyRootState;
    public EnemyRootState EnemyRootState => enemyRootState;


    //현재 적 상태 (공격, 피격, 사망, 정지 등등)
    [field : SerializeField] public EnemyCondition CurrentCondition { get; protected set; } = EnemyCondition.None;


    //����
    private GameObject weaponObj;
    private IEnemyWeapon currentWeapon; 
    public IEnemyWeapon CurrentWeapon => currentWeapon;

    protected IAttackStrategy attackStrategy;
    public IAttackStrategy AttackStrategy => attackStrategy;

    protected AIMovement movement; //�̵�����

    //�����ʿ��� ������ ����
    protected Transform target;
    public Transform Target => target;
   
    protected float _currentAttackRange;
    protected float _currentAttackCoolTime;



    public float CurrentAttackRange => _currentAttackRange;
    public float CurrentAttackCoolTime => _currentAttackCoolTime;


    public void EnemyInitialize(CharacterStats status, Transform target)
    {
        //��Ÿ ���� ������ �־���

        
        this.target = target;
    }
    public void SetTartget(Transform target)
    {
        isDead = false;
        this.target = target;
        ChaseTarget(target);
    }

    //���� ����
    protected virtual void SetWeapon(GameObject weaponPrefab)
    {
        if (weaponPrefab != null)
        {
            this.weaponPrefab = weaponPrefab;

            weaponObj = Instantiate(weaponPrefab, weaponObj_Parent);
        }

        if (weaponObj != null)
        {
            currentWeapon = weaponObj.GetComponent<IEnemyWeapon>();
        }
        else
        {
            currentWeapon = null;
        }
        _currentAttackRange = currentWeapon.GetStatus().AttackRange;
        _currentAttackCoolTime = currentWeapon.GetStatus().AttackCoolTime;
    }

    protected override void Awake()
    {
        base.Awake();

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        movement = GetComponent<AIMovement>();

        enemyRootState = new EnemyRootState(this);
        //stateMachine = new StateMachine<Enemy>(this);

        if (weaponPrefab != null)
        {
            SetWeapon(weaponPrefab);
        }
        else
        {
            _currentAttackRange = Status.AttackRange;
            _currentAttackCoolTime = Status.AttackCoolTime;
        }

        InitAttackStrategy(); //공격 전략 초기화(일반 적 , 보스 다름)
    }


    protected override void Start()
    {
        base.Start();
    }

    protected override void OnEnable()
    {
        isDead = false;
        currentHP = Status.Hp;

        CurrentCondition = EnemyCondition.None;
        enemyRootState.Enter();

    }

    protected override void OnDisable()
    {
        enemyRootState.Exit();
    }


    protected override void Update()
    {
        base.Update();
        UpdateAI();
    }

    protected virtual void UpdateAI()
    {
        enemyRootState.Execute();
        //stateMachine.Update();
    }

    public virtual void InitAttackStrategy()
    {
        attackStrategy = new NormalAttackStrategy(CurrentAttackCoolTime);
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

        // 타겟이 없으면 공격 불가(지금은 타겟이 고정으로 설정되어있음 추후 현재 조건문 수정해야 함)
        //if (target == null)
        //    return;

        // 데미지 + 피격 효과 처리
        if (target.TryGetComponent<IHitReceiver>(out var hitReceiver))
        {
            HitEffectData hitEffectData = new HitEffectData();

            HitContext hitContext = new HitContext { damage = Status.Attack, effectData = hitEffectData};
            hitReceiver.OnHit(hitContext);
        }
      
    }

    public virtual void SetAttackPermission(bool canAttack)
    {

    }

    public void ChaseTarget(Transform _target)
    {
        //���� ���� ���¿����� ���� �б�
        //StateMachine.ChangeState(new MoveState());
    }

    public override void BeAttacked(int damage)
    {
        //넉백 + 색변환
        isAttacked = true;

        BattleManager.Instance.enemyConditionChecker.ApplyTimedCondition(this, EnemyCondition.Hit, Status.InvicibleTime);
    }
    public override void Die()
    {
        if (isDead) { return; }
        isDead = true;

        //인게임 데이터 저장소에 킬 수 추가
        BattleManager.Instance.InGameDataStorage.AddData(InGameDataKeys.TotalKills, 1);

        GetCondition(EnemyCondition.Dead);
    }

    public override void Move()
    {
        transform.LookAt(target);

        if (!isAttacked)
            movement.MoveTo(target.transform.position);
    }

    public void StopMove()
    {
        if(!isAttacked)
        movement.Stop();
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
}