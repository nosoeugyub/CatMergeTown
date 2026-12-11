using UnityEngine;

namespace CatMergeTown.Data
{
    /// <summary>
    /// 메커닉 §3 수치 표의 조정 변수. 값은 에셋(Assets/CatMergeTown/Data/GameConfig.asset)에서 읽는다.
    /// 필드 초기값은 에셋을 처음 만들 때만 쓰이는 §3 기본값이고, [Range] 는 §3 "범위" 열이다
    /// (DataValidator 가 이 범위를 읽어 검사한다).
    /// 런타임 코드는 값을 복사해 두지 말고 매번 이 에셋에서 읽는다 → 에셋 값만 바꾸면 동작이 바뀐다.
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "CatMergeTown/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("M1 보드")]
        [Tooltip("board_w — 보드 가로 칸 수")]
        [Range(6, 7)] public int boardWidth = 7;

        [Tooltip("board_h — 보드 세로 칸 수. 기본 7×7 (성엽님 결정 11-29, 메커닉 §3 [제안] 7×9 대체)")]
        [Range(6, 8)] public int boardHeight = 7;

        [Header("M4 에너지")]
        [Tooltip("energy_max — 자연 회복 상한. 플레이테스트(2026-12-01): 5 는 광고 없이 마을을 끝낼 수 없어 30 으로 올림")]
        [Min(1)] public int energyMax = 5;

        [Tooltip("energy_regen_sec — 자연 회복 주기(초) (컨셉 고정)")]
        [Min(1)] public int energyRegenSec = 120;

        [Tooltip("energy_start_first — 첫 마을 시작 에너지")]
        [Range(10, 40)] public int energyStartFirst = 20;

        [Header("M3 생산기 (generators.csv 칸이 비었을 때 쓰는 기본값)")]
        [Tooltip("gen_capacity — 생산기 생산량(충전량)")]
        [Range(6, 20)] public int genCapacity = 10;

        [Tooltip("gen_cooldown_sec — 생산기 쿨타임(초)")]
        [Range(60, 600)] public int genCooldownSec = 180;

        [Header("M9 인벤토리 / M5 주문 / M7 리롤")]
        [Tooltip("village_inventory_base — 마을 인벤토리 기본 칸")]
        [Range(2, 8)] public int villageInventoryBase = 4;

        [Tooltip("inventory_slot_gem_base — 인벤토리 칸 구매 첫 값 (다이아, 12-11 5-7)")]
        [Range(1, 100)] public int inventorySlotGemBase = 10;

        [Tooltip("inventory_slot_gem_growth — 칸을 살 때마다 값 배수")]
        [Range(1f, 3f)] public float inventorySlotGemGrowth = 1.6f;

        [Tooltip("inventory_slot_max_buy — 살 수 있는 칸 수 (기본 칸 + 이만큼)")]
        [Range(0, 28)] public int inventorySlotMaxBuy = 8;

        [Tooltip("open_orders_max — 동시에 열리는 필수 주문")]
        [Range(1, 3)] public int openOrdersMax = 3; // 12-05: 손님 최대 3명 (성엽님 요청)

        [Tooltip("12-10 가십하버식 주문 칸 1→2→3: 이 마을에서만 납품 수에 따라 손님 칸이 늘어난다 (비우면 처음부터 open_orders_max)")]
        public string orderSlotRampVillage = "V01";

        [Tooltip("12-10: 손님 칸 2개가 되는 납품 수 (orderSlotRampVillage 안)")]
        [Min(0)] public int orderSlot2AfterDeliveries = 1;

        [Tooltip("12-10: 손님 칸 3개가 되는 납품 수 (orderSlotRampVillage 안)")]
        [Min(0)] public int orderSlot3AfterDeliveries = 4;

        [Header("랜덤 주문 (12-06 4단계: 이야기 주문 뒤 빈자리를 주민 풀로 채운다)")]
        [Tooltip("랜덤 주문 골드 = 기본 + 필요한 탭 수(개수 × 2^(단계-1) 합) × 이 값 (12-06 5단계: 단계가 오르면 드는 에너지만큼 골드도 오른다)")]
        [Min(0)] public int randomOrderGoldBase = 6;
        [Min(0)] public float randomOrderGoldPerTap = 3f;

        [Tooltip("랜덤 주문 에너지 보상 = 기본 + 필요한 탭 수 × 이 % (반올림)")]
        // 12-11 D1 (10마을 6~7일): 1 + 50% → 0 + 25%. 에너지가 접속을 끝내게 (가십하버식)
        [Min(0)] public int randomOrderEnergyBase = 0;
        [Range(0f, 100f)] public float randomOrderEnergyPerTapPct = 25f;

