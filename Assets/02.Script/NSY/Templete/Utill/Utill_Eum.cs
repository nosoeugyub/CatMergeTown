

using System;
using UnityEngine;

public static class Utill_Eum
{
    /// <summary>
    /// 튜토리얼 목표 달성을 위한 조건 (주체/대상)을 정의합니다.
    /// CSV의 'TutorialCondition' 컬럼과 매칭됩니다.
    /// </summary>
    public enum TutorialCondition
    {
        None,
        Strawberry,           //딸기
        StrawberryJuice,    // 딸기 주스
        StrawberryZone,     // 딸기밭
        StrawberryJuiceMaker, //딸기주스 블랜더
        StrawberryJuiceDisplay, // 딸기주스 진열대

        Blueberry, //블루베리
        BlueberryJuice, //블루베리 주스
        BlueberryZone, //블루베리 밭
        BlueberryJuiceMaker , // 블루베리 주스 블랜더
        BlueberryJuiceDisplay , // 블루베리 진열대

        Lemon, //레몬
        LemonJuice, //레몬주스
        LemonZone, //레몬 밭
        LemonJuiceMaker , //레몬 주스 블랜더 
        LemonJuiceDisplay , //레몬 주스 진열대

        StrawberryJuiceMaker_0,
        StrawberryJuiceDisplay_1,
        Strawberry_2,
        Strawberry_3,
        StrawberryJuiceMaker_4,
        StrawberryJuiceMaker_5,
        StrawberryJuiceDisplay_6,
        Counter_7,
        StrawberryJuiceMaker_8,
        Strawberry_9,

        Area, //영역
        Woker, //직원

        Counter, // 카운터

    }

    /// <summary>
    /// 튜토리얼 목표 달성을 위한 행동을 정의합니다.
    /// CSV의 'TutorialAction' 컬럼과 매칭됩니다.
    /// </summary>
    public enum TutorialAction
    {
        None,
        Arrive,         // 도착하기 (목표 위치 도달)
        Harvest,       // 얻기
        MakeJuice,        //juice만들기
        Seed,
        BuildJuiceBlender,
        BuildDisplay,
        JuiceDisplay,
        JuicePickup,
        ZoneOpen, //밭오픈
        UnLock_2, //2구역 열기
        UnLock_3, //3구역 열기
        Watering ,//물주기
        BuildCounter,

        StrawberryJuiceSell, //딸기 주스 팔기
        LemonJuiceSell, //레몬 주스 팔기
        BlueberryJuiceSell, //블루베리 주스 팔기
        Upgrade, // 업그레이드
        Seeds, //복수심기
    }

    /// <summary>
    /// 튜토리얼 완료 시 실행할 클리어 액션의 종류를 정의합니다.
    /// CSV의 'TutorialClearAction' 컬럼과 매칭됩니다.
    /// </summary>
    public enum TutorialClearActionType
    {
        None,
        ShowEndingCutscene, // 엔딩 컷신 표시
        PlaySoundEffect,    // 특정 효과음 재생
    }

    /// <summary>
    /// 튜토리얼 시작 시 실행될 수 있는 시각적/시스템 옵션의 종류를 정의합니다.
    /// 새로운 옵션을 추가할 때 여기에 항목을 추가합니다.
    /// </summary>
    public enum StartOptionType
    {
        None,
        CamMove,        // 카메라 이동 연출
        TextMove,       // 텍스트/UI 이동 연출
        SpawnArrow,     // 화살표 스폰
    }

    /// <summary>
    /// 튜토리얼 완료 시 실행될 수 있는 액션 (보상, 컷신 등)의 종류를 정의합니다.
    /// 새로운 완료 액션을 추가할 때 여기에 항목을 추가합니다.
    /// </summary>
    public enum TutorialActionType
    {
        None,
        Reward,         // 플레이어에게 보상 지급 (골드, 아이템 등)
        CameraCutscene, // 완료 후 카메라 컷신 재생
        UnlockFeature   // 특정 기능 잠금 해제
    }

    /// <summary>
    ///  보상 타입을 정의하는 enum (별도 파일로 분리 권장)
    /// </summary>
    public enum RewardType
    {
        Money,
        Gem,
        SpecialItem
    }





    // 어떤 재배 방식을 사용할지 선택하기 위한 Enum
    public enum HarvestType
    {
        Shake,
        Instant
        // 새로운 재배 방식을 추가할 때마다 여기에 항목을 추가해야 합니다.
    }

    public enum CharacterAnimState
    {
        Idle = 0,
        Walk = 1,
        Run = 2,

        IdleCarriage = 3,
        WalkCarriage = 4,
        pick_low = 5, //나무종류에따른 애니메이션 (높은나무의 크기..사과나무)
        pick_mid = 6, // 나무 종류에 따른 애니메이션 ( 중간나무의크기..레몬나무)
        pick_top = 7, // 나무 종료에 따른 애니메이션 ( 작은나무의 크기..딸기나무.)
        Music = 8,
        VaccumIdle = 9,
        VaccumWalk = 10,
        CutterIdle = 11,
        CutterWalk = 12,
        Sowing_idle = 13, //씨뿌리기 
        Sowing_Walk = 14,
        Kick = 15, //발차기(야자수 ...)
        Watering_Idle = 16, //물주기
        Watering_Walk = 17,
        CloseBottle = 18,
        CoconutCutting = 19,
        CounterTyping = 20,
        CarrageJuice_Idle =21,
        CarrageJuice_Walk = 22
        
        // ... 필요한 다른 상태들을 여기에 추가 ...
    }


