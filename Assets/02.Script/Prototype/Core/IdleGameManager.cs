using System;
using UnityEngine;

namespace IdleRpg
{
    /// <summary>
    /// Main 씬의 진입점. 저장 데이터를 소유하고, 재화/업그레이드/건물 규칙을 처리한다.
    /// 다른 컴포넌트는 이 클래스의 API와 이벤트로만 상태를 바꾸거나 읽는다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class IdleGameManager : MonoBehaviour
    {
        [SerializeField] private IdleBalanceConfig balance;
        [SerializeField] private BattleController battle;
        [SerializeField] private BuildingSlot inn;
        [SerializeField] private BuildingSlot workshop;
        [SerializeField] private float autoSaveInterval = 10f;

        private float autoSaveTimer;
        private bool saveBlocked;

        public IdleBalanceConfig Balance => balance;
        public IdleSaveData Data { get; private set; }
        public BattleController Battle => battle;
        public OfflineRewardResult PendingOfflineReward { get; private set; }

        public float AttackSpeedMultiplier => Data.innRepaired ? balance.innAttackSpeedBonus : 1f;
        public float GoldMultiplier => Data.workshopRepaired ? balance.workshopGoldBonus : 1f;

        /// <summary>재화/레벨/건물 등 HUD에 보이는 값이 바뀌면 호출.</summary>
        public event Action StateChanged;
        /// <summary>하단 상태 메시지.</summary>
        public event Action<string> Message;

        private void Awake()
        {
            if (balance == null)
            {
                Debug.LogWarning("[IdleRpg] Balance Config가 비어 있어 기본값으로 실행합니다.", this);
                balance = ScriptableObject.CreateInstance<IdleBalanceConfig>();
            }

            Data = IdleSaveSystem.Load(balance);
            PendingOfflineReward = OfflineReward.Calculate(Data, balance);
            Data.gold += PendingOfflineReward.gold;
            Data.wood += PendingOfflineReward.wood;
        }

        private void Start()
        {
            if (inn != null) inn.SetRepaired(Data.innRepaired, false);
            if (workshop != null) workshop.SetRepaired(Data.workshopRepaired, false);
            if (battle != null) battle.Init(this);

            StateChanged?.Invoke();
            if (!PendingOfflineReward.IsEmpty)
                Say($"방치 보상: {FormatDuration(PendingOfflineReward.seconds)} 동안 골드 {PendingOfflineReward.gold}, 나무 {PendingOfflineReward.wood} 획득!");
            else
                Say("용병들이 마을 입구에서 자동으로 전투 중입니다.");
            Save();
        }

        private void Update()
        {
            autoSaveTimer += Time.unscaledDeltaTime;
            if (autoSaveTimer >= autoSaveInterval) Save();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Save();
        }

        private void OnApplicationQuit() => Save();

        public void Save()
        {
            autoSaveTimer = 0f;
            if (Data != null && !saveBlocked) IdleSaveSystem.Save(Data);
        }

        // ---------- 전투 ----------

        public void HandleEnemyKilled(EnemyUnit enemy)
        {
            int gold = Mathf.RoundToInt(balance.GoldReward(Data.stage) * GoldMultiplier);
            int wood = balance.woodRewardPerKill * (enemy.IsBoss ? 5 : 1);
            Data.gold += gold;
            Data.wood += wood;
            Data.stage++;
            Say(enemy.IsBoss
                ? $"보스 처치! 골드 +{gold}, 나무 +{wood}. 지역 {Data.stage}로 진출합니다."
                : $"{enemy.DisplayName} 처치! 골드 +{gold}, 나무 +{wood}");
            StateChanged?.Invoke();
        }

        public void UseSkill()
        {
            if (battle == null) return;
            if (battle.TryUseSkill()) Say("용병단 연계 공격!");
            else if (battle.SkillCooldownRemaining > 0f) Say($"스킬 재사용 대기 중 ({battle.SkillCooldownRemaining:0.0}초)");
        }

        // ---------- 업그레이드 ----------

        public int GetHeroLevel(HeroRole role) => role == HeroRole.Knight ? Data.knightLevel : Data.archerLevel;

        public int GetUpgradeCost(HeroRole role) => balance.UpgradeCost(GetHeroLevel(role));

        public void UpgradeHero(HeroRole role)
        {
            int cost = GetUpgradeCost(role);
            if (Data.gold < cost)
            {
                Say("골드가 부족합니다. 전투 보상을 모아주세요.");
                return;
            }
            Data.gold -= cost;
            if (role == HeroRole.Knight) Data.knightLevel++;
            else Data.archerLevel++;
            Say($"{HeroName(role)} Lv.{GetHeroLevel(role)} 달성! 공격력 {balance.HeroDamage(GetHeroLevel(role))}");
            StateChanged?.Invoke();
        }

        // ---------- 건물 ----------

        public bool IsRepaired(BuildingType type) => type == BuildingType.Inn ? Data.innRepaired : Data.workshopRepaired;

        public int GetRepairCost(BuildingType type) => type == BuildingType.Inn ? balance.innRepairWoodCost : balance.workshopRepairWoodCost;

        public void Repair(BuildingType type)
        {
            if (IsRepaired(type))
            {
                Say("이미 복구된 건물입니다.");
                return;
            }
            int cost = GetRepairCost(type);
            if (Data.wood < cost)
            {
                Say("나무가 부족합니다. 전투에서 재료를 모아주세요.");
                return;
            }
            Data.wood -= cost;
            if (type == BuildingType.Inn)
            {
                Data.innRepaired = true;
                if (inn != null) inn.SetRepaired(true, true);
                Say($"여관 복구 완료! 용병단 공격 속도 x{balance.innAttackSpeedBonus:0.##}");
            }
            else
            {
                Data.workshopRepaired = true;
                if (workshop != null) workshop.SetRepaired(true, true);
                Say($"작업장 복구 완료! 처치 골드 x{balance.workshopGoldBonus:0.##}");
            }
            Save();
            StateChanged?.Invoke();
        }

        // ---------- 디버그 ----------

        [ContextMenu("Debug/+1000 Gold +100 Wood")]
        private void DebugAddResources()
        {
            Data.gold += 1000;
            Data.wood += 100;
            StateChanged?.Invoke();
        }

        [ContextMenu("Debug/Reset Save (Play Mode 종료 후 적용)")]
        private void DebugResetSave()
        {
            IdleSaveSystem.Delete();
            Data = new IdleSaveData { gold = balance.startGold, wood = balance.startWood };
            saveBlocked = true; // 종료 시 Save로 덮어쓰지 않도록
            Debug.Log("[IdleRpg] 세이브 삭제됨. 다시 Play 하세요.");
        }

        // ---------- 유틸 ----------

        public static string HeroName(HeroRole role) => role == HeroRole.Knight ? "기사" : "궁수";

        private void Say(string message) => Message?.Invoke(message);

        private static string FormatDuration(int seconds)
        {
            TimeSpan span = TimeSpan.FromSeconds(seconds);
            if (span.TotalHours >= 1) return $"{(int)span.TotalHours}시간 {span.Minutes}분";
            if (span.TotalMinutes >= 1) return $"{span.Minutes}분";
            return $"{span.Seconds}초";
        }
    }
}
