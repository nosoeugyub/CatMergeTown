
using Cysharp.Threading.Tasks.Triggers;
using System.Runtime.CompilerServices;
using UnityEngine;
using static GlobalEnum;

public class Enemy : Combatant, IConditionListener
{ 
    //���¸ӽ�
    protected StateMachine<Enemy> stateMachine; 
    public StateMachine<Enemy> StateMachine => stateMachine;

    //현재 적 상태 (공격, 피격, 사망, 정지 등등)
    [SerializeField]protected EnemyCondition currentCondition = EnemyCondition.None;


    //����
    private GameObject weaponObj;
    private IEnemyWeapon currentWeapon; 
    public IEnemyWeapon CurrentWeapon => currentWeapon;

    protected AIMovement movement; //�̵�����

    //�����ʿ��� ������ ����
    protected Transform target;
    public Transform Target => target;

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

    }

    protected override void Awake()
    {
        base.Awake();

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        movement = GetComponent<AIMovement>();
        
        stateMachine = new StateMachine<Enemy>(this);

        if (weaponPrefab != null)
        {
            SetWeapon(weaponPrefab);
        }
    }


    protected override void Start()
    {
        base.Start();

        
    }

    protected override void OnEnable()
    {
        isDead = false;
        currentHP = Status.Hp;
    }

    protected override void Update()
    {
        base.Update();
        UpdateAI();
    }

    protected virtual void UpdateAI()
    {
        stateMachine.Update();
    }

    public override void Attack()
    {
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
            HitContext hitContext = new HitContext { damage = Status.Attack };
            hitReceiver.OnHit(hitContext);
        }
      
    }

    public virtual void SetAttackPermission(bool canAttack)
    {

    }

    public void ChaseTarget(Transform _target)
    {
        //���� ���� ���¿����� ���� �б�
        StateMachine.ChangeState(new MoveState());
    }

    public override void BeAttacked(int damage)
    {
        //넉백 + 색변환
        isAttacked = true;
        stateMachine.ChangeState(new HurtState());

        BattleManager.Instance.enemyConditionChecker.ApplyTimedCondition(this, EnemyCondition.Hit, Status.InvicibleTime);
    }
    public override void Die()
    {
        if (isDead) { return; }
        isDead = true;
        stateMachine.ChangeState(new DeadState(this));

        //실제로 쓰게 될지는 미정
        BattleManager.Instance.enemyConditionChecker.ApplyPermanentCondition(this, EnemyCondition.Dead);
    }

    public override void Move()
    {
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
        currentCondition |= condition;
    }

    public void LoseCondition(EnemyCondition condition)
    {
        currentCondition &= ~condition;
    }
}