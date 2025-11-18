
using UnityEngine;

public class Enemy : Combatant
{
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
       


    protected override void Awake()
    {
        base.Awake();
        EnemyInitialize(new CharacterStatus("NPC01", 30, 5 ,5), target);
        movement = GetComponent<AIMovement>();
        stateMachine = new StateMachine<BaseCharacter>(this);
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
        throw new System.NotImplementedException();
    }

    public override void Move()
    {
        movement.MoveTo(target.position);
    }
}