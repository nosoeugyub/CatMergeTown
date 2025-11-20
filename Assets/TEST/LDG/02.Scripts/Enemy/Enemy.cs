
using UnityEngine;

public class Enemy : Combatant
{
    protected StateMachine<Enemy> stateMachine;
    public StateMachine<Enemy> StateMachine => stateMachine;

    //나중에 스포너에서 생성시 적용
    [SerializeField]private Transform target;
    public Transform Target => target;

    private AIMovement movement;



    public void EnemyInitialize(CharacterStatus status, Transform target)
    {
        //기타 스텟 정보도 넣어줌
        Initialize(status);

        this.target = target;
    }
    public void SetTartget(Transform target)
    {
        this.target = target;
    }


    protected override void Awake()
    {
        //base.Awake();
        animator = GetComponentInChildren<Animator>();
        EnemyInitialize(new CharacterStatus("NPC01", 30, 5 ,2.5f, 1f), target);
        movement = GetComponent<AIMovement>();
        stateMachine = new StateMachine<Enemy>(this);
    }

    protected override void Initialize(CharacterStatus status)
    {
        base.Initialize(status);
    }

    protected override void Start()
    {
        base.Start();
        stateMachine.ChangeState(new MoveState(this, target));
    }

    protected override void Update()
    {
        base.Update();
        stateMachine.Update();
    }



    public override void Attack()
    {
        throw new System.NotImplementedException();
    }

    public override void Die()
    {
        if(isDead) { return; }
        isDead = true;
        stateMachine.ChangeState(new DeadState(this));
    }

    public override void Move()
    {
        movement.MoveTo(target.position);
    }

    public void StopMove()
    {
        movement.Stop();
    }


}