
using UnityEngine;

public class PlayerCharacter : Combatant
{
    //[SerializeField] private BasePlayerWeapon weapon;
    BasePlayerWeapon weapon;

    protected override void Start()
    {
        base.Start();
        currentHP = Status.Hp;

        if (weaponPrefab != null)
        {
            SetWeapon(weaponPrefab); //지금은 일단 원래 있는 무기로 설정
        }
    }

    //무기 장착
    protected virtual void SetWeapon(GameObject weaponPrefab)
    {
        if (weaponPrefab != null)
        {
            this.weaponPrefab = weaponPrefab;

            Instantiate(weaponPrefab, weaponObj_Parent).TryGetComponent(out BasePlayerWeapon weapon);
            weapon.Initialize(this.transform);
        }

    }


    protected override void Update()
    {
        //if(weapon.Attack)
    }


    public override void Attack()
    {
        //weapon.Attack();
    }

    public override void Die()
    {
        //사망 애니메이션 출력
        
        //게임 오버 이벤트
    }

    public override void Move()
    {
        //이동 로직
    }

    public override void BeAttacked()
    {
        throw new System.NotImplementedException();
    }
}