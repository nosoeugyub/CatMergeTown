using FMOD.Studio;
using FMODUnity;
using System.Collections.Generic;
using UnityEngine;

using static Utill_Standard;
using static GlobalData;


public abstract class BasePlayerWeapon : MonoBehaviour
{
    [field: SerializeField] public WeaponDataSO weaponData {get; private set; }
    [SerializeField] private Color gizmoColor = Color.red;

    protected List<Collider> validTargets = new List<Collider>(); //감지된 타겟 리스트(보관용)


    //이펙트(파티클 또는 메쉬)
    [SerializeField] protected GameObject effectVisual;
    protected IWeaponEffect weaponEffect;

    //사운드
    [SerializeField] protected EventReference soundEvent;
    EventInstance soundInstance;

    // 런타임(게임 중) 변하는 데이터
    [field: SerializeField] public int currentLevel { get; private set; } = 0;
    [field : SerializeField] public float currentCooldown { get; private set; } = 0;
    [field : SerializeField] public float currentDuration { get; private set; } = 0;

    [SerializeField] protected int maxHitTargets = 20;
    [SerializeField] protected Collider[] hitColliders;
    protected WeaponStat currentStats; // 현재 레벨의 스탯 캐싱
    protected Transform owner; //현재 무기 장착중인 플레이어 트랜스폼(무기 범위 계산용)
    protected Transform effectPoint; //현재 무기의 이펙트를 설정할 위치

    protected IGetAnchorPosition anchor;
    
    protected DistanceComparer distanceComparer = new DistanceComparer(); //거리 별 타겟팅을 위한 비교자 클래스

    protected bool isActiveDuration = false;


    public float checkRange = 0;


    protected virtual void Awake()
    {
        // 인스펙터에 입력된 값으로 배열 생성
        hitColliders = new Collider[maxHitTargets];

        checkRange = weaponData.GetStat(0).AttackRange;
    }

    //초기화(무기에 대한 공격 범위 계산용 트랜스폼 할당, 이펙트 X)
    public void Initialize(Transform owner)
    {
        this.owner = owner;
    }
    //초기화(무기에 대한 공격 범위 계산용 트랜스폼 할당, 이펙트 O)
    public void Initialize(Transform owner, Transform effectPoint)
    {
        this.owner = owner;
        this.effectPoint = effectPoint;
    }

    public void Initialize(Transform owner, IGetAnchorPosition anchor, Transform effectPoint)
    {
        this.owner = owner;
        this.anchor = anchor;
        this.effectPoint = effectPoint;
    }

    protected virtual void Start()
    {
        // 초기화 (1레벨 스탯 적용)
        ApplyStats();
        EffectModifiy();
    }

    protected virtual void Update()
    {
        if(weaponData.GetStat(currentLevel).HitInterval >0)
        {
            //여기다가 공격 간격을 줄 수 있도록
        }

        // 지속시간 처리
        if (isActiveDuration)
        {
            currentDuration += Time.deltaTime;

            // Duration 종료
            if (currentDuration >= weaponData.GetStat(currentLevel).AttackDuration)
            {
                EndAttackDuration();
                isActiveDuration = false;
                currentDuration = 0f;
            }

            return; // 지속 중에는 재발동하지 않음
        }
        else
        {
            currentCooldown += Time.deltaTime;
            // 쿨타임 처리

            if (currentCooldown >= weaponData.GetStat(currentLevel).AttackCoolTime)
            {
                InvokeSound();
                Attack();
                isActiveDuration = true;
                currentCooldown = 0f;

                return;
            }
        }
    }

