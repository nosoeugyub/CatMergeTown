using System;
using System.Collections.Generic;
using UnityEngine;
using RPGStatSystem;

public class PlayerCharacter : Combatant, IExperienceReceiver, IItemGetter, ITargetable, IDependencyInjectable
{
    // 의존성 주입을 통해 할당받을 서비스들
    private LevelSystem _levelSystem;
    private ItemRepository _itemRepository;

    [field: SerializeField] public GameObject CameraRoot;

    private List<BasePlayerWeapon> weapons = new List<BasePlayerWeapon>();
    private IGetAnchorPosition _anchor;
    [SerializeField] private EffectPointContainer effectPoints;

    #region ITargetable 구현부
    public Transform TargetTransform => transform;
    public Faction TargetFaction => Faction.Player;
    public bool IsAlive => !isDead;
    public bool IsStructure => false;
    public bool IsBoss => false;
    public bool IsForcedTarget => false;
    public float CurrentHealth => currentHP;

    public event Action<ITargetable> OnDeath;
    #endregion

    // 1. 의존성 주입 (활성화 전 호출됨)
    public void InjectDependencies(IServiceResolver resolver)
    {
        _levelSystem = resolver.Get<LevelSystem>();
        _itemRepository = resolver.Get<ItemRepository>();

        // 만약 부모 클래스인 Combatant도 주입이 필요하다면 여기서 호출 가능
    }

    protected override void Start()
    {
        base.Start();

        // 2. 내부 컴포넌트만 초기화
        _anchor = GetComponent<IGetAnchorPosition>();
        currentHP = characterStats.GetStatValue(StatType.MaxHealth);

        if (weaponPrefab != null)
        {
            SetWeapon(weaponPrefab);
        }

        BattleEventBus.Instance.Subscribe<ItemGetEvent>(OnItemGet);
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        if (targetManagement != null)
        {
            targetManagement.RegisterTarget(this);
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        if (targetManagement != null)
        {
            targetManagement.UnregisterTarget(this);
        }
    }

    protected virtual void SetWeapon(GameObject weaponPrefab)
    {
        if (weaponPrefab != null)
        {
            this.weaponPrefab = weaponPrefab;
            var instance = Instantiate(weaponPrefab, weaponObj_Parent);

            if (instance.TryGetComponent(out BasePlayerWeapon weapon))
            {
                weapon.Initialize(this.transform, _anchor, effectPoints.GetParticlePoint(weapon.weaponData.W_Type));
                weapons.Add(weapon);
            }
        }
    }

    public void OnItemGet(ItemGetEvent getEvent)
    {
        for (int i = 0; i < weapons.Count; i++)
        {
            if (getEvent.battleItemID == weapons[i].weaponData.ID)
            {
                weapons[i].LevelUp();
                return;
            }
        }

        // 3. 주입받은 리포지토리를 통해 아이템 데이터 접근
        if (_itemRepository != null && _itemRepository._itemDataDic.TryGetValue(getEvent.battleItemID, out var itemData))
        {
            SetWeapon(itemData.itemPrefab);
        }
    }

    public override void Die()
    {
        if (isDead) return;
        isDead = true;
        OnDeath?.Invoke(this);
    }

    public override void BeAttacked(float damage)
    {
        isAttacked = true;
    }

    // 4. 주입받은 LevelSystem 활용
    public bool CanReceiveExperience => _levelSystem != null && _levelSystem.CanGetExp;

    public void AddExperience(double amount)
    {
        _levelSystem?.AddExp(amount);
    }

    public override void Attack() { }
    public override void Move() { }
}