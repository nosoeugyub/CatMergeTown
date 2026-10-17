using UnityEngine;

namespace IdleRpg
{
    /// <summary>프로토타입 밸런스 수치. 기획 조정은 이 에셋에서만 한다.</summary>
    [CreateAssetMenu(menuName = "IdleRpg/Balance Config", fileName = "IdleBalance")]
    public sealed class IdleBalanceConfig : ScriptableObject
    {
        [Header("시작 재화")]
        public int startGold = 30;
        public int startWood = 0;

        [Header("영웅")]
        public int heroBaseDamage = 5;
        public int heroDamagePerLevel = 2;
        public float heroAttackInterval = 1.2f;
        public int upgradeBaseCost = 20;
        public float upgradeCostGrowth = 1.35f;

        [Header("적 / 스테이지")]
        public int enemyBaseHp = 30;
        public int enemyHpPerStage = 12;
        public int goldRewardBase = 12;
        public int goldRewardPerStage = 3;
        public int woodRewardPerKill = 2;
        public float respawnDelay = 0.8f;
        [Tooltip("N 스테이지마다 보스")]
        public int bossEveryStages = 5;
        public float bossHpMultiplier = 3f;

        [Header("스킬")]
        public int skillBaseDamage = 18;
        public int skillDamagePerLevel = 3;
        public float skillCooldown = 8f;

        [Header("건물")]
        public int innRepairWoodCost = 8;
        [Tooltip("여관 복구 시 영웅 공격 속도 배율")]
        public float innAttackSpeedBonus = 1.25f;
        public int workshopRepairWoodCost = 20;
        [Tooltip("작업장 복구 시 처치 보상 골드 배율")]
        public float workshopGoldBonus = 1.5f;

        [Header("방치 보상")]
        public int offlineCapSeconds = 28800;
        public int offlineGoldPerMinute = 12;
        public int offlineWoodPerMinute = 1;

        public int UpgradeCost(int level) => Mathf.RoundToInt(upgradeBaseCost * Mathf.Pow(upgradeCostGrowth, level - 1));
        public int HeroDamage(int level) => heroBaseDamage + heroDamagePerLevel * (level - 1);
        public int SkillDamage(int level) => skillBaseDamage + skillDamagePerLevel * level;
        public bool IsBossStage(int stage) => bossEveryStages > 0 && stage % bossEveryStages == 0;

        public int EnemyHp(int stage)
        {
            int hp = enemyBaseHp + enemyHpPerStage * (stage - 1);
            return IsBossStage(stage) ? Mathf.RoundToInt(hp * bossHpMultiplier) : hp;
        }

        public int GoldReward(int stage)
        {
            int gold = goldRewardBase + goldRewardPerStage * stage;
            return IsBossStage(stage) ? gold * 3 : gold;
        }
    }
}
