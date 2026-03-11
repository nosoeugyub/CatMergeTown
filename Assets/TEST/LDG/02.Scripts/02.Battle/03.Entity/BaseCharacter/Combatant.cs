
using FMODUnity;
using RPGStatSystem;
using System;
using UnityEngine;

[RequireComponent(typeof(HitReceiver))]
[RequireComponent(typeof(HitFeedBack))]
public abstract class Combatant : BaseCharacter, IDamageable
{
    [SerializeField] protected Transform weaponObj_Parent;
    [SerializeField] protected GameObject weaponPrefab;

    [SerializeField] protected EventReference hitSound;
    [SerializeField] protected EventReference deadSound;

    [SerializeField] protected LayerMask attackableLayer;

    protected TargetManagement targetManagement;


    protected bool canAttack = true;
    public bool CanAttack => canAttack;

    public bool isAttacked = false; //피격받았는지 확인을 위한 더미 코드


    protected bool isDead = false;
    public bool IsDead => isDead;

    [SerializeField] protected float currentHP;

    public Vector3 Position => transform.position;

    protected override void Awake()
    {
        base.Awake();

       
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        if(targetManagement == null)
        {
            targetManagement = ServiceLocator.Instance.Get<TargetManagement>();
        }
        

    }

    protected override void OnDisable()
    {
        base.OnDisable();
    }

    public abstract void Attack();

    public abstract void BeAttacked(float damage);

    public void TakeDamage(float damage)
    {
        if(!isDead)
        {
            currentHP -= damage;

            //받은 데미지 텍스트 띄우기 + 무적, 기타 다른 수치 적용에 필요
            BeAttacked(damage);

            var SFXSoundInvokeEvent = new SFXSoundInvokeEvent(hitSound, transform.position);
            BattleEventBus.Instance.Publish(SFXSoundInvokeEvent);
            //피격 애니메이션 발동
            //Debug.Log(gameObject.name +"피격");


            if (currentHP <= 0)
            {
                Die();
                SFXSoundInvokeEvent = new SFXSoundInvokeEvent(deadSound, transform.position);
                BattleEventBus.Instance.Publish(SFXSoundInvokeEvent);

            }
        }
        
    }

    public void TakeHeal(float healAmount)
    {
        if (!isDead)
        {
            currentHP += healAmount;
            if (currentHP > characterStats.GetStatValue(StatType.MaxHealth))
                currentHP = characterStats.GetStatValue(StatType.MaxHealth);
        }
    }

}