    // 레벨업 시 외부에서 호출
    public void LevelUp()
    {
        if (currentLevel < weaponData.MaxLevel - 1)
        {
            currentLevel++;
            ApplyStats();
            EffectModifiy();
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
    //이펙트 생성(있으면 패스) 및 수치값 적용
    private void EffectModifiy()
    {
        if (effectVisual == null)
            return;

        if (weaponEffect == null )
        {
            // 파티클 생성 (owner는 부모 transform)
            GameObject currentParticleObj = Instantiate(effectVisual, effectPoint);

            // 컴포넌트를 가져와서 멤버 변수(_cachedModifier)에 저장
            if (currentParticleObj.TryGetComponent(out IWeaponEffect weaponEffect))
            {
                this.weaponEffect = weaponEffect;
            }
            else
            {
                // 만약 프리팹에 스크립트가 없다면 로그 띄우고 종료 (안전장치)
                Debug.LogWarning("프리팹에 ParticleModifier가 없습니다!");
                return;
            }
        }
        weaponEffect.InitEffect(currentStats.AttackDuration, currentStats.AttackRange);
    }

    // 진화 처리
    public virtual void Evolve() { }

    // 실제 공격 로직 (자식 클래스에서 구현하도록 강제)
    public abstract void Attack();

    public virtual void EndAttackDuration() { } //지속시간이 존재하는 경우 처리할 종료메서드

    public float CalculateDamage()
    {
        return weaponData.GetStat(currentLevel).Attack;
    }

    protected void UpdateValidTargets(bool sortTargets = true)
    {
        validTargets.Clear(); // 리스트 초기화

        // 현재 레벨의 범위 가져오기
        float range = weaponData.GetStat(currentLevel).AttackRange;

        // 1. 범위 내 콜라이더 감지
        int hitCount = Physics.OverlapSphereNonAlloc(owner.position, range, hitColliders, 1 << EnemyLayer);

        // 2. 필터링 (죽은 적 제외)
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = hitColliders[i];

            // IDamageable이 있고, 죽지 않은 경우에만 리스트에 추가
            if (col.TryGetComponent(out IDamageable damageable))
            {
                if (!damageable.IsDead)
                {
                    validTargets.Add(col);
                }
            }
        }

        // 3. 거리순 정렬 (옵션)
        if (sortTargets && validTargets.Count > 0)
        {
            distanceComparer.center = owner.position;
            validTargets.Sort(distanceComparer);
        }
    }



    /// <summary>
    /// 0부터 시작하지만 실제 레벨은 +1된 값으로 반환
    /// </summary>
    public int GetLevel()
    {
        return currentLevel+1; 
    }


    //사운드 관련 메서드
    private void InitWeaponSound()
    {
        soundInstance = RuntimeManager.CreateInstance(soundEvent);

        if(effectPoint != null)
        {
            soundInstance.set3DAttributes(RuntimeUtils.To3DAttributes(effectPoint.position));
        }
        else
        {
            soundInstance.set3DAttributes(RuntimeUtils.To3DAttributes(vector3zero));
        }

            soundInstance.setParameterByNameWithLabel("WeaponType", FMODParameter.ToWeaponTypeLabel(weaponData.W_Type));
    }

    protected void InvokeSound()
    {
        InitWeaponSound();

        soundInstance.start();

        soundInstance.release();
    }


    private void OnDrawGizmosSelected()
    {
        // 1. 필요한 데이터 유효성 검사
        if (weaponData == null)
        {
            // 아직 SO 데이터가 연결되지 않았다면 기본값으로 그립니다.
            Gizmos.color = Color.gray;
            Gizmos.DrawWireSphere(transform.position, 1f);
            return;
        }

        // 2. 현재 레벨의 공격 사거리를 가져옵니다.
        // (디버깅 목적이므로 편의상 레벨 0의 스탯을 사용하거나, 현재 레벨 스탯을 사용합니다.)
        // 여기서는 가장 보수적인 레벨 0의 스탯을 가져오는 것을 추천합니다.
        //float currentRange = weaponData.GetStat(0).AttackRange;
        float currentRange = checkRange;

        // 3. 기즈모 색상 설정
        Gizmos.color = gizmoColor;
        
        

        Gizmos.DrawWireSphere(transform.position, currentRange);
    }

}