        [Tooltip("앞 마을 주민이 손님으로 랜덤 주문을 낼 확률 %")]
        [Range(0f, 100f)] public float randomOrderGuestPct = 25f;

        [Tooltip("랜덤 주문 3번째부터 요구가 2줄(다른 체인)일 확률 %")]
        [Range(0f, 100f)] public float randomOrderTwoLinePct = 35f;

        [Tooltip("마을 시작 시 열리는 필수 주문 수 (레벨 §2: 마을 1은 주문 1만 열리고 주문 2부터 동시 2개). open_orders_max 를 넘지 않는다")]
        [Range(1, 3)] public int openOrdersAtVillageStart = 1;

        [Tooltip("reroll_per_village — 마을당 리롤 (컨셉 고정)")]
        [Min(0)] public int rerollPerVillage = 1;

        [Tooltip("행운 카드(증강) 켜기. 12-10 30명 테스트에서 재미없다는 의견이 나와 끔 — 코드·데이터는 지우지 않았다. 다시 켜려면 true")]
        public bool augmentsEnabled = true;

        [Tooltip("증강 후보 수 (M7: 후보 3장 중 1장, 컨셉 고정)")]
        [Min(1)] public int augmentCandidateCount = 3;

        [Tooltip("증강 장착 칸 (12-06: 증강은 게임 전체에서 영구 보유, 장착한 것만 효과 — 후반 생산·머지 속도 인플레이션 방지)")]
        [Range(1, 6)] public int augmentEquipSlots = 3;

        [Header("M7 증강 상한 (cap_group)")]
        [Tooltip("cap_extra_recipe — 생산기 1개당 보조 레시피 수")]
        [Range(1, 3)] public int capExtraRecipe = 2;

        [Tooltip("cap_bonus_output — 생산기 1개당 확률 출력 합(%)")]
        [Range(30f, 75f)] public float capBonusOutputPct = 50f;

        [Tooltip("cap_merge_luck — 머지 행운 합(%)")]
        [Range(10f, 50f)] public float capMergeLuckPct = 30f;

        [Tooltip("cap_cooldown_down — 쿨타임 감소 합(%), 생산기별")]
        [Range(20f, 70f)] public float capCooldownDownPct = 40f;

        [Tooltip("cap_capacity_up — 충전량 증가 합(회), 생산기별")]
        [Range(4, 20)] public int capCapacityUp = 10;

        [Tooltip("cap_gold_up — 골드 증가 합(%)")]
        [Range(50f, 200f)] public float capGoldUpPct = 100f;

        [Header("레벨 규칙 (레벨 §2)")]
        [Tooltip("N — 마지막 복구율 증강 기준을 넘은 뒤 남아야 하는 필수 주문 수 (컨셉 §2 완료 직전 증강 방지, 레벨 §2 N=2)")]
        [Min(0)] public int minOrdersAfterLastAugment = 2;

        [Header("M6 복구 연출 (콘텐츠 §2-5)")]
        [Tooltip("복구 단계 전환 연출 길이(초) — 중간 단계(40%) 전환. 콘텐츠 §2-5 = 2초")]
        [Min(0f)] public float restoreStageTransitionSec = 2f;

        [Tooltip("복구 완료 연출 길이(초) — 마지막 단계(100%). 콘텐츠 §2-5 = 4초")]
        [Min(0f)] public float restoreCompleteSec = 4f;

        [Tooltip("복구 단계 전환(중간) 연출을 탭으로 스킵할 수 있는가. 콘텐츠 §2-5 = 스킵 없음")]
        public bool restoreStageSkippable = false;

        [Tooltip("복구 완료(100%) 연출을 탭으로 스킵할 수 있는가. 콘텐츠 §2-5 = 가능")]
        public bool restoreCompleteSkippable = true;

        [Header("로비 연출 (콘텐츠 §2-5)")]
        [Tooltip("마을 완료 후 로비 카메라가 다음 마을 핀으로 이동하는 시간(초). 12-08 피드백: 3초 등속은 지루하고 탭하면 뚝 끊김 → 1초에 빠르게 출발해 천천히 멈춘다")]
        [Min(0f)] public float lobbyCameraSec = 1f;

        [Tooltip("로비 카메라 이동을 탭으로 스킵할 수 있는가. 콘텐츠 §2-5 = 가능")]
        public bool lobbyCameraSkippable = true;

