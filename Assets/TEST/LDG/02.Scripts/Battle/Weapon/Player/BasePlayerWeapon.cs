using UnityEngine;

public abstract class BasePlayerWeapon : MonoBehaviour
{
    [Header("데이터 연결")]
    [SerializeField] protected WeaponDataSO weaponData;

    // 런타임(게임 중) 변하는 데이터
    [field: SerializeField] public int currentLevel { get; private set; } = 0;
    [field : SerializeField] public float currentCooldown { get; private set; } = 0;

    protected WeaponStat currentStats; // 현재 레벨의 스탯 캐싱

    protected Transform owner;

    // 초기화
    public void Initialize(Transform owner)
    {
        this.owner = owner;
    }


    protected virtual void Start()
    {
        // 초기화 (1레벨 스탯 적용)
        ApplyStats();
    }

    protected virtual void Update()
    {
        currentCooldown += Time.deltaTime;

        if(currentCooldown >= weaponData.GetStat(currentLevel).AttackCoolTime)
        {
            Attack();
            currentCooldown = 0;
        }

    }


    // 레벨업 시 외부에서 호출
    public void LevelUp()
    {
        if (currentLevel < weaponData.MaxLevel - 1)
        {
            currentLevel++;
            ApplyStats();
        }
        else if (weaponData.EvolutionWeapon != null) // 진화 로직 예시
        {
            // 진화 처리 (다른 무기로 교체 등)
            Evolve();
        }
    }

    private void ApplyStats()
    {
        // SO에서 현재 레벨에 맞는 데이터를 가져와 저장
        currentStats = weaponData.GetStat(currentLevel);
    }

    // 진화 처리
    public virtual void Evolve() { }

    // 실제 공격 로직 (자식 클래스에서 구현하도록 강제)
    public abstract void Attack();

    /// <summary>
    /// 0부터 시작하지만 실제 레벨은 +1된 값으로 반환
    /// </summary>
    /// <returns></returns>
    public int GetLevel()
    {
        return currentLevel+1; 
    }


}
 

    

