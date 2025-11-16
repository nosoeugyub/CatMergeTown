using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 풀링할 오브젝트 종류
/// </summary>
public enum PoolType
{
    // 작업 게이지 UI
    TaskGauge,
   
    // 과일, 재료 아이템 예시
    Apple, // 사과
    Strawberry, //딸기
    Blueberry, //블루베리
    Lemon, //레몬
    Coconut, //코코넛
   
    //주스
    AppleJuice,
    StrawberryJuice,
    BlueberryJuice,
    LemonJucie,
    CoconutJuice,

    //Tree
    AppleTree,
    StrawberryTree,
    BlueberryTree,
    LemonTree,
    CoconutTree,

    //제작대 Craft
    AppleJuiceMaker, //사과 주스
    StrawberryJuiceMaker, //딸기 주스
    BlueberryJuiceMaker, //블루베리 주스
    LemonJuiceMaker, //레몬 주스
    CoconutJuiceMaker, // 코코넛 주스
    SalesCounter, // 계산대
   
    //진열대
    AppleDisplayStand, // 사과 진열대
    StrawberryDisplayStand, // 딸기 진열대
    BlueberryDisplayStand, // 블루베리 진열대
    LemonDisplayStand, // 레몬 진열대
    CoconutDisplayStand, //코코넛 진열대

    // 필요한 타입 추가...
    Customer,
    // Production
    Money_fx,
    MoneyObject,
    TaskGauge_JuiceMaker, // 주스메이커 전용 게이지

    
    FruitSeed, //씨앗


    //UI타입
    UI_FacilityUpgrade , //업그레이드 ui
    ZoneTaskGauge, // zone성장 게이지ui

    AppleTreeZoneGroup,
    BlueBerryTreeZone,
    CoconutTreeZoneGroup,
    LemonTreeZoneGroup,
    StrawBerryTreeZone,
}


/// <summary>
/// 풀링 설정 데이터를 담는 ScriptableObject.
/// 에디터에서 관리 가능하며, ObjectPoolManager가 참조하여 사용.
/// </summary>
[CreateAssetMenu(fileName = "PoolConfig", menuName = "Pool/Pool Config")]
public class PoolConfig : ScriptableObject
{
    /// <summary>
    /// 개별 풀 설정 데이터 구조체
    /// </summary>
    [Serializable]
    public class PoolData
    {
        [Tooltip("풀링할 타입 (PoolType 열거형으로 구분)")]
        public PoolType poolType;

        [Tooltip("풀링할 Prefab")]
        public GameObject prefab;

        [Tooltip("초기 생성 개수")]
        [Range(1, 100)]
        public int defaultCapacity = 5;

        [Tooltip("최대 풀 크기")]
        [Range(1, 500)]
        public int maxSize = 50;
    }

    /// <summary>
    /// 에디터에서 등록된 풀 설정 리스트
    /// </summary>
    [SerializeField] private List<PoolData> _pools = new List<PoolData>();

    /// <summary>
    /// 외부에서 읽기 전용 접근 가능한 풀 리스트
    /// </summary>
    public List<PoolData> Pools => _pools;

    //// [선택 사항] 에디터 검증용 코드
    //// Prefab에 올바른 컴포넌트가 붙어있는지 확인 가능
    //private void OnValidate()
    //{
    //    foreach (var pool in _pools)
    //    {
    //        if (pool.prefab != null)
    //        {
    //            string typeName = pool.poolType.ToString();
    //            var component = pool.prefab.GetComponent(typeName);
    //            if (component == null)
    //            {
    //                Debug.LogWarning($"[PoolConfig] Prefab '{pool.prefab.name}'에 '{typeName}' 컴포넌트가 없습니다!");
    //            }
    //        }
    //    }
    //}
}