        [Header("오프닝 연출 (콘텐츠 §2-5)")]
        [Tooltip("오프닝 컷 전체 길이(초). 장면마다 이 값을 장면 수로 나눠 쓴다. 콘텐츠 §2-5 = 30초 이내")]
        [Range(1f, 30f)] public float openingMaxSec = 30f;

        [Tooltip("오프닝을 스킵할 수 있는가. 콘텐츠 §2-5 = 가능")]
        public bool openingSkippable = true;

        [Header("M7 증강 화면 (콘텐츠 §2-5)")]
        [Tooltip("증강 획득 연출 길이(초) — 카드를 고른 직후. 12-08 피드백 '너무 순식간에 꺼짐' → 2.5초, 0.6초 뒤부터 탭하면 닫힌다")]
        [Min(0f)] public float augmentAcquireSec = 2.5f;

        [Header("M8 광고")]
        [Tooltip("ad_daily_limit — 광고 종류별 하루 횟수")]
        [Range(0, 10)] public int adDailyLimit = 5;

        [Tooltip("에너지 충전 광고 보상 (M8 표: 에너지 +5). 상한을 넘어도 그대로 보유한다")]
        [Min(1)] public int adEnergyReward = 5;

        [Tooltip("보상 2배 광고 배수 (M8 표: 스테이지 보상 2배)")]
        [Min(1)] public int adStageRewardMultiplier = 2;

        [Tooltip("가짜 광고 대기 시간(실제 초). SDK 연동 전 테스트용 (M8: 3초 대기 화면)")]
        [Min(0.1f)] public float fakeAdSeconds = 3f;

        [Header("다이아·방울 (12-04 T-109, 가십하버·머지 맨션 참고)")]
        [Tooltip("처음 주는 다이아")]
        [Min(0)] public int diamondStart = 10;

        [Tooltip("섬 홈 해금 건물을 고쳐 다음 마을을 열 때 주는 다이아")]
        [Min(0)] public int diamondPerVillage = 10;

        [Tooltip("미션 1개 완료 때 주는 다이아")]
        [Min(0)] public int diamondPerMission = 1;

        [Tooltip("방울을 바로 꺼내는 다이아 — 3단계 이하")]
        [Min(1)] public int bubbleDiamondTier3 = 3;

        [Tooltip("방울을 바로 꺼내는 다이아 — 4단계")]
        [Min(1)] public int bubbleDiamondTier4 = 5;

        [Tooltip("방울을 바로 꺼내는 다이아 — 5단계 이상")]
        [Min(1)] public int bubbleDiamondTier5 = 8;

        [Header("다이아 소모처 (12-08 로드맵 3차: 에너지 충전·쿨타임 스킵·증강 리롤)")]
        [Tooltip("무료 리롤을 다 쓴 뒤 증강 리롤 1번 다이아")]
        [Min(1)] public int diamondRerollCost = 2;

        [Tooltip("쿨타임 중인 생산기를 바로 가득 채우는 다이아")]
        [Min(1)] public int diamondCooldownSkip = 3;

        [Tooltip("에너지 0 팝업 [다이아로 충전] 가격")]
        [Min(1)] public int diamondEnergyCost = 5;

        [Tooltip("[다이아로 충전] 으로 받는 에너지")]
        [Min(1)] public int diamondEnergyAmount = 15;

        [Header("개발·QA 빌드")]
        [Tooltip("time_scale — 에너지 회복·쿨타임 시간 배율. 개발·QA(Debug) 빌드에서만 적용, 출시 빌드는 1 고정")]
        [Range(1f, 60f)] public float devTimeScale = 10f;

        public Vector2Int BoardSize => new Vector2Int(boardWidth, boardHeight);
        public int BoardCellCount => boardWidth * boardHeight;

        /// <summary>실제로 적용할 시간 배율. 출시(비 Debug) 빌드는 항상 1.</summary>
        public float EffectiveTimeScale => Debug.isDebugBuild ? devTimeScale : 1f;

        /// <summary>augments.csv cap_group 값 → 상한. cap_group 이름은 effect_type 과 같다.</summary>
        public bool TryGetCap(string capGroup, out float cap)
        {
            switch (capGroup)
            {
                case EffectTypes.ExtraRecipe: cap = capExtraRecipe; return true;
                case EffectTypes.BonusOutput: cap = capBonusOutputPct; return true;
                case EffectTypes.MergeLuck: cap = capMergeLuckPct; return true;
                case EffectTypes.CooldownDown: cap = capCooldownDownPct; return true;
                case EffectTypes.CapacityUp: cap = capCapacityUp; return true;
                case EffectTypes.GoldUp: cap = capGoldUpPct; return true;
                default: cap = 0f; return false;
            }
        }
    }
}
