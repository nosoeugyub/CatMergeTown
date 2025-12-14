
using System.Collections.Generic;
using System.ComponentModel.Composition.Primitives;
using Unity.VisualScripting;
using UnityEngine;

public class PlayerCharacter : Combatant
{
    List<BasePlayerWeapon> weapons = new List<BasePlayerWeapon>(); //더미 무기 종류 무기를 몇개 착용할 수 있는지 그런 정보도 나중에 필요

    protected override void Start()
    {
        base.Start();
        currentHP = Status.Hp;
        if (weaponPrefab != null)
        {
            SetWeapon(weaponPrefab); //지금은 일단 원래 있는 무기로 설정
        }

        //이벤트 구독
        BattleEventBus.Instance.Subscribe<ItemGetEvent>(OnItemGet);

    }

    //무기 장착
    protected virtual void SetWeapon(GameObject weaponPrefab)
    {
        if (weaponPrefab != null)
        {
            this.weaponPrefab = weaponPrefab;

            Instantiate(weaponPrefab, weaponObj_Parent).TryGetComponent(out BasePlayerWeapon weapon);
            weapon.Initialize(this.transform);
            weapons.Add(weapon);
        }

    }
    public void OnItemGet(ItemGetEvent getEvent)
    {
        //아이템 획득 또는 기존 아이템 업그레이드 인벤토리 없어서 지금은 단순 무기만

        for (int i = 0; i < weapons.Count; i++)
        {
            if (getEvent.battleItemID == weapons[i].weaponData.ID)
            {
                weapons[i].LevelUp();
                return;
            }
        }

        //신규 무기 장착
        GameObject newWeaponOBJ = BattleManager.Instance.itemDataDic[getEvent.battleItemID].itemPrefab;
        SetWeapon(newWeaponOBJ);

    }


    public override void Die()
    {
        //사망 애니메이션 출력
        
        //게임 오버 이벤트
    }

    public override void BeAttacked(int damage)
    {

    }

    public void OnTriggerEnter(Collider other)
    {
        //경험치 오브젝트 획득
        if(other.CompareTag("Exp"))
        {
            // 경험치 공 스크립트 가져오기
            ExpOrb orb = other.GetComponent<ExpOrb>();

            if (orb != null)
            {
                BattleManager.Instance.levelSystem.AddExp(orb.expValue);

                ObjectPool.Instance.ReturnObjectToPool(orb.gameObject);
            }
        }
    }

    public override void Attack()
    {}

    public override void Move()
    {}
}