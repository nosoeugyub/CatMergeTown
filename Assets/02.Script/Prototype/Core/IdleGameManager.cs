using System;
using UnityEngine;

namespace IdleRpg
{
    /// <summary>
    /// Main 씬의 진입점. 저장 데이터를 소유하고 재화·영웅 성장·스테이지 진행 규칙을 처리한다.
    /// 다른 컴포넌트는 이 클래스의 API와 이벤트로만 상태를 바꾸거나 읽는다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class IdleGameManager : MonoBehaviour
    {
        [SerializeField] private IdleBalanceConfig balance;
        [SerializeField] private HeroDatabase database;
        [SerializeField] private BattleController battle;
        [SerializeField] private float autoSaveInterval = 10f;

        private float autoSaveTimer;
        private bool saveBlocked;

        public IdleBalanceConfig Balance => balance;
        public HeroDatabase Database => database;
        public IdleSaveData Data { get; private set; }
        public BattleController Battle => battle;
        public OfflineRewardResult PendingOfflineReward { get; private set; }

        /// <summary>재화/레벨/스테이지 등 HUD 값이 바뀌면 호출</summary>
        public event Action StateChanged;
        /// <summary>하단 상태 메시지</summary>
        public event Action<string> Message;
        /// <summary>화면 중앙 큰 배너 (스테이지 클리어 등)</summary>
        public event Action<string> Banner;

        private void Awake()
        {
            if (balance == null)
            {
                Debug.LogWarning("[IdleRpg] Balance Config가 비어 있어 기본값으로 실행합니다.", this);
                balance = ScriptableObject.CreateInstance<IdleBalanceConfig>();
            }
            if (database == null)
            {
                Debug.LogError("[IdleRpg] Hero Database가 비어 있습니다. IdleRpg > Build Main Scene을 실행하세요.", this);
                database = ScriptableObject.CreateInstance<HeroDatabase>();
            }

            Data = IdleSaveSystem.Load(balance, database);
            PendingOfflineReward = OfflineReward.Calculate(Data, balance);
            Data.gold += PendingOfflineReward.gold;
        }

        private void Start()
        {
            ApplySpeed();
            if (battle != null) battle.Init(this);

            StateChanged?.Invoke();
            if (!PendingOfflineReward.IsEmpty)
            {
                Banner?.Invoke("방치 보상");
                Say($"{FormatDuration(PendingOfflineReward.seconds)} 동안 골드 {PendingOfflineReward.gold:N0} 획득!");
            }
            else
            {
                Say("냥이 원정대가 왕국 경비대를 향해 진격합니다!");
            }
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

        private void OnDestroy() => Time.timeScale = 1f;

        public void Save()
        {
            autoSaveTimer = 0f;
            if (Data != null && !saveBlocked) IdleSaveSystem.Save(Data);
        }

        // ---------- 전투 결과 ----------

        public void HandleEnemyKilled(CombatUnit enemy)
        {
            Data.gold += balance.GoldPerKill(Data.stage);
            if (Data.killProgress < balance.killsToBoss)
            {
                Data.killProgress++;
                if (Data.killProgress == balance.killsToBoss)
                    Say(Data.autoBoss ? "보스 게이지 완료! 웨이브 정리 후 보스에 도전합니다." : "보스 게이지 완료! 보스 도전 버튼을 누르세요.");
            }
            StateChanged?.Invoke();
        }

        public void HandleBossKilled()
        {
            long gold = (long)(balance.GoldPerKill(Data.stage) * balance.bossGoldMultiplier);
            Data.gold += gold;
            Data.gems += balance.bossGemReward;
            string cleared = balance.StageLabel(Data.stage);
            Data.stage++;
            Data.killProgress = 0;
            Banner?.Invoke($"{cleared} 클리어!");
            Say($"보스 처치! 골드 +{gold:N0}, 보석 +{balance.bossGemReward}. {balance.StageLabel(Data.stage)} 스테이지로 진격!");
            Save();
            StateChanged?.Invoke();
        }

        public void HandleBossFailed(string reason)
        {
            // 세나키처럼 실패하면 자동 보스 도전을 끄고 반복 사냥으로 돌아간다
            Data.autoBoss = false;
            Banner?.Invoke("도전 실패");
            Say(reason + " 영웅을 성장시킨 뒤 다시 도전하세요.");
            StateChanged?.Invoke();
        }

        public void HandlePartyWiped()
        {
            Say("파티가 전멸했습니다. 재정비 후 다시 진격합니다.");
        }

        // ---------- 영웅 ----------

        public HeroProgress GetProgress(HeroDefinition def) => Data.GetHero(def.id);

        public float GetHeroAttack(HeroDefinition def) => def.attack * balance.LevelScale(GetProgress(def).level);
        public float GetHeroMaxHp(HeroDefinition def) => def.maxHp * balance.LevelScale(GetProgress(def).level);
        public int GetLevelUpCost(HeroDefinition def) => balance.LevelUpCost(GetProgress(def).level);

        public long CombatPower
        {
            get
            {
                float power = 0f;
                foreach (HeroDefinition def in database.heroes)
                {
                    if (!GetProgress(def).unlocked) continue;
                    power += GetHeroAttack(def) / def.attackInterval * 10f + GetHeroMaxHp(def);
                }
                return (long)power;
            }
        }

        public void LevelUp(HeroDefinition def)
        {
            HeroProgress progress = GetProgress(def);
            if (!progress.unlocked) return;
            int cost = GetLevelUpCost(def);
            if (Data.gold < cost)
            {
                Say("골드가 부족합니다.");
                return;
            }
            Data.gold -= cost;
            progress.level++;
            if (battle != null) battle.RefreshHeroStats(def);
            Say($"{def.displayName} Lv.{progress.level}!");
            StateChanged?.Invoke();
        }

        public void Recruit(HeroDefinition def)
        {
            HeroProgress progress = GetProgress(def);
            if (progress.unlocked) return;
            if (Data.gold < def.recruitCost)
            {
                Say($"{def.displayName} 영입에 골드 {def.recruitCost:N0}이 필요합니다.");
                return;
            }
            Data.gold -= def.recruitCost;
            progress.unlocked = true;
            if (battle != null) battle.SpawnHero(def);
            Banner?.Invoke($"{def.displayName} 합류!");
            Say($"{def.displayName}({ClassName(def.heroClass)})이(가) 원정대에 합류했습니다.");
            Save();
            StateChanged?.Invoke();
        }

        // ---------- 토글 ----------

        public void ToggleAutoSkill()
        {
            Data.autoSkill = !Data.autoSkill;
            Say(Data.autoSkill ? "스킬 자동 사용 ON" : "스킬 자동 사용 OFF");
            StateChanged?.Invoke();
        }

        public void ToggleAutoBoss()
        {
            Data.autoBoss = !Data.autoBoss;
            Say(Data.autoBoss ? "보스 자동 도전 ON" : "보스 자동 도전 OFF");
            StateChanged?.Invoke();
        }

        public void ToggleSpeed()
        {
            Data.doubleSpeed = !Data.doubleSpeed;
            ApplySpeed();
            StateChanged?.Invoke();
        }

        public void ChallengeBoss()
        {
            if (battle == null) return;
            if (!battle.CanChallengeBoss)
            {
                Say($"처치 게이지를 채워야 보스에 도전할 수 있습니다. ({Data.killProgress}/{balance.killsToBoss})");
                return;
            }
            battle.RequestBoss();
        }

        private void ApplySpeed() => Time.timeScale = Data.doubleSpeed ? 2f : 1f;

        // ---------- 디버그 ----------

        [ContextMenu("Debug/+10000 Gold")]
        private void DebugAddGold()
        {
            Data.gold += 10000;
            StateChanged?.Invoke();
        }

        [ContextMenu("Debug/Fill Boss Gauge")]
        private void DebugFillGauge()
        {
            Data.killProgress = balance.killsToBoss;
            StateChanged?.Invoke();
        }

        [ContextMenu("Debug/Reset Save (Play Mode 종료 후 적용)")]
        private void DebugResetSave()
        {
            IdleSaveSystem.Delete();
            saveBlocked = true; // 종료 시 Save로 덮어쓰지 않도록
            Debug.Log("[IdleRpg] 세이브 삭제됨. 다시 Play 하세요.");
        }

        // ---------- 유틸 ----------

        public static string ClassName(HeroClass c)
        {
            switch (c)
            {
                case HeroClass.Tank: return "탱커";
                case HeroClass.Warrior: return "전사";
                case HeroClass.Archer: return "궁수";
                case HeroClass.Mage: return "마법사";
                default: return "힐러";
            }
        }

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
