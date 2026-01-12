
using Cysharp.Threading.Tasks.Triggers;
using System.Runtime.CompilerServices;
using UnityEngine;

[RequireComponent(typeof(HitFeedBack))]
public class Enemy : Combatant
{ 
    //���¸ӽ�
    protected StateMachine<Enemy> stateMachine; 
    public StateMachine<Enemy> StateMachine => stateMachine;
    

    //����
    private GameObject weaponObj;
    private IEnemyWeapon currentWeapon; 
    public IEnemyWeapon CurrentWeapon => currentWeapon;

    protected AIMovement movement; //�̵�����
    protected HitFeedBack effect; //�ǰݷ���

    //�����ʿ��� ������ ����
    protected Transform target;
    public Transform Target => target;

    [SerializeField] private Transform headTransform; //머리 위치에 대한 정보(데미지를 띄울때 필요함)

    //���� ���� ���� Ȯ��
    protected bool canAttack = true;
    public bool CanAttack => canAttack;

    public bool isAttacked = false; //피격받았는지 확인을 위한 더미 코드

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
        //base.Awake();
        animator = GetComponentInChildren<Animator>();
        movement = GetComponent<AIMovement>();
        effect = GetComponent<HitFeedBack>();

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
        currentWeapon?.Attack();
    }

    public virtual void SetAttackPermission(bool canAttack)
    {

    }

    public void ChaseTarget(Transform _target)
    {
        //���� ���� ���¿����� ���� �б�
        if (currentWeapon != null)
        {
            stateMachine.ChangeState(new ArmoredMoveState());
        }
        else
        {
            stateMachine.ChangeState(new UnArmoredMoveState());
        }
    }

    public override void BeAttacked(int damage)
    {
        //데미지 팝업
        PopupTextPoolManager.Instance.SpawnText(damage.ToString(), headTransform.position + Vector3.up, Color.white);

        //넉백 + 색변환
        isAttacked = true;
        stateMachine.ChangeState(new HurtState());
        effect.OnHit();
    }
    public override void Die()
    {
        if (isDead) { return; }
        isDead = true;
        stateMachine.ChangeState(new DeadState(this));

        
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

   
}