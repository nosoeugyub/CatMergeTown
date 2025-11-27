
using Cysharp.Threading.Tasks.Triggers;
using UnityEngine;

public class Enemy : Combatant
{
    protected StateMachine<Enemy> stateMachine;
    public StateMachine<Enemy> StateMachine => stateMachine;

    [SerializeField] private Transform weaponObj_Parent;
    [SerializeField] private GameObject weaponPrefab;

    private GameObject weaponObj;
    private IWeapon currentWeapon; public IWeapon CurrentWeapon => currentWeapon;
    

    //나중에 스포너에서 생성시 적용
    protected Transform target;
    public Transform Target => target;

    protected BaseEnemyMovement movement;

    protected bool canAttack = true;
    public bool CanAttack => canAttack;

    public void EnemyInitialize(CharacterStats status, Transform target)
    {
        //기타 스텟 정보도 넣어줌
        Initialize(status);

        this.target = target;
    }
    public void SetTartget(Transform target)
    {
        this.target = target;
    }

    //무기 장착
    protected virtual void SetWeapon(GameObject weaponPrefab)
    {
        if(weaponPrefab != null)
        {
            this.weaponPrefab = weaponPrefab;

            weaponObj = Instantiate(weaponPrefab, weaponObj_Parent);
        }
       
        if(weaponObj != null)
        {
            currentWeapon = weaponObj.GetComponent<IWeapon>();
        }
        else
        {
            currentWeapon = null;
        }
            
    }

    protected override void Awake()
    {
        //base.Awake();
        animator = GetComponentInChildren<Animator>();
        movement = GetComponent<BaseEnemyMovement>();
        
        //무기 오브젝트가 존재할 경우 해당 스텟 중 이름과 체력만 게임에서 적용됩니다.
        EnemyInitialize(new CharacterStats("NPC01", 30), target);
        
        stateMachine = new StateMachine<Enemy>(this);

        if(weaponPrefab != null)
        {
            SetWeapon(weaponPrefab); //지금은 일단 원래 있는 무기로 설정
        }
    }

    protected override void Initialize(CharacterStats status)
    {
        base.Initialize(status);
    }

    protected override void Start()
    {
        base.Start();

        ChaseTarget(target);
    }

    protected override void Update()
    {
        base.Update();
        stateMachine.Update();
    }


    public override void Attack()
    {
        currentWeapon?.Attack();
    }

    public virtual void SetAttackPermission(bool canAttack)
    {

    }

    public void ChaseTarget(Transform _target)
    {
        //무기 착용 상태에따라 상태 분기
        if (currentWeapon != null)
        {
            stateMachine.ChangeState(new ArmoredMoveState());
        }
        else
        {
            stateMachine.ChangeState(new UnArmoredMoveState());
        }
    }


    public override void Die()
    {
        if(isDead) { return; }
        isDead = true;
        stateMachine.ChangeState(new DeadState(this));
    }

    public override void Move()
    {
        movement.SetDestination(target.transform.position);
    }

    public void StopMove()
    {
        movement.Stop();
    }

    public void KnockBack()
    {
        //넉백 시키기
    }
}