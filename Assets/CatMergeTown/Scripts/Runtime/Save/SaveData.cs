using System;
using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.Augments;
using CatMergeTown.Generators;
using CatMergeTown.Orders;
using CatMergeTown.Villages;

namespace CatMergeTown.Save
{
    /// <summary>
    /// 기기 저장 파일 1개의 내용 (메커닉 §4 저장 값 전부, 컨셉 §4 "해당 기기에만 저장").
    /// JSON(JsonUtility) 으로 쓴다. JsonUtility 는 null 객체를 쓰지 못하므로 "있음" 은 has* 플래그로 표시한다.
    ///
    /// 마을 밖에서도 남는 값: 에너지·회복 타이머 기준 시각, 골드, 레드다이아, 구매 슬롯 수, 마을 진행(현재 마을·해금·완료), 광고 일일 횟수와 날짜.
    /// 마을 데이터(떠나면 삭제): village — 보드 칸별 아이템, 생산기별 남은 생산량·쿨타임 종료 시각, 주문 진행, 복구율,
    /// 증강 목록, 남은 리롤, 대기 중 증강 화면 후보, 마을 인벤토리 내용물.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;
        public const string MagicValue = "CatMergeTown.Save";

        /// <summary>이 게임의 저장 파일인지 확인하는 표시 (깨진·다른 파일 거르기).</summary>
        public string magic = MagicValue;

        public int version = CurrentVersion;

        /// <summary>파일을 쓴 횟수 (디버그·테스트용: 어느 저장본이 로드됐는지 확인).</summary>
        public int saveSeq;

        // ───────── 에너지 (M4) ─────────
        public bool hasEnergy;
        public EnergySave energy = new EnergySave();

        // ───────── 재화 ─────────
        public int gold;

        /// <summary>레드다이아 (첫 테스트에서 쓰지 않는다 — 항상 0, 자리만 둔다).</summary>
        public int redDiamond;

        /// <summary>구매한 마을 인벤토리 슬롯 수 (모든 마을 공유, 첫 테스트 0).</summary>
        public int purchasedSlots;

        // ───────── 마을 진행 (현재 마을 ID·해금된 마을·완료 기록·삭제 대기) ─────────
        public bool hasProgress;
        public VillageProgressState progress = new VillageProgressState();

        // ───────── 광고 일일 횟수와 날짜 (M8) ─────────
        public bool hasAds;
        public AdDailyState ads = new AdDailyState();

        // ───────── 오프닝 (T-023) ─────────
        /// <summary>오프닝을 한 번 재생했다 (첫 실행 기록). true 면 다음 실행부터 자동 재생하지 않는다.</summary>
        public bool openingSeen;

        // ───────── 튜토리얼 (T-025) ─────────
        /// <summary>마을 1 튜토리얼 진행 단계 (TutorialStep 값, 0 = 시작 전, 100 = 끝). 마을을 떠나도 남는다.</summary>
        public int tutorialStep;

        /// <summary>섬 홈 튜토리얼 진행 단계 (T-097, IslandHomeStep 값, 0 = 시작 전, 100 = 끝).</summary>
        public int islandTutorialStep;

        // ───────── 증강 보유·장착 (12-06: 게임 전체, 마을을 떠나도 남는다) ─────────
        public bool hasAugmentCollection;
        public VillageAugmentState augmentCollection = new VillageAugmentState();

        // ───────── 마을 상태 (진행 중인 마을 1개) ─────────
        public VillageSaveData village = new VillageSaveData();

        public bool HasVillage => village != null && !string.IsNullOrEmpty(village.villageId);
    }

    /// <summary>에너지 저장 값 (EnergyState 와 같은 내용, JSON 용).</summary>
    [Serializable]
    public sealed class EnergySave
    {
        public int energy;
        public double regenProgressSec;

        /// <summary>회복 타이머 기준 시각 (게임 시각, Unix 초).</summary>
        public double lastUpdateGameSeconds;
    }

    /// <summary>진행 중인 마을 1개의 상태.</summary>
    [Serializable]
    public sealed class VillageSaveData
    {
        /// <summary>비어 있으면 마을 상태 없음.</summary>
        public string villageId = "";

        // 보드 (M1·M2)
        public bool hasBoard;
        public int boardWidth;
        public int boardHeight;
        public List<BoardCellSave> cells = new List<BoardCellSave>();

        /// <summary>잠긴 칸 (12-04 T-112, y*폭+x). hasLocks 가 false 인 옛 저장본은 잠금 없이 복원한다.</summary>
        public bool hasLocks;
        public List<int> lockedCells = new List<int>();

        /// <summary>봉인 아이템 칸 (12-05, "y*폭+x=체인:단계"). 잠긴 칸 중 여기 없는 칸은 안개 칸.</summary>
        public List<string> lockKeys = new List<string>();

        /// <summary>짙은 안개 칸 (12-09, y*폭+x). lockedCells 안에 있는 칸만 쓴다.</summary>
        public List<int> thickFogCells = new List<int>();

        /// <summary>12-10 구역 잠금 칸 ("y*폭+x=구역ID"). hasZones 가 false 인 옛 저장본은 구석 안개 칸을 구역으로 바꿔 복원한다.</summary>
        public bool hasZones;
        public List<string> zoneCells = new List<string>();

        /// <summary>12-10 안개 칸 속 아이템 ("y*폭+x=체인:단계", 묶인 채 나오면 끝에 "*"). 없는 옛 저장본은 빈 안개 칸 그대로.</summary>
        public List<string> fogItems = new List<string>();

        // 생산기 (M3)
        public bool hasGenerators;
        public List<GeneratorState> generators = new List<GeneratorState>();

        // 주문 (M5)·복구율 (M6)
        public bool hasOrders;
        public List<int> completedOrders = new List<int>();
        public List<int> openOrders = new List<int>();

        /// <summary>12-06: 열린 랜덤 주문·다음 번호·마지막 주민·납품 수.</summary>
        public RandomOrderSave randomOrders = new RandomOrderSave();

        /// <summary>옛 저장본의 복구율 (12-04 복구율 삭제 — 더 쓰지 않는다, 읽기 호환용).</summary>
        public int restorePct;

        // 증강 (M7): 증강 목록·남은 리롤·대기 중 증강 화면 후보(순서)·등장 기준 진행
        public bool hasAugments;
        public VillageAugmentState augments = new VillageAugmentState();

        // 마을 인벤토리 내용물 (M9)
        public bool hasInventory;
        public List<ItemSave> inventory = new List<ItemSave>();
    }

    /// <summary>보드 칸 1개 (조각이 있는 칸만 저장).</summary>
    [Serializable]
    public struct BoardCellSave
    {
        public int x;
        public int y;

        /// <summary>true = 생산기(genId), false = 아이템(chainId·tier).</summary>
        public bool isGenerator;

        public string genId;
        public string chainId;
        public int tier;

        /// <summary>생산기 조각 (12-10, 같은 조각 2개를 머지하면 생산기).</summary>
        public bool isFragment;

        /// <summary>소멸형 생산기 남은 생산 횟수 (12-03, 일반 생산기·아이템 0).</summary>
        public int usesLeft;

        /// <summary>버블이 사라지는 게임 시각 (12-03, 버블이 아니면 0).</summary>
        public double bubbleExpireAt;
    }

    /// <summary>아이템 1개 (체인:단계).</summary>
    [Serializable]
    public struct ItemSave
    {
        public string chainId;
        public int tier;
    }
}