    // 값은 반드시 2의 거듭제곱(1, 2, 4, 8...)이어야 합니다.
    [System.Flags]
    public enum ItemCategory
    {
        None = 0,
        RawMaterial = 1,      // 원자재 속성
        ProcessedGood = 2,    // 가공품(완성품) 속성
        Currency = 4,         // 재화 속성
        Sellable = 8          // 판매 가능 속성
                              // ... 향후 필요한 속성들을 여기에 추가 ...
    }

    // 1. 어디에 쌓을지 위치 '종류'를 정의합니다.
    public enum StackLocation
    {
        Back,
        Hands
    }

    public enum DisplayMethodType
    {
        Jump,   // 점프하는 연출
        Slide,  // 미끄러지는 연출 (나중에 추가할 수 있음)
        Fade    // 서서히 나타나는 연출 (나중에 추가할 수 있음)
    }

    public enum FacilityKey
    {
        None,
        FruitZone,
        JuiceMaker,
        DisplayStand,
        SalesCounter,
    }
    /// <summary>
    /// 미션 클리어 조건 타입
    /// </summary>
    public enum MissionClearConditionType
    {
        Seed,           // 씨뿌리기
        Harvest,        // 수확하기
        MakeJuice,      // 주스 만들기
        Display,        // 진열하기
        JuiceSell,           // 판매하기
        BuildJuiceBlender, // 블랜더 건설
        BuildDisplay, // 진열대 건설
        ZoneOpen, //밭 오픈 (zone)
        Upgrade, //업그레이드 (가격만)
        UnLock_2, //2번째 해금 ( 영역이라던지 ,,레벨이라던지)
        UnLock_3,
        GetMoney, //돈벌기
        DeliveryScout, // 운송직원 스카웃
        Watering, //물주기
        HarvestScout, //재배직원 스카웃
        DisplayScout, //진열대직원 스카웃
        SellerScout_01, // 계산대 직원
        SellerScout_02, // 계산대 직원
        // 직원뽑기?
    }
    //미션 조건에 사용될 주체 (딸기,영역,직원 , 사과...등등)
    public enum missionClearCondition_Target
    {
        None = 0,
        Strawberry,
        Blueberry,
        Lemon,
        Apple,
        Coconut,


        Money,  //1차재화 돈
        Area, //영역
        Worker, //직원

        PlayerLevel,//플레이어 레벨
    }

    public enum JuiceType
    {
        None,
        Apple,
        Strawberry,
        Blueberry,
        Lemon,
        Coconut,
        Tomato,
    }

    public enum CurrencyType
    {
        Money,
        Apple,
        Strawberry,
        Blueberry,
        Lemon,
        Coconut,
        AppleJuice,
        StrawberryJuice,
        BlueberryJuice,
        CoconutJuice,
        LemonJuice
    }

    public enum TreeType
    {
        AppleTree, //사과
        BlueBerry, // 
        StrowberryTree, //
        CoconutTree, //
        LemonTree,
    }



    public enum HarvestTimingType
    {
        OverTime,       // 애니메이션 시간 동안 N초마다 드랍
        OnAnimationEvent  // 애니메이션 이벤트가 발생하는 특정 순간에 드랍
    }


    // 어떤 종류의 재배 영역인지 정의합니다.
    public enum ZoneTypeFruit
    {
        StrawberryField,
        AppleOrchard,
        BlueBerry
    }

    // 플레이어가 장착할 장비 종류를 
    public enum EquipmentType
    {
        None = 0,
        Vaccum, //청소기
        RodStrategy, //막대기
        Cutter, //예초기
        Seed ,//씨뿌리기
        WateriongPot, // 물주기
        Kick, //발차기(야자나무)
        CounterTyping, // 계산

    }
    //장비가 어떤 역할ㅇ르 하는지의 타입
    public enum ActionType
    {
        None = 0,
        Harvest, // 수확 (예: 나무에서 열매떨어트리기
        Gather ,  // 채집 (예:열매줍기
        All ,
    }

    // 주스 제작기 상태 정의
    public enum JuiceMakerState
    {
        Idle,           // 아무것도 안 함
        Processing      // 가공 중 (Outputting 연출이 병렬로 실행될 수 있음)
    }

    // 1. Zone의 유형을 정의합니다. (Farming, Lumber, Orchard 등)
    public enum ZoneType
    {
        Farming, // 블루베리/딸기 등등 (심기 -> 성장 -> 수집)
        Lumber,  // 나무 A (심기 -> 성장 -> 베기 -> 수집)
        Orchard  // 나무 B (물주기 -> 성장 -> 차기 -> 수집)
    }

    /// <summary>
    /// HarvestableZone의 상태 변경을 알리는 데 사용되는 이벤트 타입 Enum
    /// </summary>
    public enum ZoneStateEvent
    {
        Watering,
        /// <summary>
        /// 기본 또는 정의되지 않은 상태
        /// </summary>
        None,
        /// <summary>
        /// 오브젝트를 비활성화해야 할 때
        /// </summary>
        Disable,
        Seeding,
        /// <summary>
        /// 씨앗 심기 단계가 시작될 때 (오브젝트 숨기기)
        /// </summary>
        SeedingEnter,
        /// <summary>
        /// 특정 위치에 씨앗이 심어졌을 때 (작은 묘목 활성화)
        /// </summary>
        SeedingProgress,
        /// <summary>
        /// 성장 단계가 시작될 때 (성장 애니메이션 시작)
        /// </summary>
        GrowingStart,
        Collectiong,
        // 필요에 따라 다른 상태 이벤트(예: 수확 준비 완료 등)를 여기에 추가할 수 있습니다.
        CoconutGrowing,//코코넛나무잘랄때
    }

    //업그레이드 목록
    public enum UpgradeItemType
    {
        None=0 ,
        ProductPrice , //생산품가격
        ProductSpeed, //생산 속도
        
    }


    public enum ItemType { Tool, Seed, Crop, Consumable }
}
