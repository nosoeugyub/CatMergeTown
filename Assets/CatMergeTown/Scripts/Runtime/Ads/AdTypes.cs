namespace CatMergeTown.Ads
{
    /// <summary>보상형 광고 종류 (메커닉 M8 표). 하루 횟수는 종류별로 따로 센다.</summary>
    public enum AdType
    {
        /// <summary>에너지 충전 — 에너지 0 팝업·에너지 바. 보상: 에너지 +adEnergyReward (상한 무시).</summary>
        EnergyRefill = 0,

        /// <summary>쿨타임 초기화 — 쿨타임 중인 생산기 탭. 보상: 그 생산기 생산량 즉시 충전.</summary>
        CooldownReset = 1,

        /// <summary>보상 2배 — 마을 완료 보상 화면. 보상: 스테이지 보상(골드·에너지) × adStageRewardMultiplier.</summary>
        DoubleReward = 2,

        /// <summary>방울 아이템 꺼내기 (12-04 T-109) — 방울 팝업. 보상: 방울이 일반 아이템이 된다.</summary>
        BubbleUnlock = 3,

        /// <summary>상점 하루 선물 (12-15, 가십하버 상점 하루 특가의 광고 칸) — 상점 [광고 선물]. 보상: 상품의 다이아. 하루 1번은 상품이 센다.</summary>
        ShopGift = 4,
    }

    /// <summary>광고 한 번의 시청 결과 (광고 서비스가 돌려준다).</summary>
    public enum AdResult
    {
        /// <summary>끝까지 봤다 → 보상 지급.</summary>
        Completed,

        /// <summary>중간에 닫았다 → 보상·횟수 변화 없음.</summary>
        Closed,

        /// <summary>광고를 띄우지 못했다(로드 실패 등) → 보상·횟수 변화 없음.</summary>
        Failed,
    }

    /// <summary>광고 보상 요청의 최종 결과.</summary>
    public enum AdWatchOutcome
    {
        /// <summary>끝까지 봤고 보상을 줬다. 오늘 횟수 +1.</summary>
        Rewarded,

        /// <summary>중간에 닫았거나 실패했다. 보상·횟수 변화 없음.</summary>
        Cancelled,

        /// <summary>오늘 이 종류 광고를 다 봤다. 광고를 띄우지 않는다.</summary>
        LimitReached,

        /// <summary>다른 광고가 이미 재생 중이다.</summary>
        Busy,

        /// <summary>보상을 줄 대상이 없다 (예: 생산기가 이미 쿨타임이 아니다). 횟수 변화 없음.</summary>
        NotApplicable,
    }
}
